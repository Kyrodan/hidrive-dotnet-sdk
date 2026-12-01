namespace Kyrodan.HiDrive.Requests
{
    /// <summary>
    /// What HiDrive does when the destination already exists. Without it the request fails with 409 Conflict.
    /// </summary>
    public enum OnExist
    {
        /// <summary>Find another name for the new object.</summary>
        Autoname,

        /// <summary>Replace the existing object. Only for file copy, move and rename.</summary>
        Overwrite,
    }
}
