using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    // One gate orders catalogue writes, message writes and durable delete tombstones.
    internal static class SessionLifecycle
    {
        internal static readonly object Gate = new object();
        static string Tombstones { get { return Path.Combine(AppPaths.Data, "deleted-sessions.json"); } }
        static JArray ReadArray(string file) { return File.Exists(file) ? JArray.Parse(File.ReadAllText(file)) : new JArray(); }
        internal static JArray Sessions() { return ReadArray(AppPaths.SessionsFile); }
        internal static HashSet<string> Aliases(JToken value)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (value == null) return result;
            foreach (var obj in (value is JContainer ? ((JContainer)value).DescendantsAndSelf() : Enumerable.Empty<JToken>()).OfType<JObject>())
                foreach (var key in new[] { "id", "sessionId", "claudeSessionId", "coreSessionId" })
                { var id = (string)obj[key]; if (!string.IsNullOrWhiteSpace(id)) result.Add(id); }
            return result;
        }
        internal static bool Deleted(string id)
        {
            lock (Gate) return ReadArray(Tombstones).Any(x => string.Equals((string)x, id, StringComparison.OrdinalIgnoreCase));
        }
        internal static bool Hidden(string id, bool includeArchived = false)
        {
            return SuppressedIds(includeArchived).Contains(id);
        }
        internal static HashSet<string> SuppressedIds(bool includeArchived = false)
        {
            lock (Gate)
            {
                var hidden = new HashSet<string>(ReadArray(Tombstones).Values<string>(), StringComparer.OrdinalIgnoreCase);
                if (includeArchived) return hidden;
                foreach (var s in Sessions().OfType<JObject>().Where(s => (bool?)s["archived"] == true))
                {
                    hidden.UnionWith(Aliases(s));
                    var messages = JsonUtil.Read(Path.Combine(AppPaths.Messages, (string)s["id"] + ".json"), new JArray());
                    hidden.UnionWith(Aliases(messages));
                }
                return hidden;
            }
        }
        // Native CLI history is not the workbench catalogue. In particular, older
        // deletes have no tombstone and must not be rediscovered from ~/.claude.
        internal static HashSet<string> RegisteredTranscriptIds(bool includeArchived = false)
        {
            lock (Gate)
            {
                var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var session in Sessions().OfType<JObject>())
                {
                    if (!includeArchived && (bool?)session["archived"] == true) continue;
                    ids.UnionWith(Aliases(session));
                    var id = (string)session["id"];
                    if (!string.IsNullOrWhiteSpace(id) && Path.GetFileName(id) == id)
                        ids.UnionWith(Aliases(JsonUtil.Read(Path.Combine(AppPaths.Messages, id + ".json"), new JArray())));
                }
                ids.ExceptWith(SuppressedIds(includeArchived));
                return ids;
            }
        }
        internal static bool IsUnsentPlaceholder(JObject session, bool nativeHistoryExists, bool hasWork)
        {
            if (session == null || nativeHistoryExists || hasWork || (bool?)session["started"] == true ||
                (bool?)session["transcript"] == true || (bool?)session["archived"] == true ||
                !string.IsNullOrWhiteSpace((string)session["publishedAt"]) || (session["queue"] as JArray)?.Count > 0) return false;
            var id = (string)session["id"];
            if (string.IsNullOrWhiteSpace(id) || System.IO.Path.GetFileName(id) != id) return false;
            try
            {
                var file = System.IO.Path.Combine(AppPaths.Messages, id + ".json");
                if (!File.Exists(file)) return true;
                var messages = JArray.Parse(File.ReadAllText(file));
                return messages != null && messages.Count == 0;
            }
            catch { return false; } // Unknown/corrupt history must remain discoverable.
        }

        internal static void SaveSessions(JToken payload)
        {
            var items = payload as JArray;
            if (items == null) throw new ArgumentException("会话目录必须是数组");
            lock (Gate)
            {
                // Never let a stale browser snapshot recreate a deleted GUI/core alias.
                var saved = new JArray(items.OfType<JObject>().Where(s => !Aliases(s).Any(Deleted)));
                foreach (var existing in Sessions().OfType<JObject>().Where(s => (bool?)s["archived"] == true))
                {
                    var incoming = saved.OfType<JObject>().FirstOrDefault(s => (string)s["id"] == (string)existing["id"]);
                    if(incoming == null) saved.Add(existing.DeepClone());
                    else { incoming["archived"] = true; incoming["archivedAt"] = existing["archivedAt"]?.DeepClone(); }
                }
                JsonUtil.WriteAtomic(AppPaths.SessionsFile, saved);
            }
        }
        internal static void Restore(string id)
        {
            lock(Gate)
            {
                if(Deleted(id)) throw new InvalidOperationException("已删除的会话不能恢复");
                var sessions = Sessions(); var target = sessions.OfType<JObject>().FirstOrDefault(s => (string)s["id"] == id);
                if(target == null) throw new InvalidOperationException("会话不存在");
                target["archived"] = false; target.Remove("archivedAt"); JsonUtil.WriteAtomic(AppPaths.SessionsFile, sessions);
            }
        }
        internal static HashSet<string> Delete(string id, JObject request)
        {
            lock (Gate)
            {
                var sessions = Sessions();
                var target = sessions.OfType<JObject>().FirstOrDefault(s => string.Equals((string)s["id"], id, StringComparison.OrdinalIgnoreCase));
                var ids = Aliases(target); ids.Add(id);
                ids.UnionWith(Aliases(JsonUtil.Read(Path.Combine(AppPaths.Messages, id + ".json"), new JArray())));
                foreach (var v in request["transcriptIds"] as JArray ?? new JArray()) { var alias = (string)v; if (!string.IsNullOrWhiteSpace(alias)) ids.Add(alias); }
                var tombstones = new HashSet<string>(ReadArray(Tombstones).Values<string>(), StringComparer.OrdinalIgnoreCase);
                tombstones.UnionWith(ids);
                // Persist suppression first: interruption during physical cleanup cannot resurrect search hits.
                JsonUtil.WriteAtomic(Tombstones, new JArray(tombstones.OrderBy(x => x)));
                JsonUtil.WriteAtomic(AppPaths.SessionsFile, new JArray(sessions.OfType<JObject>().Where(s => !Aliases(s).Overlaps(ids))));
                return ids;
            }
        }
        internal static void TagWorkspace(string path, string sessionId, string harness)
        {
            JsonUtil.WriteAtomic(Path.Combine(path, ".openagent-task.json"), new JObject { ["owner"] = "OpenAgentWorkbench", ["schema"] = 1, ["sessionId"] = sessionId, ["harness"] = harness, ["path"] = Path.GetFullPath(path) });
        }
    }
}
