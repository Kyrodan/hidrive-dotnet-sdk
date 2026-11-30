using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Kyrodan.HiDrive.Authentication;
using Kyrodan.HiDrive.Requests;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kyrodan.HiDrive.Tests
{
    // Offline: does not derive from BaseRequestTest, which logs in to HiDrive.
    [TestClass]
    public class EndpointTests
    {
        private class CapturingHandler : HttpClientHandler
        {
            public Uri LastUri;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                LastUri = request.RequestUri;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent("{\"error\":\"invalid_grant\"}")
                });
            }
        }

        [TestMethod]
        public void Defaults_UseCurrentHiDriveEndpoints()
        {
            var sut = new HiDriveAuthenticator("id", "secret");

            Assert.AreEqual("https://my.hidrive.com/client/authorize", sut.AuthorizationEndpoint);
            Assert.AreEqual("https://my.hidrive.com/oauth2/token", sut.TokenEndpoint);
            Assert.AreEqual(HiDriveClient.ApiUrl, new HiDriveClient(sut).ApiEndpoint);
        }

        [TestMethod]
        public void AuthorizationEndpoint_IsUsedForRequestUrl()
        {
            var sut = new HiDriveAuthenticator("id", "secret") { AuthorizationEndpoint = "https://example.com/authorize/" };

            var url = sut.GetAuthorizationCodeRequestUrl(new AuthorizationScope(AuthorizationRole.User, AuthorizationPermission.ReadWrite));

            StringAssert.StartsWith(url, "https://example.com/authorize?client_id=id&");
        }

        [TestMethod]
        public async Task TokenEndpoint_IsUsedForTokenRequests()
        {
            var handler = new CapturingHandler();
            var sut = new HiDriveAuthenticator("id", "secret", () => handler) { TokenEndpoint = "https://example.com/token" };

            await Assert.ThrowsExceptionAsync<AuthenticationException>(() => sut.AuthenticateByRefreshTokenAsync("refresh"));

            Assert.AreEqual("https://example.com/token", handler.LastUri.ToString());
        }

        [TestMethod]
        public void ApiEndpoint_IsUsedByRequestBuilders()
        {
            var client = new HiDriveClient(new HiDriveAuthenticator("id", "secret")) { ApiEndpoint = "https://example.com/api/" };

            Assert.AreEqual("https://example.com/api/dir", ((BaseRequestBuilder)client.Directory).RequestUrl);
        }

        [TestMethod]
        [ExpectedException(typeof(ArgumentException))]
        public void Endpoint_RejectsRelativeUrl()
        {
            new HiDriveAuthenticator("id", "secret").TokenEndpoint = "/oauth2/token";
        }
    }
}
