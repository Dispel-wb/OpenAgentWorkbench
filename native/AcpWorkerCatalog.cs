using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    // Explicit built-in launch profiles. Installed CLIs retain ownership of their account configuration.
    internal static class AcpWorkerCatalog
    {
        internal static readonly string[] Ids = { "antigravity", "gemini", "qwen", "opencode", "kimi", "grok", "trae" };
        internal static bool Contains(string id) { return Ids.Contains(id); }
        internal static string Find(string id)
        {
            var settings = JsonUtil.Read(AppPaths.SettingsFile, new JObject()) as JObject ?? new JObject();
            var candidates = new List<string> { (string)settings[id + "Executable"], Environment.GetEnvironmentVariable("WORKBENCH_" + id.ToUpperInvariant() + "_EXE") };
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
                if (!string.IsNullOrWhiteSpace(dir)) candidates.Add(Path.Combine(dir.Trim().Trim('"'), (id == "antigravity" ? "agy" : id == "trae" ? "traecli" : id) + ".exe"));
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin", (id == "antigravity" ? "agy" : id == "trae" ? "traecli" : id) + ".exe"));
            if (id == "grok") candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".grok", "bin", "grok.exe"));
            if (id == "antigravity") candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".antigravity", "bin", "agy.exe"));
            var package = id == "gemini" ? "@google/gemini-cli" : id == "qwen" ? "@qwen-code/qwen-code" : id == "kimi" ? "@moonshot-ai/kimi-code" : "";
            if (package.Length > 0)
            {
                var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "node_modules", package.Replace('/', Path.DirectorySeparatorChar));
                var manifest = JsonUtil.Read(Path.Combine(root, "package.json"), new JObject()) as JObject ?? new JObject();
                var bin = manifest["bin"];
                var entry = bin?.Type == JTokenType.String ? (string)bin : (string)bin?[id];
                if (!string.IsNullOrEmpty(entry))
                {
                    var resolved = SafePath(Path.Combine(root, entry));
                    if (resolved.StartsWith(Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) candidates.Insert(2, resolved);
                }
            }
            if (id == "opencode") foreach (var platformPackage in new[] { "opencode-windows-x64", "opencode-windows-x64-baseline", "opencode-windows-arm64" })
                candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "node_modules", platformPackage, "bin", "opencode.exe"));
            return candidates.Where(value => !string.IsNullOrWhiteSpace(value)).Select(SafePath)
                .FirstOrDefault(value => File.Exists(value) && (value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || value.EndsWith(".js", StringComparison.OrdinalIgnoreCase) || value.EndsWith(".mjs", StringComparison.OrdinalIgnoreCase))) ?? "";
        }
        private static string SafePath(string value)
        {
            try { return Path.GetFullPath(value); }
            catch { return ""; }
        }

        internal static ProcessStartInfo StartInfo(string path, IEnumerable<string> args, string cwd)
        {
            var arguments = args.ToList();
            if (path.EndsWith(".js", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".mjs", StringComparison.OrdinalIgnoreCase))
            {
                arguments.Insert(0, path); path = AgentWorkerSdk.FindNodeExecutable();
                if (path.Length == 0) throw new FileNotFoundException("该 CLI 的 JavaScript 入口需要 Node.js。");
            }
            return new ProcessStartInfo(path, string.Join(" ", arguments.Select(NativeWorkerHandle.QuoteArgument)))
            {
                WorkingDirectory = cwd, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = new System.Text.UTF8Encoding(false), StandardErrorEncoding = new System.Text.UTF8Encoding(false)
            };
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<string>> ProbeCache = new System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<string>>();
        internal static string Probe(string path, params string[] args)
        {
            var file = new FileInfo(path);
            var key = Path.GetFullPath(path) + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks + "|" + string.Join("\n", args) + "|" + DateTime.UtcNow.Ticks / TimeSpan.FromMinutes(10).Ticks;
            if (ProbeCache.Count > 256) ProbeCache.Clear();
            var value = ProbeCache.GetOrAdd(key, ignored => new Lazy<string>(() => ProbeUncached(path, args), true));
            try { return value.Value; } catch { Lazy<string> removed; ProbeCache.TryRemove(key, out removed); throw; }
        }
        private static string ProbeUncached(string path, params string[] args)
        {
            using (var process = Process.Start(StartInfo(path, args, AppPaths.Workspace)))
            {
                if (process == null) throw new InvalidOperationException("CLI 探测未创建进程。");
                NativeJobObject job = null;
                try { if (!process.HasExited) job = NativeJobObject.Attach(process); }
                catch
                {
                    // A short --version command can exit before assignment.
                    if (!process.HasExited)
                    {
                        try { process.Kill(); } catch { }
                        throw;
                    }
                }
                using (job)
                {
                var output = ReadBounded(process.StandardOutput); var error = ReadBounded(process.StandardError);
                var deadline = DateTime.UtcNow.AddSeconds(8);
                while (!process.WaitForExit(50))
                {
                    if (output.IsFaulted) output.GetAwaiter().GetResult();
                    if (error.IsFaulted) error.GetAwaiter().GetResult();
                    if (DateTime.UtcNow >= deadline) { job?.Terminate(1); throw new InvalidOperationException("CLI 能力探测超时。"); }
                }
                if (!System.Threading.Tasks.Task.WaitAll(new System.Threading.Tasks.Task[] { output, error }, 1500)) throw new InvalidOperationException("CLI 探测管道未关闭。");
                if (process.ExitCode != 0) throw new InvalidOperationException("CLI 能力探测失败，退出码 " + process.ExitCode);
                var text = output.Result + "\n" + error.Result;
                if (text.Length > 262144) throw new InvalidDataException("CLI 能力探测输出过长。");
                return text;
                }
            }
        }

        private static async Task<string> ReadBounded(StreamReader reader)
        {
            var text = new StringBuilder(); var buffer = new char[4096]; int count;
            while ((count = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
            {
                if (text.Length + count > 131072) throw new InvalidDataException("CLI 能力探测输出过长。");
                text.Append(buffer, 0, count);
            }
            return text.ToString();
        }

        internal static string Version(string path)
        {
            var match = Regex.Match(Probe(path, "--version"), @"\b\d+\.\d+(?:\.\d+)?(?:-[\w.]+)?\b");
            if (!match.Success) throw new InvalidDataException("CLI 未提供可识别的版本号。");
            return match.Value;
        }

        internal static string[] Arguments(string id, string help)
        {
            if (id == "antigravity" && Regex.IsMatch(help, @"\bacp\b")) return new[] { "acp" };
            if (id == "gemini" || id == "qwen")
            {
                if (Regex.IsMatch(help, @"(?<![\w-])--acp\b")) return new[] { "--acp" };
                if (help.Contains("--experimental-acp")) return new[] { "--experimental-acp" };
            }
            if ((id == "opencode" || id == "kimi") && Regex.IsMatch(help, @"(?<![\w-])acp\b")) return new[] { "acp" };
            if (id == "kimi" && help.Contains("--acp")) return new[] { "--acp" };
            if (id == "grok" && Regex.IsMatch(help, @"\bagent\b")) return new[] { "agent", "stdio" };
            if (id == "trae" && Regex.IsMatch(help, @"(?<![\w-])acp\b")) return new[] { "acp", "serve" };
            if (id == "trae" && help.Contains("--acp")) return new[] { "--acp" };
            throw new InvalidOperationException(id + " 当前安装版本未声明支持的 ACP 入口；已停止，未退回不受控文本执行。");
        }

        internal static JObject Diagnostics(string id, bool probe)
        {
            var path = Find(id);
            var result = new JObject { ["id"] = id, ["path"] = path, ["available"] = path.Length > 0,
                ["transport"] = "acp-json-rpc", ["authentication"] = "native-cli-account", ["compatibility"] = "capability-negotiated",
                ["profiles"] = new JArray(id == "gemini" || id == "qwen" ? new[] { "--acp", "--experimental-acp" } : id == "kimi" ? new[] { "acp", "--acp" } : id == "grok" ? new[] { "agent stdio" } : id == "trae" ? new[] { "acp serve", "--acp" } : new[] { "acp" }) };
            if (probe && path.Length > 0)
            {
                try { result["version"] = Version(path); result["arguments"] = new JArray(Arguments(id, Probe(path, "--help"))); result["probeOk"] = true; }
                catch (Exception error) { result["available"] = false; result["probeOk"] = false; result["probeError"] = error.Message; }
            }
            return result;
        }

        internal static AgentWorkerLaunch Resolve(string id, JObject request, string runDirectory)
        {
            var diagnostics = Diagnostics(id, true);
            if (!((bool?)diagnostics["available"] ?? false)) throw new InvalidOperationException((string)diagnostics["probeError"] ?? "未找到 " + id + " CLI。");
            var configPath = Path.Combine(runDirectory, "agent-worker-bridge.json");
            JsonUtil.WriteAtomic(configPath, new JObject { ["harness"] = id, ["transport"] = "acp", ["executable"] = diagnostics["path"],
                ["arguments"] = diagnostics["arguments"], ["cliVersion"] = diagnostics["version"], ["workspace"] = request["workspace"],
                ["permissionMode"] = request["permissionMode"], ["model"] = request["workerModel"], ["sessionId"] = request["sessionId"],
                ["statePath"] = SessionStatePath(id, (string)request["sessionId"] ?? ""), ["resume"] = request["resume"] });
            return new AgentWorkerLaunch { Harness = id, Executable = System.Windows.Forms.Application.ExecutablePath,
                Arguments = new List<string> { "--agent-worker-bridge", configPath } };
        }
        private static string SessionStatePath(string id, string sessionId)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return Path.Combine(WorkspaceLayout.HarnessRoot(id), "sessions", BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(sessionId))).Replace("-", "") + ".json");
        }
    }
}
