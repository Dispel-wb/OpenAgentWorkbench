using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    /// <summary>
    /// Project, transcript, Git and extension APIs.  Claude's JSONL transcript is
    /// treated as the durable conversation source; GUI JSON is only a compatibility
    /// cache for conversations created by older Workbench builds.
    /// </summary>
    internal sealed class WorkbenchApi
    {
        private static readonly object DshCatalogGate = new object();
        private static JObject _dshCatalogCache;
        private static DateTimeOffset _dshCatalogFetchedAt;
        private readonly object _gitGate = new object();
        private readonly object _terminalGate = new object();
        private readonly AgentEventStore _eventStore;
        private readonly Func<bool> _tryBeginUpdateMaintenance;
        private readonly Action _cancelUpdateMaintenance;
        private readonly Func<bool> _isUpdateMaintenance;
        private readonly Dictionary<string, ConPtyTerminalSession> _terminals = new Dictionary<string, ConPtyTerminalSession>(StringComparer.OrdinalIgnoreCase);
        private int _activeTerminalCommands;
        private NativeHost _window;

        private string RegistryFile { get { return Path.Combine(AppPaths.Data, "projects.json"); } }
        private string IgnoredRegistryFile { get { return Path.Combine(AppPaths.Data, "projects-hidden.json"); } }
        private string SkinRoot { get { return Path.Combine(AppPaths.Data, "skins"); } }
        private string UpdateChannelFile { get { return Path.Combine(AppPaths.Data, "update-channel.json"); } }
        private string ClaudeProjectsRoot
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects"); }
        }

        public WorkbenchApi(AgentEventStore eventStore, Func<bool> tryBeginUpdateMaintenance, Action cancelUpdateMaintenance, Func<bool> isUpdateMaintenance)
        {
            _eventStore = eventStore ?? throw new ArgumentNullException("eventStore");
            _tryBeginUpdateMaintenance = tryBeginUpdateMaintenance ?? throw new ArgumentNullException("tryBeginUpdateMaintenance");
            _cancelUpdateMaintenance = cancelUpdateMaintenance ?? throw new ArgumentNullException("cancelUpdateMaintenance");
            _isUpdateMaintenance = isUpdateMaintenance ?? throw new ArgumentNullException("isUpdateMaintenance");
        }

        public void AttachWindow(NativeHost window) { _window = window; }

        public async Task<bool> HandleAsync(HttpListenerContext context, string path, string method)
        {
            if (!path.StartsWith("/api/workbench/", StringComparison.Ordinal)) return false;

            if (method == "POST" && path == "/api/workbench/runtime/desktop-agents")
            {
                await WriteJson(context.Response, DesktopAgentDiscovery.Scan()); return true;
            }
            if (method == "POST" && path == "/api/workbench/runtime/desktop-agents/select")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, DesktopAgentDiscovery.Select((string)body["id"])); return true;
            }

            if (method == "GET" && path == "/api/workbench/projects")
            {
                await WriteJson(context.Response, ListProjects()); return true;
            }
            if (method == "GET" && path == "/api/workbench/startup")
            {
                await WriteJson(context.Response, NativeStartupRegistration.Status()); return true;
            }
            if (method == "POST" && path == "/api/workbench/startup")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                if (body["enabled"] == null || body["enabled"].Type != JTokenType.Boolean) { await Error(context.Response, "enabled 必须是布尔值", 400); return true; }
                await WriteJson(context.Response, NativeStartupRegistration.SetEnabled((bool)body["enabled"])); return true;
            }
            if (method == "POST" && path == "/api/workbench/projects/add")
            {
                if (!EditionInfo.IsOpenSource) { await WriteJson(context.Response, ProjectObject(AppPaths.Workspace)); return true; }
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                var selected = ((string)body["path"] ?? "").Trim();
                if (selected.Length == 0 && _window != null) selected = await _window.SelectFolderAsync();
                if (selected.Length == 0) { await WriteJson(context.Response, new JObject { ["cancelled"] = true }); return true; }
                selected = Path.GetFullPath(selected);
                if (!Directory.Exists(selected)) { await Error(context.Response, "目录不存在", 404); return true; }
                SaveProject(selected);
                await WriteJson(context.Response, ProjectObject(selected)); return true;
            }
            if (method == "POST" && path == "/api/workbench/tasks/workspace")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, CreateTaskWorkspace(body)); return true;
            }
            if (method == "POST" && path == "/api/workbench/projects/remove")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                RemoveProject((string)body["path"]);
                await WriteJson(context.Response, new JObject { ["ok"] = true, ["filesDeleted"] = false }); return true;
            }
            if (method == "GET" && path == "/api/workbench/transcripts")
            {
                var query = HttpQuery.Get(context.Request, "query") ?? "";
                var workspace = HttpQuery.Get(context.Request, "workspace") ?? "";
                await WriteJson(context.Response, ListTranscripts(workspace, query)); return true;
            }
            if (method == "GET" && path.StartsWith("/api/workbench/transcripts/", StringComparison.Ordinal))
            {
                var id = SafeId(path.Substring("/api/workbench/transcripts/".Length));
                var file = FindTranscript(id, HttpQuery.Get(context.Request, "workspace") ?? "", HttpQuery.Get(context.Request, "includeArchived") == "true");
                if (file == null) { await Error(context.Response, "找不到 Claude transcript", 404); return true; }
                await WriteJson(context.Response, ParseTranscript(file, true)); return true;
            }
            if (method == "GET" && path == "/api/workbench/tree")
            {
                await WriteJson(context.Response, ListTree(HttpQuery.Get(context.Request, "workspace"), HttpQuery.Get(context.Request, "path"))); return true;
            }
            if (method == "GET" && path == "/api/workbench/files/search")
            {
                await WriteJson(context.Response, SearchFiles(HttpQuery.Get(context.Request, "workspace"), HttpQuery.Get(context.Request, "query"))); return true;
            }
            if (path == "/api/workbench/file" && method == "GET")
            {
                await WriteJson(context.Response, ReadFile(HttpQuery.Get(context.Request, "workspace"), HttpQuery.Get(context.Request, "path"))); return true;
            }
            if (path == "/api/workbench/file" && method == "POST")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, SaveFile((string)body["workspace"], (string)body["path"], (string)body["content"])); return true;
            }
            if (method == "GET" && path == "/api/workbench/git/status")
            {
                await WriteJson(context.Response, GitStatus(HttpQuery.Get(context.Request, "workspace"))); return true;
            }
            if (method == "GET" && path == "/api/workbench/git/diff")
            {
                await WriteJson(context.Response, GitDiff(HttpQuery.Get(context.Request, "workspace"), HttpQuery.Get(context.Request, "staged") == "1")); return true;
            }
            if (method == "POST" && path == "/api/workbench/git/action")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, GitAction(body)); return true;
            }
            if (method == "GET" && path == "/api/workbench/extensions")
            {
                await WriteJson(context.Response, Extensions(HttpQuery.Get(context.Request, "workspace"))); return true;
            }
            if (method == "GET" && path == "/api/workbench/extensions/content")
            {
                await WriteJson(context.Response, ExtensionContent(HttpQuery.Get(context.Request, "workspace"), HttpQuery.Get(context.Request, "kind"), HttpQuery.Get(context.Request, "name"), HttpQuery.Get(context.Request, "itemPath"))); return true;
            }
            if (method == "POST" && path == "/api/workbench/extensions/dsh-adapt-report")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, BuildDshGeneralAdapterReport(body)); return true;
            }
            if (method == "POST" && path == "/api/workbench/extensions/curated-descriptions")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, await CuratedDescriptionsAsync(body)); return true;
            }            if (method == "GET" && path == "/api/workbench/extensions/dsh-catalog")
            {
                await WriteJson(context.Response, await DshCatalogAsync()); return true;
            }
            if (method == "POST" && path == "/api/workbench/extensions/dsh-download")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, await DownloadDshPackageAsync(body)); return true;
            }
            if (method == "GET" && path == "/api/workbench/skins")
            {
                await WriteJson(context.Response, ListSkins()); return true;
            }
            if (method == "POST" && path == "/api/workbench/skins/import")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, await ImportSkin(body)); return true;
            }
            if (method == "POST" && path == "/api/workbench/skins/delete")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, DeleteSkin((string)body["id"])); return true;
            }
            if (method == "GET" && path.StartsWith("/api/workbench/skins/asset/", StringComparison.Ordinal))
            {
                await ServeSkinAsset(context.Response, path.Substring("/api/workbench/skins/asset/".Length)); return true;
            }
            if (method == "POST" && path == "/api/workbench/extensions/scaffold")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, ScaffoldExtension(body)); return true;
            }
            if (method == "POST" && path == "/api/workbench/extensions/import")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, await ImportExtension(body)); return true;
            }
            if (method == "POST" && path == "/api/workbench/extensions/delete")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, DeleteExtension(body)); return true;
            }
            if (method == "POST" && path == "/api/workbench/extensions/trust")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, TrustExtension(body)); return true;
            }
            if (method == "GET" && path == "/api/workbench/usage")
            {
                await WriteJson(context.Response, Usage(HttpQuery.Get(context.Request, "workspace"))); return true;
            }
            if (method == "GET" && path == "/api/workbench/memories")
            {
                await WriteJson(context.Response, WorkspaceMemories(HttpQuery.Get(context.Request, "workspace"))); return true;
            }
            if (method == "POST" && path == "/api/workbench/memories")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                var workspace = NormalizeExistingDirectory((string)body["workspace"], true);
                var memory = _eventStore.SaveWorkspaceMemory(workspace, (string)body["id"], (string)body["title"], (string)body["content"], (bool?)body["active"] ?? true);
                await WriteJson(context.Response, new JObject { ["memory"] = memory, ["summary"] = WorkspaceMemorySummary(workspace) }); return true;
            }
            if (method == "POST" && path == "/api/workbench/memories/state")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                var workspace = NormalizeExistingDirectory((string)body["workspace"], true);
                var memory = _eventStore.SetWorkspaceMemoryActive(workspace, (string)body["id"], (bool?)body["active"] ?? false);
                await WriteJson(context.Response, new JObject { ["memory"] = memory, ["summary"] = WorkspaceMemorySummary(workspace) }); return true;
            }
            if (method == "POST" && path == "/api/workbench/memories/delete")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                var workspace = NormalizeExistingDirectory((string)body["workspace"], true);
                var deleted = _eventStore.DeleteWorkspaceMemory(workspace, (string)body["id"]);
                await WriteJson(context.Response, new JObject { ["deleted"] = deleted, ["summary"] = WorkspaceMemorySummary(workspace) }); return true;
            }
            if (method == "GET" && path == "/api/workbench/health")
            {
                await WriteJson(context.Response, Health(HttpQuery.Get(context.Request, "workspace"))); return true;
            }
            if (method == "GET" && path == "/api/workbench/metrics")
            {
                NativeMetrics.Flush();
                await WriteJson(context.Response, NativeMetrics.Snapshot()); return true;
            }
            if (method == "GET" && path == "/api/workbench/runtime/claude")
            {
                await WriteJson(context.Response, NativeWorkerHandle.ClaudeRuntimeDiagnostics(HttpQuery.Get(context.Request, "probe") == "1")); return true;
            }
            if (method == "GET" && path == "/api/workbench/runtime/agents")
            {
                await WriteJson(context.Response, AgentWorkerSdk.Diagnostics(HttpQuery.Get(context.Request, "probe") == "1", null, HttpQuery.Get(context.Request, "selectedOnly") == "1")); return true;
            }
            if (method == "POST" && path == "/api/workbench/runtime/claude/configure")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                var selected = ((string)body["path"] ?? "").Trim();
                if (selected.Length == 0 && _window != null) selected = await _window.SelectClaudeExecutableAsync();
                if (selected.Length == 0) { await WriteJson(context.Response, new JObject { ["cancelled"] = true }); return true; }
                await WriteJson(context.Response, ConfigureClaudeRuntime(selected)); return true;
            }
            if (method == "POST" && path == "/api/workbench/runtime/claude/reset")
            {
                await WriteJson(context.Response, ResetClaudeRuntime()); return true;
            }
            if (method == "POST" && path == "/api/workbench/runtime/claude/command")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, RunClaudeCommand(body)); return true;
            }
            if (method == "POST" && path == "/api/workbench/reliability/selftest")
            {
                await WriteJson(context.Response, ReliabilitySelfTest.Run()); return true;
            }
            if (method == "POST" && path == "/api/workbench/diagnostics/export")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, NativeDiagnostics.Export(_eventStore, (string)body["workspace"] ?? AppPaths.Workspace)); return true;
            }
            if (method == "GET" && path == "/api/workbench/update")
            {
                await WriteJson(context.Response, UpdateStatus()); return true;
            }
            if (method == "POST" && path == "/api/workbench/update/config")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, SaveUpdateConfig(body)); return true;
            }
            if (method == "POST" && path == "/api/workbench/update/check")
            {
                await WriteJson(context.Response, await CheckUpdate()); return true;
            }
            if (method == "POST" && path == "/api/workbench/update/stage")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, await StageUpdate(body)); return true;
            }
            if (method == "POST" && path == "/api/workbench/update/apply")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                int terminalBlockers;
                if (!TryBeginSafeUpdate(out terminalBlockers))
                {
                    var message = terminalBlockers > 0
                        ? "当前有 " + terminalBlockers + " 个终端任务或会话仍在运行，请先在终端面板中结束它们再安装更新"
                        : "当前有 Agent 任务正在运行，更新将在任务结束后才能安装";
                    await Error(context.Response, message, 409); return true;
                }
                try
                {
                    var result = BeginApplyUpdate(body);
                    await WriteJson(context.Response, result);
                    if (_window != null) _window.BeginUpdateExit(650);
                    return true;
                }
                catch
                {
                    _cancelUpdateMaintenance();
                    throw;
                }
            }
            if (method == "POST" && path == "/api/workbench/terminal")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                var root = NormalizeExistingDirectory((string)body["workspace"], true);
                var command = ((string)body["command"] ?? "").Trim();
                if (command.Length == 0) { await Error(context.Response, "命令不能为空", 400); return true; }
                if (!TryEnterTerminalCommand()) { await Error(context.Response, "工作台正在安装更新，暂不接受新的终端命令", 503); return true; }
                try
                {
                    var result = Run("cmd.exe", "/d /s /c " + Quote(command), root, 120000);
                    await WriteJson(context.Response, new JObject { ["exitCode"] = result.ExitCode, ["output"] = Limit(result.Output, 500000), ["error"] = Limit(result.Error, 100000) }); return true;
                }
                finally { ExitTerminalCommand(); }
            }
            if (method == "POST" && path == "/api/workbench/terminal/start")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, StartTerminal((string)body["workspace"], (string)body["shell"])); return true;
            }
            if (method == "GET" && path == "/api/workbench/terminal/profiles")
            {
                await WriteJson(context.Response, TerminalProfiles()); return true;
            }
            if (method == "POST" && path == "/api/workbench/terminal/write")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, WriteTerminal((string)body["id"], (string)body["command"], (bool?)body["submit"] ?? true)); return true;
            }
            if (method == "POST" && path == "/api/workbench/terminal/resize")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, ResizeTerminal((string)body["id"], (int?)body["columns"] ?? 120, (int?)body["rows"] ?? 36)); return true;
            }
            if (method == "GET" && path == "/api/workbench/terminal/poll")
            {
                await WriteJson(context.Response, PollTerminal(HttpQuery.Get(context.Request, "id"))); return true;
            }
            if (method == "POST" && path == "/api/workbench/terminal/stop")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, StopTerminal((string)body["id"])); return true;
            }
            if (method == "POST" && path == "/api/workbench/clipboard")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, SaveClipboardImage(body)); return true;
            }
            if (method == "POST" && path == "/api/workbench/notify")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                if (_window != null) _window.ShowNotification((string)body["title"], (string)body["message"]);
                await WriteJson(context.Response, new JObject { ["ok"] = true }); return true;
            }
            if (path == "/api/workbench/schedules" && method == "GET")
            {
                await WriteJson(context.Response, _eventStore.ListSchedules(true)); return true;
            }
            if (path == "/api/workbench/schedules" && method == "POST")
            {
                var schedules = await ApiServer.ReadBody(context.Request) as JArray;
                if (schedules == null || schedules.Count > 500) { await Error(context.Response, "调度数据无效或数量超过 500", 400); return true; }
                var count = _eventStore.ReplaceSchedules(schedules);
                await WriteJson(context.Response, new JObject { ["ok"] = true, ["count"] = count, ["store"] = "sqlite" }); return true;
            }
            if (path == "/api/workbench/schedules/replay" && method == "POST")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, new JObject { ["ok"] = _eventStore.ReplayDeadLetter((string)body["id"] ?? "") }); return true;
            }
            if (method == "GET" && path == "/api/workbench/checkpoints")
            {
                await WriteJson(context.Response, ListCheckpoints(HttpQuery.Get(context.Request, "sessionId"))); return true;
            }
            if (method == "GET" && path == "/api/workbench/task/forks")
            {
                await WriteJson(context.Response, _eventStore.ListForks(HttpQuery.Get(context.Request, "sessionId"))); return true;
            }
            if (method == "POST" && path == "/api/workbench/checkpoints")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, CreateCheckpoint((string)body["sessionId"], (string)body["workspace"], (string)body["label"])); return true;
            }
            if (method == "POST" && path == "/api/workbench/checkpoints/restore")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, RestoreCheckpoint((string)body["sessionId"], (string)body["workspace"], (string)body["checkpointId"], (bool?)body["fork"] ?? false)); return true;
            }
            if (method == "GET" && path == "/api/workbench/task/isolation")
            {
                await WriteJson(context.Response, TaskWorkspaceManager.Describe(HttpQuery.Get(context.Request, "jobId"))); return true;
            }
            if (method == "GET" && path == "/api/workbench/task/diff")
            {
                await WriteJson(context.Response, TaskWorkspaceManager.Diff(HttpQuery.Get(context.Request, "jobId"), HttpQuery.Get(context.Request, "path"))); return true;
            }
            if (method == "POST" && path == "/api/workbench/task/apply")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, TaskWorkspaceManager.Apply((string)body["jobId"], body["paths"] as JArray ?? new JArray())); return true;
            }
            if (method == "POST" && path == "/api/workbench/task/revert")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, TaskWorkspaceManager.Revert((string)body["jobId"])); return true;
            }
            if (method == "POST" && path == "/api/workbench/task/discard")
            {
                var body = JsonUtil.ObjectOrEmpty(await ApiServer.ReadBody(context.Request));
                await WriteJson(context.Response, TaskWorkspaceManager.Discard((string)body["jobId"])); return true;
            }
            return false;
        }

        private JArray ListProjects()
        {
            if (!EditionInfo.IsOpenSource) return new JArray(ProjectObject(AppPaths.Workspace));
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { AppPaths.Workspace };
            foreach (var token in JsonUtil.Read(RegistryFile, new JArray()) as JArray ?? new JArray())
            {
                var value = ((string)token ?? "").Trim();
                if (Directory.Exists(value)) paths.Add(Path.GetFullPath(value));
            }
            foreach (var token in JsonUtil.Read(AppPaths.SessionsFile, new JArray()) as JArray ?? new JArray())
            {
                var value = ((string)token["workspace"] ?? "").Trim();
                if (Directory.Exists(value)) paths.Add(Path.GetFullPath(value));
            }
            var registered = SessionLifecycle.RegisteredTranscriptIds();
            foreach (var file in TranscriptFiles().Where(file => registered.Contains(Path.GetFileNameWithoutExtension(file)))
                .GroupBy(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.OrderByDescending(File.GetLastWriteTimeUtc).First()))
            {
                var cwd = TranscriptCwd(file);
                if (Directory.Exists(cwd)) paths.Add(Path.GetFullPath(cwd));
            }
            var hidden = new HashSet<string>((JsonUtil.Read(IgnoredRegistryFile, new JArray()) as JArray ?? new JArray()).Select(value => (string)value).Where(value => !string.IsNullOrWhiteSpace(value)).Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            return new JArray(paths.Where(value => !hidden.Contains(Path.GetFullPath(value))).OrderBy(value => value).Select(ProjectObject));
        }

        private JObject ProjectObject(string path)
        {
            var full = Path.GetFullPath(path);
            var registered = SessionLifecycle.RegisteredTranscriptIds();
            var transcripts = TranscriptFiles().Where(file => registered.Contains(Path.GetFileNameWithoutExtension(file)))
                .Where(file => string.Equals(TranscriptCwd(file), full, StringComparison.OrdinalIgnoreCase))
                .Select(Path.GetFileNameWithoutExtension).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            return new JObject
            {
                ["path"] = full,
                ["name"] = new DirectoryInfo(full).Name,
                ["transcriptCount"] = transcripts,
                ["git"] = Directory.Exists(Path.Combine(full, ".git"))
            };
        }

        private void SaveProject(string path)
        {
            var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var token in JsonUtil.Read(RegistryFile, new JArray()) as JArray ?? new JArray())
                if (!string.IsNullOrWhiteSpace((string)token)) values.Add(Path.GetFullPath((string)token));
            values.Add(Path.GetFullPath(path));
            JsonUtil.WriteAtomic(RegistryFile, new JArray(values.OrderBy(value => value)));
            var hidden = new HashSet<string>((JsonUtil.Read(IgnoredRegistryFile, new JArray()) as JArray ?? new JArray()).Select(value => (string)value).Where(value => !string.IsNullOrWhiteSpace(value)).Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            hidden.Remove(Path.GetFullPath(path));
            JsonUtil.WriteAtomic(IgnoredRegistryFile, new JArray(hidden.OrderBy(value => value)));
        }

        private void RemoveProject(string path)
        {
            var target = string.IsNullOrWhiteSpace(path) ? "" : Path.GetFullPath(path);
            var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var token in JsonUtil.Read(RegistryFile, new JArray()) as JArray ?? new JArray())
            {
                var value = ((string)token ?? "").Trim();
                if (value.Length > 0 && !string.Equals(Path.GetFullPath(value), target, StringComparison.OrdinalIgnoreCase)) values.Add(Path.GetFullPath(value));
            }
            JsonUtil.WriteAtomic(RegistryFile, new JArray(values.OrderBy(value => value)));
            var hidden = new HashSet<string>((JsonUtil.Read(IgnoredRegistryFile, new JArray()) as JArray ?? new JArray()).Select(value => (string)value).Where(value => !string.IsNullOrWhiteSpace(value)).Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
            if (target.Length > 0) hidden.Add(target);
            JsonUtil.WriteAtomic(IgnoredRegistryFile, new JArray(hidden.OrderBy(value => value)));
        }

        private bool HiddenProject(string workspace)
        {
            if (string.IsNullOrWhiteSpace(workspace)) return false;
            return (JsonUtil.Read(IgnoredRegistryFile, new JArray()) as JArray ?? new JArray())
                .Values<string>().Where(value => !string.IsNullOrWhiteSpace(value))
                .Any(value => string.Equals(Path.GetFullPath(value), Path.GetFullPath(workspace), StringComparison.OrdinalIgnoreCase));
        }

        private JArray ListTranscripts(string workspace, string query)
        {
            var normalizedWorkspace = NormalizeExistingDirectory(workspace, false);
            var registeredIds = SessionLifecycle.RegisteredTranscriptIds();
            var needle = (query ?? "").Trim();
            var result = new List<JObject>();
            foreach (var file in TranscriptFiles()
                .GroupBy(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.OrderByDescending(File.GetLastWriteTimeUtc).First()))
            {
                if (!registeredIds.Contains(Path.GetFileNameWithoutExtension(file))) continue;
                var summary = ParseTranscript(file, needle.Length > 0);
                var cwd = (string)summary["workspace"] ?? "";
                if (HiddenProject(cwd)) continue;
                if (normalizedWorkspace.Length > 0 && !string.Equals(cwd, normalizedWorkspace, StringComparison.OrdinalIgnoreCase)) continue;
                if (needle.Length > 0)
                {
                    var haystack = ((string)summary["searchText"] ?? "") + "\n" + ((string)summary["title"] ?? "");
                    if (haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0) continue;
                }
                summary.Remove("messages");
                summary.Remove("searchText");
                result.Add(summary);
            }
            return new JArray(result.OrderByDescending(value => (string)value["updatedAt"]).Take(500));
        }

        private IEnumerable<string> TranscriptFiles()
        {
            if (!Directory.Exists(ClaudeProjectsRoot)) return Enumerable.Empty<string>();
            try { return Directory.EnumerateFiles(ClaudeProjectsRoot, "*.jsonl", SearchOption.AllDirectories).ToArray(); }
            catch { return Enumerable.Empty<string>(); }
        }

        private string FindTranscript(string id, string workspace, bool includeArchived = false)
        {
            if (!SessionLifecycle.RegisteredTranscriptIds(includeArchived).Contains(id)) return null;
            var expectedWorkspace = NormalizeExistingDirectory(workspace, false);
            var candidates = TranscriptFiles().Where(file =>
                string.Equals(Path.GetFileNameWithoutExtension(file), id, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
            if (candidates.Length == 0) return null;
            candidates = candidates.Where(file => !HiddenProject(TranscriptCwd(file))).ToArray();
            if (candidates.Length == 0) return null;
            if (expectedWorkspace.Length == 0) return candidates[0];
            return candidates.FirstOrDefault(file =>
                string.Equals((string)ParseTranscript(file, false)["workspace"], expectedWorkspace, StringComparison.OrdinalIgnoreCase));
        }

        private static string TranscriptCwd(string file)
        {
            var mapped = TranscriptSourceWorkspace(file);
            if (mapped.Length > 0) return mapped;
            try
            {
                foreach (var line in ReadLinesShared(file).Take(80))
                {
                    JObject value;
                    try { value = JObject.Parse(line); } catch { continue; }
                    var cwd = ((string)value["workbenchSourceCwd"] ?? (string)value["cwd"] ?? "").Trim();
                    if (cwd.Length > 0) return Path.GetFullPath(cwd);
                }
            }
            catch { }
            return "";
        }

        internal static JArray PortableTranscriptMessages(string id)
        {
            Guid parsed; if (!Guid.TryParse(id, out parsed)) return null;
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects");
            if (!Directory.Exists(root) || DesktopAgentDiscovery.HasLink(root)) return null;
            foreach (var project in Directory.EnumerateDirectories(root))
            {
                if (DesktopAgentDiscovery.HasLink(project)) continue;
                var file = Path.Combine(project, id + ".jsonl");
                if (!File.Exists(file) || DesktopAgentDiscovery.HasLink(file)) continue;
                if (new FileInfo(file).Length > 128L * 1024 * 1024) throw new IOException("单个会话记录超过便携解析限制，请先在会话界面导出或调整迁移规则");
                return ParseTranscript(file, true)["messages"] as JArray;
            }
            return null;
        }

        private static JObject ParseTranscript(string file, bool includeMessages)
        {
            var messages = new JArray();
            var inputOrigins = TranscriptInputProvenance.ForSession(Path.GetFileNameWithoutExtension(file));
            var assistantByMessageId = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
            var turnId = ""; var transcriptLine = 0;
            var title = "";
            var cwd = TranscriptSourceWorkspace(file);
            var branch = "";
            var created = File.GetCreationTimeUtc(file).ToString("o");
            var updated = File.GetLastWriteTimeUtc(file).ToString("o");
            var search = new StringBuilder();
            long input = 0, output = 0, cacheRead = 0, cacheCreate = 0;
            var models = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var usageByModel = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);

            foreach (var line in ReadLinesShared(file))
            {
                transcriptLine++;
                JObject entry;
                try { entry = JObject.Parse(line); } catch { continue; }
                if (cwd.Length == 0) cwd = ((string)entry["workbenchSourceCwd"] ?? (string)entry["cwd"] ?? "").Trim();
                if (branch.Length == 0) branch = ((string)entry["gitBranch"] ?? "").Trim();
                if ((string)entry["type"] == "ai-title" && !string.IsNullOrWhiteSpace((string)entry["aiTitle"])) title = (string)entry["aiTitle"];
                var type = (string)entry["type"] ?? "";
                var source = entry["message"] as JObject;
                if (type == "user" && source != null && (string)source["role"] != "assistant")
                {
                    var text = ExtractText(source["content"]);
                    if (text.Length == 0) continue;
                    var internalMessage = (bool?)entry["isMeta"] == true || (bool?)entry["isSynthetic"] == true ||
                        (bool?)entry["isCompactSummary"] == true || entry["toolUseResult"] != null || entry["tool_use_result"] != null || entry["sourceToolAssistantUUID"] != null ||
                        (source["content"] as JArray ?? new JArray()).OfType<JObject>().Any(b => (string)b["type"] == "tool_result");
                    var submittedText = text;
                    JObject origin;
                    if (!internalMessage && (inputOrigins.TryGetValue(text, out origin) || TranscriptInputProvenance.ForSession(Path.GetFileNameWithoutExtension(file)).TryGetValue(text, out origin)))
                    {
                        internalMessage = (bool?)origin["internal"] ?? false;
                        text = (string)origin["text"] ?? text;
                    }
                    if (!internalMessage) turnId = (string)entry["uuid"] ?? "native-user-line-" + transcriptLine;
                    if (!internalMessage && title.Length == 0) title = OneLine(text, 64);
                    if (!internalMessage) search.AppendLine(text);
                    if (includeMessages) messages.Add(new JObject
                    {
                        ["id"] = (string)entry["uuid"] ?? Guid.NewGuid().ToString(), ["role"] = internalMessage ? "system" : "user", ["text"] = text,
                        ["workbenchSubmittedText"] = submittedText != text ? submittedText : null,
                        ["sourceKind"] = internalMessage ? "core-internal" : "user-input", ["turnId"] = turnId, ["sourceRole"] = "user",
                        ["time"] = (string)entry["timestamp"] ?? created, ["transcript"] = true
                    });
                }
                else if (source != null && (type == "assistant" || (string)source["role"] == "assistant"))
                {
                    var messageId = (string)source["id"] ?? (string)entry["uuid"] ?? Guid.NewGuid().ToString();
                    var text = ExtractText(source["content"]);
                    if (text.Length > 0) search.AppendLine(text);
                    var model = ((string)source["model"] ?? "").Trim();
                    if (model.Length > 0) models.Add(model);
                    var usage = source["usage"] as JObject;
                    if (usage != null)
                    {
                        var messageInput = (long?)usage["input_tokens"] ?? 0;
                        var messageOutput = (long?)usage["output_tokens"] ?? 0;
                        var messageCacheRead = (long?)usage["cache_read_input_tokens"] ?? 0;
                        var messageCacheCreate = (long?)usage["cache_creation_input_tokens"] ?? 0;
                        input += messageInput; output += messageOutput; cacheRead += messageCacheRead; cacheCreate += messageCacheCreate;
                        if (model.Length > 0) Accumulate(usageByModel, model, messageInput + messageCacheRead + messageCacheCreate, messageOutput,
                            messageInput + messageOutput + messageCacheRead + messageCacheCreate);
                    }
                    if (!includeMessages) continue;
                    var assistantKey = turnId + "|" + messageId;
                    JObject message;
                    if (!assistantByMessageId.TryGetValue(assistantKey, out message))
                    {
                        message = new JObject
                        {
                            ["id"] = (string)entry["uuid"] ?? messageId, ["role"] = "assistant", ["text"] = "",
                            ["time"] = (string)entry["timestamp"] ?? updated, ["providerName"] = model, ["workflow"] = new JArray(), ["transcript"] = true
                        };
                        assistantByMessageId[assistantKey] = message;
                        messages.Add(message);
                    }
                    if (text.Length > 0) message["text"] = JoinText((string)message["text"], text);
                    var blocks = source["content"] as JArray ?? new JArray();
                    message["turnId"] = turnId; message["coreMessageId"] = messageId; message["sourceRole"] = "assistant";
                    message["hasToolUse"] = (bool?)message["hasToolUse"] == true || blocks.OfType<JObject>().Any(block => (string)block["type"] == "tool_use");
                    if (source["stop_reason"]?.Type == JTokenType.String) message["stopReason"] = (string)source["stop_reason"];
                    var reason = (string)message["stopReason"] ?? "";
                    if (reason.Length > 0) message["terminalAnswer"] = reason == "end_turn" || reason == "stop_sequence";
                    else message.Remove("terminalAnswer");
                    message["incomplete"] = reason == "max_tokens";
                    foreach (var block in blocks.OfType<JObject>())
                    {
                        var blockType = (string)block["type"] ?? "";
                        if (blockType == "tool_use")
                        {
                            ((JArray)message["workflow"]).Add(new JObject
                            {
                                ["id"] = (string)block["id"] ?? Guid.NewGuid().ToString(), ["title"] = (string)block["name"] ?? "工具调用",
                                ["detail"] = Limit(block["input"] == null ? "" : block["input"].ToString(Formatting.Indented), 12000), ["state"] = "done", ["open"] = false
                            });
                        }
                        else if (blockType == "thinking" && !string.IsNullOrWhiteSpace((string)block["thinking"]))
                        {
                            ((JArray)message["workflow"]).Add(new JObject
                            {
                                ["id"] = messageId + ":reasoning:" + blocks.IndexOf(block), ["kind"] = "reasoning", ["title"] = "思考过程", ["detail"] = (string)block["thinking"], ["state"] = "done", ["open"] = false, ["expanded"] = false
                            });
                        }
                    }
                    if (usage != null) message["usage"] = new JObject
                    {
                        ["input"] = (long?)usage["input_tokens"] ?? 0,
                        ["output"] = (long?)usage["output_tokens"] ?? 0,
                        ["total"] = ((long?)usage["input_tokens"] ?? 0) + ((long?)usage["output_tokens"] ?? 0) +
                            ((long?)usage["cache_read_input_tokens"] ?? 0) + ((long?)usage["cache_creation_input_tokens"] ?? 0),
                        ["cacheRead"] = (long?)usage["cache_read_input_tokens"] ?? 0,
                        ["cacheCreate"] = (long?)usage["cache_creation_input_tokens"] ?? 0
                    };
                }
            }
            return new JObject
            {
                ["id"] = Path.GetFileNameWithoutExtension(file), ["title"] = title.Length == 0 ? "未命名会话" : title,
                ["workspace"] = cwd, ["gitBranch"] = branch, ["createdAt"] = created, ["updatedAt"] = updated,
                ["messages"] = messages, ["messageCount"] = messages.Count, ["searchText"] = Limit(search.ToString(), 200000),
                ["models"] = new JArray(models), ["usageByModel"] = new JArray(usageByModel.Select(pair => pair.Value)), ["usage"] = new JObject
                {
                    ["input_tokens"] = input, ["output_tokens"] = output, ["cache_read_input_tokens"] = cacheRead,
                    ["cache_creation_input_tokens"] = cacheCreate, ["total_tokens"] = input + output + cacheRead + cacheCreate
                }
            };
        }

        private static string TranscriptSourceWorkspace(string file)
        {
            try
            {
                var descriptor = JsonUtil.Read(file + ".workbench.json", new JObject()) as JObject ?? new JObject();
                var source = ((string)descriptor["sourceWorkspace"] ?? "").Trim();
                return source.Length > 0 ? Path.GetFullPath(source) : "";
            }
            catch { return ""; }
        }

        private static JObject ListTree(string workspace, string relative)
        {
            var root = NormalizeExistingDirectory(workspace, true);
            var target = ResolveInside(root, relative ?? "");
            if (!Directory.Exists(target)) throw new DirectoryNotFoundException("目录不存在");
            var values = new List<JObject>();
            foreach (var entry in Directory.EnumerateFileSystemEntries(target).Where(value => Path.GetFileName(value) != ".git").Take(500))
            {
                var info = File.GetAttributes(entry);
                var isDirectory = (info & FileAttributes.Directory) != 0;
                values.Add(new JObject
                {
                    ["name"] = Path.GetFileName(entry), ["path"] = Relative(root, entry), ["directory"] = isDirectory,
                    ["size"] = isDirectory ? 0 : new FileInfo(entry).Length, ["updatedAt"] = File.GetLastWriteTimeUtc(entry).ToString("o")
                });
            }
            return new JObject { ["root"] = root, ["path"] = Relative(root, target), ["entries"] = new JArray(values.OrderByDescending(v => (bool)v["directory"]).ThenBy(v => (string)v["name"])) };
        }

        private static JArray SearchFiles(string workspace, string query)
        {
            var root = NormalizeExistingDirectory(workspace, true);
            var needle = (query ?? "").Trim();
            if (needle.Length == 0) return new JArray();
            var ignored = new HashSet<string>(new[] { ".git", "node_modules", "bin", "obj", ".venv", "dist" }, StringComparer.OrdinalIgnoreCase);
            var results = new List<JObject>();
            var pending = new Stack<string>(); pending.Push(root);
            while (pending.Count > 0 && results.Count < 50)
            {
                var directory = pending.Pop();
                IEnumerable<string> entries;
                try { entries = Directory.EnumerateFileSystemEntries(directory); } catch { continue; }
                foreach (var entry in entries)
                {
                    var isDirectory = Directory.Exists(entry);
                    if (isDirectory)
                    {
                        if (!ignored.Contains(Path.GetFileName(entry))) pending.Push(entry);
                        continue;
                    }
                    var relative = Relative(root, entry);
                    if (relative.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    results.Add(new JObject { ["name"] = Path.GetFileName(entry), ["path"] = relative, ["fullPath"] = Path.GetFullPath(entry) });
                    if (results.Count >= 50) break;
                }
            }
            return new JArray(results.OrderBy(value => ((string)value["path"]).Length).ThenBy(value => (string)value["path"]));
        }

        private static JObject ReadFile(string workspace, string relative)
        {
            var root = NormalizeExistingDirectory(workspace, true);
            var file = ResolveInside(root, relative ?? "");
            if (!File.Exists(file)) throw new FileNotFoundException("文件不存在", file);
            var info = new FileInfo(file);
            if (info.Length > 3L * 1024 * 1024) throw new InvalidOperationException("文件超过 3 MB，请使用外部编辑器打开");
            var bytes = File.ReadAllBytes(file);
            if (bytes.Take(Math.Min(bytes.Length, 4096)).Any(value => value == 0)) throw new InvalidOperationException("二进制文件不能作为文本编辑");
            return new JObject { ["path"] = Relative(root, file), ["content"] = Encoding.UTF8.GetString(bytes), ["size"] = bytes.Length, ["updatedAt"] = info.LastWriteTimeUtc.ToString("o") };
        }

        private static JObject SaveFile(string workspace, string relative, string content)
        {
            var root = NormalizeExistingDirectory(workspace, true);
            var file = ResolveInside(root, relative ?? "");
            if (!File.Exists(file)) throw new FileNotFoundException("只允许保存已经存在的文件", file);
            var backup = file + ".claude-workbench.bak";
            File.Copy(file, backup, true);
            File.WriteAllText(file, content ?? "", new UTF8Encoding(false));
            return new JObject { ["saved"] = true, ["path"] = Relative(root, file), ["backup"] = backup };
        }

        private JObject GitStatus(string workspace)
        {
            var root = NormalizeExistingDirectory(workspace, true);
            var output = Run("git.exe", "status --porcelain=v1 -b", root, 12000);
            var lines = output.Output.Replace("\r\n", "\n").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var files = new JArray(lines.Skip(1).Select(line => new JObject
            {
                ["index"] = line.Length > 0 ? line.Substring(0, 1) : " ", ["worktree"] = line.Length > 1 ? line.Substring(1, 1) : " ",
                ["path"] = line.Length > 3 ? line.Substring(3).Trim() : line
            }));
            return new JObject { ["branch"] = lines.FirstOrDefault() ?? "", ["files"] = files, ["clean"] = files.Count == 0, ["error"] = output.Error };
        }

        private JObject GitDiff(string workspace, bool staged)
        {
            var root = NormalizeExistingDirectory(workspace, true);
            var result = Run("git.exe", staged ? "diff --cached --no-ext-diff --no-color" : "diff --no-ext-diff --no-color", root, 20000);
            return new JObject { ["staged"] = staged, ["diff"] = Limit(result.Output, 1000000), ["error"] = result.Error, ["exitCode"] = result.ExitCode };
        }

        private JObject GitAction(JObject body)
        {
            var root = NormalizeExistingDirectory((string)body["workspace"], true);
            var action = ((string)body["action"] ?? "").Trim().ToLowerInvariant();
            var paths = (body["paths"] as JArray ?? new JArray()).Select(value => (string)value).Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
            string arguments;
            if (action == "stage") arguments = "add -- " + string.Join(" ", paths.Select(Quote));
            else if (action == "unstage") arguments = "restore --staged -- " + string.Join(" ", paths.Select(Quote));
            else if (action == "commit")
            {
                var message = ((string)body["message"] ?? "").Trim();
                if (message.Length == 0) throw new InvalidOperationException("提交说明不能为空");
                arguments = "commit -m " + Quote(message);
            }
            else if (action == "switch")
            {
                var branch = ((string)body["branch"] ?? "").Trim();
                if (branch.Length == 0 || branch.Any(ch => char.IsWhiteSpace(ch) || ch == ';' || ch == '&')) throw new InvalidOperationException("无效分支名");
                arguments = "switch " + Quote(branch);
            }
            else if (action == "push") arguments = "push";
            else throw new InvalidOperationException("不支持的 Git 操作");
            var result = Run("git.exe", arguments, root, 30000);
            if (result.ExitCode != 0) throw new InvalidOperationException(result.Error.Length > 0 ? result.Error : result.Output);
            return new JObject { ["ok"] = true, ["output"] = result.Output, ["status"] = GitStatus(root) };
        }

        private static JObject Extensions(string workspace)
        {
            var root = NormalizeExistingDirectory(workspace, true);
            var userClaude = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
            var projectClaude = Path.Combine(root, ".claude");
            var skills = new JArray();
            var agents = new JArray();
            foreach (var baseDir in new[] { Path.Combine(userClaude, "skills"), Path.Combine(projectClaude, "skills"), AppPaths.SharedLibrary == null ? "" : Path.Combine(AppPaths.SharedLibrary, "skills"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex", "skills"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".agents", "skills") })
                if (Directory.Exists(baseDir)) foreach (var dir in Directory.EnumerateDirectories(baseDir).Where(value => !Path.GetFileName(value).StartsWith(".", StringComparison.Ordinal)))
                {
                    var scope = baseDir.StartsWith(projectClaude, StringComparison.OrdinalIgnoreCase) ? "project" : AppPaths.SharedLibrary != null && baseDir.StartsWith(AppPaths.SharedLibrary, StringComparison.OrdinalIgnoreCase) ? "shared" : baseDir.IndexOf(".codex", StringComparison.OrdinalIgnoreCase) >= 0 ? "codex" : baseDir.IndexOf(".agents", StringComparison.OrdinalIgnoreCase) >= 0 ? "agent" : "user";
                    var item = new JObject { ["name"] = Path.GetFileName(dir), ["path"] = dir, ["scope"] = scope, ["description"] = SkillDescription(Path.Combine(dir, "SKILL.md")),
                        ["delivery"] = scope == "shared" ? "matched-text-adapter" : "native-or-workbench", ["compatibility"] = scope == "shared" ? new JArray("claude", "codex", "dsh", "pi") : new JArray() };
                    if (scope == "project" || scope == "shared" || scope == "user") foreach (var property in ExtensionTrustPolicy.AssessSkill(dir, scope).Properties()) item[property.Name] = property.Value.DeepClone();
                    else item["active"] = true;
                    skills.Add(item);
                }
            foreach (var baseDir in new[] { Path.Combine(userClaude, "agents"), Path.Combine(projectClaude, "agents"), AppPaths.SharedLibrary == null ? "" : Path.Combine(AppPaths.SharedLibrary, "agents") })
                if (Directory.Exists(baseDir)) foreach (var file in Directory.EnumerateFiles(baseDir, "*.md"))
                {
                    var name = Path.GetFileNameWithoutExtension(file); var scope = baseDir.StartsWith(projectClaude, StringComparison.OrdinalIgnoreCase) ? "project" : baseDir.StartsWith(AppPaths.SharedLibrary, StringComparison.OrdinalIgnoreCase) ? "shared" : "user";
                    var item = new JObject { ["name"] = name, ["path"] = file, ["scope"] = scope };
                    foreach (var property in ExtensionTrustPolicy.AssessAgent(file, scope).Properties()) item[property.Name] = property.Value.DeepClone();
                    agents.Add(item);
                }
            var settings = MergeSettings(Path.Combine(userClaude, "settings.json"), Path.Combine(projectClaude, "settings.json"), Path.Combine(projectClaude, "settings.local.json"));
            var mcp = JsonUtil.Read(Path.Combine(root, ".mcp.json"), new JObject()) as JObject ?? new JObject();
            var sharedMcp = JsonUtil.Read(AppPaths.SharedMcpFile, new JObject()) as JObject ?? new JObject();
            var mergedMcpServers = new JObject();
            foreach (var property in (sharedMcp["mcpServers"] as JObject ?? new JObject()).Properties()) { var value = property.Value.DeepClone() as JObject ?? new JObject(); value["scope"] = "所有 Agent 共享"; mergedMcpServers[property.Name] = value; }
            foreach (var property in (mcp["mcpServers"] as JObject ?? new JObject()).Properties()) { var value = property.Value.DeepClone() as JObject ?? new JObject(); value["scope"] = "当前项目"; mergedMcpServers[property.Name] = value; }
            var hooks = settings["hooks"] as JObject ?? new JObject();
            var plugins = settings["enabledPlugins"] as JObject ?? new JObject();
            var trust = ExtensionTrustPolicy.WorkspaceSummary(root);
            JObject mcpRuntime;
            try
            {
                var trustedMcp = new JArray((trust["controls"] as JArray ?? new JArray()).OfType<JObject>()
                    .Where(item => ((bool?)item["active"] ?? false) && string.Equals((string)item["kind"], "mcp", StringComparison.OrdinalIgnoreCase))
                    .Select(item => item["path"]?.DeepClone()));
                mcpRuntime = McpRuntimePolicy.ValidateTrustedConfigs(trustedMcp, root);
                mcpRuntime["valid"] = true;
            }
            catch (Exception error)
            {
                mcpRuntime = new JObject { ["valid"] = false, ["error"] = error.Message, ["configCount"] = 0, ["serverCount"] = 0, ["servers"] = new JArray() };
            }
            return new JObject
            {
                ["skills"] = skills, ["agents"] = agents,
                ["mcpServers"] = RedactedMcpServers(mergedMcpServers.Count > 0 ? mergedMcpServers : settings["mcpServers"]),
                ["mcpRuntime"] = mcpRuntime,
                ["hooks"] = hooks, ["plugins"] = plugins, ["pluginCatalog"] = PluginCatalog(userClaude, plugins),
                ["trust"] = trust, ["controls"] = trust["controls"]?.DeepClone() ?? new JArray(),
                ["claudeMd"] = new JArray(FindClaudeMd(root).Take(100)),
                ["userRoot"] = userClaude, ["projectRoot"] = projectClaude,
                ["mcpFile"] = Path.Combine(root, ".mcp.json"), ["mcpFileExists"] = File.Exists(Path.Combine(root, ".mcp.json")), ["sharedMcpFile"] = AppPaths.SharedMcpFile, ["sharedMcpFileExists"] = File.Exists(AppPaths.SharedMcpFile)
            };
        }

        private static string SkillDescription(string file)
        {
            if (!File.Exists(file)) return "";
            try
            {
                foreach (var line in File.ReadLines(file).Take(40))
                    if (line.StartsWith("description:", StringComparison.OrdinalIgnoreCase)) return line.Substring(12).Trim().Trim('"', '\'');
            }
            catch { }
            return "";
        }

        private static JArray PluginCatalog(string userClaude, JObject enabledPlugins)
        {
            var result = new JArray();
            var sharedRoot = AppPaths.SharedLibrary == null ? "" : Path.Combine(AppPaths.SharedLibrary, "plugins");
            if (Directory.Exists(sharedRoot)) foreach (var dir in Directory.EnumerateDirectories(sharedRoot).Take(300))
            {
                var manifestPath = Path.Combine(dir, "plugin.json");
                if (!File.Exists(manifestPath)) manifestPath = Path.Combine(dir, ".codex-plugin", "plugin.json");
                if (!File.Exists(manifestPath)) continue;
                JObject manifest; try { manifest = JsonUtil.Read(manifestPath, new JObject()) as JObject ?? new JObject(); } catch { manifest = new JObject(); }
                result.Add(new JObject { ["id"] = "shared:" + Path.GetFileName(dir), ["name"] = (string)manifest["name"] ?? Path.GetFileName(dir),
                    ["description"] = (string)manifest["description"] ?? "", ["agent"] = "所有 Agent", ["scope"] = "shared", ["enabled"] = false, ["delivery"] = "catalog-only",
                    ["path"] = dir, ["manifestPath"] = manifestPath });
            }
            var root = Path.Combine(userClaude, "plugins", "marketplaces");
            if (Directory.Exists(root)) foreach (var marketplace in Directory.EnumerateDirectories(root))
            {
                var pluginRoot = Path.Combine(marketplace, "plugins");
                if (!Directory.Exists(pluginRoot)) continue;
                foreach (var dir in Directory.EnumerateDirectories(pluginRoot).Take(300))
                {
                    var name = Path.GetFileName(dir);
                    var manifestPath = Path.Combine(dir, ".claude-plugin", "plugin.json");
                    JObject manifest; try { manifest = JsonUtil.Read(manifestPath, new JObject()) as JObject ?? new JObject(); } catch { manifest = new JObject(); }
                    var id = name + "@" + Path.GetFileName(marketplace);
                    result.Add(new JObject { ["id"] = id, ["name"] = (string)manifest["name"] ?? name, ["description"] = (string)manifest["description"] ?? "", ["marketplace"] = Path.GetFileName(marketplace), ["agent"] = "Claude", ["enabled"] = (bool?)enabledPlugins[id] ?? false, ["path"] = dir });
                }
            }
            var codexRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex", "plugins", "cache");
            if (Directory.Exists(codexRoot)) foreach (var publisher in Directory.EnumerateDirectories(codexRoot).Take(20))
                foreach (var package in Directory.EnumerateDirectories(publisher).Take(100))
                    foreach (var version in Directory.EnumerateDirectories(package).Take(10))
                    {
                        var manifestPath = Path.Combine(version, ".codex-plugin", "plugin.json");
                        if (!File.Exists(manifestPath)) manifestPath = Path.Combine(version, "plugin.json");
                        if (!File.Exists(manifestPath)) continue;
                        JObject manifest; try { manifest = JsonUtil.Read(manifestPath, new JObject()) as JObject ?? new JObject(); } catch { manifest = new JObject(); }
                        var name = (string)manifest["name"] ?? Path.GetFileName(package);
                        result.Add(new JObject { ["id"] = "codex:" + Path.GetFileName(publisher) + "/" + Path.GetFileName(package) + "/" + Path.GetFileName(version),
                            ["name"] = name, ["description"] = (string)manifest["description"] ?? "", ["agent"] = "Codex", ["cached"] = true, ["enabled"] = false,
                            ["path"] = version, ["manifestPath"] = manifestPath });
                    }
            return result;
        }

        private static JObject ExtensionContent(string workspace, string kind, string name, string itemPath)
        {
            var catalog = Extensions(workspace);
            if (kind == "skill")
            {
                var item = (catalog["skills"] as JArray ?? new JArray()).OfType<JObject>().FirstOrDefault(value => string.Equals((string)value["name"], name, StringComparison.OrdinalIgnoreCase) && string.Equals((string)value["path"], itemPath, StringComparison.OrdinalIgnoreCase));
                if (item == null) throw new InvalidOperationException("Skill 不存在");
                var file = Path.Combine((string)item["path"], "SKILL.md");
                return new JObject { ["name"] = name, ["kind"] = kind, ["description"] = item["description"], ["content"] = File.Exists(file) ? Limit(File.ReadAllText(file), 100000) : "", ["active"] = item["active"] };
            }
            if (kind == "plugin")
            {
                var item = (catalog["pluginCatalog"] as JArray ?? new JArray()).OfType<JObject>().FirstOrDefault(value => string.Equals((string)value["id"], name, StringComparison.OrdinalIgnoreCase) && string.Equals((string)value["path"], itemPath, StringComparison.OrdinalIgnoreCase));
                if (item == null) throw new InvalidOperationException("Plugin 不存在");
                var file = (string)item["manifestPath"] ?? Path.Combine((string)item["path"], ".claude-plugin", "plugin.json");
                return new JObject { ["name"] = item["name"], ["kind"] = kind, ["description"] = item["description"], ["content"] = File.Exists(file) ? Limit(File.ReadAllText(file), 100000) : "", ["active"] = item["enabled"] };
            }
            throw new InvalidOperationException("不支持的扩展类型");
        }

        private static async Task<JObject> CuratedDescriptionsAsync(JObject body)
        {
            var items = body["items"] as JArray ?? new JArray();
            var result = new JArray();
            foreach (var token in items.OfType<JObject>().Take(24))
            {
                var url = ((string)token["url"] ?? "").Trim();
                var item = (JObject)token.DeepClone();
                try
                {
                    Uri parsed;
                    if (!Uri.TryCreate(url, UriKind.Absolute, out parsed) || parsed.Scheme != Uri.UriSchemeHttps)
                        throw new InvalidOperationException("来源必须是 HTTPS");
                    var allowed = parsed.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) || parsed.Host.Equals("developers.openai.com", StringComparison.OrdinalIgnoreCase);
                    if (!allowed) throw new InvalidOperationException("来源域名不在官方白名单");
                    var fetchUrl = url;
                    if (parsed.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
                    {
                        var parts = parsed.AbsolutePath.Trim('/').Split('/');
                        if (parts.Length < 2) throw new InvalidOperationException("GitHub 仓库地址无效");
                        fetchUrl = "https://api.github.com/repos/" + parts[0] + "/" + parts[1];
                    }
                    using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                    using (var request = new HttpRequestMessage(HttpMethod.Get, fetchUrl))
                    {
                        request.Headers.UserAgent.ParseAdd("OpenAgentWorkbench/curated-description");
                        using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
                        {
                            response.EnsureSuccessStatusCode();
                            var bytes = await ReadLimitedHttpContentAsync(response.Content, 512 * 1024);
                            var text = Encoding.UTF8.GetString(bytes);
                            var document = fetchUrl.IndexOf("api.github.com", StringComparison.OrdinalIgnoreCase) >= 0 ? JObject.Parse(text) : null;
                            var description = document?["description"]?.ToString() ?? ExtractMetaDescription(text);
                            if (String.IsNullOrWhiteSpace(description)) throw new InvalidDataException("官方来源没有基本描述");
                            item["description"] = Limit(description.Trim(), 500);
                            item["basicDescription"] = item["description"];
                            item["descriptionSource"] = fetchUrl;
                            item["descriptionFetchedAt"] = DateTimeOffset.UtcNow.ToString("o");
                            item["descriptionStatus"] = "refreshed";
                        }
                    }
                }
                catch (Exception error)
                {
                    item["descriptionStatus"] = "fallback";
                    item["descriptionError"] = Limit(error.Message, 240);
                    item["description"] = item["description"] ?? item["name"]?.ToString() ?? "官方来源";
                }
                result.Add(item);
            }
            return new JObject { ["items"] = result, ["fetchedAt"] = DateTimeOffset.UtcNow.ToString("o"), ["source"] = "official-whitelist" };
        }

        private static string ExtractMetaDescription(string html)
        {
            var match = System.Text.RegularExpressions.Regex.Match(html ?? "", "<meta[^>]+(?:name|property)=[\\\"'](?:description|og:description)[\\\"'][^>]+content=[\\\"']([^\\\"']+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : "";
        }
        private static async Task<JObject> DshCatalogAsync()
        {
            lock (DshCatalogGate)
                if (_dshCatalogCache != null && DateTimeOffset.UtcNow - _dshCatalogFetchedAt < TimeSpan.FromHours(1)) return (JObject)_dshCatalogCache.DeepClone();
            const string endpoint = "https://registry.npmjs.org/-/v1/search?text=scope%3Adeepseek-ai&size=250";
            string data;
            try
            {
                using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) })
                using (var request = new HttpRequestMessage(HttpMethod.Get, endpoint))
                {
                    request.Headers.UserAgent.ParseAdd("ClaudeCodeWorkbench/6.4");
                    using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
                    {
                        response.EnsureSuccessStatusCode();
                        if (response.Content.Headers.ContentLength > 3 * 1024 * 1024) throw new InvalidDataException("官方包目录超过大小限制");
                        using (var stream = await response.Content.ReadAsStreamAsync())
                        using (var buffer = new MemoryStream())
                        {
                            var chunk = new byte[8192]; int read;
                            while ((read = await stream.ReadAsync(chunk, 0, chunk.Length)) > 0)
                            {
                                if (buffer.Length + read > 3 * 1024 * 1024) throw new InvalidDataException("官方包目录超过大小限制");
                                buffer.Write(chunk, 0, read);
                            }
                            data = Encoding.UTF8.GetString(buffer.ToArray());
                        }
                    }
                }
                var source = JObject.Parse(data);
                var packages = new JArray((source["objects"] as JArray ?? new JArray()).OfType<JObject>()
                    .Select(value => value["package"] as JObject).Where(value => value != null)
                    .Where(value => ((string)value["name"] ?? "").StartsWith("@deepseek-ai/dsh", StringComparison.Ordinal))
                    .Select(value => new JObject { ["name"] = (string)value["name"], ["version"] = (string)value["version"] ?? "",
                        ["description"] = Limit((string)value["description"] ?? "", 300), ["publisher"] = "DeepSeek AI",
                        ["url"] = "https://www.npmjs.com/package/" + (string)value["name"], ["agent"] = "DSHarness" })
                    .OrderBy(value => (string)value["name"]));
                var result = new JObject { ["source"] = "npmjs.org · @deepseek-ai", ["officialRepository"] = "https://github.com/deepseek-ai/deepseek-harness",
                    ["fetchedAt"] = DateTimeOffset.UtcNow.ToString("o"), ["items"] = packages, ["readOnly"] = true };
                lock (DshCatalogGate) { _dshCatalogCache = result; _dshCatalogFetchedAt = DateTimeOffset.UtcNow; }
                return (JObject)result.DeepClone();
            }
            catch (Exception error)
            {
                lock (DshCatalogGate) if (_dshCatalogCache != null)
                {
                    var stale = (JObject)_dshCatalogCache.DeepClone(); stale["stale"] = true; stale["error"] = Limit(error.Message, 300); return stale;
                }
                return new JObject { ["source"] = "npmjs.org · @deepseek-ai", ["items"] = new JArray(), ["error"] = Limit(error.Message, 300), ["readOnly"] = true };
            }
        }

        private static async Task<JObject> DownloadDshPackageAsync(JObject body)
        {
            var name = ((string)body["name"] ?? "").Trim();
            var version = ((string)body["version"] ?? "").Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^@deepseek-ai/dsh[a-z0-9-]*$", System.Text.RegularExpressions.RegexOptions.CultureInvariant) ||
                !System.Text.RegularExpressions.Regex.IsMatch(version, @"^[0-9A-Za-z][0-9A-Za-z.+-]{0,99}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                throw new InvalidOperationException("只允许下载目录列出的 @deepseek-ai/dsh 官方包和明确版本");

            var packageUrl = "https://registry.npmjs.org/" + name.Replace("/", "%2f");
            JObject package;
            using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) })
            using (var response = await client.GetAsync(packageUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                var metadata = await ReadLimitedHttpContentAsync(response.Content, 2 * 1024 * 1024);
                var document = JObject.Parse(Encoding.UTF8.GetString(metadata));
                package = document["versions"]?[version] as JObject;
                if (package == null || !string.Equals((string)package["name"], name, StringComparison.Ordinal) || !string.Equals((string)package["version"], version, StringComparison.Ordinal))
                    throw new InvalidOperationException("npm registry 没有返回匹配的官方包和版本");
                var repository = ((string)package["repository"]?["url"] ?? "").Replace("git+", "").TrimEnd('/');
                if (repository.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) repository = repository.Substring(0, repository.Length - 4);
                if (!string.Equals(repository, "https://github.com/deepseek-ai/deepseek-harness", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("包的仓库来源与 DSHarness 官方仓库不符");
            }

            var dist = package["dist"] as JObject ?? throw new InvalidOperationException("npm 包缺少 dist 元数据");
            var tarball = (string)dist["tarball"] ?? "";
            var integrity = (string)dist["integrity"] ?? "";
            var shasum = ((string)dist["shasum"] ?? "").Trim();
            Uri tarballUri;
            if (!Uri.TryCreate(tarball, UriKind.Absolute, out tarballUri) || tarballUri.Scheme != Uri.UriSchemeHttps || !string.Equals(tarballUri.Host, "registry.npmjs.org", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("npm tarball 必须来自 HTTPS registry.npmjs.org");
            var maxBytes = 64L * 1024 * 1024;
            var id = Guid.NewGuid().ToString("N");
            var directory = Path.Combine(AppPaths.SharedLibrary, "dsh-staging", id);
            Directory.CreateDirectory(directory);
            var safeFile = name.Substring("@deepseek-ai/".Length) + "-" + version + ".tgz";
            var archivePath = Path.Combine(directory, safeFile);
            byte[] archive;
            var bashCommand = BuildDshBashDownloadCommand(tarballUri.AbsoluteUri, archivePath, integrity, shasum);
            try
            {
                await RunDshBashDownloadAsync(bashCommand);
                archive = File.ReadAllBytes(archivePath);
                if (archive.LongLength > maxBytes) throw new InvalidDataException("下载内容超过大小限制");
            }
            catch
            {
                try { if (File.Exists(archivePath)) File.Delete(archivePath); } catch { }
                try { if (Directory.Exists(directory)) Directory.Delete(directory, true); } catch { }
                throw;
            }
            var integrityOk = false;
            if (integrity.StartsWith("sha512-", StringComparison.Ordinal))
            {
                var expected = Convert.FromBase64String(integrity.Substring("sha512-".Length));
                using (var sha = SHA512.Create()) integrityOk = FixedTimeEquals(expected, sha.ComputeHash(archive));
            }
            if (!integrityOk && shasum.Length == 40 && shasum.All(Uri.IsHexDigit))
            {
                using (var sha = SHA1.Create()) integrityOk = string.Equals(BitConverter.ToString(sha.ComputeHash(archive)).Replace("-", ""), shasum, StringComparison.OrdinalIgnoreCase);
            }
            if (!integrityOk) throw new InvalidDataException("npm tarball 完整性校验失败，未写入共享库");

            var result = new JObject
            {
                ["id"] = id, ["name"] = name, ["version"] = version, ["path"] = archivePath,
                ["size"] = archive.Length, ["integrity"] = integrity, ["repository"] = "https://github.com/deepseek-ai/deepseek-harness",
                ["scope"] = "agent-exclusive", ["agent"] = "DSHarness", ["compatibleHarnesses"] = new JArray("dsh"), ["executed"] = false,
                ["bashCommand"] = bashCommand
            };
            JsonUtil.WriteAtomic(Path.Combine(directory, "package.json"), package);
            JsonUtil.WriteAtomic(Path.Combine(directory, "staging.json"), result);
            return result;
        }

        private static JObject BuildDshGeneralAdapterReport(JObject body)
        {
            var capabilities = body["capabilities"] as JArray;
            var items = new JArray();
            if (capabilities == null || capabilities.Count == 0)
            {
                capabilities = new JArray("skill-markdown", "mcp-server-config", "runtime-code", "event-hook", "ui-plugin");
            }
            foreach (var token in capabilities)
            {
                var capability = (token as JObject)?["type"]?.ToString() ?? token?.ToString() ?? "unknown";
                var normalized = capability.Trim().ToLowerInvariant();
                string status, target, reason;
                if (normalized.Contains("skill") || normalized.Contains("markdown") || normalized.Contains("prompt"))
                {
                    status = "auto-adaptable"; target = "general.skill.v1"; reason = "纯文本步骤可转换为共享 Skill；工具权限仍按目标内核重新校验";
                }
                else if (normalized.Contains("mcp") || normalized.Contains("server") || normalized.Contains("tool-config"))
                {
                    status = "conversation-required"; target = "general.mcp.v1"; reason = "可提取服务器声明，但命令、环境变量和权限必须由对话逐项确认";
                }
                else if (normalized.Contains("runtime") || normalized.Contains("code") || normalized.Contains("event") || normalized.Contains("hook"))
                {
                    status = "unsupported"; target = ""; reason = "依赖 DSHarness 运行时、事件或代码生命周期，不能安全地自动变成共享接口";
                }
                else if (normalized.Contains("ui") || normalized.Contains("panel"))
                {
                    status = "unsupported"; target = ""; reason = "内核专属 UI 扩展没有广义运行时契约";
                }
                else
                {
                    status = "conversation-required"; target = "general.extension.v1"; reason = "能力类型不明确，需要对话读取 manifest 和行为后决定映射";
                }
                items.Add(new JObject { ["sourceCapability"] = capability, ["targetInterface"] = target, ["status"] = status, ["reason"] = reason, ["shared"] = false });
            }
            var auto = items.OfType<JObject>().Count(x => (string)x["status"] == "auto-adaptable");
            var unsupported = items.OfType<JObject>().Count(x => (string)x["status"] == "unsupported");
            return new JObject
            {
                ["schemaVersion"] = 1,
                ["adapter"] = "dsharness-to-general",
                ["sourceScope"] = "agent-exclusive",
                ["sourceHarness"] = "dsh",
                ["targetScope"] = "shared-candidate",
                ["automatic"] = true,
                ["conversationConversionRequired"] = true,
                ["items"] = items,
                ["summary"] = new JObject { ["autoAdaptable"] = auto, ["conversationRequired"] = items.OfType<JObject>().Count(x => (string)x["status"] == "conversation-required"), ["unsupported"] = unsupported },
                ["warning"] = unsupported > 0 ? "部分能力无法转换为广义共享接口；完成对话转换后仍必须保留未适配清单。" : "自动计划只生成共享候选，不会把原始 DSHarness 包直接放入共享区。"
            };
        }
        private static async Task<byte[]> ReadLimitedHttpContentAsync(HttpContent content, long maximum)
        {
            if (content.Headers.ContentLength.HasValue && content.Headers.ContentLength.Value > maximum)
                throw new InvalidDataException("下载内容超过大小限制");
            using (var input = await content.ReadAsStreamAsync())
            using (var output = new MemoryStream())
            {
                var buffer = new byte[8192]; int read;
                while ((read = await input.ReadAsync(buffer, 0, buffer.Length)) > 0)
                {
                    if (output.Length + read > maximum) throw new InvalidDataException("下载内容超过大小限制");
                    output.Write(buffer, 0, read);
                }
                return output.ToArray();
            }
        }

        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length) return false;
            var different = 0; for (var i = 0; i < left.Length; i++) different |= left[i] ^ right[i];
            return different == 0;
        }

        private static string BuildDshBashDownloadCommand(string url, string windowsPath, string integrity, string shasum)
        {
            var full = Path.GetFullPath(windowsPath);
            var target = full.Length > 2 && full[1] == ':' ? "/mnt/" + char.ToLowerInvariant(full[0]) + full.Substring(2).Replace('\\', '/') : full.Replace('\\', '/');
            target = target.Replace("'", "'\\''");
            var expected = integrity.StartsWith("sha512-", StringComparison.Ordinal) ? integrity.Substring(7) : "";
            var expectedSha1 = shasum ?? "";
            return "mkdir -p '" + target.Substring(0, target.LastIndexOf('/')) + "' && curl --fail --location --proto '=https' --proto-redir '=https' --tlsv1.2 '" + url + "' -o '" + target + "' && " +
                (expected.Length > 0 ? "test \"$(openssl dgst -sha512 -binary '" + target + "' | openssl base64 -A)\" = '" + expected + "'" : "test \"$(sha1sum '" + target + "' | cut -d ' ' -f1)\" = '" + expectedSha1 + "'");
        }

        private static async Task RunDshBashDownloadAsync(string command)
        {
            var start = new ProcessStartInfo("bash.exe", "--noprofile --norc -c " + Quote(command))
            {
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var process = new Process { StartInfo = start })
            {
                try { if (!process.Start()) throw new InvalidOperationException("无法启动 Bash 下载器"); }
                catch (Exception error) { throw new InvalidOperationException("找不到 Bash/WSL。请安装 Bash 后重试；未执行任何包代码。", error); }
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(120000))
                {
                    try { process.Kill(); } catch { }
                    throw new TimeoutException("Bash 下载超过 120 秒，已停止下载进程");
                }
                await Task.WhenAll(stdout, stderr);
                if (process.ExitCode != 0)
                {
                    var detail = (stderr.Result ?? "").Trim();
                    if (detail.Length > 400) detail = detail.Substring(0, 400);
                    throw new InvalidOperationException("Bash 下载或 registry 完整性检查失败：" + (detail.Length == 0 ? "exit " + process.ExitCode : detail));
                }
            }
        }

        private static JObject RedactedMcpServers(JToken token)
        {
            var result = new JObject();
            var servers = token as JObject ?? new JObject();
            foreach (var property in servers.Properties())
            {
                var server = property.Value as JObject ?? new JObject();
                var command = ((string)server["command"] ?? "").Trim();
                var url = ((string)server["url"] ?? "").Trim();
                Uri parsed;
                if (Uri.TryCreate(url, UriKind.Absolute, out parsed)) url = parsed.GetLeftPart(UriPartial.Authority);
                if (command.Length > 0)
                {
                    try { command = Path.GetFileName(command.Trim('"')); }
                    catch { command = "configured"; }
                }
                result[property.Name] = new JObject
                {
                    ["command"] = command,
                    ["url"] = url,
                    ["argumentCount"] = server["args"] is JArray args ? args.Count : 0,
                    ["environmentKeys"] = server["env"] is JObject env ? new JArray(env.Properties().Select(item => item.Name)) : new JArray(),
                    ["scope"] = (string)server["scope"] ?? "Agent 专属",
                    ["redacted"] = true
                };
            }
            return result;
        }

        private static JObject ScaffoldExtension(JObject body)
        {
            var root = NormalizeExistingDirectory((string)body["workspace"], true);
            var type = ((string)body["type"] ?? "").Trim().ToLowerInvariant();
            var name = ((string)body["name"] ?? "").Trim();
            if (name.Length < 2 || name.Length > 64 || name.Any(ch => !char.IsLetterOrDigit(ch) && ch != '-' && ch != '_'))
                throw new InvalidOperationException("名称只能包含字母、数字、连字符和下划线，长度为 2-64");
            var claudeRoot = AppPaths.SharedLibrary;
            string file;
            string content;
            if (type == "skill")
            {
                file = Path.Combine(claudeRoot, "skills", name, "SKILL.md");
                content = "---\nname: " + name + "\ndescription: 请补充这个 Skill 的适用场景和触发条件\n---\n\n# " + name + "\n\n请在这里编写执行步骤、约束和验收标准。\n";
            }
            else if (type == "agent")
            {
                file = Path.Combine(claudeRoot, "agents", name + ".md");
                content = "---\nname: " + name + "\ndescription: 请补充这个 Subagent 的职责\ntools: Read, Glob, Grep\n---\n\n你是一个专注于明确职责的 Subagent。请补充工作方法和输出要求。\n";
            }
            else throw new InvalidOperationException("仅支持创建 Skill 或 Agent");
            if (File.Exists(file)) throw new InvalidOperationException("同名扩展已经存在");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, content, new UTF8Encoding(false));
            var extensionPath = type == "skill" ? Path.GetDirectoryName(file) : file;
            var trust = ExtensionTrustPolicy.SetLocalTrust(type, extensionPath, true);
            SkillCatalog.Invalidate();
            return new JObject { ["ok"] = true, ["type"] = type, ["name"] = name, ["path"] = file, ["trust"] = trust };
        }

        private static JObject TrustExtension(JObject body)
        {
            var root = NormalizeExistingDirectory((string)body["workspace"], true);
            var type = ((string)body["type"] ?? "").Trim().ToLowerInvariant();
            var name = ((string)body["name"] ?? "").Trim();
            var trusted = (bool?)body["trusted"] ?? true;
            if (type == "control")
            {
                var controlTrust = ExtensionTrustPolicy.SetControlTrust(root, name, trusted);
                return new JObject { ["ok"] = true, ["type"] = type, ["name"] = name, ["trust"] = controlTrust };
            }
            if (name.Length < 1 || name.Any(ch => !char.IsLetterOrDigit(ch) && ch != '-' && ch != '_')) throw new InvalidOperationException("扩展名称无效");
            var projectClaude = Path.Combine(root, ".claude");
            string path;
            if (type == "skill") path = ResolveInside(projectClaude, Path.Combine("skills", name));
            else if (type == "agent") path = ResolveInside(projectClaude, Path.Combine("agents", name + ".md"));
            else throw new InvalidOperationException("仅支持授权项目级 Skill 或 Agent");
            if ((type == "skill" && !Directory.Exists(path)) || (type == "agent" && !File.Exists(path))) throw new FileNotFoundException("扩展不存在", path);
            var trust = ExtensionTrustPolicy.SetLocalTrust(type, path, trusted);
            SkillCatalog.Invalidate();
            return new JObject { ["ok"] = true, ["type"] = type, ["name"] = name, ["trust"] = trust };
        }

        private static JObject DeleteExtension(JObject body)
        {
            var root = NormalizeExistingDirectory((string)body["workspace"], true);
            var type = ((string)body["type"] ?? "").Trim().ToLowerInvariant();
            var name = ((string)body["name"] ?? "").Trim();
            if (name.Length < 1 || name.Any(ch => !char.IsLetterOrDigit(ch) && ch != '-' && ch != '_')) throw new InvalidOperationException("扩展名称无效");
            var projectClaude = Path.Combine(root, ".claude");
            if (type == "skill")
            {
                var directory = ResolveInside(projectClaude, Path.Combine("skills", name));
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
            else if (type == "agent")
            {
                var file = ResolveInside(projectClaude, Path.Combine("agents", name + ".md"));
                if (File.Exists(file)) File.Delete(file);
                var metadata = ResolveInside(projectClaude, Path.Combine("agents", "." + name + ".workbench-package.json"));
                if (File.Exists(metadata)) File.Delete(metadata);
            }
            else throw new InvalidOperationException("仅支持删除项目级 Skill 或 Agent");
            SkillCatalog.Invalidate();
            return new JObject { ["ok"] = true, ["type"] = type, ["name"] = name };
        }

        private async Task<JObject> ImportExtension(JObject body)
        {
            if (_window == null) throw new InvalidOperationException("当前窗口不可用");
            var workspace = NormalizeExistingDirectory((string)body["workspace"], true);
            var requestedPath = ((string)body["path"] ?? "").Trim();
            var packagePath = requestedPath.Length > 0 ? requestedPath : await _window.SelectExtensionPackageAsync();
            if (string.IsNullOrWhiteSpace(packagePath)) return new JObject { ["cancelled"] = true };
            packagePath = Path.GetFullPath(packagePath);
            if (!File.Exists(packagePath) || !string.Equals(Path.GetExtension(packagePath), ".zip", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("请选择 ZIP 格式的扩展包");
            if (new FileInfo(packagePath).Length > 48L * 1024 * 1024) throw new InvalidOperationException("扩展 ZIP 不能超过 48 MB");
            var incomingRoot = Path.Combine(AppPaths.Data, ".extension-incoming-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(incomingRoot);
            try
            {
                using (var archive = ZipFile.OpenRead(packagePath))
                {
                    if (archive.Entries.Count == 0 || archive.Entries.Count > 300) throw new InvalidOperationException("扩展 ZIP 必须包含 1-300 个文件");
                    long expanded = 0;
                    foreach (var entry in archive.Entries)
                    {
                        var relative = SafeZipRelative(entry.FullName); expanded += entry.Length;
                        if (expanded > 96L * 1024 * 1024) throw new InvalidOperationException("扩展 ZIP 解压后不能超过 96 MB");
                        var destination = ResolveInside(incomingRoot, relative);
                        if (entry.FullName.EndsWith("/", StringComparison.Ordinal)) { Directory.CreateDirectory(destination); continue; }
                        var extension = Path.GetExtension(destination).ToLowerInvariant();
                        var allowed = new[] { ".json", ".md", ".txt", ".yaml", ".yml", ".png", ".jpg", ".jpeg", ".webp", ".py", ".js", ".ts", ".ps1", ".sh" };
                        if (!allowed.Contains(extension)) throw new InvalidOperationException("扩展包包含不允许的文件类型：" + extension);
                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        using (var sourceStream = entry.Open()) using (var targetStream = File.Create(destination)) sourceStream.CopyTo(targetStream);
                    }
                }
                var manifests = Directory.EnumerateFiles(incomingRoot, "manifest.json", SearchOption.AllDirectories).ToArray();
                if (manifests.Length != 1) throw new InvalidOperationException("扩展 ZIP 必须且只能包含一个 manifest.json");
                return InstallExtensionFromManifest(workspace, manifests[0]);
            }
            finally { if (Directory.Exists(incomingRoot)) Directory.Delete(incomingRoot, true); }
        }

        private JObject InstallExtensionFromManifest(string workspace, string manifestPath)
        {
            var manifest = JsonUtil.Read(manifestPath, new JObject()) as JObject ?? new JObject();
            var type = ((string)manifest["type"] ?? "").Trim().ToLowerInvariant();
            if (type != "skill" && type != "agent") throw new InvalidOperationException("扩展 manifest.type 仅支持 skill 或 agent");
            var id = ((string)manifest["id"] ?? "").Trim().ToLowerInvariant();
            if (id.Length < 2 || id.Length > 64 || id.Any(ch => !char.IsLetterOrDigit(ch) && ch != '-' && ch != '_')) throw new InvalidOperationException("扩展 id 只能使用字母、数字、- 和 _，长度 2-64");
            var sourceRoot = Path.GetDirectoryName(Path.GetFullPath(manifestPath));
            var trust = ValidateSkinPackage(manifest, sourceRoot);
            var projectClaude = AppPaths.SharedLibrary; Directory.CreateDirectory(projectClaude);
            if (type == "agent")
            {
                var sourceFile = new[] { Path.Combine(sourceRoot, "agent.md"), Path.Combine(sourceRoot, id + ".md") }.FirstOrDefault(File.Exists);
                if (sourceFile == null) throw new InvalidOperationException("Subagent 包必须包含 agent.md 或 " + id + ".md");
                var targetDir = Path.Combine(projectClaude, "agents"); Directory.CreateDirectory(targetDir);
                var target = ResolveInside(targetDir, id + ".md"); var incoming = target + ".incoming"; var backup = target + ".bak";
                File.Copy(sourceFile, incoming, true); if (File.Exists(target)) File.Replace(incoming, target, backup, true); else File.Move(incoming, target);
                var metadata = ExtensionTrustPolicy.ManagedMetadata(PackageMetadata(manifest, trust), "agent", target, (string)trust["signatureStatus"]);
                JsonUtil.WriteAtomic(ResolveInside(targetDir, "." + id + ".workbench-package.json"), metadata);
                SkillCatalog.Invalidate();
                return new JObject { ["ok"] = true, ["type"] = type, ["name"] = id, ["path"] = target, ["signatureStatus"] = trust["signatureStatus"] };
            }
            var skillFile = Path.Combine(sourceRoot, "SKILL.md");
            if (!File.Exists(skillFile)) throw new InvalidOperationException("Skill 包必须包含 SKILL.md");
            var skillsRoot = Path.Combine(projectClaude, "skills"); Directory.CreateDirectory(skillsRoot);
            var targetRoot = ResolveInside(skillsRoot, id); var installRoot = ResolveInside(skillsRoot, ".install-" + id + "-" + Guid.NewGuid().ToString("N"));
            CopyDirectory(sourceRoot, installRoot, manifestPath);
            var skillMetadata = ExtensionTrustPolicy.ManagedMetadata(PackageMetadata(manifest, trust), "skill", installRoot, (string)trust["signatureStatus"]);
            JsonUtil.WriteAtomic(Path.Combine(installRoot, ".workbench-package.json"), skillMetadata);
            var backupRoot = ResolveInside(skillsRoot, ".backup-" + id + "-" + Guid.NewGuid().ToString("N"));
            try { if (Directory.Exists(targetRoot)) Directory.Move(targetRoot, backupRoot); Directory.Move(installRoot, targetRoot); if (Directory.Exists(backupRoot)) Directory.Delete(backupRoot, true); }
            catch { if (!Directory.Exists(targetRoot) && Directory.Exists(backupRoot)) Directory.Move(backupRoot, targetRoot); throw; }
            finally { if (Directory.Exists(installRoot)) Directory.Delete(installRoot, true); }
            SkillCatalog.Invalidate();
            return new JObject { ["ok"] = true, ["type"] = type, ["name"] = id, ["path"] = Path.Combine(targetRoot, "SKILL.md"), ["signatureStatus"] = trust["signatureStatus"] };
        }

        private static JObject PackageMetadata(JObject manifest, JObject trust)
        {
            return new JObject { ["id"] = manifest["id"], ["type"] = manifest["type"], ["name"] = manifest["name"] ?? manifest["id"], ["version"] = manifest["version"] ?? "0.0.0", ["minAppVersion"] = manifest["minAppVersion"] ?? "", ["maxAppVersion"] = manifest["maxAppVersion"] ?? "", ["signatureStatus"] = trust["signatureStatus"], ["publisherThumbprint"] = trust["publisherThumbprint"], ["permissions"] = trust["permissions"]?.DeepClone() ?? new JArray(), ["permissionPolicy"] = trust["permissionPolicy"], ["signatureVersion"] = trust["signatureVersion"] ?? 0, ["installedAt"] = ProviderStore.NowIso() };
        }

        private static void CopyDirectory(string sourceRoot, string targetRoot, string manifestPath)
        {
            Directory.CreateDirectory(targetRoot);
            foreach (var file in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(manifestPath), StringComparison.OrdinalIgnoreCase)) continue;
                var relative = file.Substring(sourceRoot.TrimEnd(Path.DirectorySeparatorChar).Length).TrimStart(Path.DirectorySeparatorChar);
                var target = ResolveInside(targetRoot, relative); Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(file, target, true);
            }
        }

        private JArray ListSkins()
        {
            Directory.CreateDirectory(SkinRoot);
            var result = new JArray();
            foreach (var file in Directory.EnumerateFiles(SkinRoot, "manifest.json", SearchOption.AllDirectories))
            {
                var manifest = JsonUtil.Read(file, new JObject()) as JObject;
                if (manifest == null || string.IsNullOrWhiteSpace((string)manifest["id"])) continue;
                manifest["imported"] = true;
                result.Add(manifest);
            }
            return result;
        }

        private async Task<JObject> ImportSkin(JObject body)
        {
            if (_window == null) throw new InvalidOperationException("当前窗口不可用");
            var requestedPath = ((string)body["path"] ?? "").Trim();
            var packagePath = requestedPath.Length > 0 ? requestedPath : await _window.SelectSkinPackageAsync();
            if (string.IsNullOrWhiteSpace(packagePath)) return new JObject { ["cancelled"] = true };
            packagePath = Path.GetFullPath(packagePath);
            if (!File.Exists(packagePath) || !string.Equals(Path.GetExtension(packagePath), ".zip", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("请选择 ZIP 格式的皮肤包");
            if (new FileInfo(packagePath).Length > 32 * 1024 * 1024) throw new InvalidOperationException("皮肤 ZIP 不能超过 32 MB");
            Directory.CreateDirectory(SkinRoot);
            var incomingRoot = Path.Combine(SkinRoot, ".incoming-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(incomingRoot);
            try
            {
                using (var archive = ZipFile.OpenRead(packagePath))
                {
                    if (archive.Entries.Count == 0 || archive.Entries.Count > 100) throw new InvalidOperationException("皮肤 ZIP 必须包含 1-100 个文件");
                    long expanded = 0;
                    foreach (var entry in archive.Entries)
                    {
                        var relative = SafeZipRelative(entry.FullName);
                        expanded += entry.Length;
                        if (expanded > 40L * 1024 * 1024) throw new InvalidOperationException("皮肤 ZIP 解压后不能超过 40 MB");
                        var destination = ResolveInside(incomingRoot, relative);
                        if (entry.FullName.EndsWith("/", StringComparison.Ordinal)) { Directory.CreateDirectory(destination); continue; }
                        var extension = Path.GetExtension(destination).ToLowerInvariant();
                        if (extension != ".json" && extension != ".css" && extension != ".png" && extension != ".jpg" && extension != ".jpeg" && extension != ".webp") throw new InvalidOperationException("皮肤 ZIP 仅允许 JSON、CSS、PNG、JPG、WebP");
                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        using (var sourceStream = entry.Open()) using (var targetStream = File.Create(destination)) sourceStream.CopyTo(targetStream);
                    }
                }
                var manifests = Directory.EnumerateFiles(incomingRoot, "manifest.json", SearchOption.AllDirectories).ToArray();
                if (manifests.Length != 1) throw new InvalidOperationException("皮肤 ZIP 必须且只能包含一个 manifest.json");
                return InstallSkinFromManifest(manifests[0]);
            }
            finally
            {
                if (Directory.Exists(incomingRoot)) Directory.Delete(incomingRoot, true);
            }
        }

        private JObject InstallSkinFromManifest(string manifestPath)
        {
            var source = JsonUtil.Read(manifestPath, new JObject()) as JObject ?? new JObject();
            var id = ((string)source["id"] ?? Path.GetFileNameWithoutExtension(manifestPath)).Trim().ToLowerInvariant();
            if (id.Length < 2 || id.Length > 48 || id.Any(ch => !char.IsLetterOrDigit(ch) && ch != '-' && ch != '_')) throw new InvalidOperationException("皮肤 id 只能使用字母、数字、- 和 _，长度 2-48");
            if (id == "fusion" || id == "claude" || id == "codex") throw new InvalidOperationException("皮肤 id 不能覆盖内置皮肤");
            var sourceRoot = Path.GetDirectoryName(Path.GetFullPath(manifestPath));
            var packageTrust = ValidateSkinPackage(source, sourceRoot);
            var css = ((string)source["css"] ?? "skin.css").Trim();
            var assets = source["assets"] as JObject ?? new JObject();
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { css };
            foreach (var value in assets.Properties().Select(property => (string)property.Value).Where(value => !string.IsNullOrWhiteSpace(value))) files.Add(value);
            var targetRoot = Path.Combine(SkinRoot, id);
            var installRoot = Path.Combine(SkinRoot, ".install-" + id + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(installRoot);
            foreach (var relative in files)
            {
                if (Path.IsPathRooted(relative) || relative.Contains("..")) throw new InvalidOperationException("皮肤资源必须使用 manifest 同目录下的相对路径");
                var sourceFile = Path.GetFullPath(Path.Combine(sourceRoot, relative));
                if (!sourceFile.StartsWith(sourceRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(sourceFile)) throw new FileNotFoundException("找不到皮肤资源", relative);
                var extension = Path.GetExtension(sourceFile).ToLowerInvariant();
                if (extension != ".css" && extension != ".png" && extension != ".jpg" && extension != ".jpeg" && extension != ".webp") throw new InvalidOperationException("皮肤资源仅支持 CSS、PNG、JPG、WebP");
                if (new FileInfo(sourceFile).Length > (extension == ".css" ? 512 * 1024 : 8 * 1024 * 1024)) throw new InvalidOperationException("皮肤资源文件过大：" + relative);
                if (extension == ".css")
                {
                    var content = File.ReadAllText(sourceFile, Encoding.UTF8);
                    if (content.IndexOf("@import", StringComparison.OrdinalIgnoreCase) >= 0 || content.IndexOf("javascript:", StringComparison.OrdinalIgnoreCase) >= 0 || content.IndexOf("http://", StringComparison.OrdinalIgnoreCase) >= 0 || content.IndexOf("https://", StringComparison.OrdinalIgnoreCase) >= 0) throw new InvalidOperationException("皮肤 CSS 不能导入或请求外部资源");
                }
                var destination = ResolveInside(installRoot, relative); Directory.CreateDirectory(Path.GetDirectoryName(destination)); File.Copy(sourceFile, destination, true);
            }
            var normalized = new JObject
            {
                ["id"] = id, ["name"] = (string)source["name"] ?? id, ["description"] = (string)source["description"] ?? "",
                ["compatibility"] = (string)source["compatibility"] ?? "codex", ["agentTitle"] = (string)source["agentTitle"] ?? (string)source["name"] ?? id,
                ["css"] = css, ["assets"] = assets, ["imported"] = true,
                ["schemaVersion"] = (int?)source["schemaVersion"] ?? 1,
                ["minAppVersion"] = (string)source["minAppVersion"] ?? "",
                ["maxAppVersion"] = (string)source["maxAppVersion"] ?? "",
                ["signatureStatus"] = packageTrust["signatureStatus"],
                ["permissions"] = packageTrust["permissions"]?.DeepClone() ?? new JArray(),
                ["permissionPolicy"] = packageTrust["permissionPolicy"],
                ["publisherThumbprint"] = packageTrust["publisherThumbprint"]
            };
            JsonUtil.WriteAtomic(Path.Combine(installRoot, "manifest.json"), normalized);
            var backupRoot = Path.Combine(SkinRoot, ".backup-" + id + "-" + Guid.NewGuid().ToString("N"));
            try
            {
                if (Directory.Exists(targetRoot)) Directory.Move(targetRoot, backupRoot);
                Directory.Move(installRoot, targetRoot);
                if (Directory.Exists(backupRoot)) Directory.Delete(backupRoot, true);
            }
            catch
            {
                if (!Directory.Exists(targetRoot) && Directory.Exists(backupRoot)) Directory.Move(backupRoot, targetRoot);
                throw;
            }
            finally { if (Directory.Exists(installRoot)) Directory.Delete(installRoot, true); }
            return normalized;
        }

        private static JObject ValidateSkinPackage(JObject manifest, string sourceRoot)
        {
            return ExtensionPackagePolicy.Validate(manifest, sourceRoot, Program.AppContractVersion, FindTrustedCertificate);
        }

        private static Version ParseAppVersion(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            Version parsed;
            return Version.TryParse(value.Trim().Split('-')[0], out parsed) ? parsed : null;
        }

        private static string NormalizeThumbprint(string value) { return new string((value ?? "").Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant(); }
        private static string Sha256File(string path) { using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
        private static X509Certificate2 FindTrustedCertificate(string thumbprint)
        {
            foreach (var location in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
            foreach (var name in new[] { StoreName.TrustedPeople, StoreName.Root })
            {
                try
                {
                    using (var store = new X509Store(name, location))
                    {
                        store.Open(OpenFlags.ReadOnly);
                        var found = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, true);
                        if (found.Count > 0) return new X509Certificate2(found[0]);
                    }
                }
                catch { }
            }
            return null;
        }

        private JObject DeleteSkin(string id)
        {
            id = SafeId(id ?? "");
            if (id == "fusion" || id == "claude" || id == "codex") throw new InvalidOperationException("不能删除内置皮肤");
            var directory = Path.Combine(SkinRoot, id);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            return new JObject { ["deleted"] = true, ["id"] = id };
        }

        private async Task ServeSkinAsset(HttpListenerResponse response, string tail)
        {
            var parts = (tail ?? "").Split(new[] { '/' }, 2);
            if (parts.Length != 2) { await Error(response, "皮肤资源地址无效", 404); return; }
            var root = Path.Combine(SkinRoot, SafeId(parts[0]));
            var file = ResolveInside(root, parts[1].Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(file)) { await Error(response, "找不到皮肤资源", 404); return; }
            var extension = Path.GetExtension(file).ToLowerInvariant();
            response.ContentType = extension == ".css" ? "text/css; charset=utf-8" : extension == ".png" ? "image/png" : extension == ".webp" ? "image/webp" : "image/jpeg";
            response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
            var bytes = File.ReadAllBytes(file); response.ContentLength64 = bytes.Length; await response.OutputStream.WriteAsync(bytes, 0, bytes.Length);
        }

        private JObject UpdateStatus()
        {
            var config = JsonUtil.Read(UpdateChannelFile, new JObject { ["channel"] = "stable", ["manifestUrl"] = "", ["allowUnsignedPreview"] = false }) as JObject ?? new JObject();
            config["allowUnsignedPreview"] = false;
            config["signatureRequired"] = true;
            config["currentVersion"] = Program.AppContractVersion;
            config["atomicUpdater"] = !PackageIdentity.IsPackaged;
            config["storeManagedUpdates"] = PackageIdentity.IsPackaged;
            if (PackageIdentity.IsPackaged) config["message"] = "Microsoft Store 版本由商店安全更新";
            config["activeTerminalBlockers"] = ActiveTerminalBlockerCount();
            var currentExecutable = Process.GetCurrentProcess().MainModule.FileName;
            config["previousExecutable"] = Path.Combine(Path.GetDirectoryName(currentExecutable), Path.GetFileNameWithoutExtension(currentExecutable) + ".previous.exe");
            config["lastResult"] = JsonUtil.Read(Path.Combine(AppPaths.Data, "update-result.json"), new JObject());
            return config;
        }

        private JObject SaveUpdateConfig(JObject body)
        {
            if (PackageIdentity.IsPackaged) throw new InvalidOperationException("Microsoft Store 版本由商店管理更新通道");
            var channel = ((string)body["channel"] ?? "stable").Trim().ToLowerInvariant();
            if (channel != "stable" && channel != "preview") throw new InvalidOperationException("更新通道仅支持 stable 或 preview");
            var manifestUrl = ((string)body["manifestUrl"] ?? "").Trim();
            if (manifestUrl.Length > 0) ValidateHttpsUrl(manifestUrl, "更新清单");
            var previousConfig = JsonUtil.Read(UpdateChannelFile, new JObject()) as JObject ?? new JObject();
            if (body["trustedPublisherThumbprints"] != null && !(body["trustedPublisherThumbprints"] is JArray)) throw new ArgumentException("发布者指纹必须为数组");
            var trusted = new JArray((body["trustedPublisherThumbprints"] as JArray ?? previousConfig["trustedPublisherThumbprints"] as JArray ?? new JArray()).Select(value => NormalizeThumbprint((string)value)).Where(value => value.Length > 0).Distinct());
            if (trusted.Any(x => ((string)x).Length != 40)) throw new InvalidOperationException("发布者证书指纹必须为 40 位十六进制值");
            var config = new JObject { ["channel"] = channel, ["manifestUrl"] = manifestUrl, ["allowUnsignedPreview"] = false, ["trustedPublisherThumbprints"] = trusted, ["updatedAt"] = ProviderStore.NowIso() };
            JsonUtil.WriteAtomic(UpdateChannelFile, config); return UpdateStatus();
        }

        private async Task<JObject> CheckUpdate()
        {
            if (PackageIdentity.IsPackaged) return new JObject { ["configured"] = true, ["available"] = false, ["storeManagedUpdates"] = true, ["currentVersion"] = Program.AppContractVersion, ["message"] = "Microsoft Store 版本由商店安全更新" };
            var config = UpdateStatus(); var manifestUrl = (string)config["manifestUrl"] ?? "";
            if (manifestUrl.Length == 0) return new JObject { ["configured"] = false, ["channel"] = config["channel"], ["currentVersion"] = Program.AppContractVersion, ["message"] = "尚未配置 HTTPS 发布清单" };
            ValidateHttpsUrl(manifestUrl, "更新清单");
            string text;
            using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) })
            using (var response = await client.GetAsync(manifestUrl, HttpCompletionOption.ResponseHeadersRead))
            using (var source = await response.Content.ReadAsStreamAsync())
            using (var target = new MemoryStream())
            using (var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(15)))
            {
                response.EnsureSuccessStatusCode();
                var buffer = new byte[8192]; int count;
                while ((count = await source.ReadAsync(buffer, 0, buffer.Length, timeout.Token)) > 0) { if (target.Length + count > 1024 * 1024) throw new InvalidOperationException("更新清单超过 1 MB"); target.Write(buffer, 0, count); }
                text = Encoding.UTF8.GetString(target.ToArray());
            }
            JObject manifest; try { manifest = JObject.Parse(text); } catch { throw new InvalidOperationException("更新清单不是有效 JSON"); }
            ValidateReleaseManifest(manifest, (string)config["channel"]);
            var current = ParseAppVersion(Program.AppContractVersion); var available = ParseAppVersion((string)manifest["version"]);
            return new JObject { ["configured"] = true, ["available"] = available != null && current != null && available.CompareTo(current) > 0, ["currentVersion"] = Program.AppContractVersion, ["channel"] = config["channel"], ["release"] = manifest };
        }

        private async Task<JObject> StageUpdate(JObject body)
        {
            if (PackageIdentity.IsPackaged) throw new InvalidOperationException("Microsoft Store 版本不能替换包内 EXE，请从商店更新");
            var config = UpdateStatus(); var release = body["release"] as JObject ?? throw new InvalidOperationException("缺少 release 清单");
            ValidateReleaseManifest(release, (string)config["channel"]);
            var checkedRelease = (await CheckUpdate())["release"] as JObject;
            if (checkedRelease == null || !JToken.DeepEquals(checkedRelease, release)) throw new InvalidOperationException("更新清单已变化或未通过配置的发布源验证，请重新检查更新");
            var version = (string)release["version"]; var url = (string)release["url"]; var expected = ((string)release["sha256"] ?? "").Replace("-", "").ToUpperInvariant();
            var targetRoot = Path.Combine(AppPaths.Data, "updates", SafeId(version.Replace('.', '-'))); Directory.CreateDirectory(targetRoot);
            var staged = Path.Combine(targetRoot, EditionInfo.ExecutableName + ".incoming");
            using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(5) })
            using (var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > 256L * 1024 * 1024) throw new InvalidOperationException("更新包超过 256 MB");
                using (var source = await response.Content.ReadAsStreamAsync()) using (var target = File.Create(staged))
                using (var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(5)))
                {
                    var buffer = new byte[65536]; int count;
                    while ((count = await source.ReadAsync(buffer, 0, buffer.Length, timeout.Token)) > 0) { if (target.Length + count > 256L * 1024 * 1024) throw new InvalidOperationException("更新包超过 256 MB"); await target.WriteAsync(buffer, 0, count, timeout.Token); }
                }
            }
            if (new FileInfo(staged).Length > 256L * 1024 * 1024 || !string.Equals(NativeUpdater.Sha256(staged), expected, StringComparison.OrdinalIgnoreCase)) { File.Delete(staged); throw new InvalidOperationException("更新包 SHA-256 校验失败"); }
            UpdateTrustPolicy.VerifiedSigner(staged);
            var signed = true;
            var ready = Path.Combine(targetRoot, EditionInfo.ExecutableName); if (File.Exists(ready)) File.Delete(ready); File.Move(staged, ready);
            JsonUtil.WriteAtomic(ready + ".receipt.json", new JObject { ["product"] = EditionInfo.ProductId, ["target"] = Path.GetFullPath(Process.GetCurrentProcess().MainModule.FileName), ["sha256"] = expected, ["version"] = version });
            UpdateTrustPolicy.Validate(ready, Process.GetCurrentProcess().MainModule.FileName, expected);
            return new JObject { ["staged"] = true, ["path"] = ready, ["version"] = version, ["sha256"] = expected, ["signed"] = signed, ["applyCommand"] = "--apply-update <staged> <target> <sha256>" };
        }

        private JObject BeginApplyUpdate(JObject body)
        {
            if (PackageIdentity.IsPackaged) throw new InvalidOperationException("Microsoft Store 版本不能替换包内 EXE，请从商店更新");
            var staged = Path.GetFullPath(((string)body["path"] ?? "").Trim());
            var expected = ((string)body["sha256"] ?? "").Replace("-", "").Trim().ToUpperInvariant();
            var updatesRoot = Path.GetFullPath(Path.Combine(AppPaths.Data, "updates")).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!staged.StartsWith(updatesRoot, StringComparison.OrdinalIgnoreCase) || !string.Equals(Path.GetFileName(staged), EditionInfo.ExecutableName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("更新文件不在工作台受控的更新目录中");
            if (!File.Exists(staged)) throw new FileNotFoundException("找不到已下载的更新文件", staged);
            if (expected.Length != 64 || expected.Any(ch => !Uri.IsHexDigit(ch)) || !string.Equals(NativeUpdater.Sha256(staged), expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("安装前 SHA-256 复核失败");
            var target = Path.GetFullPath(Process.GetCurrentProcess().MainModule.FileName);
            UpdateTrustPolicy.Validate(staged, target, expected);
            if (string.Equals(staged, target, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("更新文件不能与当前程序路径相同");
            NativeHostWatchdog.SignalStop();
            var arguments = "--apply-update " + Quote(staged) + " " + Quote(target) + " " + Quote(expected) + " --parent-pid " + Process.GetCurrentProcess().Id;
            var updater = Process.Start(new ProcessStartInfo(staged, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = AppPaths.Workspace
            });
            if (updater == null) throw new InvalidOperationException("无法启动独立更新进程");
            JsonUtil.WriteAtomic(Path.Combine(AppPaths.Data, "update-result.json"), new JObject
            {
                ["state"] = "handoff", ["target"] = Path.GetFileName(target), ["sha256"] = expected,
                ["message"] = "Host 已把更新交给独立进程，正在安全重启", ["error"] = "", ["updatedAt"] = ProviderStore.NowIso(), ["updaterPid"] = updater.Id
            });
            return new JObject { ["accepted"] = true, ["restarting"] = true, ["updaterPid"] = updater.Id, ["sha256"] = expected };
        }

        private static void ValidateReleaseManifest(JObject manifest, string channel)
        {
            if ((int?)manifest["schemaVersion"] != 1) throw new InvalidOperationException("更新清单 schemaVersion 必须为 1");
            if (!string.Equals((string)manifest["channel"], channel, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("更新清单通道与当前设置不匹配");
            if (ParseAppVersion((string)manifest["version"]) == null) throw new InvalidOperationException("更新清单版本号无效");
            ValidateHttpsUrl((string)manifest["url"], "更新包");
            var sha = ((string)manifest["sha256"] ?? "").Replace("-", ""); if (sha.Length != 64 || sha.Any(ch => !Uri.IsHexDigit(ch))) throw new InvalidOperationException("更新清单 SHA-256 无效");
        }

        private static void ValidateHttpsUrl(string value, string label)
        {
            Uri uri; if (!Uri.TryCreate(value, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment)) throw new InvalidOperationException(label + "必须使用有效 HTTPS 地址且不能包含凭据或片段");
        }

        private static bool VerifySignedExecutable(string path, JArray trustedThumbprints)
        {
            try
            {
                var signer = UpdateTrustPolicy.VerifiedSigner(path);
                var trusted = new HashSet<string>((trustedThumbprints ?? new JArray()).Select(value => NormalizeThumbprint((string)value)), StringComparer.OrdinalIgnoreCase);
                return trusted.Count > 0 && trusted.Contains(signer);
            }
            catch { return false; }
        }

        private JObject Usage(string workspace)
        {
            var normalized = NormalizeExistingDirectory(workspace, false);
            var byModel = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
            var byDay = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
            long total = 0, input = 0, output = 0;
            var sessions = 0;
            foreach (var file in TranscriptFiles())
            {
                var summary = ParseTranscript(file, false);
                if (normalized.Length > 0 && !string.Equals((string)summary["workspace"], normalized, StringComparison.OrdinalIgnoreCase)) continue;
                sessions++;
                var usage = (JObject)summary["usage"];
                var itemInput = (long)usage["input_tokens"];
                var itemOutput = (long)usage["output_tokens"];
                var itemTotal = (long)usage["total_tokens"];
                input += itemInput; output += itemOutput; total += itemTotal;
                foreach (var modelUsage in summary["usageByModel"] as JArray ?? new JArray())
                {
                    var value = modelUsage as JObject;
                    if (value == null || string.IsNullOrWhiteSpace((string)value["name"])) continue;
                    Accumulate(byModel, (string)value["name"], (long)value["input"], (long)value["output"], (long)value["total"]);
                }
                var day = ((string)summary["updatedAt"] ?? "").Take(10).Aggregate("", (value, ch) => value + ch);
                if (day.Length > 0) Accumulate(byDay, day, itemInput, itemOutput, itemTotal);
            }
            return new JObject
            {
                ["sessions"] = sessions, ["input"] = input, ["output"] = output, ["total"] = total,
                ["byModel"] = new JArray(byModel.Select(pair => pair.Value)), ["byDay"] = new JArray(byDay.OrderBy(pair => pair.Key).Select(pair => pair.Value))
            };
        }

        private JObject WorkspaceMemories(string workspace)
        {
            var normalized = NormalizeExistingDirectory(workspace, true);
            return new JObject
            {
                ["workspace"] = normalized, ["items"] = _eventStore.ListWorkspaceMemories(normalized, true),
                ["summary"] = WorkspaceMemorySummary(normalized),
                ["limits"] = new JObject { ["activeItems"] = 32, ["itemCharacters"] = 8000, ["activeCharacters"] = 24000 }
            };
        }

        private JObject WorkspaceMemorySummary(string workspace)
        {
            var active = _eventStore.ListWorkspaceMemories(workspace, false).OfType<JObject>().ToArray();
            return new JObject
            {
                ["active"] = active.Length,
                ["estimatedTokens"] = active.Sum(item => Math.Max(0L, (long?)item["estimatedTokens"] ?? 0L)),
                ["characters"] = active.Sum(item => ((string)item["content"] ?? "").Length)
            };
        }

        private static JObject Health(string workspace)
        {
            var root = NormalizeExistingDirectory(workspace, false);
            var claudeRuntime = NativeWorkerHandle.ClaudeRuntimeDiagnostics(false); var claude = (string)claudeRuntime["path"] ?? "";
            var git = Run("git.exe", "--version", root.Length > 0 ? root : AppPaths.Workspace, 5000);
            return new JObject
            {
                ["workspace"] = root, ["workspaceExists"] = Directory.Exists(root), ["claudePath"] = claude,
                ["claudeExists"] = File.Exists(claude), ["git"] = git.Output.Trim(), ["gitAvailable"] = git.ExitCode == 0,
                ["transcriptRoot"] = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects"),
                ["webViewRuntime"] = true, ["terminalRuntime"] = "Windows ConPTY", ["durableJobState"] = true,
                ["eventReplay"] = true, ["skinPackage"] = "zip", ["processModel"] = "host-ui-worker-native", ["version"] = Program.AppContractVersion,
                ["claudeRuntime"] = claudeRuntime, ["watchdog"] = NativeHostWatchdog.Snapshot(), ["loginStartup"] = NativeStartupRegistration.Status(), ["metrics"] = NativeMetrics.Snapshot()
            };
        }

        private static JObject ConfigureClaudeRuntime(string path)
        {
            string full;
            try { full = Path.GetFullPath(path.Trim().Trim('"')); }
            catch { throw new InvalidOperationException("Claude Code 路径无效"); }
            if (!File.Exists(full)) throw new FileNotFoundException("找不到所选的 Claude Code 可执行文件", full);
            if (!string.Equals(Path.GetExtension(full), ".exe", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("请选择 claude.exe，而不是脚本或快捷方式");
            var settings = JsonUtil.Read(AppPaths.SettingsFile, new JObject()) as JObject ?? new JObject();
            var previous = settings["claudeExecutable"];
            settings["claudeExecutable"] = full;
            JsonUtil.WriteAtomic(AppPaths.SettingsFile, settings);
            var diagnostics = NativeWorkerHandle.ClaudeRuntimeDiagnostics(true);
            if (!((bool?)diagnostics["available"] ?? false) || !((bool?)diagnostics["probeOk"] ?? false))
            {
                if (previous == null) settings.Remove("claudeExecutable"); else settings["claudeExecutable"] = previous;
                JsonUtil.WriteAtomic(AppPaths.SettingsFile, settings);
                throw new InvalidOperationException("所选文件无法作为 Claude Code 启动：" + ((string)diagnostics["probeError"] ?? "未知错误"));
            }
            return diagnostics;
        }

        private static JObject ResetClaudeRuntime()
        {
            var settings = JsonUtil.Read(AppPaths.SettingsFile, new JObject()) as JObject ?? new JObject();
            settings.Remove("claudeExecutable"); JsonUtil.WriteAtomic(AppPaths.SettingsFile, settings);
            return NativeWorkerHandle.ClaudeRuntimeDiagnostics(true);
        }

        private static JObject RunClaudeCommand(JObject body)
        {
            var runtime = NativeWorkerHandle.ClaudeRuntimeDiagnostics(false);
            var executable = (string)runtime["path"] ?? "";
            if (!((bool?)runtime["available"] ?? false)) throw new FileNotFoundException("Claude Code runtime 不可用，请先在设置中选择 claude.exe");
            var kind = ((string)body["kind"] ?? "").Trim().ToLowerInvariant();
            var action = ((string)body["action"] ?? "list").Trim().ToLowerInvariant();
            var target = ((string)body["target"] ?? "").Trim();
            string arguments;
            if (kind == "mcp-list") arguments = "mcp list";
            else if (kind == "plugin" && new[] { "list", "install", "update", "uninstall" }.Contains(action))
            {
                if (action != "list" && (target.Length == 0 || target.Any(ch => !(char.IsLetterOrDigit(ch) || "@./_-".Contains(ch)))))
                    throw new InvalidOperationException("Plugin 标识包含不受支持的字符");
                arguments = "plugin " + action + (target.Length > 0 ? " " + Quote(target) : "");
            }
            else throw new InvalidOperationException("不支持的 Claude Code 管理命令");
            var root = NormalizeExistingDirectory((string)body["workspace"], false);
            var command = Run(executable, arguments, root.Length > 0 ? root : AppPaths.Workspace, 120000);
            return new JObject
            {
                ["exitCode"] = command.ExitCode, ["output"] = Limit(command.Output, 500000), ["error"] = Limit(command.Error, 100000),
                ["runtimePath"] = executable, ["arguments"] = arguments
            };
        }

        private static JObject SaveClipboardImage(JObject body)
        {
            var data = ((string)body["data"] ?? "").Trim();
            var comma = data.IndexOf(',');
            if (comma >= 0) data = data.Substring(comma + 1);
            byte[] bytes;
            try { bytes = Convert.FromBase64String(data); }
            catch { throw new InvalidOperationException("剪贴板图片数据无效"); }
            if (bytes.Length == 0 || bytes.Length > 20 * 1024 * 1024) throw new InvalidOperationException("剪贴板图片必须小于 20 MB");
            var root = Path.Combine(AppPaths.Data, "clipboard");
            Directory.CreateDirectory(root);
            var extension = ((string)body["mime"] ?? "").IndexOf("jpeg", StringComparison.OrdinalIgnoreCase) >= 0 ? ".jpg" : ".png";
            var file = Path.Combine(root, DateTime.Now.ToString("yyyyMMdd-HHmmss-") + Guid.NewGuid().ToString("N").Substring(0, 8) + extension);
            File.WriteAllBytes(file, bytes);
            return new JObject { ["path"] = file, ["size"] = bytes.Length };
        }

        private static JArray TerminalProfiles()
        {
            return new JArray(ConPtyTerminalSession.AvailableShells().Select(profile => new JObject
            {
                ["id"] = profile.Id, ["name"] = profile.Name
            }));
        }

        private JObject StartTerminal(string workspace, string shell)
        {
            var root = NormalizeExistingDirectory(workspace, true);
            lock (_terminalGate)
            {
                if (_isUpdateMaintenance()) throw new InvalidOperationException("工作台正在安装更新，暂不接受新的终端会话");
                var existing = _terminals.Values.FirstOrDefault(value => value.Alive && string.Equals(value.Workspace, root, StringComparison.OrdinalIgnoreCase) &&
                    (string.IsNullOrWhiteSpace(shell) || string.Equals(value.ShellId, shell, StringComparison.OrdinalIgnoreCase)));
                if (existing != null) return new JObject { ["id"] = existing.Id, ["workspace"] = existing.Workspace, ["shell"] = existing.ShellId, ["shellName"] = existing.ShellName, ["reused"] = true };
                var session = new ConPtyTerminalSession(root, 120, 36, shell);
                _terminals[session.Id] = session;
                return new JObject { ["id"] = session.Id, ["workspace"] = session.Workspace, ["shell"] = session.ShellId, ["shellName"] = session.ShellName };
            }
        }

        private JObject WriteTerminal(string id, string command, bool submit)
        {
            ConPtyTerminalSession session;
            lock (_terminalGate) { if (!_terminals.TryGetValue(id ?? "", out session)) throw new InvalidOperationException("终端会话不存在"); }
            if (submit) session.Write(command ?? ""); else session.WriteRaw(command ?? "");
            return new JObject { ["ok"] = true, ["id"] = session.Id };
        }

        private JObject ResizeTerminal(string id, int columns, int rows)
        {
            ConPtyTerminalSession session;
            lock (_terminalGate) { if (!_terminals.TryGetValue(id ?? "", out session)) throw new InvalidOperationException("终端会话不存在"); }
            columns = Math.Max(40, Math.Min(300, columns)); rows = Math.Max(12, Math.Min(120, rows));
            session.Resize((short)columns, (short)rows);
            return new JObject { ["ok"] = true, ["id"] = session.Id, ["columns"] = columns, ["rows"] = rows };
        }

        private JObject PollTerminal(string id)
        {
            ConPtyTerminalSession session;
            lock (_terminalGate) { if (!_terminals.TryGetValue(id ?? "", out session)) return new JObject { ["alive"] = false, ["output"] = "" }; }
            return new JObject { ["id"] = session.Id, ["alive"] = session.Alive, ["output"] = session.Read(), ["shell"] = session.ShellId, ["shellName"] = session.ShellName };
        }

        private JObject StopTerminal(string id)
        {
            ConPtyTerminalSession session = null;
            lock (_terminalGate) { if (_terminals.TryGetValue(id ?? "", out session)) _terminals.Remove(id); }
            if (session != null) session.Dispose();
            return new JObject { ["stopped"] = session != null };
        }

        public void StopAllTerminals()
        {
            ConPtyTerminalSession[] sessions;
            lock (_terminalGate) { sessions = _terminals.Values.ToArray(); _terminals.Clear(); }
            foreach (var session in sessions) session.Dispose();
        }

        private bool TryEnterTerminalCommand()
        {
            lock (_terminalGate)
            {
                if (_isUpdateMaintenance()) return false;
                _activeTerminalCommands++;
                return true;
            }
        }

        private void ExitTerminalCommand()
        {
            lock (_terminalGate) { if (_activeTerminalCommands > 0) _activeTerminalCommands--; }
        }

        internal bool TryBeginSafeUpdate(out int terminalBlockers)
        {
            lock (_terminalGate)
            {
                var dead = _terminals.Where(pair => !pair.Value.Alive).Select(pair => pair.Key).ToArray();
                foreach (var id in dead)
                {
                    var session = _terminals[id]; _terminals.Remove(id); session.Dispose();
                }
                terminalBlockers = _activeTerminalCommands + _terminals.Values.Count(value => value.Alive);
                if (terminalBlockers > 0) return false;
                return _tryBeginUpdateMaintenance();
            }
        }

        private int ActiveTerminalBlockerCount()
        {
            lock (_terminalGate) return _activeTerminalCommands + _terminals.Values.Count(value => value.Alive);
        }

        private string CheckpointRoot(string sessionId)
        {
            return Path.Combine(AppPaths.Data, "checkpoints", SafeId(sessionId));
        }

        private JArray ListCheckpoints(string sessionId)
        {
            var root = CheckpointRoot(sessionId);
            if (!Directory.Exists(root)) return new JArray();
            return new JArray(Directory.EnumerateFiles(root, "*.jsonl").OrderByDescending(file => file).Select(file => new JObject
            {
                ["id"] = Path.GetFileNameWithoutExtension(file), ["label"] = ReadCheckpointLabel(file),
                ["createdAt"] = File.GetCreationTimeUtc(file).ToString("o"), ["size"] = new FileInfo(file).Length
            }));
        }

        private JObject CreateCheckpoint(string sessionId, string workspace, string label)
        {
            var file = FindTranscript(SafeId(sessionId), workspace ?? "");
            if (file == null) throw new FileNotFoundException("当前会话还没有可保存的 transcript");
            var root = CheckpointRoot(sessionId); Directory.CreateDirectory(root);
            var id = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            var target = Path.Combine(root, id + ".jsonl");
            File.Copy(file, target, false);
            File.WriteAllText(target + ".meta", string.IsNullOrWhiteSpace(label) ? "手动检查点" : label.Trim(), new UTF8Encoding(false));
            return new JObject { ["id"] = id, ["label"] = ReadCheckpointLabel(target), ["createdAt"] = DateTime.UtcNow.ToString("o") };
        }

        private JObject RestoreCheckpoint(string sessionId, string workspace, string checkpointId, bool fork)
        {
            var source = Path.Combine(CheckpointRoot(sessionId), SafeId(checkpointId) + ".jsonl");
            if (!File.Exists(source)) throw new FileNotFoundException("检查点不存在");
            var current = FindTranscript(SafeId(sessionId), workspace ?? "");
            if (current == null) throw new FileNotFoundException("当前 transcript 不存在");
            if (!fork)
            {
                File.Copy(current, current + ".before-restore-" + DateTime.Now.ToString("yyyyMMddHHmmss"), false);
                File.Copy(source, current, true);
                return new JObject { ["restored"] = true, ["sessionId"] = sessionId, ["forked"] = false };
            }
            var newId = Guid.NewGuid().ToString();
            var target = Path.Combine(Path.GetDirectoryName(current), newId + ".jsonl");
            var text = File.ReadAllText(source, Encoding.UTF8).Replace(sessionId, newId);
            File.WriteAllText(target, text, new UTF8Encoding(false));
            _eventStore.UpsertTask(newId, workspace ?? AppPaths.Workspace, "从检查点创建的分支", "draft", false, "{}");
            var relation = _eventStore.RecordFork(sessionId, newId, checkpointId, new JObject { ["permissionInheritance"] = "restrict-only", ["sourceTranscript"] = current });
            return new JObject { ["restored"] = true, ["sessionId"] = newId, ["forked"] = true, ["relation"] = relation };
        }

        private static string ReadCheckpointLabel(string file)
        {
            try { var meta = file + ".meta"; return File.Exists(meta) ? File.ReadAllText(meta, Encoding.UTF8) : "检查点"; }
            catch { return "检查点"; }
        }

        private static void Accumulate(IDictionary<string, JObject> map, string key, long input, long output, long total)
        {
            JObject value;
            if (!map.TryGetValue(key, out value)) { value = new JObject { ["name"] = key, ["input"] = 0L, ["output"] = 0L, ["total"] = 0L }; map[key] = value; }
            value["input"] = (long)value["input"] + input; value["output"] = (long)value["output"] + output; value["total"] = (long)value["total"] + total;
        }

        private static JObject MergeSettings(params string[] files)
        {
            var result = new JObject();
            foreach (var file in files)
            {
                var source = JsonUtil.Read(file, new JObject()) as JObject;
                if (source != null) result.Merge(source, new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace });
            }
            return result;
        }

        private static IEnumerable<string> FindClaudeMd(string root)
        {
            try { return Directory.EnumerateFiles(root, "CLAUDE.md", SearchOption.AllDirectories).Where(path => path.IndexOf(Path.DirectorySeparatorChar + ".git" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) < 0); }
            catch { return Enumerable.Empty<string>(); }
        }

        private static CommandResult Run(string file, string arguments, string workingDirectory, int timeout)
        {
            lock (typeof(WorkbenchApi))
            {
                try
                {
                    var info = new ProcessStartInfo(file, arguments)
                    {
                        WorkingDirectory = Directory.Exists(workingDirectory) ? workingDirectory : AppPaths.Workspace,
                        UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                    };
                    using (var process = Process.Start(info))
                    {
                        var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
                        if (!process.WaitForExit(timeout)) { try { process.Kill(); } catch { } return new CommandResult { ExitCode = -1, Error = "命令执行超时" }; }
                        Task.WaitAll(new Task[] { output, error }, 3000);
                        return new CommandResult { ExitCode = process.ExitCode, Output = output.Result ?? "", Error = error.Result ?? "" };
                    }
                }
                catch (Exception error) { return new CommandResult { ExitCode = -1, Error = error.Message }; }
            }
        }

        private static IEnumerable<string> ReadLinesShared(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8, true))
            {
                string line;
                while ((line = reader.ReadLine()) != null) yield return line;
            }
        }

        private static string ExtractText(JToken content)
        {
            if (content == null) return "";
            if (content.Type == JTokenType.String) return (string)content ?? "";
            var array = content as JArray;
            if (array == null) return "";
            return string.Join("\n", array.OfType<JObject>().Where(block => (string)block["type"] == "text").Select(block => (string)block["text"]).Where(value => !string.IsNullOrWhiteSpace(value)));
        }

        private static string NormalizeExistingDirectory(string value, bool required)
        {
            var candidate = string.IsNullOrWhiteSpace(value) ? (required ? AppPaths.Workspace : "") : Path.GetFullPath(value);
            if (required && !Directory.Exists(candidate)) throw new DirectoryNotFoundException("工作区不存在：" + candidate);
            return candidate;
        }

        private static JObject CreateTaskWorkspace(JObject body)
        {
            var sessionId = SafeId(((string)body["sessionId"] ?? "").Trim());
            var harness = ((string)body["harness"] ?? "claude").Trim().ToLowerInvariant();
            if (harness == "dsharness" || harness == "deepseek-harness") harness = "dsh";
            if (!new[] { "claude", "codex", "pi", "dsh" }.Contains(harness) && !AcpWorkerCatalog.Contains(harness)) throw new InvalidOperationException("不支持的内核工作区：" + harness);
            var title = OneLine((string)body["title"] ?? "任务", 80);
            var invalid = new HashSet<char>(Path.GetInvalidFileNameChars());
            var buffer = new StringBuilder();
            var separator = false;
            foreach (var ch in title)
            {
                if (invalid.Contains(ch) || char.IsWhiteSpace(ch) || ch == '/' || ch == '\\' || ch == ':' || ch == '…') { separator = buffer.Length > 0; continue; }
                if (separator && buffer.Length > 0 && buffer[buffer.Length - 1] != '-') buffer.Append('-');
                separator = false;
                if (char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' || ch > 127) buffer.Append(ch);
                if (buffer.Length >= 48) break;
            }
            var readable = buffer.ToString().Trim(' ', '-', '.');
            if (readable.Length == 0) readable = "任务";
            var suffix = new string(sessionId.Where(char.IsLetterOrDigit).Take(8).ToArray());
            var folderName = readable + "-" + suffix;
            var root = Path.GetFullPath(WorkspaceLayout.HarnessRoot(harness));
            Directory.CreateDirectory(root);
            var workspace = Path.GetFullPath(Path.Combine(root, folderName));
            if (!WorkspaceLayout.IsInside(root, workspace)) throw new UnauthorizedAccessException("任务目录超出内核工作区");
            var created = !Directory.Exists(workspace);
            Directory.CreateDirectory(workspace);
            if (created) SessionLifecycle.TagWorkspace(workspace, sessionId, harness);
            return new JObject { ["workspace"] = workspace, ["root"] = root, ["folderName"] = folderName, ["harness"] = harness, ["created"] = created };
        }

        private static string ResolveInside(string root, string relative)
        {
            var candidate = Path.GetFullPath(Path.IsPathRooted(relative ?? "") ? relative : Path.Combine(root, relative ?? ""));
            var prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!string.Equals(candidate, root, StringComparison.OrdinalIgnoreCase) && !candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("路径超出当前工作区");
            return candidate;
        }

        internal static string SafeZipRelative(string fullName)
        {
            var value = (fullName ?? "").Replace('/', Path.DirectorySeparatorChar);
            var normalized = value.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (value.Length == 0 || value[0] == Path.DirectorySeparatorChar || value[0] == Path.AltDirectorySeparatorChar ||
                normalized.Length == 0 || value.IndexOf(':') >= 0 || Path.IsPathRooted(value) || normalized.Split(Path.DirectorySeparatorChar).Any(part => part == ".." || part.Length == 0))
                throw new InvalidOperationException("皮肤 ZIP 包含不安全路径");
            return normalized;
        }

        private static string Relative(string root, string path)
        {
            var rootUri = new Uri(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
            var pathUri = new Uri(path);
            return Uri.UnescapeDataString(rootUri.MakeRelativeUri(pathUri).ToString()).Replace('/', Path.DirectorySeparatorChar);
        }

        private static string SafeId(string value)
        {
            var result = new string((value ?? "").Where(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_').ToArray());
            if (result.Length == 0 || result.Length > 100) throw new InvalidOperationException("无效会话 ID");
            return result;
        }

        private static string Quote(string value) { return "\"" + (value ?? "").Replace("\"", "\\\"") + "\""; }
        private static string OneLine(string value, int max) { return Limit((value ?? "").Replace("\r", " ").Replace("\n", " ").Trim(), max); }
        private static string Limit(string value, int max) { return value == null ? "" : value.Length <= max ? value : value.Substring(0, max); }
        private static string JoinText(string left, string right) { return string.IsNullOrWhiteSpace(left) ? right : string.IsNullOrWhiteSpace(right) ? left : left + "\n" + right; }

        private static async Task WriteJson(HttpListenerResponse response, JToken token, int status = 200)
        {
            var bytes = Encoding.UTF8.GetBytes((token ?? JValue.CreateNull()).ToString(Formatting.None));
            response.StatusCode = status; response.ContentType = "application/json; charset=utf-8"; response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes, 0, bytes.Length);
        }

        private static Task Error(HttpListenerResponse response, string message, int status) { return WriteJson(response, new JObject { ["error"] = message }, status); }

        private sealed class CommandResult { public int ExitCode; public string Output = ""; public string Error = ""; }

        private sealed class LegacyRedirectedTerminalSession : IDisposable
        {
            private readonly object _gate = new object();
            private readonly Queue<string> _output = new Queue<string>();
            private readonly Process _process;
            public readonly string Id = Guid.NewGuid().ToString("N");
            public readonly string Workspace;
            public bool Alive { get { try { return !_process.HasExited; } catch { return false; } } }

            public LegacyRedirectedTerminalSession(string workspace)
            {
                Workspace = workspace;
                _process = new Process { StartInfo = new ProcessStartInfo("cmd.exe", "/Q /K")
                {
                    WorkingDirectory = workspace, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                }, EnableRaisingEvents = true };
                _process.OutputDataReceived += (sender, args) => { if (args.Data != null) Enqueue(args.Data + Environment.NewLine); };
                _process.ErrorDataReceived += (sender, args) => { if (args.Data != null) Enqueue(args.Data + Environment.NewLine); };
                _process.Exited += (sender, args) => Enqueue("[Shell 已退出]" + Environment.NewLine);
                if (!_process.Start()) throw new InvalidOperationException("无法启动持久终端");
                _process.BeginOutputReadLine(); _process.BeginErrorReadLine();
                Enqueue("Claude Workbench Persistent Shell" + Environment.NewLine + workspace + "> " );
            }
            private void Enqueue(string value) { lock (_gate) { _output.Enqueue(value); while (_output.Count > 5000) _output.Dequeue(); } }
            public string Read() { lock (_gate) { var result = new StringBuilder(); while (_output.Count > 0) result.Append(_output.Dequeue()); return result.ToString(); } }
            public void Write(string command)
            {
                if (!Alive) throw new InvalidOperationException("终端进程已经退出");
                Enqueue("> " + command + Environment.NewLine);
                _process.StandardInput.WriteLine(command); _process.StandardInput.Flush();
            }
            public void Dispose() { try { if (!_process.HasExited) _process.Kill(); } catch { } try { _process.Dispose(); } catch { } }
        }
    }
}





