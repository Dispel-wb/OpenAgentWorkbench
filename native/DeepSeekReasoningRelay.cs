using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    internal static class DeepSeekReasoningRelay
    {
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate }) { Timeout = Timeout.InfiniteTimeSpan };
        private static readonly ConcurrentDictionary<string, ConcurrentDictionary<CancellationTokenSource, byte>> Active = new ConcurrentDictionary<string, ConcurrentDictionary<CancellationTokenSource, byte>>();
        public static bool Applies(JObject provider)
        {
            var text = provider?["text"] as JObject ?? provider;
            Uri uri;
            return text != null && (string)text["protocol"] == "anthropic" && Uri.TryCreate((string)text["sourceBaseUrl"] ?? (string)text["baseUrl"], UriKind.Absolute, out uri) && uri.Scheme == "https" && uri.Host.Equals("api.deepseek.com", StringComparison.OrdinalIgnoreCase) && uri.AbsolutePath.StartsWith("/anthropic", StringComparison.Ordinal);
        }
        public static JObject Prepare(JObject input, string effort)
        {
            if (!new[] { "off", "low", "high", "max" }.Contains(effort)) throw new ArgumentException("DeepSeek 支持关闭、低、高、最高思考档位，请重新选择");
            var output = (JObject)input.DeepClone();
            output["thinking"] = new JObject { ["type"] = effort == "off" ? "disabled" : "enabled" };
            var config = output["output_config"] as JObject ?? new JObject();
            config.Remove("effort");
            if (effort != "off") config["effort"] = effort;
            if (config.Count > 0) output["output_config"] = config; else output.Remove("output_config");
            return output;
        }
        public static void CancelRun(string run)
        {
            ConcurrentDictionary<CancellationTokenSource, byte> entries;
            if (Active.TryGetValue(run ?? "", out entries)) foreach (var source in entries.Keys) { try { source.Cancel(); } catch (ObjectDisposedException) { } }
        }
        public static async Task<JObject> Forward(HttpListenerContext context, JObject provider, string key, JObject input, string run, JObject request)
        {
            var effort = (string)request["effort"] ?? "high";
            var payload = Prepare(input, effort);
            var seconds = Math.Max(30, Math.Min(600, (int?)request["modelRequestTimeoutSeconds"] ?? 180));
            var entries = Active.GetOrAdd(run, _ => new ConcurrentDictionary<CancellationTokenSource, byte>());
            var started = DateTime.UtcNow;
            using (var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(seconds)))
            {
                entries[cancel] = 0;
                try
                {
                    JsonUtil.WriteAtomic(Path.Combine(AppPaths.Runs, run, "reasoning-profile.json"), new JObject { ["provider"] = "DeepSeek", ["effort"] = effort, ["wireThinking"] = payload["thinking"], ["wireEffort"] = payload["output_config"]?["effort"], ["requestTimeoutSeconds"] = seconds, ["budgetTokensApplied"] = false });
                    var text = provider["text"] as JObject;
                    using (var call = new HttpRequestMessage(HttpMethod.Post, OpenAiAdapter.Endpoint((string)text["baseUrl"], "/v1/messages")))
                    {
                        OpenAiAdapter.ApplyAuth(call, key, (string)provider["authStyle"] == "x-api-key" ? "x-api-key" : "bearer");
                        foreach (var header in new[] { "anthropic-version", "anthropic-beta", "User-Agent" })
                        { var value = context.Request.Headers[header]; if (!string.IsNullOrWhiteSpace(value)) call.Headers.TryAddWithoutValidation(header, value); }
                        call.Content = new StringContent(payload.ToString(Formatting.None), Encoding.UTF8, "application/json");
                        using (var response = await Client.SendAsync(call, HttpCompletionOption.ResponseHeadersRead, cancel.Token))
                        {
                            context.Response.StatusCode = (int)response.StatusCode;
                            context.Response.ContentType = response.Content.Headers.ContentType?.ToString() ?? "application/json";
                            context.Response.SendChunked = true;
                            using (var stream = await response.Content.ReadAsStreamAsync())
                            {
                                var buffer = new byte[8192]; int length;
                                while ((length = await stream.ReadAsync(buffer, 0, buffer.Length, cancel.Token)) > 0)
                                { await context.Response.OutputStream.WriteAsync(buffer, 0, length, cancel.Token); await context.Response.OutputStream.FlushAsync(cancel.Token); }
                            }
                        }
                    }
                    return null;
                }
                catch (Exception error)
                {
                    var timeout = (DateTime.UtcNow - started).TotalSeconds >= seconds - 1;
                    var message = timeout ? "本次模型请求超过 " + seconds + " 秒，请降低思考档位或分步生成；没有自动重试。" : cancel.IsCancellationRequested ? "任务已由用户停止" : "DeepSeek 请求中断：" + SecretRedactor.Redact(error.Message);
                    return new JObject { ["error"] = new JObject { ["message"] = message, ["type"] = timeout ? "model_request_timeout" : "upstream_interrupted" } };
                }
                finally { byte ignored; entries.TryRemove(cancel, out ignored); if (entries.IsEmpty) { ConcurrentDictionary<CancellationTokenSource, byte> removed; Active.TryRemove(run, out removed); } }
            }
        }
    }
}
