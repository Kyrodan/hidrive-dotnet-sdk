using System;
using System.Collections.Generic;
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
            public HttpContent Content; // instead of Body
            public int Calls;
            public Uri LastUri;
            public string LastBody;

            public StubHandler(HttpStatusCode status, string body)
            {
                _status = status;
                Body = body;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref Calls);
                LastUri = request.RequestUri;
                LastBody = request.Content != null ? await request.Content.ReadAsStringAsync() : null;
                await Task.Delay(10, cancellationToken); // let parallel callers overlap
                return new HttpResponseMessage(_status) { Content = Content ?? new StringContent(Body) };
            }
        }

        // A body that never arrives: a pending read only ends when the stream is disposed.
        private class HangingStream : System.IO.Stream
        {
            private readonly TaskCompletionSource<int> _read = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                return new ValueTask<int>(_read.Task);
            }

            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                return _read.Task;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                return _read.Task.GetAwaiter().GetResult();
            }

            protected override void Dispose(bool disposing)
            {
                _read.TrySetException(new ObjectDisposedException("HangingStream"));
                base.Dispose(disposing);
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override long Seek(long offset, System.IO.SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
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
        public async Task Download_SlowerThanTimeout_ThrowsTimeoutException()
        {
            var authenticator = new HiDriveAuthenticator("id", "secret", () => new StubHandler(HttpStatusCode.OK, TokenJson));
            await authenticator.AuthenticateByRefreshTokenAsync("rt");
            var handler = new StubHandler(HttpStatusCode.OK, null) { Content = new StreamContent(new HangingStream()) };
            var client = new HiDriveClient(authenticator, () => handler) { Timeout = TimeSpan.FromMilliseconds(300) };

            using (var stream = await client.File.Download("a").ExecuteAsync())
            {
                await Assert.ThrowsExceptionAsync<TimeoutException>(() => stream.ReadAsync(new byte[10], 0, 10));
            }
        }

        private static string Url(object request)
        {
            return ((BaseRequest)request).GetHttpRequestMessage().RequestUri.AbsoluteUri;
        }

        private static readonly DateTime Time = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc); // 1796083200

        [TestMethod]
        public void DirectoryGet_OffsetWithoutLimit_ReturnsAllFromOffset()
        {
            var client = new HiDriveClient(new HiDriveAuthenticator("id", "secret"));

            Assert.AreEqual("https://api.hidrive.strato.com/2.1/dir?limit=100%2C0&path=%2Fa", Url(client.Directory.Get("/a", offset: 100)));
            Assert.AreEqual("https://api.hidrive.strato.com/2.1/dir/home?limit=100%2C0", Url(client.Directory.GetHome(offset: 100)));
            Assert.AreEqual("https://api.hidrive.strato.com/2.1/dir?limit=100%2C50&path=%2Fa", Url(client.Directory.Get("/a", offset: 100, limit: 50)));
            Assert.AreEqual("https://api.hidrive.strato.com/2.1/dir?limit=50&path=%2Fa", Url(client.Directory.Get("/a", limit: 50)));
        }

        [TestMethod]
        public void NewParameters_AreSent()
        {
            var client = new HiDriveClient(new HiDriveAuthenticator("id", "secret"));
            var api = "https://api.hidrive.strato.com/2.1";

            Assert.AreEqual(api + "/dir?snaptime=1796083200&sort=-mtime%2Cname&path=%2Fa&sort_lang=en_US",
                Url(client.Directory.Get("/a", snapshotTime: Time, sort: "-mtime,name", sortLanguage: "en_US")));
            Assert.AreEqual(api + "/dir?path=a&pid=p1&on_exist=autoname&mtime=1796083200&parent_mtime=1796083200",
                Url(client.Directory.Create("a", "p1", OnExist.Autoname, Time, Time)));
            Assert.AreEqual(api + "/dir?path=%2Fa&recursive=true&parent_mtime=1796083200",
                Url(client.Directory.Delete("/a", isRecursive: true, parentModifiedTime: Time)));
            Assert.AreEqual(api + "/file/copy?src=%2Fa&dst=%2Fb&on_exist=overwrite&snaptime=1796083200&dst_parent_mtime=1796083200&preserve_mtime=true",
                Url(client.File.Copy("/a", destPath: "/b", snapshotTime: Time, onExist: OnExist.Overwrite, destParentModifiedTime: Time, preserveModifiedTime: true)));
            Assert.AreEqual(api + "/dir/move?src=%2Fa&dst=%2Fb&on_exist=autoname&src_parent_mtime=1796083200&dst_parent_mtime=1796083200",
                Url(client.Directory.Move("/a", destPath: "/b", onExist: OnExist.Autoname, sourceParentModifiedTime: Time, destParentModifiedTime: Time)));
            Assert.AreEqual(api + "/file/rename?path=%2Fa&name=b&on_exist=overwrite&parent_mtime=1796083200",
                Url(client.File.Rename("/a", name: "b", onExist: OnExist.Overwrite, parentModifiedTime: Time)));
            Assert.AreEqual(api + "/file?path=%2Fa&snaptime=1796083200",
                Url(client.File.Download("/a", snapshotTime: Time)));
            Assert.AreEqual(api + "/file?name=a.txt&dir=%2Fd&mtime=1796083200&parent_mtime=1796083200&on_exist=autoname",
                Url(client.File.Upload("a.txt", "/d", modifiedTime: Time, parentModifiedTime: Time, onExist: OnExist.Autoname)));
            Assert.AreEqual(api + "/file?path=%2Fa&parent_mtime=1796083200",
                Url(client.File.Delete("/a", parentModifiedTime: Time)));
        }

        [TestMethod]
        public void RequiredParameters_AreChecked()
        {
            var client = new HiDriveClient(new HiDriveAuthenticator("id", "secret"));

            Assert.ThrowsException<ArgumentNullException>(() => client.File.Copy("/a"));
            Assert.ThrowsException<ArgumentNullException>(() => client.Directory.Move("/a"));
            Assert.ThrowsException<ArgumentNullException>(() => client.File.Rename("/a"));
            Assert.ThrowsException<ArgumentNullException>(() => client.Directory.Create(null, "p1"));
            // HiDrive only knows on_exist=autoname for POST /file
            Assert.ThrowsException<ArgumentException>(() => client.File.Upload("a", "/d", mode: UploadMode.CreateOrUpdate, onExist: OnExist.Autoname));
            Assert.ThrowsException<ArgumentException>(() => client.File.Upload("a", "/d", onExist: OnExist.Overwrite));
        }

        [TestMethod]
        public void NewFields_AreDeserialized()
        {
            var dir = Newtonsoft.Json.JsonConvert.DeserializeObject<Models.DirectoryItem>(
                "{\"category\":\"dir\",\"shareable\":true,\"teamfolder\":false,\"parent\":{\"id\":\"p0\",\"writable\":true},\"rshare\":{\"id\":\"s1\"}," +
                "\"members\":[{\"category\":\"image\",\"image\":{\"width\":916,\"height\":570,\"exif\":{\"XResolution\":96}},\"rshare\":[{\"id\":\"s2\"}]}]}");
            var member = dir.Members.Single();
            Assert.AreEqual("dir", dir.Category);
            Assert.AreEqual(true, dir.IsShareable);
            Assert.AreEqual(false, dir.IsTeamfolder);
            Assert.AreEqual("p0", dir.Parent.Id);
            Assert.AreEqual("s1", (string)dir.RemoteShare["id"]);
            Assert.AreEqual(916, member.Image.Width);
            Assert.AreEqual(96L, member.Image.Exif["XResolution"]);
            Assert.AreEqual("s2", (string)member.RemoteShare[0]["id"]);

            var user = Newtonsoft.Json.JsonConvert.DeserializeObject<Models.User>(
                "{\"email_login\":\"on\",\"email_verified\":true,\"has_password\":true,\"folder\":{\"path\":\"/users/x\",\"id\":\"h1\",\"size\":12345}}");
            Assert.AreEqual("on", user.EMailLogin);
            Assert.AreEqual(12345L, user.Folder.Size);

            var token = Newtonsoft.Json.JsonConvert.DeserializeObject<OAuth2Token>("{\"userid\":\"u1\",\"alias\":\"x\",\"scope\":\"rw,user\"}");
            Assert.AreEqual("u1", token.UserId);
            Assert.AreEqual("rw,user", token.Scope);
        }

        [TestMethod]
        public void AuthorizationUrl_WithStateAndLanguage()
        {
            var sut = new HiDriveAuthenticator("id", "secret");

            Assert.AreEqual(
                "https://my.hidrive.com/client/authorize?client_id=id&response_type=code&scope=user,rw&redirect_uri=http%3A%2F%2Flocalhost%2F&state=a%26b&lang=de",
                sut.GetAuthorizationCodeRequestUrl(new AuthorizationScope(AuthorizationRole.User, AuthorizationPermission.ReadWrite), "http://localhost/", "a&b", "de"));
        }

        [TestMethod]
        public async Task Revoke_PostsRefreshTokenAndClearsToken()
        {
            var handler = new StubHandler(HttpStatusCode.OK, TokenJson);
            var sut = new HiDriveAuthenticator("id", "secret", () => handler);
            await sut.AuthenticateByRefreshTokenAsync("rt");

            handler.Body = "";
            await sut.RevokeAsync();

            Assert.AreEqual("https://my.hidrive.com/oauth2/revoke", handler.LastUri.AbsoluteUri);
            Assert.AreEqual("client_id=id&client_secret=secret&token=rt", handler.LastBody);
            Assert.IsNull(sut.Token);
        }

        [TestMethod]
        public async Task Refresh_RaisesTokenRefreshedAndKeepsRefreshTokenIfNoneReturned()
        {
            var handler = new StubHandler(HttpStatusCode.OK, TokenJson.Replace("\"refresh_token\":\"rt\"", "\"refresh_token\":\"rt2\""));
            var sut = new HiDriveAuthenticator("id", "secret", () => handler);
            var refreshed = new List<string>();
            sut.TokenRefreshed += (s, t) => refreshed.Add(t.RefreshToken);

            await sut.AuthenticateByRefreshTokenAsync("rt"); // HiDrive returns a new refresh token
            handler.Body = "{\"access_token\":\"at\",\"expires_in\":3600,\"token_type\":\"Bearer\"}";
            await sut.AuthenticateByRefreshTokenAsync(sut.Token.RefreshToken); // HiDrive returns none

            CollectionAssert.AreEqual(new[] { "rt2", "rt2" }, refreshed);
            Assert.AreEqual("rt2", sut.Token.RefreshToken);
        }

        [TestMethod]
        public async Task TokenInfo_IsParsed()
        {
            var handler = new StubHandler(HttpStatusCode.OK, TokenJson);
            var sut = new HiDriveAuthenticator("id", "secret", () => handler);
            await sut.AuthenticateByRefreshTokenAsync("rt");

            handler.Body = "{\"expires_in\":3500,\"client_id\":\"id\",\"alias\":\"x\",\"scope\":\"rw,user\"}";
            var info = await sut.GetTokenInfoAsync();

            Assert.AreEqual("https://my.hidrive.com/oauth2/tokeninfo", handler.LastUri.AbsoluteUri);
            Assert.AreEqual("access_token=at", handler.LastBody);
            Assert.AreEqual(3500, info.ExpiresIn);
            Assert.AreEqual("rw,user", info.Scope);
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
