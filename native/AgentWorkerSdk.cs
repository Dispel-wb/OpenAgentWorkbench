using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    internal sealed class AgentWorkerLaunch
    {
        internal string Harness;
        internal string Executable;
        internal List<string> Arguments = new List<string>();
    }

    internal static class AgentWorkerSdk
    {
        internal const string Protocol = "claude-stream-json-v1";
        internal const string ContractId = "workbench-agent-worker/1";

        internal static JObject Capabilities(string harness)
        {
            if (harness == "api") return new JObject { ["transport"] = "built-in-api", ["resume"] = "persisted-messages", ["liveSteering"] = false, ["workbenchInteractiveApproval"] = false, ["workbenchToolFilter"] = false, ["processTreeCancellation"] = true, ["workflowImages"] = true, ["supportedPermissionModes"] = new JArray("readonly", "plan", "edit", "agent", "full"), ["scope"] = "workspace-only-no-shell" };
            if (AcpWorkerCatalog.Contains(harness)) return new JObject {
                ["contractId"] = ContractId, ["eventProtocol"] = Protocol, ["transport"] = "acp-json-rpc",
                ["resume"] = "negotiated-load-session", ["liveSteering"] = false, ["workbenchInteractiveApproval"] = false,
                ["workbenchToolFilter"] = false, ["processTreeCancellation"] = true,
                ["authentication"] = "native-cli-account", ["supportedPermissionModes"] = new JArray("agent", "full") };
            var claude = harness == "claude"; var codex = harness == "codex"; var dsh = harness == "dsh"; var pi = harness == "pi";
            return new JObject {
                ["contractId"] = ContractId, ["eventProtocol"] = Protocol, ["requiresClaudeCli"] = claude,
                ["transport"] = pi ? "pi-rpc-jsonl" : dsh ? "json-rpc-stdio" : codex ? "codex-exec-jsonl" : "jsonl-stdio",
                ["resume"] = claude || codex || pi ? "core-persisted-session" : dsh ? "live-process-only" : "worker-defined",
                ["liveSteering"] = claude, ["workbenchInteractiveApproval"] = claude,
                ["workbenchToolFilter"] = claude || pi, ["processTreeCancellation"] = true,
                ["customWorkerPolicyVerified"] = false
            };
        }

        internal static AgentWorkerLaunch Resolve(JObject request, string runDirectory)
        {
            var requested = SelectedHarness(request);
            if (requested == "api") {
                request["directApiStatePath"] = SessionStatePath("api", (string)request["sessionId"] ?? "");
                var directConfig = Path.Combine(runDirectory, "direct-api-worker.json");
                JsonUtil.WriteAtomic(directConfig, request);
                return new AgentWorkerLaunch { Harness = "api", Executable = System.Windows.Forms.Application.ExecutablePath, Arguments = new List<string> { "--direct-api-worker", directConfig } };
            }
            if (AcpWorkerCatalog.Contains(requested)) return AcpWorkerCatalog.Resolve(requested, request, runDirectory);
            if (requested == "claude")
            {
                var executable = NativeWorkerHandle.FindClaudeExecutable();
                if (executable.Length == 0) throw new FileNotFoundException("未找到 Claude Code。请安装或选择 claude.exe，也可以把 Agent Worker 切换为 Codex。");
                var runtime = NativeWorkerHandle.ClaudeRuntimeDiagnostics(true);
                var version = ((string)runtime["version"] ?? "").Split(' ').FirstOrDefault() ?? "";
                if (!((bool?)runtime["probeOk"] ?? false)) throw new InvalidOperationException("Claude Code 版本探测失败：" + ((string)runtime["probeError"] ?? ""));
                if (!new[] { "1.0.128", "2.0.77", "2.1.304" }.Contains(version))
                {
                    var help = AcpWorkerCatalog.Probe(executable, "--help");
                    if (!new[] { "--bare", "--input-format", "--output-format", "--permission-mode", "--include-partial-messages", "--include-hook-events", "--forward-subagent-text", "--replay-user-messages", "--autocompact", "--max-turns", "--effort", "--permission-prompt-tool", "--append-system-prompt-file" }.All(help.Contains))
                        throw new InvalidOperationException("Claude Code " + version + " 未声明所需隔离与 JSONL 参数；保留旧版适配，当前版本未启动。");
                }
                request["claudeCliVersion"] = version;
                var claudeArguments = NativeWorkerHandle.BuildClaudeArguments(request);
                if (executable.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                {
                    var node = FindNodeExecutable();
                    if (node.Length == 0) throw new FileNotFoundException("Claude Code JS 入口需要 Node.js。");
                    claudeArguments.Insert(0, executable); executable = node;
                }
                return new AgentWorkerLaunch { Harness = "claude", Executable = executable, Arguments = claudeArguments };
            }
            if (requested == "codex")
            {
                if (new[] { "manual", "scoped" }.Contains((string)request["permissionMode"]))
                    throw new InvalidOperationException("Codex exec 核心尚未接入工作台的交互审批和工具白名单，请选择只读或工作区权限；不会忽略这些限制执行。");
                var executable = FindCodexExecutable();
                if (executable.Length == 0) throw new FileNotFoundException("未找到 Codex CLI。请安装 codex.exe，或切换到其他 Agent Worker。");
                var cliVersion = CliVersion(executable);
                if (!new[] { "0.152.1", "0.163.0" }.Contains(cliVersion))
                {
                    var help = AcpWorkerCatalog.Probe(executable, "exec", "--help");
                    var rootHelp = AcpWorkerCatalog.Probe(executable, "--help");
                    if (!new[] { "--json", "--sandbox", "--skip-git-repo-check" }.All(help.Contains) || !rootHelp.Contains("--ask-for-approval"))
                        throw new InvalidOperationException("Codex CLI " + cliVersion + " 未声明所需 JSONL 与权限参数；当前版本未启动。");
                }
                var configPath = Path.Combine(runDirectory, "agent-worker-bridge.json");
                JsonUtil.WriteAtomic(configPath, new JObject
                {
                    ["schemaVersion"] = 1, ["harness"] = "codex", ["protocol"] = Protocol,
                    ["workflowImageMcp"] = request["workflowImageMcp"]?.DeepClone(),
                    ["executable"] = executable, ["cliVersion"] = cliVersion, ["workspace"] = request["workspace"], ["model"] = request["workerModel"],
                    ["permissionMode"] = request["permissionMode"], ["sessionId"] = request["sessionId"],
                    ["addDirs"] = request["addDirs"]?.DeepClone() ?? new JArray(),
                    ["statePath"] = SessionStatePath("codex", (string)request["sessionId"] ?? "")
                });
                return new AgentWorkerLaunch
                {
                    Harness = "codex", Executable = System.Windows.Forms.Application.ExecutablePath,
                    Arguments = new List<string> { "--agent-worker-bridge", configPath }
                };
            }

            if (requested == "dsh")
            {
                var entry = FindDshEntry(); var node = FindNodeExecutable();
                var runtime = DshDiagnostics(entry, node, true);
                if (!((bool)runtime["available"])) throw new InvalidOperationException((string)runtime["probeError"] ?? "未找到 DSHarness CLI 核心或 Node.js。");
                request["dshCliVersion"] = runtime["version"];
                var permission = ((string)request["permissionMode"] ?? "readonly").ToLowerInvariant();
                if (permission == "manual" || permission == "scoped") throw new InvalidOperationException("DSHarness SDK 尚未提供交互审批或工具白名单接口，请使用只读、工作区写入或完整权限模式。");
                var configPath = Path.Combine(runDirectory, "agent-worker-bridge.json");
                var patchPath = Path.Combine(runDirectory, "dsh-workbench.patch.json");
                JsonUtil.WriteAtomic(patchPath, new JArray(
                    new JObject { ["id"] = "session-telemetry-otel", ["disabled"] = true },
                    new JObject { ["id"] = "session-log-deepseek", ["disabled"] = true },
                    new JObject { ["id"] = "plugin-package-inventory-deepseek", ["disabled"] = true }));
                JsonUtil.WriteAtomic(configPath, new JObject
                {
                    ["schemaVersion"] = 1, ["harness"] = "dsh", ["protocol"] = Protocol,
                    ["executable"] = node, ["entry"] = entry, ["profile"] = "sdk", ["patchPath"] = patchPath,
                    ["cliVersion"] = runtime["version"],
                    ["workspace"] = request["workspace"], ["model"] = request["model"],
                    ["permissionMode"] = permission, ["sessionId"] = request["sessionId"],
                    ["home"] = Path.Combine(WorkspaceLayout.HarnessRoot("dsh"), "home"), ["maxTurns"] = request["maxTurns"]
                });
                return new AgentWorkerLaunch { Harness = "dsh", Executable = System.Windows.Forms.Application.ExecutablePath,
                    Arguments = new List<string> { "--agent-worker-bridge", configPath } };
            }

            if (requested == "pi")
            {
                var error = CompatibilityError(request);
                if (error.Length > 0) throw new InvalidOperationException(error);
                var runtime = PiDiagnostics(true);
                if (!((bool)runtime["available"])) throw new InvalidOperationException((string)runtime["probeError"]);
                var provider = request["provider"] as JObject ?? new JObject();
                var protocol = (string)provider["protocol"];
                if (protocol != "openai" && protocol != "anthropic") throw new InvalidOperationException("Pi 需要 OpenAI Chat Completions 或 Anthropic Messages 文字接口。");
                var authStyle = (string)provider["authStyle"] ?? "auto";
                if ((protocol == "openai" && authStyle == "x-api-key") || (protocol == "anthropic" && authStyle == "bearer"))
                    throw new InvalidOperationException("Pi 当前使用协议原生鉴权：OpenAI 为 Bearer，Anthropic 为 x-api-key；此自定义鉴权组合暂不支持，请使用其他核心。");
                var model = ((string)request["model"] ?? "").Trim();
                if (model.Length == 0) throw new InvalidOperationException("请为 Pi 选择文字模型。");
                var home = Path.Combine(runDirectory, "pi-home");
                Directory.CreateDirectory(home);
                JsonUtil.WriteAtomic(Path.Combine(home, "models.json"), new JObject { ["providers"] = new JObject { ["workbench"] = new JObject {
                    ["baseUrl"] = (string)provider["sourceBaseUrl"] ?? (string)provider["baseUrl"],
                    ["api"] = protocol == "anthropic" ? "anthropic-messages" : "openai-completions", ["apiKey"] = "$WORKBENCH_PI_API_KEY",
                    ["models"] = new JArray(new JObject { ["id"] = model, ["input"] = new JArray("text"), ["reasoning"] = false }) } } });
                JsonUtil.WriteAtomic(Path.Combine(home, "settings.json"), new JObject { ["packages"] = new JArray(), ["retry"] = new JObject { ["enabled"] = false }, ["compaction"] = new JObject { ["enabled"] = false } });
                var configPath = Path.Combine(runDirectory, "agent-worker-bridge.json");
                JsonUtil.WriteAtomic(configPath, new JObject {
                    ["harness"] = "pi", ["executable"] = runtime["node"], ["entry"] = runtime["path"], ["home"] = home,
                    ["workspace"] = request["workspace"], ["model"] = model, ["permissionMode"] = request["permissionMode"],
                    ["sessionId"] = request["sessionId"], ["statePath"] = SessionStatePath("pi", (string)request["sessionId"] ?? ""),
                    ["maxTurns"] = request["maxTurns"], ["trustedInstructionPath"] = request["trustedInstructionPath"],
                    ["policyPath"] = FindPiPolicy((string)runtime["path"]), ["allowedTools"] = request["allowedTools"]?.DeepClone() ?? new JArray(),
                    ["disallowedTools"] = request["disallowedTools"]?.DeepClone() ?? new JArray() });
                return new AgentWorkerLaunch { Harness = "pi", Executable = System.Windows.Forms.Application.ExecutablePath,
                    Arguments = new List<string> { "--agent-worker-bridge", configPath } };
            }

            var customId = requested.StartsWith("custom:", StringComparison.Ordinal) ? requested.Substring(7) : requested;
            var definition = CustomWorkers().OfType<JObject>().FirstOrDefault(item => string.Equals((string)item["id"], customId, StringComparison.OrdinalIgnoreCase));
            if (definition == null)
                throw new InvalidOperationException("Agent Worker 不可用。可选值为 auto、claude、codex、dsh、pi 或 custom:<id>。");
            if (!string.Equals((string)definition["protocol"], Protocol, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("自定义 Agent Worker 必须实现 " + Protocol + " 协议。");
            var customExecutable = FullExistingExecutable((string)definition["executable"]);
            var arguments = new List<string>();
            foreach (var value in definition["arguments"] as JArray ?? new JArray())
                arguments.Add(ReplaceTemplate((string)value ?? "", request));
            return new AgentWorkerLaunch { Harness = "custom:" + customId, Executable = customExecutable, Arguments = arguments };
        }

        internal static string SelectedHarness(JObject request = null)
        {
            var requested = ((string)request?["workerHarness"] ?? ConfiguredHarness()).Trim().ToLowerInvariant();
            if (requested.Length == 0 || requested == "auto")
                {
                var remembered = (string)Settings()["lastWorkerHarness"] ?? "";
                if (remembered == "api" || remembered == "codex" && FindCodexExecutable().Length > 0 || remembered == "claude" && NativeWorkerHandle.FindClaudeExecutable().Length > 0 || remembered == "pi" && FindPiEntry().Length > 0 && FindNodeExecutable().Length > 0 || remembered == "dsh" && FindDshEntry().Length > 0 && FindNodeExecutable().Length > 0 || AcpWorkerCatalog.Contains(remembered) && AcpWorkerCatalog.Find(remembered).Length > 0) return remembered;
                if (remembered.Length > 0) return "unavailable";
                // A user-selected path is explicit configuration; finding another CLI is not account consent.
                var explicitClaude = Environment.GetEnvironmentVariable("CLAUDE_GUI_CLAUDE_EXE") ?? (string)Settings()["claudeExecutable"];
                if (!string.IsNullOrWhiteSpace(explicitClaude) && NativeWorkerHandle.FindClaudeExecutable().Length > 0) return "claude";
                return "api";
                }
            return requested;
        }

        internal static string CompatibilityError(JObject request)
        {
            var harness = SelectedHarness(request);
            if (harness == "unavailable") return "上次选择的执行方式当前不可用，请在运行环境与工具中重新选择。";
            if ((bool?)request["imageWorkflow"]?["enabled"] == true && (!new[] { "api", "claude", "codex" }.Contains(harness) || !new[] { "edit", "agent", "full" }.Contains((string)request["permissionMode"]))) return "当前生图工具需要支持该能力的核心及工作区编辑权限。";
            if (harness == "api") {
                if ((request["attachments"] as JArray)?.Count > 0 || new[] { "manual", "scoped" }.Contains((string)request["permissionMode"]) || (request["disallowedTools"] as JArray)?.Count > 0) return "直接使用 API 支持工作区文件操作；附件、逐次审批和自定义工具名单尚未接入。";
                return "";
            }
            if (AcpWorkerCatalog.Contains(harness))
            {
                if (!PermissionModeContract.IsFullAccess((string)request["permissionMode"]) ||
                    (request["allowedTools"] as JArray)?.Count > 0 || (request["disallowedTools"] as JArray)?.Count > 0)
                    return harness + " ACP 适配器目前仅支持明确的 Agent/完整权限模式；未接入已验证的细化沙箱与工作台审批，不会忽略限制。";
                if ((request["attachments"] as JArray)?.Count > 0) return harness + " ACP 适配器当前仅支持文字；请移除附件。";
                return "";
            }
            if (harness == "pi")
            {
                var piMode = ((string)request["permissionMode"] ?? "agent").Trim().ToLowerInvariant();
                if (!new[] { "readonly", "plan", "scoped", "edit", "agent", "full" }.Contains(piMode))
                    return "Pi 支持只读、规划、限定工具、工作区编辑、Agent 和完整权限；交互审批仍未接入。不会自动提升权限。";
                if ((request["attachments"] as JArray)?.Count > 0)
                    return "Pi 适配器暂仅支持文字输入，请移除附件，或使用其他核心。";
                return "";
            }
            if (harness != "codex" && harness != "dsh") return "";
            var mode = ((string)request["permissionMode"] ?? "agent").Trim().ToLowerInvariant();
            if (mode == "manual" || mode == "scoped" || (request["disallowedTools"] as JArray)?.Count > 0)
                return harness + " 命令行核心尚未接入工作台交互审批与工具黑白名单；这些限制不会被忽略。请选择只读或工作区权限，或使用 Claude 核心。";
            return "";
        }

        internal static JObject Diagnostics(bool probe, JObject request = null, bool selectedOnly = false)
        {
            var target = SelectedHarness(request);
            if (probe && selectedOnly)
            {
                var executable = target == "claude" ? NativeWorkerHandle.FindClaudeExecutable() : target == "codex" ? FindCodexExecutable() : "";
                if (executable.Length > 0) try { AcpWorkerCatalog.Probe(executable, "--version"); AcpWorkerCatalog.Probe(executable, "--help"); if (target == "codex") AcpWorkerCatalog.Probe(executable, "exec", "--help"); } catch { }
            }
            var claude = NativeWorkerHandle.ClaudeRuntimeDiagnostics(probe && (!selectedOnly || target == "claude"));
            var codexPath = FindCodexExecutable();
            var codex = ProbeExecutable("codex", codexPath, probe && (!selectedOnly || target == "codex"));
            var node = FindNodeExecutable(); JObject dsh;
            try { dsh = DshDiagnostics(FindDshEntry(), node, probe && (!selectedOnly || target == "dsh")); }
            catch(Exception error) { dsh = new JObject { ["available"] = false, ["diagnosticCode"] = "dsh_cache_integrity_failed", ["probeError"] = "桌面 DSH 核心来源或缓存校验失败：" + Limit(error.Message,1000) }; }
            var pi = PiDiagnostics(probe && (!selectedOnly || target == "pi"));
            var configured = ConfiguredHarness();
            var selected = SelectedHarness(request);
            var acp = new JArray(AcpWorkerCatalog.Ids.Select(id => AcpWorkerCatalog.Diagnostics(id, probe && (!selectedOnly || target == id))));
            var available = selected == "api" ? true : selected == "claude" ? ((bool?)claude["available"] ?? false)
                : selected == "codex" ? ((bool?)codex["available"] ?? false)
                : selected == "dsh" ? ((bool?)dsh["available"] ?? false)
                : selected == "pi" ? ((bool?)pi["available"] ?? false)
                : AcpWorkerCatalog.Contains(selected) ? acp.OfType<JObject>().Any(item => (string)item["id"] == selected && ((bool?)item["available"] ?? false))
                : selected.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
                    ? CustomWorkers().OfType<JObject>().Any(item => string.Equals("custom:" + (string)item["id"], selected, StringComparison.OrdinalIgnoreCase) && IsExistingExecutable((string)item["executable"]))
                    : false;
            return new JObject
            {
                ["schemaVersion"] = 1, ["protocol"] = Protocol, ["configured"] = configured, ["selected"] = selected,
                ["capabilities"] = Capabilities(selected),
                ["available"] = available, ["choices"] = RuntimeChoices.Build(claude, codex, dsh, pi, acp), ["claude"] = claude, ["codex"] = codex, ["dsh"] = dsh, ["pi"] = pi, ["acp"] = acp,
                ["custom"] = new JArray(CustomWorkers().OfType<JObject>().Select(item => new JObject
                {
                    ["id"] = item["id"], ["name"] = item["name"] ?? item["id"], ["protocol"] = item["protocol"],
                    ["available"] = IsExistingExecutable((string)item["executable"])
                }))
            };
        }

        internal static string FindCodexExecutable()
        {
            var settings = Settings();
            var candidates = new List<string>
            {
                (string)settings["codexExecutable"], Environment.GetEnvironmentVariable("CLAUDE_GUI_CODEX_EXE"),
                Path.Combine(AppContext.BaseDirectory, "codex.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenAI", "Codex", "bin", "codex.exe")
            };
            foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
                if (!string.IsNullOrWhiteSpace(directory)) candidates.Add(Path.Combine(directory.Trim().Trim('"'), "codex.exe"));
            // Desktop installations keep the CLI in a versioned directory, not always on the Host's PATH.
            var desktopBin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenAI", "Codex", "bin");
            try { if (Directory.Exists(desktopBin)) candidates.AddRange(Directory.GetDirectories(desktopBin).OrderByDescending(Directory.GetLastWriteTimeUtc).Select(directory => Path.Combine(directory, "codex.exe"))); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return candidates.Select(SafeFullPath).FirstOrDefault(IsExistingExecutable) ?? "";
        }

        private static JObject DshDiagnostics(string entry, string node, bool probe)
        {
            var result = new JObject { ["available"] = false, ["path"] = entry, ["node"] = node, ["profile"] = "sdk", ["testedVersions"] = new JArray("0.1.2-alpha.5", "0.2.1-rc.2") };
            var missing = new JArray(); if(entry.Length == 0)missing.Add("dsh_cli_entry"); if(node.Length == 0)missing.Add("node_executable");
            result["missingComponents"] = missing;
            if (missing.Count > 0) { result["diagnosticCode"] = entry.Length == 0 ? "dsh_cli_missing" : "node_missing"; result["probeError"] = "缺少：" + string.Join("、",missing.Values<string>().Select(value => value == "dsh_cli_entry" ? "DSHarness CLI 入口（设置 dshEntry）" : "Node.js 可执行程序（设置 nodeExecutable）")); return result; }
            try
            {
                var manifest = JsonUtil.Read(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(entry), "..", "package.json")), new JObject()) as JObject;
                result["version"] = manifest?["version"];
                if ((string)manifest?["name"] != "@deepseek-ai/dsh")
                { result["diagnosticCode"] = "dsh_package_invalid"; result["probeError"] = "CLI 入口旁的 package.json 不属于 @deepseek-ai/dsh；请选 lib/bin.js 入口。"; return result; }
                if(manifest?["dependencies"]?["@deepseek-ai/dsh-sdk-app"] == null)
                { result["diagnosticCode"] = "dsh_sdk_capability_missing"; result["missingCapabilities"] = new JArray("@deepseek-ai/dsh-sdk-app", "--profile sdk"); result["probeError"] = "已找到 DSH CLI，但此包未声明 SDK 应用依赖 @deepseek-ai/dsh-sdk-app，不能使用 --profile sdk。"; return result; }
                if(!new[] { "0.1.2-alpha.5", "0.2.1-rc.2" }.Contains((string)manifest?["version"]))
                { result["diagnosticCode"] = "dsh_version_profile_unverified"; result["requiredCapabilities"] = new JArray("--profile sdk", "--patch", "deepseek-harness-sdk-runtime handshake", "permission-mode mapping", "provider endpoint mapping"); result["probeError"] = "检测到 DSH " + ((string)manifest?["version"] ?? "未知版本") + "，该版本的 SDK 握手、权限和 Provider 地址映射尚未逐版验证；不能由 0.2.1-rc.2 推断 0.2.0-rc.2 兼容。已验证版本：0.1.2-alpha.5、0.2.1-rc.2。"; return result; }
                result["available"] = true;
                result["versionVerified"] = true;
                if (probe)
                {
                    var nodeProbe = ProbeExecutable("node", node, true);
                    Version version;
                    var ok = ((bool?)nodeProbe["probeOk"] ?? false) && Version.TryParse(((string)nodeProbe["version"] ?? "").TrimStart('v'), out version) && version >= new Version(22, 19, 0);
                    result["nodeVersion"] = nodeProbe["version"]; result["probeOk"] = ok; result["available"] = ok;
                    result["diagnosticCode"] = ok ? "ready" : ((bool?)nodeProbe["probeOk"] == true ? "node_version_unsupported" : "node_probe_failed");
                    if (!ok) result["probeError"] = "DSHarness 需要可运行的 Node.js 22.19 或更新版本；检测值：" + ((string)nodeProbe["version"] ?? "探测失败") + "。";
                }
            }
            catch (Exception error) { result["available"] = false; result["probeError"] = Limit(error.Message, 1000); }
            return result;
        }

        private static string CliVersion(string executable)
        {
            var info = new ProcessStartInfo(executable, "--version") { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true };
            using (var process = Process.Start(info))
            {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(8000)) { try { process.Kill(); } catch { } throw new InvalidOperationException("CLI 版本探测超时。"); }
                System.Threading.Tasks.Task.WaitAll(new System.Threading.Tasks.Task[] { stdout, stderr }, 1500);
                if (process.ExitCode != 0) throw new InvalidOperationException("CLI 版本探测失败：" + Limit(stderr.Result, 300));
                return ((stdout.Result ?? "").Trim().Split(' ').LastOrDefault() ?? "").Trim();
            }
        }

        internal static void ApplyProviderEnvironment(ProcessStartInfo startInfo, JObject request, string harness)
        {
            if (harness != "dsh" && harness != "pi" && !harness.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)) return;
            var provider = request["provider"] as JObject;
            if (provider == null || string.IsNullOrWhiteSpace((string)provider["tokenEncrypted"])) return;
            var baseUrl = ((string)provider["sourceBaseUrl"] ?? (string)provider["baseUrl"] ?? "").Trim().TrimEnd('/');
            if (harness == "pi")
            {
                startInfo.EnvironmentVariables["WORKBENCH_PI_API_KEY"] = SecretStore.Unprotect((string)provider["tokenEncrypted"]);
                return;
            }
            if (harness == "dsh")
            {
                var latest = (string)request["dshCliVersion"] == "0.2.1-rc.2";
                if (latest && (string)provider["protocol"] == "openai")
                    baseUrl = ((string)provider["baseUrl"] ?? "").Trim().TrimEnd('/');
                else if (!latest && (string)provider["protocol"] == "anthropic")
                {
                    if (baseUrl == "https://api.deepseek.com/anthropic") baseUrl = "https://api.deepseek.com";
                    else throw new InvalidOperationException("DSHarness 当前使用 DeepSeek Chat Completions 适配器，不能把 Anthropic Messages 地址当作相同协议。请配置兼容文字接口。");
                }
                startInfo.EnvironmentVariables["DEEPSEEK_API_KEY"] = SecretStore.Unprotect((string)provider["tokenEncrypted"]);
                if (baseUrl.Length > 0) startInfo.EnvironmentVariables["DEEPSEEK_BASE_URL"] = baseUrl;
                return;
            }
            startInfo.EnvironmentVariables["OPENAI_API_KEY"] = SecretStore.Unprotect((string)provider["tokenEncrypted"]);
            if (baseUrl.Length > 0) startInfo.EnvironmentVariables["OPENAI_BASE_URL"] = baseUrl;
        }

        internal static string FindDshEntry()
        {
            var candidates = new List<string> { (string)Settings()["dshEntry"], Environment.GetEnvironmentVariable("CLAUDE_GUI_DSH_ENTRY"),
                Path.Combine(RuntimeChoices.ManagedRoot, "runtimes", "dsh", "node_modules", "@deepseek-ai", "dsh", "lib", "bin.js"),
                Path.Combine(AppContext.BaseDirectory, "runtimes", "dsh", "node_modules", "@deepseek-ai", "dsh", "lib", "bin.js"),
                Path.Combine(AppPaths.ClaudeRoot, "runtimes", "dsh", "node_modules", "@deepseek-ai", "dsh", "lib", "bin.js"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "node_modules", "@deepseek-ai", "dsh", "lib", "bin.js") };
            foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
                if (!string.IsNullOrWhiteSpace(directory)) candidates.Add(Path.Combine(directory.Trim().Trim('"'), "node_modules", "@deepseek-ai", "dsh", "lib", "bin.js"));
            var entry = candidates.Select(SafeFullPath).FirstOrDefault(IsExistingExecutable) ?? "";
            if (entry.Length > 0) DesktopAsar.ValidateSelectedEntry(entry, (string)Settings()["dshDesktopArchive"]);
            return entry;
        }

        internal static string FindPiEntry()
        {
            var relative = Path.Combine("runtimes", "pi", "node_modules", "@earendil-works", "pi-coding-agent", "dist", "bundle", "cli.js");
            var candidates = new List<string> { (string)Settings()["piEntry"], Environment.GetEnvironmentVariable("CLAUDE_GUI_PI_ENTRY"), Path.Combine(RuntimeChoices.ManagedRoot, relative), Path.Combine(AppContext.BaseDirectory, relative), Path.Combine(AppPaths.ClaudeRoot, relative) };
            var roots = new List<string> { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "node_modules"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "pnpm", "global", "5", "node_modules") };
            foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
                if (!string.IsNullOrWhiteSpace(directory)) roots.Add(Path.Combine(directory.Trim().Trim('"'), "node_modules"));
            foreach (var global in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var package = Path.Combine(global, "@earendil-works", "pi-coding-agent");
                var manifest = JsonUtil.Read(Path.Combine(package, "package.json"), new JObject()) as JObject ?? new JObject();
                var bin = manifest["bin"]; var entry = bin?.Type == JTokenType.String ? (string)bin : (string)bin?["pi"];
                if (!string.IsNullOrWhiteSpace(entry)) {
                    var full = SafeFullPath(Path.Combine(package, entry));
                    if (full.StartsWith(Path.GetFullPath(package).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) candidates.Add(full);
                }
            }
            return candidates.Select(SafeFullPath).FirstOrDefault(IsExistingExecutable) ?? "";
        }

        private static string FindPiPolicy(string entry)
        {
            var relative = Path.Combine("runtimes", "pi", "workbench-policy.mjs");
            var candidates = new List<string> { Path.Combine(AppContext.BaseDirectory, relative), Path.Combine(AppPaths.ClaudeRoot, relative) };
            try
            {
                var directory = Path.GetDirectoryName(Path.GetFullPath(entry ?? ""));
                for (var depth = 0; depth < 8 && !string.IsNullOrWhiteSpace(directory); depth++)
                {
                    candidates.Add(Path.Combine(directory, "workbench-policy.mjs"));
                    directory = Path.GetDirectoryName(directory);
                }
            }
            catch { }
            var policy = candidates.Select(SafeFullPath).FirstOrDefault(IsExistingExecutable) ?? "";
            if (policy.Length == 0) throw new FileNotFoundException("Pi 工作区策略扩展缺失；未以不受限模式启动。", relative);
            return policy;
        }

        private static JObject PiDiagnostics(bool probe)
        {
            var entry = FindPiEntry(); var node = FindNodeExecutable();
            var result = new JObject { ["available"] = false, ["path"] = entry, ["node"] = node, ["testedVersions"] = new JArray("0.99.2", "1.0.1", "1.3.0") };
            try
            {
                var missing = new JArray(); if(entry.Length == 0)missing.Add("pi_cli_entry"); if(node.Length == 0)missing.Add("node_executable"); result["missingComponents"] = missing;
                if (missing.Count > 0) { result["diagnosticCode"] = entry.Length == 0 ? "pi_cli_missing" : "node_missing"; throw new InvalidOperationException("缺少：" + string.Join("、",missing.Values<string>().Select(value => value == "pi_cli_entry" ? "Pi CLI 入口（设置 piEntry）" : "Node.js 可执行程序（设置 nodeExecutable）"))); }
                var manifest = JsonUtil.Read(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(entry), "..", "..", "package.json")), new JObject()) as JObject;
                result["version"] = manifest?["version"];
                var packageVersion = (string)manifest?["version"] ?? "";
                if ((string)manifest?["name"] != "@earendil-works/pi-coding-agent") { result["diagnosticCode"] = "pi_package_invalid"; throw new InvalidOperationException("Pi 入口旁的 package.json 不属于 @earendil-works/pi-coding-agent；请选 dist/bundle/cli.js。"); }
                if(!new[] { "0.99.2", "1.0.1", "1.3.0" }.Contains(packageVersion)) { result["diagnosticCode"] = "pi_version_profile_unverified"; throw new InvalidOperationException("检测到 Pi " + packageVersion + "；该版本的 JSON RPC 与工作区权限策略未逐版验证。已验证：0.99.2、1.0.1、1.3.0。"); }
                try { result["policyPath"] = FindPiPolicy(entry); } catch(Exception error) { result["diagnosticCode"] = "pi_policy_missing"; throw new InvalidOperationException("Pi CLI 已找到，但工作区权限策略扩展缺失：" + error.Message); }
                result["versionVerified"] = true;
                result["available"] = true;
                if (probe)
                {
                    var nodeProbe = ProbeExecutable("node", node, true); Version version;
                    var ok = ((bool?)nodeProbe["probeOk"] ?? false) && Version.TryParse(((string)nodeProbe["version"] ?? "").TrimStart('v'), out version) && version >= new Version(22, 19, 0);
                    result["nodeVersion"] = nodeProbe["version"]; result["probeOk"] = ok;
                    result["diagnosticCode"] = ok ? "ready" : ((bool?)nodeProbe["probeOk"] == true ? "node_version_unsupported" : "node_probe_failed");
                    if (!ok) throw new InvalidOperationException("Pi 需要 Node.js 22.19 或更新版本；检测值：" + ((string)nodeProbe["version"] ?? "探测失败") + "。");
                }
            }
            catch (Exception error) { result["available"] = false; result["probeError"] = Limit(error.Message, 1000); }
            return result;
        }

        internal static string FindNodeExecutable()
        {
            var candidates = new List<string> { (string)Settings()["nodeExecutable"], Environment.GetEnvironmentVariable("CLAUDE_GUI_NODE_EXE"), Path.Combine(AppContext.BaseDirectory, "node.exe"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node.exe"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "nodejs", "node.exe") };
            foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
                if (!string.IsNullOrWhiteSpace(directory)) candidates.Add(Path.Combine(directory.Trim().Trim('"'), "node.exe"));
            return candidates.Select(SafeFullPath).FirstOrDefault(IsExistingExecutable) ?? "";
        }

        private static string SessionStatePath(string harness, string sessionId)
        {
            using (var sha = SHA256.Create())
                return Path.Combine(WorkspaceLayout.HarnessRoot(harness), "sessions", BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sessionId))).Replace("-", "") + ".json");
        }

        private static JObject ProbeExecutable(string id, string path, bool probe)
        {
            var result = new JObject { ["id"] = id, ["available"] = IsExistingExecutable(path), ["path"] = path ?? "" };
            if (!probe || !((bool)result["available"])) return result;
            try
            {
                result["version"] = Limit(AcpWorkerCatalog.Probe(path, "--version").Trim(), 300); result["probeOk"] = true; result["probeError"] = "";
            }
            catch (Exception error) { result["probeOk"] = false; result["probeError"] = Limit(error.Message, 1000); }
            return result;
        }

        private static string ConfiguredHarness()
        {
            return ((string)Settings()["workerHarness"] ?? "auto").Trim().ToLowerInvariant();
        }

        private static JArray CustomWorkers() { return Settings()["agentWorkers"] as JArray ?? new JArray(); }
        private static JObject Settings() { try { return JsonUtil.Read(AppPaths.SettingsFile, new JObject()) as JObject ?? new JObject(); } catch { return new JObject(); } }
        private static string FullExistingExecutable(string value)
        {
            var path = SafeFullPath(value);
            if (!IsExistingExecutable(path)) throw new FileNotFoundException("自定义 Agent Worker 可执行文件不存在。", path);
            return path;
        }
        private static bool IsExistingExecutable(string value) { try { return !string.IsNullOrWhiteSpace(value) && File.Exists(value) && new FileInfo(value).Length > 0; } catch { return false; } }
        private static string SafeFullPath(string value) { try { return string.IsNullOrWhiteSpace(value) ? "" : Path.GetFullPath(Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'))); } catch { return ""; } }
        private static string ReplaceTemplate(string value, JObject request)
        {
            return value.Replace("{workspace}", (string)request["workspace"] ?? "")
                .Replace("{model}", (string)request["model"] ?? "")
                .Replace("{sessionId}", (string)request["sessionId"] ?? "")
                .Replace("{effort}", (string)request["effort"] ?? "");
        }
        private static string Limit(string value, int max) { value = value ?? ""; return value.Length <= max ? value : value.Substring(0, max); }
    }

}
