## 1.0.0 (unreleased)

First stable release. From now on versions follow [SemVer](https://semver.org/): breaking changes only in a new major version.

### New

* Configurable request timeout: `HiDriveClient.Timeout`, e.g. `new HiDriveClient(authenticator) { Timeout = TimeSpan.FromMinutes(5) }`. Default stays at 100 seconds.
* Now targets .NET Standard 2.0 instead of PCL Profile111. **Breaking:** .NET Framework before 4.6.2, Windows 8 Store apps and Windows Phone 8.1 are no longer supported.
* Newtonsoft.Json updated from 8.0.3 to 13.0.1.
* The ZIP file of a GitHub release now also contains `Newtonsoft.Json.dll`.
* Package icon is the current HiDrive logo from the official branding package.
* Configurable endpoints: `HiDriveAuthenticator.AuthorizationEndpoint`, `HiDriveAuthenticator.TokenEndpoint` and `HiDriveClient.ApiEndpoint`.

* Downloads are streamed instead of being loaded into memory first, so files larger than 2 GB work. The stream has no `Length` any more.
* `HiDriveClient` and `HiDriveAuthenticator` reuse one HTTP connection pool instead of opening a new connection per request. The handler factory is now called once per instance.
* Parallel requests with an expired token refresh it only once.

### Fixed

* OAuth2 now uses the current HiDrive endpoints `https://my.hidrive.com/client/authorize` and `https://my.hidrive.com/oauth2/token` instead of `https://www.hidrive.strato.com/oauth2/`.
* The access token was used until one minute *after* it expired, causing 401 errors. It is now refreshed one minute before. `OAuth2Token.CreatedAt` is now UTC.
* Error responses that are empty or not JSON (e.g. an HTML page from a proxy) threw `NullReferenceException` or `JsonReaderException`. They now throw `ServiceException` / `AuthenticationException` with the HTTP status code as error code.
* No more deadlocks when the SDK is called synchronously (`.Result`, `.Wait()`) from a UI thread.
* `GetAuthorizationCodeFromResponseUrl` also finds the code in the URL fragment (`#code/...`), which HiDrive uses for API keys with redirect URI `oob` (#1).
* All query parameters are URL-escaped, also `pid`, `snapshot`, `src_id`, `dst_id`, `dir_id` and `fields`.
* A download that takes longer than `HiDriveClient.Timeout` now throws `TimeoutException` while reading the stream instead of `ObjectDisposedException` or `IOException`.
* `Directory.Get` and `Directory.GetHome` with `offset` but without `limit` silently returned the listing from the start. They now throw `ArgumentException`.

### Breaking

* Removed `IBaseRequest`, `BaseRequest.ContentType`, `JsonExtensions` and the JSON body support of `BaseRequest.SendAsync`. The `serializableObject` parameter of `BaseRequest.SendAsync`/`SendStreamAsync` is now a `Stream content`.
* Values in `BaseRequest.QueryOptions` must be unescaped: they are escaped when the URL is built.


## 0.2.0 (2016-10-16)

### New

* Implemented Unit Tests
* Completed all Direcory-Operations
* Completed basic File-Operations



## 0.1.0 (2016-08-31)

Initial release with basic functionality