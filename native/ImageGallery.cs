using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    internal sealed partial class AgentEventStore
    {
        internal Dictionary<string, JObject> LegacyImageMetadata()
        {
            lock (_gate)
            using (var db = SqliteDb.Open(_path))
            {
                var entries = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
                foreach (var row in db.Query("SELECT path,task_id,run_id,metadata_json,created_at FROM artifacts WHERE kind='generated-image' ORDER BY created_at"))
                {
                    var info = ParseJson(Convert.ToString(row["metadata_json"])) as JObject ?? new JObject();
                    info["sessionId"] = Convert.ToString(row["task_id"]);
                    info["runId"] = Convert.ToString(row["run_id"]);
                    info["createdAt"] = Convert.ToString(row["created_at"]);
                    entries[System.IO.Path.GetFileName(Convert.ToString(row["path"]))] = info;
                }
                return entries;
            }
        }
    }

    internal sealed partial class ApiServer
    {
        private static readonly object GalleryGate = new object();
        private static readonly Regex GalleryFileName = new Regex(@"^生成图片-\d{8}-\d{6}-[a-f0-9]{8,32}(?:-\d+)?\.(?:png|jpg|webp|gif)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static string GalleryPath(string id)
        {
            if (string.IsNullOrEmpty(id) || !GalleryFileName.IsMatch(id)) throw new ArgumentException("图片标识无效");
            var path = Path.Combine(AppPaths.Images, id);
            if (DesktopAgentDiscovery.HasLink(AppPaths.Images) || DesktopAgentDiscovery.HasLink(path)) throw new ArgumentException("图库不读取链接文件");
            return path;
        }

        private JArray GalleryItems(string sessionId = null, string runId = null)
        {
            lock (GalleryGate)
            {
                if (!Directory.Exists(AppPaths.Images) || DesktopAgentDiscovery.HasLink(AppPaths.Images)) return new JArray();
                Dictionary<string, JObject> legacy = null;
                var results = new JArray();
                foreach (var file in Directory.EnumerateFiles(AppPaths.Images))
                {
                    var name = Path.GetFileName(file);
                    if (!GalleryFileName.IsMatch(name) || DesktopAgentDiscovery.HasLink(file)) continue;
                    var sidecar = file + ".gallery.json";
                    var info = DesktopAgentDiscovery.HasLink(sidecar) ? null : JsonUtil.Read(sidecar, JValue.CreateNull()) as JObject;
                    if (info == null)
                    {
                        if (legacy == null) legacy = _eventStore.LegacyImageMetadata();
                        if (!legacy.TryGetValue(name, out info)) info = new JObject();
                        info["legacy"] = true;
                    }
                    if (sessionId != null && (string)info["sessionId"] != sessionId) continue;
                    if (runId != null && (string)info["runId"] != runId) continue;
                    info["id"] = name;
                    if (info["createdAt"] == null) info["createdAt"] = File.GetLastWriteTimeUtc(file).ToString("o");
                    results.Add(info);
                }
                return results;
            }
        }

        private JArray ListGallery(string sessionId, string runId)
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var provider in _providers.AllPublic().OfType<JObject>())
            {
                var id = (string)provider["id"];
                if (!string.IsNullOrWhiteSpace(id)) names[id] = (string)provider["name"];
            }
            var fields = new[] { "id", "sessionId", "runId", "createdAt", "prompt", "submittedPrompt",
                "revisedPrompt", "model", "requestedModel", "modelVersion", "size", "favorite", "legacy" };
            var result = new JArray();
            foreach (var saved in GalleryItems(sessionId, runId).OfType<JObject>())
            {
                var item = new JObject();
                foreach (var field in fields)
                    if (saved[field] != null) item[field] = saved[field].DeepClone();
                var providerId = (string)saved["providerId"] ?? "";
                var providerName = ((string)saved["providerName"] ?? "").Trim();
                if (!IsGalleryProviderName(providerName, providerId))
                    names.TryGetValue(providerId, out providerName);
                item["providerName"] = IsGalleryProviderName(providerName, providerId) ? providerName.Trim() : "未记录 API";
                result.Add(item);
            }
            return result;
        }

        private static bool IsGalleryProviderName(string name, string id)
        {
            return !string.IsNullOrWhiteSpace(name) && !string.Equals(name.Trim(), id, StringComparison.OrdinalIgnoreCase)
                && !Guid.TryParse(name, out _);
        }

        private static void ArchiveGalleryImage(byte[] bytes, string path, JObject metadata)
        {
            lock (GalleryGate)
            {
                // Publish the original only after its metadata is durable.
                var staging = path + ".pending";
                try
                {
                    File.WriteAllBytes(staging, bytes);
                    JsonUtil.WriteAtomic(path + ".gallery.json", metadata);
                    File.Move(staging, path);
                }
                finally { if (File.Exists(staging)) File.Delete(staging); }
            }
        }

        private static bool DeleteGalleryImage(string id)
        {
            lock (GalleryGate)
            {
                var path = GalleryPath(id);
                if (!File.Exists(path)) return false;
                File.Delete(path);
                if (!DesktopAgentDiscovery.HasLink(path + ".gallery.json")) File.Delete(path + ".gallery.json");
                return true;
            }
        }

        private async Task HandleGalleryItem(HttpListenerContext context, string method, string id)
        {
            var path = GalleryPath(id);
            if (!File.Exists(path)) { await NotFound(context.Response); return; }
            if (method == "DELETE")
            {
                await WriteJsonAsync(context.Response, new JObject { ["deleted"] = DeleteGalleryImage(id) });
                return;
            }
            if (method == "POST")
            {
                var body = JsonUtil.ObjectOrEmpty(await ReadBody(context.Request));
                lock (GalleryGate)
                {
                    if (!File.Exists(path)) throw new ArgumentException("图片已删除");
                    var item = GalleryItems().OfType<JObject>().FirstOrDefault(row => (string)row["id"] == id);
                    if (item == null || DesktopAgentDiscovery.HasLink(path + ".gallery.json")) throw new ArgumentException("图库记录不可用");
                    item["favorite"] = (bool?)body["favorite"] == true;
                    JsonUtil.WriteAtomic(path + ".gallery.json", item);
                }
                await Ok(context.Response);
                return;
            }
            if (method != "GET") { await NotFound(context.Response); return; }
            byte[] bytes;
            lock (GalleryGate)
            {
                if (!File.Exists(path)) { bytes = null; }
                else
                {
                    if (new FileInfo(path).Length > MaximumDownloadedImageBytes) throw new ArgumentException("图片超过读取上限");
                    bytes = File.ReadAllBytes(path);
                }
            }
            if (bytes == null) { await NotFound(context.Response); return; }
            var mime = ImageMimeType(ImageExtension(bytes));
            if (HttpQuery.Get(context.Request, "thumb") == "1")
            {
                try
                {
                    using (var input = new MemoryStream(bytes))
                    using (var image = Image.FromStream(input))
                    {
                        if ((long)image.Width * image.Height > 40000000) throw new ArgumentException("Image dimensions exceed thumbnail limit");
                        var scale = Math.Min(1.0, 320.0 / Math.Max(image.Width, image.Height));
                        using (var thumbnail = new Bitmap(image, Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale))))
                        using (var output = new MemoryStream())
                        {
                            thumbnail.Save(output, ImageFormat.Png);
                            bytes = output.ToArray();
                            mime = "image/png";
                        }
                    }
                }
                catch (ArgumentException) { } // Let the browser decode formats that GDI+ lacks.
            }
            if (HttpQuery.Get(context.Request, "download") == "1")
                context.Response.Headers["Content-Disposition"] = "attachment; filename*=UTF-8''" + Uri.EscapeDataString(id);
            await WriteBytesAsync(context.Response, bytes, mime);
        }
    }
}
