// Tes logika inti dan UI dasar. Semua file ditulis ke folder sementara.
using System;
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

    [STAThread]
    static int Main(string[] args)
    {
        // Locale Indonesia memakai koma desimal; konfigurasi harus tetap memakai titik.
        Thread.CurrentThread.CurrentCulture = new CultureInfo("id-ID");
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
