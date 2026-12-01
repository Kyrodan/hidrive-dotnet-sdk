using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Kyrodan.HiDrive.Authentication
{
    public class HiDriveAuthenticator : IHiDriveAuthenticator
    {
        // Endpoints as documented at https://developer.hidrive.com/oauth2-endpoints/
        public const string OAuthUrl = "https://my.hidrive.com/oauth2";
        public const string AuthorizationUrl = "https://my.hidrive.com/client/authorize";
        public const string TokenUrl = OAuthUrl + "/token";
        public const string RevokeUrl = OAuthUrl + "/revoke";
        public const string TokenInfoUrl = OAuthUrl + "/tokeninfo";


        private readonly string _clientId;
        private readonly string _clientSecret;
        // One client for all token requests: reuses connections
        private readonly HttpClient _httpClient;
        // Only one refresh at a time when parallel requests find the token expired
        private readonly SemaphoreSlim _refreshLock = new SemaphoreSlim(1, 1);
        private string _authorizationEndpoint = AuthorizationUrl;
        private string _tokenEndpoint = TokenUrl;
        private string _revokeEndpoint = RevokeUrl;
        private string _tokenInfoEndpoint = TokenInfoUrl;

        /// <summary>
        /// URL where the user logs in and grants access. Defaults to <see cref="AuthorizationUrl"/>.
        /// </summary>
        public string AuthorizationEndpoint
        {
            get { return _authorizationEndpoint; }
            set { _authorizationEndpoint = ValidateUrl(value, "AuthorizationEndpoint"); }
        }

        /// <summary>
        /// URL to exchange an authorization code or refresh token for an access token. Defaults to <see cref="TokenUrl"/>.
        /// </summary>
        public string TokenEndpoint
        {
            get { return _tokenEndpoint; }
            set { _tokenEndpoint = ValidateUrl(value, "TokenEndpoint"); }
        }

        /// <summary>
        /// URL to revoke a token. Defaults to <see cref="RevokeUrl"/>.
        /// </summary>
        public string RevokeEndpoint
        {
            get { return _revokeEndpoint; }
            set { _revokeEndpoint = ValidateUrl(value, "RevokeEndpoint"); }
        }

        /// <summary>
        /// URL to get information about an access token. Defaults to <see cref="TokenInfoUrl"/>.
        /// </summary>
        public string TokenInfoEndpoint
        {
            get { return _tokenInfoEndpoint; }
            set { _tokenInfoEndpoint = ValidateUrl(value, "TokenInfoEndpoint"); }
        }

        internal static string ValidateUrl(string value, string name)
        {
            Uri uri;
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
                throw new ArgumentException("Must be an absolute http(s) URL.", name);

            return value.TrimEnd('/');
        }

        public HiDriveAuthenticator(string clientId, string clientSecret, Func<HttpClientHandler> httpClientHandlerFactory = null)
        {
            if (string.IsNullOrEmpty(clientId)) throw new ArgumentNullException("clientId");
            if (string.IsNullOrEmpty(clientSecret)) throw new ArgumentNullException("clientSecret");

            _clientId = clientId;
            _clientSecret = clientSecret;
            _httpClient = new HttpClient(httpClientHandlerFactory != null ? httpClientHandlerFactory() : new HttpClientHandler());
        }

        public OAuth2Token Token { get; private set; }

        public async Task AuthenticateRequestAsync(HttpRequestMessage request)
        {
            if (request == null) throw new ArgumentNullException("request");

            var token = await GetValidToken().ConfigureAwait(false);

            request.Headers.Add("Authorization", (!string.IsNullOrEmpty(token.TokenType) ? token.TokenType : "Bearer")  + " " + token.AccessToken);
        }

        public async Task<OAuth2Token> AuthenticateByRefreshTokenAsync(string refreshToken)
        {
            if (string.IsNullOrEmpty(refreshToken)) throw new ArgumentNullException("refreshToken");

            var parameters = new Dictionary<string, string>
                {
                    {"client_id", _clientId},
                    {"client_secret", _clientSecret},
                    {"grant_type", "refresh_token"},
                    {"refresh_token", refreshToken},
                };

            var token = await RequestTokenAsync(parameters).ConfigureAwait(false);
            // keep using the old refresh token if HiDrive sends none
            if (string.IsNullOrEmpty(token.RefreshToken))
                token.RefreshToken = refreshToken;

            Token = token;
            TokenRefreshed?.Invoke(this, token);

            return token;
        }

        public event EventHandler<OAuth2Token> TokenRefreshed;

        public async Task<OAuth2Token> AuthenticateByAuthorizationCodeAsync(string code)
        {
            if (string.IsNullOrEmpty(code)) throw new ArgumentNullException("code");

            var parameters = new Dictionary<string, string>
            {
                {"client_id", _clientId},
                {"client_secret", _clientSecret},
                {"grant_type", "authorization_code"},
                {"code", code},
            };

            Token = await RequestTokenAsync(parameters).ConfigureAwait(false);

            return Token;
        }


        public string GetAuthorizationCodeFromResponseUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) throw new ArgumentNullException("url");

            return GetAuthorizationCodeFromResponseUrl(new Uri(url));
        }

        public string GetAuthorizationCodeFromResponseUrl(Uri url)
        {
            if (url == null) throw new ArgumentNullException("url");

            string code = null;
            
            foreach (var pair in url.Query.TrimStart('?').Split('&'))
            {
                var elements = pair.Split('=');
                if (elements.Length != 2)
                {
                    continue;
                }

                switch (elements[0])
                {
                    case "code":
                        code = Uri.UnescapeDataString(elements[1]);
                        break;
                }
            }

            // Without a redirect URI ("oob") HiDrive puts the code into the fragment: ...#code/a1BCD2EF
            const string fragmentPrefix = "#code/";
            if (code == null && url.Fragment.StartsWith(fragmentPrefix, StringComparison.Ordinal))
                code = Uri.UnescapeDataString(url.Fragment.Substring(fragmentPrefix.Length));

            return string.IsNullOrEmpty(code) ? null : code;
        }

        public string GetAuthorizationCodeRequestUrl(AuthorizationScope scope, string redirectUri = null, string state = null, string language = null)
        {
            var uriString =
                string.Format(
                    "{0}?client_id={1}&response_type=code&scope={2}",
                    _authorizationEndpoint, _clientId, scope);

            if (!string.IsNullOrEmpty(redirectUri))
                uriString += "&redirect_uri=" + Uri.EscapeDataString(redirectUri);
            if (!string.IsNullOrEmpty(state))
                uriString += "&state=" + Uri.EscapeDataString(state);
            if (!string.IsNullOrEmpty(language))
                uriString += "&lang=" + Uri.EscapeDataString(language);

            return uriString;
        }

        public async Task RevokeAsync(string token = null)
        {
            var current = Token;
            if (token == null)
            {
                if (current == null || string.IsNullOrEmpty(current.RefreshToken))
                    throw new ArgumentNullException("token", "No token given and no refresh token to revoke.");
                token = current.RefreshToken;
            }

            await PostFormAsync(_revokeEndpoint, new Dictionary<string, string>
            {
                {"client_id", _clientId},
                {"client_secret", _clientSecret},
                {"token", token},
            }).ConfigureAwait(false);

            // the current token is unusable now; an access token alone stays valid until it expires
            if (current != null && token == current.RefreshToken)
                Token = null;
        }

        public async Task<TokenInfo> GetTokenInfoAsync(string accessToken = null)
        {
            if (accessToken == null)
            {
                var current = Token;
                if (current == null || string.IsNullOrEmpty(current.AccessToken))
                    throw new ArgumentNullException("accessToken", "No access token given and not authenticated.");
                accessToken = current.AccessToken;
            }

            var body = await PostFormAsync(_tokenInfoEndpoint, new Dictionary<string, string> { {"access_token", accessToken} }).ConfigureAwait(false);

            return JsonConvert.DeserializeObject<TokenInfo>(body);
        }

        private async Task<OAuth2Token> GetValidToken()
        {
            if (Token == null)
                throw new AuthenticationException(new AuthenticationError
                {
                    Error = "no_token",
                    Description = "No token provided. Please authenticate first."
                });

            var token = Token;
            if (token.IsValid)
                return token;

            await _refreshLock.WaitAsync().ConfigureAwait(false);
            try
            {
                // another request may have refreshed while this one waited
                token = Token;
                if (token.IsValid)
                    return token;

                return await AuthenticateByRefreshTokenAsync(token.RefreshToken).ConfigureAwait(false);
            }
            finally
            {
                _refreshLock.Release();
            }
        }

        private async Task<OAuth2Token> RequestTokenAsync(IDictionary<string, string> parameters)
        {
            var responseString = await PostFormAsync(_tokenEndpoint, parameters).ConfigureAwait(false);
            var token = JsonConvert.DeserializeObject<OAuth2Token>(responseString);

            if (!token.IsValid)
                throw new AuthenticationException(new AuthenticationError
                {
                    Error = "token_invalid",
                    Description = "Could not retrieve new access token."
                });

            return token;
        }

        // Returns the body of a 200 response, everything else throws AuthenticationException.
        private async Task<string> PostFormAsync(string url, IDictionary<string, string> parameters)
        {
            using (var content = new FormUrlEncodedContent(parameters))
            using (var response = await _httpClient.PostAsync(url, content).ConfigureAwait(false))
            {
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                if (response.StatusCode != HttpStatusCode.OK)
                    throw new AuthenticationException(ParseError(response.StatusCode, body));

                return body;
            }
        }

        // Bodies that are not JSON (e.g. an HTML page from a proxy) or empty keep the status code.
        private static AuthenticationError ParseError(HttpStatusCode statusCode, string body)
        {
            AuthenticationError error = null;
            try
            {
                error = JsonConvert.DeserializeObject<AuthenticationError>(body ?? "");
            }
            catch (JsonException)
            {
            }

            return error ?? new AuthenticationError { Error = ((int)statusCode).ToString(), Description = body };
        }
    }
}