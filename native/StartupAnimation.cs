using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClaudeCodeWorkbench
{
    // User-reference-derived original mark. No captured UI, vendor iconography or game controls.
    internal sealed class StartupAnimation : Control
    {
        private readonly Timer _timer;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly bool _dark, _chinese, _motion;
        private readonly Bitmap _logo;
        private string _stage = "connecting";
        internal int RenderedFrames { get; private set; }
        internal string Stage { get { return _stage; } }
        internal bool MotionEnabled { get { return _motion; } }
        [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint parameter, [MarshalAs(UnmanagedType.Bool)] out bool value, uint flags);

        public StartupAnimation(bool dark, bool chinese)
        {
            _dark = dark; _chinese = chinese;
            bool animation; _motion = !SystemParametersInfo(0x1042, 0, out animation, 0) || animation;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Fill; TabStop = false;
            BackColor = dark ? Color.FromArgb(20,20,22) : Color.White;
            AccessibleName = chinese ? "工作台正在启动" : "Workbench is starting";
            AccessibleRole = AccessibleRole.Animation; AccessibleDescription = StageText();
            using (var stream = typeof(StartupAnimation).Assembly.GetManifestResourceStream("static.assets.open-agent-logo.png"))
            {
                if (stream == null) throw new InvalidOperationException("The startup brand asset is missing.");
                using (var image = Image.FromStream(stream)) _logo = new Bitmap(image,new Size(320,320));
            }
            _timer = new Timer { Interval = _motion ? 33 : 1000 };
            _timer.Tick += delegate { var form = FindForm(); if (Visible && (form == null || form.WindowState != FormWindowState.Minimized)) Invalidate(); };
            _timer.Start();
        }

        internal void SetStage(string stage)
        {
            if (stage == "host-ready") _stage = "host-ready";
            else if (stage.StartsWith("webview", StringComparison.Ordinal)) _stage = "webview";
            else if (stage == "document-loaded" || stage == "shell-ready") _stage = "session";
            else if (stage == "connected") _stage = "ready";
            AccessibleDescription = StageText(); Invalidate();
        }

        private string StageText()
        {
            if (_stage == "host-ready") return _chinese ? "后台已就位，正在准备界面" : "Connected. Preparing your workspace";
            if (_stage == "webview") return _chinese ? "达不溜币正在铺开你的工作台" : "Preparing your workbench";
            if (_stage == "session") return _chinese ? "正在把上次的对话搬回桌面" : "Restoring your conversations";
            if (_stage == "ready") return _chinese ? "一切就绪，欢迎回来" : "Ready. Welcome back";
            return _chinese ? "达不溜币正在为工作台接通后台" : "Connecting to your local service";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); RenderedFrames++;
            var g = e.Graphics;g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var scale=Math.Max(.65f,Math.Min(DeviceDpi/96f,Math.Min(Width/520f,Height/380f)));
            g.TranslateTransform(Width/2f,Height/2f);g.ScaleTransform(scale,scale);
            var t=_motion?_clock.Elapsed.TotalSeconds:0;
            var size=164f+(float)Math.Sin(t*1.5)*(_motion?2f:0f);
            var saved=g.Save();g.TranslateTransform(0,-40);g.RotateTransform(_motion?(float)Math.Sin(t*.38)*5f:0);
            using(var attributes=new ImageAttributes())
            {
                var matrix=new ColorMatrix();
                if(_dark) { matrix.Matrix00=-.83f;matrix.Matrix11=-.83f;matrix.Matrix22=-.822f;matrix.Matrix40=.908f;matrix.Matrix41=.908f;matrix.Matrix42=.908f; }
                matrix.Matrix33=_motion?.95f+.05f*(float)Math.Sin(t*1.5):1f;
                attributes.SetColorMatrix(matrix);
                g.DrawImage(_logo,new Rectangle((int)(-size/2),(int)(-size/2),(int)size,(int)size),0,0,_logo.Width,_logo.Height,GraphicsUnit.Pixel,attributes);
            }
            g.Restore(saved);
            var ink=_dark?Color.FromArgb(245,245,246):Color.FromArgb(25,26,29);
            var muted=_dark?Color.FromArgb(173,176,182):Color.FromArgb(126,130,138);
            using(var wordmark=new Font("Segoe UI",12,FontStyle.Bold))Center(g,EditionInfo.IsOpenSource?"OPENAGENT":"WORKBENCH",wordmark,ink,62);
            using(var hint=new Font("Microsoft YaHei UI",9))Center(g,StageText(),hint,muted,101);
            if(_clock.Elapsed.TotalSeconds>=6)using(var hint=new Font("Microsoft YaHei UI",8))Center(g,(_chinese?"已等待 ":"Waiting ")+(int)_clock.Elapsed.TotalSeconds+(_chinese?" 秒":"s"),hint,muted,133);
        }

        private static void Center(Graphics g,string text,Font font,Color color,float y)
        { using(var brush=new SolidBrush(color))using(var format=new StringFormat{Alignment=StringAlignment.Center})g.DrawString(text,font,brush,new PointF(0,y),format); }
        protected override void Dispose(bool disposing){if(disposing){_timer.Stop();_timer.Dispose();_clock.Stop();_logo.Dispose();}base.Dispose(disposing);}
    }
}
