using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DesktopDragon3D
{
    // =========================================================================
    // SIGNED RELEASE MANIFEST (update.txt, WRITTEN BY release.ps1)
    //   line 1: TL3D-UPDATE 1
    //   line 2: base64 RSA-SHA256 signature of every byte after line 2
    //   rest  : key=value lines, then "notes:" and the release notes
    //   part= : an embedded picture inside the new exe (offset,length,sha256)
    //   raw=  : the few bytes between two pictures (offset,base64)
    // =========================================================================
    internal sealed class UpdateManifest
    {
        private const string Header = "TL3D-UPDATE 1";
        private const string Product = "ThanLong3D";
        private const long MaxExeBytes = 300L * 1024 * 1024;

        public Version Version;
        public long Size;
        public string Sha256;
        public string Notes;
        public readonly List<UpdatePart> Parts = new List<UpdatePart>();

        // Throws InvalidDataException unless the manifest carries a valid signature from our release key.
        public static UpdateManifest ParseSigned(byte[] raw, string publicKeyXml)
        {
            int eol1 = Array.IndexOf(raw, (byte)'\n');
            int eol2 = eol1 < 0 ? -1 : Array.IndexOf(raw, (byte)'\n', eol1 + 1);
            if (eol2 < 0 || Encoding.ASCII.GetString(raw, 0, eol1) != Header)
                throw new InvalidDataException("Không phải tệp thông tin cập nhật.");

            byte[] signature;
            try { signature = Convert.FromBase64String(Encoding.ASCII.GetString(raw, eol1 + 1, eol2 - eol1 - 1)); }
            catch (FormatException) { throw new InvalidDataException("Chữ ký bản cập nhật bị hỏng."); }

            byte[] payload = new byte[raw.Length - eol2 - 1];
            Buffer.BlockCopy(raw, eol2 + 1, payload, 0, payload.Length);

            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.PersistKeyInCsp = false;
                rsa.FromXmlString(publicKeyXml);
                if (!rsa.VerifyData(payload, "SHA256", signature))
                    throw new InvalidDataException("Chữ ký bản cập nhật không hợp lệ.");
            }

            string text = Encoding.UTF8.GetString(payload);
            int notesAt = text.IndexOf("\nnotes:\n", StringComparison.Ordinal);
            if (notesAt < 0) throw new InvalidDataException("Thông tin cập nhật bị thiếu.");

            UpdateManifest m = new UpdateManifest();
            Dictionary<string, string> fields = new Dictionary<string, string>();
            foreach (string line in text.Substring(0, notesAt).Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string name = line.Substring(0, eq), value = line.Substring(eq + 1);
                if (name == "part" || name == "raw") m.Parts.Add(UpdatePart.Parse(name, value));
                else fields[name] = value;
            }

            string product, version, size;
            if (!fields.TryGetValue("product", out product) || product != Product ||
                !fields.TryGetValue("version", out version) || !Version.TryParse(version, out m.Version) ||
                !fields.TryGetValue("size", out size) ||
                !long.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out m.Size) ||
                m.Size <= 0 || m.Size > MaxExeBytes ||
                !fields.TryGetValue("sha256", out m.Sha256) || m.Sha256.Length != 64)
                throw new InvalidDataException("Thông tin cập nhật bị thiếu.");

            m.Notes = text.Substring(notesAt + "\nnotes:\n".Length).Trim();
            return m;
        }

        public bool MatchesFile(string path)
        {
            using (FileStream fs = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
                return fs.Length == Size && ToHex(sha.ComputeHash(fs)).Equals(Sha256, StringComparison.OrdinalIgnoreCase);
        }

        public static string ToHex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }
    }

    // =========================================================================
    // SMALL DOWNLOADS: ALMOST ALL OF THE EXE IS EMBEDDED PICTURES THAT RARELY CHANGE,
    // SO COPY THE ONES THIS EXE ALREADY HAS AND DOWNLOAD ONLY THE REST
    // =========================================================================
    internal sealed class UpdatePart
    {
        public long Offset;
        public long Length;
        public string Sha256;       // a picture
        public byte[] Raw;          // or the bytes themselves

        public static UpdatePart Parse(string kind, string value)
        {
            string[] f = value.Split(',');
            UpdatePart p = new UpdatePart();
            p.Offset = long.Parse(f[0], CultureInfo.InvariantCulture);
            if (kind == "raw")
            {
                p.Raw = Convert.FromBase64String(f[1]);
                p.Length = p.Raw.Length;
            }
            else
            {
                p.Length = long.Parse(f[1], CultureInfo.InvariantCulture);
                p.Sha256 = f[2];
            }
            return p;
        }

        // Manifest lines for the running exe. release.ps1 asks each new exe to describe itself.
        public static string DescribeRunningExe()
        {
            byte[] exe = File.ReadAllBytes(Application.ExecutablePath);
            List<UpdatePart> parts = new List<UpdatePart>();
            int searchFrom = 0;
            foreach (string name in Assembly.GetExecutingAssembly().GetManifestResourceNames())
            {
                byte[] data = ReadResource(name);
                int at = IndexOf(exe, data, searchFrom);
                if (at < 0) at = IndexOf(exe, data, 0);
                if (at < 0 || data.Length == 0) continue;
                searchFrom = at + data.Length;
                UpdatePart p = new UpdatePart();
                p.Offset = at;
                p.Length = data.Length;
                using (SHA256 sha = SHA256.Create()) p.Sha256 = UpdateManifest.ToHex(sha.ComputeHash(data));
                parts.Add(p);
            }
            parts.Sort(delegate(UpdatePart a, UpdatePart b) { return a.Offset.CompareTo(b.Offset); });

            StringBuilder sb = new StringBuilder();
            long end = -1;
            foreach (UpdatePart p in parts)
            {
                if (p.Offset < end) continue;
                if (end >= 0 && p.Offset > end && p.Offset - end <= 64)
                    sb.Append("raw=" + end + "," + Convert.ToBase64String(exe, (int)end, (int)(p.Offset - end)) + "\n");
                sb.Append("part=" + p.Offset + "," + p.Length + "," + p.Sha256 + "\n");
                end = p.Offset + p.Length;
            }
            return sb.ToString();
        }

        public static byte[] ReadResource(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (MemoryStream ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        private static int IndexOf(byte[] all, byte[] part, int from)
        {
            if (part.Length == 0) return -1;
            for (int i = from; i <= all.Length - part.Length; i++)
            {
                i = Array.IndexOf(all, part[0], i, all.Length - part.Length - i + 1);
                if (i < 0) return -1;
                int k = 1;
                while (k < part.Length && all[i + k] == part[k]) k++;
                if (k == part.Length) return i;
            }
            return -1;
        }
    }

    internal sealed class UpdatePlan
    {
        private const long MergeGap = 64 * 1024;    // one request for two ranges this close together
        private const int MaxRanges = 24;

        public readonly List<KeyValuePair<UpdatePart, string>> Reuse = new List<KeyValuePair<UpdatePart, string>>();  // part, own resource
        public readonly List<KeyValuePair<long, long>> Ranges = new List<KeyValuePair<long, long>>();                 // offset, length
        public long DownloadBytes;
        public bool IsWholeFile;

        public static UpdatePlan WholeFile(UpdateManifest m)
        {
            UpdatePlan plan = new UpdatePlan();
            plan.Ranges.Add(new KeyValuePair<long, long>(0, m.Size));
            plan.DownloadBytes = m.Size;
            plan.IsWholeFile = true;
            return plan;
        }

        public static UpdatePlan Build(UpdateManifest m)
        {
            Dictionary<string, string> own = HashOwnPictures(m);
            UpdatePlan plan = new UpdatePlan();
            long end = 0;
            foreach (UpdatePart p in m.Parts)
            {
                string resource = null;
                if (p.Raw == null && !own.TryGetValue(p.Sha256, out resource)) continue;
                if (p.Offset < end || p.Offset + p.Length > m.Size) continue;
                plan.Reuse.Add(new KeyValuePair<UpdatePart, string>(p, resource));
                plan.AddMissing(end, p.Offset);
                end = p.Offset + p.Length;
            }
            plan.AddMissing(end, m.Size);
            if (plan.Reuse.Count == 0 || plan.Ranges.Count > MaxRanges) return WholeFile(m);
            foreach (KeyValuePair<long, long> r in plan.Ranges) plan.DownloadBytes += r.Value;
            return plan;
        }

        private void AddMissing(long from, long to)
        {
            if (to <= from) return;
            if (Ranges.Count > 0)
            {
                KeyValuePair<long, long> last = Ranges[Ranges.Count - 1];
                if (from - (last.Key + last.Value) <= MergeGap)
                {
                    Ranges[Ranges.Count - 1] = new KeyValuePair<long, long>(last.Key, to - last.Key);
                    return;
                }
            }
            Ranges.Add(new KeyValuePair<long, long>(from, to - from));
        }

        private static Dictionary<string, string> HashOwnPictures(UpdateManifest m)
        {
            HashSet<long> lengths = new HashSet<long>();
            foreach (UpdatePart p in m.Parts) if (p.Raw == null) lengths.Add(p.Length);

            Dictionary<string, string> own = new Dictionary<string, string>();
            Assembly asm = Assembly.GetExecutingAssembly();
            using (SHA256 sha = SHA256.Create())
            {
                foreach (string name in asm.GetManifestResourceNames())
                {
                    using (Stream s = asm.GetManifestResourceStream(name))
                        if (lengths.Contains(s.Length)) own[UpdateManifest.ToHex(sha.ComputeHash(s))] = name;
                }
            }
            return own;
        }
    }

    // =========================================================================
    // WHERE RELEASES LIVE
    // =========================================================================
    internal static class UpdateFeed
    {
        public const string RepoUrl = "https://github.com/LuongLam2910/thanlong3D";
        public const string ReleasePageUrl = RepoUrl + "/releases/latest";
        private const int MaxManifestBytes = 256 * 1024;

        public static Version CurrentVersion
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return new Version(v.Major, v.Minor, v.Build);
            }
        }

        private static string BaseUrl
        {
            get
            {
#if UPDATE_TEST
                return Environment.GetEnvironmentVariable("TL3D_TEST_FEED");
#else
                return RepoUrl + "/releases";
#endif
            }
        }

        // Null when nothing newer than this build has been released.
        public static UpdateManifest FetchNewer()
        {
            byte[] raw;
            try
            {
                using (HttpWebResponse resp = Open(BaseUrl + "/latest/download/update.txt", null))
                using (Stream s = resp.GetResponseStream())
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[16384];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        ms.Write(buf, 0, n);
                        if (ms.Length > MaxManifestBytes) throw new InvalidDataException("Thông tin cập nhật quá lớn.");
                    }
                    raw = ms.ToArray();
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse resp = ex.Response as HttpWebResponse;
                if (resp != null && resp.StatusCode == HttpStatusCode.NotFound) return null;   // no release yet
                throw;
            }

            UpdateManifest m = UpdateManifest.ParseSigned(raw, UpdateKey.PublicXml);
            return m.Version > CurrentVersion ? m : null;
        }

        // range is offset, length; null for the whole file.
        public static HttpWebResponse OpenExe(UpdateManifest m, KeyValuePair<long, long>? range)
        {
            return Open(BaseUrl + "/download/v" + m.Version + "/DesktopDragon.exe", range);
        }

        private static HttpWebResponse Open(string url, KeyValuePair<long, long>? range)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // Tls12
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "ThanLong3D-Updater/" + CurrentVersion;
            req.Timeout = 20000;
            req.ReadWriteTimeout = 30000;
            req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
            if (range != null) req.AddRange(range.Value.Key, range.Value.Key + range.Value.Value - 1);
            return (HttpWebResponse)req.GetResponse();
        }
    }

    // =========================================================================
    // DOWNLOAD, SWAP THE RUNNING EXE, RESTART
    //   Windows lets a running exe be renamed, so no separate updater program is needed.
    // =========================================================================
    internal static class UpdateInstaller
    {
        public const string AfterUpdateArg = "--after-update";
        public static bool JustUpdated;

        private static string ExePath { get { return Application.ExecutablePath; } }

        // Downloads next to the running exe and returns the checked file. progress gets 0..1.
        public static string Download(UpdateManifest m, UpdatePlan plan, Action<float> progress, Func<bool> cancelled)
        {
            string target = ExePath + ".download";
            try
            {
                if (!Assemble(m, plan, target, progress, cancelled) &&
                    (plan.IsWholeFile || !Assemble(m, UpdatePlan.WholeFile(m), target, progress, cancelled)))
                    throw new InvalidDataException("Tệp tải về bị lỗi. Bấm Thử lại.");
                return target;
            }
            catch
            {
                TryDelete(target);
                throw;
            }
        }

        // False when the result is not exactly the released exe.
        private static bool Assemble(UpdateManifest m, UpdatePlan plan, string target, Action<float> progress, Func<bool> cancelled)
        {
            using (FileStream fs = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                foreach (KeyValuePair<UpdatePart, string> r in plan.Reuse)
                {
                    byte[] data = r.Key.Raw ?? UpdatePart.ReadResource(r.Value);
                    fs.Position = r.Key.Offset;
                    fs.Write(data, 0, data.Length);
                }

                byte[] buf = new byte[65536];
                long done = 0;
                foreach (KeyValuePair<long, long> range in plan.Ranges)
                {
                    using (HttpWebResponse resp = UpdateFeed.OpenExe(m, plan.IsWholeFile ? (KeyValuePair<long, long>?)null : range))
                    using (Stream s = resp.GetResponseStream())
                    {
                        if (!plan.IsWholeFile && resp.StatusCode != HttpStatusCode.PartialContent) return false;
                        fs.Position = range.Key;
                        long left = range.Value;
                        int n;
                        while ((n = s.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (cancelled()) throw new OperationCanceledException();
                            if (n > left) return false;
                            fs.Write(buf, 0, n);
                            left -= n;
                            done += n;
                            progress(done / (float)plan.DownloadBytes);
                        }
                        if (left > 0) throw new IOException("Mất kết nối giữa chừng.");
                    }
                }
            }
            return m.MatchesFile(target);
        }

        // Puts the new exe in place and starts it. The new process waits for this one to exit.
        public static void SwapAndStart(string downloaded)
        {
            string exe = ExePath;
            string old = exe + ".old";
            if (File.Exists(old) && !TryDelete(old)) old = exe + ".old" + DateTime.UtcNow.Ticks;

            try { File.Move(exe, old); }
            catch { TryDelete(downloaded); throw; }
            try
            {
                File.Move(downloaded, exe);
                ProcessStartInfo psi = new ProcessStartInfo(exe, AfterUpdateArg + " " + Process.GetCurrentProcess().Id + " --background");
                psi.UseShellExecute = false;
                psi.WorkingDirectory = Path.GetDirectoryName(exe);
                using (Process p = Process.Start(psi))
                {
                    // It must still be alive, waiting for us. If it died, keep the version that works.
                    if (p.WaitForExit(2500))
                        throw new InvalidOperationException("Bản mới không khởi động được.");
                }
            }
            catch
            {
                TryDelete(exe);
                if (File.Exists(exe)) File.Move(exe, exe + ".old" + DateTime.UtcNow.Ticks);
                File.Move(old, exe);
                throw;
            }
        }

        // First thing the freshly installed exe does, before it reads the save.
        public static void WaitForPreviousProcess(string pidText)
        {
            JustUpdated = true;
            int pid;
            if (!int.TryParse(pidText, out pid)) return;
            try
            {
                using (Process p = Process.GetProcessById(pid)) p.WaitForExit(30000);
            }
            catch (ArgumentException) { }   // already gone
            catch (System.ComponentModel.Win32Exception) { Thread.Sleep(3000); }
        }

        public static void CleanUpOldFiles()
        {
            Thread t = new Thread(delegate()
            {
                try
                {
                    string exe = ExePath;
                    foreach (string f in Directory.GetFiles(Path.GetDirectoryName(exe), Path.GetFileName(exe) + ".old*"))
                    {
                        for (int i = 0; i < 10 && !TryDelete(f); i++) Thread.Sleep(1000);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            });
            t.IsBackground = true;
            t.Start();
        }

        public static bool TryDelete(string path)
        {
            try { File.Delete(path); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    // =========================================================================
    // BACKGROUND CHECKS + "NEW VERSION" WINDOW. ALL PUBLIC MEMBERS ARE UI-THREAD ONLY.
    // =========================================================================
    internal sealed class UpdateService : IDisposable
    {
        private const string RegKey = @"Software\ThanLong3D\Update";
        private const int FirstCheckMs = 15 * 1000;
        private const int CheckEveryMs = 4 * 60 * 60 * 1000;

        private readonly SynchronizationContext _ui;
        private readonly Icon _icon;
        private readonly System.Windows.Forms.Timer _timer;
        private UpdateForm _form;
        private UpdateManifest _available;
        private UpdatePlan _plan;
        private bool _checking, _quiet, _waiting;

        public event Action StatusChanged;
        public event Action RestartRequested;

        public string StatusText { get; private set; }
        public bool HasUpdate { get { return _available != null; } }

        public UpdateService(Icon icon)
        {
            _ui = new WindowsFormsSynchronizationContext();   // always this (UI) thread
            _icon = icon;
            StatusText = "Phiên bản " + UpdateFeed.CurrentVersion + " • Kiểm tra cập nhật";
            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = FirstCheckMs;
#if UPDATE_TEST
            _timer.Interval = 1000;
#endif
            _timer.Tick += delegate
            {
                _timer.Interval = CheckEveryMs;
                Check(false);
            };
            _timer.Start();
        }

        // During a fight no window comes up by itself, it would take the mouse and the keys away. It shows afterwards.
        public void KeepQuiet(bool quiet)
        {
            _quiet = quiet;
            if (quiet || !_waiting) return;
            _waiting = false;
            if (_available != null) ShowForm(false);
        }

        // Menu button: open the known update, otherwise look for one now.
        public void OnMenuClicked()
        {
            if (_available != null) ShowForm(true);
            else Check(true);
        }

        private void Check(bool byUser)
        {
            if (_checking || (_form != null && !_form.IsDisposed)) return;
            _checking = true;
            if (byUser) SetStatus("Đang kiểm tra bản mới...");

            Thread t = new Thread(delegate()
            {
                UpdateManifest found = null;
                UpdatePlan plan = null;
                Exception error = null;
                try
                {
                    found = UpdateFeed.FetchNewer();
                    if (found != null) plan = UpdatePlan.Build(found);
                }
                catch (Exception ex) { error = ex; }
                _ui.Post(delegate { OnChecked(found, plan, error, byUser); }, null);
            });
            t.IsBackground = true;
            t.Start();
        }

        private void OnChecked(UpdateManifest found, UpdatePlan plan, Exception error, bool byUser)
        {
            _checking = false;
            if (error != null)
            {
                // A failed background check stays quiet; the next one is hours away anyway.
                if (byUser) SetStatus("Không kiểm tra được • Bấm để thử lại");
                return;
            }
            _available = found;
            _plan = plan;
            if (found == null)
            {
                SetStatus((byUser ? "✓ Đang dùng bản mới nhất: " : "Phiên bản ") + UpdateFeed.CurrentVersion +
                    (byUser ? "" : " • Kiểm tra cập nhật"));
                return;
            }
            SetStatus("★ Đã có bản " + found.Version + " • Bấm để cập nhật");
            if (!byUser && IsSnoozed(found.Version)) return;
            if (_quiet) _waiting = true;
            else ShowForm(byUser);
        }

        private void ShowForm(bool activate)
        {
            if (_form == null || _form.IsDisposed)
            {
                _form = new UpdateForm(_available, _plan, _icon, activate);
                _form.Snoozed += delegate { Snooze(_available.Version); };
                _form.ReadyToRestart += delegate { if (RestartRequested != null) RestartRequested(); };
                _form.Show();
            }
            if (activate) _form.Activate();
        }

        private void SetStatus(string text)
        {
            StatusText = text;
            if (StatusChanged != null) StatusChanged();
        }

        // "Để sau" hides the window for a day, for that version only.
        private static void Snooze(Version v)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RegKey))
                {
                    key.SetValue("SnoozeVersion", v.ToString());
                    key.SetValue("SnoozeUntil", DateTime.UtcNow.AddHours(24).Ticks.ToString(CultureInfo.InvariantCulture));
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        private static bool IsSnoozed(Version v)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RegKey, false))
                {
                    if (key == null || (key.GetValue("SnoozeVersion") as string) != v.ToString()) return false;
                    long until;
                    long now = DateTime.UtcNow.Ticks;
                    return long.TryParse(key.GetValue("SnoozeUntil") as string, out until) &&
                        now < until && until - now <= TimeSpan.TicksPerDay;
                }
            }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
        }

        public void Dispose()
        {
            _waiting = false;
            _timer.Dispose();
            if (_form != null && !_form.IsDisposed) _form.Close();
        }
    }

    internal sealed class UpdateForm : Form
    {
        private readonly UpdateManifest _update;
        private const int StatusHeight = 16;
        private readonly UpdatePlan _plan;
        private readonly bool _activate;
        private readonly Label _status;
        private readonly Button _btnUpdate;
        private readonly Button _btnLater;
        private readonly Rectangle _bar;
        private readonly SynchronizationContext _ui;

        private float _progress;
        private bool _busy;
        private volatile bool _installing;
        private bool _failed;
        private volatile bool _cancel;
        private Point _dragOffset;

        public event Action Snoozed;
        public event Action ReadyToRestart;

        public UpdateForm(UpdateManifest update, UpdatePlan plan, Icon icon, bool activate)
        {
            _update = update;
            _plan = plan;
            _activate = activate;
            _ui = new WindowsFormsSynchronizationContext();   // always this (UI) thread
            Text = "Cập nhật Thần Long 3D";
            Icon = icon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(18, 15, 26);
            ForeColor = Color.FromArgb(242, 238, 248);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            Size = new Size(300, 188);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 12, wa.Bottom - Height - 12);

            Panel header = new Panel();
            header.BackColor = Color.FromArgb(28, 22, 40);
            header.Bounds = new Rectangle(2, 2, Width - 4, 28);
            Label title = MakeLabel("★ Đã có bản " + update.Version, new Rectangle(8, 5, 280, 20), 9.2f, FontStyle.Bold, Color.FromArgb(255, 218, 90));
            foreach (Control c in new Control[] { header, title })
            {
                c.MouseDown += delegate { _dragOffset = new Point(Cursor.Position.X - Left, Cursor.Position.Y - Top); };
                c.MouseMove += delegate(object s, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left)
                        Location = new Point(Cursor.Position.X - _dragOffset.X, Cursor.Position.Y - _dragOffset.Y);
                };
            }
            header.Controls.Add(title);
            Controls.Add(header);

            Controls.Add(MakeLabel(
                string.Format("Đang dùng {0}  •  Tải {1:0.0} MB", UpdateFeed.CurrentVersion, Math.Max(0.1, plan.DownloadBytes / 1048576.0)),
                new Rectangle(10, 35, 280, 16), 8.2f, FontStyle.Regular, Color.FromArgb(190, 184, 210)));

            TextBox notes = new TextBox();
            notes.Multiline = true;
            notes.ReadOnly = true;
            notes.TabStop = false;
            notes.BorderStyle = BorderStyle.None;
            notes.BackColor = Color.FromArgb(28, 23, 40);
            notes.ForeColor = ForeColor;
            notes.Font = new Font("Segoe UI", 8.4f, FontStyle.Regular);
            notes.Text = update.Notes.Replace("\r", "").Replace("\n", "\r\n");
            notes.Bounds = new Rectangle(10, 55, 280, 62);
            Size full = TextRenderer.MeasureText(notes.Text, notes.Font, new Size(notes.Width - 8, 0), TextFormatFlags.WordBreak);
            if (full.Height > notes.Height) notes.ScrollBars = ScrollBars.Vertical;
            Controls.Add(notes);

            _status = MakeLabel("Cấp độ và điểm được giữ nguyên.", new Rectangle(10, 121, 280, StatusHeight), 8f, FontStyle.Regular, Color.FromArgb(190, 184, 210));
            _status.AutoEllipsis = true;
            Controls.Add(_status);
            _bar = new Rectangle(10, 140, 280, 5);

            _btnUpdate = DragonShopForm.MakeFlatBtn("Cập nhật ngay", new Point(10, 151), new Size(172, 28), Color.FromArgb(28, 110, 78));
            _btnUpdate.Click += delegate { StartUpdate(); };
            Controls.Add(_btnUpdate);

            _btnLater = DragonShopForm.MakeFlatBtn("Để sau", new Point(188, 151), new Size(102, 28), Color.FromArgb(52, 44, 72));
            _btnLater.Click += delegate { OnLaterClicked(); };
            Controls.Add(_btnLater);

#if UPDATE_TEST
            if (Environment.GetEnvironmentVariable("TL3D_TEST_AUTO") == "1") Shown += delegate { StartUpdate(); };
#endif
        }

        // A background check must not take the keyboard away from what the user is typing.
        protected override bool ShowWithoutActivation { get { return !_activate; } }

        private static Label MakeLabel(string text, Rectangle bounds, float size, FontStyle style, Color color)
        {
            Label l = new Label();
            l.UseMnemonic = false;
            l.Text = text;
            l.Bounds = bounds;
            l.Font = new Font("Segoe UI", size, style);
            l.ForeColor = color;
            return l;
        }

        private void OnLaterClicked()
        {
            if (_busy)
            {
                _cancel = true;
                _btnLater.Enabled = false;
                return;
            }
            if (_failed)
            {
                try { Process.Start(UpdateFeed.ReleasePageUrl); }
                catch (System.ComponentModel.Win32Exception) { }
            }
            else if (Snoozed != null) Snoozed();
            Close();
        }

        private void StartUpdate()
        {
            if (_busy) return;
            _busy = true;
            _failed = false;
            _cancel = false;
            SetProgress(0f);
            _btnUpdate.Text = "Đang tải...";
            _btnLater.Text = "Hủy";
            ShowStatus("Đang kết nối...", false);

            Thread t = new Thread(RunUpdate);
            t.IsBackground = true;
            t.Start();
        }

        private void RunUpdate()
        {
            try
            {
                int lastPct = -1;
                string file = UpdateInstaller.Download(_update, _plan, delegate(float p)
                {
                    int pct = (int)(p * 100f);
                    if (pct == lastPct) return;
                    lastPct = pct;
                    Post(delegate { SetProgress(p); ShowStatus("Đang tải " + pct + "%", false); });
                }, delegate { return _cancel; });

                // Decided on the UI thread, so a last-moment "Hủy" either wins or is no longer clickable.
                _ui.Send(delegate
                {
                    if (_cancel || IsDisposed) return;
                    _installing = true;
                    _btnLater.Enabled = false;
                    _btnUpdate.Text = "Đang cài...";
                    ShowStatus("Đang cài bản mới, app sẽ tự mở lại...", false);
                }, null);
                if (!_installing)
                {
                    UpdateInstaller.TryDelete(file);
                    throw new OperationCanceledException();
                }
                UpdateInstaller.SwapAndStart(file);
                Post(delegate
                {
                    _installing = false;
                    if (ReadyToRestart != null) ReadyToRestart();
                });
            }
            catch (OperationCanceledException)
            {
                Post(delegate { ResetButtons("Cập nhật ngay", "Để sau"); SetProgress(0f); ShowStatus("Đã hủy tải.", false); });
            }
            catch (Exception ex)
            {
                string message = Explain(ex);
                Post(delegate
                {
                    _failed = true;
                    ResetButtons("Thử lại", "Tải thủ công");
                    SetProgress(0f);
                    ShowStatus(message, true);
                });
            }
        }

        private static string Explain(Exception ex)
        {
            if (ex is WebException) return "Không tải được. Kiểm tra mạng rồi bấm Thử lại.";
            if (ex is UnauthorizedAccessException) return "Thư mục chứa app không cho ghi. Hãy chuyển app ra Desktop rồi thử lại.";
            if (ex is IOException) return "Lỗi khi tải hoặc ghi tệp. Bấm Thử lại.";
            if (ex is System.ComponentModel.Win32Exception) return "Windows chặn bản mới. App vẫn giữ bản hiện tại.";
            return ex.Message;
        }

        private void Post(Action action)
        {
            _ui.Post(delegate { if (!IsDisposed) action(); }, null);
        }

        private void ResetButtons(string update, string later)
        {
            _busy = false;
            _installing = false;
            _btnUpdate.Text = update;
            _btnLater.Text = later;
            _btnLater.Enabled = true;
        }

        private void ShowStatus(string text, bool error)
        {
            _status.Text = text;
            _status.Height = error ? StatusHeight * 2 - 3 : StatusHeight;   // no progress bar then, so there is room for two lines
            _status.ForeColor = error ? Color.FromArgb(255, 140, 120) : Color.FromArgb(190, 184, 210);
        }

        private void SetProgress(float value)
        {
            _progress = Math.Max(0f, Math.Min(1f, value));
            Invalidate(_bar);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Alt+F4 while the files are being swapped would hide a failure from the user.
            if (_installing && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            else _cancel = true;
            base.OnFormClosing(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            using (Pen outer = new Pen(Color.FromArgb(215, 255, 205, 90), 2f))
                g.DrawRectangle(outer, 1, 1, Width - 3, Height - 3);
            if (!_busy) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath track = UiDraw.RoundRect(_bar.X, _bar.Y, _bar.Width - 1, _bar.Height - 1, 2f))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(48, 40, 66)))
                g.FillPath(b, track);
            float w = (_bar.Width - 1) * _progress;
            if (w < 6f) return;
            using (GraphicsPath fill = UiDraw.RoundRect(_bar.X, _bar.Y, w, _bar.Height - 1, 2f))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 205, 90)))
                g.FillPath(b, fill);
        }
    }
}
