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
            string snapshot = null, DateTime? snapshotTime = null, string sort = null, string sortLanguage = null)
        {
            var request = CreateGetRequest(this.RequestUrl, members, fields, offset, limit, snapshot, snapshotTime, sort);

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);
            request.AddQueryOption("sort_lang", sortLanguage);

            return request;
        }

        public IRequest<DirectoryItem> GetHome(IEnumerable<DirectoryMember> members = null, IEnumerable<string> fields = null, int? offset = null, int? limit = null,
            string snapshot = null, DateTime? snapshotTime = null, string sort = null)
        {
            return CreateGetRequest(this.AppendSegmentToRequestUrl("home"), members, fields, offset, limit, snapshot, snapshotTime, sort);
        }

        public IRequest<DirectoryItem> Copy(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null, string snapshot = null,
            DateTime? snapshotTime = null, OnExist? onExist = null, DateTime? destParentModifiedTime = null, bool? preserveModifiedTime = null)
        {
            return CreateCopyRequest<DirectoryItem>(sourcePath, sourceId, destPath, destId, snapshot, snapshotTime, onExist, destParentModifiedTime, preserveModifiedTime);
        }

        public IRequest<DirectoryItem> Move(string sourcePath = null, string sourceId = null, string destPath = null, string destId = null,
            OnExist? onExist = null, DateTime? sourceParentModifiedTime = null, DateTime? destParentModifiedTime = null)
        {
            return CreateMoveRequest<DirectoryItem>(sourcePath, sourceId, destPath, destId, onExist, sourceParentModifiedTime, destParentModifiedTime);
        }

        public IRequest<DirectoryItem> Rename(string path = null, string pid = null, string name = null, OnExist? onExist = null, DateTime? parentModifiedTime = null)
        {
            return CreateRenameRequest<DirectoryItem>(path, pid, name, onExist, parentModifiedTime);
        }

        public IRequest<DirectoryItem> Create(string path, string pid = null, OnExist? onExist = null, DateTime? modifiedTime = null, DateTime? parentModifiedTime = null)
        {
            if (path == null) throw new ArgumentNullException("path");

            var request = new Request<DirectoryItem>(this.RequestUrl, this.Client) { Method = "POST" };

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);
            request.AddQueryOption("on_exist", onExist);
            request.AddQueryOption("mtime", modifiedTime);
            request.AddQueryOption("parent_mtime", parentModifiedTime);

            return request;
        }

        public IRequest Delete(string path = null, string pid = null, bool? isRecursive = null, DateTime? parentModifiedTime = null)
        {
            var request = new Request(this.RequestUrl, this.Client) { Method = "DELETE" };

            request.AddQueryOption("path", path);
            request.AddQueryOption("pid", pid);
            request.AddQueryOption("recursive", isRecursive);
            request.AddQueryOption("parent_mtime", parentModifiedTime);

            return request;
        }

        private Request<DirectoryItem> CreateGetRequest(string url, IEnumerable<DirectoryMember> members, IEnumerable<string> fields, int? offset, int? limit,
            string snapshot, DateTime? snapshotTime, string sort)
        {
            var request = new Request<DirectoryItem>(url, this.Client);

            if (fields != null) request.AddQueryOption("fields", string.Join(",", fields));
            if (members != null) request.AddQueryOption("members", string.Join(",", members.Select(GetMemberString)));
            // HiDrive only knows "limit=<offset>,<count>"; count 0 means as many as HiDrive allows
            if (offset != null) request.AddQueryOption("limit", offset.Value + "," + (limit ?? 0));
            else if (limit != null) request.AddQueryOption("limit", limit.Value.ToString());
            request.AddQueryOption("snapshot", snapshot);
            request.AddQueryOption("snaptime", snapshotTime);
            request.AddQueryOption("sort", sort);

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
