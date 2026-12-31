using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DesktopDragon3D
{
    // =========================================================================
    // ZERO-DEPENDENCY NATIVE CHROMIUM EDGE WEBVIEW2 COM HOST (.NET 4.0)
    // Dynamically binds to Windows' built-in EdgeWebView2 runtime so DesktopDragon.exe
    // remains a 100% portable single-file executable with zero extra DLLs!
    // =========================================================================
    internal sealed class NativeWebView2Host : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct tagRECT
        {
            public int left, top, right, bottom;
        }

        [ComImport, Guid("4e8a3389-c9d8-4bd2-b6b5-124fee6cc14d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICoreWebView2CreateEnvironmentCompletedHandler
        {
            void Invoke(int errorCode, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2Environment result);
        }

        [ComImport, Guid("b96d755e-0319-4e92-a296-23436f46a1fc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICoreWebView2Environment
        {
            void CreateCoreWebView2Controller(IntPtr parentWindow, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2CreateControllerCompletedHandler handler);
            void CreateWebResourceResponse_Unused();
            [return: MarshalAs(UnmanagedType.LPWStr)]
            string get_BrowserVersionString();
        }

        [ComImport, Guid("6c4819f3-c9b7-4260-8127-c9f5bde7f68c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICoreWebView2CreateControllerCompletedHandler
        {
            void Invoke(int errorCode, [MarshalAs(UnmanagedType.Interface)] ICoreWebView2Controller result);
        }

        [ComImport, Guid("4d00c0d1-9434-4eb6-8078-8697a560334f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICoreWebView2Controller
        {
            int get_IsVisible();
            void put_IsVisible(int isVisible);
            tagRECT get_Bounds();
            void put_Bounds(tagRECT bounds);
            double get_ZoomFactor();
            void put_ZoomFactor(double zoomFactor);
            void s9(); void s10(); void s11(); void s12(); void s13(); void s14();
            void s15(); void s16(); void s17(); void s18(); void s19(); void s20();
            IntPtr get_ParentWindow();
            void put_ParentWindow(IntPtr parentWindow);
            void NotifyParentWindowPositionChanged();
            void Close();
            [return: MarshalAs(UnmanagedType.Interface)]
            ICoreWebView2 get_CoreWebView2();
        }

        [ComImport, Guid("76eceacb-0462-4d94-ac83-423a6793775e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICoreWebView2
        {
            [return: MarshalAs(UnmanagedType.Interface)]
            ICoreWebView2Settings get_Settings();
            [return: MarshalAs(UnmanagedType.LPWStr)]
            string get_Source();
            void Navigate([MarshalAs(UnmanagedType.LPWStr)] string uri);
            void NavigateToString([MarshalAs(UnmanagedType.LPWStr)] string htmlContent);
            void s7(); void s8(); void s9(); void s10(); void s11(); void s12();
            void s13(); void s14(); void s15(); void s16(); void s17(); void s18();
            void s19(); void s20(); void s21(); void s22(); void s23(); void s24();
            void s25(); void s26();
            void AddScriptToExecuteOnDocumentCreated([MarshalAs(UnmanagedType.LPWStr)] string javaScript, IntPtr handler);
            void RemoveScriptToExecuteOnDocumentCreated([MarshalAs(UnmanagedType.LPWStr)] string id);
            void ExecuteScript([MarshalAs(UnmanagedType.LPWStr)] string javaScript, IntPtr handler);
            void CapturePreview_Unused();
            void Reload();
            void s32(); void s33(); void s34(); void s35(); void s36(); void s37();
            int get_CanGoBack();
            int get_CanGoForward();
            void GoBack();
            void GoForward();
        }

        [ComImport, Guid("e562e4f0-d7fa-43ac-8d71-c05150499f00"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICoreWebView2Settings
        {
            int get_IsScriptEnabled();
            void put_IsScriptEnabled(int enabled);
            int get_IsWebMessageEnabled();
            void put_IsWebMessageEnabled(int enabled);
            int get_AreDefaultScriptDialogsEnabled();
            void put_AreDefaultScriptDialogsEnabled(int enabled);
            int get_IsStatusBarEnabled();
            void put_IsStatusBarEnabled(int enabled);
            int get_AreDevToolsEnabled();
            void put_AreDevToolsEnabled(int enabled);
            int get_AreDefaultContextMenusEnabled();
            void put_AreDefaultContextMenusEnabled(int enabled);
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CreateEnvInternalDelegate(
            [MarshalAs(UnmanagedType.Bool)] bool checkRunningInstance,
            int runtimeType,
            [MarshalAs(UnmanagedType.LPWStr)] string userDataFolder,
            IntPtr environmentOptions,
            [MarshalAs(UnmanagedType.Interface)] ICoreWebView2CreateEnvironmentCompletedHandler handler);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        private sealed class EnvCompletedHandler : ICoreWebView2CreateEnvironmentCompletedHandler
        {
            public Action<int, ICoreWebView2Environment> Callback;
            public void Invoke(int errorCode, ICoreWebView2Environment result)
            {
                if (Callback != null) Callback(errorCode, result);
            }
        }

        private sealed class CtrlCompletedHandler : ICoreWebView2CreateControllerCompletedHandler
        {
            public Action<int, ICoreWebView2Controller> Callback;
            public void Invoke(int errorCode, ICoreWebView2Controller result)
            {
                if (Callback != null) Callback(errorCode, result);
            }
        }

        private Control _hostControl;
        private EnvCompletedHandler _envHandler;
        private CtrlCompletedHandler _ctrlHandler;
        private ICoreWebView2Environment _env;
        private ICoreWebView2Controller _controller;
        private ICoreWebView2 _webView;
        private string _pendingUrl;
        private double _zoom = 1.0;
        private bool _disposed;

        public bool IsReady { get { return _webView != null && _controller != null; } }
        public event Action Ready;
        public event Action<string> Failed;

        public string CurrentUrl
        {
            get
            {
                try { return _webView != null ? _webView.get_Source() : (_pendingUrl ?? ""); }
                catch { return _pendingUrl ?? ""; }
            }
        }

        public void InitializeAsync(Control hostControl, string userDataFolder, string initialUrl)
        {
            _hostControl = hostControl;
            _pendingUrl = initialUrl;

            string dllPath = FindEmbeddedBrowserDll();
            if (string.IsNullOrEmpty(dllPath))
            {
                if (Failed != null) Failed("Không tìm thấy Microsoft Edge WebView2 Runtime trên máy.");
                return;
            }

            try
            {
                Directory.CreateDirectory(userDataFolder);
                IntPtr hMod = LoadLibrary(dllPath);
                if (hMod == IntPtr.Zero)
                {
                    if (Failed != null) Failed("Không nạp được nhân WebView2 (" + Marshal.GetLastWin32Error() + ").");
                    return;
                }
                IntPtr pFn = GetProcAddress(hMod, "CreateWebViewEnvironmentWithOptionsInternal");
                if (pFn == IntPtr.Zero)
                {
                    if (Failed != null) Failed("Phiên bản WebView2 không tương thích.");
                    return;
                }

                CreateEnvInternalDelegate createFn = (CreateEnvInternalDelegate)Marshal.GetDelegateForFunctionPointer(pFn, typeof(CreateEnvInternalDelegate));
                IntPtr parentHwnd = hostControl.Handle;

                _envHandler = new EnvCompletedHandler();
                _envHandler.Callback = delegate(int err, ICoreWebView2Environment env)
                {
                    if (_disposed) return;
                    if (err != 0 || env == null)
                    {
                        if (Failed != null) Failed("Khởi tạo môi trường WebView2 thất bại (0x" + err.ToString("X8") + ").");
                        return;
                    }
                    _env = env;
                    _ctrlHandler = new CtrlCompletedHandler();
                    _ctrlHandler.Callback = delegate(int cerr, ICoreWebView2Controller ctrl)
                    {
                        if (_disposed)
                        {
                            if (ctrl != null) { try { ctrl.Close(); } catch { } }
                            return;
                        }
                        if (cerr != 0 || ctrl == null)
                        {
                            if (Failed != null) Failed("Không mở được khung trình duyệt TikTok (0x" + cerr.ToString("X8") + ").");
                            return;
                        }
                        _controller = ctrl;
                        _webView = ctrl.get_CoreWebView2();
                        try
                        {
                            ICoreWebView2Settings settings = _webView.get_Settings();
                            if (settings != null)
                            {
                                settings.put_IsStatusBarEnabled(0);
                                settings.put_AreDevToolsEnabled(0);
                            }
                        }
                        catch { }

                        SyncBounds();
                        try { _controller.put_ZoomFactor(_zoom); } catch { }
                        try { _controller.put_IsVisible(_hostControl.Visible ? 1 : 0); } catch { }

                        // Smooth scrollbars & dark background before TikTok paints
                        try
                        {
                            _webView.AddScriptToExecuteOnDocumentCreated(
                                "try{document.documentElement.style.background='#0a0c16';}catch(e){}",
                                IntPtr.Zero);
                        }
                        catch { }

                        if (!string.IsNullOrEmpty(_pendingUrl))
                            _webView.Navigate(_pendingUrl);

                        if (Ready != null) Ready();
                    };
                    _env.CreateCoreWebView2Controller(parentHwnd, _ctrlHandler);
                };

                int hr = createFn(true, 0, userDataFolder, IntPtr.Zero, _envHandler);
                if (hr != 0 && Failed != null)
                    Failed("Không thể khởi chạy WebView2 (0x" + hr.ToString("X8") + ").");
            }
            catch (Exception ex)
            {
                if (Failed != null) Failed(ex.Message);
            }
        }

        public void SyncBounds()
        {
            if (_controller == null || _hostControl == null || _hostControl.IsDisposed) return;
            try
            {
                Rectangle rc = _hostControl.ClientRectangle;
                _controller.put_Bounds(new tagRECT { left = 0, top = 0, right = Math.Max(10, rc.Width), bottom = Math.Max(10, rc.Height) });
            }
            catch { }
        }

        public void NotifyParentMoved()
        {
            if (_controller == null) return;
            try { _controller.NotifyParentWindowPositionChanged(); } catch { }
        }

        public void SetZoom(double zoom)
        {
            _zoom = zoom;
            if (_controller == null) return;
            try { _controller.put_ZoomFactor(zoom); } catch { }
        }

        public void SetVisible(bool visible)
        {
            if (_controller == null) return;
            try
            {
                if (!visible && _webView != null)
                {
                    // Pause all video/audio streams immediately when hidden!
                    _webView.ExecuteScript("try{var vs=document.querySelectorAll('video');for(var i=0;i<vs.length;i++)vs[i].pause();}catch(e){}", IntPtr.Zero);
                }
                _controller.put_IsVisible(visible ? 1 : 0);
            }
            catch { }
        }

        public void Navigate(string url)
        {
            _pendingUrl = url;
            if (_webView == null) return;
            try { _webView.Navigate(url); } catch { }
        }

        public void Reload()
        {
            if (_webView == null) return;
            try { _webView.Reload(); } catch { }
        }

        public void GoBack()
        {
            if (_webView == null) return;
            try { if (_webView.get_CanGoBack() != 0) _webView.GoBack(); } catch { }
        }

        public void ExecuteJs(string js)
        {
            if (_webView == null || string.IsNullOrEmpty(js)) return;
            try { _webView.ExecuteScript(js, IntPtr.Zero); } catch { }
        }

        private static string FindEmbeddedBrowserDll()
        {
            string arch = IntPtr.Size == 8 ? "x64" : "x86";
            string[] regPaths = new string[]
            {
                @"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}",
                @"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"
            };
            foreach (RegistryKey root in new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser })
            {
                foreach (string sub in regPaths)
                {
                    try
                    {
                        using (RegistryKey k = root.OpenSubKey(sub, false))
                        {
                            if (k == null) continue;
                            string loc = k.GetValue("location") as string;
                            string pv = k.GetValue("pv") as string;
                            if (!string.IsNullOrEmpty(loc) && !string.IsNullOrEmpty(pv))
                            {
                                string candidate = Path.Combine(loc, Path.Combine(pv, Path.Combine("EBWebView", Path.Combine(arch, "EmbeddedBrowserWebView.dll"))));
                                if (File.Exists(candidate)) return candidate;
                            }
                        }
                    }
                    catch { }
                }
            }

            // Fallback directory scan across standard EdgeWebView / EdgeCore paths
            string[] bases = new string[]
            {
                @"C:\Program Files (x86)\Microsoft\EdgeWebView\Application",
                @"C:\Program Files\Microsoft\EdgeWebView\Application",
                @"C:\Program Files (x86)\Microsoft\EdgeCore"
            };
            foreach (string b in bases)
            {
                try
                {
                    if (!Directory.Exists(b)) continue;
                    string[] dirs = Directory.GetDirectories(b);
                    Array.Sort(dirs);
                    for (int i = dirs.Length - 1; i >= 0; i--)
                    {
                        string candidate = Path.Combine(dirs[i], Path.Combine("EBWebView", Path.Combine(arch, "EmbeddedBrowserWebView.dll")));
                        if (File.Exists(candidate)) return candidate;
                    }
                }
                catch { }
            }
            return null;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_controller != null)
            {
                try { _controller.Close(); } catch { }
                _controller = null;
            }
            _webView = null;
            _env = null;
        }
    }

    // =========================================================================
    // G-CLASS FLOATING TIKTOK MINI-APP (PORTRAIT PHONE & WIDESCREEN THEATER)
    // Swipe TikTok videos right on your desktop alongside your 3D Dragon!
    // =========================================================================
    internal sealed class TikTokMiniAppForm : Form
    {
        private readonly NativeWebView2Host _browser = new NativeWebView2Host();
        private readonly Panel _header = new Panel();
        private readonly Panel _navBar = new Panel();
        private readonly Panel _stageHost = new Panel();
        private readonly Label _title;
        private readonly Label _loadingLabel;
        private readonly Button _btnExternalFallback;

        private readonly Button _btnPin;
        private readonly Button _btnMode;
        private readonly Button _btnClose;

        private readonly Button _btnBack;
        private readonly Button _btnForYou;
        private readonly Button _btnExplore;
        private readonly Button _btnPrevVid;
        private readonly Button _btnNextVid;
        private readonly Button _btnShareChat;
        private readonly Button _btnReload;
        private readonly CueTextBox _searchBox;
        private readonly Button _btnSearch;

        private bool _theaterMode = false;
        private bool _pinned = true;
        private bool _initialized = false;

        public event Action<string> ShareToChatRequested;

        public TikTokMiniAppForm(Icon appIcon)
        {
            Text = "TikTok Mini-App — Thần Long 3D";
            Icon = appIcon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = UiKit.Back;
            ForeColor = UiKit.White;
            Font = UiKit.Text(12.5f);

            // 1. Sleek Cyber-Neon Header Bar
            _header.BackColor = Color.FromArgb(18, 22, 40);
            _header.Paint += delegate(object s, PaintEventArgs e)
            {
                UiKit.PaintHeaderBar(e.Graphics, _header.ClientRectangle, UiKit.Cyan);
                UiKit.DrawGlyph(e.Graphics, UiGlyph.TikTok, UiKit.U(19), _header.Height * 0.5f, UiKit.U(8.5f), Color.White);
            };
            _title = UiKit.Label("TikTok Mini", 14.5f, true, UiKit.White);
            _header.Controls.Add(_title);

            _btnPin = UiKit.Button("Ghim", UiKit.Go, UiGlyph.Pin);
            _btnPin.Click += delegate
            {
                _pinned = !_pinned;
                TopMost = _pinned;
                _btnPin.Text = _pinned ? "Ghim" : "Thường";
                UiKit.Paint(_btnPin, _pinned ? UiKit.Go : UiKit.Plain);
            };
            _header.Controls.Add(_btnPin);

            _btnMode = UiKit.Button("Mở rộng", UiKit.Plain, UiGlyph.Expand);
            _btnMode.Click += delegate
            {
                _theaterMode = !_theaterMode;
                ApplyLayout(false);
            };
            _header.Controls.Add(_btnMode);

            _btnClose = UiKit.Button("", UiKit.End, UiGlyph.Close);
            _btnClose.AccessibleName = "Đóng";
            _btnClose.Click += delegate { Hide(); };
            _header.Controls.Add(_btnClose);

            UiKit.DragBy(this, _header, _title);
            Controls.Add(_header);

            // 2. Quick Feed & Swipe Navigation Bar
            _navBar.BackColor = UiKit.Panel;
            _navBar.Paint += delegate(object s, PaintEventArgs e)
            {
                UiKit.PaintCard(e.Graphics, _navBar.ClientRectangle, UiKit.U(9), UiKit.Panel, UiKit.Line, 1f);
            };

            _btnBack = UiKit.Button("←", UiKit.Plain);
            _btnBack.Click += delegate { _browser.GoBack(); };
            _navBar.Controls.Add(_btnBack);

            _btnForYou = UiKit.Button("Đề xuất", UiKit.Royal);
            _btnForYou.Click += delegate { _browser.Navigate("https://www.tiktok.com/foryou"); };
            _navBar.Controls.Add(_btnForYou);

            _btnExplore = UiKit.Button("Khám phá", UiKit.Plain);
            _btnExplore.Click += delegate { _browser.Navigate("https://www.tiktok.com/explore"); };
            _navBar.Controls.Add(_btnExplore);

            _btnPrevVid = UiKit.Button("▲", UiKit.Plain);
            _btnPrevVid.AccessibleName = "Video trước";
            _btnPrevVid.Click += delegate { SwipeVideo(-1); };
            _navBar.Controls.Add(_btnPrevVid);

            _btnNextVid = UiKit.Button("▼", UiKit.Main);
            _btnNextVid.AccessibleName = "Video tiếp theo";
            _btnNextVid.Click += delegate { SwipeVideo(1); };
            _navBar.Controls.Add(_btnNextVid);

            _btnShareChat = UiKit.Button("Gửi Chat", UiKit.Go, UiGlyph.Send);
            _btnShareChat.Click += delegate { ShareCurrentVideo(); };
            _navBar.Controls.Add(_btnShareChat);

            _btnReload = UiKit.Button("", UiKit.Plain, UiGlyph.Refresh);
            _btnReload.Click += delegate { _browser.Reload(); };
            _navBar.Controls.Add(_btnReload);

            _searchBox = UiKit.Box("Tìm video TikTok (nhạc hot, hài, mèo, game...)", 90);
            _searchBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = e.Handled = true;
                SearchTikTok();
            };
            _navBar.Controls.Add(_searchBox);

            _btnSearch = UiKit.Button("Tìm", UiKit.Plain);
            _btnSearch.Click += delegate { SearchTikTok(); };
            _navBar.Controls.Add(_btnSearch);

            Controls.Add(_navBar);

            // 3. Embedded Chromium Video Viewport
            _stageHost.BackColor = Color.FromArgb(10, 12, 22);
            _loadingLabel = UiKit.Label("Đang khởi động trình phát video TikTok...", 13.5f, true, UiKit.Cyan);
            _loadingLabel.TextAlign = ContentAlignment.MiddleCenter;
            _stageHost.Controls.Add(_loadingLabel);

            _btnExternalFallback = UiKit.Button("Mở TikTok cửa sổ nổi (Edge App)", UiKit.Main, UiGlyph.TikTok);
            _btnExternalFallback.Visible = false;
            _btnExternalFallback.Click += delegate { OpenEdgeAppFallback(); };
            _stageHost.Controls.Add(_btnExternalFallback);

            _stageHost.Resize += delegate { _browser.SyncBounds(); CenterLoadingControls(); };
            Controls.Add(_stageHost);

            _browser.Ready += delegate
            {
                if (IsDisposed) return;
                _loadingLabel.Visible = false;
                _btnExternalFallback.Visible = false;
                _browser.SetZoom(_theaterMode ? 1.0 : 0.86);
            };
            _browser.Failed += delegate(string err)
            {
                if (IsDisposed) return;
                _loadingLabel.Text = err + "\nBạn có thể bấm nút bên dưới để mở khung TikTok App:";
                _loadingLabel.ForeColor = UiKit.Gold;
                _btnExternalFallback.Visible = true;
                CenterLoadingControls();
            };

            Move += delegate { _browser.NotifyParentMoved(); };
            LocationChanged += delegate { _browser.NotifyParentMoved(); };
            VisibleChanged += delegate
            {
                _browser.SetVisible(Visible);
                if (Visible && !_initialized)
                {
                    _initialized = true;
                    string folder = Path.Combine(DragonSecurityVault.VaultDirectory, "tiktok_webview2");
                    _browser.InitializeAsync(_stageHost, folder, "https://www.tiktok.com/foryou");
                }
            };

            ApplyLayout(true);
        }

        private void SearchTikTok()
        {
            string q = _searchBox.Text.Trim();
            if (q.Length == 0) return;
            _browser.Navigate("https://www.tiktok.com/search/video?q=" + Uri.EscapeDataString(q));
        }

        private void SwipeVideo(int dir)
        {
            // Triggers TikTok's built-in next/previous button OR smooth vertical scroll + ArrowDown/Up!
            string js = dir > 0
                ? "(function(){var b=document.querySelector('[data-e2e=\"arrow-right\"]')||document.querySelector('button[aria-label*=\"Next\"]')||document.querySelector('button[aria-label*=\"tiếp\"]');if(b){b.click();return;}window.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowDown',code:'ArrowDown',keyCode:40,which:40,bubbles:true}));window.scrollBy({top:window.innerHeight*0.88,behavior:'smooth'});})();"
                : "(function(){var b=document.querySelector('[data-e2e=\"arrow-left\"]')||document.querySelector('button[aria-label*=\"Previous\"]')||document.querySelector('button[aria-label*=\"trước\"]');if(b){b.click();return;}window.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowUp',code:'ArrowUp',keyCode:38,which:38,bubbles:true}));window.scrollBy({top:-window.innerHeight*0.88,behavior:'smooth'});})();";
            _browser.ExecuteJs(js);
        }

        private void ShareCurrentVideo()
        {
            string url = _browser.CurrentUrl;
            if (string.IsNullOrEmpty(url) || url == "about:blank") url = "https://www.tiktok.com";
            FriendsForm.Copy(url);
            if (ShareToChatRequested != null) ShareToChatRequested(url);

            string prev = _btnShareChat.Text;
            if (!prev.StartsWith("✓"))
            {
                _btnShareChat.Text = "✓ Đã gửi";
                Timer t = new Timer { Interval = 1500 };
                t.Tick += delegate
                {
                    t.Dispose();
                    if (!_btnShareChat.IsDisposed) _btnShareChat.Text = prev;
                };
                t.Start();
            }
        }

        private static void OpenEdgeAppFallback()
        {
            try
            {
                Process.Start(new ProcessStartInfo("msedge.exe", "--app=https://www.tiktok.com/foryou") { UseShellExecute = true });
            }
            catch
            {
                try { Process.Start("https://www.tiktok.com"); } catch { }
            }
        }

        private void CenterLoadingControls()
        {
            _loadingLabel.Bounds = new Rectangle(UiKit.U(18), _stageHost.Height / 2 - UiKit.U(56), Math.Max(60, _stageHost.Width - UiKit.U(36)), UiKit.U(52));
            _btnExternalFallback.Bounds = new Rectangle(Math.Max(12, (_stageHost.Width - UiKit.U(250)) / 2), _loadingLabel.Bottom + UiKit.U(8), UiKit.U(250), UiKit.U(36));
        }

        private void ApplyLayout(bool initialPosition)
        {
            SuspendLayout();
            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            int w = _theaterMode ? Math.Min(UiKit.U(980), wa.Width - 20) : UiKit.U(446);
            int h = _theaterMode ? Math.Min(UiKit.U(690), wa.Height - 20) : Math.Min(UiKit.U(776), wa.Height - 16);
            Size = new Size(w, h);
            UiKit.ApplyRoundedWindow(this, 12);

            if (initialPosition)
            {
                Location = new Point(wa.Right - w - UiKit.U(62), Math.Max(wa.Top + 8, (wa.Bottom - h) / 2));
            }
            else
            {
                int nx = Math.Max(wa.Left + 6, Math.Min(wa.Right - w - 6, Left));
                int ny = Math.Max(wa.Top + 6, Math.Min(wa.Bottom - h - 6, Top));
                Location = new Point(nx, ny);
            }

            int m = UiKit.U(6);
            _header.Bounds = new Rectangle(2, 2, w - 4, UiKit.U(42));
            _title.Text = _theaterMode ? "TikTok Mini-App  •  Chế độ Rạp Phim" : "TikTok Mini";
            _title.Bounds = UiKit.R(34, 10, _theaterMode ? 280 : 130, 22);

            _btnClose.Bounds = new Rectangle(_header.Width - UiKit.U(40), UiKit.U(6), UiKit.U(34), UiKit.U(30));
            _btnMode.Text = _theaterMode ? "Thu gọn" : "Mở rộng";
            ProButton pbMode = _btnMode as ProButton;
            if (pbMode != null) pbMode.Glyph = _theaterMode ? UiGlyph.Compact : UiGlyph.Expand;
            _btnMode.Bounds = new Rectangle(_btnClose.Left - UiKit.U(102), UiKit.U(6), UiKit.U(96), UiKit.U(30));
            _btnPin.Bounds = new Rectangle(_btnMode.Left - UiKit.U(84), UiKit.U(6), UiKit.U(78), UiKit.U(30));

            _navBar.Bounds = new Rectangle(m, _header.Bottom + m, w - m * 2, UiKit.U(74));
            int nw = _navBar.Width, pad = UiKit.U(6), bh = UiKit.U(28);
            _btnBack.Bounds = new Rectangle(pad, pad, UiKit.U(32), bh);
            _btnForYou.Bounds = new Rectangle(_btnBack.Right + UiKit.U(4), pad, UiKit.U(74), bh);
            _btnExplore.Bounds = new Rectangle(_btnForYou.Right + UiKit.U(4), pad, UiKit.U(80), bh);
            _btnPrevVid.Bounds = new Rectangle(_btnExplore.Right + UiKit.U(5), pad, UiKit.U(32), bh);
            _btnNextVid.Bounds = new Rectangle(_btnPrevVid.Right + UiKit.U(4), pad, UiKit.U(32), bh);
            _btnReload.Bounds = new Rectangle(nw - pad - UiKit.U(32), pad, UiKit.U(32), bh);
            _btnShareChat.Bounds = new Rectangle(_btnReload.Left - UiKit.U(4) - UiKit.U(94), pad, UiKit.U(94), bh);
            _btnShareChat.Visible = _btnShareChat.Left > _btnNextVid.Right + UiKit.U(4);

            int row2Y = pad + bh + UiKit.U(6);
            _btnSearch.Bounds = new Rectangle(nw - pad - UiKit.U(58), row2Y, UiKit.U(58), UiKit.U(27));
            _searchBox.Bounds = new Rectangle(pad, row2Y, _btnSearch.Left - pad - UiKit.U(6), UiKit.U(27));

            int stageTop = _navBar.Bottom + m;
            _stageHost.Bounds = new Rectangle(m, stageTop, w - m * 2, h - stageTop - m);
            CenterLoadingControls();

            if (_browser.IsReady) _browser.SetZoom(_theaterMode ? 1.0 : 0.86);
            _browser.SyncBounds();
            ResumeLayout(true);
            Invalidate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnFormClosing(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && !_searchBox.Focused)
            {
                Hide();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            UiKit.PaintWindowBackdrop(e.Graphics, this, UiKit.Cyan);
            UiKit.PaintWindowFrame(e.Graphics, this, UiKit.Cyan, 12);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _browser.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
