using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    // Restore display text only from exact inputs recorded by this Workbench.
    // A marker occurring in ordinary user prose is never sufficient evidence.
    internal static class TranscriptInputProvenance
    {
        private static readonly object Gate = new object();
        private static DateTime Expires;
        private static string Root = "";
        private static Dictionary<string, Dictionary<string, JObject>> Inputs = new Dictionary<string, Dictionary<string, JObject>>(StringComparer.OrdinalIgnoreCase);
        private static bool RecordedSkillHint(string runId, string hint)
        {
            var database = Path.Combine(AppPaths.Data, "agent-store.db");
            if (!File.Exists(database)) return false;
            string hash;
            using (var sha = System.Security.Cryptography.SHA256.Create()) hash = string.Concat(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(hint)).Select(b => b.ToString("X2")));
            try { using (var db = SqliteDb.Open(database)) return db.Query("SELECT content_sha256 FROM context_entries WHERE run_id=?1 AND source_type='skill-adapter'", runId).Any(row => string.Equals(Convert.ToString(row["content_sha256"]), hash, StringComparison.OrdinalIgnoreCase)); }
            catch { return false; }
        }
        public static void Record(string path, JObject origin)
        {
            lock (Gate)
            {
                File.AppendAllText(path, origin.ToString(Newtonsoft.Json.Formatting.None) + Environment.NewLine, new System.Text.UTF8Encoding(false));
                Expires = DateTime.MinValue;
            }
        }
        public static Dictionary<string, JObject> ForSession(string sessionId)
        {
            lock (Gate)
            {
                if (Root != AppPaths.Runs || DateTime.UtcNow >= Expires)
                {
                    Root = AppPaths.Runs; Expires = DateTime.UtcNow.AddSeconds(2);
                    var next = new Dictionary<string, Dictionary<string, JObject>>(StringComparer.OrdinalIgnoreCase);
                    if (Directory.Exists(Root)) foreach (var folder in Directory.GetDirectories(Root))
                    {
                        if (DesktopAgentDiscovery.HasLink(folder)) continue;
                        var requestFile = Path.Combine(folder, "request.json");
                        if (!File.Exists(requestFile) || DesktopAgentDiscovery.HasLink(requestFile)) continue;
                        var request = JsonUtil.Read(requestFile, new JObject()) as JObject ?? new JObject();
                        var session = (string)request["sessionId"] ?? "";
                        if (session.Length == 0) continue;
                        Dictionary<string, JObject> map;
                        if (!next.TryGetValue(session, out map)) next[session] = map = new Dictionary<string, JObject>(StringComparer.Ordinal);
                        var submitted = (string)request["prompt"] ?? "";
                        var original = (string)request["userPrompt"];
                        if (original == null)
                        {
                            original = submitted;
                            const string marker = "\n\n<workbench_matched_skills>\n以下为已启用、按本轮请求命中的本地 Skill。";
                            var index = original.LastIndexOf(marker, StringComparison.Ordinal);
                            if ((request["matchedSkills"] as JArray)?.Count > 0 && index >= 0 && original.EndsWith("\n</workbench_matched_skills>", StringComparison.Ordinal) && RecordedSkillHint(Path.GetFileName(folder), original.Substring(index))) original = original.Substring(0, index);
                            var attachments = (request["attachments"] as JArray ?? new JArray()).Values<string>().ToArray();
                            var hint = ContextBudgetPlanner.BuildAttachmentHint(attachments);
                            if (hint.Length > 0 && original.EndsWith(hint, StringComparison.Ordinal)) original = original.Substring(0, original.Length - hint.Length);
                        }
                        if (submitted.Length > 0 && original != submitted) map[submitted] = new JObject { ["text"] = original, ["internal"] = false };
                        var origins = Path.Combine(folder, "input-provenance.jsonl");
                        if (File.Exists(origins) && !DesktopAgentDiscovery.HasLink(origins))
                        {
                            try { foreach (var line in File.ReadLines(origins)) { JObject item; try { item = JObject.Parse(line); } catch { continue; } var text = (string)item["submitted"] ?? ""; if (text.Length > 0) map[text] = item; } }
                            catch (IOException) { }
                        }
                    }
                    Inputs = next;
                }
                Dictionary<string, JObject> result;
                return Inputs.TryGetValue(sessionId, out result) ? result : new Dictionary<string, JObject>(StringComparer.Ordinal);
            }
        }
    }
}
