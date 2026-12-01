# HiDrive .Net SDK
[![GitHub release](https://img.shields.io/github/release/Kyrodan/hidrive-dotnet-sdk.svg)](https://github.com/Kyrodan/hidrive-dotnet-sdk/releases/latest)
[![NuGet](https://img.shields.io/nuget/v/Kyrodan.HiDriveSDK.svg)](https://www.nuget.org/packages/Kyrodan.HiDriveSDK/)
[![GitHub license](https://img.shields.io/badge/license-MIT-blue.svg)](https://raw.githubusercontent.com/Kyrodan/hidrive-dotnet-sdk/master/LICENSE)
[![CI](https://github.com/Kyrodan/hidrive-dotnet-sdk/actions/workflows/ci.yml/badge.svg)](https://github.com/Kyrodan/hidrive-dotnet-sdk/actions/workflows/ci.yml)


## Introduction

The [HiDrive .Net SDK](https://github.com/Kyrodan/hidrive-dotnet-sdk) lets you easily integrate HiDrive into your C# App.
It wraps the [HiDrive REST API](https://developer.hidrive.com/).

The HiDrive SDK targets .NET Standard 2.0 and runs on:

* .NET 5 and higher, .NET Core 2.0 and higher
* .NET Framework 4.6.2 and higher (4.7.2 or higher recommended)
 

## Installation

To install the HiDrive SDK via NuGet

* Search for `Kyrodan.HiDriveSDK` in the NuGet Library, or
* Type `Install-Package Kyrodan.HiDriveSDK` into the Package Manager Console.


## Getting Started

### 1. Register your app

Register your app [here](https://developer.hidrive.com/get-api-key/) to get an API Key. 
Please choose the right API Key type and Redirect URI. For detailed information see [here](https://developer.hidrive.com/oauth2-endpoints/).

### 2. Authorizing your app for your HiDrive account
```csharp
var authenticator = new HiDriveAuthenticator("appId", "appSecret");
var scope = new AuthorizationScope(AuthorizationRole.User, AuthorizationPermission.ReadWrite);
// state: random value HiDrive returns with the code, compare it to reject forged redirects
var state = Guid.NewGuid().ToString("N");
var authorizationUrl = authenticator.GetAuthorizationCodeRequestUrl(scope, state: state);

var code = YourAuthorizationUi.GetCode(authorizationUrl);
// Alternative:
// Process.Start(authorizationUrl)
//
// Helper to get code from URL:
// authenticator.GetAuthorizationCodeFromResponseUrl(redirectedUrl)

var token = await authenticator.AuthenticateByAuthorizationCodeAsync(code);
```
Now you have a valid token. 
Store `token.RefreshToken` to create an authenticated HiDriveClient later.
It is valid for about 60 days; when it expires, `AuthenticateByRefreshTokenAsync` throws `AuthenticationException` and the user has to authorize again.

To log out, revoke the refresh token: `await authenticator.RevokeAsync();`

Only API keys with a client secret (types Native and Server) are supported. The flow for type Browser (`response_type=token`, no client secret) is meant for JavaScript in the browser and not available in this SDK.

### 3. Create authenticated HiDriveClient object

If you have a Refresh Token you can authenticate to HiDrive and create a `HiDriveClient` object.

```csharp
var authenticator = new HiDriveAuthenticator("appId", "appSecret");
await authenticator.AuthenticateByRefreshTokenAsync(refreshToken);

var client = new HiDriveClient(authenticator);
```

Optional settings, only needed if HiDrive changes its URLs again or uploads/downloads take longer than 100 seconds:

```csharp
var authenticator = new HiDriveAuthenticator("appId", "appSecret")
{
    AuthorizationEndpoint = "https://my.hidrive.com/client/authorize", // default
    TokenEndpoint = "https://my.hidrive.com/oauth2/token",             // default
};

var client = new HiDriveClient(authenticator)
{
    ApiEndpoint = "https://api.hidrive.strato.com/2.1", // default
    Timeout = TimeSpan.FromMinutes(5),                  // default: 100 seconds
};
```

### 4. Make requests

The `HiDrive .Net SDK` follows the documented API endpoints - see [API-Refrence](https://developer.hidrive.com/http-api-reference/).

Get current user data:
```csharp
var fields = new[] { User.Fields.Alias, User.Fields.Account, User.Fields.HomeId, User.Fields.Home };
var user = await client.User
                       .Me
                       .Get(fields)
                       .ExecuteAsync();
                       
var homeId = user.HomeId;
```

Get directory:
```csharp
var fields = new[] 
{ 
   DirectoryBaseItem.Fields.Path, 
   DirectoryBaseItem.Fields.Name, 
   DirectoryBaseItem.Fields.Type, 
   DirectoryBaseItem.Fields.Members, 
   DirectoryBaseItem.Fields.Members_Path, 
   DirectoryBaseItem.Fields.Members_Name, 
   DirectoryBaseItem.Fields.Members_Id, 
   DirectoryBaseItem.Fields.Members_Type, 
   DirectoryBaseItem.Fields.Members_IsReadable, 
   DirectoryBaseItem.Fields.Members_IsWritable, 
   DirectoryBaseItem.Fields.Members_ModiefiedDateTime 
};
var members = new []{ DirectoryMember.Directory, DirectoryMember.File };

var dir = await client.Directory
                      .Get("/some_path_inside_user_home", homeId, members, fields)
                      .ExecuteAsync();
```

HiDrive returns at most 5000 members per request. For larger directories request `DirectoryBaseItem.Fields.NumberOfMembers` and fetch the rest with `offset`:
```csharp
var next = await client.Directory
                       .Get("/some_path_inside_user_home", homeId, members, fields, offset: 5000)
                       .ExecuteAsync();
```

Download a file:
```csharp
var stream = await client.File
                         .Download("/some_path_inside_user_home/myfile.txt", homeId)
                         .ExecuteAsync();
```

Upload new file or overwrite if it already exists:
```csharp
var stream = File.OpenRead(@"C:\Temp\myfile.txt");
var file = await client.File
                       .Upload("myfile.txt", "/some_path_inside_user_home", homeId)
                       .ExecuteAsync(stream);
```

## Running the tests

Most tests call the real HiDrive API and need your credentials as environment variables:

```
HIDRIVE_CLIENTID=...
HIDRIVE_CLIENTSECRET=...
HIDRIVE_REFRESHTOKEN=...
```

Instead of setting them, you can put these lines in a `.env` file in the repository root (it is git-ignored).
Environment variables take precedence over `.env`.

### Creating the `.env` file

`src/Kyrodan.HiDrive.TestPreparation` gets the Refresh Token for you and writes the `.env` file.

**Requirement:** an API Key of type **Native** ([get one here](https://developer.hidrive.com/get-api-key/)). Other key types are not supported: HiDrive would redirect to their registered Redirect URI instead of the local port the tool listens on.

Run it from the repository root:

```
dotnet run --project src\Kyrodan.HiDrive.TestPreparation
```

Or in Visual Studio: set `Kyrodan.HiDrive.TestPreparation` as startup project and press F5.

1. Enter the **Client ID** and **Client Secret** of your HiDrive API Key.
   If `.env` already contains `HIDRIVE_CLIENTID` and `HIDRIVE_CLIENTSECRET`, the tool uses them and skips this step, so only the Refresh Token is renewed.
2. Your browser opens the HiDrive login. Log in and grant access within 5 minutes.
3. HiDrive redirects the browser to a local port the tool listens on (e.g. `http://127.0.0.1:49215/`). The browser shows "Authorization successful" and the tool receives the code by itself.
4. The tool shows the Refresh Token, writes `.env` next to `Kyrodan.HiDriveSdk.sln` and exits.

If nothing arrives within 5 minutes, the tool stops with an error. The usual cause is a key that is not of type Native.

The tool only updates the three `HIDRIVE_*` entries. All other lines in `.env` are kept.

## Ressources
* [Changelog](https://github.com/Kyrodan/hidrive-dotnet-sdk/blob/master/CHANGELOG.md)
* [NuGet Package](https://www.nuget.org/packages/Kyrodan.HiDriveSDK/)
* [HiDrive Developer Documentation](https://developer.hidrive.com/)


## Donate

This SDK is developed alongside [KeeAnywhere](https://keeanywhere.de). If it is useful to you, you can support both via [keeanywhere.de/donate](https://keeanywhere.de/donate).


## License

The source code is licensed under the [MIT license](https://github.com/Kyrodan/hidrive-dotnet-sdk/blob/master/LICENSE).


## Trademark

HiDrive is a trademark of STRATO GmbH. This SDK is not affiliated with or endorsed by STRATO. The HiDrive logo is used under the terms of the [HiDrive branding guidelines](https://developer.hidrive.com/branding/).


