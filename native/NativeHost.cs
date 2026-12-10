using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ClaudeCodeWorkbench
{
    internal sealed class NativeHost : Form
    {
        public const string WindowTitle = EditionInfo.ProductName;
        private readonly ApiServer _server;
        private readonly bool _hostOnly;
        private readonly Timer _resizeTimer;
        private readonly Timer _connectionTimer;
        private readonly Timer _watchdogTimer;
        private readonly HttpClient _hostProbeClient;
        private readonly NotifyIcon _tray;
        private Icon _brandTrayIcon;
        private readonly ToolStripMenuItem _backendStateItem;
        private readonly ToolStripMenuItem _backendToggleItem;
        private readonly ToolStripMenuItem _startupItem;
        private WebView2 _browser;
        private string _pendingUrl;
        private bool _recreating;
        private bool _recoveryScheduled;
        private bool _connectionCheckRunning;
        private bool _hostUnavailable;
        private bool _allowExit;
        private string _exitOrigin = "none";
        private bool _trayHintShown;
        private int _recoveryCount;
        private int _hostProbeFailures;
        private DateTime _lastHostProbeUtc = DateTime.MinValue;
        private HostConnection _hostConnection;
        private readonly Newtonsoft.Json.Linq.JObject _startupTimings = new Newtonsoft.Json.Linq.JObject();
        private string _webView2Mode = "uninitialized";
        private string _webView2Version = "";
        private string _webView2RuntimeFolder = "";
        private Panel _recoveryPanel;
        private Label _recoveryTitle;
        private Label _recoveryMessage;
        private StartupAnimation _coldStartFrame;
        private Func<HostConnection> _startupConnector;
        private bool _startupConnecting;
        private const bool _legacySnapshotLoaded = false;

        public NativeHost(ApiServer server, bool hostOnly)
        {
            _server = server;
            _hostOnly = hostOnly;
            Text = hostOnly ? EditionInfo.ProductName + " · Agent Host" : WindowTitle;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(920, 620);
            Size = new Size(1240, 780);
            BackColor = Color.FromArgb(22, 21, 20);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = true;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            if (!_hostOnly) ShowColdStartFrame();

            _resizeTimer = new Timer { Interval = 90 };
            _connectionTimer = new Timer { Interval = 900 };
            _watchdogTimer = new Timer { Interval = 15000 };
            _hostProbeClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            _resizeTimer.Tick += delegate
            {
                _resizeTimer.Stop();
                if (WindowState != FormWindowState.Minimized && ClientSize.Width > 0 && ClientSize.Height > 0 && _browser != null && !_browser.IsDisposed) _browser.Bounds = ClientRectangle;
            };
            Resize += delegate
            {
                _resizeTimer.Stop();
                _resizeTimer.Start();
            };
            _connectionTimer.Tick += async delegate { await CheckHostConnectionAsync(); };
            if (!_hostOnly) _connectionTimer.Start();
            if (_server != null)
            {
                var menu = new ContextMenuStrip();
                var openItem = new ToolStripMenuItem("打开工作台");
                openItem.Font = new Font(openItem.Font, FontStyle.Bold);
                openItem.Click += delegate { ShowFromTray(); };
                _backendStateItem = new ToolStripMenuItem("后端：准备中") { Enabled = false };
                _backendToggleItem = new ToolStripMenuItem("停止后端");
                _backendToggleItem.Click += delegate { ToggleBackend(); };
                _startupItem = new ToolStripMenuItem("登录后自动启动后台");
                RefreshStartupItem();
                _startupItem.Click += delegate { ToggleStartup(); };
                var exitItem = new ToolStripMenuItem("完全退出");
                exitItem.Click += delegate { ExitApplication(); };
                menu.Items.Add(openItem);
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(_backendStateItem);
                menu.Items.Add(_backendToggleItem);
                menu.Items.Add(_startupItem);
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(exitItem);
                if (EditionInfo.IsOpenSource) { _brandTrayIcon = BrandIcons.CreateTrayIcon(); Microsoft.Win32.SystemEvents.UserPreferenceChanged += TrayThemeChanged; }
                // An isolated test Host must not expose an identical production tray icon.
                var isolatedTestHost = _hostOnly && string.Equals(Environment.GetEnvironmentVariable("CLAUDE_GUI_TEST_MODE"), "1", StringComparison.Ordinal);
                _tray = new NotifyIcon { Icon = _brandTrayIcon ?? Icon, Text = WindowTitle, Visible = !isolatedTestHost, ContextMenuStrip = menu };
                _tray.DoubleClick += delegate { ShowFromTray(); };
                _server.StateChanged += UpdateBackendState;
                _watchdogTimer.Tick += delegate { NativeHostWatchdog.EnsureRunning(); };
                _watchdogTimer.Start();
            }
            else
            {
                _backendStateItem = null;
                _backendToggleItem = null;
                _startupItem = null;
                _tray = null;
            }
            FormClosing += OnFormClosing;
            if (_hostOnly)
            {
                ShowInTaskbar = false;
                WindowState = FormWindowState.Minimized;
                Opacity = 0;
                Shown += delegate { Hide(); };
            }
            else Shown += async delegate
            {
                BeginInvoke(new Action(ShowFromTray));
                await StartUiAsync();
            };
        }

        internal void SetStartupConnector(Func<HostConnection> connector) { _startupConnector = connector; }

        private async Task StartUiAsync()
        {
            if (_startupConnecting || IsDisposed) return;
            _startupConnecting = true;
            try
            {
                if (_hostConnection == null && _startupConnector != null)
                {
                    WriteUiConnectionState("connecting", null);
                    var connection = await Task.Run(_startupConnector);
                    if (IsDisposed) return;
                    SetHostConnection(connection); Navigate(connection.Url);
                }
                if (!await CreateBrowserAsync()) ScheduleBrowserRecovery("WebView2 初始化失败，正在自动重试。");
            }
            catch (Exception error)
            {
                if (!IsDisposed) { CrashLog.Handled("StartupConnect", error); WriteUiConnectionState("startup-failed", null); ShowRecoveryPanel("工作台启动暂未完成", error.Message, true); }
            }
            finally { _startupConnecting = false; }
        }

        public void Navigate(string url)
        {
            _pendingUrl = url;
            if (_browser != null && _browser.CoreWebView2 != null) _browser.CoreWebView2.Navigate(url);
        }

        public void SetHostConnection(HostConnection connection)
        {
            _hostConnection = connection;
            if (connection != null) { _pendingUrl = connection.Url; if (!_hostOnly) WriteUiConnectionState("host-ready", connection); }
        }

        private DialogResult ShowForegroundDialog(CommonDialog dialog)
        {
            var restoreTopMost = TopMost;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            if (!Visible) Show();
            Activate();
            BringToFront();
            try
            {
                TopMost = true;
                Activate();
                return dialog.ShowDialog(this);
            }
            finally
            {
                TopMost = restoreTopMost;
                Activate();
            }
        }

        public Task<string[]> SelectFilesAsync()
        {
            var source = new TaskCompletionSource<string[]>();
            BeginInvoke((Action)delegate
            {
                try
                {
                    using (var dialog = new OpenFileDialog
                    {
                        Multiselect = true,
                        CheckFileExists = true,
                        Title = "选择要交给 Claude Code 的文件",
                        Filter = "所有文件 (*.*)|*.*"
                    })
                    {
                        source.SetResult(ShowForegroundDialog(dialog) == DialogResult.OK ? dialog.FileNames : new string[0]);
                    }
                }
                catch (Exception error) { source.SetException(error); }
            });
            return source.Task;
        }

        public Task<string> SelectClaudeExecutableAsync()
        {
            var source = new TaskCompletionSource<string>();
            BeginInvoke((Action)delegate
            {
                try
                {
                    using (var dialog = new OpenFileDialog
                    {
                        Multiselect = false,
                        CheckFileExists = true,
                        Title = "选择 Claude Code 可执行文件",
                        Filter = "Claude Code (claude.exe)|claude.exe|Windows 可执行文件 (*.exe)|*.exe"
                    })
                    {
                        source.SetResult(ShowForegroundDialog(dialog) == DialogResult.OK ? dialog.FileName : "");
                    }
                }
                catch (Exception error) { source.SetException(error); }
            });
            return source.Task;
        }

        public Task<string> SelectSkinPackageAsync()
        {
            var source = new TaskCompletionSource<string>();
            BeginInvoke((Action)delegate
            {
                try
                {
                    using (var dialog = new OpenFileDialog
                    {
                        Multiselect = false,
                        CheckFileExists = true,
                        Title = "导入 Agent 皮肤 ZIP 包",
                        Filter = "皮肤包 (*.zip)|*.zip"
                    })
                    {
                        source.SetResult(ShowForegroundDialog(dialog) == DialogResult.OK ? dialog.FileName : "");
                    }
                }
                catch (Exception error) { source.SetException(error); }
            });
            return source.Task;
        }

        public Task<string> SelectExtensionPackageAsync()
        {
            var source = new TaskCompletionSource<string>();
            BeginInvoke((Action)delegate
            {
                try
                {
                    using (var dialog = new OpenFileDialog
                    {
                        Multiselect = false,
                        CheckFileExists = true,
                        Title = "导入签名 Skill / Subagent ZIP 包",
                        Filter = "扩展包 (*.zip)|*.zip"
                    })
                    {
                        source.SetResult(ShowForegroundDialog(dialog) == DialogResult.OK ? dialog.FileName : "");
                    }
                }
                catch (Exception error) { source.SetException(error); }
            });
            return source.Task;
        }

        private static readonly Lazy<Newtonsoft.Json.Linq.JObject> NativeLocalePacks = new Lazy<Newtonsoft.Json.Linq.JObject>(() =>
        {
            using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("static.modules.locale-packs.js"))
            {
                if (stream == null) return new Newtonsoft.Json.Linq.JObject();
                using (var reader = new StreamReader(stream)) { var script = reader.ReadToEnd(); return Newtonsoft.Json.Linq.JObject.Parse(script.Substring(script.IndexOf('=') + 1).Trim().TrimEnd(';')); }
            }
        });
        private static string NativeUiText(string text)
        {
            try { var language = (string)JsonUtil.Read(AppPaths.SettingsFile, new Newtonsoft.Json.Linq.JObject())["language"] ?? "zh-CN"; if (language == "zh-CN") return text; return (string)NativeLocalePacks.Value[language]?[text] ?? text; }
            catch { return text; }
        }

        public Task<string> SelectTransferZipAsync(bool save)
        {
            var source = new TaskCompletionSource<string>();
            BeginInvoke((Action)delegate
            {
                try
                {
                    if (save) using (var dialog = new SaveFileDialog { Title = NativeUiText("转出工作台数据包"), Filter = NativeUiText("工作台迁移包") + " (*.zip)|*.zip", DefaultExt = "zip", AddExtension = true, FileName = "OpenAgent-transfer-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip", OverwritePrompt = true })
                        source.SetResult(ShowForegroundDialog(dialog) == DialogResult.OK ? dialog.FileName : "");
                    else using (var dialog = new OpenFileDialog { Title = NativeUiText("转入工作台数据包"), Filter = NativeUiText("工作台迁移包") + " (*.zip)|*.zip", CheckFileExists = true, Multiselect = false })
                        source.SetResult(ShowForegroundDialog(dialog) == DialogResult.OK ? dialog.FileName : "");
                }
                catch (Exception error) { source.SetException(error); }
            });
            return source.Task;
        }

        public Task<string> SelectFolderAsync(string description = "选择工作区文件夹")
        {
            var source = new TaskCompletionSource<string>();
            BeginInvoke((Action)delegate
            {
                try
                {
                    using (var dialog = new FolderBrowserDialog
                    {
                        Description = NativeUiText(description),
                        ShowNewFolderButton = true,
                        SelectedPath = Directory.Exists(AppPaths.Workspace) ? AppPaths.Workspace : ""
                    })
                    {
                        source.SetResult(ShowForegroundDialog(dialog) == DialogResult.OK ? dialog.SelectedPath : "");
                    }
                }
                catch (Exception error) { source.SetException(error); }
            });
            return source.Task;
        }

        public void ShowNotification(string title, string message)
        {
            if (InvokeRequired) { BeginInvoke((Action<string, string>)ShowNotification, title, message); return; }
            if (_tray == null) return;
            _tray.ShowBalloonTip(3500, string.IsNullOrWhiteSpace(title) ? "Claude Code 工作台" : title,
                string.IsNullOrWhiteSpace(message) ? "任务状态已更新" : message, ToolTipIcon.Info);
        }

        public void ShowBackgroundNotification(string title, string message)
        {
            if (UiProcessAlive()) return;
            ShowNotification(title, message);
        }

        public void BeginUpdateExit(int delayMilliseconds)
        {
            if (InvokeRequired) { BeginInvoke((Action<int>)BeginUpdateExit, delayMilliseconds); return; }
            var timer = new Timer { Interval = Math.Max(200, Math.Min(5000, delayMilliseconds)) };
            timer.Tick += delegate
            {
                timer.Stop();
                timer.Dispose();
                _allowExit = true;
                _exitOrigin = "update-apply";
                CrashLog.Info("ExitRequested origin=" + _exitOrigin);
                TerminateDetachedUi();
                if (_tray != null) _tray.Visible = false;
                if (_server != null) _server.Stop(false);
                Close();
            };
            timer.Start();
        }

        private static bool UiProcessAlive()
        {
            try
            {
                var statePath = Path.Combine(AppPaths.Data, "ui-connection-state.json");
                var state = JsonUtil.Read(statePath, new Newtonsoft.Json.Linq.JObject()) as Newtonsoft.Json.Linq.JObject;
                var pid = (int?)state?["uiPid"] ?? 0;
                if (pid <= 0 || pid == Process.GetCurrentProcess().Id) return false;
                using (var process = Process.GetProcessById(pid))
                    return DurableProcessIdentity.Matches(process, (string)state?["uiExecutablePath"],
                        (long?)state?["uiStartedAtUtcTicks"], (string)state?["uiStartedAtUtc"], statePath);
            }
            catch { return false; }
        }

        public Task<string> SaveTextAsync(string suggestedName, string text)
        {
            var source = new TaskCompletionSource<string>();
            BeginInvoke((Action)delegate
            {
                try
                {
                    using (var dialog = new SaveFileDialog
                    {
                        AddExtension = true,
                        DefaultExt = "txt",
                        FileName = string.IsNullOrWhiteSpace(suggestedName) ? "Claude-Code-对话.txt" : suggestedName,
                        Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                        OverwritePrompt = true,
                        Title = "导出对话为 TXT"
                    })
                    {
                        if (ShowForegroundDialog(dialog) != DialogResult.OK) { source.SetResult(""); return; }
                        File.WriteAllText(dialog.FileName, text ?? "", new System.Text.UTF8Encoding(true));
                        source.SetResult(dialog.FileName);
                    }
                }
                catch (Exception error) { source.SetException(error); }
            });
            return source.Task;
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            CrashLog.Info("FormClosing reason=" + e.CloseReason + " allowExit=" + _allowExit + " origin=" + _exitOrigin + " hostOnly=" + _hostOnly);
            if (_allowExit || e.CloseReason == CloseReason.WindowsShutDown) return;
            e.Cancel = true;
            Hide();
            if (_server != null && _tray != null && !_trayHintShown)
            {
                _trayHintShown = true;
                _tray.ShowBalloonTip(2200, "Claude Code 仍在运行", "窗口已隐藏到托盘，当前任务和后端不会停止。", ToolTipIcon.Info);
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == NativeMethods.RestoreWorkbenchMessage && !_hostOnly)
            {
                ShowFromTray();
                message.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref message);
        }

        private void ShowFromTray()
        {
            if (_hostOnly) { Program.LaunchUi(); return; }
            if (InvokeRequired) { BeginInvoke(new Action(ShowFromTray)); return; }
            Opacity = 1;
            ShowInTaskbar = true;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            if (!Screen.AllScreens.Any(screen => Rectangle.Intersect(screen.WorkingArea, Bounds).Width >= 80 && Rectangle.Intersect(screen.WorkingArea, Bounds).Height >= 80))
            {
                var area = Screen.PrimaryScreen.WorkingArea;
                Size = new Size(Math.Min(1240, area.Width), Math.Min(780, area.Height));
                Location = new Point(area.Left + Math.Max(0, (area.Width - Width) / 2), area.Top + Math.Max(0, (area.Height - Height) / 2));
            }
            Show();
            Activate();
            BringToFront();
            NativeMethods.ActivateWorkbench(Handle);
        }

        private void ToggleBackend()
        {
            if (_server == null) return;
            if (_server.IsRunning)
            {
                if (_server.HasActiveJobs && MessageBox.Show(this,
                    "当前还有任务正在运行。停止后端会同时停止这些任务，确定继续吗？",
                    "停止后端", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                _server.Stop(true);
            }
            else
            {
                try
                {
                    _server.Start();
                    Navigate(_server.BaseUrl);
                }
                catch (Exception error)
                {
                    CrashLog.Handled("RestartBackend", error);
                    MessageBox.Show(this, "后端启动失败：\n" + error.Message, "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void ToggleStartup()
        {
            if (_startupItem == null) return;
            try
            {
                NativeStartupRegistration.SetEnabled(!_startupItem.Checked);
                RefreshStartupItem();
                _tray.ShowBalloonTip(1800, "后台启动设置", _startupItem.Checked ? "下次登录 Windows 后只启动 Agent Host 和托盘，不自动打开窗口。" : "已关闭登录后自动启动。", ToolTipIcon.Info);
            }
            catch (Exception error)
            {
                RefreshStartupItem();
                _tray.ShowBalloonTip(2200, "无法修改启动设置", SecretRedactor.Redact(error.Message), ToolTipIcon.Error);
            }
        }

        private void RefreshStartupItem()
        {
            if (_startupItem == null) return;
            try
            {
                var status = NativeStartupRegistration.Status();
                _startupItem.Checked = (bool?)status["enabled"] == true;
                _startupItem.Text = _startupItem.Checked ? "✓ 登录后自动启动后台" : "登录后自动启动后台";
            }
            catch { _startupItem.Checked = false; }
        }

        private void UpdateBackendState(bool running)
        {
            if (_server == null || _backendStateItem == null || _backendToggleItem == null) return;
            if (InvokeRequired) { BeginInvoke((Action<bool>)UpdateBackendState, running); return; }
            _backendStateItem.Text = running ? (_server.HasActiveJobs ? "后端：运行中 · 有活动任务" : "后端：运行中") : "后端：已停止";
            _backendToggleItem.Text = running ? "停止后端" : "启动后端";
        }

        private void ExitApplication()
        {
            if (_server == null) { Close(); return; }
            if (_server.HasActiveJobs && MessageBox.Show(this,
                "当前还有任务正在运行。完全退出会停止这些任务，确定退出吗？",
                "完全退出", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            _allowExit = true;
            _exitOrigin = "tray-menu";
            CrashLog.Info("ExitRequested origin=" + _exitOrigin);
            TerminateDetachedUi();
            if (_tray != null) _tray.Visible = false;
            _server.Stop(true);
            Close();
        }

        private static void TerminateDetachedUi()
        {
            try
            {
                var statePath = Path.Combine(AppPaths.Data, "ui-connection-state.json");
                var state = JsonUtil.Read(statePath, new Newtonsoft.Json.Linq.JObject()) as Newtonsoft.Json.Linq.JObject;
                var pid = (int?)state?["uiPid"] ?? 0;
                if (pid <= 0 || pid == Process.GetCurrentProcess().Id) return;
                using (var process = Process.GetProcessById(pid))
                {
                    if (DurableProcessIdentity.Matches(process, (string)state?["uiExecutablePath"],
                        (long?)state?["uiStartedAtUtcTicks"], (string)state?["uiStartedAtUtc"], statePath)) process.Kill();
                }
            }
            catch { }
        }

        private async Task CheckHostConnectionAsync()
        {
            if (_hostOnly || _connectionCheckRunning || _startupConnecting || (_startupConnector != null && _hostConnection == null) || IsDisposed) return;
            _connectionCheckRunning = true;
            try
            {
                HostConnection current; Newtonsoft.Json.Linq.JObject incompatible;
                if (!Program.TryReadHostConnection(out current, out incompatible) || current == null)
                {
                    _hostProbeFailures++;
                    if (_hostProbeFailures >= 3)
                    {
                        _hostUnavailable = true;
                        WriteUiConnectionState("reconnecting", null);
                        ShowRecoveryPanel("Agent Host 暂时不可用", "窗口仍在运行，正在等待本地 Host 恢复；后台任务状态不会在这里被判定为失败。", false);
                    }
                    return;
                }

                var changed = _hostConnection == null || current.Pid != _hostConnection.Pid ||
                    !string.Equals(current.Url, _hostConnection.Url, StringComparison.OrdinalIgnoreCase);
                if (changed)
                {
                    var reconnect = _hostConnection != null || _hostUnavailable;
                    SetHostConnection(current);
                    _hostProbeFailures = 0;
                    _hostUnavailable = false;
                    ShowRecoveryPanel("正在连接 Agent Host", "已找到本地 Host，正在恢复工作台和活动任务。", false);
                    if (reconnect) NativeMetrics.RecordUiReconnect();
                    Navigate(current.Url);
                    return;
                }

                if ((DateTime.UtcNow - _lastHostProbeUtc).TotalMilliseconds < 2400) return;
                _lastHostProbeUtc = DateTime.UtcNow;
                if (await ProbeHostAsync(current))
                {
                    _hostProbeFailures = 0;
                    if (_hostUnavailable)
                    {
                        _hostUnavailable = false;
                        NativeMetrics.RecordUiReconnect();
                        ShowRecoveryPanel("正在恢复工作台", "Agent Host 已重新响应，正在同步活动任务。", false);
                        Navigate(current.Url);
                    }
                }
                else
                {
                    _hostProbeFailures++;
                    if (_hostProbeFailures >= 3)
                    {
                        _hostUnavailable = true;
                        WriteUiConnectionState("reconnecting", current);
                        ShowRecoveryPanel("Agent Host 连接中断", "窗口和后台任务相互独立。工作台会持续重连，不会把暂时断连写成任务失败。", false);
                    }
                }
            }
            catch (Exception error) { CrashLog.Handled("HostConnectionCheck", error); }
            finally { _connectionCheckRunning = false; }
        }

        private async Task<bool> ProbeHostAsync(HostConnection connection)
        {
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Get, connection.Url + "api/ping"))
                {
                    request.Headers.TryAddWithoutValidation("X-Desktop-Secret", connection.Secret);
                    request.Headers.TryAddWithoutValidation("X-Workbench-Protocol", connection.ProtocolVersion.ToString());
                    using (var response = await _hostProbeClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
                        return response.IsSuccessStatusCode;
                }
            }
            catch { return false; }
        }

        private void WriteUiConnectionState(string state, HostConnection connection)
        {
            if (_coldStartFrame != null) _coldStartFrame.SetStage(state);
            try
            {
                string uiExecutablePath;
                string uiStartedAtUtc;
                long uiStartedAtUtcTicks;
                using (var current = Process.GetCurrentProcess())
                {
                    uiExecutablePath = DurableProcessIdentity.ExecutablePath(current);
                    uiStartedAtUtc = DurableProcessIdentity.StartedAtUtc(current);
                    uiStartedAtUtcTicks = DurableProcessIdentity.StartedAtUtcTicks(current);
                }
                var elapsedMs = Math.Max(0L, (DateTime.UtcNow.Ticks - uiStartedAtUtcTicks) / TimeSpan.TicksPerMillisecond);
                if (_startupTimings[state] == null) _startupTimings[state] = elapsedMs;
                JsonUtil.WriteAtomic(Path.Combine(AppPaths.Data, "ui-connection-state.json"), new Newtonsoft.Json.Linq.JObject
                {
                    ["state"] = state, ["uiPid"] = Process.GetCurrentProcess().Id,
                    ["uiElapsedMs"] = elapsedMs, ["startupTimingsMs"] = _startupTimings.DeepClone(),
                    ["uiExecutablePath"] = uiExecutablePath,
                    ["uiStartedAtUtc"] = uiStartedAtUtc,
                    ["uiStartedAtUtcTicks"] = uiStartedAtUtcTicks,
                    ["hostPid"] = connection == null ? 0 : connection.Pid,
                    ["url"] = connection == null ? (_hostConnection == null ? "" : _hostConnection.Url) : connection.Url,
                    ["protocolVersion"] = connection == null ? ApiServer.ProtocolVersion : connection.ProtocolVersion,
                    ["webView2Mode"] = _webView2Mode,
                    ["webView2Version"] = _webView2Version,
                    ["webView2RuntimeFolder"] = _webView2RuntimeFolder,
                    ["startupSnapshotLoaded"] = _legacySnapshotLoaded,
                    ["startupPresentation"] = "native-logo-animation",
                    ["windowsFamily"] = WebViewRuntimeInfo.WindowsFamily(),
                    ["windowsBuild"] = WebViewRuntimeInfo.WindowsBuild(),
                    ["updatedAt"] = ProviderStore.NowIso()
                });
            }
            catch { }
        }

        private async Task<bool> CreateBrowserAsync()
        {
            if (_recreating || IsDisposed) return false;
            _recreating = true;
            WebView2 next = null;
            try
            {
                if (!_hostOnly) WriteUiConnectionState("webview-start", _hostConnection);
                var old = _browser;
                next = new WebView2
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.FromArgb(22, 21, 20),
                    DefaultBackgroundColor = Color.FromArgb(22, 21, 20),
                    Visible = false
                };
                Controls.Add(next);

                var profile = Path.Combine(AppPaths.Data, "native-webview-profile");
                Directory.CreateDirectory(profile);
                var options = new CoreWebView2EnvironmentOptions(
                    "--disable-features=CalculateNativeWinOcclusion,msEdgeSidebarV2 " +
                    "--disable-backgrounding-occluded-windows --disable-renderer-backgrounding " +
                    "--disable-gpu-compositing --no-first-run");
                var runtimeFolder = WebViewRuntimeInfo.ResolveConfiguredFolder();
                _webView2Mode = WebViewRuntimeInfo.RuntimeMode(runtimeFolder);
                _webView2RuntimeFolder = runtimeFolder ?? "";
                var environment = await CoreWebView2Environment.CreateAsync(runtimeFolder, profile, options);
                _webView2Version = environment.BrowserVersionString ?? "";
                if (!_hostOnly) WriteUiConnectionState("webview-environment", _hostConnection);
                await next.EnsureCoreWebView2Async(environment);
                if (!_hostOnly) WriteUiConnectionState("webview-ready", _hostConnection);

                if (_hostConnection != null)
                {
                    next.CoreWebView2.AddWebResourceRequestedFilter(_hostConnection.Url + "api/*", CoreWebView2WebResourceContext.All);
                    next.CoreWebView2.WebResourceRequested += delegate(object sender, CoreWebView2WebResourceRequestedEventArgs e)
                    {
                        var connection = _hostConnection;
                        if (connection == null || !e.Request.Uri.StartsWith(connection.Url + "api/", StringComparison.OrdinalIgnoreCase)) return;
                        var origin = RequestHeader(e.Request.Headers, "Origin");
                        var referer = RequestHeader(e.Request.Headers, "Referer");
                        var secFetchSite = RequestHeader(e.Request.Headers, "Sec-Fetch-Site");
                        if (!WebViewApiRequestPolicy.IsTrusted(connection.Url, origin, referer, secFetchSite))
                        {
                            e.Request.Headers.RemoveHeader("X-Desktop-Secret");
                            e.Request.Headers.RemoveHeader("X-Workbench-Protocol");
                            return;
                        }
                        e.Request.Headers.SetHeader("X-Desktop-Secret", connection.Secret);
                        e.Request.Headers.SetHeader("X-Workbench-Protocol", connection.ProtocolVersion.ToString());
                    };
                }

                var settings = next.CoreWebView2.Settings;
                settings.AreDefaultContextMenusEnabled = false;
                settings.AreDevToolsEnabled = false;
                settings.AreBrowserAcceleratorKeysEnabled = false;
                settings.IsZoomControlEnabled = false;
                settings.IsStatusBarEnabled = false;
                settings.IsBuiltInErrorPageEnabled = false;
                settings.IsGeneralAutofillEnabled = false;
                settings.IsPasswordAutosaveEnabled = false;

                next.CoreWebView2.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e)
                {
                    e.Handled = true;
                    ChromeLauncher.Open(e.Uri);
                };
                next.CoreWebView2.NavigationCompleted += async delegate(object sender, CoreWebView2NavigationCompletedEventArgs e)
                {
                    if (!ReferenceEquals(_browser, next) || next.IsDisposed) return;
                    if (e.IsSuccess)
                    {
                        _recoveryCount = 0;
                        _hostProbeFailures = 0;
                        _hostUnavailable = false;
                        if (!_hostOnly) WriteUiConnectionState("document-loaded", _hostConnection);
                        if (!await WaitForInterfaceReadyAsync(next))
                        {
                            ScheduleBrowserRecovery("工作台连接 Host 超时，正在自动恢复。");
                            return;
                        }
                        next.Visible = true;
                        next.BringToFront();
                        HideColdStartFrame();
                        HideRecoveryPanel();
                        if (_startupTimings["shell-visible"] == null) WriteUiConnectionState("shell-visible", _hostConnection);
                        if (!_hostOnly && _hostConnection != null)
                            WriteUiConnectionState("connected", _hostConnection);
                        next.BringToFront();
                        await ValidateBrowserContentAsync(next);
                    }
                    else
                    {
                        var error = new InvalidOperationException(e.WebErrorStatus.ToString());
                        CrashLog.Handled("Navigation", error);
                        ScheduleBrowserRecovery("页面导航失败：" + e.WebErrorStatus);
                    }
                };
                next.CoreWebView2.ProcessFailed += delegate(object sender, CoreWebView2ProcessFailedEventArgs e)
                {
                    if (!ReferenceEquals(_browser, next)) return;
                    CrashLog.Handled("Renderer", new InvalidOperationException(e.ProcessFailedKind.ToString()));
                    BeginInvoke((Action)(delegate { ScheduleBrowserRecovery("界面渲染进程异常：" + e.ProcessFailedKind); }));
                };

                _browser = next;
                if (_coldStartFrame != null) _coldStartFrame.BringToFront();
                if (_recoveryPanel != null) _recoveryPanel.BringToFront();
                if (!string.IsNullOrWhiteSpace(_pendingUrl)) next.CoreWebView2.Navigate(_pendingUrl);
                if (old != null)
                {
                    Controls.Remove(old);
                    old.Dispose();
                }
                return true;
            }
            catch (Exception error)
            {
                CrashLog.Handled("WebView2", error);
                if (next != null && !ReferenceEquals(_browser, next))
                {
                    Controls.Remove(next);
                    next.Dispose();
                }
                ShowRecoveryPanel("界面渲染正在恢复", error.Message, true);
                return false;
            }
            finally { _recreating = false; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.ApplyDarkTitleBar(Handle);
        }

        private async Task ValidateBrowserContentAsync(WebView2 browser)
        {
            try
            {
                await Task.Delay(650);
                if (IsDisposed || browser.IsDisposed || !ReferenceEquals(_browser, browser)) return;
                var result = await browser.CoreWebView2.ExecuteScriptAsync(
                    "Boolean(document.body && document.body.getBoundingClientRect().width > 400 && document.body.innerText.trim().length > 20)");
                if (!string.Equals(result, "true", StringComparison.OrdinalIgnoreCase))
                    ScheduleBrowserRecovery("检测到空白界面，正在重新建立渲染环境。");
            }
            catch (Exception error)
            {
                CrashLog.Handled("RendererWatchdog", error);
                ScheduleBrowserRecovery("界面完整性检查失败，正在自动恢复。");
            }
        }

        private async Task<bool> WaitForInterfaceReadyAsync(WebView2 browser)
        {
            for (var attempt = 0; attempt < 300; attempt++)
            {
                if (IsDisposed || browser == null || browser.IsDisposed || !ReferenceEquals(_browser, browser)) return false;
                try
                {
                    var ready = await browser.CoreWebView2.ExecuteScriptAsync(
                        "document.documentElement.dataset.interfaceReady === 'true' ? 2 : document.documentElement.dataset.bootReady === 'true' ? 1 : 0");
                    if (ready == "1") { browser.Visible = true; browser.BringToFront(); if (_coldStartFrame != null) _coldStartFrame.BringToFront(); HideRecoveryPanel(); if (_startupTimings["shell-ready"] == null) WriteUiConnectionState("shell-ready", _hostConnection); }
                    if (ready == "2") return true;
                }
                catch { }
                await Task.Delay(100);
            }
            return false;
        }

        private void ShowColdStartFrame()
        {
            // A captured last frame can contain conversation text, paths or tokens.
            // Render the owned logo animation; never restore a captured user interface.
            try
            {
                var path = Path.Combine(AppPaths.Data, "ui-startup-snapshot.png");
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".new")) File.Delete(path + ".new");
            }
            catch (Exception error) { CrashLog.Handled("StartupSnapshotLoad", error); }
            var settings = JsonUtil.Read(AppPaths.SettingsFile, new Newtonsoft.Json.Linq.JObject()) as Newtonsoft.Json.Linq.JObject ?? new Newtonsoft.Json.Linq.JObject();
            var dark = (string)settings["theme"] == "dark";
            var chinese = ((string)settings["language"] ?? "zh-CN").StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            _coldStartFrame = new StartupAnimation(dark, chinese);
            Controls.Add(_coldStartFrame); _coldStartFrame.BringToFront();
        }

        private void HideColdStartFrame()
        {
            if (_coldStartFrame == null) return;
            var snapshot = _coldStartFrame;
            _coldStartFrame = null;
            Controls.Remove(snapshot);
            snapshot.Dispose();
        }

        private void ScheduleBrowserRecovery(string detail)
        {
            if (_recoveryScheduled || IsDisposed) return;
            _recoveryScheduled = true;
            BeginInvoke((Action)(async delegate
            {
                try
                {
                    _recoveryCount++;
                    if (_recoveryCount > 5)
                    {
                        ShowRecoveryPanel("界面暂时无法恢复", "自动恢复已连续失败。可以手动重新加载；后台任务仍由 Agent Host 独立运行。", true);
                        return;
                    }
                    ShowRecoveryPanel("界面渲染正在恢复", detail, false);
                    await Task.Delay(Math.Min(1800, 180 * (1 << Math.Min(3, _recoveryCount - 1))));
                    if (!await CreateBrowserAsync())
                    {
                        _recoveryScheduled = false;
                        ScheduleBrowserRecovery("WebView2 初始化失败，正在继续重试。");
                        return;
                    }
                    NativeMetrics.RecordUiReconnect();
                }
                finally { _recoveryScheduled = false; }
            }));
        }

        private void ShowRecoveryPanel(string titleText, string detail, bool manualRetry)
        {
            if (IsDisposed) return;
            if (_recoveryPanel != null)
            {
                _recoveryTitle.Text = titleText;
                _recoveryMessage.Text = detail;
                _recoveryPanel.Controls.OfType<Button>().First().Visible = manualRetry;
                _recoveryPanel.BringToFront();
                return;
            }
            _recoveryPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(22, 21, 20) };
            _recoveryTitle = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Top,
                Height = 90,
                Padding = new Padding(34, 34, 20, 0),
                ForeColor = Color.FromArgb(238, 232, 226),
                Font = new Font("Microsoft YaHei UI", 15, FontStyle.Bold),
                Text = titleText
            };
            _recoveryMessage = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Fill,
                Padding = new Padding(36, 6, 36, 20),
                ForeColor = Color.FromArgb(155, 147, 139),
                Font = new Font("Microsoft YaHei UI", 10),
                Text = detail
            };
            var retry = new Button
            {
                Text = "重新加载界面",
                Width = 128,
                Height = 34,
                Left = 36,
                Top = 145,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.FromArgb(226, 128, 91),
                BackColor = Color.FromArgb(35, 31, 28),
                Visible = manualRetry
            };
            retry.Click += async delegate { _recoveryCount = 0; HideRecoveryPanel(); if (_hostConnection == null && _startupConnector != null) await StartUiAsync(); else ScheduleBrowserRecovery("正在手动重新加载界面。"); };
            _recoveryPanel.Controls.Add(retry);
            _recoveryPanel.Controls.Add(_recoveryMessage);
            _recoveryPanel.Controls.Add(_recoveryTitle);
            Controls.Add(_recoveryPanel);
            _recoveryPanel.BringToFront();
        }

        private void HideRecoveryPanel()
        {
            if (_recoveryPanel == null) return;
            Controls.Remove(_recoveryPanel);
            _recoveryPanel.Dispose();
            _recoveryPanel = null;
            _recoveryTitle = null;
            _recoveryMessage = null;
        }

        private void TrayThemeChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(delegate {
                if (IsDisposed || _tray == null) return;
                var next = BrandIcons.CreateTrayIcon(); var old = _brandTrayIcon;
                _tray.Icon = next; _brandTrayIcon = next;
                if (old != null) old.Dispose();
            })); } catch (InvalidOperationException) { }
        }

        private static string RequestHeader(CoreWebView2HttpRequestHeaders headers, string name)
        {
            try { return headers.GetHeader(name) ?? ""; }
            catch { return ""; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _resizeTimer.Dispose();
                _connectionTimer.Dispose();
                _watchdogTimer.Dispose();
                _hostProbeClient.Dispose();
                if (_server != null) _server.StateChanged -= UpdateBackendState;
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
                if (_brandTrayIcon != null) { Microsoft.Win32.SystemEvents.UserPreferenceChanged -= TrayThemeChanged; _brandTrayIcon.Dispose(); _brandTrayIcon = null; }
                if (_browser != null) _browser.Dispose();
                if (_recoveryPanel != null) _recoveryPanel.Dispose();
                if (_coldStartFrame != null)
                {
                    _coldStartFrame.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }

    internal static class ChromeLauncher
    {
        public static void Open(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            var candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\Application\chrome.exe")
            };
            var chrome = candidates.FirstOrDefault(File.Exists);
            if (chrome != null) Process.Start(new ProcessStartInfo(chrome, "--new-tab " + Quote(url)) { UseShellExecute = true });
            else Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }

        private static string Quote(string value) { return "\"" + value.Replace("\"", "\\\"") + "\""; }
    }
}
