using System;
using System.Collections.Generic;
using System.Linq;
using Kyrodan.HiDrive.Models;

namespace Kyrodan.HiDrive.Requests
{
    internal class DirectoryRequestBuilder : BaseRequestBuilder, IDirectoryRequestBuilder
    {
        public DirectoryRequestBuilder(string requestUrl, IBaseClient client)
            : base(requestUrl, client)
        {
        }

        public IRequest<DirectoryItem> Get(string path = null, string pid = null, IEnumerable<DirectoryMember> members = null, IEnumerable<string> fields = null, int? offset = null, int? limit = null,
            string snapshot = null)
        {
            var request = CreateGetRequest(this.RequestUrl, members, fields, offset, limit, snapshot);

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);

            return request;
        }

        public IRequest<DirectoryItem> GetHome(IEnumerable<DirectoryMember> members = null, IEnumerable<string> fields = null, int? offset = null, int? limit = null,
            string snapshot = null)
        {
            return CreateGetRequest(this.AppendSegmentToRequestUrl("home"), members, fields, offset, limit, snapshot);
        }

        public IRequest<DirectoryItem> Copy(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null,
            string snapshot = null)
        {
            return CreateTransferRequest<DirectoryItem>("copy", sourcePath, sourceId, destPath, destId, snapshot);
        }

        public IRequest<DirectoryItem> Move(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null)
        {
            return CreateTransferRequest<DirectoryItem>("move", sourcePath, sourceId, destPath, destId);
        }

        public IRequest<DirectoryItem> Rename(string path = null, string pid = null, string name = null)
        {
            return CreateRenameRequest<DirectoryItem>(path, pid, name);
        }

        public IRequest<DirectoryItem> Create(string path = null, string pid = null)
        {
            var request = new Request<DirectoryItem>(this.RequestUrl, this.Client) { Method = "POST" };

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);

            return request;
        }

        public IRequest Delete(string path = null, string pid = null, bool? isRecursive = null)
        {
            var request = new Request(this.RequestUrl, this.Client) { Method = "DELETE" };

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);
            if (isRecursive.HasValue) request.AddQueryOption("recursive", isRecursive.Value ? "true" : "false");

            return request;
        }

        private Request<DirectoryItem> CreateGetRequest(string url, IEnumerable<DirectoryMember> members, IEnumerable<string> fields, int? offset, int? limit, string snapshot)
        {
            // HiDrive only knows "limit=<offset>,<count>": an offset alone would be dropped and the listing start at 0
            if (offset != null && limit == null) throw new ArgumentException("offset requires limit.", "offset");

            var request = new Request<DirectoryItem>(url, this.Client);

            if (fields != null) request.AddQueryOption("fields", string.Join(",", fields));
            if (members != null) request.AddQueryOption("members", string.Join(",", members.Select(GetMemberString)));
            if (limit != null) request.AddQueryOption("limit", offset != null ? offset.Value + "," + limit.Value : limit.Value.ToString());
            request.AddQueryOption("snapshot", snapshot);

            return request;
        }

        private static string GetMemberString(DirectoryMember member)
        {
            switch (member)
            {
                case DirectoryMember.All:
                    return "all";
                case DirectoryMember.None:
                    return "none";
                case DirectoryMember.Directory:
                    return "dir";
                case DirectoryMember.File:
                    return "file";
                case DirectoryMember.Symlink:
                    return "symlink";
                default:
                    throw new NotImplementedException();
            }
        }
    }
}
