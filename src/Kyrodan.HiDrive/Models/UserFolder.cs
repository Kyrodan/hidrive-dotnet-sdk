using System.Runtime.Serialization;

namespace Kyrodan.HiDrive.Models
{
    [DataContract]
    public class UserFolder
    {
        [DataMember(Name = "path")]
        public string Path { get; set; }

        [DataMember(Name = "id")]
        public string Id { get; set; }

        /// <summary>
        /// Recursive size of the home directory in bytes.
        /// </summary>
        [DataMember(Name = "size")]
        public long? Size { get; set; }
    }
}
