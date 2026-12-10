using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    internal static class DesktopAsar
    {
        private const string DshEntry = "node_modules/@deepseek-ai/dsh/lib/bin.js";
        private static readonly object Gate = new object();
        private static JObject Header(Stream stream, out long dataOffset)
        {
            var bytes = new byte[16]; ReadExactly(stream, bytes, 16);
            var pickleSize = BitConverter.ToUInt32(bytes, 0); var headerSize = BitConverter.ToUInt32(bytes, 4); var jsonLength = BitConverter.ToInt32(bytes, 12);
            if (pickleSize != 4 || headerSize < 8 || headerSize > 16 * 1024 * 1024 || BitConverter.ToUInt32(bytes,8) != headerSize - 4 || jsonLength <= 0 || jsonLength > headerSize - 8 || 8L + headerSize > stream.Length) throw new InvalidDataException("ASAR 头无效或超过限制");
            var json = new byte[jsonLength]; ReadExactly(stream, json, json.Length); dataOffset = 8L + headerSize;
            return JObject.Parse(new UTF8Encoding(false, true).GetString(json));
        }

        internal static bool HasFile(string archive, string path)
        {
            try { using (var stream = File.OpenRead(archive)) { long offset; var node = Header(stream, out offset); foreach (var name in path.Split('/')) { node = node?["files"]?[name] as JObject; if(node == null || node["link"] != null)return false; } return node["size"] != null; } }
            catch (IOException) { return false; } catch (Newtonsoft.Json.JsonException) { return false; } catch (DecoderFallbackException) { return false; }
        }

        internal static string ExtractDsh(string archive)
        {
            lock(Gate) return ExtractDshLocked(archive);
        }
        internal static void ValidateSelectedEntry(string entry, string archive)
        {
            var root = Path.GetFullPath(Path.Combine(AppPaths.Data,"desktop-agent-cache")) + Path.DirectorySeparatorChar;
            if(!Path.GetFullPath(entry).StartsWith(root,StringComparison.OrdinalIgnoreCase)) return;
            if(string.IsNullOrWhiteSpace(archive) || !string.Equals(ExtractDsh(archive),Path.GetFullPath(entry),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("桌面核心缓存来源无法核验，请重新扫描并选择");
        }
        private static string ExtractDshLocked(string archive)
        {
            if (DesktopAgentDiscovery.HasLink(archive)) throw new InvalidOperationException("不读取链接中的安装包");
            using (var stream = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if(stream.Length > 1024L*1024*1024) throw new InvalidDataException("ASAR 包超过 1 GB 读取上限");
                string hash; using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); stream.Position = 0;
                long dataOffset; var header = Header(stream, out dataOffset);
                var entries = new List<Tuple<string, JObject>>(); Collect(header, "", entries);
                if (entries.Count > 50000) throw new InvalidDataException("ASAR 文件数超过限制");
                long total = 0;
                foreach (var entry in entries) { var size = (long?)entry.Item2["size"] ?? -1; long offset; if (size < 0 || size > 128L * 1024 * 1024 || ((bool?)entry.Item2["unpacked"] != true && (!long.TryParse((string)entry.Item2["offset"], out offset) || offset < 0 || offset > stream.Length - dataOffset - size))) throw new InvalidDataException("ASAR 偏移或大小无效"); total += size; if (total > 512L * 1024 * 1024) throw new InvalidDataException("运行时提取超过 512 MB"); }
                if (!entries.Any(entry => entry.Item1 == DshEntry)) throw new InvalidDataException("缺少官方 DSH CLI 入口");
                if (entries.Select(e => e.Item1).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Count) throw new InvalidDataException("ASAR 包含大小写冲突路径");
                var sourceHashes = new JObject();
                foreach (var entry in entries)
                {
                    if((bool?)entry.Item2["unpacked"] == true) {
                        var external = ExternalFile(archive, entry.Item1);
                        if (!File.Exists(external) || new FileInfo(external).Length != (long)entry.Item2["size"]) throw new InvalidDataException("ASAR 外置依赖缺失或大小不符：" + entry.Item1);
                        sourceHashes[entry.Item1] = FileHash(external);
                    } else {
                        stream.Position = dataOffset + long.Parse((string)entry.Item2["offset"]);
                        sourceHashes[entry.Item1] = HashRange(stream,(long)entry.Item2["size"]);
                    }
                    VerifyIntegrity(entry.Item2, (string)sourceHashes[entry.Item1]);
                }
                var source = new JObject { ["archiveSha256"] = hash, ["fileHashes"] = sourceHashes };
                using(var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(source.ToString(Newtonsoft.Json.Formatting.None)))).Replace("-", "").ToLowerInvariant();
                var cache = Path.GetFullPath(Path.Combine(AppPaths.Data, "desktop-agent-cache", hash));
                if (DesktopAgentDiscovery.HasLink(cache)) throw new InvalidOperationException("缓存路径含链接");
                if (Directory.Exists(cache)) { VerifyCache(cache, source); return Path.Combine(cache, DshEntry.Replace('/', Path.DirectorySeparatorChar)); }
                var finalCache = cache; cache = Path.Combine(Path.GetDirectoryName(cache), ".extract-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(cache);
                var files = new JObject();
                foreach (var entry in entries)
                {
                    var target = Path.GetFullPath(Path.Combine(cache, entry.Item1.Replace('/', Path.DirectorySeparatorChar)));
                    if (!target.StartsWith(cache + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || DesktopAgentDiscovery.HasLink(target)) throw new InvalidDataException("ASAR 路径越界");
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    if((bool?)entry.Item2["unpacked"] == true) File.Copy(ExternalFile(archive,entry.Item1),target,false);
                    else {
                        stream.Position = dataOffset + long.Parse((string)entry.Item2["offset"]);
                        using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { var remaining = (long)entry.Item2["size"]; var buffer = new byte[65536]; while (remaining > 0) { var read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining)); if (read == 0) throw new EndOfStreamException(); output.Write(buffer, 0, read); remaining -= read; } }
                    }
                    var actualHash = FileHash(target); VerifyIntegrity(entry.Item2,actualHash);
                    if(sourceHashes[entry.Item1] != null && actualHash != (string)sourceHashes[entry.Item1]) throw new InvalidDataException("提取时外置依赖发生变化");
                    files[entry.Item1] = new JObject { ["sha256"] = actualHash, ["size"] = (long)entry.Item2["size"] };
                }
                JsonUtil.WriteAtomic(Path.Combine(cache, "workbench-origin.json"), new JObject { ["source"] = source, ["files"] = files, ["executedDuringExtraction"] = false });
                VerifyCache(cache,source); Directory.Move(cache,finalCache);
                return Path.Combine(finalCache, DshEntry.Replace('/', Path.DirectorySeparatorChar));
            }
        }

        private static void Collect(JObject node, string prefix, List<Tuple<string, JObject>> entries, HashSet<string> paths = null)
        {
            if(paths == null)paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (prefix.Count(c => c == '/') > 80) throw new InvalidDataException("ASAR 嵌套过深");
            foreach (var property in (node["files"] as JObject ?? new JObject()).Properties())
            {
                var stem = property.Name.Split('.')[0].ToUpperInvariant();
                if (property.Name.Length == 0 || property.Name == "." || property.Name == ".." || property.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || property.Name.IndexOfAny(new[] {'/', '\\', ':', '\0'}) >= 0 || property.Name.EndsWith(".") || property.Name.EndsWith(" ") || new[]{"CON","NUL","PRN","AUX","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9","WORKBENCH-ORIGIN"}.Contains(stem)) throw new InvalidDataException("ASAR 包含不安全路径");
                var child = property.Value as JObject; if (child == null || child["link"] != null) throw new InvalidDataException("ASAR 链接不受支持");
                var path = prefix.Length == 0 ? property.Name : prefix + "/" + property.Name;
                if(!paths.Add(path) || paths.Count > 50000)throw new InvalidDataException("ASAR 路径冲突或条目过多");
                if(child["files"] != null && !(child["files"] is JObject))throw new InvalidDataException("ASAR 目录节点无效");
                if (child["files"] != null) Collect(child, path, entries,paths);
                else { entries.Add(Tuple.Create(path, child)); if (entries.Count > 50000) throw new InvalidDataException("ASAR 文件数超过限制"); }
            }
        }
        private static void ReadExactly(Stream source, byte[] buffer, int length) { int position = 0; while (position < length) { var read = source.Read(buffer, position, length - position); if (read == 0) throw new EndOfStreamException(); position += read; } }
        private static string FileHash(string file) { using(var input = File.OpenRead(file)) using(var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant(); }
        private static string HashRange(Stream stream,long count)
        {
            using(var sha = SHA256.Create()) { var buffer = new byte[65536]; while(count > 0) { var read=stream.Read(buffer,0,(int)Math.Min(buffer.Length,count));if(read == 0)throw new EndOfStreamException();sha.TransformBlock(buffer,0,read,null,0);count-=read; } sha.TransformFinalBlock(new byte[0],0,0);return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant(); }
        }
        private static string ExternalFile(string archive,string relative)
        {
            var root = Path.GetFullPath(archive + ".unpacked"); var file = Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
            if(!file.StartsWith(root + Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) || DesktopAgentDiscovery.HasLink(file)) throw new InvalidDataException("ASAR 外置依赖越界或链接");
            return file;
        }
        private static void VerifyIntegrity(JObject node,string hash)
        {
            var integrity = node["integrity"] as JObject;
            if(integrity != null && (!string.Equals((string)integrity["algorithm"],"SHA256",StringComparison.OrdinalIgnoreCase) || !string.Equals((string)integrity["hash"],hash,StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException("ASAR 完整性校验失败");
        }
        private static void VerifyCache(string cache,JObject source)
        {
            if(DesktopAgentDiscovery.HasLink(cache)) throw new InvalidDataException("缓存含链接");
            var origin = JObject.Parse(File.ReadAllText(Path.Combine(cache,"workbench-origin.json")));
            if(!JToken.DeepEquals(origin["source"],source)) throw new InvalidDataException("缓存来源清单已变化");
            var files = origin["files"] as JObject; if(files == null) throw new InvalidDataException("缓存缺少文件哈希清单");
            var expected = source["fileHashes"] as JObject;
            if(expected == null || files.Count != expected.Count) throw new InvalidDataException("缓存文件清单与源包不符");
            var actual = new List<string>(); Action<string> scan = null;
            scan = directory => { foreach(var path in Directory.GetFileSystemEntries(directory)) { if(DesktopAgentDiscovery.HasLink(path)) throw new InvalidDataException("缓存含链接"); if(Directory.Exists(path))scan(path);else actual.Add(path); } };
            scan(cache); if(actual.Count != files.Count + 1) throw new InvalidDataException("缓存文件集合已变化");
            foreach(var file in files.Properties())
            {
                var path = Path.GetFullPath(Path.Combine(cache,file.Name.Replace('/',Path.DirectorySeparatorChar)));
                if(expected[file.Name] == null || (string)expected[file.Name] != (string)file.Value["sha256"] || !path.StartsWith(cache + Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) || !File.Exists(path) || new FileInfo(path).Length != (long)file.Value["size"] || FileHash(path) != (string)file.Value["sha256"]) throw new InvalidDataException("缓存文件已变化："+file.Name);
            }
        }
    }
}
