using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Kyrodan.HiDrive.Models;

namespace Kyrodan.HiDrive.Authentication
{
    public interface IHiDriveAuthenticator
    {
        OAuth2Token Token { get; }

        Task AuthenticateRequestAsync(HttpRequestMessage request);

        Task<OAuth2Token> AuthenticateByRefreshTokenAsync(string refreshToken);

        /// <summary>
        /// Raised after every successful refresh, also the automatic ones before a request.
        /// HiDrive may return a new refresh token shortly before the old one expires:
        /// store <see cref="OAuth2Token.RefreshToken"/> to stay logged in.
        /// </summary>
        event EventHandler<OAuth2Token> TokenRefreshed;

        Task<OAuth2Token> AuthenticateByAuthorizationCodeAsync(string code);

        string GetAuthorizationCodeFromResponseUrl(string url);

        string GetAuthorizationCodeFromResponseUrl(Uri url);

        /// <param name="state">Random value HiDrive returns unchanged with the code. Compare it to protect against forged redirects.</param>
        /// <param name="language">Language of the login page: de, en (default), es, fr, nl or sv.</param>
        string GetAuthorizationCodeRequestUrl(AuthorizationScope scope, string redirectUri = null, string state = null, string language = null);

        /// <summary>
        /// Revokes a token at HiDrive, e.g. to log out. Revoking a refresh token also revokes its access tokens.
        /// Without <paramref name="token"/> the refresh token of <see cref="Token"/> is revoked and <see cref="Token"/> is cleared.
        /// </summary>
        Task RevokeAsync(string token = null);

        /// <summary>
        /// Asks HiDrive about an access token. Without <paramref name="accessToken"/> the access token of <see cref="Token"/> is used.
        /// </summary>
        Task<TokenInfo> GetTokenInfoAsync(string accessToken = null);
    }
}