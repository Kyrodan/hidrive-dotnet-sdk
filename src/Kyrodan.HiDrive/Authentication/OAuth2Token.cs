using System;
using System.Runtime.Serialization;

namespace Kyrodan.HiDrive.Authentication
{
    [DataContract]
    public class OAuth2Token
    {
        public OAuth2Token()
        {
            this.CreatedAt = DateTime.UtcNow;
        }

        [DataMember(Name = "access_token")]
        public string AccessToken { get; set; }

        [DataMember(Name = "expires_in")]
        public int? ExpiresIn { get; set; }

        [DataMember(Name = "token_type")]
        public string TokenType { get; set; }

        [DataMember(Name = "refresh_token")]
        public string RefreshToken { get; set; }

        [DataMember(Name = "userid")]
        public string UserId { get; set; }

        [DataMember(Name = "alias")]
        public string Alias { get; set; }

        /// <summary>Granted scope, e.g. "rw,user".</summary>
        [DataMember(Name = "scope")]
        public string Scope { get; set; }

        /// <summary>
        /// Time the token was received, in UTC.
        /// </summary>
        public DateTime CreatedAt { get; private set; }

        /// <summary>
        /// True while the token is valid for at least one more minute.
        /// </summary>
        public bool IsValid
        {
            get
            {
                return ExpiresIn.HasValue
                       && CreatedAt.AddSeconds(ExpiresIn.Value) - DateTime.UtcNow > TimeSpan.FromMinutes(1);
            }
        }
    }
}
