using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TIAgentAI
{
    /// <summary>Cliente HTTP/SSE contra el gateway local (solo 127.0.0.1).</summary>
    internal sealed class GatewayClient : IDisposable
    {
        private readonly HttpClient _http;
        private readonly string _baseUrl;

        public GatewayClient(string baseUrl)
        {
            _baseUrl = (baseUrl ?? "http://127.0.0.1:47821").TrimEnd('/') + "/";
            HttpClientHandler handler = new HttpClientHandler();
            handler.UseProxy = false;
            handler.AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate;
            _http = new HttpClient(handler);
            _http.BaseAddress = new Uri(_baseUrl);
            _http.Timeout = TimeSpan.FromMinutes(20);
        }

        public string BaseUrl { get { return _baseUrl; } }

        public async Task<bool> IsHealthyAsync(int timeoutMs)
        {
            try
            {
                using (CancellationTokenSource cts = new CancellationTokenSource(timeoutMs))
                {
                    HttpResponseMessage resp = await _http.GetAsync("api/health", cts.Token).ConfigureAwait(false);
                    return resp.IsSuccessStatusCode;
                }
            }
            catch
            {
                return false;
            }
        }

        public async Task<Dictionary<string, object>> GetConfigAsync()
        {
            HttpResponseMessage resp = await _http.GetAsync("api/config").ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) throw new Exception(ErrorMessage(resp, body));
            return JsonUtil.ParseObject(body);
        }

        public async Task<Dictionary<string, object>> GetTemplatesAsync()
        {
            HttpResponseMessage resp = await _http.GetAsync("api/templates").ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) throw new Exception(ErrorMessage(resp, body));
            return JsonUtil.ParseObject(body);
        }

        public async Task<Dictionary<string, object>> PostContextIndexAsync()
        {
            return await PostJsonAsync("api/context/index", new Dictionary<string, object>()).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, object>> GetChatHistoryAsync()
        {
            HttpResponseMessage resp = await _http.GetAsync("api/chat-history").ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) throw new Exception(ErrorMessage(resp, body));
            return JsonUtil.ParseObject(body);
        }

        public async Task<Dictionary<string, object>> GetAuditLogAsync(int limit)
        {
            HttpResponseMessage resp = await _http.GetAsync("api/audit-log?limit=" + Math.Max(1, Math.Min(500, limit))).ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) throw new Exception(ErrorMessage(resp, body));
            return JsonUtil.ParseObject(body);
        }

        public async Task<Dictionary<string, object>> GetGitInfoAsync()
        {
            HttpResponseMessage resp = await _http.GetAsync("api/git/info").ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) throw new Exception(ErrorMessage(resp, body));
            return JsonUtil.ParseObject(body);
        }

        public async Task<Dictionary<string, object>> PostGitExportAsync(string softwarePath, string repoPath, string subdir, bool stage, bool commit, string message)
        {
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["softwarePath"] = softwarePath ?? "";
            body["repoPath"] = repoPath ?? "";
            body["subdir"] = subdir ?? "";
            body["stage"] = stage;
            body["commit"] = commit;
            body["message"] = message ?? "";
            return await PostJsonAsync("api/git/export", body).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, object>> PostTemplatePreviewAsync(string id, Dictionary<string, object> parameters, string softwarePath)
        {
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["id"] = id;
            body["params"] = parameters ?? new Dictionary<string, object>();
            body["softwarePath"] = softwarePath ?? "";
            return await PostJsonAsync("api/templates/preview", body).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, object>> PostTemplateApplyAsync(string id, Dictionary<string, object> parameters, string softwarePath)
        {
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["id"] = id;
            body["params"] = parameters ?? new Dictionary<string, object>();
            body["softwarePath"] = softwarePath ?? "";
            return await PostJsonAsync("api/templates/apply", body).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, object>> PostSettingsAsync(Dictionary<string, object> payload)
        {
            return await PostJsonAsync("api/settings", payload).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, object>> PostModeAsync(string mode)
        {
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["mode"] = mode;
            body["allowWrite"] = mode != "read";
            return await PostJsonAsync("api/mode", body).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, object>> PostResetAsync()
        {
            return await PostJsonAsync("api/reset", new Dictionary<string, object>()).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, object>> PostRollbackAsync(string id)
        {
            Dictionary<string, object> body = new Dictionary<string, object>();
            if (!string.IsNullOrWhiteSpace(id)) body["id"] = id;
            return await PostJsonAsync("api/rollback", body).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, object>> PostAuditAsync()
        {
            return await PostJsonAsync("api/audit", new Dictionary<string, object>()).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, object>> PostDocumentationAsync(string format)
        {
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["format"] = format ?? "md";
            return await PostJsonAsync("api/documentation", body).ConfigureAwait(false);
        }

        public async Task<Dictionary<string, object>> PostApprovalAsync(string id, bool allow, bool remember)
        {
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["id"] = id;
            body["allow"] = allow;
            body["remember"] = remember;
            return await PostJsonAsync("api/approval", body).ConfigureAwait(false);
        }

        private async Task<Dictionary<string, object>> PostJsonAsync(string path, Dictionary<string, object> body)
        {
            string json = JsonUtil.ToJson(body ?? new Dictionary<string, object>());
            StringContent content = new StringContent(json, Encoding.UTF8, "application/json");
            HttpResponseMessage resp = await _http.PostAsync(path, content).ConfigureAwait(false);
            string text = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) throw new Exception(ErrorMessage(resp, text));
            if (string.IsNullOrWhiteSpace(text)) return new Dictionary<string, object>();
            return JsonUtil.ParseObject(text);
        }

        public async Task<HttpResponseMessage> StartChatAsync(string message, string provider, string model, CancellationToken token)
        {
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["message"] = message;
            body["provider"] = provider;
            body["model"] = model;
            string json = JsonUtil.ToJson(body);
            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "api/chat");
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            request.Headers.Accept.ParseAdd("text/event-stream");
            return await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        }

        public static string ErrorMessage(HttpResponseMessage resp, string body)
        {
            try
            {
                Dictionary<string, object> d = JsonUtil.ParseObject(body);
                string msg = JsonUtil.Str(d, "error", "");
                if (!string.IsNullOrWhiteSpace(msg)) return msg;
            }
            catch
            {
            }
            int code = resp == null ? 0 : (int)resp.StatusCode;
            string text = (body ?? "").Trim();
            if (text.Length > 500) text = text.Substring(0, 500);
            return "El gateway respondió HTTP " + code + (text.Length > 0 ? ": " + text : ".");
        }

        public void Dispose()
        {
            try { _http.Dispose(); } catch { }
        }
    }
}
