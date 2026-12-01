using System.Collections.Generic;
using System.Runtime.Serialization;

namespace Kyrodan.HiDrive.Models
{
    /// <summary>
    /// Image data HiDrive returns for image files.
    /// </summary>
    [DataContract]
    public class ImageInfo
    {
        [DataMember(Name = "width")]
        public int? Width { get; set; }

        [DataMember(Name = "height")]
        public int? Height { get; set; }

        /// <summary>
        /// Selected EXIF values as HiDrive returns them, e.g. "ImageWidth" or "XResolution". HiDrive documents no fixed set of keys.
        /// </summary>
        [DataMember(Name = "exif")]
        public IDictionary<string, object> Exif { get; set; }
    }
}
