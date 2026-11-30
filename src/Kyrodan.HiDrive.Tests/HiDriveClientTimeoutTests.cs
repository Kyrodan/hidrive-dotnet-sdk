using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Kyrodan.HiDrive.Authentication;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Kyrodan.HiDrive.Tests
{
    // Offline: does not derive from BaseRequestTest, which logs in to HiDrive.
    [TestClass]
    public class HiDriveClientTimeoutTests
    {
        private class SlowHandler : HttpClientHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
                return new HttpResponseMessage();
            }
        }

        private static HiDriveClient CreateClient()
        {
            return new HiDriveClient(new HiDriveAuthenticator("id", "secret"), () => new SlowHandler());
        }

        [TestMethod]
        public void Timeout_DefaultsTo100Seconds()
        {
            Assert.AreEqual(TimeSpan.FromSeconds(100), CreateClient().Timeout);
        }

        [TestMethod]
        [ExpectedException(typeof(ArgumentOutOfRangeException))]
        public void Timeout_RejectsZero()
        {
            CreateClient().Timeout = TimeSpan.Zero;
        }

        [TestMethod]
        public async Task Timeout_IsAppliedToRequests()
        {
            var client = CreateClient();
            client.Timeout = TimeSpan.FromMilliseconds(50);

            try
            {
                await client.SendAsync(new HttpRequestMessage(HttpMethod.Get, HiDriveClient.ApiUrl));
                Assert.Fail("Expected the request to time out.");
            }
            catch (TaskCanceledException)
            {
            }
        }
    }
}
