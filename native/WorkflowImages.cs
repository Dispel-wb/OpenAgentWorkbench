using System;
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
    internal sealed partial class ApiServer
    {
        private readonly object _imageGrantGate = new object();

        private void ConfigureWorkflowImages(JObject request, JObject payload, string runDir, string runId)
        {
            var choice = payload["imageWorkflow"] as JObject;
            if ((bool?)choice?["enabled"] != true) return;
            var core = AgentWorkerSdk.SelectedHarness(request);
            if (!new[] { "api", "claude", "codex" }.Contains(core)) throw new ArgumentException("当前核心尚未接入对话生图，请选择直接使用 API、Claude Code 或 Codex。");
            if (!new[] { "edit", "agent", "full" }.Contains((string)request["permissionMode"])) throw new ArgumentException("对话生图需要工作区编辑权限；不会自动提升只读权限。");
            var provider = _providers.Get((string)choice["providerId"] ?? "");
            var model = (string)choice["model"] ?? "";
            if ((bool?)provider?["image"]?["enabled"] != true || !(provider["image"]["models"] as JArray ?? new JArray()).Values<string>().Contains(model)) throw new ArgumentException("请先配置并选择可用的生图模型。");
            var path = Path.Combine(runDir, "workflow-image.json");
            if (File.Exists(path)) throw new InvalidOperationException("生图授权已经存在，不能覆盖调用额度。");
            var token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
            var grant = new JObject { ["runId"] = runId, ["providerId"] = provider["id"], ["model"] = model,
                ["limit"] = Math.Max(1, Math.Min(4, (int?)choice["maxImages"] ?? 1)), ["used"] = 0,
                ["tokenProtected"] = SecretStore.Protect(token), ["requests"] = new JObject() };
            JsonUtil.WriteAtomic(path, grant);
            var config = new JObject { ["url"] = BaseUrl.TrimEnd('/') + "/api/workflow/image/generate", ["runId"] = runId, ["tokenProtected"] = grant["tokenProtected"] };
            var configPath = Path.Combine(runDir, "workflow-image-client.json"); JsonUtil.WriteAtomic(configPath, config);
            request["imageWorkflowConfig"] = configPath;
            var server = new JObject { ["command"] = System.Windows.Forms.Application.ExecutablePath, ["args"] = new JArray("--workflow-image-mcp", configPath) };
            request["workflowImageMcp"] = server;
            if (core == "claude")
            {
                var file = Path.Combine(runDir, "workflow-image.mcp.json");
                JsonUtil.WriteAtomic(file, new JObject { ["mcpServers"] = new JObject { ["workbench_images"] = server } });
                var configs = request["mcpConfigs"] as JArray ?? new JArray(); configs.Add(file); request["mcpConfigs"] = configs;
                var allowed = request["allowedTools"] as JArray ?? new JArray(); allowed.Add("mcp__workbench_images__generate_image"); request["allowedTools"] = allowed;
            }
        }

        private async Task WorkflowGenerateImage(HttpListenerContext context)
        {
            try
            {
                var runId = context.Request.Headers["X-Workflow-Run"] ?? "";
                Job parent;
                if (SafeId(runId) != runId || !_jobs.TryGetValue(runId, out parent) || parent.Kind != "chat" || !parent.IsActive) throw new InvalidOperationException("原任务已结束或授权无效。");
                var path = Path.Combine(AppPaths.Runs, runId, "workflow-image.json");
                var grant = JsonUtil.Read(path, new JObject()) as JObject ?? new JObject();
                if (string.IsNullOrEmpty((string)grant["tokenProtected"]) || !ConstantEquals(SecretStore.Unprotect((string)grant["tokenProtected"]), context.Request.Headers["X-Workflow-Token"] ?? "")) throw new InvalidOperationException("生图授权无效。");
                var input = JsonUtil.ObjectOrEmpty(await ReadBody(context.Request));
                var key = (string)input["requestId"] ?? ""; var prompt = ((string)input["prompt"] ?? "").Trim(); var size = (string)input["size"] ?? "1024x1024";
                if (key.Length < 1 || key.Length > 128 || prompt.Length < 1 || prompt.Length > 16000 || !new[] { "1024x1024", "1536x1024", "1024x1536" }.Contains(size)) throw new ArgumentException("图片描述、尺寸或请求编号无效。");
                var fingerprint = Sha256Text(prompt + "\n" + size);
                lock (_imageGrantGate)
                {
                    grant = (JObject)JsonUtil.Read(path, new JObject());
                    var requests = grant["requests"] as JObject ?? new JObject();
                    var prior = requests[key] as JObject;
                    if (prior != null)
                    {
                        if ((string)prior["fingerprint"] != fingerprint) throw new ArgumentException("同一请求编号不能用于不同图片。");
                        if (prior["result"] != null) { context.Response.StatusCode = 200; }
                        else throw new InvalidOperationException("该请求已提交，状态尚未确认；不会重复生成。");
                    }
                    else
                    {
                        if (requests.Properties().Any(item => (string)item.Value["state"] == "submitted")) throw new InvalidOperationException("已有图片请求尚未确认结果，不会再次提交。请先核对原请求。");
                        if ((int?)grant["used"] >= (int?)grant["limit"]) throw new InvalidOperationException("本任务的生图额度已用完。");
                        requests[key] = new JObject { ["fingerprint"] = fingerprint, ["state"] = "submitted" };
                        grant["requests"] = requests; grant["used"] = ((int?)grant["used"] ?? 0) + 1; JsonUtil.WriteAtomic(path, grant);
                    }
                }
                var stored = grant["requests"]?[key]?["result"];
                if (stored != null) { await WriteJsonAsync(context.Response, stored); return; }
                if (IsUpdateMaintenance) throw new InvalidOperationException("正在更新，不能生成图片。");
                var provider = _providers.Get((string)grant["providerId"]); var model = (string)grant["model"];
                if ((bool?)provider?["image"]?["enabled"] != true || !(provider["image"]["models"] as JArray ?? new JArray()).Values<string>().Contains(model)) throw new InvalidOperationException("生图配置已变更，请重新授权。");
                var image = Job.Image(Guid.NewGuid().ToString()); image.WorkflowImage = true; image.SessionId = parent.SessionId; image.Workspace = parent.Workspace; image.Model = model;
                _jobs[image.Id] = image; _eventStore.UpsertRun(image.Id, parent.SessionId, "workflow-image:" + parent.Id + ":" + key, model, image.Workspace, JobStates.Running, 0);
                _eventStore.RecordContext(parent.Id, parent.SessionId, "image-tool", "生成图片", prompt, new JObject { ["childRunId"] = image.Id });
                using (parent.Cancellation.Token.Register(() => { image.Cancellation.Cancel(); lock (image.StateGate) { image.IsActive = false; image.State = JobStates.Cancelled; } _eventStore.UpdateRunState(image.Id, JobStates.Cancelled, 0, "{}"); })) await RunImageAsync(image, provider, model, prompt, prompt, size);
                parent.Cancellation.Token.ThrowIfCancellationRequested();
                if (!parent.IsActive || image.State != JobStates.Completed || string.IsNullOrEmpty(image.OutputImage)) throw new InvalidOperationException(image.Error ?? "图片生成未完成，不能自动重试。");
                var folder = Path.Combine(parent.Workspace, "generated-images");
                DirectApiWorker.ValidatePath(parent.Workspace, folder); Directory.CreateDirectory(folder);
                var target = Path.Combine(folder, image.Id.Replace("-", "") + Path.GetExtension(image.OutputImage));
                DirectApiWorker.ValidatePath(parent.Workspace, target); File.Copy(image.OutputImage, target, false);
                var result = new JObject { ["artifactId"] = image.Id, ["path"] = target, ["relativePath"] = target.Substring(parent.Workspace.TrimEnd(Path.DirectorySeparatorChar).Length + 1).Replace('\\', '/'), ["mimeType"] = GuessMimeType(target), ["model"] = model, ["providerName"] = provider["name"], ["state"] = "completed" };
                _eventStore.RecordArtifact(parent.SessionId, parent.Id, "workflow-image", target, GuessMimeType(target), new JObject { ["childRunId"] = image.Id });
                lock (_imageGrantGate) { grant = (JObject)JsonUtil.Read(path, new JObject()); grant["requests"][key]["result"] = result; grant["requests"][key]["state"] = "completed"; JsonUtil.WriteAtomic(path, grant); }
                await WriteJsonAsync(context.Response, result);
            }
            catch (Exception error) { await WriteJsonAsync(context.Response, new JObject { ["error"] = SecretRedactor.Redact(error.Message) }, 400); }
        }
    }

    internal static class WorkflowImageMcp
    {
        internal static JObject Generate(string configPath, JObject input)
        {
            var config = (JObject)JsonUtil.Read(configPath, new JObject());
            var url = new Uri((string)config["url"]);
            if (!url.IsLoopback || url.Scheme != "http" || url.AbsolutePath != "/api/workflow/image/generate") throw new InvalidDataException("无效的本机生图地址。");
            using (var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromMinutes(11) })
            using (var request = new HttpRequestMessage(HttpMethod.Post, url))
            {
                request.Headers.Add("X-Workflow-Run", (string)config["runId"]); request.Headers.Add("X-Workflow-Token", SecretStore.Unprotect((string)config["tokenProtected"]));
                request.Content = new StringContent(input.ToString(Formatting.None), Encoding.UTF8, "application/json");
                var response = client.SendAsync(request).GetAwaiter().GetResult();
                var result = JObject.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                if (!response.IsSuccessStatusCode) throw new InvalidOperationException((string)result["error"] ?? "生图失败");
                return result;
            }
        }
        internal static JObject Tool()
        {
            return new JObject { ["name"] = "generate_image", ["description"] = "Generate one image using the user's granted image service. Returns a local artifact path; continue the original task using this file. Do not retry unknown outcomes.",
                ["inputSchema"] = new JObject { ["type"] = "object", ["properties"] = new JObject { ["prompt"] = new JObject { ["type"] = "string" }, ["size"] = new JObject { ["type"] = "string", ["enum"] = new JArray("1024x1024", "1536x1024", "1024x1536") }, ["requestId"] = new JObject { ["type"] = "string" } }, ["required"] = new JArray("prompt", "requestId") } };
        }
        internal static void Run(string configPath)
        {
            var reader = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false), false, 4096, true);
            var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                try
                {
                    var request = JObject.Parse(line); var id = request["id"]; if (id == null) continue;
                    JToken result;
                    var method = (string)request["method"];
                    if (method == "initialize") result = new JObject { ["protocolVersion"] = "2024-11-05", ["capabilities"] = new JObject { ["tools"] = new JObject() }, ["serverInfo"] = new JObject { ["name"] = "workbench-images", ["version"] = "1.0.4" } };
                    else if (method == "tools/list") result = new JObject { ["tools"] = new JArray(Tool()) };
                    else if (method == "tools/call" && (string)request["params"]?["name"] == "generate_image")
                    {
                        try { var value = Generate(configPath, (JObject)request["params"]["arguments"]); result = new JObject { ["content"] = new JArray(new JObject { ["type"] = "text", ["text"] = value.ToString(Formatting.None) }) }; }
                        catch (Exception error) { result = new JObject { ["isError"] = true, ["content"] = new JArray(new JObject { ["type"] = "text", ["text"] = error.Message }) }; }
                    }
                    else { output.WriteLine(new JObject { ["jsonrpc"] = "2.0", ["id"] = id, ["error"] = new JObject { ["code"] = -32601, ["message"] = "Unknown method" } }.ToString(Formatting.None)); continue; }
                    output.WriteLine(new JObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result }.ToString(Formatting.None));
                }
                catch { }
            }
        }
    }
}
