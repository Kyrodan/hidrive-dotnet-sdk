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

        public IReceiveStreamRequest Download(string path = null, string pid = null, string snapshot = null)
        {
            var request = new ReceiveStreamRequest(this.RequestUrl, this.Client);

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);
            request.AddQueryOption("snapshot", snapshot);

            return request;
        }

        public ISendStreamRequest<FileItem> Upload(string name, string dir = null, string dir_id = null, UploadMode mode = UploadMode.CreateOnly)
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

            request.AddQueryOption("name", name);
            request.AddQueryOption("dir", dir);
            request.AddQueryOption("dir_id", dir_id);

            return request;
        }

        public IRequest Delete(string path = null, string pid = null)
        {
            var request = new Request(this.RequestUrl, this.Client) { Method = "DELETE" };

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);

            return request;
        }

        public IRequest<FileItem> Copy(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null,
            string snapshot = null)
        {
            return CreateTransferRequest<FileItem>("copy", sourcePath, sourceId, destPath, destId, snapshot);
        }

        public IRequest<FileItem> Rename(string path = null, string pid = null, string name = null)
        {
            return CreateRenameRequest<FileItem>(path, pid, name);
        }

        public IRequest<FileItem> Move(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null)
        {
            return CreateTransferRequest<FileItem>("move", sourcePath, sourceId, destPath, destId);
        }
    }
}
