using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ClaudeCodeWorkbench
{
    // Optical-size tray mark: three clear open contours instead of a miniature illustration.
    internal static class BrandIcons
    {
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
        internal static Icon CreateTrayIcon()
        {
            var darkTaskbar = true;
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                if (key != null) darkTaskbar = Convert.ToInt32(key.GetValue("SystemUsesLightTheme", 0)) == 0;
            return CreateTrayIcon(darkTaskbar);
        }
        internal static Icon CreateTrayIcon(bool darkTaskbar)
        {
            using (var image = new Bitmap(32, 32))
            using (var graphics = Graphics.FromImage(image))
            using (var pen = new Pen(darkTaskbar ? Color.FromArgb(240,242,245) : Color.FromArgb(34,38,44), 2.4f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                graphics.Clear(Color.Transparent); graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.DrawArc(pen, 2.5f, 2.5f, 27, 27, -48, 326);
                graphics.DrawArc(pen, 7.5f, 7.5f, 17, 17, -36, 324);
                graphics.DrawArc(pen, 12.5f, 12.5f, 7, 7, -25, 300);
                var handle = image.GetHicon();
                try { using (var icon = Icon.FromHandle(handle)) return (Icon)icon.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }
    }
}
