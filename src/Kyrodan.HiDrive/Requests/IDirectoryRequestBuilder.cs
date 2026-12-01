using System;
using System.Collections.Generic;
using Kyrodan.HiDrive.Models;

namespace Kyrodan.HiDrive.Requests
{
    // Parameters as documented at https://api.hidrive.strato.com/2.1/static/apidoc/index.html
    // Timestamps: DateTimeKind.Unspecified counts as local time.
    public interface IDirectoryRequestBuilder
    {
        /// <summary>
        /// GET /dir. Without <paramref name="limit"/> HiDrive returns at most 5000 members:
        /// compare <see cref="DirectoryBaseItem.NumberOfMembers"/> and request more with <paramref name="offset"/>.
        /// </summary>
        /// <param name="offset">First member to return. Without <paramref name="limit"/> as many members as HiDrive allows are returned.</param>
        /// <param name="sort">Comma-separated: name, category, mtime, type, size, "-" prefix for descending, or none. Default name.</param>
        /// <param name="sortLanguage">Locale for sorting names: de_DE (default), en_US or sv_SE.</param>
        /// <param name="snapshotTime">Look up the path in the latest snapshot older than or equal to this time. Not with snapshot or pid.</param>
        IRequest<DirectoryItem> Get(string path = null, string pid = null, IEnumerable<DirectoryMember> members = null, IEnumerable<string> fields = null, int? offset = null, int? limit = null,
            string snapshot = null, DateTime? snapshotTime = null, string sort = null, string sortLanguage = null);

        /// <summary>POST /dir</summary>
        /// <param name="modifiedTime">mtime to set on the new directory.</param>
        /// <param name="parentModifiedTime">mtime to set on the parent directory.</param>
        IRequest<DirectoryItem> Create(string path, string pid = null, OnExist? onExist = null, DateTime? modifiedTime = null, DateTime? parentModifiedTime = null);

        /// <summary>DELETE /dir</summary>
        IRequest Delete(string path = null, string pid = null, bool? isRecursive = null, DateTime? parentModifiedTime = null);

        /// <summary>GET /dir/home. Same limits as <see cref="Get"/>.</summary>
        IRequest<DirectoryItem> GetHome(IEnumerable<DirectoryMember> members = null, IEnumerable<string> fields = null, int? offset = null, int? limit = null, string snapshot = null,
            DateTime? snapshotTime = null, string sort = null);

        /// <summary>POST /dir/copy. <see cref="OnExist.Overwrite"/> is not supported for directories.</summary>
        IRequest<DirectoryItem> Copy(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null, string snapshot = null,
            DateTime? snapshotTime = null, OnExist? onExist = null, DateTime? destParentModifiedTime = null, bool? preserveModifiedTime = null);

        /// <summary>POST /dir/move. <see cref="OnExist.Overwrite"/> is not supported for directories.</summary>
        IRequest<DirectoryItem> Move(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null,
            OnExist? onExist = null, DateTime? sourceParentModifiedTime = null, DateTime? destParentModifiedTime = null);

        /// <summary>POST /dir/rename. <see cref="OnExist.Overwrite"/> is not supported for directories.</summary>
        IRequest<DirectoryItem> Rename(string path = null, string pid = null, string name = null, OnExist? onExist = null, DateTime? parentModifiedTime = null);
    }
}
