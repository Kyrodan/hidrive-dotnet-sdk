using System;

namespace Kyrodan.HiDrive.Requests
{
    public class BaseRequestBuilder
    {
        public IBaseClient Client { get; private set; }

        public string RequestUrl { get; internal set; }

        public BaseRequestBuilder(string requestUrl, IBaseClient client)
        {
            this.Client = client;
            this.RequestUrl = requestUrl;
        }

        public string AppendSegmentToRequestUrl(string urlSegment)
        {
            return string.Format("{0}/{1}", this.RequestUrl, urlSegment);
        }

        internal Request<T> CreateCopyRequest<T>(string sourcePath, string sourceId, string destPath, string destId, string snapshot,
            DateTime? snapshotTime, OnExist? onExist, DateTime? destParentModifiedTime, bool? preserveModifiedTime)
        {
            var request = CreateTransferRequest<T>("copy", sourcePath, sourceId, destPath, destId, onExist);

            request.AddQueryOption("snapshot", snapshot);
            request.AddQueryOption("snaptime", snapshotTime);
            request.AddQueryOption("dst_parent_mtime", destParentModifiedTime);
            request.AddQueryOption("preserve_mtime", preserveModifiedTime);

            return request;
        }

        internal Request<T> CreateMoveRequest<T>(string sourcePath, string sourceId, string destPath, string destId,
            OnExist? onExist, DateTime? sourceParentModifiedTime, DateTime? destParentModifiedTime)
        {
            var request = CreateTransferRequest<T>("move", sourcePath, sourceId, destPath, destId, onExist);

            request.AddQueryOption("src_parent_mtime", sourceParentModifiedTime);
            request.AddQueryOption("dst_parent_mtime", destParentModifiedTime);

            return request;
        }

        private Request<T> CreateTransferRequest<T>(string segment, string sourcePath, string sourceId, string destPath, string destId, OnExist? onExist)
        {
            if (destPath == null) throw new ArgumentNullException("destPath"); // dst is required by HiDrive, also together with dst_id

            var request = new Request<T>(this.AppendSegmentToRequestUrl(segment), this.Client) { Method = "POST" };

            request.AddQueryOption("src", sourcePath);
            request.AddQueryOption("src_id", sourceId);
            request.AddQueryOption("dst", destPath);
            request.AddQueryOption("dst_id", destId);
            request.AddQueryOption("on_exist", onExist);

            return request;
        }

        internal Request<T> CreateRenameRequest<T>(string path, string pid, string name, OnExist? onExist, DateTime? parentModifiedTime)
        {
            if (name == null) throw new ArgumentNullException("name");

            var request = new Request<T>(this.AppendSegmentToRequestUrl("rename"), this.Client) { Method = "POST" };

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);
            request.AddQueryOption("name", name);
            request.AddQueryOption("on_exist", onExist);
            request.AddQueryOption("parent_mtime", parentModifiedTime);

            return request;
        }
    }
}
