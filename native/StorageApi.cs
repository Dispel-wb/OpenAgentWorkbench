using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    internal sealed class StorageBusyException : InvalidOperationException
    {
        internal StorageBusyException(string message) : base(message) { }
    }

    internal sealed partial class ApiServer
    {
        private readonly object _storageGate = new object();
        private int _storageActiveMutations;
        private bool _storageFrozen;

        private async Task<bool> HandleStorageAsync(HttpListenerContext context, string path, string method)
        {
            if (path != "/api/storage" && path != "/api/storage/export" && path != "/api/storage/import") return false;
            if (method == "GET") { var status = StoragePolicy.Status(); status["writeFrozen"] = _storageFrozen; await WriteJsonAsync(context.Response, status); return true; }
            if (method != "POST") { await WriteJsonAsync(context.Response, new JObject { ["error"] = "Method not allowed" }, 405); return true; }
            var body = JsonUtil.ObjectOrEmpty(await ReadBody(context.Request));
            var target = (string)body["workspace"] ?? "";
            var mode = (string)body["mode"] ?? "migrate";
            var export = path == "/api/storage/export"; var import = path == "/api/storage/import";
            var packagePath = (string)body["path"] ?? "";
            if (export || import)
            {
                // Production uses native save/open windows. Explicit paths are only for isolated tests.
                if (packagePath.Length > 0 && !string.Equals(Environment.GetEnvironmentVariable("CLAUDE_GUI_TEST_MODE"), "1", StringComparison.Ordinal)) throw new ArgumentException("请通过转入/转出按钮选择迁移包");
                if (packagePath.Length == 0 && _window != null) packagePath = await _window.SelectTransferZipAsync(export);
                if (packagePath.Length == 0) { await WriteJsonAsync(context.Response, new JObject { ["cancelled"] = true }); return true; }
                if (import && target.Length == 0) target = Path.Combine(Path.GetDirectoryName(AppPaths.Workspace), EditionInfo.StorageId + "-import-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            }
            if (mode == "choose")
            {
                if (_window == null) throw new InvalidOperationException("请选择文件夹需要打开工作台窗口");
                target = await _window.SelectFolderAsync("选择工作台数据文件夹");
                if (target.Length == 0) { await WriteJsonAsync(context.Response, new JObject { ["cancelled"] = true }); return true; }
                mode = Directory.Exists(Path.Combine(target, ".claude-gui-v2")) ? "select" : "migrate";
            }
            if (mode != "migrate" && mode != "select") throw new ArgumentException("mode 必须为 migrate 或 select");
            lock (_storageGate)
            {
                if (_storageFrozen || _storageActiveMutations != 1 || Volatile.Read(ref _schedulerChecking) != 0 || Volatile.Read(ref _queueChecking) != 0) throw new StorageBusyException("请等待其他写入或调度操作完成后再迁移数据目录");
                _storageFrozen = true;
            }
            var maintenance = false; var selected = false;
            try
            {
                int blockers;
                if (!_workbench.TryBeginSafeUpdate(out blockers)) throw new StorageBusyException("迁移要求空闲状态；请先结束任务和终端会话（活动终端：" + blockers + "）");
                maintenance = true;
                if (Volatile.Read(ref _schedulerChecking) != 0 || Volatile.Read(ref _queueChecking) != 0) throw new StorageBusyException("后台调度仍在完成写入，请稍后重试迁移");
                JObject result;
                if (export) result = PortableTransfer.Export(packagePath, body["rules"] as JObject, _eventStore.CreateConsistentSnapshot);
                else if (import)
                {
                    if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CLAUDE_GUI_WORKSPACE"))) throw new InvalidOperationException("启动配置覆盖了数据目录，请先移除 CLAUDE_GUI_WORKSPACE 后转入数据");
                    var imported = PortableTransfer.Import(packagePath, target);
                    result = StoragePolicy.SelectImported(target); result["transfer"] = imported;
                }
                else if (mode == "migrate") result = StoragePolicy.CopyAndSelect(target, _eventStore.CreateConsistentSnapshot);
                else result = StoragePolicy.SelectExisting(target);
                selected = !export;
                await WriteJsonAsync(context.Response, result);
                return true;
            }
            finally
            {
                // Once selected, keep all writers paused until restart; the copied snapshot cannot drift.
                if (!selected) { lock (_storageGate) _storageFrozen = false; if (maintenance) CancelUpdateMaintenance(); }
            }
        }

        internal static JObject NormalizeSettings(JObject settings)
        {
            var result = (JObject)(settings ?? new JObject()).DeepClone();
            var version = result["schemaVersion"];
            long schemaVersion;
            if (version != null && (version.Type != JTokenType.Integer || !long.TryParse(version.ToString(), out schemaVersion) || schemaVersion != 1)) throw new ArgumentException("不支持的设置 schemaVersion");
            result["schemaVersion"] = 1;
            // The old image selector opened a studio; it was not consent for an agent API tool.
            if ((int?)result["workflowImageConsentVersion"] != 1) {
                result["imageModel"] = "disabled"; result["imageLimit"] = 1; result["workflowImageConsentVersion"] = 1;
            }
            EnsureIntegerSetting(result, "imageLimit", 1, 1, 4);
            EnsureIntegerSetting(result, "maxConcurrentWorkers", 4, 1, 16);
            EnsureIntegerSetting(result, "maxTurns", 100, 10, 500);
            if (result["workerHarness"] == null || string.IsNullOrWhiteSpace((string)result["workerHarness"])) result["workerHarness"] = "api";
            if (result["permissionMode"] == null) result["permissionMode"] = "agent";
            if (result["effort"] == null) result["effort"] = "high";
            return result;
        }

        private static void EnsureIntegerSetting(JObject settings, string key, int fallback, int minimum, int maximum)
        {
            var token = settings[key];
            if (token == null || token.Type == JTokenType.Null) { settings[key] = fallback; return; }
            long value;
            if (token.Type != JTokenType.Integer || !long.TryParse(token.ToString(), out value) || value < minimum || value > maximum) throw new ArgumentException(key + " 必须为 " + minimum + "–" + maximum + " 范围内的整数");
        }

        private void SaveNormalizedSettings(JObject supplied)
        {
            var settings = JsonUtil.Read(AppPaths.SettingsFile, new JObject()) as JObject ?? new JObject();
            foreach (var property in supplied.Properties()) settings[property.Name] = property.Value.DeepClone();
            JsonUtil.WriteAtomic(AppPaths.SettingsFile, NormalizeSettings(settings));
        }
    }

    internal sealed partial class AgentEventStore
    {
        internal void CreateConsistentSnapshot(string destination)
        {
            lock (_gate)
            {
                if (File.Exists(destination)) throw new IOException("数据库快照目标已存在");
                using (var source = SqliteDb.Open(_path)) source.Execute("VACUUM main INTO ?1", destination);
                using (var copied = SqliteDb.Open(destination))
                    if (!string.Equals(copied.ScalarString("PRAGMA integrity_check"), "ok", StringComparison.OrdinalIgnoreCase)) throw new IOException("迁移数据库快照完整性验证失败");
            }
        }
    }
}
