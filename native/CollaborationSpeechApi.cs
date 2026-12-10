using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Windows.Forms;

namespace ClaudeCodeWorkbench
{
    internal sealed partial class ApiServer
    {
        private static readonly SemaphoreSlim SpeechGate = new SemaphoreSlim(1, 1);
        private static readonly object SpeechLock = new object();
        private static Process SpeechProcess;
        private static string SpeechRequestId = "";
        private static readonly System.Collections.Generic.Dictionary<string, DateTime> SpeechCancelled = new System.Collections.Generic.Dictionary<string, DateTime>();
        private string SpeechRoot { get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "runtimes", "speech"); } }
        private async Task SpeechApi(HttpListenerContext context, string path)
        {
            if (context.Request.HttpMethod == "GET" && path == "/api/speech/status")
            {
                var ready = File.Exists(Path.Combine(SpeechRoot, "transcribe.cjs")) && File.Exists(Path.Combine(SpeechRoot, "models", "model.int8.onnx")) && File.Exists(Path.Combine(SpeechRoot, "models", "tokens.txt")) && Directory.Exists(Path.Combine(SpeechRoot, "node_modules", "sherpa-onnx-node"));
                await WriteJsonAsync(context.Response, new JObject { ["ready"] = ready, ["location"] = "local", ["maxSeconds"] = 60, ["message"] = ready ? "本地语音识别已就绪，录音不上传云端" : "本地语音资源尚未安装，请运行随附的语音安装脚本" }); return;
            }
            if (context.Request.HttpMethod != "POST") { await NotFound(context.Response); return; }
            var body = JsonUtil.ObjectOrEmpty(await ReadBody(context.Request));
            var id = ((string)body["requestId"] ?? "").Trim();
            if (id.Length < 8 || id.Length > 100) throw new ArgumentException("语音请求标识无效");
            if (path == "/api/speech/cancel")
            {
                lock (SpeechLock)
                {
                    foreach (var old in SpeechCancelled.Where(x => x.Value < DateTime.UtcNow.AddMinutes(-3)).Select(x => x.Key).ToArray()) SpeechCancelled.Remove(old);
                    if (SpeechCancelled.Count >= 512) SpeechCancelled.Remove(SpeechCancelled.OrderBy(x => x.Value).First().Key);
                    SpeechCancelled[id] = DateTime.UtcNow;
                    if (SpeechRequestId == id && SpeechProcess != null) { try { if (!SpeechProcess.HasExited) SpeechProcess.Kill(); } catch (InvalidOperationException) { } }
                }
                await Ok(context.Response); return;
            }
            if (path != "/api/speech/transcribe") { await NotFound(context.Response); return; }
            var audio = (string)body["audio"] ?? "";
            if (audio.Length < 60 || audio.Length > 2560064) throw new ArgumentException("录音为空或超过 60 秒上限");
            if (!await SpeechGate.WaitAsync(0)) { await WriteJsonAsync(context.Response, new JObject { ["error"] = "另一段录音正在转写，请稍后再试" }, 409); return; }
            try
            {
                bool cancelled;
                lock (SpeechLock) cancelled = SpeechCancelled.Remove(id);
                if (cancelled) { await WriteJsonAsync(context.Response, new JObject { ["error"] = "录音已取消" }, 409); return; }
                var node = Path.Combine(SpeechRoot, "node.exe");
                var start = new ProcessStartInfo(File.Exists(node) ? node : "node.exe", "\"" + Path.Combine(SpeechRoot, "transcribe.cjs") + "\"") { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = SpeechRoot };
                using (var process = Process.Start(start))
                {
                    lock (SpeechLock) { SpeechProcess = process; SpeechRequestId = id; if (SpeechCancelled.Remove(id)) { try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { } } }
                    try
                    {
                        var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
                        await process.StandardInput.WriteAsync(new JObject { ["audio"] = audio }.ToString(Formatting.None)); process.StandardInput.Close();
                        if (!await Task.Run(() => process.WaitForExit(120000))) { try { process.Kill(); } catch { } throw new InvalidOperationException("本地语音识别超时，请缩短录音后重试"); }
                        var text = await output; await error;
                        if (process.ExitCode != 0) throw new InvalidOperationException("本地识别失败或已取消，请检查语音资源或重新录音");
                        await WriteJsonAsync(context.Response, JObject.Parse(text));
                    }
                    finally { lock (SpeechLock) { SpeechProcess = null; SpeechRequestId = ""; } }
                }
            }
            finally { SpeechGate.Release(); }
        }

        private async Task CollaborationApi(HttpListenerContext context)
        {
            var body = context.Request.HttpMethod == "POST" ? JsonUtil.ObjectOrEmpty(await ReadBody(context.Request)) : new JObject();
            var parent = SafeId((string)body["parentRunId"] ?? HttpQuery.Get(context.Request, "parentRunId") ?? "");
            var childId = SafeId((string)body["childRunId"] ?? HttpQuery.Get(context.Request, "childRunId") ?? "");
            var child = _eventStore.ListChildAgents(parent).OfType<JObject>().FirstOrDefault(c => (string)c["childRunId"] == childId);
            if (child == null) { await WriteJsonAsync(context.Response, new JObject { ["error"] = "子任务不属于当前父任务" }, 404); return; }
            if (context.Request.HttpMethod == "GET") { await PollChat(context, childId); return; }
            var action = (string)body["action"] ?? "";
            if (action == "stop") { await StopChat(context.Response, childId); return; }
            var prompt = ((string)body["prompt"] ?? "").Trim();
            if (action != "send" || prompt.Length == 0 || prompt.Length > 32000) throw new ArgumentException("请输入有效的子任务指令");
            var request = JsonUtil.Read(Path.Combine(AppPaths.Runs, childId, "request.json"), new JObject()) as JObject ?? new JObject();
            Job running;
            if (_jobs.TryGetValue(childId, out running) && running.IsActive) { await WriteJsonAsync(context.Response, new JObject { ["error"] = "该子任务正在执行，请先停止或等待完成，再继续对话" }, 409); return; }
            var harness = (string)request["workerHarness"] ?? "auto";
            if (!new[] { "auto", "claude", "codex" }.Contains(harness)) { await WriteJsonAsync(context.Response, new JObject { ["error"] = "该核心暂未开放子会话续接，可继续查看、重试或交接成果" }, 409); return; }
            var payload = new JObject { ["parentRunId"] = parent, ["childContinuationOf"] = childId, ["prompt"] = prompt, ["childName"] = request["childName"] ?? "协作子任务", ["sessionId"] = request["guiSessionId"] ?? request["sessionId"], ["claudeSessionId"] = request["claudeSessionId"], ["resume"] = true, ["requestId"] = (string)body["requestId"] ?? "child-continue:" + Guid.NewGuid().ToString("N") };
            using (var call = new HttpRequestMessage(HttpMethod.Post, BaseUrl + "api/chat/start"))
            {
                call.Headers.Add("X-Desktop-Secret", _secret); call.Headers.Add("X-Workbench-Protocol", ProtocolVersion.ToString()); call.Content = new StringContent(payload.ToString(Formatting.None), Encoding.UTF8, "application/json");
                using (var response = await Http.SendAsync(call)) { var result = await response.Content.ReadAsStringAsync(); await WriteJsonAsync(context.Response, JObject.Parse(result), (int)response.StatusCode); }
            }
        }
    }
}
