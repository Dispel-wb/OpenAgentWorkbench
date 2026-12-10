using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    internal static class StoragePolicy
    {
        internal static string Warning = "";
        internal static bool PendingRestart;
        internal static string DefaultRoot { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), EditionInfo.IsOpenSource ? "OpenAgent" : "Claude"); } }
        internal static string ConfigPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), EditionInfo.StorageId, "storage-location.json"); } }

        internal static string ResolveWorkspace()
        {
            PendingRestart = false;
            var explicitRoot = Environment.GetEnvironmentVariable("CLAUDE_GUI_WORKSPACE");
            var config = JsonUtil.Read(ConfigPath, new JObject()) as JObject ?? new JObject();
            var configured = (string)config["workspace"];
            return ResolveLocation(explicitRoot, configured, EditionInfo.DefaultWorkspace, DefaultRoot);
        }

        internal static string ResolveLocation(string explicitRoot, string configured, string legacyRoot, string defaultRoot)
        {
            return ResolveLocationWithFallback(explicitRoot, configured, legacyRoot, defaultRoot, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), EditionInfo.StorageId, "workspace"));
        }

        internal static string ResolveLocationWithFallback(string explicitRoot, string configured, string legacyRoot, string defaultRoot, string localFallback)
        {
            Warning = "";
            if (!string.IsNullOrWhiteSpace(explicitRoot)) return ValidateRoot(explicitRoot);
            if (!string.IsNullOrWhiteSpace(configured))
            {
                try
                {
                    var root = ValidateRoot(configured);
                    if (!Directory.Exists(root)) throw new DirectoryNotFoundException("已配置的数据目录不可用");
                    ProbeWritable(root); return root;
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
                { Warning = "已配置的数据目录不可用，暂用用户文档目录；原目录未删除，恢复原盘后可重新选择。"; }
            }
            else if (Directory.Exists(Path.Combine(legacyRoot, ".claude-gui-v2")))
            {
                Warning = "发现旧数据，继续使用原目录以避免遗漏；可在设置中迁移到用户文档目录。";
                try { var root = ValidateRoot(legacyRoot); ProbeWritable(root); return root; }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
                { Warning = "旧数据目录存在但无法安全读写，原数据未移动或删除；暂用用户目录，请恢复权限后重新选择旧目录。"; }
            }
            else
            {
                try { File.GetAttributes(Path.Combine(legacyRoot, ".claude-gui-v2")); }
                catch (UnauthorizedAccessException) { Warning = "旧目录无权访问，无法确认旧数据是否存在；原目录保留，请恢复权限后检查，当前暂用用户目录。"; }
                catch (IOException) { }
            }
            try { var root = ValidateRoot(defaultRoot); ProbeWritable(root); return root; }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                Warning += " 用户文档目录不可写或包含重定向链接，已降级到本机应用数据目录；原目录未修改。";
                var fallback = ValidateRoot(localFallback); ProbeWritable(fallback); return fallback;
            }
        }

        private static void ProbeWritable(string root)
        {
            Directory.CreateDirectory(root);
            using (var probe = new FileStream(Path.Combine(root, ".workbench-write-probe-" + Guid.NewGuid().ToString("N")), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) probe.WriteByte(0);
        }

        internal static string ValidateRoot(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || !Path.IsPathRooted(value) || value.StartsWith(@"\\", StringComparison.Ordinal)) throw new ArgumentException("数据目录必须为本机绝对路径");
            var root = Path.GetFullPath(value).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (root.Length <= 3 || !Directory.Exists(Path.GetPathRoot(root))) throw new ArgumentException("数据目录不能是盘符根目录，且目标磁盘必须存在");
            EnsureNoLinks(root);
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            foreach (var protectedRoot in new[] { windows, programFiles, programFilesX86 })
                if (!string.IsNullOrWhiteSpace(protectedRoot) && IsWithin(root, protectedRoot)) throw new ArgumentException("数据目录不能位于系统或程序文件目录");
            return root;
        }

        internal static string ResolveExternalRoot(string key, string fallback)
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CLAUDE_GUI_WORKSPACE"))) return fallback;
            var config = JsonUtil.Read(ConfigPath, new JObject()) as JObject ?? new JObject();
            var configured = (string)config[key];
            if (string.IsNullOrWhiteSpace(configured)) return fallback;
            try { var root = ValidateRoot(configured); if (Directory.Exists(root)) return root; }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException) { }
            Warning += " 外部 CLI 或共享资源目录不可用，已使用新位置，旧位置保留在配置中供恢复。";
            return fallback;
        }

        internal static bool IsWithin(string child, string parent)
        {
            child = Path.GetFullPath(child).TrimEnd('\\', '/'); parent = Path.GetFullPath(parent).TrimEnd('\\', '/');
            return string.Equals(child, parent, StringComparison.OrdinalIgnoreCase) || child.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        internal static void EnsureNoLinks(string path)
        {
            var current = Path.GetFullPath(path);
            while (!string.IsNullOrEmpty(current))
            {
                if ((Directory.Exists(current) || File.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new ArgumentException("数据迁移拒绝符号链接、联接或云占位目录：" + current);
                var parent = Directory.GetParent(current); current = parent == null ? null : parent.FullName;
            }
        }

        internal static JObject Status()
        {
            var config = JsonUtil.Read(ConfigPath, new JObject()) as JObject ?? new JObject();
            return StatusFor(config);
        }

        internal static JObject StatusFor(JObject config)
        {
            var configured = (string)config["workspace"] ?? "";
            return new JObject
            {
                ["schemaVersion"] = 1, ["workspace"] = AppPaths.Workspace, ["data"] = AppPaths.Data, ["defaultWorkspace"] = DefaultRoot,
                ["environmentOverride"] = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CLAUDE_GUI_WORKSPACE")),
                ["configuredWorkspace"] = configured, ["restartRequired"] = PendingRestart,
                ["warning"] = Warning, ["legacyWorkspace"] = EditionInfo.DefaultWorkspace,
                ["legacyDataAvailable"] = Directory.Exists(Path.Combine(EditionInfo.DefaultWorkspace, ".claude-gui-v2")),
                ["externalCliWorkspaces"] = AppPaths.CliWorkspaces, ["externalSharedLibrary"] = AppPaths.SharedLibrary,
                ["externalPathsMigrated"] = false
            };
        }

        internal static JObject CopyAndSelect(string target, Action<string> databaseSnapshot)
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CLAUDE_GUI_WORKSPACE"))) throw new InvalidOperationException("当前由 CLAUDE_GUI_WORKSPACE 环境变量覆盖；请先移除覆盖再更改数据目录");
            var source = ValidateRoot(AppPaths.Workspace); target = ValidateRoot(target);
            var copy = CopySnapshot(source, target, databaseSnapshot);
            JsonUtil.WriteAtomic(ConfigPath, LocationConfig(target, source));
            PendingRestart = true;
            var result = Status(); result["copiedFiles"] = copy["files"]; result["copiedBytes"] = copy["bytes"]; result["sourcePreserved"] = true; result["restartRequired"] = true;
            return result;
        }

        internal static JObject CopySnapshot(string source, string target, Action<string> databaseSnapshot)
        {
            source = ValidateRoot(source); target = ValidateRoot(target);
            if (IsWithin(target, source) || IsWithin(source, target)) throw new ArgumentException("新旧数据目录不能相同或互相嵌套");
            if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any()) throw new ArgumentException("目标目录必须为空，避免覆盖已有文件");
            var sourceData = Path.Combine(source, ".claude-gui-v2");
            var files = new List<string>(); var directories = new List<string>(); var dirs = new Stack<string>(); dirs.Push(source);
            while (dirs.Count > 0)
            {
                var dir = dirs.Pop(); EnsureNoLinks(dir); directories.Add(dir);
                foreach (var file in Directory.EnumerateFiles(dir))
                {
                    var runtimeFile = string.Equals(Path.GetDirectoryName(file), sourceData, StringComparison.OrdinalIgnoreCase) || IsWithin(file, Path.Combine(sourceData, "runs"));
                    if (runtimeFile && (new[] { "ui-connection-state.json", "watchdog-state.json", "heartbeat.json", "worker-input-state.json", "native-metrics.json" }.Contains(Path.GetFileName(file), StringComparer.OrdinalIgnoreCase) || file.EndsWith(".log", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))) continue;
                    EnsureNoLinks(file); files.Add(file);
                }
                foreach (var child in Directory.EnumerateDirectories(dir))
                { if (string.Equals(Path.GetDirectoryName(child), sourceData, StringComparison.OrdinalIgnoreCase) && new[] { "native-webview-profile", "desktop-agent-cache", "updates", "diagnostics" }.Contains(Path.GetFileName(child), StringComparer.OrdinalIgnoreCase)) continue; dirs.Push(child); }
            }
            foreach (var gitPointer in files.Where(file => string.Equals(Path.GetFileName(file), ".git", StringComparison.OrdinalIgnoreCase)))
            {
                var text = File.ReadAllText(gitPointer).Trim();
                if (text.StartsWith("gitdir:", StringComparison.OrdinalIgnoreCase))
                {
                    var location = text.Substring(7).Trim();
                    if (!Path.IsPathRooted(location)) location = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(gitPointer), location));
                    if (!IsWithin(location, source)) throw new InvalidOperationException("数据目录包含指向外部仓库的 Git worktree，迁移会破坏其双向索引。请先在任务界面应用/结束并移除这些隔离工作区，再迁移：" + gitPointer);
                }
            }
            // Copy first. Source stays intact even when space, permissions or verification fail.
            Directory.CreateDirectory(target);
            foreach (var directory in directories) Directory.CreateDirectory(Path.Combine(target, directory.Substring(source.Length).TrimStart('\\', '/')));
            long bytes = 0; var count = 0;
            var databasePath = Path.Combine(sourceData, "agent-store.db");
            var dataRelative = ".claude-gui-v2";
            var targetData = Path.Combine(target, dataRelative); Directory.CreateDirectory(targetData);
            foreach (var file in files)
            {
                if (string.Equals(file, databasePath, StringComparison.OrdinalIgnoreCase) || file.StartsWith(databasePath + "-", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(file, Path.Combine(sourceData, "runtime-state.json"), StringComparison.OrdinalIgnoreCase)) continue;
                var relative = file.Substring(source.Length).TrimStart('\\', '/'); var destination = Path.Combine(target, relative);
                EnsureNoLinks(destination); Directory.CreateDirectory(Path.GetDirectoryName(destination));
                using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { input.CopyTo(output); bytes += output.Length; }
                if (!string.Equals(NativeUpdater.Sha256(file), NativeUpdater.Sha256(destination), StringComparison.Ordinal)) throw new IOException("迁移文件复核失败：" + relative);
                if (PortableTransfer.OperationalJson(relative) && new FileInfo(destination).Length <= 16 * 1024 * 1024)
                {
                    try { var metadata = JToken.Parse(File.ReadAllText(destination)); if (RemapMetadata(metadata, source, target)) JsonUtil.WriteAtomic(destination, metadata); }
                    catch (Newtonsoft.Json.JsonException) { /* Non-JSON user payloads are copied verbatim. */ }
                }
                var leaf = Path.GetFileName(destination);
                if (leaf == ".git" || leaf == "gitdir")
                {
                    var pointer = File.ReadAllText(destination).Trim(); var prefix = pointer.StartsWith("gitdir:", StringComparison.OrdinalIgnoreCase) ? "gitdir: " : "";
                    var value = prefix.Length > 0 ? pointer.Substring(7).Trim() : pointer;
                    if (Path.IsPathRooted(value) && IsWithin(value, source)) File.WriteAllText(destination, prefix + target + value.Substring(source.Length) + Environment.NewLine);
                }
                count++;
            }
            if (File.Exists(databasePath)) { databaseSnapshot(Path.Combine(targetData, "agent-store.db")); RemapDatabase(Path.Combine(targetData, "agent-store.db"), source, target); }
            var result = new JObject { ["source"] = source, ["target"] = target, ["files"] = count, ["bytes"] = bytes, ["sourcePreserved"] = true, ["databaseSnapshot"] = true, ["createdAt"] = ProviderStore.NowIso() };
            JsonUtil.WriteAtomic(Path.Combine(targetData, "storage-migration.json"), result);
            return result;
        }

        internal static bool RemapMetadata(JToken token, string source, string target)
        {
            var changed = false;
            var obj = token as JObject;
            if (obj != null) foreach (var property in obj.Properties().ToArray())
            {
                var key = property.Name;
                var isPath = key.EndsWith("Path", StringComparison.OrdinalIgnoreCase) || key.EndsWith("Directory", StringComparison.OrdinalIgnoreCase) || key.EndsWith("Root", StringComparison.OrdinalIgnoreCase) || new[] { "workspace", "cwd", "root", "sharedLibrary", "externalCliWorkspaces", "externalSharedLibrary" }.Contains(key) || (obj.Parent is JProperty && new[] { "harnessRoots", "shared" }.Contains(((JProperty)obj.Parent).Name));
                if (isPath && property.Value.Type == JTokenType.String)
                {
                    var value = (string)property.Value;
                    try { if (Path.IsPathRooted(value) && IsWithin(value, source)) { property.Value = target + Path.GetFullPath(value).Substring(source.Length); changed = true; } } catch (ArgumentException) { }
                }
                else if (property.Value is JArray && new[] { "attachments", "allowedDirs", "addDirs" }.Contains(key))
                {
                    var paths = (JArray)property.Value;
                    for (var i = 0; i < paths.Count; i++) if (paths[i].Type == JTokenType.String)
                    { var value = (string)paths[i]; try { if (Path.IsPathRooted(value) && IsWithin(value, source)) { paths[i] = target + Path.GetFullPath(value).Substring(source.Length); changed = true; } } catch (ArgumentException) { } }
                }
                else changed |= RemapMetadata(property.Value, source, target);
            }
            var array = token as JArray; if (array != null) foreach (var child in array) changed |= RemapMetadata(child, source, target);
            return changed;
        }

        internal static void RemapDatabase(string database, string source, string target)
        {
            using (var db = SqliteDb.Open(database))
            {
                db.Execute("BEGIN IMMEDIATE");
                try
                {
                    foreach (var table in db.Query("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'"))
                    {
                        var name = Convert.ToString(table["name"]); var quoted = "\"" + name.Replace("\"", "\"\"") + "\"";
                        // Historical event/tool evidence keeps its original payload and paths.
                        // Only operational metadata is relocated; the transfer receipt records the mapping.
                        if (new[] { "events", "tool_calls", "approvals", "context_entries" }.Contains(name)) continue;
                        foreach (var column in db.Query("PRAGMA table_info(" + quoted + ")"))
                        {
                            var key = Convert.ToString(column["name"]); var field = "\"" + key.Replace("\"", "\"\"") + "\"";
                            if (key == "path" || key.EndsWith("_path", StringComparison.OrdinalIgnoreCase))
                            {
                                foreach (var row in db.Query("SELECT rowid AS migration_rowid," + field + " AS migration_value FROM " + quoted + " WHERE " + field + " IS NOT NULL"))
                                {
                                    var value = Convert.ToString(row["migration_value"]);
                                    if (Path.IsPathRooted(value) && IsWithin(value, source)) db.Execute("UPDATE " + quoted + " SET " + field + "=?1 WHERE rowid=?2", target + Path.GetFullPath(value).Substring(source.Length), row["migration_rowid"]);
                                }
                            }
                            else if (key.EndsWith("_json", StringComparison.OrdinalIgnoreCase))
                            {
                                foreach (var row in db.Query("SELECT rowid AS migration_rowid," + field + " AS migration_value FROM " + quoted + " WHERE " + field + " IS NOT NULL"))
                                {
                                    try { var json = JToken.Parse(Convert.ToString(row["migration_value"])); if (RemapMetadata(json, source, target)) db.Execute("UPDATE " + quoted + " SET " + field + "=?1 WHERE rowid=?2", json.ToString(Newtonsoft.Json.Formatting.None), row["migration_rowid"]); }
                                    catch (Newtonsoft.Json.JsonException) { }
                                }
                            }
                        }
                    }
                    db.Execute("COMMIT");
                }
                catch { db.Execute("ROLLBACK"); throw; }
                if (db.ScalarString("PRAGMA integrity_check") != "ok") throw new IOException("路径迁移后的数据库完整性检查失败");
            }
        }

        internal static JObject SelectExisting(string target)
        {
            return SelectExistingCore(target, false);
        }

        private static JObject SelectExistingCore(string target, bool imported)
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CLAUDE_GUI_WORKSPACE"))) throw new InvalidOperationException("请先移除 CLAUDE_GUI_WORKSPACE 环境变量覆盖");
            target = ValidateRoot(target);
            if (!Directory.Exists(Path.Combine(target, ".claude-gui-v2"))) throw new ArgumentException("所选目录没有工作台数据；空目录请使用迁移模式");
            if (IsWithin(target, AppPaths.Workspace) || IsWithin(AppPaths.Workspace, target)) throw new ArgumentException("新旧目录不能相同或互相嵌套");
            var database = Path.Combine(target, ".claude-gui-v2", "agent-store.db");
            EnsureNoLinks(database);
            if (File.Exists(database)) using (var db = SqliteDb.Open(database))
                if (!string.Equals(db.ScalarString("PRAGMA integrity_check"), "ok", StringComparison.OrdinalIgnoreCase)) throw new IOException("所选数据目录的数据库完整性检查失败");
            var config = LocationConfig(target, AppPaths.Workspace);
            if (imported) { config["externalCliWorkspaces"] = Path.Combine(target, ".portable-cli"); config["externalSharedLibrary"] = Path.Combine(target, ".portable-shared"); }
            JsonUtil.WriteAtomic(ConfigPath, config);
            PendingRestart = true;
            var result = Status(); result["sourcePreserved"] = true; result["restartRequired"] = true;
            if (imported) { result["externalCliWorkspaces"] = config["externalCliWorkspaces"]; result["externalSharedLibrary"] = config["externalSharedLibrary"]; result["externalPathsMigrated"] = true; }
            return result;
        }

        internal static JObject SelectImported(string target)
        {
            return SelectExistingCore(target, true);
        }

        private static JObject LocationConfig(string target, string source)
        {
            return new JObject { ["schemaVersion"] = 1, ["workspace"] = target, ["previousWorkspace"] = source,
                ["externalCliWorkspaces"] = AppPaths.CliWorkspaces, ["externalSharedLibrary"] = AppPaths.SharedLibrary, ["updatedAt"] = ProviderStore.NowIso() };
        }
    }
}
