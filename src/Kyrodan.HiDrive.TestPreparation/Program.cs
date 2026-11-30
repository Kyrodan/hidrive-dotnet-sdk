using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Kyrodan.HiDrive.Authentication;

namespace Kyrodan.HiDrive.TestClient
{
    class Program
    {
        static async Task Main(string[] args)
        {
            var envFile = GetDotEnvPath();
            var existing = ReadDotEnv(envFile);

            string clientId, clientSecret;
            if (existing.TryGetValue("HIDRIVE_CLIENTID", out clientId) && clientId.Length > 0 &&
                existing.TryGetValue("HIDRIVE_CLIENTSECRET", out clientSecret) && clientSecret.Length > 0)
            {
                Console.WriteLine("Using Client ID and Client Secret from " + envFile);
            }
            else
            {
                Console.Write("Client ID: ");
                clientId = Console.ReadLine();

                Console.Write("Client Secret: ");
                clientSecret = Console.ReadLine();
            }

            var authenticator = new HiDriveAuthenticator(clientId, clientSecret);
            var scope = new AuthorizationScope(AuthorizationRole.User, AuthorizationPermission.ReadWrite);

            // Only API keys of type "Native" are supported: HiDrive accepts any loopback port as redirect_uri for them.
            string redirectUri;
            var listener = StartLoopbackListener(out redirectUri);
            if (listener == null)
            {
                Console.WriteLine("No free local port found.");
                Environment.ExitCode = 1;
                return;
            }

            var code = await ReceiveCodeAsync(authenticator, scope, listener, redirectUri);
            if (string.IsNullOrEmpty(code))
            {
                Environment.ExitCode = 1;
                return;
            }

            Console.WriteLine("Gathering RefreshToken...");
            var token = await authenticator.AuthenticateByAuthorizationCodeAsync(code);
            Console.WriteLine("RefreshToken: {0}", token.RefreshToken);

            WriteDotEnv(envFile, clientId, clientSecret, token.RefreshToken);
        }

        // Same approach as KeeAnywhere: a free port in the IANA dynamic range, 127.0.0.1 first.
        private static HttpListener StartLoopbackListener(out string redirectUri)
        {
            foreach (var port in Enumerable.Range(49215, 16321))
            {
                foreach (var host in new[] { "127.0.0.1", "localhost" })
                {
                    redirectUri = "http://" + host + ":" + port + "/";
                    var listener = new HttpListener();
                    listener.Prefixes.Add(redirectUri);
                    try
                    {
                        listener.Start();
                        return listener;
                    }
                    catch (HttpListenerException)
                    {
                        // port in use or not allowed: the listener disposes itself when Start throws
                    }
                }
            }

            redirectUri = null;
            return null;
        }

        // HiDrive redirects the browser to the local listener, so the code arrives without copy and paste.
        private static async Task<string> ReceiveCodeAsync(HiDriveAuthenticator authenticator, AuthorizationScope scope, HttpListener listener, string redirectUri)
        {
            using (listener)
            {
                // state: the code must belong to this request, not to another local process calling the port
                var state = Guid.NewGuid().ToString("N");
                OpenBrowser(authenticator.GetAuthorizationCodeRequestUrl(scope, redirectUri) + "&state=" + state);
                Console.WriteLine("Please authorize in your browser. Waiting up to 5 minutes...");

                var contextTask = listener.GetContextAsync();
                if (await Task.WhenAny(contextTask, Task.Delay(TimeSpan.FromMinutes(5))) != contextTask)
                {
                    Console.WriteLine("Timed out. Please start again.");
                    Console.WriteLine("If the browser was redirected to a different address than " + redirectUri + ", your API key is not of type \"Native\".");
                    return null;
                }

                var context = await contextTask;
                var query = context.Request.QueryString;

                string error = null;
                if (!string.IsNullOrEmpty(query["error"]))
                    error = query["error_description"] ?? query["error"];
                else if (query["state"] != state)
                    error = "Invalid response (state doesn't match).";
                else if (string.IsNullOrEmpty(query["code"]))
                    error = "No authorization code received.";

                var message = error == null ? "Authorization successful." : "Authorization failed: " + error;
                SendPage(context.Response, message);
                Console.WriteLine(message);

                return error == null ? query["code"] : null;
            }
        }

        private static void SendPage(HttpListenerResponse response, string message)
        {
            var html = "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>HiDrive SDK</title></head>"
                       + "<body style=\"font-family: sans-serif; margin: 4em auto; max-width: 36em\"><h1>"
                       + WebUtility.HtmlEncode(message)
                       + "</h1><p>You can close this window and return to the console.</p></body></html>";
            var buffer = Encoding.UTF8.GetBytes(html);
            response.ContentType = "text/html; charset=utf-8";
            response.ContentLength64 = buffer.Length;
            response.OutputStream.Write(buffer, 0, buffer.Length);
            response.Close(); // send everything before the listener gets disposed
        }

        private static void OpenBrowser(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); // .NET Core no longer opens URLs by default
            }
            catch (Exception)
            {
                Console.WriteLine("Could not open the browser. Please open this URL manually:");
                Console.WriteLine(url);
            }
        }

        // .env lives next to the solution file, where the tests look for it.
        private static string GetDotEnvPath()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Kyrodan.HiDriveSdk.sln")))
                dir = dir.Parent;

            return Path.Combine(dir != null ? dir.FullName : Environment.CurrentDirectory, ".env");
        }

        // Same format as the tests read: KEY=VALUE, # comments, optional quotes.
        private static Dictionary<string, string> ReadDotEnv(string file)
        {
            var values = new Dictionary<string, string>();
            if (!File.Exists(file))
                return values;

            foreach (var rawLine in File.ReadAllLines(file))
            {
                var line = rawLine.Trim();
                var separator = line.IndexOf('=');
                if (line.StartsWith("#") || separator <= 0)
                    continue;

                var key = line.Substring(0, separator).Trim();
                if (!values.ContainsKey(key)) // first one wins, like in the tests
                    values[key] = line.Substring(separator + 1).Trim().Trim('"', '\'');
            }

            return values;
        }

        // Updates the three HiDrive entries in place and keeps all other lines.
        private static void WriteDotEnv(string outFile, string clientId, string clientSecret, string refreshToken)
        {
            var updates = new Dictionary<string, string>
            {
                { "HIDRIVE_CLIENTID", clientId },
                { "HIDRIVE_CLIENTSECRET", clientSecret },
                { "HIDRIVE_REFRESHTOKEN", refreshToken },
            };

            var lines = File.Exists(outFile)
                ? File.ReadAllLines(outFile).ToList()
                : new List<string> { "# HiDrive credentials for the live tests. Never commit this file." };

            for (var i = 0; i < lines.Count; i++)
            {
                var separator = lines[i].IndexOf('=');
                if (lines[i].TrimStart().StartsWith("#") || separator <= 0)
                    continue;

                var key = lines[i].Substring(0, separator).Trim();
                string value;
                if (updates.TryGetValue(key, out value))
                {
                    lines[i] = key + "=" + value;
                    updates.Remove(key);
                }
            }

            lines.AddRange(updates.Select(u => u.Key + "=" + u.Value));
            File.WriteAllLines(outFile, lines);
            Console.WriteLine("Successfully written " + outFile);
        }
    }
}
