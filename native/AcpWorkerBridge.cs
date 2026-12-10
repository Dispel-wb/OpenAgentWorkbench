using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    // ACP v1 transport, negotiated independently of a vendor's CLI patch version.
    // No client filesystem/terminal capabilities are advertised or implicitly implemented.
    internal sealed class AcpWorkerBridge : IDisposable
    {
        private readonly JObject _config;
        private readonly Process _process;
        private readonly NativeJobObject _job;
        private readonly Task<string> _stderr;
        private readonly StreamWriter _output;
        private int _nextId;
        private string _session = "";
        private bool _full;
        private bool _replaying;
        private bool _promptActive;
        private readonly HashSet<string> _tools = new HashSet<string>(StringComparer.Ordinal);
        private readonly StringBuilder _text = new StringBuilder();

        private AcpWorkerBridge(JObject config)
        {
            _config = config;
            _full = PermissionModeContract.IsFullAccess((string)config["permissionMode"]);
            if (!_full) throw new InvalidOperationException("该 ACP 核心尚无已验证的只读/工作区沙箱或工作台审批通道，不能执行受限权限请求；请选择支持该权限的核心。不会自动提升权限。");
            _output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            var start = AcpWorkerCatalog.StartInfo((string)config["executable"], ((JArray)config["arguments"]).Values<string>(), (string)config["workspace"]);
            _process = Process.Start(start);
            if (_process == null) throw new InvalidOperationException("ACP 核心未创建进程。");
            try { _job = NativeJobObject.Attach(_process); }
            catch { try { if (!_process.HasExited) _process.Kill(); } catch { } _process.Dispose(); throw; }
            _stderr = Task.Run(async () =>
            {
                var tail = new StringBuilder(); var buffer = new char[4096]; int count;
                while ((count = await _process.StandardError.ReadAsync(buffer, 0, buffer.Length)) > 0)
                { tail.Append(buffer, 0, count); if (tail.Length > 16384) tail.Remove(0, tail.Length - 16384); }
                return tail.ToString();
            });
        }

        internal static int Run(JObject config)
        {
            try { using (var bridge = new AcpWorkerBridge(config)) return bridge.RunCore(); }
            catch (Exception error)
            {
                Console.Out.WriteLine(new JObject { ["type"] = "result", ["is_error"] = true, ["result"] = SecretRedactor.Redact(error.Message), ["worker"] = config["harness"] }.ToString(Formatting.None));
                return 1;
            }
        }

        private int RunCore()
        {
            var init = Request("initialize", new JObject { ["protocolVersion"] = 1, ["clientCapabilities"] = new JObject(),
                ["clientInfo"] = new JObject { ["name"] = "openagent-workbench", ["version"] = "1.0.0" } }, true);
            if ((int?)init["protocolVersion"] != 1) throw new InvalidDataException("ACP 协议主版本不兼容；当前客户端支持 v1，未发送任务。");
            var statePath = (string)_config["statePath"];
            var state = JsonUtil.Read(statePath, new JObject()) as JObject ?? new JObject();
            var previous = (string)state["sessionId"] ?? "";
            var resume = (bool?)_config["resume"] ?? false;
            JObject session;
            if (resume && previous.Length > 0)
            {
                if (!((bool?)init["agentCapabilities"]?["loadSession"] ?? false))
                    throw new InvalidOperationException("当前 ACP 核心不支持恢复会话；为避免丢失上下文，未自动改为新会话。");
                _session = previous;
                _replaying = true;
                try { session = Request("session/load", new JObject { ["sessionId"] = previous, ["cwd"] = _config["workspace"], ["mcpServers"] = new JArray() }, true); }
                finally { _replaying = false; }
            }
            else
            {
                session = Request("session/new", new JObject { ["cwd"] = _config["workspace"], ["mcpServers"] = new JArray() }, true);
                _session = (string)session["sessionId"] ?? "";
                if (_session.Length == 0) throw new InvalidDataException("ACP 核心未返回 sessionId。");
            }
            var model = ((string)_config["model"] ?? "").Trim();
            if (model.Length > 0)
            {
                if (!(session["models"]?["availableModels"] as JArray ?? new JArray()).OfType<JObject>().Any(item => (string)item["modelId"] == model))
                    throw new InvalidOperationException("当前 ACP 核心没有声明所选模型：" + model + "；未静默改用其他模型。");
                Request("session/set_model", new JObject { ["sessionId"] = _session, ["modelId"] = model }, true);
            }
            JsonUtil.WriteAtomic(statePath, new JObject { ["sessionId"] = _session, ["protocolVersion"] = 1, ["cliVersion"] = _config["cliVersion"] });
            Emit(new JObject { ["type"] = "system", ["subtype"] = "init", ["worker"] = _config["harness"], ["session_id"] = _session,
                ["authentication"] = "native-cli-account", ["protocolVersion"] = 1 });
            using (var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false, true)))
            {
                string line;
                while ((line = SdkFrameReader.ReadLine(input)) != null)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var message = JObject.Parse(line);
                    var prompt = string.Join("\n", (message["message"]?["content"] as JArray ?? new JArray()).OfType<JObject>().Where(item => (string)item["type"] == "text").Select(item => (string)item["text"] ?? ""));
                    _text.Clear(); _tools.Clear();
                    JObject result;
                    _promptActive = true;
                    try { result = Request("session/prompt", new JObject { ["sessionId"] = _session,
                        ["prompt"] = new JArray(new JObject { ["type"] = "text", ["text"] = prompt }) }, false); }
                    finally { _promptActive = false; }
                    var stop = (string)result["stopReason"] ?? "";
                    if (stop != "end_turn" && stop != "max_tokens" && stop != "max_turn_requests" && stop != "cancelled")
                        throw new InvalidDataException("ACP 返回未知或缺少 stopReason：" + stop);
                    var success = stop == "end_turn";
                    Emit(new JObject { ["type"] = "result", ["is_error"] = !success, ["result"] = success ? _text.ToString() : "ACP 停止原因：" + stop,
                        ["worker"] = _config["harness"], ["stopReason"] = stop });
                }
            }
            return 0;
        }

        private JObject Request(string method, JObject parameters, bool setup)
        {
            var id = ++_nextId;
            var setupDeadline = DateTime.UtcNow.AddSeconds(15);
            Send(new JObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters });
            while (true)
            {
                if (setup && DateTime.UtcNow >= setupDeadline) throw new TimeoutException("ACP 初始化/会话设置超时。");
                // Only connection setup is time bounded. Long tool execution does not lose its worker for silence.
                var read = Task.Run(() => SdkFrameReader.ReadLine(_process.StandardOutput));
                if (setup && !read.Wait(Math.Max(0, (int)Math.Min(15000, (setupDeadline - DateTime.UtcNow).TotalMilliseconds)))) throw new TimeoutException("ACP 初始化/会话设置超时。");
                var line = read.GetAwaiter().GetResult();
                if (line == null) throw new IOException("本地 ACP 核心在响应前退出。" + (_stderr.IsCompleted ? _stderr.Result : ""));
                JObject frame;
                try { frame = JObject.Parse(line); } catch (JsonException error) { throw new InvalidDataException("ACP 核心输出无效 JSON。", error); }
                if ((string)frame["jsonrpc"] != "2.0") throw new InvalidDataException("ACP 核心输出不是 JSON-RPC 2.0。");
                if (frame["method"] != null) { HandleFrame(frame); continue; }
                if (frame["id"]?.Type != JTokenType.Integer || (int)frame["id"] != id) throw new InvalidDataException("ACP 响应 ID 不匹配。");
                if (frame["error"] != null) throw new InvalidOperationException("本地 ACP " + method + " 失败：" + ((string)frame["error"]?["message"] ?? "未知错误"));
                return frame["result"] as JObject ?? throw new InvalidDataException("ACP 响应缺少结果对象。");
            }
        }

        private void HandleFrame(JObject frame)
        {
            var method = (string)frame["method"];
            var parameters = frame["params"] as JObject ?? new JObject();
            if (method == "session/request_permission" && frame["id"] != null)
            {
                var option = _full && _promptActive && !_replaying && (string)parameters["sessionId"] == _session
                    ? (parameters["options"] as JArray ?? new JArray()).OfType<JObject>().FirstOrDefault(item => (string)item["kind"] == "allow_once") : null;
                var outcome = option == null ? new JObject { ["outcome"] = "cancelled" } : new JObject { ["outcome"] = "selected", ["optionId"] = option["optionId"] };
                Send(new JObject { ["jsonrpc"] = "2.0", ["id"] = frame["id"], ["result"] = new JObject { ["outcome"] = outcome } });
                return;
            }
            if (frame["id"] != null)
            {
                Send(new JObject { ["jsonrpc"] = "2.0", ["id"] = frame["id"], ["error"] = new JObject { ["code"] = -32601, ["message"] = "Client capability not supported" } });
                return;
            }
            if (method != "session/update") return;
            if (_session.Length > 0 && (string)parameters["sessionId"] != _session) throw new InvalidDataException("ACP 跨会话事件已拒绝。");
            if (_replaying) return;
            var update = parameters["update"] as JObject ?? new JObject();
            var kind = (string)update["sessionUpdate"];
            if (!_promptActive && (kind == "agent_message_chunk" || kind == "tool_call" || kind == "tool_call_update")) throw new InvalidDataException("ACP 在任务发送前输出任务事件，已拒绝。");
            if (kind == "agent_message_chunk" && (string)update["content"]?["type"] == "text")
            {
                var chunk = (string)update["content"]?["text"] ?? "";
                if ((long)_text.Length + chunk.Length > 8 * 1024 * 1024) throw new InvalidDataException("ACP 回答超过安全长度上限。");
                _text.Append(chunk);
                Emit(new JObject { ["type"] = "assistant", ["message"] = new JObject { ["role"] = "assistant", ["content"] = new JArray(new JObject { ["type"] = "text", ["text"] = chunk }) } });
            }
            if (kind == "tool_call" || kind == "tool_call_update")
            {
                var toolId = (string)update["toolCallId"] ?? "";
                if (toolId.Length == 0) throw new InvalidDataException("ACP 工具事件缺少 ID。");
                if (toolId.Length > 1024 || (_tools.Count >= 4096 && !_tools.Contains(toolId))) throw new InvalidDataException("ACP 工具事件数量或 ID 长度超过限制。");
                if (_tools.Add(toolId)) Emit(new JObject { ["type"] = "assistant", ["message"] = new JObject { ["role"] = "assistant", ["content"] = new JArray(new JObject {
                    ["type"] = "tool_use", ["id"] = toolId, ["name"] = (string)update["title"] ?? (string)update["kind"] ?? "ACP Tool", ["input"] = update["rawInput"] ?? new JObject() }) } });
                if ((string)update["status"] == "completed" || (string)update["status"] == "failed")
                    Emit(new JObject { ["type"] = "user", ["message"] = new JObject { ["role"] = "user", ["content"] = new JArray(new JObject {
                        ["type"] = "tool_result", ["tool_use_id"] = toolId, ["is_error"] = (string)update["status"] == "failed", ["content"] = update["content"] ?? update["rawOutput"] ?? new JArray() }) } });
            }
        }
        private void Send(JObject frame) { _process.StandardInput.WriteLine(frame.ToString(Formatting.None)); _process.StandardInput.Flush(); }
        private void Emit(JObject frame) { _output.WriteLine(frame.ToString(Formatting.None)); }
        public void Dispose()
        {
            try { if (!_process.HasExited) _process.StandardInput.Close(); } catch { }
            try { if (!_process.HasExited && !_process.WaitForExit(500)) _job.Terminate(1); } catch { }
            _job.Dispose(); _process.Dispose();
        }
    }
}
