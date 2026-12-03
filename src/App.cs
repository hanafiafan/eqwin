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
    class Device
    {
        public string Guid, Name;
        public override string ToString() { return Name; }

        public static List<Device> List()
        {
            var list = new List<Device> { new Device { Guid = "", Name = "Semua perangkat" } };
            try
            {
                using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var root = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render"))
                {
                    if (root == null) return list;
                    foreach (var id in root.GetSubKeyNames())
                        using (var key = root.OpenSubKey(id))
                        using (var props = key.OpenSubKey("Properties"))
                        {
                            // 1 = perangkat aktif
                            if (props == null || Convert.ToInt32(key.GetValue("DeviceState", 0)) != 1) continue;
                            var name = props.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2") as string;
                            var adapter = props.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6") as string;
                            list.Add(new Device { Guid = id, Name = name + (adapter == null ? "" : " (" + adapter + ")") });
                        }
                }
            }
            catch (Exception) { /* daftar perangkat opsional; "Semua perangkat" tetap ada */ }
            return list;
        }
    }

    class MainForm : Form
    {
        const int MaxBands = 31;
        readonly string dataFile, apoDir;
        readonly Store store;
        bool loading;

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
        readonly FlatBtn[] modeTabs = new FlatBtn[3];
        ResponseGraph graph;
        Panel strips;
        List<Device> devices;
        string presetName = "";

        static Font Small, Normal, Heading;

        public MainForm(string dataFile, string apoDir)
        {
            this.dataFile = dataFile;
            this.apoDir = apoDir;
            store = Store.Load(dataFile);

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
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
            menu.ShowImageMargin = false;
            Icon = AppIcon();

            devices = Device.List();
            BuildUi();
            LoadIntoUi();

            debounce.Tick += delegate { debounce.Stop(); Apply(); };
            FormClosing += delegate { debounce.Stop(); Apply(); if (tray != null) tray.Dispose(); };
            Apply();
        }

        static Icon AppIcon()
        {
            using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream("EqWin.ico"))
                return stream == null ? SystemIcons.Application : new Icon(stream, SystemInformation.SmallIconSize);
        }

        public static string Version { get { return typeof(MainForm).Assembly.GetName().Version.ToString(3); } }

        // Jendela tanpa bingkai tetap bisa diminimize lewat taskbar.
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.Style |= 0x20000; return p; }
        }

        // Windows kadang menambahkan tinggi bilah judul pada jendela tanpa bingkai.
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Size = new Size(Theme.S(1000), Theme.S(640));
            // Sudut membulat Windows 11; di Windows 10 panggilan ini diabaikan.
            int round = 2;
            DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && tray != null) Hide();
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        void Drag(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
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

        void BuildUi()
        {
            // Bilah judul
            var title = Add(this, new Card { Border = false }, 0, 0, 1000, 42);
            title.BackColor = Theme.Back;
            title.MouseDown += Drag;
            Tool(title, "✕", "Tutup", 10, 9, 28, 24, Close).Fill = Color.Transparent;
            Tool(title, "–", "Minimize ke tray", 40, 9, 28, 24, delegate { WindowState = FormWindowState.Minimized; }).Fill = Color.Transparent;
            enabled = Add(title, new Toggle { AccessibleName = "Equalizer aktif" }, 82, 10, 42, 22);
            tips.SetToolTip(enabled, "Aktifkan / matikan equalizer");
            var mark = Add(title, new LogoMark(), 457, 11, 20, 20);
            mark.MouseDown += Drag;
            var name = Text_(title, "EqWin", 480, 8, 64, 26);
            name.Font = Theme.MakeFont(12, true);
            name.MouseDown += Drag;
            Tool(title, "Suara Windows", "Buka pengaturan suara Windows", 842, 9, 112, 24, delegate { Open("ms-settings:sound"); });
            Tool(title, "?", "Tentang EqWin", 962, 9, 28, 24, About);

            // Kolom kiri
            var vol = Add(this, new Card(), 8, 44, 145, 152);
            Caption(vol, "Volume", 0, 10, 145);
            volume = Add(vol, new Knob { Min = 0, Max = 200, Default = 100, Step = 1, WarnAbove = 100, AccessibleName = "Volume" }, 40, 32, 66, 66);
            Text_(vol, "Volume", 8, 102, 62, 18).Font = Small;
            Text_(vol, "Boost", 75, 102, 62, 18).Font = Small;
            volumeValue = Box(vol, 14, 122, 52);
            boostValue = Box(vol, 79, 122, 52);

            var bal = Add(this, new Card(), 161, 44, 145, 152);
            Caption(bal, "Balance", 0, 10, 145);
            balance = Add(bal, new Knob { Min = -100, Max = 100, Default = 0, Step = 1, AccessibleName = "Balance" }, 40, 32, 66, 66);
            Text_(bal, "Kiri", 8, 102, 62, 18).Font = Small;
            Text_(bal, "Kanan", 75, 102, 62, 18).Font = Small;
            leftValue = Box(bal, 14, 122, 52);
            rightValue = Box(bal, 79, 122, 52);

            var pre = Add(this, new Card(), 8, 204, 298, 96);
            Caption(pre, "Preamp", 0, 10, 298);
            noClip = Button_(pre, "", 14, 36, 22, 22, null);
            noClip.Icon = "check";
            noClip.AccessibleName = "Cegah clipping";
            noClip.Click += delegate { noClip.Checked = !noClip.Checked; noClip.Invalidate(); Changed(); };
            tips.SetToolTip(noClip, "Turunkan preamp otomatis supaya penguatan EQ tidak membuat suara pecah");
            Add(pre, new Label { Text = "Cegah clipping (otomatis)", TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent }, 42, 36, 170, 22);
            preampValue = Box(pre, 224, 37, 60);
            Text_(pre, "Klik ganda knob atau fader untuk reset", 8, 68, 282, 18).ForeColor = Theme.Dim;

            var info = Add(this, new Card(), 8, 308, 298, 256);
            Caption(info, "Status", 0, 10, 298);
            statusDot = Add(info, new Dot { AccessibleName = "Indikator status" }, 129, 40, 40, 40);
            statusTitle = Text_(info, "", 12, 88, 274, 24);
            statusTitle.Font = Theme.MakeFont(11, true);
            status = Text_(info, "", 20, 116, 258, 76);
            status.ForeColor = Theme.Dim;
            connect = Button_(info, "", 69, 204, 160, 34, Connect);
            connect.Primary = true;
            connect.Font = Theme.MakeFont(9.5f, true);

            var output = Add(this, new Card(), 8, 572, 298, 60);
            Tool(output, "↺", "Reset EQ", 12, 14, 34, 32, ResetEq);
            device = Button_(output, "", 52, 14, 234, 32, PickDevice);
            device.Icon = "down";
            tips.SetToolTip(device, "Perangkat output yang dikenai EQ");

            // Kolom kanan
            var eq = Add(this, new Card(), 314, 44, 678, 588);
            var tabs = Add(eq, new Card { Outer = Theme.Panel, BackColor = Theme.Field }, 189, 10, 300, 32);
            var tabNames = new[] { "Basic", "Advanced", "Expert" };
            for (int i = 0; i < 3; i++)
            {
                var mode = (EqMode)i;
                modeTabs[i] = Button_(tabs, tabNames[i], 3 + i * 98, 3, 98, 26, delegate { SetMode(mode); });
                modeTabs[i].Fill = Color.Transparent;
            }
            Tool(eq, "–", "Hapus preset", 8, 50, 34, 30, DeletePreset);
            preset = Button_(eq, "", 48, 50, 582, 30, PickPreset);
            preset.Icon = "down";
            tips.SetToolTip(preset, "Pilih preset");
            Tool(eq, "+", "Simpan sebagai preset", 636, 50, 34, 30, SavePreset);
            graph = Add(eq, new ResponseGraph { Font = Theme.MakeFont(7), AccessibleName = "Grafik respons" }, 8, 86, 662, 176);
            strips = Add(eq, new Panel { AutoScroll = true, BackColor = Theme.Panel }, 8, 268, 662, 282);
            addBand = Button_(eq, "+ Tambah band", 8, 552, 662, 28, AddBand);

            enabled.CheckedChanged += delegate { Changed(); };
            volume.ValueChanged += delegate { Changed(); };
            balance.ValueChanged += delegate { Changed(); };

            var trayMenu = new ContextMenuStrip { Renderer = menu.Renderer, ShowImageMargin = false };
            foreach (var item in new[] {
                trayMenu.Items.Add("Buka EqWin", null, delegate { Restore(); }),
                trayMenu.Items.Add("Aktif / nonaktif", null, delegate { enabled.Checked = !enabled.Checked; }),
                trayMenu.Items.Add("Keluar", null, delegate { Close(); }) })
                item.ForeColor = Theme.Text;
            tray = new NotifyIcon { Icon = Icon, Text = "EqWin", Visible = true, ContextMenuStrip = trayMenu };
            tray.DoubleClick += delegate { Restore(); };
        }

        void About()
        {
            MessageBox.Show(this,
                "EqWin " + Version + "\nEqualizer suara sistem untuk Windows.\n\n" +
                "Pengolahan suara oleh Equalizer APO (GPL v2 atau lebih baru), karya Jonas Thedering.\n" +
                "EqWin tidak berafiliasi dengan eqMac/Bitgapp.\n\n" +
                "Pengaturan: " + dataFile,
                "Tentang EqWin", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Restore() { Show(); WindowState = FormWindowState.Normal; Activate(); }

        // Strip band dibangun ulang saat mode atau jumlah band berubah.
        void BuildStrips()
        {
            var s = store.Settings;
            var old = new Control[strips.Controls.Count];
            strips.Controls.CopyTo(old, 0);
            strips.AutoScrollPosition = Point.Empty;
            strips.Controls.Clear();
            foreach (var c in old) c.Dispose();

            if (s.Mode == EqMode.Basic)
            {
                var names = new[] { "Bass", "Mid", "Treble" };
                for (int i = 0; i < 3; i++)
                {
                    int index = i;
                    var card = Strip(i * 222, 218);
                    Text_(card, names[i], 0, 30, 218, 24).Font = Theme.MakeFont(11, true);
                    var knob = Add(card, new Knob { Min = -Dsp.MaxGain, Max = Dsp.MaxGain, Step = 0.5, AccessibleName = names[i] }, 53, 66, 112, 112);
                    var value = Box(card, 74, 196, 70);
                    value.Fill = Theme.Raised;
                    knob.Value = s.Basic[i];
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
                    var fader = Add(card, new Fader { Min = -Dsp.MaxGain, Max = Dsp.MaxGain, Step = 0.5, AccessibleName = freq.Text }, 10, 32, 42, 196);
                    var value = Box(card, 5, 234, 52);
                    fader.Value = s.Advanced[i];
                    value.Text = Db(s.Advanced[i]);
                    fader.ValueChanged += delegate { s.Advanced[index] = fader.Value; value.Text = Db(fader.Value); Changed(); };
                }
            }
            else
            {
                for (int i = 0; i < s.Parametric.Count; i++) BuildExpertStrip(s.Parametric[i], i);
                if (s.Parametric.Count == 0)
                    Text_(strips, "Belum ada band. Klik \"+ Tambah band\".", 0, 100, 662, 30).ForeColor = Theme.Dim;
            }
            addBand.Visible = s.Mode == EqMode.Parametric;
        }

        Card Strip(int x, int width)
        {
            return Add(strips, new Card { Outer = Theme.Panel, BackColor = Theme.Field, Border = false }, x, 0, width, 264);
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
            freq.Click += delegate
            {
                var v = AskNumber("Frekuensi (Hz)", band.Freq, 20, 20000);
                band.Freq = v;
                freq.Text = Hz(v);
                on.Swatch = Theme.Band((int)(Math.Log10(v / 20.0) / 3 * 9.99));
                on.Invalidate();
                Changed();
            };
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
        static string Db(double v) { return v.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + "dB"; }
        static string Hz(double v) { return v >= 1000 ? Num(v / 1000) + "kHz" : Num(Math.Round(v)) + "Hz"; }

        void ShowMenu(Control anchor, string[] items, int current, Action<int> pick)
        {
            menu.Items.Clear();
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                var item = menu.Items.Add(items[i].Replace("&", "&&"), null, delegate { pick(index); });
                item.ForeColor = i == current ? Theme.Accent : Theme.Text;
            }
            menu.Show(anchor, new Point(0, anchor.Height));
        }

        void PickDevice()
        {
            int current = devices.FindIndex(d => d.Guid == store.Settings.DeviceGuid);
            ShowMenu(device, devices.ConvertAll(d => d.Name).ToArray(), current, n =>
            {
                store.Settings.DeviceGuid = devices[n].Guid;
                device.Text = devices[n].Name;
                Changed();
            });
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
            var bands = store.Settings.Parametric;
            if (bands.Count >= MaxBands) return;
            bands.Add(new Band());
            BuildStrips();
            strips.ScrollControlIntoView(strips.Controls[strips.Controls.Count - 1]);
            Changed();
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
            var selected = devices.Find(d => d.Guid == s.DeviceGuid) ?? devices[0];
            device.Text = selected.Name;
            for (int i = 0; i < 3; i++) { modeTabs[i].Active = i == (int)s.Mode; modeTabs[i].Invalidate(); }
            BuildStrips();
            UpdateLabels();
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
            graph.Active = s.Enabled;
            graph.Invalidate();
        }

        // Menyimpan pengaturan dan menulis konfigurasi Equalizer APO.
        void Apply()
        {
            UpdateLabels();
            try
            {
                store.Save(dataFile);
                if (apoDir == null)
                {
                    SetStatus(Theme.Warn, "Equalizer APO belum ada", "Suara belum berubah. Pasang, pilih perangkat Anda, restart, lalu buka EqWin lagi.", "Unduh APO");
                    return;
                }
                Files.WriteAtomic(Path.Combine(apoDir, ApoConfig.FileName), ApoConfig.Build(store.Settings));
                if (!ApoConfig.IsConnected(apoDir)) SetStatus(Theme.Amber, "Belum terhubung", "Equalizer APO ditemukan. Hubungkan supaya pengaturan EqWin dipakai.", "Hubungkan");
                else if (store.Settings.Enabled) SetStatus(Theme.Accent, "Terhubung", "Perubahan langsung diterapkan ke suara.", null);
                else SetStatus(Theme.Dim, "Equalizer nonaktif", "Nyalakan saklar di kiri atas untuk memakai EQ lagi.", null);
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                SetStatus(Theme.Warn, "Gagal menulis file", ex.Message, null);
            }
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
            try
            {
                bool disable = false;
                if (ApoConfig.HasOtherActiveLines(apoDir))
                {
                    var answer = MessageBox.Show(this,
                        "config.txt Equalizer APO sudah berisi pengaturan lain, yang akan bertumpuk dengan EqWin.\n\n" +
                        "Ya = nonaktifkan pengaturan lain (disarankan)\nTidak = biarkan tetap aktif\n\n" +
                        "File asli dicadangkan sebagai config.txt.sebelum-eqwin.",
                        "Hubungkan EqWin", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (answer == DialogResult.Cancel) return;
                    disable = answer == DialogResult.Yes;
                }
                ApoConfig.Connect(apoDir, disable);
                Apply();
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                MessageBox.Show(this, ex.Message, "Gagal menghubungkan", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static void Open(string target)
        {
            try { Process.Start(target); }
            catch (System.ComponentModel.Win32Exception ex) { MessageBox.Show(ex.Message + "\n" + target, "EqWin"); }
        }

        Preset Find(string name)
        {
            return store.PresetsFor(store.Settings.Mode).Find(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        void PickPreset()
        {
            var names = store.PresetsFor(store.Settings.Mode).ConvertAll(p => p.Name).ToArray();
            ShowMenu(preset, names, Array.IndexOf(names, presetName), n => ApplyPreset(names[n]));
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
            if (!store.Presets.Contains(p)) { MessageBox.Show(this, "Preset bawaan tidak bisa dihapus.", "EqWin"); return; }
            if (MessageBox.Show(this, "Hapus preset \"" + p.Name + "\"?", "EqWin", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            store.Presets.Remove(p);
            presetName = "";
            Apply();
        }

        void ApplyPreset(string name)
        {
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
                if (s.Parametric.Count > 0 && MessageBox.Show(this, "Hapus semua band Expert?", "EqWin", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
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

    static class Program
    {
        static string FindApo()
        {
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var key = hklm.OpenSubKey(@"SOFTWARE\EqualizerAPO"))
            {
                var dir = key == null ? null : key.GetValue("ConfigPath") as string;
                return dir != null && Directory.Exists(dir) ? dir : null;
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
        static void Main()
        {
            bool first;
            using (new Mutex(true, "EqWin.SingleInstance", out first))
            {
                if (!first) { MessageBox.Show("EqWin sudah berjalan (cek ikon di pojok kanan bawah).", "EqWin"); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Theme.Scale = ScreenScale();
                var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EqWin", "settings.json");
                Application.Run(new MainForm(data, FindApo()));
            }
        }
    }
}
