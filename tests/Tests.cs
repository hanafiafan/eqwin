// Tes logika inti dan UI dasar. Semua file ditulis ke folder sementara.
using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using EqWin;

static class Tests
{
    static int failed, total;

    static void Check(bool ok, string name)
    {
        total++;
        if (!ok) { failed++; Console.WriteLine("GAGAL: " + name); }
    }

    static bool Near(double a, double b) { return Math.Abs(a - b) < 0.1; }

    // Panel bergulir boleh punya isi lebih lebar daripada tampilannya.
    static bool Inside(Control parent)
    {
        var scroll = parent as ScrollableControl;
        foreach (Control c in parent.Controls)
        {
            bool scrolls = scroll != null && scroll.AutoScroll && !(parent is Form);
            if (!scrolls && c.Visible && (c.Left < 0 || c.Top < 0 || c.Right > parent.Width + 1 || c.Bottom > parent.Height + 1)) return false;
            if (!Inside(c)) return false;
        }
        return true;
    }

    static void Mouse(Control c, string method, MouseButtons button, int clicks, Point p, int delta = 0)
    {
        typeof(ResponseGraph).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(c, new object[] { new MouseEventArgs(button, clicks, p.X, p.Y, delta) });
    }

    static Control Named(Control parent, string name)
    {
        foreach (Control c in parent.Controls)
        {
            if (c.AccessibleName == name) return c;
            var found = Named(c, name);
            if (found != null) return found;
        }
        return null;
    }

    static void Drag(ResponseGraph g, int index, Point to)
    {
        Mouse(g, "OnMouseDown", MouseButtons.Left, 1, g.HandlePoint(index));
        Mouse(g, "OnMouseMove", MouseButtons.Left, 0, to);
        Mouse(g, "OnMouseUp", MouseButtons.Left, 1, to);
    }

    // Seret, klik, dan pintasan pada jendela sungguhan.
    static void Interaction(string folder)
    {
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "settings.json");
        var start = new Store();
        start.Settings.Mode = EqMode.Advanced;
        start.Settings.Hotkeys = false;
        start.Save(file);
        using (var form = new MainForm(file, folder))
        {
            form.Show();
            Application.DoEvents();
            var graph = (ResponseGraph)Named(form, "Grafik respons");
            var p = graph.HandlePoint(5);
            Drag(graph, 5, new Point(p.X + 1, p.Y + 1));
            Check(graph.Handles[5].Gain == 0, "klik biasa tidak menggeser nilai");
            Drag(graph, 5, new Point(p.X + 100, p.Y - 40));
            Check(graph.Handles[5].Freq == 1000 && graph.Handles[5].Gain > 5, "Advanced: seret hanya mengubah gain");
            Check(((ValueControl)Named(form, "1kHz")).Value == graph.Handles[5].Gain, "Advanced: fader ikut bergerak");
            Mouse(graph, "OnMouseDoubleClick", MouseButtons.Left, 2, graph.HandlePoint(5));
            Check(graph.Handles[5].Gain == 0, "klik ganda titik = reset");

            form.Import(new System.Collections.Generic.List<Band>());
            Mouse(graph, "OnMouseDoubleClick", MouseButtons.Left, 2, new Point(graph.Width / 2, graph.Height / 4));
            Check(graph.Handles.Count == 1 && graph.Handles[0].Gain > 5, "Expert: klik ganda menambah band");
            double freq = graph.Handles[0].Freq;
            Drag(graph, 0, new Point(graph.Width / 4, graph.Height * 3 / 4));
            Check(graph.Handles[0].Freq < freq && graph.Handles[0].Gain < -5, "Expert: seret mengubah frekuensi dan gain");
            var q = (ValueControl)Named(form, "Q");
            double before = q.Value;
            Mouse(graph, "OnMouseWheel", MouseButtons.None, 0, graph.HandlePoint(0), 120);
            Check(q.Value > before, "Expert: roda mouse mengubah Q");
            Mouse(graph, "OnMouseDown", MouseButtons.Right, 1, graph.HandlePoint(0));
            Application.DoEvents();
            Check(graph.Handles.Count == 0, "Expert: klik kanan menghapus band");

            var slot = (FlatBtn)Named(form, "Bandingkan dua setelan EQ (A/B)");
            form.SwapSlot();
            Check(slot.Text == "B", "tombol A/B menunjukkan slot B");

            var toggle = (Toggle)Named(form, "Equalizer aktif");
            form.Hotkey(0);
            Check(!toggle.Checked, "pintasan mematikan EQ");
            form.Hotkey(0);
            form.Hotkey(1);
            var volume = (ValueControl)Named(form, "Volume");
            Check(toggle.Checked && volume.Value == 105, "pintasan volume");
            form.Close();
        }
    }

    static int Leaves(ToolStripItemCollection items)
    {
        int n = 0;
        foreach (ToolStripItem item in items)
        {
            var m = item as ToolStripMenuItem;
            if (m != null) n += m.HasDropDownItems ? Leaves(m.DropDownItems) : 1;
        }
        return n;
    }

    // Preset baru, saluran suara, urungkan/ulangi, dan pergantian preset.
    static void Extras(string folder, string shots)
    {
        foreach (EqMode mode in Enum.GetValues(typeof(EqMode)))
        {
            var all = BuiltinPresets.For(mode);
            var store = new Store();
            store.Settings.Mode = mode;
            bool unique = true;
            foreach (var p in all)
            {
                if (mode == EqMode.Parametric) store.Settings.Parametric = p.Bands;
                else if (mode == EqMode.Basic) store.Settings.Basic = p.Gains;
                else store.Settings.Advanced = p.Gains;
                unique &= store.Match(store.Settings, "").Name == p.Name;
            }
            Check(unique, "tidak ada preset kembar " + mode);
        }
        Check(BuiltinPresets.For(EqMode.Basic).Count == 19 && BuiltinPresets.For(EqMode.Advanced).Count == 34 && BuiltinPresets.For(EqMode.Parametric).Count == 16,
              "jumlah preset " + BuiltinPresets.For(EqMode.Basic).Count + "/" + BuiltinPresets.For(EqMode.Advanced).Count + "/" + BuiltinPresets.For(EqMode.Parametric).Count);

        var s = new Settings();
        Check(!ApoConfig.Build(s).Contains("Copy:"), "stereo tanpa Copy");
        s.Channels = 1;
        Check(ApoConfig.Build(s).Contains("Copy: L=0.5*L+0.5*R R=0.5*L+0.5*R\r\n"), "mono");
        s.Channels = 2;
        s.Balance = 50;
        var text = ApoConfig.Build(s);
        Check(text.Contains("Copy: L=R R=L\r\n") && text.IndexOf("Copy:") < text.IndexOf("Channel: L"), "tukar sebelum balance");
        s.Enabled = false;
        Check(!ApoConfig.Build(s).Contains("Copy:"), "nonaktif tanpa Copy");

        var history = new History();
        var now = new Settings();
        history.Record(now.Capture());
        Check(!history.CanUndo && history.Undo() == null, "riwayat awal kosong");
        now.Basic[0] = 3; history.Record(now.Capture());
        now.Mode = EqMode.Advanced; history.Record(now.Capture());
        now.Advanced[0] = 5; history.Record(now.Capture());
        var back = history.Undo();
        Check(back.Mode == EqMode.Advanced && back.Advanced[0] == 0 && back.Basic[0] == 3, "ganti mode bukan langkah");
        Check(history.Redo().Advanced[0] == 5, "ulangi");
        history.Undo(); now.Restore(history.Undo()); now.Basic[0] = 9; history.Record(now.Capture());
        Check(!history.CanRedo && history.Undo().Basic[0] == 0, "ubah setelah urungkan membuang ulangi");
        for (int i = 0; i < History.Limit + 20; i++) { now.Basic[1] = i % 24; history.Record(now.Capture()); }
        int steps = 0;
        while (history.Undo() != null) steps++;
        Check(steps == History.Limit - 1, "riwayat dibatasi " + steps);

        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "settings.json");
        File.WriteAllText(file, "{\"Settings\":{\"Hotkeys\":false,\"Channels\":9},\"Presets\":[{\"Name\":\"Punyaku\",\"Mode\":0,\"Gains\":[1,2,3]}]}");
        Check(Store.Load(file).Settings.Channels == 0, "saluran tak dikenal jadi stereo");
        using (var form = new MainForm(file, folder))
        {
            form.Show();
            Application.DoEvents();
            var bass = (ValueControl)Named(form, "Bass");
            form.Hotkey(4);
            bass = (ValueControl)Named(form, "Bass");
            Check(bass.Value == 6, "preset berikutnya sesudah Flat " + bass.Value);
            form.Hotkey(3);
            form.Hotkey(3);
            bass = (ValueControl)Named(form, "Bass");
            Check(bass.Value == 1, "sebelum Flat berputar ke preset pengguna " + bass.Value);
            form.Undo();
            bass = (ValueControl)Named(form, "Bass");
            Check(bass.Value == 0, "urungkan " + bass.Value);
            form.Redo();
            bass = (ValueControl)Named(form, "Bass");
            Check(bass.Value == 1, "ulangi di jendela " + bass.Value);
            bass.Value = 7.5;
            form.Undo(); // masih tertunda: harus tetap tercatat
            bass = (ValueControl)Named(form, "Bass");
            Check(bass.Value == 1, "urungkan perubahan yang baru saja dibuat " + bass.Value);

            form.SetChannels(1);
            Check(Named(form, "Saluran suara").Text == "Mono" && File.ReadAllText(Path.Combine(folder, "eqwin.txt")).Contains("Copy:"), "mono dari jendela");

            using (var list = new ContextMenuStrip())
            {
                form.FillPresets(list.Items, name => { });
                Check(Leaves(list.Items) == BuiltinPresets.For(EqMode.Basic).Count + 1, "menu memuat semua preset " + Leaves(list.Items));
                Check(list.Items.Count < 10, "menu ringkas " + list.Items.Count);
                if (shots != null)
                {
                    list.Renderer = new MenuRenderer();
                    list.ShowImageMargin = false;
                    list.Show(0, 0);
                    Application.DoEvents();
                    using (var bmp = new Bitmap(list.Width, list.Height))
                    {
                        list.DrawToBitmap(bmp, new Rectangle(0, 0, list.Width, list.Height));
                        bmp.Save(Path.Combine(shots, "menu-preset.png"));
                    }
                }
            }
            Check(Inside(form), "tata letak muat dengan tombol saluran");
            if (shots != null) form.Snapshot(Path.Combine(shots, "fitur.png"));
            form.Close();
        }
        Check(Store.Load(file).Settings.Channels == 1, "saluran tersimpan");
    }

    static void Snap(Form form, string path)
    {
        using (var bmp = new Bitmap(form.Width, form.Height))
        {
            form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
            bmp.Save(path);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr window, int command);

    // Ubah ukuran, maximize, minimize, dan animasi.
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int op);

    // Membaca permukaan jendela yang sebenarnya; DrawToBitmap tidak memuat bingkai yang digambar Windows.
    static bool EdgesClean(Form form)
    {
        using (var bmp = new Bitmap(form.Width, form.Height))
        {
            using (var from = form.CreateGraphics())
            using (var to = Graphics.FromImage(bmp))
            {
                BitBlt(to.GetHdc(), 0, 0, bmp.Width, bmp.Height, from.GetHdc(), 0, 0, 0x00CC0020);
                to.ReleaseHdc(); from.ReleaseHdc();
            }
            int x = bmp.Width / 2, y = bmp.Height / 2, back = Theme.Back.ToArgb();
            for (int i = 0; i < 6; i++)
                if (bmp.GetPixel(x, i).ToArgb() != back || bmp.GetPixel(x, bmp.Height - 1 - i).ToArgb() != back ||
                    bmp.GetPixel(i, y).ToArgb() != back || bmp.GetPixel(bmp.Width - 1 - i, y).ToArgb() != back) return false;
            return true;
        }
    }

    static void Window(string folder, string shots)
    {
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "settings.json");
        var start = new Store();
        start.Settings.Hotkeys = false;
        start.Settings.Mode = EqMode.Advanced;
        start.Save(file);
        using (var form = new MainForm(file, folder))
        {
            form.Show();
            Application.DoEvents();
            ShowWindow(form.Handle, 3);
            Application.DoEvents();
            ShowWindow(form.Handle, 9);
            Application.DoEvents();
            Application.DoEvents();
            Check(form.Size == new Size(1000, 640), "pulih tanpa pernah diubah ukurannya " + form.Size);
            var graph = Named(form, "Grafik respons");
            var fader = Named(form, "1kHz");
            int graphWidth = graph.Width, graphHeight = graph.Height, faderHeight = fader.Height;
            Check(form.ClientSize == new Size(1000, 640), "area klien tanpa bingkai " + form.ClientSize);
            form.Refresh();
            Check(EdgesClean(form), "tepi jendela berwarna latar");
            foreach (var active in new[] { 0, 1 })
            {
                SendMessage(form.Handle, 0x0086, (IntPtr)active, IntPtr.Zero); // WM_NCACTIVATE
                Check(EdgesClean(form), "tidak ada bingkai abu-abu saat fokus berubah " + active);
            }
            SendMessage(form.Handle, 0x0085, (IntPtr)1, IntPtr.Zero); // WM_NCPAINT
            form.Text = "EqWin uji";
            Check(EdgesClean(form), "tidak ada bingkai abu-abu saat bingkai atau judul digambar ulang");
            form.Size = new Size(1300, 800);
            Application.DoEvents();
            Check(graph.Width == graphWidth + 300 && graph.Height > graphHeight && fader.Height > faderHeight, "isi ikut membesar");
            Check(Inside(form), "tata letak besar muat");
            if (shots != null) form.Snapshot(Path.Combine(shots, "besar.png"));
            form.Size = new Size(500, 300);
            Check(form.Size == new Size(1000, 640), "ukuran minimum dijaga " + form.Size);

            Check(form.EdgeAt(new Point(form.Left + 1, form.Top + 1)) == 13 && form.EdgeAt(new Point(form.Left + 500, form.Bottom - 2)) == 15 &&
                  form.EdgeAt(new Point(form.Left + 500, form.Top + 300)) == 0, "tepi bisa ditarik");

            form.ToggleMaximize();
            Application.DoEvents();
            var area = Screen.FromControl(form).WorkingArea;
            Check(form.Bounds == area, "maximize pas area kerja " + form.Bounds + " / " + area);
            Check(Inside(form) && form.EdgeAt(new Point(form.Left + 1, form.Top + 1)) == 0, "maximize muat dan tepi mati");
            form.ToggleMaximize();
            Application.DoEvents();
            Check(form.Size == new Size(1000, 640), "pulih dari maximize " + form.Size);

            form.WindowState = FormWindowState.Minimized;
            Application.DoEvents();
            form.Restore();
            Application.DoEvents();
            Check(form.Size == new Size(1000, 640), "pulih dari minimize " + form.Size);

            // Animasi: nilai langsung benar, gambar menyusul.
            Motion.Enabled = true;
            var slider = (ValueControl)fader;
            slider.Value = 12;
            slider.Glide(-12);
            Check(slider.Value == 12, "animasi tidak mengubah nilai");
            var until = DateTime.Now.AddMilliseconds(450);
            while (DateTime.Now < until) { Application.DoEvents(); Thread.Sleep(10); }
            Motion.Enabled = false;
            var tabs = (Segmented)Named(form, "Mode EQ");
            tabs.Picked(0);
            Application.DoEvents();
            Check(tabs.Selected == 0 && Named(form, "Bass") != null && Inside(form), "ganti mode lewat tab");
            form.Close();
        }
    }

    class Tone : IAudioSource
    {
        public double Frequency = 1000;
        public float Amplitude = 0.5f;
        public int Started, Stopped;
        public string Device;
        public bool Available { get; set; }
        public int Rate { get { return 48000; } }
        public void Start(string guid) { Started++; Device = guid; Available = true; }
        public void Stop() { Stopped++; Available = false; }
        public void Read(float[] mono, out float left, out float right)
        {
            for (int i = 0; i < mono.Length; i++) mono[i] = Amplitude * (float)Math.Sin(2 * Math.PI * Frequency * i / Rate);
            left = Amplitude;
            right = Amplitude / 2;
        }
    }

    static int Loudest(float[] levels)
    {
        int best = 0;
        for (int i = 1; i < levels.Length; i++) if (levels[i] > levels[best]) best = i;
        return best;
    }

    static void Spectrum(string folder, string shots)
    {
        // Analisis.
        var re = new double[8]; var im = new double[8];
        re[0] = 1;
        Analyzer.Fft(re, im);
        Check(Array.TrueForAll(re, v => Math.Abs(v - 1) < 1e-9) && Array.TrueForAll(im, v => Math.Abs(v) < 1e-9), "FFT impuls rata");

        var tone = new Tone();
        var data = new float[Analyzer.Size];
        float l, r;
        foreach (var f in new[] { 100.0, 1000, 8000 })
        {
            var analyzer = new Analyzer();
            tone.Frequency = f;
            tone.Read(data, out l, out r);
            analyzer.Update(data, 48000, l, r);
            int top = Loudest(analyzer.Levels);
            Check(Analyzer.Edge(top) <= f * 1.1 && Analyzer.Edge(top + 1) >= f / 1.1, "spektrum puncak di " + f + " Hz: " + Analyzer.Edge(top));
            Check(Math.Abs(analyzer.Levels[top] - Analyzer.Scale(0.5)) < 0.06, "spektrum tinggi " + f + " Hz: " + analyzer.Levels[top]);
            Check(analyzer.Left > analyzer.Right && analyzer.Right > 0, "meter kiri/kanan");
            var silence = new float[Analyzer.Size];
            float before = analyzer.Levels[top];
            analyzer.Update(silence, 48000, 0, 0);
            Check(analyzer.Levels[top] > 0 && analyzer.Levels[top] < before, "spektrum turun perlahan");
            for (int i = 0; i < 60; i++) analyzer.Update(silence, 48000, 0, 0);
            Check(analyzer.Silent, "spektrum kembali hening");
        }

        // Pemakaian di jendela.
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "settings.json");
        File.WriteAllText(file, "{\"Settings\":{\"Hotkeys\":false,\"Mode\":1}}");
        Check(Store.Load(file).Settings.Spectrum, "pengaturan lama: spektrum aktif");
        tone = new Tone { Frequency = 440 };
        using (var form = new MainForm(file, folder))
        {
            form.SetAudioSource(tone);
            Check(tone.Started == 0, "belum menangkap sebelum jendela tampil");
            form.Show();
            Application.DoEvents();
            Check(tone.Started == 1 && tone.Device == "", "menangkap saat tampil");
            form.Frame();
            var graph = (ResponseGraph)Named(form, "Grafik respons");
            Check(graph.Spectrum != null && graph.Spectrum[Loudest(graph.Spectrum)] > 0.5f && Named(form, "Meter suara").Visible, "spektrum tampil");
            if (shots != null) { Application.DoEvents(); form.Snapshot(Path.Combine(shots, "spektrum.png")); }
            form.Hide();
            Check(tone.Stopped >= 1 && graph.Spectrum == null, "berhenti saat disembunyikan");
            form.Show();
            Application.DoEvents();
            Check(tone.Started == 2, "lanjut saat tampil lagi");
            tone.Available = false;
            form.Frame();
            Check(graph.Spectrum == null && !Named(form, "Meter suara").Visible, "tanpa perangkat: tidak digambar");
            form.Close();
        }

        // Penangkap asli tidak boleh macet atau melempar, ada perangkat suara atau tidak.
        var real = new LoopbackSource();
        real.Start("");
        Thread.Sleep(600);
        float left, right;
        real.Read(data, out left, out right);
        Console.WriteLine("loopback: " + (real.Available ? "aktif " + real.Rate + " Hz" : "tidak tersedia - " + real.Problem.Split('\r')[0]));
        Check(real.Available || real.Problem.Length > 0, "loopback memberi hasil atau alasan");
        var clock = DateTime.Now;
        real.Stop();
        real.Start("{00000000-0000-0000-0000-000000000000}");
        Thread.Sleep(200);
        Check(!real.Available, "perangkat tak dikenal tidak dipakai");
        real.Stop();
        Check((DateTime.Now - clock).TotalSeconds < 2, "loopback berhenti cepat");
    }

    [STAThread]
    static int Main(string[] args)
    {
        // Locale Indonesia memakai koma desimal; konfigurasi harus tetap memakai titik.
        Thread.CurrentThread.CurrentCulture = new CultureInfo("id-ID");
        Motion.Enabled = false; // gambar uji harus berupa keadaan akhir
        var dir = Path.Combine(Path.GetTempPath(), "eqwin-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);

        var s = new Settings();
        var text = ApoConfig.Build(s);
        Check(text.Contains("Preamp: 0 dB") && !text.Contains("Filter"), "flat = tanpa filter");

        s.Basic[0] = 6.5;
        text = ApoConfig.Build(s);
        Check(text.Contains("Filter 1: ON LSC Fc 100 Hz Gain 6.5 dB Q 0.71"), "filter bass, desimal titik");
        Check(ApoConfig.PreampDb(s) < -6, "pencegah clipping menurunkan preamp");
        s.PreventClipping = false;
        Check(Near(ApoConfig.PreampDb(s), 0), "tanpa pencegah clipping");

        s.Volume = 200;
        Check(Near(ApoConfig.PreampDb(s), 6.02), "volume 200% = +6 dB");
        s.Volume = 900;
        Check(Near(ApoConfig.PreampDb(s), 6.02), "volume dibatasi 200%");
        s.Volume = 0;
        Check(Near(ApoConfig.PreampDb(s), -120), "volume 0 = senyap");

        s.Volume = 100; s.Balance = 50;
        Check(ApoConfig.Build(s).Contains("Channel: L\r\nPreamp: -6.02 dB"), "balance kanan melemahkan kiri");
        s.Balance = -100;
        Check(ApoConfig.Build(s).Contains("Channel: R\r\nPreamp: -120 dB"), "balance penuh kiri");

        s.Enabled = false;
        Check(!ApoConfig.Build(s).Contains("Preamp"), "nonaktif = tidak ada efek");

        Check(Near(Dsp.BandDb(new Band("PK", 1000, 8, 1.41), 1000), 8), "puncak PK");
        Check(Near(Dsp.BandDb(new Band("LSC", 200, 6, 0.707), 20), 6), "low shelf");
        Check(Near(Dsp.BandDb(new Band("HSC", 4000, -6, 0.707), 20000), -6), "high shelf");
        Check(Near(Dsp.BandDb(new Band("LPQ", 1000, 0, 0.707), 1000), -3.01), "low pass -3 dB");
        Check(Near(Dsp.BandDb(new Band("HPQ", 1000, 0, 0.707), 1000), -3.01), "high pass -3 dB");
        Check(Dsp.BandDb(new Band("NO", 1000, 0, 10), 1000) < -60, "notch");

        var p = new Settings { Mode = EqMode.Parametric, DeviceGuid = "{11111111-2222-3333-4444-555555555555}" };
        p.Parametric.Add(new Band("PK", 99999, 99, 0));
        p.Parametric.Add(new Band("JAHAT\r\nInclude: x", 100, 3, 1));
        text = ApoConfig.Build(p);
        Check(text.Contains("Fc 20000 Hz Gain 24 dB Q 0.1"), "nilai dibatasi");
        Check(!text.Contains("JAHAT") && !text.Contains("Include"), "tipe tidak dikenal dibuang");
        Check(text.Contains("Device: {11111111-2222-3333-4444-555555555555}") && text.EndsWith("Device: all\r\n"), "pilihan perangkat");

        var main = Path.Combine(dir, "config.txt");
        File.WriteAllText(main, "Preamp: -6 dB\r\nInclude: example.txt\r\n");
        Check(ApoConfig.HasOtherActiveLines(dir) && !ApoConfig.IsConnected(dir), "deteksi config lain");
        ApoConfig.Connect(dir, true);
        ApoConfig.Connect(dir, true);
        var lines = File.ReadAllText(main);
        Check(ApoConfig.IsConnected(dir), "terhubung");
        Check(lines.Contains(ApoConfig.DisabledPrefix + "Include: example.txt"), "config lama dinonaktifkan, tidak dihapus");
        Check(lines.IndexOf("Include: eqwin.txt") == lines.LastIndexOf("Include: eqwin.txt"), "Include tidak dobel");
        Check(File.ReadAllText(main + ".sebelum-eqwin") == "Preamp: -6 dB\r\nInclude: example.txt\r\n", "cadangan utuh");

        File.WriteAllText(Path.Combine(dir, "eqwin.txt"), "x");
        ApoConfig.Disconnect(dir);
        Check(File.ReadAllText(main) == "Preamp: -6 dB\r\nInclude: example.txt\r\n", "disconnect memulihkan config");
        Check(!File.Exists(Path.Combine(dir, "eqwin.txt")), "disconnect menghapus eqwin.txt");

        var path = Path.Combine(dir, "data", "settings.json");
        var store = new Store();
        store.Settings.Volume = 150;
        store.Settings.Advanced[3] = -4.5;
        store.Settings.Parametric.Add(new Band("PK", 440, 2.5, 3));
        store.Presets.Add(new Preset { Name = "Uji", Mode = EqMode.Basic, Gains = new[] { 1.0, 2, 3 } });
        store.Save(path);
        store.Save(path);
        var back = Store.Load(path);
        Check(back.Settings.Volume == 150 && back.Settings.Advanced[3] == -4.5, "simpan/muat pengaturan");
        Check(back.Settings.Parametric.Count == 1 && back.Settings.Parametric[0].Freq == 440, "simpan/muat band");
        Check(back.Presets.Count == 1 && back.Presets[0].Gains[2] == 3, "simpan/muat preset");
        File.WriteAllText(path, "{rusak");
        Check(Store.Load(path).Settings.Volume == 100 && File.Exists(path + ".rusak"), "file rusak dicadangkan");

        foreach (EqMode mode in Enum.GetValues(typeof(EqMode)))
        {
            var builtin = BuiltinPresets.For(mode);
            var names = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool valid = builtin.Count > 0;
            foreach (var preset in builtin)
            {
                valid &= preset.Mode == mode && names.Add(preset.Name);
                if (mode == EqMode.Parametric)
                    valid &= preset.Bands.TrueForAll(b => Array.IndexOf(Dsp.Types, b.Type) >= 0 && b.Freq >= 20 && b.Freq <= 20000 && Math.Abs(b.Gain) <= Dsp.MaxGain && b.Q >= 0.1 && b.Q <= 30);
                else
                    valid &= preset.Gains.Length == (mode == EqMode.Basic ? 3 : 10) && Array.TrueForAll(preset.Gains, g => Math.Abs(g) <= Dsp.MaxGain);
            }
            Check(valid, "preset bawaan valid " + mode);
        }
        var mine = new Store();
        int count = mine.PresetsFor(EqMode.Basic).Count;
        mine.Presets.Add(new Preset { Name = "rock", Mode = EqMode.Basic, Gains = new[] { 9.0, 9, 9 } });
        var merged = mine.PresetsFor(EqMode.Basic);
        Check(merged.Count == count && merged.Find(x => x.Name == "rock").Gains[0] == 9 && !merged.Exists(x => x.Name == "Rock"), "preset pengguna menimpa bawaan bernama sama");
        mine.Presets.Clear();
        Check(mine.PresetsFor(EqMode.Basic).Exists(x => x.Name == "Rock"), "bawaan kembali setelah preset pengguna dihapus");

        var now = new Settings();
        var presets = new Store();
        Check(presets.Match(now, "").Name == "Flat", "pengaturan rata dikenali sebagai Flat");
        now.Basic = new[] { 4.0, -1, 3 };
        Check(presets.Match(now, "").Name == "Rock", "preset dikenali dari nilainya");
        now.Basic[0] = 4.5;
        Check(presets.Match(now, "Rock") == null, "preset yang diubah tidak lagi cocok");
        now.Mode = EqMode.Parametric;
        Check(presets.Match(now, "") == null, "Expert kosong tanpa preset");
        now.Parametric.Add(new Band("PK", 7000, -5, 3));
        Check(presets.Match(now, "").Name == "Kurangi Desis (S)", "preset Expert dikenali");

        int skipped;
        var parsed = ApoText.Parse("Preamp: -6.2 dB\r\nFilter 1: ON PK Fc 105 Hz Gain -2.3 dB Q 0.70\r\nFilter 2: OFF LSC Fc 105 Hz Gain 6 dB Q 0.71\r\n" +
            "Filter 3: ON HP Fc 30 Hz\r\nFilter 4: ON None\r\nFilter 5: ON XX Fc 10 Hz\r\nFilter: ON PK Fc 99999 Hz Gain +99 dB Q 0\r\nInclude: x.txt\r\n", out skipped);
        Check(parsed.Count == 4 && skipped == 1, "impor: jumlah band " + parsed.Count + "/" + skipped);
        Check(parsed[0].Freq == 105 && parsed[0].Gain == -2.3 && parsed[0].Q == 0.7 && !parsed[1].Enabled, "impor: nilai dan OFF");
        Check(parsed[2].Type == "HPQ" && parsed[3].Freq == 20000 && parsed[3].Gain == 24 && parsed[3].Q == 0.1, "impor: tanpa Q dan dibatasi");
        Check(ApoText.Parse("GraphicEQ: 20 -1; 21 -2", out skipped).Count == 0 && skipped == 1, "impor: GraphicEQ ditolak");

        var fakeApo = Path.Combine(Path.GetTempPath(), "eqwin-apo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(fakeApo, "config"));
        Check(!ApoConfig.EngineInstalled(fakeApo) && !ApoConfig.EngineInstalled(null) && !ApoConfig.EngineInstalled(""), "APO: folder config saja bukan APO terpasang");
        File.WriteAllText(Path.Combine(fakeApo, "EqualizerAPO.dll"), "x");
        Check(ApoConfig.EngineInstalled(fakeApo), "APO: terdeteksi bila DLL ada");
        Directory.Delete(fakeApo, true);

        var gfx = ApoText.ParseGraphic("Preamp: -3 dB\r\nGraphicEQ: 20 0; 1000 -6; 16000 6; 20000 99");
        Check(gfx != null && gfx.Length == 10 && gfx[5] == -6 && gfx[0] < 0 && gfx[0] > -1 && gfx[9] == 6, "GraphicEQ: dicuplik ke Advanced");
        Check(gfx[2] > -6 && gfx[2] < 0 && gfx[7] > -6 && gfx[7] < 6, "GraphicEQ: interpolasi di antara titik");
        Check(ApoText.ParseGraphic("Filter 1: ON PK Fc 100 Hz Gain 1 dB Q 1") == null && ApoText.ParseGraphic("GraphicEQ: 20 1") == null, "GraphicEQ: tanpa kurva valid null");

        var idx = "# Index\r\n- [Sennheiser HD 650](./oratory1990/over-ear/Sennheiser%20HD%20650) by oratory1990 on over-ear\r\n- [1MORE Aero (ANC Off)](./HypetheSonics/GRAS%20RA0045%20in-ear/1MORE%20Aero%20(ANC%20Off)) by HypetheSonics on GRAS RA0045\r\n";
        var hit = AutoEq.Search(idx, "hd  650", 5);
        Check(hit.Count == 1 && hit[0].Name == "Sennheiser HD 650" && hit[0].Source == "oratory1990", "AutoEq: cari nama");
        Check(hit[0].Url == AutoEq.Raw + "oratory1990/over-ear/Sennheiser%20HD%20650/Sennheiser%20HD%20650%20ParametricEQ.txt", "AutoEq: URL berkas");
        Check(AutoEq.Search(idx, "aero ra0045", 5).Count == 1 && AutoEq.Search(idx, "", 5).Count == 0 && AutoEq.Search(idx, "zzz", 5).Count == 0, "AutoEq: kata kunci");

        var exported = new Settings { Mode = EqMode.Parametric };
        exported.Parametric.Add(new Band("PK", 1234.5, -3.5, 2));
        var again = ApoText.Parse(ApoText.Export(exported), out skipped);
        Check(again.Count == 1 && again[0].Freq == 1234.5 && again[0].Gain == -3.5 && skipped == 0, "ekspor lalu impor sama");

        var ab = new Settings { Mode = EqMode.Basic };
        ab.Basic[0] = 3;
        ab.SwapSlot();
        Check(ab.SlotB && ab.Basic[0] == 3, "slot B dimulai sebagai salinan A");
        ab.Basic[0] = 9;
        ab.SwapSlot();
        Check(!ab.SlotB && ab.Basic[0] == 3, "kembali ke A");
        ab.SwapSlot();
        Check(ab.SlotB && ab.Basic[0] == 9, "B tersimpan");

        var on = new Settings();
        var speaker = new Device { Guid = "{a}", Name = "Speaker", HasApo = true };
        var phones = new Device { Guid = "{b}", Name = "Headphone" };
        var none = new System.Collections.Generic.List<Device>();
        var both = new System.Collections.Generic.List<Device> { speaker, phones };
        Check(Status.Diagnose(false, false, on, both).Fix == Fix.GetApo, "diagnosa: APO belum ada");
        Check(Status.Diagnose(true, false, on, both).Fix == Fix.Connect, "diagnosa: belum terhubung");
        Check(Status.Diagnose(true, true, on, none).Title == "Tidak ada perangkat suara", "diagnosa: tanpa perangkat");
        var partly = Status.Diagnose(true, true, on, both);
        Check(partly.Level == Level.Good && partly.Text.Contains("Headphone") && partly.Fix == Fix.ChooseDevices, "diagnosa: sebagian belum aktif");
        on.DeviceGuid = "{b}";
        var off = Status.Diagnose(true, true, on, both);
        Check(off.Level == Level.Warning && off.Title == "APO belum aktif", "diagnosa: perangkat terpilih tanpa APO");
        on.DeviceGuid = "{A}";
        Check(Status.Diagnose(true, true, on, both).Fix == Fix.None, "diagnosa: semua beres");
        on.DeviceGuid = "{c}";
        Check(Status.Diagnose(true, true, on, both).Title == "Perangkat tidak tersambung", "diagnosa: perangkat dicabut");
        on.Enabled = false;
        Check(Status.Diagnose(true, true, on, both).Level == Level.Off, "diagnosa: nonaktif");
        Check(Device.IsApoValue("{EC1CC9CE-FAED-4822-828A-82A81A6F018F}") && !Device.IsApoValue("{00000000-0000-0000-0000-000000000000}") && !Device.IsApoValue(null), "kenali CLSID APO");

        var wav = TestSound.Wav(1);
        int loudest = 0;
        for (int i = 44; i < wav.Length; i += 2) loudest = Math.Max(loudest, Math.Abs((int)BitConverter.ToInt16(wav, i)));
        Check(wav.Length == 44 + 44100 * 4 && BitConverter.ToInt32(wav, 40) == 44100 * 4, "suara uji: ukuran WAV");
        Check(loudest > 3000 && loudest < 30000, "suara uji: tidak senyap dan tidak pecah " + loudest);
        new System.Media.SoundPlayer(new MemoryStream(wav)).Load();

        var broken = Path.Combine(dir, "null.json");
        File.WriteAllText(broken, "{\"Settings\":{\"Mode\":9,\"Parametric\":[null]},\"Presets\":[null,{\"Name\":\"x\",\"Bands\":[null]}]}");
        var cleaned = Store.Load(broken);
        Check(cleaned.Settings.Mode == EqMode.Basic && cleaned.Settings.Parametric.Count == 0 && cleaned.Presets.Count == 1 && cleaned.Presets[0].Bands.Count == 0, "isi null dibersihkan");

        // Perangkat dicabut saat aplikasi terbuka.
        var gone = Path.Combine(dir, "cabut");
        Directory.CreateDirectory(gone);
        var chosen = new Store();
        chosen.Settings.DeviceGuid = "{11111111-2222-3333-4444-555555555555}";
        chosen.Settings.Hotkeys = false;
        chosen.Save(Path.Combine(gone, "settings.json"));
        var present = new System.Collections.Generic.List<Device> { new Device { Guid = chosen.Settings.DeviceGuid, Name = "USB DAC", HasApo = true } };
        using (var form = new MainForm(Path.Combine(gone, "settings.json"), gone, null, () => new System.Collections.Generic.List<Device>(present)))
        {
            form.Show();
            Application.DoEvents();
            Check(Named(form, "Perangkat output").Text == "USB DAC", "perangkat terpilih tampil");
            present[0] = new Device { Guid = "{99999999-2222-3333-4444-555555555555}", Name = "Lain", HasApo = true };
            form.RefreshDevices();
            Check(Named(form, "Perangkat output").Text.Contains("tidak tersambung"), "perangkat dicabut disebut");
            form.Close();
        }
        Check(Store.Load(Path.Combine(gone, "settings.json")).Settings.DeviceGuid == chosen.Settings.DeviceGuid, "pilihan perangkat dipertahankan");

        foreach (var scale in new[] { 1f, 1.5f })
        {
            Theme.Scale = scale;
            using (var dialog = new Dialog("Hubungkan EqWin", "config.txt Equalizer APO sudah berisi pengaturan lain, yang akan bertumpuk dengan EqWin.\n\nFile asli dicadangkan.",
                                           null, false, new[] { "Nonaktifkan yang lain", "Biarkan aktif", "Batal" }))
            {
                dialog.Show();
                Application.DoEvents();
                Check(Inside(dialog), "dialog muat " + scale);
                Check(dialog.Result == 2, "dialog: default = batal");
                if (args.Length > 0 && scale == 1) Snap(dialog, Path.Combine(args[0], "dialog.png"));
                dialog.Close();
            }
        }
        Theme.Scale = 1;
        using (var dialog = new Dialog("Nama preset", null, "Rock saya", false, new[] { "OK", "Batal" }))
        {
            dialog.Show();
            Application.DoEvents();
            Check(Inside(dialog) && dialog.Input.Text == "Rock saya", "dialog isian");
            if (args.Length > 0) Snap(dialog, Path.Combine(args[0], "ask.png"));
            dialog.Close();
        }

        var colors = Path.Combine(dir, "warna");
        Directory.CreateDirectory(colors);
        var colored = new Store();
        colored.Settings.Hotkeys = false;
        colored.Settings.Accent = 99;
        colored.Save(Path.Combine(colors, "settings.json"));
        using (var form = new MainForm(Path.Combine(colors, "settings.json"), colors))
        {
            form.Show();
            Application.DoEvents();
            Check(Theme.Accent == Color.FromArgb(0, 205, 130), "aksen tak dikenal kembali ke hijau");
            form.SetAccent(1);
            Check(Theme.Accent == Color.FromArgb(72, 163, 255), "aksen biru dipakai");
            Check(Inside(form), "tata letak Basic muat");
            if (args.Length > 0) { Application.DoEvents(); form.Snapshot(Path.Combine(args[0], "biru.png")); }
            form.Close();
        }
        Check(Store.Load(Path.Combine(colors, "settings.json")).Settings.Accent == 1, "aksen tersimpan");
        Theme.UseAccent(0);

        Window(Path.Combine(dir, "jendela"), args.Length > 0 ? args[0] : null);
        Spectrum(Path.Combine(dir, "spektrum"), args.Length > 0 ? args[0] : null);
        Extras(Path.Combine(dir, "tambahan"), args.Length > 0 ? args[0] : null);
        Interaction(Path.Combine(dir, "klik"));

        // UI: bangun jendela, render ke gambar, tutup, pastikan konfigurasi tertulis.
        var ui = Path.Combine(dir, "ui");
        Directory.CreateDirectory(ui);
        var demo = new Store();
        demo.Settings.Mode = EqMode.Advanced;
        demo.Settings.Advanced = new[] { 6.0, 5, 3, 1, -1, -2, 0, 2, 4, 5 };
        demo.Settings.Basic = new[] { 4.0, -2, 3 };
        demo.Save(Path.Combine(ui, "settings.json"));
        foreach (var mode in new[] { EqMode.Advanced, EqMode.Basic, EqMode.Parametric })
        {
            var st = Store.Load(Path.Combine(ui, "settings.json"));
            st.Settings.Mode = mode;
            if (mode == EqMode.Parametric && st.Settings.Parametric.Count == 0)
            {
                st.Settings.Parametric.Add(new Band("PK", 250, -3.5, 1.4));
                st.Settings.Parametric.Add(new Band("HSC", 6000, 4, 0.7));
                st.Settings.Parametric.Add(new Band("PK", 60, 5, 1.2));
                st.Settings.Parametric.Add(new Band("PK", 2000, 7, 2.5));
                st.Settings.Parametric.Add(new Band("PK", 900, -5, 2));
                st.Settings.Parametric.Add(new Band("NO", 12000, 0, 8));
            }
            st.Save(Path.Combine(ui, "settings.json"));
            using (var form = new MainForm(Path.Combine(ui, "settings.json"), ui))
            {
                form.Show();
                Application.DoEvents();
                Check(form.Width == 1000 && form.Height == 640, "ukuran jendela " + mode + " " + form.Size);
                if (args.Length > 0) form.Snapshot(Path.Combine(args[0], "eqwin-" + mode + ".png"));
                form.Close();
            }
            Check(File.ReadAllText(Path.Combine(ui, "eqwin.txt")).Contains("Filter 1:"), "UI menulis config " + mode);
        }
        Check(Store.Load(Path.Combine(ui, "settings.json")).Settings.Advanced[0] == 6, "UI tidak merusak pengaturan");

        // Layar 150%: dipaksa lewat Theme.Scale agar bisa diperiksa di layar 100%.
        Theme.Scale = 1.5f;
        foreach (var mode in new[] { EqMode.Advanced, EqMode.Basic, EqMode.Parametric })
        {
            var st = Store.Load(Path.Combine(ui, "settings.json"));
            st.Settings.Mode = mode;
            st.Save(Path.Combine(ui, "settings.json"));
            using (var form = new MainForm(Path.Combine(ui, "settings.json"), ui))
            {
                form.Show();
                Application.DoEvents();
                Check(form.Width == 1500 && form.Height == 960, "ukuran 150% " + mode + " " + form.Size);
                Check(Inside(form), "kontrol tidak keluar dari induknya 150% " + mode);
                if (args.Length > 0) form.Snapshot(Path.Combine(args[0], "eqwin-150-" + mode + ".png"));
                form.Close();
            }
        }
        Theme.Scale = 1;

        Directory.Delete(dir, true);
        Console.WriteLine((total - failed) + "/" + total + " tes lulus");
        return failed == 0 ? 0 : 1;
    }
}
