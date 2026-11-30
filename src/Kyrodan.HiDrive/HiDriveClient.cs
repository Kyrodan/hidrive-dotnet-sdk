using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Kyrodan.HiDrive.Authentication;
using Kyrodan.HiDrive.Requests;

namespace Kyrodan.HiDrive
{
    public class HiDriveClient : IHiDriveClient, IBaseClient
    {
        public const string ApiUrl = "https://api.hidrive.strato.com/2.1";

        private readonly IHiDriveAuthenticator _authenticator;
        // One client for all requests: reuses connections instead of a new TCP and TLS handshake per request.
        // Its own timeout is off, the per-request timeout below is applied with a CancellationToken.
        private readonly HttpClient _httpClient;
        private TimeSpan _timeout = TimeSpan.FromSeconds(100); // same default as HttpClient
        private string _apiEndpoint = ApiUrl;


        public HiDriveClient(IHiDriveAuthenticator authenticator , Func<HttpClientHandler> httpClientHandlerFactory = null)
        {
            if (authenticator == null) throw new ArgumentNullException("authenticator");

            _authenticator = authenticator;
            var handler = httpClientHandlerFactory != null ? httpClientHandlerFactory() : new HttpClientHandler();
            _httpClient = new HttpClient(handler) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        }

        /// <summary>
        /// Gets or sets the timeout for each request, including the full upload or download. Defaults to 100 seconds.
        /// Use <see cref="System.Threading.Timeout.InfiniteTimeSpan"/> to disable the timeout.
        /// </summary>
        public TimeSpan Timeout
        {
            get { return _timeout; }
            set
            {
                if (value != System.Threading.Timeout.InfiniteTimeSpan && (value <= TimeSpan.Zero || value.TotalMilliseconds > int.MaxValue))
                    throw new ArgumentOutOfRangeException("value");

                _timeout = value;
            }
        }

        /// <summary>
        /// Base URL of the HiDrive REST API. Defaults to <see cref="ApiUrl"/>.
        /// </summary>
        public string ApiEndpoint
        {
            get { return _apiEndpoint; }
            set { _apiEndpoint = HiDriveAuthenticator.ValidateUrl(value, "ApiEndpoint"); }
        }


        public IDirectoryRequestBuilder Directory
        {
            get
            {
                return new DirectoryRequestBuilder(_apiEndpoint + "/dir", this);
            }
        }

        public IFileRequestBuilder File {
            get
            {
                return new FileRequestBuilder(_apiEndpoint + "/file", this);
            }
        }

        public IUserRequestBuilder User
        {
            get
            {
                return new UserRequestBuilder(_apiEndpoint + "/user", this);
            }
        }

        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
        {
            return this.SendAsync(request, HttpCompletionOption.ResponseContentRead, CancellationToken.None);
        }

        public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, HttpCompletionOption completionOption, CancellationToken cancellationToken)
        {
            request.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse("application/json"));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue("utf-8"));

            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (_timeout != System.Threading.Timeout.InfiniteTimeSpan)
                cts.CancelAfter(_timeout);

            HttpResponseMessage response = null;
            try
            {
                response = await _httpClient.SendAsync(request, completionOption, cts.Token).ConfigureAwait(false);

                if (completionOption == HttpCompletionOption.ResponseContentRead || response.Content == null)
                {
                    cts.Dispose();
                    return response;
                }

                // The body is still being read by the caller: TimeoutStream keeps the timeout running until it is disposed.
                var oldContent = response.Content;
                var stream = await oldContent.ReadAsStreamAsync().ConfigureAwait(false);
                var content = new StreamContent(new TimeoutStream(stream, cts, cancellationToken));
                foreach (var header in oldContent.Headers)
                    content.Headers.TryAddWithoutValidation(header.Key, header.Value);
                response.Content = content;
                return response;
            }
            catch
            {
                response?.Dispose();
                cts.Dispose();
                throw;
            }
        }

        public Task AuthenticateRequestAsync(HttpRequestMessage request)
        {
            return _authenticator.AuthenticateRequestAsync(request);
        }
    }
}
