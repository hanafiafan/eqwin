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
        Label volumeValue, boostValue, leftValue, rightValue, preampValue, status;
        FlatBtn noClip, device, preset, connect, addBand;
        readonly FlatBtn[] modeTabs = new FlatBtn[3];
        ResponseGraph graph;
        Panel strips;
        List<Device> devices;
        string presetName = "";

        static readonly Font Small = new Font("Segoe UI", 8f);
        static readonly Font Normal = new Font("Segoe UI", 9f);

        public MainForm(string dataFile, string apoDir)
        {
            this.dataFile = dataFile;
            this.apoDir = apoDir;
            store = Store.Load(dataFile);

            Text = "EqWin";
            Font = Normal;
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(1000, 640);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
            menu.ShowImageMargin = false;

            devices = Device.List();
            BuildUi();
            LoadIntoUi();

            debounce.Tick += delegate { debounce.Stop(); Apply(); };
            FormClosing += delegate { debounce.Stop(); Apply(); if (tray != null) tray.Dispose(); };
            Apply();
        }

        // Jendela tanpa bingkai tetap bisa diminimize lewat taskbar.
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.Style |= 0x20000; return p; }
        }

        // Windows kadang menambahkan tinggi bilah judul pada jendela tanpa bingkai.
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Size = new Size(1000, 640);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && tray != null) Hide();
        }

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
            c.SetBounds(x, y, w, h);
            parent.Controls.Add(c);
            return c;
        }

        static Label Text_(Control parent, string text, int x, int y, int w, int h)
        {
            return Add(parent, new Label { Text = text, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent, UseMnemonic = false }, x, y, w, h);
        }

        static Label Box(Control parent, int x, int y, int w)
        {
            var l = Text_(parent, "", x, y, w, 18);
            l.BackColor = Theme.Field;
            l.Font = Small;
            return l;
        }

        static FlatBtn Button_(Control parent, string text, int x, int y, int w, int h, Action click)
        {
            var b = Add(parent, new FlatBtn { Text = text, AccessibleName = text, Font = Normal }, x, y, w, h);
            if (click != null) b.Click += delegate { click(); };
            return b;
        }

        void BuildUi()
        {
            // Bilah judul
            var title = Add(this, new Card(), 0, 0, 1000, 34);
            title.BackColor = Theme.Back;
            title.MouseDown += Drag;
            Button_(title, "✕", 8, 6, 26, 22, Close).AccessibleName = "Tutup";
            Button_(title, "–", 38, 6, 26, 22, delegate { WindowState = FormWindowState.Minimized; }).AccessibleName = "Minimize";
            enabled = Add(title, new Toggle { AccessibleName = "Equalizer aktif" }, 78, 6, 44, 22);
            var name = Text_(title, "EqWin", 430, 4, 140, 26);
            name.Font = new Font("Segoe UI Semibold", 11f);
            name.MouseDown += Drag;
            Button_(title, "Suara Windows", 874, 6, 118, 22, delegate { Open("ms-settings:sound"); });

            // Kolom kiri
            var vol = Add(this, new Card(), 8, 36, 148, 150);
            Text_(vol, "Volume", 0, 6, 148, 20);
            volume = Add(vol, new Knob { Min = 0, Max = 200, Default = 100, Step = 1, AccessibleName = "Volume" }, 44, 32, 60, 60);
            Text_(vol, "Volume", 6, 100, 66, 18).Font = Small;
            Text_(vol, "Boost", 76, 100, 66, 18).Font = Small;
            volumeValue = Box(vol, 14, 122, 50);
            boostValue = Box(vol, 84, 122, 50);

            var bal = Add(this, new Card(), 158, 36, 148, 150);
            Text_(bal, "Balance", 0, 6, 148, 20);
            balance = Add(bal, new Knob { Min = -100, Max = 100, Default = 0, Step = 1, AccessibleName = "Balance" }, 44, 32, 60, 60);
            Text_(bal, "Kiri", 6, 100, 66, 18).Font = Small;
            Text_(bal, "Kanan", 76, 100, 66, 18).Font = Small;
            leftValue = Box(bal, 14, 122, 50);
            rightValue = Box(bal, 84, 122, 50);

            var pre = Add(this, new Card(), 8, 188, 298, 104);
            Text_(pre, "Preamp", 0, 6, 298, 20);
            noClip = Button_(pre, "", 14, 36, 22, 22, null);
            noClip.Icon = "check";
            noClip.AccessibleName = "Cegah clipping";
            noClip.Click += delegate { noClip.Checked = !noClip.Checked; noClip.Invalidate(); Changed(); };
            Add(pre, new Label { Text = "Cegah clipping (otomatis)", TextAlign = ContentAlignment.MiddleLeft }, 44, 36, 170, 22);
            preampValue = Box(pre, 224, 38, 60);
            Text_(pre, "Klik ganda knob atau fader untuk reset", 0, 70, 298, 20).ForeColor = Theme.Dim;

            var info = Add(this, new Card(), 8, 294, 298, 280);
            Text_(info, "Status", 0, 6, 298, 20);
            status = Text_(info, "", 14, 40, 270, 120);
            connect = Button_(info, "", 74, 180, 150, 30, Connect);

            var output = Add(this, new Card(), 8, 576, 298, 56);
            Button_(output, "↺", 10, 13, 32, 30, ResetEq).AccessibleName = "Reset EQ";
            device = Button_(output, "", 48, 13, 240, 30, PickDevice);
            device.Icon = "down";

            // Kolom kanan
            var eq = Add(this, new Card(), 308, 36, 684, 596);
            Text_(eq, "EQ:", 200, 8, 40, 28);
            var tabNames = new[] { "Basic", "Advanced", "Expert" };
            for (int i = 0; i < 3; i++)
            {
                var mode = (EqMode)i;
                modeTabs[i] = Button_(eq, tabNames[i], 244 + i * 92, 8, 88, 28, delegate { SetMode(mode); });
                modeTabs[i].Fill = Theme.Panel;
            }
            Button_(eq, "–", 8, 42, 32, 28, DeletePreset).AccessibleName = "Hapus preset";
            preset = Button_(eq, "", 46, 42, 592, 28, PickPreset);
            preset.Icon = "down";
            Button_(eq, "+", 644, 42, 32, 28, SavePreset).AccessibleName = "Simpan preset";
            graph = Add(eq, new ResponseGraph { Font = new Font("Segoe UI", 7f), AccessibleName = "Grafik respons" }, 8, 76, 668, 188);
            strips = Add(eq, new Panel { AutoScroll = true, BackColor = Theme.Panel }, 8, 270, 668, 284);
            addBand = Button_(eq, "+ Tambah band", 8, 560, 668, 28, AddBand);

            enabled.CheckedChanged += delegate { Changed(); };
            volume.ValueChanged += delegate { Changed(); };
            balance.ValueChanged += delegate { Changed(); };

            var trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("Buka EqWin", null, delegate { Restore(); });
            trayMenu.Items.Add("Aktif / nonaktif", null, delegate { enabled.Checked = !enabled.Checked; });
            trayMenu.Items.Add("Keluar", null, delegate { Close(); });
            tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "EqWin", Visible = true, ContextMenuStrip = trayMenu };
            tray.DoubleClick += delegate { Restore(); };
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
                    var card = Add(strips, new Card(), i * 223, 0, 220, 264);
                    card.BackColor = Theme.Field;
                    Text_(card, names[i], 0, 30, 220, 24).Font = new Font("Segoe UI Semibold", 11f);
                    var knob = Add(card, new Knob { Min = -Dsp.MaxGain, Max = Dsp.MaxGain, Step = 0.5, AccessibleName = names[i] }, 60, 70, 100, 100);
                    var value = Box(card, 75, 190, 70);
                    value.BackColor = Theme.Panel;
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
                    var card = Add(strips, new Card(), i * 67, 0, 65, 264);
                    card.BackColor = Theme.Field;
                    var freq = Box(card, 6, 8, 53);
                    freq.BackColor = Theme.Panel;
                    freq.Text = Hz(Dsp.AdvancedFreqs[i]);
                    var fader = Add(card, new Fader { Min = -Dsp.MaxGain, Max = Dsp.MaxGain, Step = 0.5, AccessibleName = freq.Text }, 12, 32, 41, 196);
                    var value = Box(card, 6, 236, 53);
                    value.BackColor = Theme.Panel;
                    fader.Value = s.Advanced[i];
                    value.Text = Db(s.Advanced[i]);
                    fader.ValueChanged += delegate { s.Advanced[index] = fader.Value; value.Text = Db(fader.Value); Changed(); };
                }
            }
            else
            {
                for (int i = 0; i < s.Parametric.Count; i++) BuildExpertStrip(s.Parametric[i], i);
                if (s.Parametric.Count == 0)
                    Text_(strips, "Belum ada band. Klik \"+ Tambah band\".", 0, 100, 668, 30).ForeColor = Theme.Dim;
            }
            addBand.Visible = s.Mode == EqMode.Parametric;
        }

        void BuildExpertStrip(Band band, int i)
        {
            var card = Add(strips, new Card(), i * 67, 0, 65, 264);
            card.BackColor = Theme.Field;
            var on = Button_(card, "", 22, 2, 21, 21, null);
            on.Icon = "check";
            on.Checked = band.Enabled;
            on.Swatch = Theme.Band((int)(Math.Log10(Dsp.Clamp(band.Freq, 20, 20000) / 20.0) / 3 * 9.99));
            on.AccessibleName = "Band " + (i + 1) + " aktif";
            on.Click += delegate { band.Enabled = on.Checked = !on.Checked; on.Invalidate(); Changed(); };

            var type = Button_(card, band.Type, 4, 25, 57, 18, null);
            type.Font = Small;
            type.Fill = Theme.Panel;
            var freq = Button_(card, Hz(band.Freq), 4, 45, 57, 18, null);
            freq.Font = Small;
            freq.Fill = Theme.Panel;
            var fader = Add(card, new Fader { Min = -Dsp.MaxGain, Max = Dsp.MaxGain, Step = 0.5, AccessibleName = "Gain" }, 12, 64, 41, 110);
            var gain = Box(card, 4, 175, 57);
            var q = Add(card, new Knob { Min = 0.1, Max = 30, Default = 1.41, Step = 0.1, Logarithmic = true, AccessibleName = "Q" }, 15, 195, 35, 35);
            var qText = Button_(card, "", 4, 231, 36, 18, null);
            qText.Font = Small;
            qText.Fill = Theme.Panel;
            var remove = Button_(card, "–", 43, 231, 18, 18, delegate { RemoveBand(band); });
            remove.AccessibleName = "Hapus band " + (i + 1);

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
            for (int i = 0; i < 3; i++) { modeTabs[i].Active = i == (int)s.Mode; modeTabs[i].Fill = Theme.Panel; modeTabs[i].ForeColor = modeTabs[i].Active ? Theme.Accent : Theme.Text; modeTabs[i].Invalidate(); }
            preset.Text = presetName.Length > 0 ? presetName : "Pilih preset";
            BuildStrips();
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
                    SetStatus("Equalizer APO belum terpasang, jadi suara belum berubah.\n\nPasang, pilih perangkat Anda, restart, lalu buka EqWin lagi.", "Unduh APO", true);
                    return;
                }
                Files.WriteAtomic(Path.Combine(apoDir, ApoConfig.FileName), ApoConfig.Build(store.Settings));
                if (ApoConfig.IsConnected(apoDir)) SetStatus("Terhubung ke Equalizer APO.\nPerubahan langsung diterapkan.", "", false);
                else SetStatus("Equalizer APO ditemukan, tetapi EqWin belum terhubung.", "Hubungkan", true);
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                SetStatus("Gagal menulis file: " + ex.Message, "", false);
            }
        }

        void SetStatus(string text, string button, bool visible)
        {
            status.Text = text;
            connect.Text = button;
            connect.Visible = visible;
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
            return store.Presets.Find(p => p.Mode == store.Settings.Mode && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        void PickPreset()
        {
            var names = store.Presets.FindAll(p => p.Mode == store.Settings.Mode).ConvertAll(p => p.Name).ToArray();
            if (names.Length == 0) { ShowMenu(preset, new[] { "Belum ada preset. Klik + untuk menyimpan." }, -1, n => { }); return; }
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
            preset.Text = presetName = name;
            Apply();
        }

        void DeletePreset()
        {
            var p = Find(presetName);
            if (p == null) return;
            if (MessageBox.Show(this, "Hapus preset \"" + p.Name + "\"?", "EqWin", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            store.Presets.Remove(p);
            presetName = "";
            preset.Text = "Pilih preset";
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

        [STAThread]
        static void Main()
        {
            bool first;
            using (new Mutex(true, "EqWin.SingleInstance", out first))
            {
                if (!first) { MessageBox.Show("EqWin sudah berjalan (cek ikon di pojok kanan bawah).", "EqWin"); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EqWin", "settings.json");
                Application.Run(new MainForm(data, FindApo()));
            }
        }
    }
}
