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

        // copy and move of directories and files take the same parameters
        internal Request<T> CreateTransferRequest<T>(string segment, string sourcePath, string sourceId, string destPath, string destId, string snapshot = null)
        {
            var request = new Request<T>(this.AppendSegmentToRequestUrl(segment), this.Client) { Method = "POST" };

            request.AddQueryOption("src", sourcePath);
            request.AddQueryOption("src_id", sourceId);
            request.AddQueryOption("dst", destPath);
            request.AddQueryOption("dst_id", destId);
            request.AddQueryOption("snapshot", snapshot);

            return request;
        }

        internal Request<T> CreateRenameRequest<T>(string path, string pid, string name)
        {
            var request = new Request<T>(this.AppendSegmentToRequestUrl("rename"), this.Client) { Method = "POST" };

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);
            request.AddQueryOption("name", name);

            return request;
        }
    }
}
