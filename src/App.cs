// Antarmuka EqWin (WinForms).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace EqWin
{
    class MainForm : Form
    {
        const int MaxBands = ApoText.MaxBands;

        // Kontrol tiap band, supaya seretan di grafik memakai jalur yang sama dengan fader.
        class StripRef { public ValueControl Gain, Q; public Action<double> SetFreq; }
        readonly List<StripRef> refs = new List<StripRef>();
        FlatBtn slot;
        Label enabledLabel;
        // Tata letak: setiap entri menaruh ulang sebagian kontrol sesuai ukuran jendela (piksel 100%).
        readonly List<Action<int, int>> layout = new List<Action<int, int>>();
        readonly List<Action<int, int>> stripLayout = new List<Action<int, int>>();
        FlatBtn maximize;
        Segmented tabs;
        FlatBtn channels;
        readonly History history = new History();
        // Spektrum langsung: hanya aktif bila sumber suara dipasang (lihat Program).
        IAudioSource audio;
        string audioDevice;
        LevelMeter meter;
        readonly Analyzer analyzer = new Analyzer();
        readonly float[] samples = new float[Analyzer.Size];
        readonly Timer frames = new Timer { Interval = 33 };
        public bool StartHidden;
        readonly string dataFile, apoDir;
        readonly Store store;
        bool loading;
        readonly Func<List<Device>> listDevices;

        readonly Timer debounce = new Timer { Interval = 120 };
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        NotifyIcon tray;

        Toggle enabled;
        Knob volume, balance;
        Pill volumeValue, boostValue, leftValue, rightValue, preampValue;
        Label status;
        FlatBtn noClip, device, preset, connect, addBand;
        Label statusTitle;
        Dot statusDot;
        readonly ToolTip tips = new ToolTip();
        ResponseGraph graph;
        Panel strips;
        List<Device> devices;
        readonly string apoInstall;
        Status current;
        System.Media.SoundPlayer player;
        int writeFailures;
        string presetName = "";

        static Font Small, Normal, Heading;

        public MainForm(string dataFile, string apoDir, string apoInstall = null, Func<List<Device>> listDevices = null)
        {
            this.apoInstall = apoInstall;
            this.listDevices = listDevices ?? Device.List;
            this.dataFile = dataFile;
            this.apoDir = apoDir;
            store = Store.Load(dataFile);
            store.Settings.Accent = Theme.UseAccent(store.Settings.Accent);

            Text = "EqWin";
            Small = Theme.MakeFont(8);
            Normal = Theme.MakeFont(9);
            Heading = Theme.MakeFont(8, true);
            AutoScaleMode = AutoScaleMode.None;
            Font = Normal;
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(Theme.S(1000), Theme.S(640));
            MinimumSize = new Size(Theme.S(1000), Theme.S(640));
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            menu.Renderer = new MenuRenderer();
            menu.Font = Theme.MakeFont(9.5f);
            menu.ShowImageMargin = false;
            Icon = AppIcon();

            devices = this.listDevices();
            BuildUi();
            LoadIntoUi();
            Relayout();
            history.Record(store.Settings.Capture());

            graph.Moved = MoveHandle;
            graph.Wheeled = (i, direction) =>
            {
                if (i < refs.Count && refs[i].Q != null) refs[i].Q.Value = refs[i].Q.Value * Math.Pow(1.15, direction);
            };
            graph.ResetRequested = i => { if (i < refs.Count && refs[i].Gain.Enabled) refs[i].Gain.Value = 0; };
            graph.RemoveRequested = i => { if (i < store.Settings.Parametric.Count) RemoveBand(store.Settings.Parametric[i]); };
            graph.AddRequested = (f, db) => InsertBand(new Band("PK", f, db, 1.41));

            frames.Tick += delegate { Frame(); };
            VisibleChanged += delegate { UpdateAudio(); };
            Disposed += delegate { frames.Dispose(); if (audio != null) audio.Stop(); };
            debounce.Tick += delegate { debounce.Stop(); Apply(); };
            FormClosing += delegate { debounce.Stop(); Apply(); StopTestSound(); SetAudioSource(null); if (tray != null) tray.Dispose(); };
            // Perangkat bisa dicabut/dipasang atau dicentang di APO saat EqWin terbuka.
            Activated += delegate { RefreshDevices(); };
            Apply();
        }

        public void SetAudioSource(IAudioSource source)
        {
            if (audio != null) audio.Stop();
            audio = source;
            audioDevice = null;
            UpdateAudio();
        }

        // Tidak menangkap apa pun saat dimatikan, disembunyikan ke tray, atau diminimize.
        void UpdateAudio()
        {
            bool wanted = audio != null && store.Settings.Spectrum && Visible && WindowState != FormWindowState.Minimized;
            if (wanted)
            {
                if (audioDevice != store.Settings.DeviceGuid)
                {
                    audioDevice = store.Settings.DeviceGuid;
                    audio.Start(audioDevice);
                }
                frames.Start();
                return;
            }
            frames.Stop();
            if (audio != null && audioDevice != null) audio.Stop();
            audioDevice = null;
            analyzer.Clear();
            ShowLevels(false);
        }

        // Satu bingkai animasi spektrum. Tidak menggambar ulang selama tetap hening.
        public void Frame()
        {
            if (audio == null) return;
            bool wasSilent = analyzer.Silent;
            float left, right;
            audio.Read(samples, out left, out right);
            analyzer.Update(samples, audio.Rate, left, right);
            bool available = audio.Available;
            if (meter.Visible != available || !wasSilent || !analyzer.Silent) ShowLevels(available);
        }

        void ShowLevels(bool available)
        {
            if (graph == null) return;
            meter.Visible = available;
            meter.Left_ = analyzer.Left;
            meter.Right_ = analyzer.Right;
            meter.Invalidate();
            graph.Spectrum = available ? analyzer.Levels : null;
            graph.Invalidate();
        }

        static Icon AppIcon()
        {
            using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream("EqWin.ico"))
                return stream == null ? SystemIcons.Application : new Icon(stream, SystemInformation.SmallIconSize);
        }

        public static string Version { get { return typeof(MainForm).Assembly.GetName().Version.ToString(3); } }

        // Minimize, maximize, dan tepi yang bisa ditarik; bingkainya sendiri disembunyikan di WndProc.
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.Style |= 0x20000 | 0x10000 | 0x40000; return p; }
        }

        public const int Edge = 6;

        // Kode WM_NCHITTEST untuk titik di tepi jendela; 0 bila bukan di tepi.
        public int EdgeAt(Point screen)
        {
            if (WindowState != FormWindowState.Normal) return 0;
            var p = new Point(screen.X - Left, screen.Y - Top);
            int e = Theme.S(Edge);
            bool left = p.X < e, right = p.X >= Width - e, top = p.Y < e, bottom = p.Y >= Height - e;
            if (top) return left ? 13 : right ? 14 : 12;
            if (bottom) return left ? 16 : right ? 17 : 15;
            return left ? 10 : right ? 11 : 0;
        }

        internal static Point PointOf(IntPtr lParam)
        {
            int v = unchecked((int)lParam.ToInt64());
            return new Point((short)(v & 0xffff), (short)((v >> 16) & 0xffff));
        }

        // Jendela tanpa bingkai harus diberi tahu agar maximize tidak menutupi taskbar.
        void LimitMaximize()
        {
            var screen = Screen.FromControl(this);
            var area = screen.WorkingArea;
            MaximizedBounds = new Rectangle(area.X - screen.Bounds.X, area.Y - screen.Bounds.Y, area.Width, area.Height);
        }

        public void ToggleMaximize()
        {
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            else
            {
                LimitMaximize();
                WindowState = FormWindowState.Maximized;
            }
        }

        FormWindowState lastState = FormWindowState.Normal;
        Size normalSize;
        bool restoring;

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (WindowState == FormWindowState.Normal && IsHandleCreated) LimitMaximize();
        }

        // Windows kadang menambahkan tinggi bilah judul pada jendela tanpa bingkai.
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Size = new Size(Theme.S(1000), Theme.S(640));
            normalSize = Size;
            CenterToScreen();
            LimitMaximize();
            // Sudut membulat Windows 11; di Windows 10 panggilan ini diabaikan.
            int round = 2;
            DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
            // Garis tepi 1 px dari Windows 11 bawaannya abu-abu; disamakan dengan garis di dalam aplikasi.
            int border = ColorTranslator.ToWin32(Theme.Line);
            DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020);
        }

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int cx, uint flags);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, int modifiers, int key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        // Ctrl+Alt+ E, PageUp, PageDown, Home, End.
        static readonly int[] HotkeyCodes = { 0x45, 0x21, 0x22, 0x24, 0x23 };
        string hotkeyProblem = "";

        void UpdateHotkeys()
        {
            if (!IsHandleCreated) return;
            hotkeyProblem = "";
            for (int i = 0; i < HotkeyCodes.Length; i++)
            {
                UnregisterHotKey(Handle, i);
                if (store.Settings.Hotkeys && !RegisterHotKey(Handle, i, 0x0001 | 0x0002, HotkeyCodes[i]))
                    hotkeyProblem = "Sebagian pintasan sudah dipakai aplikasi lain.";
            }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UpdateHotkeys(); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) Hotkey((int)m.WParam);
            // Seluruh jendela menjadi area klien: bingkai ubah-ukuran tidak digambar.
            if (m.Msg == 0x0083 && m.WParam != IntPtr.Zero) { m.Result = IntPtr.Zero; return; }
            // WM_NCACTIVATE: tanpa -1, Windows menggambar bingkai klasik abu-abu di atas area klien tiap kali fokus berpindah.
            if (m.Msg == 0x0086) m.LParam = (IntPtr)(-1);
            if (m.Msg == 0x0084)
            {
                int hit = EdgeAt(PointOf(m.LParam));
                if (hit != 0) { m.Result = (IntPtr)hit; return; }
            }
            base.WndProc(ref m);
        }

        public void Hotkey(int id)
        {
            if (id == 0) enabled.Checked = !enabled.Checked;
            else if (id == 1) volume.Value += 5;
            else if (id == 2) volume.Value -= 5;
            else if (id == 3) StepPreset(-1);
            else if (id == 4) StepPreset(1);
        }

        // Urutan sama dengan menu preset. Tanpa preset aktif, mulai dari ujung.
        public void StepPreset(int direction)
        {
            Flush();
            var all = store.PresetsFor(store.Settings.Mode);
            var match = store.Match(store.Settings, presetName);
            int at = match == null ? -1 : all.FindIndex(p => p.Name == match.Name);
            int next = at < 0 ? (direction > 0 ? 0 : all.Count - 1) : (at + direction + all.Count) % all.Count;
            ApplyPreset(all[next].Name);
            if (!Visible && tray != null) tray.ShowBalloonTip(1500, "EqWin", "Preset: " + all[next].Name, ToolTipIcon.None);
        }

        // Perubahan yang masih ditunda disimpan dulu supaya masuk riwayat.
        void Flush()
        {
            if (!debounce.Enabled) return;
            debounce.Stop();
            Apply();
        }

        public void Undo() { Flush(); Step(history.Undo()); }
        public void Redo() { Flush(); Step(history.Redo()); }

        void Step(EqState state)
        {
            if (state == null) return;
            store.Settings.Restore(state);
            presetName = "";
            LoadIntoUi();
            Apply();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == (Keys.Control | Keys.Z)) { Undo(); return true; }
            if (key == (Keys.Control | Keys.Y) || key == (Keys.Control | Keys.Shift | Keys.Z)) { Redo(); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        public void SetChannels(int index)
        {
            store.Settings.Channels = index;
            channels.Text = Settings.ChannelNames[index];
            Apply();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (StartHidden) { Hide(); Opacity = 1; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            var state = WindowState;
            // WinForms menambahkan tebal bingkai tersembunyi saat memulihkan jendela; ukuran lama diterapkan lagi.
            if (state == FormWindowState.Normal)
            {
                if (lastState != FormWindowState.Normal && !restoring && !normalSize.IsEmpty)
                {
                    restoring = true;
                    BeginInvoke((Action)delegate
                    {
                        restoring = false;
                        if (WindowState == FormWindowState.Normal) Size = normalSize;
                    });
                }
                else if (!restoring && IsHandleCreated && Visible) normalSize = Size;
            }
            lastState = state;
            if (graph != null) UpdateAudio();
            if (state == FormWindowState.Minimized) { if (tray != null) Hide(); return; }
            Relayout();
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        void Drag(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks == 2) { ToggleMaximize(); return; }
            ReleaseCapture();
            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
        }

        static void Place(Control c, int x, int y, int w, int h) { c.SetBounds(Theme.S(x), Theme.S(y), Theme.S(w), Theme.S(h)); }

        void Relayout()
        {
            if (graph == null) return;
            int w = (int)Math.Round(ClientSize.Width / Theme.Scale), h = (int)Math.Round(ClientSize.Height / Theme.Scale);
            if (w < 900 || h < 500) return;
            SuspendLayout();
            foreach (var action in layout) action(w, h);
            foreach (var action in stripLayout) action(w - 322, h - 56);
            if (maximize != null) { maximize.Glyph = WindowState == FormWindowState.Maximized ? Glyph.Restore : Glyph.Maximize; maximize.Invalidate(); }
            ResumeLayout();
            Invalidate(true);
        }

        static T Add<T>(Control parent, T c, int x, int y, int w, int h) where T : Control
        {
            c.SetBounds(Theme.S(x), Theme.S(y), Theme.S(w), Theme.S(h));
            parent.Controls.Add(c);
            return c;
        }

        static Label Text_(Control parent, string text, int x, int y, int w, int h)
        {
            return Add(parent, new Label { Text = text, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent, UseMnemonic = false }, x, y, w, h);
        }

        static Pill Box(Control parent, int x, int y, int w)
        {
            return Add(parent, new Pill { Font = Small }, x, y, w, 20);
        }

        static Label Caption(Control parent, string text, int x, int y, int w)
        {
            var l = Text_(parent, text.ToUpperInvariant(), x, y, w, 18);
            l.Font = Heading;
            l.ForeColor = Theme.Dim;
            return l;
        }

        static FlatBtn Button_(Control parent, string text, int x, int y, int w, int h, Action click)
        {
            var b = Add(parent, new FlatBtn { Text = text, AccessibleName = text, Font = Normal }, x, y, w, h);
            if (click != null) b.Click += delegate { click(); };
            return b;
        }

        FlatBtn Tool(Control parent, string text, string tip, int x, int y, int w, int h, Action click)
        {
            var b = Button_(parent, text, x, y, w, h, click);
            b.AccessibleName = tip;
            tips.SetToolTip(b, tip);
            return b;
        }

        FlatBtn Icon_(Control parent, Glyph glyph, string tip, int x, int y, int w, int h, Action click)
        {
            var b = Tool(parent, "", tip, x, y, w, h, click);
            b.Glyph = glyph;
            return b;
        }

        void BuildUi()
        {
            // Bilah judul
            var title = Add(this, new TitleBar(this), 0, 0, 1000, 46);
            title.MouseDown += Drag;
            var mark = Add(title, new LogoMark(), 14, 13, 20, 20);
            mark.MouseDown += Drag;
            var name = Text_(title, "EqWin", 40, 10, 66, 26);
            name.TextAlign = ContentAlignment.MiddleLeft;
            name.Font = Theme.MakeFont(12.5f, true);
            name.MouseDown += Drag;
            enabled = Add(title, new Toggle { AccessibleName = "Equalizer aktif" }, 118, 12, 42, 22);
            tips.SetToolTip(enabled, "Aktifkan / matikan equalizer (Ctrl+Alt+E)");
            enabledLabel = Text_(title, "", 166, 12, 90, 22);
            enabledLabel.TextAlign = ContentAlignment.MiddleLeft;
            enabledLabel.Font = Small;
            enabledLabel.ForeColor = Theme.Dim;
            meter = Add(title, new LevelMeter { AccessibleName = "Meter suara", Visible = false }, 270, 15, 192, 16);
            meter.MouseDown += Drag;
            tips.SetToolTip(meter, "Suara yang sedang diputar (kiri/kanan)");
            FlatBtn more = null;
            more = Icon_(title, Glyph.Menu, "Menu", 840, 9, 34, 28, delegate { ShowAppMenu(more); });
            var minimize = Icon_(title, Glyph.Minimize, "Minimize ke tray", 886, 9, 34, 28, delegate { WindowState = FormWindowState.Minimized; });
            maximize = Icon_(title, Glyph.Maximize, "Perbesar / pulihkan", 922, 9, 34, 28, ToggleMaximize);
            var close = Icon_(title, Glyph.Close, "Tutup", 958, 9, 34, 28, Close);
            close.HoverFill = Color.FromArgb(200, 55, 55);
            foreach (var b in new[] { more, minimize, maximize, close }) b.Fill = Color.Transparent;
            layout.Add((w, h) =>
            {
                Place(title, 0, 0, w, 46);
                Place(more, w - 160, 9, 34, 28);
                Place(minimize, w - 114, 9, 34, 28);
                Place(maximize, w - 78, 9, 34, 28);
                Place(close, w - 42, 9, 34, 28);
            });

            // Kolom kiri
            var vol = Add(this, new Card(), 8, 48, 145, 152);
            Caption(vol, "Volume", 0, 10, 145);
            volume = Add(vol, new Knob { Min = 0, Max = 200, Default = 100, Step = 1, WarnAbove = 100, AccessibleName = "Volume" }, 40, 32, 66, 66);
            tips.SetToolTip(volume, "Seret atas/bawah. Klik ganda = 100%");
            Text_(vol, "Volume", 8, 102, 62, 18).Font = Small;
            Text_(vol, "Boost", 75, 102, 62, 18).Font = Small;
            volumeValue = Box(vol, 14, 122, 52);
            boostValue = Box(vol, 79, 122, 52);

            var bal = Add(this, new Card(), 161, 48, 145, 152);
            Caption(bal, "Balance", 0, 10, 145);
            balance = Add(bal, new Knob { Min = -100, Max = 100, Default = 0, Step = 1, AccessibleName = "Balance" }, 40, 32, 66, 66);
            tips.SetToolTip(balance, "Seret atas/bawah. Klik ganda = tengah");
            Text_(bal, "Kiri", 8, 102, 62, 18).Font = Small;
            Text_(bal, "Kanan", 75, 102, 62, 18).Font = Small;
            leftValue = Box(bal, 14, 122, 52);
            rightValue = Box(bal, 79, 122, 52);

            var pre = Add(this, new Card(), 8, 208, 298, 72);
            Caption(pre, "Preamp", 0, 10, 298);
            noClip = Button_(pre, "", 14, 36, 22, 22, null);
            noClip.Icon = "check";
            noClip.AccessibleName = "Cegah clipping";
            noClip.Click += delegate { noClip.Checked = !noClip.Checked; noClip.Invalidate(); Changed(); };
            tips.SetToolTip(noClip, "Turunkan preamp otomatis supaya penguatan EQ tidak membuat suara pecah");
            Add(pre, new Label { Text = "Cegah clipping (otomatis)", TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent }, 42, 36, 170, 22);
            preampValue = Box(pre, 218, 37, 66);

            var output = Add(this, new Card(), 8, 288, 298, 108);
            Caption(output, "Perangkat output", 0, 10, 298);
            device = Button_(output, "", 12, 34, 274, 32, PickDevice);
            device.Icon = "down";
            device.AccessibleName = "Perangkat output";
            tips.SetToolTip(device, "Perangkat output yang dikenai EQ");
            channels = Button_(output, "", 12, 70, 134, 28, null);
            channels.Click += delegate { ShowMenu(channels, Settings.ChannelNames, store.Settings.Channels, SetChannels); };
            channels.Icon = "down";
            channels.Font = Small;
            channels.AccessibleName = "Saluran suara";
            tips.SetToolTip(channels, "Stereo, gabungkan jadi mono, atau tukar kiri dan kanan");
            var sound = Button_(output, "Pengaturan suara", 152, 70, 134, 28, delegate { Open("ms-settings:sound"); });
            tips.SetToolTip(sound, "Buka pengaturan suara Windows");
            sound.Fill = Color.Transparent;
            sound.ForeColor = Theme.Dim;
            sound.Font = Small;

            var info = Add(this, new Card(), 8, 404, 298, 228);
            Caption(info, "Status", 0, 10, 298);
            statusDot = Add(info, new Dot { AccessibleName = "Indikator status" }, 14, 40, 28, 28);
            statusTitle = Text_(info, "", 50, 42, 236, 24);
            statusTitle.TextAlign = ContentAlignment.MiddleLeft;
            statusTitle.Font = Theme.MakeFont(11.5f, true);
            status = Text_(info, "", 17, 80, 264, 92);
            status.TextAlign = ContentAlignment.TopLeft;
            status.ForeColor = Theme.Dim;
            connect = Button_(info, "", 14, 180, 270, 34, Connect);
            connect.Primary = true;
            connect.Font = Theme.MakeFont(9.5f, true);
            layout.Add((w, h) =>
            {
                Place(info, 8, 404, 298, h - 412);
                Place(connect, 14, h - 412 - 48, 270, 34);
            });

            // Kolom kanan
            var eq = Add(this, new Card(), 314, 48, 678, 584);
            tabs = Add(eq, new Segmented { Items = new[] { "Basic", "Advanced", "Expert" }, Font = Theme.MakeFont(9.5f, true), AccessibleName = "Mode EQ" }, 189, 10, 300, 32);
            tabs.Picked = i => SetMode((EqMode)i);
            var delete = Icon_(eq, Glyph.Trash, "Hapus preset", 8, 50, 34, 30, DeletePreset);
            preset = Button_(eq, "", 48, 50, 492, 30, PickPreset);
            preset.Icon = "down";
            tips.SetToolTip(preset, "Pilih preset");
            var keep = Icon_(eq, Glyph.Save, "Simpan sebagai preset", 546, 50, 34, 30, SavePreset);
            var reset = Icon_(eq, Glyph.Reset, "Reset EQ", 586, 50, 34, 30, ResetEq);
            slot = Tool(eq, "A", "Bandingkan dua setelan EQ (A/B)", 626, 50, 44, 30, SwapSlot);
            slot.Font = Theme.MakeFont(10, true);
            graph = Add(eq, new ResponseGraph { Font = Theme.MakeFont(7), AccessibleName = "Grafik respons" }, 8, 86, 662, 176);
            tips.SetToolTip(graph, "Seret titik untuk mengubah EQ. Klik ganda titik = reset.\nExpert: klik ganda tempat kosong = tambah band, roda mouse = Q, klik kanan = hapus.");
            tips.AutoPopDelay = 8000;
            strips = Add(eq, new Panel { AutoScroll = true, BackColor = Theme.Panel }, 8, 268, 662, 282);
            addBand = Button_(eq, "+ Tambah band", 8, 548, 662, 28, AddBand);
            layout.Add((w, h) =>
            {
                int ew = w - 322, eh = h - 56;
                Place(eq, 314, 48, ew, eh);
                Place(tabs, (ew - 300) / 2, 10, 300, 32);
                Place(delete, 8, 50, 34, 30);
                Place(preset, 48, 50, ew - 186, 30);
                Place(keep, ew - 132, 50, 34, 30);
                Place(reset, ew - 92, 50, 34, 30);
                Place(slot, ew - 52, 50, 44, 30);
                PlaceGraph(ew, eh);
                Place(addBand, 8, eh - 36, ew - 16, 28);
            });

            enabled.CheckedChanged += delegate { Changed(); };
            volume.ValueChanged += delegate { Changed(); };
            balance.ValueChanged += delegate { Changed(); };

            var trayMenu = new ContextMenuStrip { Renderer = menu.Renderer, ShowImageMargin = false, Font = menu.Font };
            var trayPresets = new ToolStripMenuItem("Preset");
            StyleSubmenu(trayPresets);
            trayMenu.Opening += delegate
            {
                trayPresets.DropDownItems.Clear();
                FillPresets(trayPresets.DropDownItems, ApplyPreset);
            };
            trayPresets.DropDownItems.Add("-");
            trayPresets.ForeColor = Theme.Text;
            foreach (var item in new[] {
                trayMenu.Items.Add("Buka EqWin", null, delegate { Restore(); }),
                trayMenu.Items.Add("Aktif / nonaktif", null, delegate { enabled.Checked = !enabled.Checked; }),
                trayMenu.Items.Add("Keluar", null, delegate { Close(); }) })
                item.ForeColor = Theme.Text;
            trayMenu.Items.Insert(2, trayPresets);
            tray = new NotifyIcon { Icon = Icon, Text = "EqWin", Visible = true, ContextMenuStrip = trayMenu };
            tray.DoubleClick += delegate { Restore(); };
        }

        // Expert memakai strip setinggi tetap; mode lain berbagi ruang dengan grafik.
        void PlaceGraph(int ew, int eh)
        {
            bool expert = store.Settings.Mode == EqMode.Parametric;
            int graphHeight = expert ? eh - 416 : Math.Max(200, (int)((eh - 100) * 0.44));
            int top = 92 + graphHeight;
            stripHeight = expert ? 264 : eh - 8 - top;
            Place(graph, 8, 86, ew - 16, graphHeight);
            Place(strips, 8, top, ew - 16, expert ? 282 : stripHeight);
        }

        void ShowAppMenu(Control anchor)
        {
            Flush();
            var s = store.Settings;
            var items = new List<string>();
            var actions = new List<Action>();
            var ticks = new List<int>();
            Action<string, Action, bool> add = (text, action, ticked) =>
            {
                if (ticked) ticks.Add(items.Count);
                items.Add(text);
                actions.Add(action);
            };
            Action separator = () => add("-", null, false);

            if (history.CanUndo) add("Urungkan   (Ctrl+Z)", Undo, false);
            if (history.CanRedo) add("Ulangi   (Ctrl+Y)", Redo, false);
            if (items.Count > 0) separator();
            add("Cari profil AutoEq (online)...", () => AutoEqSearch(anchor), false);
            add("Impor EQ (AutoEq / Equalizer APO)...", ImportDialog, false);
            add("Ekspor EQ...", ExportDialog, false);
            separator();
            add("Jalan saat Windows menyala", () => Startup.Enabled = !Startup.Enabled, Startup.Enabled);
            add("Pintasan keyboard global", () => { s.Hotkeys = !s.Hotkeys; UpdateHotkeys(); Apply(); }, s.Hotkeys);
            add("Spektrum suara langsung", () => { s.Spectrum = !s.Spectrum; UpdateAudio(); Apply(); }, s.Spectrum);
            separator();
            add(PlayingTestSound ? "Hentikan suara uji" : "Putar suara uji (kecilkan volume dulu)", ToggleTestSound, false);
            add("Pengaturan suara Windows", () => Open("ms-settings:sound"), false);
            separator();
            add("Warna aksen...", () => ShowMenu(anchor, Theme.AccentNames, -1, SetAccent, new[] { s.Accent }), false);
            add("Tentang EqWin", About, false);

            // Ditunda supaya menu tertutup dulu sebelum dialog muncul.
            ShowMenu(anchor, items.ToArray(), -1, n => BeginInvoke(actions[n]), ticks);
        }

        public void SetAccent(int index)
        {
            store.Settings.Accent = Theme.UseAccent(index);
            LoadIntoUi();
            Invalidate(true);
            Apply();
        }

        // Unduhan hanya terjadi atas permintaan pengguna; indeks disimpan agar pencarian berikutnya tanpa internet.
        static string Fetch(string url)
        {
            System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; // TLS 1.2
            using (var web = new System.Net.WebClient { Encoding = System.Text.Encoding.UTF8 }) return web.DownloadString(url);
        }

        void AutoEqSearch(Control anchor)
        {
            var query = Dialogs.Ask(this, "Cari profil AutoEq (misal: HD 650)", "");
            if (string.IsNullOrEmpty(query)) return;
            var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EqWin", "autoeq-index.md");
            Cursor = Cursors.WaitCursor;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string index = null, error = null;
                try
                {
                    if (File.Exists(cache) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(cache)).TotalDays < 30) index = File.ReadAllText(cache);
                    else
                    {
                        try { index = Fetch(AutoEq.IndexUrl); Directory.CreateDirectory(Path.GetDirectoryName(cache)); File.WriteAllText(cache, index); }
                        catch (System.Net.WebException) { if (File.Exists(cache)) index = File.ReadAllText(cache); else throw; }
                    }
                }
                catch (Exception ex) { if (!(ex is System.Net.WebException || ex is IOException || ex is UnauthorizedAccessException)) throw; error = ex.Message; }
                BeginInvoke((Action)(() =>
                {
                    Cursor = Cursors.Default;
                    if (index == null) { Dialogs.Show(this, "Cari AutoEq", "Tidak bisa mengambil daftar AutoEq: " + error); return; }
                    var results = AutoEq.Search(index, query, 15);
                    if (results.Count == 0) { Dialogs.Show(this, "Cari AutoEq", "Tidak ada profil untuk \"" + query + "\"."); return; }
                    ShowMenu(anchor, results.ConvertAll(r => r.ToString()).ToArray(), -1, n => BeginInvoke((Action)(() => ImportAutoEq(results[n]))));
                }));
            });
        }

        void ImportAutoEq(AutoEq.Item item)
        {
            Cursor = Cursors.WaitCursor;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string text = null, error = null;
                try { text = Fetch(item.Url); }
                catch (System.Net.WebException ex) { error = ex.Message; }
                BeginInvoke((Action)(() =>
                {
                    Cursor = Cursors.Default;
                    int skipped;
                    var bands = text == null ? new List<Band>() : ApoText.Parse(text, out skipped);
                    if (bands.Count == 0) { Dialogs.Show(this, "Cari AutoEq", "Profil " + item.Name + " tidak bisa diambil" + (error != null ? ": " + error : ".")); return; }
                    if (store.Settings.Parametric.Count > 0 && Dialogs.Show(this, "Cari AutoEq", "Band Expert yang ada akan diganti oleh " + item.Name + ".", "Ganti", "Batal") != 0) return;
                    Import(bands);
                }));
            });
        }

        void ImportDialog()
        {
            using (var open = new OpenFileDialog { Filter = "Berkas EQ (*.txt)|*.txt|Semua berkas|*.*", Title = "Impor EQ" })
            {
                if (open.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(open.FileName).Length > 1000000) throw new IOException("Berkas terlalu besar untuk berkas EQ.");
                    int skipped;
                    var text = File.ReadAllText(open.FileName);
                    var bands = ApoText.Parse(text, out skipped);
                    if (bands.Count == 0)
                    {
                        var graphic = ApoText.ParseGraphic(text);
                        if (graphic == null)
                        {
                            Dialogs.Show(this, "Impor EQ", "Tidak ada filter yang bisa dipakai. EqWin membaca baris \"Filter ...\" (ParametricEQ) dan \"GraphicEQ: ...\".");
                            return;
                        }
                        ImportGraphic(graphic);
                        Dialogs.Show(this, "Impor EQ", "GraphicEQ dicuplik ke 10 band mode Advanced, jadi detail di antara band hilang.");
                        return;
                    }
                    if (store.Settings.Parametric.Count > 0 && Dialogs.Show(this, "Impor EQ", "Band Expert yang ada akan diganti.", "Ganti", "Batal") != 0) return;
                    Import(bands);
                    if (skipped > 0) Dialogs.Show(this, "Impor EQ", bands.Count + " band diimpor, " + skipped + " baris dilewati karena tidak didukung.");
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                    Dialogs.Show(this, "Gagal mengimpor", ex.Message);
                }
            }
        }

        public void ImportGraphic(double[] gains)
        {
            store.Settings.Mode = EqMode.Advanced;
            store.Settings.Advanced = gains;
            presetName = "";
            LoadIntoUi();
            Apply();
        }

        public void Import(List<Band> bands)
        {
            store.Settings.Mode = EqMode.Parametric;
            store.Settings.Parametric = bands;
            presetName = "";
            LoadIntoUi();
            Apply();
        }

        void ExportDialog()
        {
            using (var save = new SaveFileDialog { Filter = "Berkas EQ (*.txt)|*.txt", FileName = "EqWin ParametricEQ.txt", Title = "Ekspor EQ" })
            {
                if (save.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(save.FileName, ApoText.Export(store.Settings)); }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                    Dialogs.Show(this, "Gagal mengekspor", ex.Message);
                }
            }
        }

        public void SwapSlot()
        {
            Flush();
            store.Settings.SwapSlot();
            history.Clear();
            presetName = "";
            LoadIntoUi();
            Apply();
        }

        void InsertBand(Band band)
        {
            var bands = store.Settings.Parametric;
            if (store.Settings.Mode != EqMode.Parametric || bands.Count >= MaxBands) return;
            bands.Add(band);
            BuildStrips();
            strips.ScrollControlIntoView(strips.Controls[strips.Controls.Count - 1]);
            Changed();
        }

        void MoveHandle(int i, double freq, double gain)
        {
            if (i >= refs.Count) return;
            if (refs[i].SetFreq != null) refs[i].SetFreq(freq);
            if (refs[i].Gain.Enabled) refs[i].Gain.Value = gain;
        }

        List<Handle> Handles()
        {
            var s = store.Settings;
            var list = new List<Handle>();
            if (s.Mode == EqMode.Basic)
            {
                var freqs = new[] { 100.0, 1000, 8000 };
                for (int i = 0; i < 3; i++) list.Add(new Handle { Freq = freqs[i], Gain = s.Basic[i], MoveGain = true, Enabled = true });
            }
            else if (s.Mode == EqMode.Advanced)
            {
                for (int i = 0; i < Dsp.AdvancedFreqs.Length; i++)
                    list.Add(new Handle { Freq = Dsp.AdvancedFreqs[i], Gain = s.Advanced[i], MoveGain = true, Enabled = true });
            }
            else
            {
                foreach (var b in s.Parametric)
                    list.Add(new Handle { Freq = Dsp.Clamp(b.Freq, 20, 20000), Gain = Dsp.UsesGain(b.Type) ? b.Gain : 0, MoveFreq = true, MoveGain = Dsp.UsesGain(b.Type), Enabled = b.Enabled });
            }
            return list;
        }

        void About()
        {
            var keys = "Ctrl+Alt+E: aktif/nonaktif\nCtrl+Alt+PageUp / PageDown: volume\nCtrl+Alt+Home / End: preset sebelumnya / berikutnya\nCtrl+Z / Ctrl+Y: urungkan / ulangi\n" + (hotkeyProblem.Length > 0 ? hotkeyProblem + "\n" : "") + "\n";
            Dialogs.Show(this, "Tentang EqWin",
                "Versi " + Version + "\nEqualizer suara sistem untuk Windows.\n\n" +
                "Pengolahan suara oleh Equalizer APO (GPL v2 atau lebih baru), karya Jonas Thedering.\n" +
                "EqWin tidak berafiliasi dengan eqMac/Bitgapp.\n\n" + keys +
                "Pengaturan: " + dataFile);
        }

        public void Restore() { Show(); WindowState = FormWindowState.Normal; Activate(); }

        // Strip band dibangun ulang saat mode atau jumlah band berubah.
        void BuildStrips()
        {
            var s = store.Settings;
            var old = new Control[strips.Controls.Count];
            strips.Controls.CopyTo(old, 0);
            strips.AutoScrollPosition = Point.Empty;
            strips.Controls.Clear();
            foreach (var c in old) { ForgetTips(c); c.Dispose(); }
            refs.Clear();
            stripLayout.Clear();

            int ew = (int)Math.Round(ClientSize.Width / Theme.Scale) - 322, eh = (int)Math.Round(ClientSize.Height / Theme.Scale) - 56;
            PlaceGraph(ew, eh);

            if (s.Mode == EqMode.Basic)
            {
                var names = new[] { "Bass", "Mid", "Treble" };
                for (int i = 0; i < 3; i++)
                {
                    int index = i;
                    var card = Strip(i * 222, 218);
                    var heading = Text_(card, names[i], 0, 20, 218, 24);
                    heading.Font = Theme.MakeFont(11.5f, true);
                    var detail = Text_(card, new[] { "Low shelf  ·  100 Hz", "Peak  ·  1 kHz", "High shelf  ·  8 kHz" }[i], 0, 44, 218, 18);
                    detail.Font = Small;
                    detail.ForeColor = Theme.Dim;
                    var knob = Add(card, new Knob { Min = -Dsp.MaxGain, Max = Dsp.MaxGain, Step = 0.5, AccessibleName = names[i] }, 39, 70, 140, 140);
                    var value = Box(card, 70, 224, 78);
                    value.Fill = Theme.Raised;
                    stripLayout.Add((cw, ch) =>
                    {
                        int width = (cw - 28) / 3, size = Math.Max(90, Math.Min(Math.Min(width - 40, stripHeight - 118), 220));
                        Place(card, index * (width + 6), 0, width, stripHeight);
                        Place(heading, 0, 16, width, 24);
                        Place(detail, 0, 40, width, 18);
                        Place(knob, (width - size) / 2, 62 + (stripHeight - 104 - size) / 2, size, size);
                        Place(value, (width - 78) / 2, stripHeight - 34, 78, 20);
                    });
                    knob.Value = s.Basic[i];
                    refs.Add(new StripRef { Gain = knob });
                    value.Text = Db(s.Basic[i]);
                    knob.ValueChanged += delegate { s.Basic[index] = Math.Round(knob.Value * 10) / 10; value.Text = Db(s.Basic[index]); Changed(); };
                }
            }
            else if (s.Mode == EqMode.Advanced)
            {
                for (int i = 0; i < Dsp.AdvancedFreqs.Length; i++)
                {
                    int index = i;
                    var card = Strip(i * 66 + 2, 62);
                    var freq = Box(card, 5, 8, 52);
                    freq.ForeColor = Theme.Dim;
                    freq.Text = Hz(Dsp.AdvancedFreqs[i]);
                    var fader = Add(card, new Fader { Min = -Dsp.MaxGain, Max = Dsp.MaxGain, Step = 0.5, AccessibleName = freq.Text }, 10, 32, 42, stripHeight - 68);
                    var value = Box(card, 5, stripHeight - 30, 52);
                    stripLayout.Add((cw, ch) =>
                    {
                        int width = (cw - 16 - 36) / 10;
                        Place(card, index * (width + 4) + 2, 0, width, stripHeight);
                        Place(freq, (width - 52) / 2, 8, 52, 20);
                        Place(fader, (width - 42) / 2, 32, 42, stripHeight - 68);
                        Place(value, (width - 52) / 2, stripHeight - 30, 52, 20);
                    });
                    fader.Value = s.Advanced[i];
                    refs.Add(new StripRef { Gain = fader });
                    value.Text = Db(s.Advanced[i]);
                    fader.ValueChanged += delegate { s.Advanced[index] = fader.Value; value.Text = Db(fader.Value); Changed(); };
                }
            }
            else
            {
                for (int i = 0; i < s.Parametric.Count; i++) BuildExpertStrip(s.Parametric[i], i);
                if (s.Parametric.Count == 0)
                {
                    var empty = Text_(strips, "Belum ada band. Klik \"+ Tambah band\" atau klik ganda pada grafik.", 0, 100, 662, 30);
                    empty.ForeColor = Theme.Dim;
                    stripLayout.Add((cw, ch) => Place(empty, 0, 100, cw - 16, 30));
                }
            }
            addBand.Visible = s.Mode == EqMode.Parametric;
            foreach (var action in stripLayout) action(ew, eh);
        }

        void ForgetTips(Control c)
        {
            tips.SetToolTip(c, null);
            foreach (Control child in c.Controls) ForgetTips(child);
        }

        int stripHeight = 264;

        Card Strip(int x, int width)
        {
            return Add(strips, new Card { Outer = Theme.Panel, BackColor = Theme.Field, Border = false }, x, 0, width, stripHeight);
        }

        void BuildExpertStrip(Band band, int i)
        {
            var card = Strip(i * 66 + 2, 62);
            var on = Button_(card, "", 21, 3, 21, 21, null);
            on.Icon = "check";
            on.Checked = band.Enabled;
            on.Swatch = Theme.Band((int)(Math.Log10(Dsp.Clamp(band.Freq, 20, 20000) / 20.0) / 3 * 9.99));
            on.AccessibleName = "Band " + (i + 1) + " aktif";
            on.Click += delegate { band.Enabled = on.Checked = !on.Checked; on.Invalidate(); Changed(); };

            var type = Button_(card, band.Type, 4, 27, 54, 18, null);
            type.Font = Small;
            var freq = Button_(card, Hz(band.Freq), 4, 47, 54, 18, null);
            freq.Font = Small;
            var fader = Add(card, new Fader { Min = -Dsp.MaxGain, Max = Dsp.MaxGain, Step = 0.5, AccessibleName = "Gain" }, 10, 66, 42, 108);
            var gain = Box(card, 4, 175, 54);
            var q = Add(card, new Knob { Min = 0.1, Max = 30, Default = 1.41, Step = 0.1, Logarithmic = true, AccessibleName = "Q" }, 12, 196, 38, 38);
            var qText = Button_(card, "", 4, 238, 34, 18, null);
            qText.Font = Small;
            var remove = Button_(card, "–", 40, 238, 18, 18, delegate { RemoveBand(band); });
            remove.AccessibleName = "Hapus band " + (i + 1);
            tips.SetToolTip(type, "Jenis filter");
            tips.SetToolTip(freq, "Frekuensi (klik untuk mengetik)");
            tips.SetToolTip(qText, "Q (klik untuk mengetik)");
            tips.SetToolTip(remove, "Hapus band");

            fader.Value = band.Gain;
            q.Value = band.Q;
            fader.Enabled = Dsp.UsesGain(band.Type);
            gain.Text = fader.Enabled ? Db(band.Gain) : "-";
            qText.Text = Num(band.Q);

            fader.ValueChanged += delegate { band.Gain = fader.Value; gain.Text = Db(band.Gain); Changed(); };
            q.ValueChanged += delegate { band.Q = Math.Round(q.Value * 100) / 100; qText.Text = Num(band.Q); Changed(); };
            type.Click += delegate
            {
                var names = new Dictionary<string, string> { { "PK", "Peak" }, { "LSC", "Low shelf" }, { "HSC", "High shelf" }, { "LPQ", "Low pass" }, { "HPQ", "High pass" }, { "NO", "Notch" } };
                ShowMenu(type, Array.ConvertAll(Dsp.Types, t => names[t]), Array.IndexOf(Dsp.Types, band.Type), n =>
                {
                    band.Type = Dsp.Types[n];
                    type.Text = band.Type;
                    fader.Enabled = Dsp.UsesGain(band.Type);
                    gain.Text = fader.Enabled ? Db(band.Gain) : "-";
                    Changed();
                });
            };
            Action<double> setFreq = v =>
            {
                band.Freq = Dsp.Clamp(v, 20, 20000);
                freq.Text = Hz(band.Freq);
                on.Swatch = Theme.Band((int)(Math.Log10(band.Freq / 20.0) / 3 * 9.99));
                on.Invalidate();
                Changed();
            };
            freq.Click += delegate { setFreq(AskNumber("Frekuensi (Hz)", band.Freq, 20, 20000)); };
            refs.Add(new StripRef { Gain = fader, Q = q, SetFreq = setFreq });
            qText.Click += delegate { q.Value = AskNumber("Q (0,1 - 30)", band.Q, 0.1, 30); };
        }

        // Menerima koma maupun titik sebagai desimal.
        double AskNumber(string title, double current, double lo, double hi)
        {
            var text = Dialogs.Ask(this, title, Num(current));
            double v;
            if (text != null && double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                return Dsp.Clamp(v, lo, hi);
            return current;
        }

        static string Num(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
        static string Db(double v) { return v.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + " dB"; }
        static string Hz(double v) { return v >= 1000 ? Num(v / 1000) + "kHz" : Num(Math.Round(v)) + "Hz"; }

        // "-" menjadi garis pemisah. Indeks yang dikirim ke pick mengikuti array items.
        void ShowMenu(Control anchor, string[] items, int current, Action<int> pick, ICollection<int> ticks = null)
        {
            menu.Items.Clear();
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == "-") { menu.Items.Add(new ToolStripSeparator()); continue; }
                int index = i;
                var item = new ToolStripMenuItem(items[i].Replace("&", "&&"), null, delegate { pick(index); });
                item.ForeColor = i == current ? Theme.Accent : Theme.Text;
                item.Checked = ticks != null && ticks.Contains(i);
                item.Padding = new Padding(Theme.S(4), Theme.S(4), Theme.S(28), Theme.S(4));
                menu.Items.Add(item);
            }
            menu.MinimumSize = new Size(anchor.Width > Theme.S(150) ? anchor.Width : 0, 0);
            menu.Show(anchor, new Point(0, anchor.Height + Theme.S(3)));
        }

        // Perangkat terpilih yang dicabut tetap disebut, bukan diam-diam diganti "Semua perangkat".
        string DeviceLabel()
        {
            var guid = store.Settings.DeviceGuid;
            if (guid.Length == 0) return "Semua perangkat";
            var found = devices.Find(d => d.Guid.Equals(guid, StringComparison.OrdinalIgnoreCase));
            return found != null ? found.Name : "Perangkat terpilih (tidak tersambung)";
        }

        public void RefreshDevices()
        {
            devices = this.listDevices();
            device.Text = DeviceLabel();
            ShowStatus();
        }

        void PickDevice()
        {
            RefreshDevices();
            var guids = new List<string> { "" };
            var names = new List<string> { "Semua perangkat" };
            foreach (var d in devices)
            {
                guids.Add(d.Guid);
                names.Add(d.Name + (apoDir != null && !d.HasApo ? "  (APO belum aktif)" : ""));
            }
            int selected = guids.FindIndex(g => g.Equals(store.Settings.DeviceGuid, StringComparison.OrdinalIgnoreCase));
            ShowMenu(device, names.ToArray(), selected, n =>
            {
                store.Settings.DeviceGuid = guids[n];
                device.Text = DeviceLabel();
                UpdateAudio();
                Changed();
            });
        }

        public bool PlayingTestSound { get { return player != null; } }

        void ToggleTestSound()
        {
            if (player != null) { StopTestSound(); return; }
            try
            {
                player = new System.Media.SoundPlayer(new MemoryStream(TestSound.Wav()));
                player.PlayLooping();
            }
            catch (InvalidOperationException ex)
            {
                player = null;
                Dialogs.Show(this, "Suara uji", ex.Message);
            }
        }

        void StopTestSound()
        {
            if (player == null) return;
            player.Stop();
            player.Dispose();
            player = null;
        }

        void SetMode(EqMode mode)
        {
            if (store.Settings.Mode == mode) return;
            store.Settings.Mode = mode;
            presetName = "";
            LoadIntoUi();
            Changed();
        }

        void AddBand()
        {
            InsertBand(new Band());
        }

        void RemoveBand(Band band)
        {
            // Ditunda: strip pemilik tombol ini ikut dibuang saat dibangun ulang.
            BeginInvoke((Action)delegate { store.Settings.Parametric.Remove(band); BuildStrips(); Changed(); });
        }

        void LoadIntoUi()
        {
            loading = true;
            var s = store.Settings;
            enabled.Checked = s.Enabled;
            noClip.Checked = s.PreventClipping;
            noClip.Invalidate();
            volume.Value = s.Volume;
            balance.Value = s.Balance;
            device.Text = DeviceLabel();
            channels.Text = Settings.ChannelNames[s.Channels];
            var curve = graph.Samples();
            var previous = refs.ConvertAll(r => r.Gain.Value);
            bool sameShape = tabs.Selected == (int)s.Mode;
            tabs.Selected = (int)s.Mode;
            BuildStrips();
            UpdateLabels();
            graph.Morph(curve);
            if (sameShape && previous.Count == refs.Count)
                for (int i = 0; i < refs.Count; i++) refs[i].Gain.Glide(previous[i]);
            loading = false;
        }

        void Changed()
        {
            if (loading) return;
            var s = store.Settings;
            s.Enabled = enabled.Checked;
            s.PreventClipping = noClip.Checked;
            s.Volume = Math.Round(volume.Value);
            s.Balance = Math.Round(balance.Value);
            UpdateLabels();
            debounce.Stop();
            debounce.Start();
        }

        void UpdateLabels()
        {
            var s = store.Settings;
            var match = store.Match(s, presetName);
            if (match != null) presetName = match.Name;
            preset.Text = match != null ? match.Name : presetName.Length > 0 ? presetName + "  (diubah)" : "Pilih preset";
            volumeValue.Text = Math.Min(100, s.Volume) + "%";
            boostValue.Text = Math.Max(0, s.Volume - 100) + "%";
            boostValue.ForeColor = s.Volume > 100 ? Theme.Warn : Theme.Text;
            leftValue.Text = (s.Balance > 0 ? 100 - s.Balance : 100) + "%";
            rightValue.Text = (s.Balance < 0 ? 100 + s.Balance : 100) + "%";
            preampValue.Text = Db(s.Enabled ? ApoConfig.PreampDb(s) : 0);
            graph.Bands = Dsp.ActiveBands(s);
            graph.Handles = Handles();
            graph.CanAdd = s.Mode == EqMode.Parametric;
            enabledLabel.Text = s.Enabled ? "EQ aktif" : "EQ mati";
            slot.Text = s.SlotB ? "B" : "A";
            slot.ForeColor = s.SlotB ? Theme.Amber : Theme.Accent;
            graph.Active = s.Enabled;
            graph.Invalidate();
        }

        // Menyimpan pengaturan dan menulis konfigurasi Equalizer APO.
        void Apply()
        {
            UpdateLabels();
            history.Record(store.Settings.Capture());
            try
            {
                store.Save(dataFile);
                if (apoDir != null) Files.WriteAtomic(Path.Combine(apoDir, ApoConfig.FileName), ApoConfig.Build(store.Settings));
                writeFailures = 0;
                ShowStatus();
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                SetStatus(Theme.Warn, "Gagal menulis file", ex.Message, null);
                // APO atau antivirus bisa sesaat memegang file; coba lagi beberapa kali.
                if (++writeFailures <= 5) debounce.Start();
            }
        }

        void ShowStatus()
        {
            current = Status.Diagnose(apoDir != null, apoDir != null && ApoConfig.IsConnected(apoDir), store.Settings, devices);
            var color = current.Level == Level.Good ? Theme.Accent : current.Level == Level.Warning ? Theme.Amber :
                        current.Level == Level.Error ? Theme.Warn : Theme.Dim;
            var button = current.Fix == Fix.GetApo ? "Unduh APO" : current.Fix == Fix.Connect ? "Hubungkan" :
                         current.Fix == Fix.ChooseDevices && apoInstall != null ? "Pilih perangkat" : null;
            SetStatus(color, current.Title, current.Text, button);
        }

        void SetStatus(Color color, string title, string text, string button)
        {
            statusDot.ForeColor = color;
            statusTitle.Text = title;
            status.Text = text;
            connect.Text = button ?? "";
            connect.Visible = button != null;
        }

        void Connect()
        {
            if (apoDir == null) { Open("https://sourceforge.net/projects/equalizerapo/"); return; }
            if (current != null && current.Fix == Fix.ChooseDevices) { Open(Path.Combine(apoInstall, "DeviceSelector.exe")); return; }
            try
            {
                bool disable = false;
                if (ApoConfig.HasOtherActiveLines(apoDir))
                {
                    var answer = Dialogs.Show(this, "Hubungkan EqWin",
                        "config.txt Equalizer APO sudah berisi pengaturan lain, yang akan bertumpuk dengan EqWin.\n\n" +
                        "File asli dicadangkan sebagai config.txt.sebelum-eqwin.",
                        "Nonaktifkan yang lain", "Biarkan aktif", "Batal");
                    if (answer == 2) return;
                    disable = answer == 0;
                }
                ApoConfig.Connect(apoDir, disable);
                Apply();
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                Dialogs.Show(this, "Gagal menghubungkan", ex.Message);
            }
        }

        static void Open(string target)
        {
            try { Process.Start(target); }
            catch (System.ComponentModel.Win32Exception ex) { Dialogs.Show(null, "Tidak bisa membuka", ex.Message + "\n" + target); }
        }

        Preset Find(string name)
        {
            return store.PresetsFor(store.Settings.Mode).Find(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        void PickPreset()
        {
            menu.Items.Clear();
            FillPresets(menu.Items, ApplyPreset);
            menu.MinimumSize = new Size(Theme.S(220), 0);
            menu.Show(preset, new Point(0, preset.Height + Theme.S(3)));
        }

        void StyleSubmenu(ToolStripMenuItem item)
        {
            var drop = (ToolStripDropDownMenu)item.DropDown;
            drop.Renderer = menu.Renderer;
            drop.ShowImageMargin = false;
            drop.Font = menu.Font;
        }

        ToolStripMenuItem MenuItem(string text, bool current)
        {
            return new ToolStripMenuItem(text.Replace("&", "&&"))
            {
                ForeColor = current ? Theme.Accent : Theme.Text,
                Padding = new Padding(Theme.S(4), Theme.S(4), Theme.S(28), Theme.S(4)),
            };
        }

        // Preset bawaan per kategori, lalu milik pengguna setelah garis pemisah.
        public void FillPresets(ToolStripItemCollection items, Action<string> pick)
        {
            var groups = new Dictionary<string, ToolStripMenuItem>();
            bool separated = false;
            foreach (var p in store.PresetsFor(store.Settings.Mode))
            {
                var name = p.Name;
                bool current = name == presetName, own = store.Presets.Contains(p);
                var item = MenuItem(name, current);
                item.Click += delegate { pick(name); };
                if (own)
                {
                    if (!separated) { items.Add(new ToolStripSeparator()); separated = true; }
                    items.Add(item);
                }
                else if (string.IsNullOrEmpty(p.Category)) items.Add(item);
                else
                {
                    ToolStripMenuItem group;
                    if (!groups.TryGetValue(p.Category, out group))
                    {
                        groups[p.Category] = group = MenuItem(p.Category, false);
                        StyleSubmenu(group);
                        items.Add(group);
                    }
                    if (current) group.ForeColor = Theme.Accent;
                    group.DropDownItems.Add(item);
                }
            }
        }

        void SavePreset()
        {
            var name = Dialogs.Ask(this, "Nama preset", presetName);
            if (string.IsNullOrEmpty(name)) return;
            var s = store.Settings;
            var p = new Preset { Name = name, Mode = s.Mode };
            if (s.Mode == EqMode.Parametric) p.Bands = s.Parametric.ConvertAll(b => b.Clone());
            else p.Gains = (double[])(s.Mode == EqMode.Basic ? s.Basic : s.Advanced).Clone();
            store.Presets.Remove(Find(name));
            store.Presets.Add(p);
            presetName = name;
            Apply();
        }

        void DeletePreset()
        {
            var p = Find(presetName);
            if (p == null) return;
            if (!store.Presets.Contains(p)) { Dialogs.Show(this, "Preset bawaan", "Preset bawaan tidak bisa dihapus."); return; }
            if (!Dialogs.Confirm(this, "Hapus preset", "Preset \"" + p.Name + "\" akan dihapus.", "Hapus")) return;
            store.Presets.Remove(p);
            presetName = "";
            Apply();
        }

        void ApplyPreset(string name)
        {
            Flush();
            var p = Find(name);
            if (p == null) return;
            var s = store.Settings;
            if (p.Mode == EqMode.Basic) s.Basic = Store.Fit(p.Gains, 3);
            else if (p.Mode == EqMode.Advanced) s.Advanced = Store.Fit(p.Gains, 10);
            else s.Parametric = (p.Bands ?? new List<Band>()).ConvertAll(b => b.Clone());
            presetName = p.Name;
            LoadIntoUi();
            Apply();
        }

        void ResetEq()
        {
            var s = store.Settings;
            if (s.Mode == EqMode.Basic) s.Basic = new double[3];
            else if (s.Mode == EqMode.Advanced) s.Advanced = new double[10];
            else
            {
                if (s.Parametric.Count > 0 && !Dialogs.Confirm(this, "Reset EQ", "Semua band Expert akan dihapus.", "Hapus")) return;
                s.Parametric.Clear();
            }
            presetName = "";
            LoadIntoUi();
            Apply();
        }

        public void Snapshot(string path)
        {
            using (var bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(path, ImageFormat.Png);
            }
        }
    }

    // Bilah judul; di dekat tepi jendela klik diteruskan ke jendela supaya bisa ditarik.
    class TitleBar : Card
    {
        readonly MainForm form;
        public TitleBar(MainForm form) { this.form = form; Border = false; BackColor = Theme.Back; }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0084 && form.EdgeAt(MainForm.PointOf(m.LParam)) != 0) { m.Result = (IntPtr)(-1); return; }
            base.WndProc(ref m);
        }
    }

    // Entri "jalan saat Windows menyala" milik pengguna saat ini.
    static class Startup
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static string Command { get { return "\"" + Application.ExecutablePath + "\" --tray"; } }

        public static bool Enabled
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(Key))
                    return key != null && string.Equals(key.GetValue("EqWin") as string, Command, StringComparison.OrdinalIgnoreCase);
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(Key))
                    if (value) key.SetValue("EqWin", Command);
                    else key.DeleteValue("EqWin", false);
            }
        }
    }

    static class Program
    {
        static string ApoFolder(string value)
        {
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var key = hklm.OpenSubKey(@"SOFTWARE\EqualizerAPO"))
            {
                var dir = key == null ? null : key.GetValue(value) as string;
                var install = key == null ? null : key.GetValue("InstallPath") as string;
                return dir != null && Directory.Exists(dir) && ApoConfig.EngineInstalled(install) ? dir : null;
            }
        }

        // Mengikuti skala Windows, tetapi dibatasi supaya jendela tetap muat di layar.
        static float ScreenScale()
        {
            float dpi;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX / 96f;
            var area = Screen.PrimaryScreen.WorkingArea;
            return Math.Max(1, Math.Min(dpi, Math.Min(area.Width / 1000f, area.Height / 640f)));
        }

        [STAThread]
        static void Main(string[] args)
        {
            bool first;
            using (new Mutex(true, "EqWin.SingleInstance", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "EqWin.Show"))
            {
                // Instance kedua hanya meminta jendela yang sudah ada untuk tampil.
                if (!first) { show.Set(); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Theme.Scale = ScreenScale();
                var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EqWin", "settings.json");
                var form = new MainForm(data, ApoFolder("ConfigPath"), ApoFolder("InstallPath"));
                if (Array.IndexOf(args, "--tray") >= 0) { form.StartHidden = true; form.Opacity = 0; }
                form.SetAudioSource(new LoopbackSource());
                var wait = ThreadPool.RegisterWaitForSingleObject(show, delegate
                {
                    if (form.IsHandleCreated) form.BeginInvoke((Action)form.Restore);
                }, null, -1, false);
                Application.Run(form);
                wait.Unregister(null);
            }
        }
    }
}
