using System;
using Kyrodan.HiDrive.Models;

namespace Kyrodan.HiDrive.Requests
{
    internal class FileRequestBuilder : BaseRequestBuilder, IFileRequestBuilder
    {
        public FileRequestBuilder(string requestUrl, IBaseClient client)
            : base(requestUrl, client)
        {
        }

        public IReceiveStreamRequest Download(string path = null, string pid = null, string snapshot = null, DateTime? snapshotTime = null)
        {
            var request = new ReceiveStreamRequest(this.RequestUrl, this.Client);

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);
            request.AddQueryOption("snapshot", snapshot);
            request.AddQueryOption("snaptime", snapshotTime);

            return request;
        }

        public ISendStreamRequest<FileItem> Upload(string name, string dir = null, string dir_id = null, UploadMode mode = UploadMode.CreateOnly,
            DateTime? modifiedTime = null, DateTime? parentModifiedTime = null, OnExist? onExist = null)
        {
            if (name == null) throw new ArgumentNullException("name");

            var request = new SendStreamRequest<FileItem>(this.RequestUrl, this.Client);

            switch (mode)
            {
                case UploadMode.CreateOnly:
                    request.Method = "POST";
                    break;
                case UploadMode.CreateOrUpdate:
                    request.Method = "PUT";
                    break;
                default:
                    throw new NotImplementedException();
            }

            // HiDrive supports on_exist only for POST, and only "autoname"
            if (onExist != null && (mode != UploadMode.CreateOnly || onExist != OnExist.Autoname))
                throw new ArgumentException("Only OnExist.Autoname with UploadMode.CreateOnly is supported.", "onExist");

            request.AddQueryOption("name", name);
            request.AddQueryOption("dir", dir);
            request.AddQueryOption("dir_id", dir_id);
            request.AddQueryOption("mtime", modifiedTime);
            request.AddQueryOption("parent_mtime", parentModifiedTime);
            request.AddQueryOption("on_exist", onExist);

            return request;
        }

        public IRequest Delete(string path = null, string pid = null, DateTime? parentModifiedTime = null)
        {
            var request = new Request(this.RequestUrl, this.Client) { Method = "DELETE" };

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);
            request.AddQueryOption("parent_mtime", parentModifiedTime);

            return request;
        }

        public IRequest<FileItem> Copy(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null, string snapshot = null,
            DateTime? snapshotTime = null, OnExist? onExist = null, DateTime? destParentModifiedTime = null, bool? preserveModifiedTime = null)
        {
            return CreateCopyRequest<FileItem>(sourcePath, sourceId, destPath, destId, snapshot, snapshotTime, onExist, destParentModifiedTime, preserveModifiedTime);
        }

        public IRequest<FileItem> Rename(string path = null, string pid = null, string name = null, OnExist? onExist = null, DateTime? parentModifiedTime = null)
        {
            return CreateRenameRequest<FileItem>(path, pid, name, onExist, parentModifiedTime);
        }

        public IRequest<FileItem> Move(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null,
            OnExist? onExist = null, DateTime? sourceParentModifiedTime = null, DateTime? destParentModifiedTime = null)
        {
            return CreateMoveRequest<FileItem>(sourcePath, sourceId, destPath, destId, onExist, sourceParentModifiedTime, destParentModifiedTime);
        }
    }
}
