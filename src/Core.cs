// Logika inti EqWin: model, penulisan konfigurasi Equalizer APO, kurva respons.
// Tidak bergantung pada UI supaya bisa dites sendiri.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace EqWin
{
    public enum EqMode { Basic, Advanced, Parametric }

    public class Band
    {
        public bool Enabled = true;
        public string Type = "PK";
        public double Freq = 1000;
        public double Gain = 0;
        public double Q = 1.41;

        public Band() { }
        public Band(string type, double freq, double gain, double q)
        {
            Type = type; Freq = freq; Gain = gain; Q = q;
        }
        public Band Clone() { var b = new Band(Type, Freq, Gain, Q); b.Enabled = Enabled; return b; }
    }

    public class Settings
    {
        public bool Enabled = true;
        public double Volume = 100;      // persen, 0..200
        public double Balance = 0;       // -100 (kiri) .. 100 (kanan)
        public bool PreventClipping = true;
        public string DeviceGuid = "";   // kosong = semua perangkat
        public EqMode Mode = EqMode.Basic;
        public double[] Basic = new double[3];
        public double[] Advanced = new double[10];
        public List<Band> Parametric = new List<Band>();
        public EqState Other;            // isi slot A/B yang sedang tidak dipakai
        public bool SlotB;
        public bool Hotkeys = true;
        public int Accent;               // indeks warna aksen
        public bool Spectrum = true;     // spektrum suara langsung di grafik
        public int Channels;             // indeks ChannelNames: stereo, mono, tukar

        public static readonly string[] ChannelNames = { "Stereo", "Mono", "Tukar kiri/kanan" };

        // Memakai salinan, supaya riwayat tidak ikut berubah saat diedit lagi.
        public void Restore(EqState state)
        {
            Mode = state.Mode;
            Basic = (double[])state.Basic.Clone();
            Advanced = (double[])state.Advanced.Clone();
            Parametric = state.Parametric.ConvertAll(b => b.Clone());
        }

        public EqState Capture()
        {
            return new EqState { Mode = Mode, Basic = (double[])Basic.Clone(), Advanced = (double[])Advanced.Clone(),
                                 Parametric = Parametric.ConvertAll(b => b.Clone()) };
        }

        // Tukar slot A/B. Pertama kali, slot B dimulai sebagai salinan A.
        public void SwapSlot()
        {
            var next = Other ?? Capture();
            Other = Capture();
            Mode = next.Mode; Basic = next.Basic; Advanced = next.Advanced; Parametric = next.Parametric;
            SlotB = !SlotB;
        }
    }

    // Pengaturan EQ saja (tanpa volume, balance, atau perangkat).
    public class EqState
    {
        public EqMode Mode;
        public double[] Basic;
        public double[] Advanced;
        public List<Band> Parametric;
    }

    // Riwayat nilai EQ untuk Urungkan/Ulangi. Ganti mode saja tidak dihitung sebagai langkah.
    public class History
    {
        public const int Limit = 50;
        readonly List<EqState> items = new List<EqState>();
        int at = -1;

        static string Key(EqState s) { return new JavaScriptSerializer().Serialize(new object[] { s.Basic, s.Advanced, s.Parametric }); }

        public bool CanUndo { get { return at > 0; } }
        public bool CanRedo { get { return at < items.Count - 1; } }
        public void Clear() { items.Clear(); at = -1; }

        public void Record(EqState state)
        {
            if (at >= 0 && Key(items[at]) == Key(state)) { items[at].Mode = state.Mode; return; }
            items.RemoveRange(at + 1, items.Count - at - 1);
            items.Add(state);
            if (items.Count > Limit) items.RemoveAt(0);
            at = items.Count - 1;
        }

        public EqState Undo() { return CanUndo ? items[--at] : null; }
        public EqState Redo() { return CanRedo ? items[++at] : null; }
    }

    public class Preset
    {
        public string Category = "";     // submenu untuk preset bawaan; "" = tingkat atas
        public string Name = "";
        public EqMode Mode;
        public double[] Gains;
        public List<Band> Bands;
    }

    public class Store
    {
        public Settings Settings = new Settings();
        public List<Preset> Presets = new List<Preset>();

        public static Store Load(string path)
        {
            if (!File.Exists(path)) return new Store();
            try
            {
                var s = new JavaScriptSerializer().Deserialize<Store>(File.ReadAllText(path)) ?? new Store();
                s.Sanitize();
                return s;
            }
            catch (Exception)
            {
                // Simpan file rusak supaya preset tidak hilang diam-diam.
                File.Copy(path, path + ".rusak", true);
                return new Store();
            }
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Files.WriteAtomic(path, new JavaScriptSerializer().Serialize(this));
        }

        void Sanitize()
        {
            if (Settings == null) Settings = new Settings();
            if (Presets == null) Presets = new List<Preset>();
            var s = Settings;
            Presets.RemoveAll(p => p == null || p.Name == null);
            foreach (var p in Presets) if (p.Bands != null) p.Bands.RemoveAll(b => b == null || b.Type == null);
            if (!Enum.IsDefined(typeof(EqMode), s.Mode)) s.Mode = EqMode.Basic;
            if (s.Parametric != null) s.Parametric.RemoveAll(b => b == null || b.Type == null);
            s.Volume = Dsp.Clamp(s.Volume, 0, 200);
            if (s.Channels < 0 || s.Channels >= Settings.ChannelNames.Length) s.Channels = 0;
            s.Balance = Dsp.Clamp(s.Balance, -100, 100);
            s.Basic = Fit(s.Basic, 3);
            s.Advanced = Fit(s.Advanced, 10);
            if (s.Parametric == null) s.Parametric = new List<Band>();
            if (s.DeviceGuid == null) s.DeviceGuid = "";
            if (s.Other != null)
            {
                s.Other.Basic = Fit(s.Other.Basic, 3);
                s.Other.Advanced = Fit(s.Other.Advanced, 10);
                if (s.Other.Parametric == null) s.Other.Parametric = new List<Band>();
                s.Other.Parametric.RemoveAll(b => b == null || b.Type == null);
                if (!Enum.IsDefined(typeof(EqMode), s.Other.Mode)) s.Other.Mode = EqMode.Basic;
            }
        }

        // Preset bawaan lalu preset pengguna. Nama yang sama: milik pengguna yang dipakai.
        public List<Preset> PresetsFor(EqMode mode)
        {
            var own = Presets.FindAll(p => p.Mode == mode);
            var list = BuiltinPresets.For(mode).FindAll(b => !own.Exists(p => string.Equals(p.Name, b.Name, StringComparison.OrdinalIgnoreCase)));
            list.AddRange(own);
            return list;
        }

        // Preset yang nilainya sama dengan pengaturan sekarang; "prefer" menang bila ada beberapa.
        public Preset Match(Settings s, string prefer)
        {
            var found = PresetsFor(s.Mode).FindAll(p => Same(p, s));
            return found.Find(p => p.Name == prefer) ?? (found.Count > 0 ? found[0] : null);
        }

        static bool Same(Preset p, Settings s)
        {
            if (s.Mode != EqMode.Parametric)
            {
                var now = s.Mode == EqMode.Basic ? s.Basic : s.Advanced;
                var saved = Fit(p.Gains, now.Length);
                for (int i = 0; i < now.Length; i++) if (Math.Abs(now[i] - saved[i]) > 0.01) return false;
                return true;
            }
            var bands = p.Bands ?? new List<Band>();
            if (bands.Count != s.Parametric.Count) return false;
            for (int i = 0; i < bands.Count; i++)
            {
                Band a = bands[i], b = s.Parametric[i];
                if (a.Enabled != b.Enabled || a.Type != b.Type || Math.Abs(a.Freq - b.Freq) > 0.01 ||
                    Math.Abs(a.Gain - b.Gain) > 0.01 || Math.Abs(a.Q - b.Q) > 0.001) return false;
            }
            return true;
        }

        public static double[] Fit(double[] a, int n)
        {
            var r = new double[n];
            if (a != null) Array.Copy(a, r, Math.Min(n, a.Length));
            return r;
        }
    }

    // Preset bawaan. Tidak disimpan ke settings.json.
    public static class BuiltinPresets
    {
        static Preset G(EqMode mode, string name, params double[] gains) { return new Preset { Name = name, Mode = mode, Gains = gains }; }
        static Preset B(string name, params double[] gains) { return G(EqMode.Basic, name, gains); }
        static Preset A(string name, params double[] gains) { return G(EqMode.Advanced, name, gains); }
        static Preset P(string name, params Band[] bands) { return new Preset { Name = name, Mode = EqMode.Parametric, Bands = new List<Band>(bands) }; }

        static Preset[] In(string category, params Preset[] presets)
        {
            foreach (var p in presets) p.Category = category;
            return presets;
        }

        static List<Preset> Join(params Preset[][] groups)
        {
            var list = new List<Preset>();
            foreach (var group in groups) list.AddRange(group);
            return list;
        }

        public static List<Preset> For(EqMode mode)
        {
            if (mode == EqMode.Basic) return Join(
                //               bass  mid treble
                In("",
                B("Flat",           0,  0,  0)),
                In("Dasar",
                B("Bass Booster",   6,  0,  0),
                B("Bass Reducer",  -6,  0,  0),
                B("Treble Booster", 0,  0,  6),
                B("Treble Reducer", 0,  0, -6),
                B("Loudness",       6, -1,  4),
                B("Hangat",         3,  1, -2),
                B("Cerah",         -1,  1,  4)),
                In("Musik",
                B("Rock",           4, -1,  3),
                B("Pop",           -1,  3,  1),
                B("Jazz",           3,  0,  2),
                B("Classical",      2,  0,  2),
                B("Dangdut",        5,  1,  3),
                B("Hip-Hop",        6, -2,  2)),
                In("Film & Game",
                B("Film",           4,  2,  2),
                B("Gaming",         2,  1,  4),
                B("Mode Malam",    -5,  2, -2)),
                In("Suara",
                B("Vocal Booster", -2,  4,  1),
                B("Podcast",       -5,  3,  1)));
            if (mode == EqMode.Advanced) return Join(
                //                 32  64 125 250 500  1k  2k  4k  8k 16k
                In("",
                A("Flat",           0,  0,  0,  0,  0,  0,  0,  0,  0,  0)),
                In("Dasar",
                A("Bass Booster",   6,  5,  4,  2,  1,  0,  0,  0,  0,  0),
                A("Bass Reducer",  -6, -5, -4, -2, -1,  0,  0,  0,  0,  0),
                A("Treble Booster", 0,  0,  0,  0,  0,  1,  2,  4,  5,  6),
                A("Treble Reducer", 0,  0,  0,  0,  0, -1, -2, -4, -5, -6),
                A("Loudness", 6,  5,  3,  1,  0, -1,  0,  2,  4,  5),
                A("Deep", 5,  4,  3,  2,  1,  0, -1, -2, -4, -5),
                A("Small Speakers", 5,  4,  4,  3,  1,  0, -1, -2, -3, -4)),
                In("Musik",
                A("Acoustic",       4,  4,  3,  1,  2,  1,  3,  3,  3,  2),
                A("Classic",      9.5,7.5,  6,  5, -3, -3,  0,4.5,6.5,7.5),
                A("Classical",      4,  3,  2,  2, -1, -1,  0,  2,  3,  3),
                A("Dance", 4,  6,  5,  2,  0,  1,  3,  4,  4,  2),
                A("Dangdut", 5,  6,  5,  2,  0,  1,  2,  3,  4,  3),
                A("Electronic", 4,  4,  2,  0, -2, -1,  1,  3,  4,  5),
                A("Hip-Hop", 6,  5,  3,  1, -1, -1,  1,  1,  2,  3),
                A("Jazz", 3,  3,  2,  1, -1, -1,  0,  1,  3,  4),
                A("K-Pop", 3,  4,  3,  0, -1,  1,  3,  3,  4,  3),
                A("Latin",          4,  3,  0,  0, -2, -2, -2,  0,  3,  4),
                A("Live Konser",   -2,  0,  2,  3,  3,  3,  2,  2,  3,  2),
                A("Lo-Fi",          3,  4,  3,  1,  0, -1, -2, -4, -6, -9),
                A("Lounge", -3, -2,  0,  2,  3,  3,  1,  0,  1,  1),
                A("Metal",          5,  4,  1, -2, -3,  0,  3,  5,  5,  4),
                A("Piano",          3,  2,  0,  2,  3,  1,  3,  4,  3,  3),
                A("Pop",           -2, -1,  0,  2,  4,  4,  2,  0, -1, -2),
                A("R&B", 4,  6,  5,  2, -1, -1,  1,  3,  3,  4),
                A("Reggae",         3,  2,  0, -3,  0,  3,  4,  2,  1,  0),
                A("Rock",           5,  4,  3,  1, -1, -1,  1,  2,  4,  5)),
                In("Film & Game",
                A("Film",           4,  5,  3,  0, -1,  1,  3,  3,  2,  2),
                A("Gaming FPS", -4, -3, -2,  0,  0,  1,  3,  5,  4,  2),
                A("Gaming Imersif", 5,  5,  3,  0, -1,  0,  1,  3,  4,  3),
                A("Mode Malam",    -7, -6, -3,  0,  2,  3,  2,  0, -2, -4)),
                In("Suara",
                A("Podcast", -6, -5, -3,  0,  2,  3,  3,  2,  0, -2),
                A("Spoken Word", -5, -3, -1,  1,  3,  4,  5,  4,  2,  0),
                A("Vocal Booster", -2, -3, -2,  0,  2,  4,  4,  3,  1, -1)));
            return Join(
                In("Musik",
                P("Bass Hangat", new Band("LSC", 90, 5, 0.7), new Band("PK", 300, -2, 1)),
                P("Sub Bass Dalam", new Band("LSC", 55, 6, 0.8), new Band("PK", 180, -2, 1)),
                P("Udara & Kilau", new Band("HSC", 10000, 4, 0.7), new Band("PK", 3500, -1.5, 1.5))),
                In("Film & Game",
                P("Dialog Film Jelas", new Band("LSC", 120, -3, 0.7), new Band("PK", 2500, 4, 0.9), new Band("PK", 5000, 2, 1.5)),
                P("Langkah Kaki (Game)", new Band("HPQ", 60, 0, 0.7), new Band("PK", 200, -3, 1), new Band("PK", 3000, 5, 1.2), new Band("PK", 6000, 3, 2)),
                P("Malam Tanpa Gedebuk", new Band("HPQ", 90, 0, 0.7), new Band("LSC", 150, -4, 0.7), new Band("HSC", 7000, -3, 0.7))),
                In("Suara",
                P("Vokal Jernih", new Band("HPQ", 80, 0, 0.7), new Band("PK", 300, -3, 1.2), new Band("PK", 3000, 4, 1)),
                P("Suara Telepon", new Band("HPQ", 300, 0, 0.7), new Band("HPQ", 300, 0, 0.7), new Band("LPQ", 3400, 0, 0.7), new Band("LPQ", 3400, 0, 0.7), new Band("PK", 1800, 3, 0.8)),
                P("Radio Lawas", new Band("HPQ", 200, 0, 0.7), new Band("HPQ", 200, 0, 0.7), new Band("LPQ", 5000, 0, 0.7), new Band("LPQ", 5000, 0, 0.7), new Band("PK", 1500, 4, 1))),
                In("Perbaikan",
                P("Kurangi Desis (S)", new Band("PK", 7000, -5, 3)),
                P("Kurangi Dengung Ruangan", new Band("PK", 125, -4, 2), new Band("PK", 250, -2, 1.5)),
                P("Kurangi Suara Sengau", new Band("PK", 1000, -4, 2)),
                P("Kurangi Suara Menusuk", new Band("PK", 3200, -4, 2), new Band("PK", 6000, -2, 2)),
                P("Hilangkan Dengung 50 Hz", new Band("NO", 50, 0, 10), new Band("NO", 100, 0, 10), new Band("NO", 150, 0, 10)),
                P("Hilangkan Dengung 60 Hz", new Band("NO", 60, 0, 10), new Band("NO", 120, 0, 10), new Band("NO", 180, 0, 10)),
                P("Buang Gemuruh", new Band("HPQ", 40, 0, 0.7))));
        }
    }

    public static class Files
    {
        public static void WriteAtomic(string path, string text)
        {
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }

    public static class Dsp
    {
        public static readonly string[] Types = { "PK", "LSC", "HSC", "LPQ", "HPQ", "NO" };
        public static readonly double[] AdvancedFreqs = { 32, 64, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
        public const double MaxGain = 24;
        const double Fs = 48000;

        public static double Clamp(double v, double lo, double hi)
        {
            if (double.IsNaN(v)) return lo > 0 ? lo : Math.Min(Math.Max(0, lo), hi);
            return v < lo ? lo : v > hi ? hi : v;
        }

        public static bool UsesGain(string type) { return type == "PK" || type == "LSC" || type == "HSC"; }

        public static List<Band> ActiveBands(Settings s)
        {
            var list = new List<Band>();
            if (s.Mode == EqMode.Basic)
            {
                list.Add(new Band("LSC", 100, s.Basic[0], 0.707));
                list.Add(new Band("PK", 1000, s.Basic[1], 0.707));
                list.Add(new Band("HSC", 8000, s.Basic[2], 0.707));
            }
            else if (s.Mode == EqMode.Advanced)
            {
                for (int i = 0; i < AdvancedFreqs.Length; i++)
                    list.Add(new Band("PK", AdvancedFreqs[i], s.Advanced[i], 1.41));
            }
            else list.AddRange(s.Parametric);

            var result = new List<Band>();
            foreach (var source in list)
            {
                if (!source.Enabled || Array.IndexOf(Types, source.Type) < 0) continue;
                var b = source.Clone();
                b.Freq = Clamp(b.Freq, 20, 20000);
                b.Gain = Clamp(b.Gain, -MaxGain, MaxGain);
                b.Q = Clamp(b.Q, 0.1, 30);
                if (UsesGain(b.Type) && Math.Abs(b.Gain) < 0.05) continue;
                result.Add(b);
            }
            return result;
        }

        // Respons satu filter biquad (rumus RBJ Audio EQ Cookbook) dalam dB.
        public static double BandDb(Band b, double f)
        {
            double A = Math.Pow(10, b.Gain / 40), w0 = 2 * Math.PI * b.Freq / Fs;
            double c = Math.Cos(w0), al = Math.Sin(w0) / (2 * b.Q), sq = 2 * Math.Sqrt(A) * al;
            double b0, b1, b2, a0, a1, a2;
            switch (b.Type)
            {
                case "LSC":
                    b0 = A * ((A + 1) - (A - 1) * c + sq); b1 = 2 * A * ((A - 1) - (A + 1) * c); b2 = A * ((A + 1) - (A - 1) * c - sq);
                    a0 = (A + 1) + (A - 1) * c + sq; a1 = -2 * ((A - 1) + (A + 1) * c); a2 = (A + 1) + (A - 1) * c - sq; break;
                case "HSC":
                    b0 = A * ((A + 1) + (A - 1) * c + sq); b1 = -2 * A * ((A - 1) + (A + 1) * c); b2 = A * ((A + 1) + (A - 1) * c - sq);
                    a0 = (A + 1) - (A - 1) * c + sq; a1 = 2 * ((A - 1) - (A + 1) * c); a2 = (A + 1) - (A - 1) * c - sq; break;
                case "LPQ":
                    b0 = (1 - c) / 2; b1 = 1 - c; b2 = b0; a0 = 1 + al; a1 = -2 * c; a2 = 1 - al; break;
                case "HPQ":
                    b0 = (1 + c) / 2; b1 = -(1 + c); b2 = b0; a0 = 1 + al; a1 = -2 * c; a2 = 1 - al; break;
                case "NO":
                    b0 = 1; b1 = -2 * c; b2 = 1; a0 = 1 + al; a1 = -2 * c; a2 = 1 - al; break;
                default:
                    b0 = 1 + al * A; b1 = -2 * c; b2 = 1 - al * A; a0 = 1 + al / A; a1 = -2 * c; a2 = 1 - al / A; break;
            }
            double w = 2 * Math.PI * f / Fs;
            double num = Mag2(b0, b1, b2, w), den = Mag2(a0, a1, a2, w);
            return 10 * Math.Log10(Math.Max(num / den, 1e-12));
        }

        static double Mag2(double x0, double x1, double x2, double w)
        {
            double re = x0 + x1 * Math.Cos(w) + x2 * Math.Cos(2 * w);
            double im = x1 * Math.Sin(w) + x2 * Math.Sin(2 * w);
            return re * re + im * im;
        }

        public static double ResponseDb(List<Band> bands, double f)
        {
            double sum = 0;
            foreach (var b in bands) sum += BandDb(b, f);
            return sum;
        }

        public static double PeakDb(List<Band> bands)
        {
            double peak = 0;
            for (int i = 0; i <= 600; i++)
                peak = Math.Max(peak, ResponseDb(bands, 20 * Math.Pow(1000, i / 600.0)));
            foreach (var b in bands) peak = Math.Max(peak, ResponseDb(bands, b.Freq));
            return peak;
        }
    }

    // Format teks filter Equalizer APO, dipakai juga oleh berkas ParametricEQ dari AutoEq.
    public static class ApoText
    {
        public const int MaxBands = 31;
        static readonly Regex Line = new Regex(
            @"^Filter\s*\d*\s*:\s*(ON|OFF)\s+(\w+)(?:\s+Fc\s+([\d.,]+)\s*Hz)?(?:\s+Gain\s+([+-]?[\d.,]+)\s*dB)?(?:\s+Q\s+([\d.,]+))?\s*$",
            RegexOptions.IgnoreCase);

        // "skipped" = baris filter yang tidak bisa dipakai. Baris Preamp diabaikan (dihitung ulang oleh EqWin).
        public static List<Band> Parse(string text, out int skipped)
        {
            var bands = new List<Band>();
            skipped = 0;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("GraphicEQ", StringComparison.OrdinalIgnoreCase)) { skipped++; continue; }
                if (!line.StartsWith("Filter", StringComparison.OrdinalIgnoreCase)) continue;
                var m = Line.Match(line);
                var type = m.Success ? m.Groups[2].Value.ToUpperInvariant() : "";
                if (type == "NONE") continue;
                if (type == "PEQ") type = "PK";
                if (type == "LS") type = "LSC";
                if (type == "HS") type = "HSC";
                if (type == "LP") type = "LPQ";
                if (type == "HP") type = "HPQ";
                double freq, gain = 0, q = type == "NO" ? 30 : 0.707;
                if (Array.IndexOf(Dsp.Types, type) < 0 || bands.Count >= MaxBands || !Number(m.Groups[3], out freq) ||
                    (m.Groups[4].Success && !Number(m.Groups[4], out gain)) || (m.Groups[5].Success && !Number(m.Groups[5], out q)))
                {
                    skipped++;
                    continue;
                }
                var band = new Band(type, Dsp.Clamp(freq, 20, 20000), Dsp.Clamp(gain, -Dsp.MaxGain, Dsp.MaxGain), Dsp.Clamp(q, 0.1, 30));
                band.Enabled = m.Groups[1].Value.ToUpperInvariant() == "ON";
                bands.Add(band);
            }
            return bands;
        }

        // Baris "GraphicEQ: f g; f g; ..." dibaca sebagai kurva, lalu dicuplik pada 10 frekuensi mode Advanced
        // (interpolasi linear pada sumbu frekuensi log). null bila tidak ada baris GraphicEQ yang valid.
        public static double[] ParseGraphic(string text)
        {
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (!line.StartsWith("GraphicEQ", StringComparison.OrdinalIgnoreCase)) continue;
                int colon = line.IndexOf(':');
                if (colon < 0) continue;
                var pts = new List<double[]>();
                foreach (var pair in line.Substring(colon + 1).Split(';'))
                {
                    var p = pair.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    double f, g;
                    if (p.Length != 2 || !double.TryParse(p[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out f) ||
                        !double.TryParse(p[1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out g) || f <= 0) continue;
                    pts.Add(new[] { Math.Log(f), g });
                }
                if (pts.Count < 2) continue;
                pts.Sort((a, b) => a[0].CompareTo(b[0]));
                var result = new double[Dsp.AdvancedFreqs.Length];
                for (int i = 0; i < result.Length; i++)
                {
                    double x = Math.Log(Dsp.AdvancedFreqs[i]), y = pts[0][1];
                    if (x >= pts[pts.Count - 1][0]) y = pts[pts.Count - 1][1];
                    else if (x > pts[0][0])
                        for (int k = 1; k < pts.Count; k++)
                            if (x <= pts[k][0])
                            {
                                double span = pts[k][0] - pts[k - 1][0];
                                y = span <= 0 ? pts[k][1] : pts[k - 1][1] + (pts[k][1] - pts[k - 1][1]) * (x - pts[k - 1][0]) / span;
                                break;
                            }
                    result[i] = Math.Round(Dsp.Clamp(y, -Dsp.MaxGain, Dsp.MaxGain), 1);
                }
                return result;
            }
            return null;
        }

        static bool Number(Group g, out double v)
        {
            v = 0;
            return g.Success && double.TryParse(g.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        static string N(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        public static string Filter(int number, Band b)
        {
            return "Filter " + number + ": " + (b.Enabled ? "ON " : "OFF ") + b.Type + " Fc " + N(b.Freq) + " Hz" +
                   (Dsp.UsesGain(b.Type) ? " Gain " + N(b.Gain) + " dB" : "") + " Q " + N(b.Q);
        }

        // Mengekspor EQ yang sedang aktif, apa pun modenya.
        public static string Export(Settings s)
        {
            var bands = Dsp.ActiveBands(s);
            var sb = new StringBuilder("Preamp: " + N(-Dsp.PeakDb(bands)) + " dB\r\n");
            for (int i = 0; i < bands.Count; i++) sb.Append(Filter(i + 1, bands[i]) + "\r\n");
            return sb.ToString();
        }
    }

    public class Device
    {
        public string Guid, Name;
        public bool HasApo;
        public override string ToString() { return Name; }

        // Equalizer APO terpasang pada perangkat bila CLSID-nya tercatat di FxProperties
        // (aturan yang sama dengan DeviceAPOInfo.cpp milik Equalizer APO).
        static readonly string[] ApoIds = { "{eacd2258-fcac-4ff4-b36d-419e924a6d79}", "{ec1cc9ce-faed-4822-828a-82a81a6f018f}" };
        static readonly string[] FxValues = { "1", "2", "5", "6", "7" };

        public static bool IsApoValue(object value)
        {
            var text = value as string;
            return text != null && Array.Exists(ApoIds, id => id.Equals(text, StringComparison.OrdinalIgnoreCase));
        }

        // Perangkat output yang sedang aktif.
        public static List<Device> List()
        {
            var list = new List<Device>();
            try
            {
                using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var root = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render"))
                {
                    if (root == null) return list;
                    foreach (var id in root.GetSubKeyNames())
                        using (var key = root.OpenSubKey(id))
                        using (var props = key.OpenSubKey("Properties"))
                        using (var fx = key.OpenSubKey("FxProperties"))
                        {
                            // 1 = perangkat aktif
                            if (props == null || Convert.ToInt32(key.GetValue("DeviceState", 0)) != 1) continue;
                            var name = props.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2") as string;
                            var adapter = props.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6") as string;
                            list.Add(new Device
                            {
                                Guid = id,
                                Name = name + (adapter == null ? "" : " (" + adapter + ")"),
                                HasApo = fx != null && Array.Exists(FxValues, n => IsApoValue(fx.GetValue("{d04e05a6-594b-4fb6-a80d-01af5eed7d1d}," + n)))
                            });
                        }
                }
            }
            catch (Exception ex)
            {
                // Daftar perangkat bersifat opsional; EQ untuk semua perangkat tetap jalan.
                if (!(ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException)) throw;
            }
            return list;
        }
    }

    public enum Level { Good, Warning, Error, Off }
    public enum Fix { None, GetApo, Connect, ChooseDevices }

    public class Status
    {
        public Level Level;
        public string Title, Text;
        public Fix Fix;
        public Status(Level level, string title, string text, Fix fix) { Level = level; Title = title; Text = text; Fix = fix; }

        // Mencari alasan paling mungkin kenapa suara tidak berubah.
        public static Status Diagnose(bool hasApo, bool connected, Settings s, List<Device> devices)
        {
            if (!hasApo) return new Status(Level.Error, "Equalizer APO belum ada", "Suara belum berubah. Pasang, pilih perangkat Anda, restart, lalu buka EqWin lagi.", Fix.GetApo);
            if (!connected) return new Status(Level.Warning, "Belum terhubung", "Equalizer APO ditemukan. Hubungkan supaya pengaturan EqWin dipakai.", Fix.Connect);
            if (!s.Enabled) return new Status(Level.Off, "Equalizer nonaktif", "Nyalakan saklar di kiri atas untuk memakai EQ lagi.", Fix.None);
            if (devices.Count == 0) return new Status(Level.Warning, "Tidak ada perangkat suara", "Windows tidak melihat speaker atau headphone yang aktif.", Fix.None);

            var targets = devices;
            if (s.DeviceGuid.Length > 0)
            {
                targets = devices.FindAll(d => d.Guid.Equals(s.DeviceGuid, StringComparison.OrdinalIgnoreCase));
                if (targets.Count == 0) return new Status(Level.Warning, "Perangkat tidak tersambung", "Perangkat yang dipilih tidak aktif. Sambungkan lagi, atau pilih perangkat lain di bawah.", Fix.None);
            }
            var missing = targets.FindAll(d => !d.HasApo);
            if (missing.Count == targets.Count)
                return new Status(Level.Warning, "APO belum aktif", "Equalizer APO belum dipasang pada " + missing[0].Name + ". Centang perangkat itu, lalu restart.", Fix.ChooseDevices);
            if (missing.Count > 0)
                return new Status(Level.Good, "Terhubung", "Belum aktif di " + missing[0].Name + (missing.Count > 1 ? " dan " + (missing.Count - 1) + " lainnya" : "") + ". Centang bila itu yang Anda pakai.", Fix.ChooseDevices);
            return new Status(Level.Good, "Terhubung", "Perubahan langsung diterapkan ke suara.", Fix.None);
        }
    }

    // Derau merah muda untuk mendengar efek EQ: berisi semua frekuensi.
    public static class TestSound
    {
        public static byte[] Wav(int seconds = 4)
        {
            const int rate = 44100;
            int frames = rate * seconds;
            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + frames * 4); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(rate); w.Write(rate * 4); w.Write((short)4); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(frames * 4);
            var random = new Random(1);
            double b0 = 0, b1 = 0, b2 = 0;
            for (int i = 0; i < frames; i++)
            {
                // Filter derau merah muda dari Paul Kellet (versi ringkas).
                double white = random.NextDouble() * 2 - 1;
                b0 = 0.99765 * b0 + white * 0.0990460;
                b1 = 0.96300 * b1 + white * 0.2965164;
                b2 = 0.57000 * b2 + white * 1.0526913;
                var sample = (short)(Dsp.Clamp((b0 + b1 + b2 + white * 0.1848) * 0.06, -0.9, 0.9) * short.MaxValue);
                w.Write(sample); w.Write(sample);
            }
            w.Flush();
            return stream.ToArray();
        }
    }

    public static class ApoConfig
    {
        // Registri dan folder config bisa tersisa setelah APO dicopot; yang menentukan adalah DLL mesinnya.
        public static bool EngineInstalled(string installPath)
        {
            return !string.IsNullOrEmpty(installPath) && File.Exists(Path.Combine(installPath, "EqualizerAPO.dll"));
        }

        public const string FileName = "eqwin.txt";
        const string IncludeLine = "Include: " + FileName;
        public const string DisabledPrefix = "# [dinonaktifkan EqWin] ";

        static string N(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        public static double VolumeDb(double percent)
        {
            return percent <= 0 ? -120 : 20 * Math.Log10(percent / 100);
        }

        // Preamp total: volume, dikurangi puncak EQ bila pencegah clipping aktif.
        // Penguatan volume di atas 100% memang disengaja, jadi tidak ikut dipotong.
        public static double PreampDb(Settings s)
        {
            double db = VolumeDb(Dsp.Clamp(s.Volume, 0, 200));
            if (s.PreventClipping) db -= Dsp.PeakDb(Dsp.ActiveBands(s));
            return db;
        }

        public static string Build(Settings s)
        {
            var sb = new StringBuilder("# Dibuat otomatis oleh EqWin. Perubahan manual akan ditimpa.\r\n");
            if (!s.Enabled) return sb.Append("# EqWin sedang nonaktif.\r\n").ToString();

            Guid guid;
            if (Guid.TryParse(s.DeviceGuid, out guid)) sb.Append("Device: " + guid.ToString("B") + "\r\n");
            sb.Append("Channel: all\r\n");
            sb.Append("Preamp: " + N(PreampDb(s)) + " dB\r\n");

            if (s.Channels == 1) sb.Append("Copy: L=0.5*L+0.5*R R=0.5*L+0.5*R\r\n");
            else if (s.Channels == 2) sb.Append("Copy: L=R R=L\r\n");

            double bal = Dsp.Clamp(s.Balance, -100, 100);
            if (Math.Abs(bal) >= 1)
            {
                // Balance hanya melemahkan sisi yang berlawanan.
                double cut = VolumeDb(100 - Math.Abs(bal));
                sb.Append("Channel: " + (bal > 0 ? "L" : "R") + "\r\nPreamp: " + N(cut) + " dB\r\nChannel: all\r\n");
            }

            int n = 1;
            foreach (var b in Dsp.ActiveBands(s))
                sb.Append(ApoText.Filter(n++, b) + "\r\n");
            sb.Append("Device: all\r\n");
            return sb.ToString();
        }

        public static bool IsConnected(string configDir)
        {
            var main = Path.Combine(configDir, "config.txt");
            if (!File.Exists(main)) return false;
            foreach (var line in File.ReadAllLines(main))
                if (line.Trim().Equals(IncludeLine, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool HasOtherActiveLines(string configDir)
        {
            var main = Path.Combine(configDir, "config.txt");
            if (!File.Exists(main)) return false;
            foreach (var raw in File.ReadAllLines(main))
            {
                var line = raw.Trim();
                if (line.Length > 0 && !line.StartsWith("#") && !line.Equals(IncludeLine, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // Menambahkan Include ke config.txt. File asli dicadangkan lebih dulu.
        public static void Connect(string configDir, bool disableOthers)
        {
            if (IsConnected(configDir)) return;
            var main = Path.Combine(configDir, "config.txt");
            var lines = new List<string>();
            if (File.Exists(main))
            {
                var backup = main + ".sebelum-eqwin";
                if (!File.Exists(backup)) File.Copy(main, backup);
                lines.AddRange(File.ReadAllLines(main));
            }
            if (disableOthers)
                for (int i = 0; i < lines.Count; i++)
                    if (lines[i].Trim().Length > 0 && !lines[i].Trim().StartsWith("#"))
                        lines[i] = DisabledPrefix + lines[i];
            lines.Add("Device: all");
            lines.Add("Channel: all");
            lines.Add(IncludeLine);
            Files.WriteAtomic(main, string.Join("\r\n", lines.ToArray()) + "\r\n");
        }

        // Kebalikan Connect: hapus baris tambahan EqWin dan aktifkan lagi pengaturan lama.
        public static void Disconnect(string configDir)
        {
            var main = Path.Combine(configDir, "config.txt");
            if (IsConnected(configDir))
            {
                var lines = new List<string>(File.ReadAllLines(main));
                int i = lines.FindLastIndex(l => l.Trim().Equals(IncludeLine, StringComparison.OrdinalIgnoreCase));
                lines.RemoveAt(i);
                foreach (var added in new[] { "Channel: all", "Device: all" })
                    if (i > 0 && lines[i - 1] == added) lines.RemoveAt(--i);
                for (int j = 0; j < lines.Count; j++)
                    if (lines[j].StartsWith(DisabledPrefix)) lines[j] = lines[j].Substring(DisabledPrefix.Length);
                Files.WriteAtomic(main, string.Join("\r\n", lines.ToArray()) + "\r\n");
            }
            File.Delete(Path.Combine(configDir, FileName));
        }
    }
}

namespace EqWin
{
    // Pencarian profil AutoEq (github.com/jaakkopasanen/AutoEq). Hanya diakses saat pengguna memintanya.
    public static class AutoEq
    {
        public const string Raw = "https://raw.githubusercontent.com/jaakkopasanen/AutoEq/master/results/";
        public const string IndexUrl = Raw + "INDEX.md";
        static readonly Regex Entry = new Regex(@"^- \[(.+?)\]\(\./(.+?)\) by (.+?) on (.+?)\s*$");

        public class Item
        {
            public string Name, Source, Target, Path;
            public override string ToString() { return Name + "  (" + Source + ", " + Target + ")"; }
            // Berkas hasil memakai nama folder terakhir + " ParametricEQ.txt".
            public string Url { get { return Raw + Path + "/" + Path.Substring(Path.LastIndexOf('/') + 1) + "%20ParametricEQ.txt"; } }
        }

        // Semua kata kunci harus ada di nama, sumber, atau target; huruf besar/kecil diabaikan.
        public static List<Item> Search(string index, string query, int max)
        {
            var words = query.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var found = new List<Item>();
            if (words.Length == 0) return found;
            foreach (var raw in index.Split('\n'))
            {
                var m = Entry.Match(raw.TrimEnd('\r'));
                if (!m.Success) continue;
                var item = new Item { Name = m.Groups[1].Value, Path = m.Groups[2].Value, Source = m.Groups[3].Value, Target = m.Groups[4].Value };
                var hay = (item.Name + " " + item.Source + " " + item.Target).ToLowerInvariant();
                if (Array.TrueForAll(words, w => hay.Contains(w))) { found.Add(item); if (found.Count >= max) break; }
            }
            return found;
        }
    }
}
