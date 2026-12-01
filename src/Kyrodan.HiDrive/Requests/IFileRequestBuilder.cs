using System;
using Kyrodan.HiDrive.Models;

namespace Kyrodan.HiDrive.Requests
{
    // Parameters as documented at https://api.hidrive.strato.com/2.1/static/apidoc/index.html
    // Timestamps: DateTimeKind.Unspecified counts as local time.
    public interface IFileRequestBuilder
    {
        /// <summary>GET /file</summary>
        /// <param name="snapshotTime">Look up the path in the latest snapshot older than or equal to this time. Not with snapshot or pid.</param>
        IReceiveStreamRequest Download(string path = null, string pid = null, string snapshot = null, DateTime? snapshotTime = null);

        /// <summary>POST /file (<see cref="UploadMode.CreateOnly"/>) or PUT /file (<see cref="UploadMode.CreateOrUpdate"/>)</summary>
        /// <param name="modifiedTime">mtime to set on the uploaded file.</param>
        /// <param name="parentModifiedTime">mtime to set on the parent directory.</param>
        /// <param name="onExist">Only <see cref="OnExist.Autoname"/> and only with <see cref="UploadMode.CreateOnly"/>.</param>
        ISendStreamRequest<FileItem> Upload(string name, string dir = null, string dir_id = null, UploadMode mode = UploadMode.CreateOnly,
            DateTime? modifiedTime = null, DateTime? parentModifiedTime = null, OnExist? onExist = null);

        /// <summary>DELETE /file</summary>
        IRequest Delete(string path = null, string pid = null, DateTime? parentModifiedTime = null);

        /// <summary>POST /file/copy</summary>
        IRequest<FileItem> Copy(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null, string snapshot = null,
            DateTime? snapshotTime = null, OnExist? onExist = null, DateTime? destParentModifiedTime = null, bool? preserveModifiedTime = null);

        /// <summary>POST /file/rename</summary>
        IRequest<FileItem> Rename(string path = null, string pid = null, string name = null, OnExist? onExist = null, DateTime? parentModifiedTime = null);

        /// <summary>POST /file/move</summary>
        IRequest<FileItem> Move(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null,
            OnExist? onExist = null, DateTime? sourceParentModifiedTime = null, DateTime? destParentModifiedTime = null);
    }
}
