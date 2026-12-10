using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    // Explicit inventory only. A desktop GUI executable is never a worker entry.
    internal static class DesktopAgentDiscovery
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, JObject> LastScan = new Dictionary<string, JObject>();
        private static readonly string[][] Products = {
            new[]{"claude","Claude","claude.exe"}, new[]{"codex","Codex","codex.exe"},
            new[]{"dsh","DSH","node_modules/@deepseek-ai/dsh/lib/bin.js"},
            new[]{"gemini","Gemini","gemini.exe"}, new[]{"grok","Grok","grok.exe"},
            new[]{"opencode","OpenCode","opencode.exe"}, new[]{"qwen","Qwen","qwen.exe"},
            new[]{"kimi","Kimi","kimi.exe"},
            new[]{"trae","TRAE","traecli.exe"}, new[]{"doubao","Doubao",""}
        };

        internal static JObject Scan()
        {
            lock (Gate)
            {
                LastScan.Clear(); var items = new JArray();
                foreach (var product in Products)
                {
                    var roots = Roots(product[1]); bool found = false;
                    foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        if (!Directory.Exists(root) || HasLink(root)) continue;
                        found = true; var entry = ""; var archive = "";
                        if (product[2].Length > 0)
                        {
                            // A same-name EXE at the desktop install root is usually the GUI.
                            // Only nested CLI locations (or a versioned bin directory) qualify.
                            var allowRoot = product[0] == "dsh" || string.Equals(Path.GetFileName(Path.GetDirectoryName(root)),"bin",StringComparison.OrdinalIgnoreCase);
                            entry = FindBundledEntry(root,product[2],allowRoot);
                            if (entry.Length == 0 && product[0] == "dsh")
                            {
                                var candidate = Path.Combine(root, "resources", "app.asar");
                                if (File.Exists(candidate) && !HasLink(candidate) && DesktopAsar.HasFile(candidate, product[2])) archive = candidate;
                            }
                        }
                        var item = new JObject { ["id"] = Guid.NewGuid().ToString("N"), ["harness"] = product[0], ["name"] = product[1], ["path"] = root,
                            ["entry"] = entry, ["archive"] = archive, ["usable"] = entry.Length > 0 || archive.Length > 0,
                            ["status"] = entry.Length > 0 ? "检测到独立 CLI 核心；选择后按协议验证" : archive.Length > 0 ? "检测到 ASAR 内 DSH CLI；选择时复制到隔离缓存" : "检测到桌面包，未发现公开可调用核心；不会启动 GUI 冒充 Worker" };
                        LastScan[(string)item["id"]] = item; items.Add(item.DeepClone());
                    }
                    if (!found) items.Add(new JObject { ["id"] = product[0], ["name"] = product[1], ["harness"] = product[0], ["usable"] = false, ["path"] = "", ["status"] = "未发现桌面安装；无官方桌面包的产品可使用 CLI" });
                }
                return new JObject { ["items"] = items, ["automatic"] = false, ["credentialsRead"] = false };
            }
        }

        internal static JObject Select(string id)
        {
            lock (Gate)
            {
                JObject item; if (!LastScan.TryGetValue(id ?? "", out item) || !((bool?)item["usable"] ?? false)) throw new InvalidOperationException("请重新扫描并选择可用的包内核心");
                var harness = (string)item["harness"]; var entry = (string)item["entry"];
                if (!string.IsNullOrEmpty((string)item["archive"])) entry = DesktopAsar.ExtractDsh((string)item["archive"]);
                if (!File.Exists(entry) || HasLink(entry)) throw new InvalidOperationException("包内核心已变化，请重新扫描");
                var settings = JsonUtil.Read(AppPaths.SettingsFile, new JObject()) as JObject ?? new JObject();
                var key = harness == "dsh" ? "dshEntry" : harness == "claude" ? "claudeExecutable" : harness == "codex" ? "codexExecutable" : harness + "Executable";
                settings[key] = entry; settings["workerHarness"] = harness;
                if(harness == "dsh") settings["dshDesktopArchive"] = (string)item["archive"] ?? "";
                JsonUtil.WriteAtomic(AppPaths.SettingsFile, settings);
                return new JObject { ["settings"] = new JObject { [key] = entry, ["workerHarness"] = harness, ["dshDesktopArchive"] = settings["dshDesktopArchive"] }, ["message"] = "已选择包内 CLI；协议与版本仍须通过运行时探测" };
            }
        }
        internal static string FindBundledEntry(string root,string executable,bool allowRoot = false)
        {
            var relatives = new List<string> { "bin/" + executable, "resources/" + executable, "resources/cli/" + executable, "resources/app/" + executable };
            if(allowRoot) relatives.Insert(0,executable);
            foreach(var relative in relatives)
            {
                var candidate = Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
                if(File.Exists(candidate) && !HasLink(candidate)) return candidate;
            }
            return "";
        }

        private static IEnumerable<string> Roots(string name)
        {
            var roots = new List<string>();
            foreach (var parent in new[] {Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)})
            { if (parent.Length == 0) continue; roots.Add(Path.Combine(parent, name)); roots.Add(Path.Combine(parent, "Programs", name)); roots.Add(Path.Combine(parent, "OpenAI", name)); roots.Add(Path.Combine(parent, "Anthropic", name)); }
            if (name == "DSH") roots.Add(@"D:\DSH");
            roots.AddRange(PackageRoots(name));
            foreach (var hive in new[] {Registry.CurrentUser, Registry.LocalMachine})
            foreach (var registryPath in new[] {@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"})
            {
                try { using (var uninstall = hive.OpenSubKey(registryPath)) { if (uninstall == null) continue; foreach (var key in uninstall.GetSubKeyNames()) using (var app = uninstall.OpenSubKey(key)) { var display = Convert.ToString(app == null ? null : app.GetValue("DisplayName")); var location = Convert.ToString(app == null ? null : app.GetValue("InstallLocation")); if (display.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 && Path.IsPathRooted(location)) roots.Add(Path.GetFullPath(location)); } } } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } catch (IOException) { }
            }
            // Codex versioned bundled CLI layout.
            if (name == "Codex") { var parent = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenAI", "Codex", "bin"); if (Directory.Exists(parent) && !HasLink(parent)) try { roots.AddRange(Directory.GetDirectories(parent).Take(30)); } catch (IOException) { } }
            return roots;
        }

        private static IEnumerable<string> PackageRoots(string name)
        {
            var roots = new List<string>();
            // AppX/MSIX package repository metadata only; no package user-data or credentials.
            foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
            foreach(var path in new[]{@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages",@"Software\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore\Applications"})
            {
                try { using(var packages = hive.OpenSubKey(path,false)) { if(packages == null)continue;
                    foreach(var id in packages.GetSubKeyNames().Where(id => id.IndexOf(name,StringComparison.OrdinalIgnoreCase) >= 0).Take(100))
                    using(var package = packages.OpenSubKey(id,false)) {
                        var location = Convert.ToString(package?.GetValue("PackageRootFolder"));
                        if(Path.IsPathRooted(location)) { roots.Add(Path.GetFullPath(location)); roots.Add(Path.Combine(location,"app")); }
                    }
                } } catch(System.Security.SecurityException){} catch(UnauthorizedAccessException){} catch(IOException){} catch(ArgumentException){}
            }
            var windowsApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps");
            if(Directory.Exists(windowsApps) && !HasLink(windowsApps)) try {
                foreach(var location in Directory.EnumerateDirectories(windowsApps).Where(p => Path.GetFileName(p).IndexOf(name,StringComparison.OrdinalIgnoreCase) >= 0).Take(100)) { roots.Add(location); roots.Add(Path.Combine(location,"app")); }
            } catch(UnauthorizedAccessException){} catch(IOException){}
            return roots;
        }

        internal static bool HasLink(string path)
        {
            try { for (var current = Path.GetFullPath(path); !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current)) if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return true; return false; }
            catch { return true; }
        }
    }
}
