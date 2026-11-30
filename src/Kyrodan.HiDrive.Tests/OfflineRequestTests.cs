using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Kyrodan.HiDrive.Authentication;
using Kyrodan.HiDrive.Requests;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kyrodan.HiDrive.Tests
{
    // Offline: every response comes from a stub handler.
    [TestClass]
    public class OfflineRequestTests
    {
        private const string TokenJson = "{\"access_token\":\"at\",\"expires_in\":3600,\"token_type\":\"Bearer\",\"refresh_token\":\"rt\"}";

        private class StubHandler : HttpClientHandler
        {
            private readonly HttpStatusCode _status;
            public string Body;
            public int Calls;

            public StubHandler(HttpStatusCode status, string body)
            {
                _status = status;
                Body = body;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref Calls);
                await Task.Delay(10, cancellationToken); // let parallel callers overlap
                return new HttpResponseMessage(_status) { Content = new StringContent(Body) };
            }
        }

        private static async Task<HiDriveClient> CreateClient(HttpStatusCode status, string body)
        {
            var authenticator = new HiDriveAuthenticator("id", "secret", () => new StubHandler(HttpStatusCode.OK, TokenJson));
            await authenticator.AuthenticateByRefreshTokenAsync("rt");
            return new HiDriveClient(authenticator, () => new StubHandler(status, body));
        }

        [TestMethod]
        public void Token_IsInvalidWithinLastMinute()
        {
            Assert.IsTrue(new OAuth2Token { ExpiresIn = 3600 }.IsValid);
            Assert.IsFalse(new OAuth2Token { ExpiresIn = 30 }.IsValid);
            Assert.IsFalse(new OAuth2Token().IsValid);
        }

        [TestMethod]
        public void AuthorizationCode_IsReadFromQueryOrFragment()
        {
            var sut = new HiDriveAuthenticator("id", "secret");

            Assert.AreEqual("mycode", sut.GetAuthorizationCodeFromResponseUrl("http://localhost/?code=mycode&state=x"));
            // format from issue #1 (redirect URI "oob")
            Assert.AreEqual("a1BCD2EF", sut.GetAuthorizationCodeFromResponseUrl(
                "https://my.hidrive.com/client/authorize?client_id=id&response_type=code&scope=admin,rw#code/a1BCD2EF"));
            Assert.IsNull(sut.GetAuthorizationCodeFromResponseUrl("https://my.hidrive.com/client/authorize?client_id=id#code/"));
            Assert.IsNull(sut.GetAuthorizationCodeFromResponseUrl("http://localhost/?error=access_denied"));
        }

        [TestMethod]
        public async Task Error_WithHtmlBody_ThrowsServiceExceptionWithStatusCode()
        {
            var client = await CreateClient(HttpStatusCode.BadGateway, "<html>Bad Gateway</html>");

            var ex = await Assert.ThrowsExceptionAsync<ServiceException>(() => client.User.Me.Get().ExecuteAsync());

            Assert.AreEqual("502", ex.Error.Code);
            Assert.AreEqual("<html>Bad Gateway</html>", ex.Error.Message);
        }

        [TestMethod]
        public async Task Error_WithEmptyBody_ThrowsServiceException()
        {
            var client = await CreateClient(HttpStatusCode.Unauthorized, "");

            var ex = await Assert.ThrowsExceptionAsync<ServiceException>(() => client.Directory.Delete("a").ExecuteAsync());
            Assert.AreEqual("401", ex.Error.Code);

            await Assert.ThrowsExceptionAsync<ServiceException>(() => client.File.Download("a").ExecuteAsync());
        }

        [TestMethod]
        public async Task Error_WithJsonBody_KeepsServiceError()
        {
            var client = await CreateClient(HttpStatusCode.NotFound, "{\"code\":\"404\",\"msg\":\"Not Found\"}");

            var ex = await Assert.ThrowsExceptionAsync<ServiceException>(() => client.User.Me.Get().ExecuteAsync());

            Assert.AreEqual("Not Found", ex.Error.Message);
        }

        [TestMethod]
        public async Task TokenError_WithHtmlBody_ThrowsAuthenticationException()
        {
            var sut = new HiDriveAuthenticator("id", "secret", () => new StubHandler(HttpStatusCode.BadGateway, "<html/>"));

            var ex = await Assert.ThrowsExceptionAsync<AuthenticationException>(() => sut.AuthenticateByRefreshTokenAsync("rt"));

            Assert.AreEqual("502", ex.Error.Error);
        }

        [TestMethod]
        public async Task Download_ReturnsBody()
        {
            var client = await CreateClient(HttpStatusCode.OK, "file content");

            using (var stream = await client.File.Download("a").ExecuteAsync())
            using (var reader = new System.IO.StreamReader(stream))
                Assert.AreEqual("file content", await reader.ReadToEndAsync());
        }

        [TestMethod]
        public void QueryValues_AreEscapedOnce()
        {
            var client = new HiDriveClient(new HiDriveAuthenticator("id", "secret"));

            var request = (BaseRequest)client.Directory.Get("/a b&c+d", snapshot: "x&y", fields: new[] { "id", "name" });

            Assert.AreEqual(
                "https://api.hidrive.strato.com/2.1/dir?fields=id%2Cname&snapshot=x%26y&path=%2Fa%20b%26c%2Bd",
                request.GetHttpRequestMessage().RequestUri.AbsoluteUri);
        }

        [TestMethod]
        public async Task ExpiredToken_IsRefreshedOnceForParallelRequests()
        {
            var tokenHandler = new StubHandler(HttpStatusCode.OK, TokenJson.Replace("3600", "61"));
            var authenticator = new HiDriveAuthenticator("id", "secret", () => tokenHandler);
            await authenticator.AuthenticateByRefreshTokenAsync("rt");
            await Task.Delay(TimeSpan.FromSeconds(1.5)); // 61 s minus the 1 minute margin: now expired

            tokenHandler.Body = TokenJson;
            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => authenticator.AuthenticateRequestAsync(new HttpRequestMessage())));

            Assert.AreEqual(2, tokenHandler.Calls); // first login + one refresh
        }
    }
}
