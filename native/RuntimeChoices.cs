using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    internal static class RuntimeChoices
    {
        internal static string ManagedRoot { get { return Environment.GetEnvironmentVariable("CLAUDE_GUI_TEST_MODE") == "1" ? Path.Combine(AppPaths.Data, "managed-tools") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), EditionInfo.StorageId, "managed-tools"); } }
        internal static JArray Build(JObject claude, JObject codex, JObject dsh, JObject pi, JArray acp)
        {
            var result = new JArray();
            Add(result, "api", "OpenAgent", new JObject { ["available"] = true, ["probeOk"] = true }, false);
            Add(result, "codex", "Codex", codex, false); Add(result, "claude", "Claude Code", claude, false);
            Add(result, "dsh", "DeepSeek Harness", dsh, false); Add(result, "pi", "Pi Coding Agent", pi, false);
            foreach (var item in acp.OfType<JObject>())
            {
                var id = (string)item["id"];
                var names = new Dictionary<string, string> { ["antigravity"] = "Antigravity", ["gemini"] = "Gemini CLI", ["qwen"] = "Qwen Code", ["opencode"] = "OpenCode", ["kimi"] = "Kimi Code", ["grok"] = "Grok Build", ["trae"] = "TRAE CLI" };
                Add(result, id, names.ContainsKey(id) ? names[id] : id, item, id == "gemini");
            }
            return result;
        }
        private static void Add(JArray rows, string id, string name, JObject runtime, bool legacy)
        {
            var found = !string.IsNullOrEmpty((string)runtime["path"]) || id == "api";
            var checkedOk = (bool?)runtime["probeOk"] == true;
            var status = id == "api" ? "builtIn" : !found ? "notInstalled" : (bool?)runtime["available"] == false ? "needsAttention" : checkedOk ? "checked" : "detected";
            rows.Add(new JObject { ["id"] = id, ["name"] = name, ["status"] = status, ["legacy"] = legacy,
                ["version"] = runtime["version"], ["path"] = runtime["path"], ["error"] = runtime["probeError"],
                ["transport"] = AgentWorkerSdk.Capabilities(id)["transport"], ["authentication"] = id == "api" || id == "dsh" || id == "pi" || id == "claude" ? "provider" : "cli-account-unknown",
                ["features"] = new JObject { ["conversation"] = true, ["projectFiles"] = true, ["workspaceBoundary"] = new[] { "api", "claude", "codex", "pi" }.Contains(id),
                    ["workflowImages"] = new[] { "api", "claude", "codex" }.Contains(id), ["interactiveApproval"] = id == "claude", ["terminal"] = id != "api" },
                ["verification"] = id == "api" ? "built-in" : checkedOk ? "launch-parameters-only" : "not-probed", ["accountVerified"] = false });
        }
    }

    internal static class RuntimeSetup
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, JObject> Jobs = new Dictionary<string, JObject>();
        internal static JArray Catalog()
        {
            var plans = new JArray(
                Plan("node", "Node.js LTS", "https://nodejs.org/", "MIT + third-party notices", "https://github.com/nodejs/node/blob/main/LICENSE", "winget"),
                Plan("git", "Git", "https://git-scm.com/", "GPL-2.0", "https://github.com/git/git/blob/master/COPYING", "winget"),
                Plan("pi", "Pi Coding Agent", "https://github.com/earendil-works/pi", "MIT + dependency licenses", "https://github.com/earendil-works/pi/blob/main/LICENSE", "locked-npm"),
                Plan("dsh", "DeepSeek Harness", "https://github.com/deepseek-ai/deepseek-harness", "MIT + dependency licenses", "https://github.com/deepseek-ai/deepseek-harness/blob/master/LICENSE", "locked-npm"),
                Plan("codex", "Codex", "https://developers.openai.com/codex/cli", "Apache-2.0; service terms apply", "https://github.com/openai/codex/blob/main/LICENSE", "official-guide"),
                Plan("claude", "Claude Code", "https://code.claude.com/docs/en/setup", "Anthropic terms; not bundled", "https://code.claude.com/docs/en/legal-and-compliance", "official-guide"),
                Plan("antigravity", "Antigravity", "https://antigravity.google/docs/getting-started/", "Google terms; not bundled", "https://antigravity.google/terms", "official-guide"),
                Plan("qwen", "Qwen Code", "https://github.com/QwenLM/qwen-code", "Apache-2.0; provider terms apply", "https://github.com/QwenLM/qwen-code/blob/main/LICENSE", "official-guide"),
                Plan("opencode", "OpenCode", "https://opencode.ai/docs/", "MIT; provider terms apply", "https://github.com/anomalyco/opencode/blob/dev/LICENSE", "official-guide"),
                Plan("kimi", "Kimi Code", "https://www.kimi.com/code/docs/", "MIT; service terms apply", "https://github.com/MoonshotAI/kimi-code/blob/main/LICENSE", "official-guide"),
                Plan("grok", "Grok Build", "https://docs.grok.com/build", "Upstream license and service terms", "https://github.com/xai-org/grok-build", "official-guide"),
                Plan("trae", "TRAE CLI", "https://docs.trae.cn/cli_quick-start", "TRAE terms; not bundled", "https://www.trae.cn/", "official-guide"));
            lock (Gate) foreach (var plan in plans.OfType<JObject>()) if (Jobs.ContainsKey((string)plan["id"])) plan["job"] = Jobs[(string)plan["id"]].DeepClone();
            return plans;
        }
        private static JObject Plan(string id, string name, string url, string license, string licenseUrl, string method)
        {
            return new JObject { ["id"] = id, ["name"] = name, ["url"] = url, ["license"] = license, ["licenseUrl"] = licenseUrl, ["method"] = method,
                ["destination"] = method == "locked-npm" ? Path.Combine(RuntimeChoices.ManagedRoot, "runtimes", id) : "Windows package manager / upstream installer",
                ["requiresNode"] = method == "locked-npm", ["automaticScripts"] = false, ["downloadSource"] = method == "locked-npm" ? "npm package-lock.json (locked versions and integrity)" : method == "winget" ? "Windows Package Manager: winget source" : "Upstream official instructions" };
        }
        internal static JObject Start(string id, bool accepted)
        {
            var plan = Catalog().OfType<JObject>().FirstOrDefault(x => (string)x["id"] == id);
            if (!accepted || plan == null || (string)plan["method"] == "official-guide") throw new ArgumentException("请先查看来源、许可和安装位置，再确认安装；此项目可能仅提供官方安装说明。");
            if (Environment.GetEnvironmentVariable("CLAUDE_GUI_TEST_MODE") == "1") throw new InvalidOperationException("测试模式禁止实际安装运行环境。");
            lock (Gate)
            {
                if (Jobs.Values.Any(x => (string)x["state"] == "running")) throw new InvalidOperationException("已有安装任务正在运行。");
                Jobs[id] = new JObject { ["state"] = "running", ["startedAt"] = DateTimeOffset.UtcNow.ToString("o") };
            }
            Task.Run(() => Install(id)); return new JObject { ["state"] = "running" };
        }
        private static void Install(string id)
        {
            try
            {
                ProcessStartInfo start;
                if (id == "node" || id == "git")
                {
                    var winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe");
                    if (!File.Exists(winget)) throw new FileNotFoundException("请先通过 Microsoft Store 安装 App Installer，再重试。");
                    start = new ProcessStartInfo(winget, "install --id " + (id == "node" ? "OpenJS.NodeJS.LTS" : "Git.Git") + " --exact --source winget --accept-package-agreements --accept-source-agreements --disable-interactivity");
                }
                else
                {
                    var node = AgentWorkerSdk.FindNodeExecutable();
                    var npm = Path.Combine(Path.GetDirectoryName(node) ?? "", "node_modules", "npm", "bin", "npm-cli.js");
                    if (node.Length == 0 || !File.Exists(npm)) throw new InvalidOperationException("需要 Node.js 与 npm，请先安装 Node.js LTS 并重新扫描。");
                    var target = Path.Combine(RuntimeChoices.ManagedRoot, "runtimes", id);
                    if (Directory.Exists(Path.Combine(target, "node_modules"))) throw new InvalidOperationException("已存在运行环境，不自动覆盖；请先重新检测。");
                    DirectApiWorker.ValidatePath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), target);
                    Directory.CreateDirectory(target);
                    if ((File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("安装目录不能是链接。");
                    foreach (var file in id == "pi" ? new[] { "package.json", "package-lock.json", "workbench-policy.mjs" } : new[] { "package.json", "package-lock.json" })
                    using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("runtime." + id + "." + file))
                    {
                        if (resource == null) throw new InvalidDataException("安装清单缺失。");
                        using (var output = File.Create(Path.Combine(target, file))) resource.CopyTo(output);
                    }
                    Version nodeVersion;
                    if (!Version.TryParse(AcpWorkerCatalog.Probe(node, "--version").Trim().TrimStart('v'), out nodeVersion) || nodeVersion < new Version(22, 19, 0)) throw new InvalidOperationException("请先安装 Node.js 22.19 或更新版本。");
                    var audit = new ProcessStartInfo(node, NativeWorkerHandle.QuoteArgument(npm) + " audit --package-lock-only --omit=dev --audit-level=high --json --prefix " + NativeWorkerHandle.QuoteArgument(target));
                    try { RunInstaller(audit); } catch (Exception error) { throw new InvalidOperationException("安装前依赖检查未通过，或无法连接公告服务。未开始安装。" + error.Message); }
                    start = new ProcessStartInfo(node, NativeWorkerHandle.QuoteArgument(npm) + " ci --prefix " + NativeWorkerHandle.QuoteArgument(target) + " --ignore-scripts --no-audit --no-fund" + (id == "dsh" ? " --legacy-peer-deps" : ""));
                }
                RunInstaller(start);
                lock (Gate) Jobs[id] = new JObject { ["state"] = "completed", ["message"] = "安装命令完成，请重新扫描验证。", ["finishedAt"] = DateTimeOffset.UtcNow.ToString("o") };
            }
            catch (Exception error) { lock (Gate) Jobs[id] = new JObject { ["state"] = "failed", ["message"] = SecretRedactor.Redact(error.Message) }; }
        }
        private static void RunInstaller(ProcessStartInfo start)
        {
            start.UseShellExecute = false; start.CreateNoWindow = true; start.RedirectStandardOutput = true; start.RedirectStandardError = true;
            using (var process = Process.Start(start))
            {
                var stdout = Drain(process.StandardOutput); var stderr = Drain(process.StandardError);
                if (!process.WaitForExit(20 * 60 * 1000)) { try { process.Kill(); } catch { } throw new TimeoutException("安装超时，请检查网络后重试。"); }
                Task.WaitAll(stdout, stderr);
                if (process.ExitCode != 0) throw new InvalidOperationException("安装命令退出码 " + process.ExitCode + "。" + SecretRedactor.Redact(stderr.Result));
            }
        }
        private static async Task<string> Drain(StreamReader reader)
        {
            var tail = new StringBuilder(); var buffer = new char[2048]; int read;
            while ((read = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0) { tail.Append(buffer, 0, read); if (tail.Length > 6000) tail.Remove(0, tail.Length - 6000); }
            return tail.ToString();
        }
    }
}
