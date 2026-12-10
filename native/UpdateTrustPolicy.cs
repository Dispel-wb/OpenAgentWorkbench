using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Diagnostics;
using Newtonsoft.Json.Linq;

namespace ClaudeCodeWorkbench
{
    internal static class UpdateTrustPolicy
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileInfoData { public uint Size; public string Path; public IntPtr Handle; public IntPtr Subject; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct TrustData
        {
            public uint Size; public IntPtr Policy; public IntPtr Sip; public uint Ui; public uint Revocation;
            public uint Choice; public IntPtr File; public uint StateAction; public IntPtr State;
            public string Url; public uint Flags; public uint Context;
        }
        [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int WinVerifyTrust(IntPtr hwnd, [In] ref Guid action, ref TrustData data);

        internal static string VerifiedSigner(string path)
        {
            VerifyContent(path, IntPtr.Zero);
            using (var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path))) return cert.Thumbprint.ToUpperInvariant();
        }

        internal static void VerifyContent(string path, IntPtr handle)
        {
            var file = new FileInfoData { Size = (uint)Marshal.SizeOf(typeof(FileInfoData)), Path = path, Handle = handle };
            var pointer = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(FileInfoData)));
            Marshal.StructureToPtr(file, pointer, false);
            var data = new TrustData { Size = (uint)Marshal.SizeOf(typeof(TrustData)), Ui = 2, Revocation = 1, Choice = 1, File = pointer, StateAction = 1, Flags = 0x80 };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            try
            {
                if (WinVerifyTrust(new IntPtr(-1), ref action, ref data) != 0) throw new InvalidOperationException("更新包 Authenticode 内容签名或证书信任验证失败");
            }
            finally { data.StateAction = 2; WinVerifyTrust(new IntPtr(-1), ref action, ref data); Marshal.DestroyStructure(pointer, typeof(FileInfoData)); Marshal.FreeHGlobal(pointer); }
        }

        internal static void Validate(string staged, string target, string hash)
        {
            if (PackageIdentity.IsPackaged) throw new InvalidOperationException("Microsoft Store 版本必须通过商店更新");
            target = Path.GetFullPath(target); staged = Path.GetFullPath(staged);
            var root = Path.GetFullPath(Path.Combine(AppPaths.Data, "updates")) + Path.DirectorySeparatorChar;
            if (!staged.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(target) || !string.Equals(Path.GetFileName(target), EditionInfo.ExecutableName, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("更新目标或暂存位置无效");
            if (hash == null || hash.Length != 64 || hash.Any(ch => !Uri.IsHexDigit(ch)) || !string.Equals(NativeUpdater.Sha256(staged), hash, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("安装前 SHA-256 复核失败");
            var receipt = JsonUtil.Read(staged + ".receipt.json", new JObject()) as JObject ?? new JObject();
            if ((string)receipt["product"] != EditionInfo.ProductId || !string.Equals((string)receipt["target"], target, StringComparison.OrdinalIgnoreCase) || !string.Equals((string)receipt["sha256"], hash, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("缺少匹配产品、目标和摘要的更新收据");
            var signer = VerifiedSigner(staged);
            var config = JsonUtil.Read(Path.Combine(AppPaths.Data, "update-channel.json"), new JObject()) as JObject ?? new JObject();
            var pins = (config["trustedPublisherThumbprints"] as JArray ?? new JArray()).Select(x => ((string)x ?? "").Replace(" ", "").ToUpperInvariant()).ToArray();
            string currentSigner = null; try { currentSigner = VerifiedSigner(target); } catch { }
            if (!pins.Contains(signer) && !string.Equals(currentSigner, signer, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("更新发布者未固定且与当前受信任签名不一致；未签名开发版必须先配置发布者指纹");
            var incoming = FileVersionInfo.GetVersionInfo(staged); var current = FileVersionInfo.GetVersionInfo(target);
            Version nextVersion, currentVersion;
            if (incoming.ProductName != EditionInfo.ProductName || current.ProductName != EditionInfo.ProductName || !Version.TryParse(incoming.FileVersion, out nextVersion) || !Version.TryParse(current.FileVersion, out currentVersion) || nextVersion.CompareTo(currentVersion) <= 0) throw new InvalidOperationException("更新产品或版本不匹配，禁止降级及同版本替换");
            Version declaredVersion;
            if (!Version.TryParse((string)receipt["version"], out declaredVersion) || declaredVersion.Major != nextVersion.Major || declaredVersion.Minor != nextVersion.Minor || Math.Max(0, declaredVersion.Build) != Math.Max(0, nextVersion.Build) || Math.Max(0, declaredVersion.Revision) != Math.Max(0, nextVersion.Revision)) throw new InvalidOperationException("更新清单版本与 EXE 文件版本不一致");
        }
    }
}
