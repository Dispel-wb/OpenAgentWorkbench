using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    internal static class PortableTransfer
    {
        private const long MaxBytes = 4L * 1024 * 1024 * 1024;
        private const int MaxFiles = 50000;
        private static readonly string[] AlwaysExcluded = { ".git", "node_modules", ".packages", ".venv", "desktop-agent-cache", "updates", "logs", "runs", "cache", "build", "dist",
            ".claude", ".codex", ".gemini", ".qwen", ".grok", ".kimi", ".trae", ".opencode", ".agents", ".env", ".env.local", ".mcp.json", "opencode.json", "opencode.jsonc", "id_rsa", "id_ed25519", "native-webview-profile", "diagnostics", "extension-trust" };
        internal static JObject Rules(JObject supplied)
        {
            supplied = supplied ?? new JObject();
            var rules = new JObject();
            foreach (var key in new[] { "conversations", "settings", "workspaceFiles", "images", "auditHistory" })
            { if (supplied[key] != null && supplied[key].Type != JTokenType.Boolean) throw new ArgumentException("迁移规则必须为布尔值：" + key); rules[key] = (bool?)supplied[key] ?? true; }
            var excluded = supplied["excludeFolders"] as JArray ?? new JArray();
            if (excluded.Count > 50 || excluded.Any(value => value.Type != JTokenType.String || ((string)value).Length == 0 || ((string)value).Length > 100 || ((string)value).IndexOfAny(new[] { '/', '\\', ':', '*', '?', '\0' }) >= 0 || (string)value == "." || (string)value == "..")) throw new ArgumentException("排除目录仅接受最多 50 个目录名称，不接受路径或通配符");
            rules["excludeFolders"] = excluded.DeepClone();
            if (!((bool)rules["conversations"])) rules["auditHistory"] = false;
            return rules;
        }

        internal static JObject Export(string destination, JObject supplied, Action<string> snapshot)
        {
            destination = Path.GetFullPath(destination); StoragePolicy.EnsureNoLinks(destination);
            if (!Path.GetExtension(destination).Equals(".zip", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("迁移包必须保存为 .zip 文件");
            if (!Directory.Exists(Path.GetDirectoryName(destination))) throw new ArgumentException("保存目录不存在");
            if (StoragePolicy.IsWithin(destination, AppPaths.Workspace)) throw new ArgumentException("请将迁移包保存在当前数据目录之外，避免把数据包递归打包");
            var rules = Rules(supplied); var temporary = Path.Combine(Path.GetTempPath(), "openagent-export-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temporary);
            var stagingZip = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var records = new JArray(); var skipped = new JArray(); var mappings = new JArray(); long bytes = 0;
            try
            {
                using (var archive = ZipFile.Open(stagingZip, ZipArchiveMode.Create))
                {
                    var roots = new List<Tuple<string, string>> { Tuple.Create(AppPaths.Workspace, "") };
                    if ((bool)rules["workspaceFiles"] && !string.IsNullOrWhiteSpace(AppPaths.CliWorkspaces) && Directory.Exists(AppPaths.CliWorkspaces) && !StoragePolicy.IsWithin(AppPaths.CliWorkspaces, AppPaths.Workspace)) roots.Add(Tuple.Create(AppPaths.CliWorkspaces, ".portable-cli/"));
                    if ((bool)rules["settings"] && !string.IsNullOrWhiteSpace(AppPaths.SharedLibrary) && Directory.Exists(AppPaths.SharedLibrary) && !StoragePolicy.IsWithin(AppPaths.SharedLibrary, AppPaths.Workspace)) roots.Add(Tuple.Create(AppPaths.SharedLibrary, ".portable-shared/"));
                    var exclude = new HashSet<string>(AlwaysExcluded.Concat(((JArray)rules["excludeFolders"]).Values<string>()), StringComparer.OrdinalIgnoreCase);
                    foreach (var root in roots)
                    {
                    if (root.Item2.Length > 0 && StoragePolicy.IsWithin(AppPaths.Workspace, root.Item1)) throw new InvalidOperationException("CLI 或共享库目录不能包含整个数据目录；请调整目录设置或关闭该部分迁移");
                    if (StoragePolicy.IsWithin(destination, root.Item1)) throw new ArgumentException("请将迁移包保存到所有待打包目录之外");
                    if (root.Item2.Length > 0 && roots.Any(other => other != root && other.Item2.Length > 0 && (StoragePolicy.IsWithin(root.Item1, other.Item1) || StoragePolicy.IsWithin(other.Item1, root.Item1)))) throw new InvalidOperationException("CLI 与共享库目录互相嵌套，无法生成明确的迁移映射；请调整目录或迁移规则");
                    if (root.Item2.Length > 0) mappings.Add(new JObject { ["source"] = root.Item1, ["relative"] = root.Item2.TrimEnd('/') });
                    var stack = new Stack<string>(); stack.Push(root.Item1);
                    while (stack.Count > 0)
                    {
                        var directory = stack.Pop(); StoragePolicy.EnsureNoLinks(directory);
                        foreach (var child in Directory.EnumerateDirectories(directory))
                        {
                            if (exclude.Contains(Path.GetFileName(child))) continue;
                            if (DesktopAgentDiscovery.HasLink(child)) { skipped.Add(child); continue; }
                            stack.Push(child);
                        }
                        foreach (var file in Directory.EnumerateFiles(directory))
                        {
                            var relative = root.Item2 + file.Substring(root.Item1.TrimEnd('\\', '/').Length).TrimStart('\\', '/').Replace('\\', '/');
                            if (!Include(relative, rules) || DesktopAgentDiscovery.HasLink(file)) continue;
                            var input = file;
                            // Provider credentials and machine capabilities cannot be copied across DPAPI identities.
                            if ((OperationalJson(relative) || relative == ".portable-shared/mcp/servers.json") && !relative.StartsWith(".claude-gui-v2/messages/", StringComparison.OrdinalIgnoreCase))
                            {
                                if (new FileInfo(file).Length > 32L * 1024 * 1024) throw new IOException("配置文件过大：" + relative);
                                var json = JToken.Parse(File.ReadAllText(file)); ScrubConfiguration(json);
                                input = Path.Combine(temporary, Guid.NewGuid().ToString("N") + ".json"); JsonUtil.WriteAtomic(input, json);
                            }
                            AddFile(archive, input, "workspace/" + relative, records, ref bytes);
                        }
                    }
                    }
                    if ((bool)rules["conversations"])
                    {
                        var sessions = JsonUtil.Read(AppPaths.SessionsFile, new JArray()) as JArray ?? new JArray();
                        foreach (var session in sessions.OfType<JObject>())
                        {
                            var id = (string)session["id"] ?? ""; Guid valid; if (!Guid.TryParse(id, out valid)) continue;
                            var name = "workspace/.claude-gui-v2/messages/" + id + ".json";
                            if (records.OfType<JObject>().Any(record => (string)record["path"] == name)) continue;
                            var messages = WorkbenchApi.PortableTranscriptMessages((string)session["claudeSessionId"] ?? id);
                            if (messages == null && ((bool?)session["started"] ?? false)) throw new IOException("会话缺少可迁移的消息记录，请先打开该会话完成消息缓存后重试：" + ((string)session["title"] ?? id));
                            if (messages != null) { var file = Path.Combine(temporary, Guid.NewGuid().ToString("N") + ".json"); JsonUtil.WriteAtomic(file, messages); AddFile(archive, file, name, records, ref bytes); }
                        }
                    }
                    var db = Path.Combine(AppPaths.Data, "agent-store.db");
                    if ((bool)rules["auditHistory"] && File.Exists(db))
                    {
                        var copy = Path.Combine(temporary, "agent-store.db"); snapshot(copy); DisableExecution(copy);
                        AddFile(archive, copy, "workspace/.claude-gui-v2/agent-store.db", records, ref bytes);
                    }
                    var manifest = new JObject { ["format"] = "openagent-portable-transfer", ["schemaVersion"] = 1, ["createdAt"] = DateTimeOffset.UtcNow.ToString("o"), ["edition"] = EditionInfo.Id,
                        ["sourceWorkspace"] = AppPaths.Workspace, ["pathMappings"] = mappings, ["rules"] = rules, ["files"] = records, ["credentialsIncluded"] = false, ["automaticExecutionDisabled"] = true, ["skippedLinks"] = skipped };
                    using (var writer = new StreamWriter(archive.CreateEntry("transfer-manifest.json").Open(), new UTF8Encoding(false))) writer.Write(manifest.ToString());
                }
                // Verify the finished ZIP before publishing. Existing user files are only replaced after success.
                Verify(stagingZip);
                if (File.Exists(destination)) File.Replace(stagingZip, destination, null); else File.Move(stagingZip, destination);
                return new JObject { ["saved"] = true, ["path"] = destination, ["files"] = records.Count, ["bytes"] = bytes, ["credentialsIncluded"] = false, ["skippedLinks"] = skipped, ["rules"] = rules };
            }
            finally
            {
                // Only this operation's generated scratch directory and staging file are owned here.
                var tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                if (temporary.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(temporary).StartsWith("openagent-export-", StringComparison.Ordinal) && !DesktopAgentDiscovery.HasLink(temporary)) try { Directory.Delete(temporary, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                if (File.Exists(stagingZip) && !DesktopAgentDiscovery.HasLink(stagingZip)) try { File.Delete(stagingZip); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static bool Include(string relative, JObject rules)
        {
            var name = Path.GetFileName(relative);
            if (AlwaysExcluded.Contains(name, StringComparer.OrdinalIgnoreCase)) return false;
            var parts = relative.Split('/');
            if (parts.Length > 3 && parts[0] == ".portable-cli" && (parts[2] == "sessions" || parts[2] == "home")) return false;
            if (relative.StartsWith(".portable-shared/", StringComparison.Ordinal)) return (bool)rules["settings"];
            if (relative.StartsWith(".claude-gui-v2/", StringComparison.OrdinalIgnoreCase))
            {
                if (relative.StartsWith(".claude-gui-v2/clipboard/", StringComparison.OrdinalIgnoreCase)) return (bool)rules["conversations"];
                if (name.StartsWith("agent-store.db", StringComparison.OrdinalIgnoreCase) || new[] { "runtime-state.json", "host-auth.json", "update-channel.json", "storage-migration.json", "ui-connection-state.json", "watchdog-state.json" }.Contains(name, StringComparer.OrdinalIgnoreCase) || name.Contains("startup-snapshot") || name.EndsWith(".log", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) return false;
                var conversation = relative.StartsWith(".claude-gui-v2/messages/", StringComparison.OrdinalIgnoreCase) || relative.StartsWith(".claude-gui-v2/clipboard/", StringComparison.OrdinalIgnoreCase) || name == "sessions.json" || name == "deleted-sessions.json" || name.IndexOf("lifecycle", StringComparison.OrdinalIgnoreCase) >= 0;
                return conversation ? (bool)rules["conversations"] : (bool)rules["settings"];
            }
            if (relative.StartsWith("生成图片/", StringComparison.Ordinal) || relative.StartsWith("images/", StringComparison.OrdinalIgnoreCase)) return (bool)rules["images"];
            return (bool)rules["workspaceFiles"] && name != ".git";
        }

        private static void ScrubConfiguration(JToken token)
        {
            var obj = token as JObject;
            if (obj != null)
            {
                var automatic = new[] { "at", "frequency", "repeatMinutes", "schedule", "cron", "command", "executable", "url" }.Any(key => obj[key] != null);
                foreach (var property in obj.Properties().ToArray())
                {
                    var key = property.Name.ToLowerInvariant();
                    if (key.Contains("tokenencrypted") || key.Contains("password") || key.Contains("secret") || key.EndsWith("api_key") || key.EndsWith("apikey") || key.EndsWith("token") || key == "authorization" || key.EndsWith("executable") || key == "dshentry" || key == "pientry" || key == "dshdesktoparchive") { property.Remove(); continue; }
                    if ((key == "enabled" && automatic) || key == "autostart") property.Value = false;
                    else ScrubConfiguration(property.Value);
                }
            }
            else if (token is JArray) foreach (var child in (JArray)token) ScrubConfiguration(child);
        }

        private static void AddFile(ZipArchive archive, string source, string name, JArray records, ref long total)
        {
            var size = new FileInfo(source).Length; total += size;
            if (records.Count >= MaxFiles || total > MaxBytes || size > 1024L * 1024 * 1024) throw new IOException("迁移包超过限制（50,000 文件、合计 4 GB、单文件 1 GB）；请调整迁移规则");
            archive.CreateEntryFromFile(source, name, CompressionLevel.Optimal);
            records.Add(new JObject { ["path"] = name, ["size"] = size, ["sha256"] = NativeUpdater.Sha256(source) });
        }

        internal static JObject Verify(string path)
        {
            StoragePolicy.EnsureNoLinks(path);
            using (var archive = ZipFile.OpenRead(path)) return ValidateArchive(archive);
        }

        private static JObject ValidateArchive(ZipArchive archive)
        {
            if (archive.Entries.Count > MaxFiles + 1) throw new InvalidDataException("迁移包文件数过多");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); long total = 0;
            foreach (var entry in archive.Entries)
            {
                if (!names.Add(entry.FullName) || !SafeName(entry.FullName) || (entry.ExternalAttributes >> 16 & 0xF000) == 0xA000 || (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("迁移包包含不安全路径、重复文件或链接");
                if (entry.Length > 1024L * 1024 * 1024 || (total += entry.Length) > MaxBytes) throw new InvalidDataException("迁移包解压大小超过限制");
            }
            var manifestEntry = archive.GetEntry("transfer-manifest.json");
            if (manifestEntry == null || manifestEntry.Length > 16 * 1024 * 1024) throw new InvalidDataException("缺少有效的工作台迁移清单");
            JObject manifest;
            using (var input = manifestEntry.Open()) using (var memory = new MemoryStream()) { CopyBounded(input, memory, manifestEntry.Length); manifest = JObject.Parse(new UTF8Encoding(false, true).GetString(memory.ToArray())); }
            if ((string)manifest["format"] != "openagent-portable-transfer" || (int?)manifest["schemaVersion"] != 1 || (string)manifest["edition"] != EditionInfo.Id) throw new InvalidDataException("迁移包格式、版本或软件版本类型不匹配");
            var sourceRoot = (string)manifest["sourceWorkspace"] ?? "";
            if (sourceRoot.Length > 1000 || !Path.IsPathRooted(sourceRoot)) throw new InvalidDataException("迁移包缺少有效源目录");
            foreach (var mapping in manifest["pathMappings"] as JArray ?? new JArray())
            { var relative = (string)mapping["relative"] ?? ""; var source = (string)mapping["source"] ?? ""; if (!new[] {".portable-cli", ".portable-shared"}.Contains(relative) || source.Length > 1000 || !Path.IsPathRooted(source)) throw new InvalidDataException("迁移路径映射无效"); }
            var files = manifest["files"] as JArray; if (files == null || files.Count != archive.Entries.Count - 1) throw new InvalidDataException("迁移清单文件数不匹配");
            var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var record in files.OfType<JObject>())
            {
                var name = (string)record["path"] ?? "";
                if (!name.StartsWith("workspace/", StringComparison.Ordinal) || !listed.Add(name)) throw new InvalidDataException("迁移清单有无效路径或重复记录");
                if (name.Split('/').Any(segment => AlwaysExcluded.Contains(segment, StringComparer.OrdinalIgnoreCase)) || new[] { "workspace/.claude-gui-v2/runtime-state.json", "workspace/.claude-gui-v2/host-auth.json", "workspace/.claude-gui-v2/update-channel.json" }.Contains(name, StringComparer.OrdinalIgnoreCase)) throw new InvalidDataException("迁移包包含不允许导入的机器状态或依赖目录");
                var entry = archive.GetEntry(name); if (entry == null || entry.Length != (long?)record["size"]) throw new InvalidDataException("迁移文件大小不匹配");
                using (var hash = System.Security.Cryptography.SHA256.Create()) using (var input = entry.Open())
                using (var hashing = new System.Security.Cryptography.CryptoStream(Stream.Null, hash, System.Security.Cryptography.CryptoStreamMode.Write))
                { CopyBounded(input, hashing, entry.Length); hashing.FlushFinalBlock(); if (!string.Equals(BitConverter.ToString(hash.Hash).Replace("-", ""), (string)record["sha256"], StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("迁移文件校验失败：" + name); }
            }
            if (listed.Count != files.Count) throw new InvalidDataException("迁移清单包含非法记录");
            return manifest;
        }

        private static bool SafeName(string name)
        {
            if (name == "transfer-manifest.json") return true;
            if (!name.StartsWith("workspace/", StringComparison.Ordinal) || name.Length > 800 || name.IndexOfAny(new[] {'\\', ':', '\0'}) >= 0) return false;
            return name.Split('/').All(part => part.Length > 0 && part != "." && part != ".." && !part.EndsWith(".") && !part.EndsWith(" ") && part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !new[] {"CON","PRN","AUX","NUL","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"}.Contains(part.Split('.')[0].ToUpperInvariant()));
        }

        internal static JObject Import(string path, string target)
        {
            target = StoragePolicy.ValidateRoot(target);
            if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any()) throw new ArgumentException("恢复目标必须为空；不会覆盖已有数据");
            if (StoragePolicy.IsWithin(target, AppPaths.Workspace) || StoragePolicy.IsWithin(AppPaths.Workspace, target)) throw new ArgumentException("恢复目录不能与现有数据目录重叠");
            // One read handle binds validation and extraction to the same file.
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                StoragePolicy.EnsureNoLinks(path); var manifest = ValidateArchive(archive); Directory.CreateDirectory(target);
                foreach (var record in ((JArray)manifest["files"]).OfType<JObject>())
                {
                    var name = (string)record["path"]; var destination = Path.GetFullPath(Path.Combine(target, name.Substring("workspace/".Length).Replace('/', Path.DirectorySeparatorChar)));
                    if (!StoragePolicy.IsWithin(destination, target)) throw new InvalidDataException("恢复路径越界"); StoragePolicy.EnsureNoLinks(destination);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)); using (var input = archive.GetEntry(name).Open()) using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None)) CopyBounded(input, output, archive.GetEntry(name).Length);
                    if (!string.Equals(NativeUpdater.Sha256(destination), (string)record["sha256"], StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("恢复后文件校验失败");
                    if (OperationalJson(name.Substring("workspace/".Length)))
                    {
                        if (new FileInfo(destination).Length > 32L * 1024 * 1024) throw new InvalidDataException("迁移配置文件过大");
                        var metadata = JToken.Parse(File.ReadAllText(destination)); StoragePolicy.RemapMetadata(metadata, (string)manifest["sourceWorkspace"], target);
                        foreach (var mapping in manifest["pathMappings"] as JArray ?? new JArray()) StoragePolicy.RemapMetadata(metadata, (string)mapping["source"], Path.Combine(target, ((string)mapping["relative"]).Replace('/', Path.DirectorySeparatorChar)));
                        if (!name.StartsWith("workspace/.claude-gui-v2/messages/", StringComparison.OrdinalIgnoreCase)) ScrubConfiguration(metadata);
                        JsonUtil.WriteAtomic(destination, metadata);
                    }
                }
                var data = Path.Combine(target, ".claude-gui-v2"); Directory.CreateDirectory(data);
                var database = Path.Combine(data, "agent-store.db");
                if (File.Exists(database))
                {
                    StoragePolicy.RemapDatabase(database, (string)manifest["sourceWorkspace"], target);
                    foreach (var mapping in manifest["pathMappings"] as JArray ?? new JArray()) StoragePolicy.RemapDatabase(database, (string)mapping["source"], Path.Combine(target, ((string)mapping["relative"]).Replace('/', Path.DirectorySeparatorChar)));
                    DisableExecution(database);
                }
                JsonUtil.WriteAtomic(Path.Combine(data, "transfer-origin-manifest.json"), manifest);
                JsonUtil.WriteAtomic(Path.Combine(data, "transfer-import.json"), new JObject { ["importedAt"] = DateTimeOffset.UtcNow.ToString("o"), ["sourcePackage"] = Path.GetFileName(path), ["sourcePackageSha256"] = NativeUpdater.Sha256(path), ["credentialsRequireSignIn"] = true, ["automaticExecutionDisabled"] = true,
                    ["operationalMetadataRemapped"] = true, ["historicalEventPayloadsRewritten"] = false, ["sourceWorkspace"] = manifest["sourceWorkspace"], ["pathMappings"] = manifest["pathMappings"]?.DeepClone() ?? new JArray() });
                var sessionsFile = Path.Combine(data, "sessions.json");
                var sessions = JsonUtil.Read(sessionsFile, new JArray()) as JArray ?? new JArray();
                foreach (var session in sessions.OfType<JObject>())
                {
                    session["started"] = false; session["transcript"] = false; session["claudeSessionId"] = Guid.NewGuid().ToString();
                    session["needsContextReplay"] = true; session["queue"] = new JArray();
                }
                JsonUtil.WriteAtomic(sessionsFile, sessions);
                var messagesRoot = Path.Combine(data, "messages");
                if (Directory.Exists(messagesRoot)) foreach (var file in Directory.EnumerateFiles(messagesRoot, "*.json"))
                {
                    var messages = JsonUtil.Read(file, new JArray()) as JArray ?? new JArray();
                    foreach (var message in messages.OfType<JObject>()) message["streaming"] = false;
                    JsonUtil.WriteAtomic(file, messages);
                }
                var layout = Path.Combine(target, ".portable-shared", "layout.json");
                if (File.Exists(layout))
                {
                    var metadata = JToken.Parse(File.ReadAllText(layout)); StoragePolicy.RemapMetadata(metadata, (string)manifest["sourceWorkspace"], target);
                    foreach (var mapping in manifest["pathMappings"] as JArray ?? new JArray()) StoragePolicy.RemapMetadata(metadata, (string)mapping["source"], Path.Combine(target, (string)mapping["relative"]));
                    JsonUtil.WriteAtomic(layout, metadata);
                }
                var shared = Path.Combine(target, ".portable-shared");
                var skills = Path.Combine(shared, "skills");
                if (Directory.Exists(skills)) foreach (var skill in Directory.EnumerateDirectories(skills))
                    if (File.Exists(Path.Combine(skill, "SKILL.md"))) MarkImportedExtension(Path.Combine(skill, ExtensionTrustPolicy.SkillMetadataName));
                var agents = Path.Combine(shared, "agents");
                if (Directory.Exists(agents)) foreach (var agent in Directory.EnumerateFiles(agents, "*.md")) MarkImportedExtension(Path.Combine(agents, "." + Path.GetFileNameWithoutExtension(agent) + ".workbench-package.json"));
                var mcp = Path.Combine(shared, "mcp", "servers.json");
                if (File.Exists(mcp)) File.Move(mcp, mcp + ".imported-disabled");
                return new JObject { ["workspace"] = target, ["files"] = ((JArray)manifest["files"]).Count, ["credentialsRequireSignIn"] = true, ["automaticExecutionDisabled"] = true, ["extensionReviewRequired"] = true, ["sourcePreserved"] = true };
            }
        }

        internal static bool OperationalJson(string relative)
        {
            relative = relative.Replace('\\', '/');
            if (relative.StartsWith(".portable-cli/", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(relative) == ".openagent-task.json") return true;
            if (relative.StartsWith(".claude-gui-v2/messages/", StringComparison.OrdinalIgnoreCase) && relative.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return true;
            const string prefix = ".claude-gui-v2/";
            if (!relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            var name = relative.Substring(prefix.Length);
            return new[] { "settings.json", "sessions.json", "providers-v2.json", "projects.json", "projects-hidden.json", "schedules.json", "deleted-sessions.json", "request.json" }.Contains(name, StringComparer.OrdinalIgnoreCase);
        }

        private static void MarkImportedExtension(string metadataPath)
        {
            var metadata = JsonUtil.Read(metadataPath, new JObject()) as JObject ?? new JObject();
            metadata["sourceSignatureStatus"] = metadata["signatureStatus"]?.DeepClone();
            metadata["signatureStatus"] = "imported-untrusted";
            metadata["trustSource"] = "portable-transfer-requires-local-confirmation";
            JsonUtil.WriteAtomic(metadataPath, metadata);
        }

        private static void DisableExecution(string path)
        {
            using (var db = SqliteDb.Open(path))
            {
                foreach (var table in new[] { "runs", "turns", "task_queue", "schedules", "approvals" })
                    if (db.ScalarString("SELECT name FROM sqlite_master WHERE type='table' AND name=?1", table) == table)
                        db.Execute("UPDATE \"" + table + "\" SET state=?1 WHERE state NOT IN ('completed','failed','cancelled','rejected','expired','dead_letter')", table == "schedules" ? "disabled" : "cancelled");
                foreach (var item in new[] { new[] { "runs", "source_json" }, new[] { "tasks", "source_json" }, new[] { "schedules", "payload_json" }, new[] { "task_queue", "payload_json" } })
                {
                    if (db.ScalarString("SELECT name FROM sqlite_master WHERE type='table' AND name=?1", item[0]) != item[0]) continue;
                    foreach (var row in db.Query("SELECT rowid AS transfer_rowid," + item[1] + " AS transfer_json FROM " + item[0] + " WHERE " + item[1] + " IS NOT NULL"))
                    {
                        var json = JToken.Parse(Convert.ToString(row["transfer_json"])); ScrubConfiguration(json);
                        db.Execute("UPDATE " + item[0] + " SET " + item[1] + "=?1 WHERE rowid=?2", json.ToString(Newtonsoft.Json.Formatting.None), row["transfer_rowid"]);
                    }
                }
                if (db.ScalarString("PRAGMA integrity_check") != "ok") throw new InvalidDataException("迁移数据库完整性验证失败");
            }
        }

        private static void CopyBounded(Stream input, Stream output, long maximum)
        {
            var buffer = new byte[65536]; long total = 0; int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0) { total += read; if (total > maximum) throw new InvalidDataException("ZIP 解压数据超过声明大小"); output.Write(buffer, 0, read); }
            if (total != maximum) throw new InvalidDataException("ZIP 解压数据长度不符");
        }
    }
}
