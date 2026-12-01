using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Kyrodan.HiDrive.Requests
{
    public class BaseRequest
    {
        public IBaseClient Client { get; private set; }

        public string RequestUrl { get; protected set; }

        /// <summary>
        /// Query parameters, unescaped: they are escaped when the URL is built.
        /// </summary>
        public IList<KeyValuePair<string, string>> QueryOptions { get; protected set; }

        public string Method { get; internal set; }

        public BaseRequest(string requestUrl, IBaseClient client)
        {
            this.RequestUrl = requestUrl;
            this.Client = client;

            this.Method = "GET";
            this.QueryOptions = new List<KeyValuePair<string, string>>();
        }

        public HttpRequestMessage GetHttpRequestMessage()
        {
            return new HttpRequestMessage(new HttpMethod(this.Method), string.Concat(this.RequestUrl, this.BuildQueryString()));
        }

        internal string BuildQueryString()
        {
            if (this.QueryOptions.Count == 0) return "";

            return "?" + string.Join("&", this.QueryOptions.Select(o => Uri.EscapeDataString(o.Key) + "=" + Uri.EscapeDataString(o.Value)));
        }

        internal void AddQueryOption(string name, string value)
        {
            if (value != null) this.QueryOptions.Add(new KeyValuePair<string, string>(name, value));
        }

        internal void AddQueryOption(string name, bool? value)
        {
            if (value.HasValue) AddQueryOption(name, value.Value ? "true" : "false");
        }

        // HiDrive timestamps are Unix seconds. DateTimeKind.Unspecified counts as local time, like DateTime.ToUniversalTime does.
        internal void AddQueryOption(string name, DateTime? value)
        {
            if (value.HasValue)
                AddQueryOption(name, ((long)(value.Value.ToUniversalTime() - UnixEpoch).TotalSeconds).ToString(CultureInfo.InvariantCulture));
        }

        internal void AddQueryOption(string name, OnExist? value)
        {
            if (value.HasValue) AddQueryOption(name, value.Value == OnExist.Overwrite ? "overwrite" : "autoname");
        }

        private static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public async Task SendAsync(Stream content, CancellationToken cancellationToken,
            HttpCompletionOption completionOption = HttpCompletionOption.ResponseContentRead)
        {
            using (var response = await this.SendRequestAsync(content, cancellationToken, completionOption).ConfigureAwait(false))
            {
                if (!response.IsSuccessStatusCode)
                    throw await CreateServiceExceptionAsync(response).ConfigureAwait(false);
            }
        }

        public async Task<T> SendAsync<T>(Stream content, CancellationToken cancellationToken,
            HttpCompletionOption completionOption = HttpCompletionOption.ResponseContentRead)
        {
            using (var response = await this.SendRequestAsync(content, cancellationToken, completionOption).ConfigureAwait(false))
            {
                if (!response.IsSuccessStatusCode)
                    throw await CreateServiceExceptionAsync(response).ConfigureAwait(false);

                if (response.Content == null)
                    return default(T);

                var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return JsonConvert.DeserializeObject<T>(responseString);
            }
        }

        public async Task<Stream> SendStreamAsync(Stream content, CancellationToken cancellationToken,
            HttpCompletionOption completionOption = HttpCompletionOption.ResponseContentRead)
        {
            var response = await this.SendRequestAsync(content, cancellationToken, completionOption).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.OK)
                return await response.Content.ReadAsStreamAsync().ConfigureAwait(false);

            using (response)
                throw await CreateServiceExceptionAsync(response).ConfigureAwait(false);
        }

        // Bodies that are not JSON (e.g. an HTML page from a proxy) or empty keep the status code.
        private static async Task<ServiceException> CreateServiceExceptionAsync(HttpResponseMessage response)
        {
            var responseString = response.Content != null
                ? await response.Content.ReadAsStringAsync().ConfigureAwait(false)
                : null;

            ServiceError error = null;
            try
            {
                error = JsonConvert.DeserializeObject<ServiceError>(responseString ?? "");
            }
            catch (JsonException)
            {
            }

            return new ServiceException(error ?? new ServiceError { Code = ((int)response.StatusCode).ToString(), Message = responseString });
        }

        private async Task<HttpResponseMessage> SendRequestAsync(Stream content, CancellationToken cancellationToken, HttpCompletionOption completionOption)
        {
            if (string.IsNullOrEmpty(this.RequestUrl))
            {
                throw new ServiceException(
                    new ServiceError
                    {
                        Code = "invalidRequest",
                        Message = "Request URL is required to send a request.",
                    });
            }

            using (var request = this.GetHttpRequestMessage())
            {
                await this.Client.AuthenticateRequestAsync(request).ConfigureAwait(false);

                if (content != null)
                    request.Content = new StreamContent(content);

                return await this.Client.SendAsync(request, completionOption, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
