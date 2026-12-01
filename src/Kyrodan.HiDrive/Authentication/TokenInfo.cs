using System.Runtime.Serialization;

namespace Kyrodan.HiDrive.Authentication
{
    /// <summary>
    /// Result of <see cref="IHiDriveAuthenticator.GetTokenInfoAsync"/>.
    /// </summary>
    [DataContract]
    public class TokenInfo
    {
        /// <summary>Seconds until the access token expires.</summary>
        [DataMember(Name = "expires_in")]
        public int? ExpiresIn { get; set; }

        [DataMember(Name = "client_id")]
        public string ClientId { get; set; }

        [DataMember(Name = "alias")]
        public string Alias { get; set; }

        [DataMember(Name = "scope")]
        public string Scope { get; set; }
    }
}
