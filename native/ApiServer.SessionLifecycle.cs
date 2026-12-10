using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    internal sealed partial class ApiServer
    {
        readonly Dictionary<string, JObject> _cleanupPreviews = new Dictionary<string, JObject>();
        bool WorkspaceReferenced(string path, string sessionId)
        {
            Func<string, bool> matches = value => { try { return !string.IsNullOrWhiteSpace(value) && WorkspaceLayout.IsInside(path, value); } catch { return true; } };
            if (SessionLifecycle.Sessions().OfType<JObject>().Any(s => SessionLifecycle.Aliases(s).Contains(sessionId) || matches((string)s["workspace"]))) return true;
            if (_jobs.Values.Any(j => j.IsActive && (string.Equals(j.SessionId, sessionId, StringComparison.OrdinalIgnoreCase) || matches(j.Workspace)))) return true;
            // Queued and scheduled jobs may still need the directory even after their GUI row is gone.
            if (_eventStore.ListQueue(sessionId, false).Count > 0) return true;
            return _eventStore.ListSchedules(true).OfType<JObject>().Any(s =>
                (string.Equals((string)s["sessionId"], sessionId, StringComparison.OrdinalIgnoreCase) || matches((string)s["workspace"])) &&
                new[] { "scheduled", "retry", "running" }.Contains((string)s["state"] ?? ""));
        }
        static string CleanupFingerprint(string path)
        {
            var values = new List<string>();
            Action<string> scan = null;
            scan = p => {
                var attributes = File.GetAttributes(p);
                if ((attributes & FileAttributes.ReparsePoint) != 0 || string.Equals(Path.GetFileName(p), ".git", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("链接或 Git 工作区不参与清理");
                if ((attributes & FileAttributes.Directory) != 0) { values.Add(p); foreach(var child in Directory.GetFileSystemEntries(p).OrderBy(x => x)) scan(child); }
                else { var f = new FileInfo(p); values.Add(p + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks); }
                if(values.Count > 10000) throw new InvalidOperationException("目录过大，请手动检查");
            };
            scan(path);
            using(var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", values))));
        }
        static bool ManagedCleanupPath(string path, JObject tag)
        {
            if ((string)tag["owner"] != "OpenAgentWorkbench" || (int?)tag["schema"] != 1 || string.IsNullOrWhiteSpace((string)tag["sessionId"])) return false;
            var harness = (string)tag["harness"] ?? "";
            var root = Path.GetFullPath(WorkspaceLayout.HarnessRoot(harness));
            if (!string.Equals(Path.GetDirectoryName(path), root, StringComparison.OrdinalIgnoreCase) || !string.Equals(path, (string)tag["path"], StringComparison.OrdinalIgnoreCase)) return false;
            // Check all ancestors too: an app root can itself have been replaced by a junction.
            for(var p = path; !string.IsNullOrEmpty(p); p = Path.GetDirectoryName(p))
                if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0) return false;
            return true;
        }
        async Task CleanupTaskWorkspaces(HttpListenerContext context)
        {
            var body = JsonUtil.ObjectOrEmpty(await ReadBody(context.Request));
            JObject response;
            lock(SessionLifecycle.Gate)
            {
                if ((bool?)body["apply"] == true)
                {
                    var token = (string)body["previewToken"] ?? "";
                    JObject preview;
                    if (!_cleanupPreviews.TryGetValue(token, out preview) || (DateTimeOffset)preview["expiresAt"] < DateTimeOffset.UtcNow) throw new InvalidOperationException("清理预览已过期，请重新预览");
                    _cleanupPreviews.Remove(token);
                    var moved = new JArray(); var skipped = new JArray();
                    foreach(var candidate in ((JArray)preview["candidates"]).OfType<JObject>())
                    {
                        var path = (string)candidate["path"];
                        try {
                            var tag = JsonUtil.ObjectOrEmpty(JsonUtil.Read(Path.Combine(path, ".openagent-task.json"), new JObject()));
                            if (!ManagedCleanupPath(path, tag) || WorkspaceReferenced(path, (string)tag["sessionId"]) || CleanupFingerprint(path) != (string)candidate["fingerprint"]) { skipped.Add(path); continue; }
                            // Same-volume rename detaches only the validated direct child, never traverses files or links.
                            var trash = Path.Combine(Path.GetDirectoryName(path), ".openagent-cleaned");
                            Directory.CreateDirectory(trash);
                            if ((File.GetAttributes(trash) & FileAttributes.ReparsePoint) != 0) throw new IOException("清理暂存目录为链接");
                            var destination = Path.Combine(trash, Guid.NewGuid().ToString("N"));
                            Directory.Move(path, destination); moved.Add(new JObject { ["path"] = path, ["recoveryPath"] = destination });
                        } catch { skipped.Add(path); }
                    }
                    response = new JObject { ["cleaned"] = moved, ["skipped"] = skipped, ["permanentDeletion"] = false };
                }
                else
                {
                    var candidates = new JArray();
                    if(Directory.Exists(WorkspaceLayout.CliRoot)) foreach(var root in Directory.GetDirectories(WorkspaceLayout.CliRoot))
                    {
                        if((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) continue;
                        foreach(var path in Directory.GetDirectories(root)) try {
                            var tag = JsonUtil.Read(Path.Combine(path, ".openagent-task.json"), new JObject()) as JObject ?? new JObject();
                            if(ManagedCleanupPath(path, tag) && !WorkspaceReferenced(path, (string)tag["sessionId"])) candidates.Add(new JObject { ["path"] = path, ["sessionId"] = tag["sessionId"], ["fingerprint"] = CleanupFingerprint(path) });
                        } catch { }
                    }
                    var token = Guid.NewGuid().ToString("N");
                    response = new JObject { ["previewToken"] = token, ["expiresAt"] = DateTimeOffset.UtcNow.AddMinutes(5), ["candidates"] = candidates, ["permanentDeletion"] = false };
                    _cleanupPreviews.Clear(); _cleanupPreviews[token] = (JObject)response.DeepClone();
                }
            }
            await WriteJsonAsync(context.Response, response);
        }
    }
}
