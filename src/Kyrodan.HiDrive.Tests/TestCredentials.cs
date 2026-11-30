using System;
using System.IO;

namespace Kyrodan.HiDrive.Tests
{
    // Credentials for the live HiDrive tests, read from the environment variables
    // HIDRIVE_CLIENTID, HIDRIVE_CLIENTSECRET and HIDRIVE_REFRESHTOKEN.
    // A .env file in the repository root fills in the ones that are not set.
    // Kyrodan.HiDrive.TestPreparation creates that file.
    internal static class TestCredentials
    {
        static TestCredentials()
        {
            LoadDotEnv();
        }

        public static string ClientId => Get("HIDRIVE_CLIENTID");
        public static string ClientSecret => Get("HIDRIVE_CLIENTSECRET");
        public static string RefreshToken => Get("HIDRIVE_REFRESHTOKEN");

        private static string Get(string name)
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(value))
                throw new InvalidOperationException($"{name} is not set. Set it as an environment variable or in a .env file in the repository root.");

            return value;
        }

        // Uses the first .env found walking up from the test binaries. Real environment variables win.
        private static void LoadDotEnv()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                var file = Path.Combine(dir.FullName, ".env");
                if (!File.Exists(file))
                    continue;

                foreach (var rawLine in File.ReadAllLines(file))
                {
                    var line = rawLine.Trim();
                    var separator = line.IndexOf('=');
                    if (line.StartsWith("#") || separator <= 0)
                        continue;

                    var key = line.Substring(0, separator).Trim();
                    var value = line.Substring(separator + 1).Trim().Trim('"', '\'');
                    if (Environment.GetEnvironmentVariable(key) == null)
                        Environment.SetEnvironmentVariable(key, value);
                }

                return;
            }
        }
    }
}
