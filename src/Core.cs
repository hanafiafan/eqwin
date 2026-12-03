// Logika inti EqWin: model, penulisan konfigurasi Equalizer APO, kurva respons.
// Tidak bergantung pada UI supaya bisa dites sendiri.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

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
    }

    public class Preset
    {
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
            s.Volume = Dsp.Clamp(s.Volume, 0, 200);
            s.Balance = Dsp.Clamp(s.Balance, -100, 100);
            s.Basic = Fit(s.Basic, 3);
            s.Advanced = Fit(s.Advanced, 10);
            if (s.Parametric == null) s.Parametric = new List<Band>();
            if (s.DeviceGuid == null) s.DeviceGuid = "";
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

        public static List<Preset> For(EqMode mode)
        {
            if (mode == EqMode.Basic) return new List<Preset>
            {
                //               bass  mid treble
                B("Flat",           0,  0,  0),
                B("Bass Booster",   6,  0,  0),
                B("Bass Reducer",  -6,  0,  0),
                B("Treble Booster", 0,  0,  6),
                B("Treble Reducer", 0,  0, -6),
                B("Vocal Booster", -2,  4,  1),
                B("Loudness",       6, -1,  4),
                B("Rock",           4, -1,  3),
                B("Pop",           -1,  3,  1),
                B("Jazz",           3,  0,  2),
                B("Classical",      2,  0,  2),
            };
            if (mode == EqMode.Advanced) return new List<Preset>
            {
                //                 32  64 125 250 500  1k  2k  4k  8k 16k
                A("Flat",           0,  0,  0,  0,  0,  0,  0,  0,  0,  0),
                A("Acoustic",       4,  4,  3,  1,  2,  1,  3,  3,  3,  2),
                A("Bass Booster",   6,  5,  4,  2,  1,  0,  0,  0,  0,  0),
                A("Bass Reducer",  -6, -5, -4, -2, -1,  0,  0,  0,  0,  0),
                A("Classical",      4,  3,  2,  2, -1, -1,  0,  2,  3,  3),
                A("Dance",          4,  6,  5,  0,  2,  3,  5,  4,  3,  0),
                A("Deep",           5,  4,  2,  1,  3,  2,  1, -2, -4, -5),
                A("Electronic",     4,  4,  1,  0, -2,  2,  1,  2,  4,  5),
                A("Hip-Hop",        5,  4,  2,  3, -1, -1,  2, -1,  2,  3),
                A("Jazz",           4,  3,  1,  2, -2, -2,  0,  1,  3,  4),
                A("Latin",          4,  3,  0,  0, -2, -2, -2,  0,  3,  4),
                A("Loudness",       6,  4,  0,  0, -2,  0, -1, -4,  5,  1),
                A("Lounge",        -3, -2, -1,  1,  4,  3,  0, -1,  2,  1),
                A("Piano",          3,  2,  0,  2,  3,  1,  3,  4,  3,  3),
                A("Pop",           -2, -1,  0,  2,  4,  4,  2,  0, -1, -2),
                A("R&B",            3,  7,  5,  1, -2, -1,  2,  3,  3,  4),
                A("Rock",           5,  4,  3,  1, -1, -1,  1,  2,  4,  5),
                A("Small Speakers", 5,  4,  4,  3,  1,  0, -1, -2, -3, -4),
                A("Spoken Word",   -4, -1,  0,  1,  4,  5,  5,  4,  2, -1),
                A("Treble Booster", 0,  0,  0,  0,  0,  1,  2,  4,  5,  6),
                A("Treble Reducer", 0,  0,  0,  0,  0, -1, -2, -4, -5, -6),
                A("Vocal Booster", -2, -3, -3,  1,  4,  4,  3,  2,  0, -2),
            };
            return new List<Preset>
            {
                P("Bass Hangat", new Band("LSC", 90, 5, 0.7), new Band("PK", 300, -2, 1)),
                P("Vokal Jernih", new Band("HPQ", 80, 0, 0.7), new Band("PK", 300, -3, 1.2), new Band("PK", 3000, 4, 1)),
                P("Kurangi Desis (S)", new Band("PK", 7000, -5, 3)),
                P("Hilangkan Dengung 50 Hz", new Band("NO", 50, 0, 10), new Band("NO", 100, 0, 10)),
                P("Buang Gemuruh", new Band("HPQ", 40, 0, 0.7)),
                P("Suara Telepon", new Band("HPQ", 300, 0, 0.7), new Band("LPQ", 3400, 0, 0.7)),
            };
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

    public static class ApoConfig
    {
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

            double bal = Dsp.Clamp(s.Balance, -100, 100);
            if (Math.Abs(bal) >= 1)
            {
                // Balance hanya melemahkan sisi yang berlawanan.
                double cut = VolumeDb(100 - Math.Abs(bal));
                sb.Append("Channel: " + (bal > 0 ? "L" : "R") + "\r\nPreamp: " + N(cut) + " dB\r\nChannel: all\r\n");
            }

            int n = 1;
            foreach (var b in Dsp.ActiveBands(s))
            {
                sb.Append("Filter " + n++ + ": ON " + b.Type + " Fc " + N(b.Freq) + " Hz");
                if (Dsp.UsesGain(b.Type)) sb.Append(" Gain " + N(b.Gain) + " dB");
                sb.Append(" Q " + N(b.Q) + "\r\n");
            }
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
