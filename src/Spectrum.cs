// Spektrum dan meter dari suara yang sedang diputar (loopback WASAPI). Hanya untuk tampilan.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace EqWin
{
    // Sumber sampel; tes memakai sumber tiruan.
    interface IAudioSource
    {
        void Start(string deviceGuid);   // "" = perangkat default
        void Stop();
        bool Available { get; }          // false bila perangkat tidak bisa dibuka
        int Rate { get; }
        // Mengisi mono dengan sampel terbaru, dan puncak kiri/kanan sejak panggilan terakhir.
        void Read(float[] mono, out float left, out float right);
    }

    class Analyzer
    {
        public const int Size = 2048, Bands = 56;
        const float Floor = -72;                       // dBFS yang digambar setinggi nol
        public readonly float[] Levels = new float[Bands];
        public float Left, Right;
        readonly double[] re = new double[Size], im = new double[Size];
        readonly double[] magnitude = new double[Size / 2];

        // Frekuensi tepi pita ke-i, logaritmik 20 Hz - 20 kHz seperti sumbu grafik.
        public static double Edge(int i) { return 20 * Math.Pow(1000, i / (double)Bands); }

        public static float Scale(double amplitude)
        {
            if (amplitude <= 0) return 0;
            return (float)Dsp.Clamp((20 * Math.Log10(amplitude) - Floor) / -Floor, 0, 1);
        }

        // Naik seketika, turun perlahan.
        static float Follow(float old, float now) { return now >= old ? now : Math.Max(now, old * 0.84f - 0.004f); }

        public void Update(float[] mono, int rate, float left, float right)
        {
            for (int i = 0; i < Size; i++)
            {
                re[i] = mono[i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (Size - 1)));
                im[i] = 0;
            }
            Fft(re, im);
            // Jendela Hann: sinus beramplitudo A menghasilkan puncak A * Size / 4.
            for (int i = 0; i < Size / 2; i++) magnitude[i] = Math.Sqrt(re[i] * re[i] + im[i] * im[i]) * 4 / Size;

            double bin = rate / (double)Size;
            for (int b = 0; b < Bands; b++)
            {
                double lo = Edge(b) / bin, hi = Edge(b + 1) / bin, top = 0;
                int first = (int)Math.Ceiling(lo), last = (int)Math.Floor(hi);
                if (first > last)
                {
                    // Pita rendah lebih sempit dari satu bin: ambil di antara dua bin terdekat.
                    double at = Math.Min((lo + hi) / 2, Size / 2 - 2);
                    int k = (int)at;
                    top = magnitude[k] + (magnitude[k + 1] - magnitude[k]) * (at - k);
                }
                else
                    for (int k = first; k <= last && k < Size / 2; k++) top = Math.Max(top, magnitude[k]);
                Levels[b] = Follow(Levels[b], Scale(top));
            }
            Left = Follow(Left, Scale(left));
            Right = Follow(Right, Scale(right));
        }

        public bool Silent
        {
            get { return Left <= 0 && Right <= 0 && Array.TrueForAll(Levels, v => v <= 0); }
        }

        public void Clear() { Array.Clear(Levels, 0, Bands); Left = Right = 0; }

        // FFT radix-2 di tempat; panjang harus pangkat dua.
        public static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j |= bit;
                if (i < j)
                {
                    double t = re[i]; re[i] = re[j]; re[j] = t;
                    t = im[i]; im[i] = im[j]; im[j] = t;
                }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double angle = -2 * Math.PI / len, wr = Math.Cos(angle), wi = Math.Sin(angle);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = i; k < i + len / 2; k++)
                    {
                        int m = k + len / 2;
                        double xr = re[m] * cr - im[m] * ci, xi = re[m] * ci + im[m] * cr;
                        re[m] = re[k] - xr; im[m] = im[k] - xi;
                        re[k] += xr; im[k] += xi;
                        double next = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = next;
                    }
                }
            }
        }
    }

    // Dua batang kiri/kanan di bilah judul.
    class LevelMeter : Painted
    {
        public float Left_, Right_;
        protected override void Draw(Graphics g)
        {
            for (int channel = 0; channel < 2; channel++)
            {
                float level = channel == 0 ? Left_ : Right_, y = H / 2f - 6 + channel * 8;
                const int cells = 32;
                float step = W / cells;
                for (int i = 0; i < cells; i++)
                {
                    var color = i >= cells - 2 ? Theme.Warn : i >= cells - 6 ? Theme.Amber : Theme.Accent;
                    using (var b = new SolidBrush(i < Math.Round(level * cells) ? color : Theme.Raised))
                        g.FillRectangle(b, i * step, y, step - 1.5f, 4);
                }
            }
        }
    }

    // Sampel diambil di thread sendiri supaya UI tidak pernah menunggu driver suara.
    class LoopbackSource : IAudioSource
    {
        readonly float[] ring = new float[Analyzer.Size];
        readonly object gate = new object();
        int position;
        float peakLeft, peakRight;
        long lastData;
        Thread thread;
        ManualResetEvent stopping;
        volatile bool available;
        volatile int rate = 48000;

        public bool Available { get { return available; } }
        public int Rate { get { return rate; } }
        public string Problem = "";

        public void Start(string deviceGuid)
        {
            Stop();
            var stop = stopping = new ManualResetEvent(false);
            thread = new Thread(() => Run(deviceGuid, stop)) { IsBackground = true, Name = "EqWin loopback" };
            thread.Start();
        }

        public void Stop()
        {
            if (thread == null) return;
            stopping.Set();
            // Driver yang macet tidak boleh menahan UI; thread latar berhenti sendiri.
            thread.Join(500);
            thread = null;
            available = false;
        }

        public void Read(float[] mono, out float left, out float right)
        {
            lock (gate)
            {
                // Loopback tidak mengirim apa pun saat hening.
                if (Environment.TickCount - lastData > 200) Array.Clear(ring, 0, ring.Length);
                for (int i = 0; i < mono.Length; i++) mono[i] = ring[(position + i) % ring.Length];
                left = peakLeft; right = peakRight;
                peakLeft = peakRight = 0;
            }
        }

        void Run(string deviceGuid, ManualResetEvent stop)
        {
            do
            {
                try { Capture(deviceGuid, stop); }
                catch (Exception ex)
                {
                    // Perangkat dicabut, dipakai eksklusif, atau tidak ada: coba lagi nanti. Semua jenis ditangkap
                    // karena error di thread ini akan mematikan aplikasi, padahal fitur ini hanya tampilan.
                    Problem = ex.Message;
                }
                available = false;
            }
            while (!stop.WaitOne(2000));
        }

        static void Check(int result) { if (result < 0) Marshal.ThrowExceptionForHR(result); }

        static string DefaultId(IMMDeviceEnumerator enumerator)
        {
            IMMDevice device;
            Check(enumerator.GetDefaultAudioEndpoint(0, 1, out device));
            try { string id; Check(device.GetId(out id)); return id; }
            finally { Marshal.ReleaseComObject(device); }
        }

        void Capture(string deviceGuid, ManualResetEvent stop)
        {
            object enumeratorObject = null, clientObject = null, captureObject = null;
            IMMDevice device = null;
            IntPtr format = IntPtr.Zero;
            try
            {
                enumeratorObject = new MMDeviceEnumerator();
                var enumerator = (IMMDeviceEnumerator)enumeratorObject;
                bool follow = string.IsNullOrEmpty(deviceGuid);
                if (follow) Check(enumerator.GetDefaultAudioEndpoint(0, 1, out device));
                else Check(enumerator.GetDevice("{0.0.0.00000000}." + deviceGuid, out device));
                string opened;
                Check(device.GetId(out opened));

                var clientId = typeof(IAudioClient).GUID;
                Check(device.Activate(ref clientId, 23, IntPtr.Zero, out clientObject));
                var client = (IAudioClient)clientObject;
                Check(client.GetMixFormat(out format));

                int tag = (ushort)Marshal.ReadInt16(format, 0), channels = Marshal.ReadInt16(format, 2),
                    samplesPerSecond = Marshal.ReadInt32(format, 4), bits = Marshal.ReadInt16(format, 14);
                if (tag == 0xFFFE) tag = Marshal.ReadInt32(format, 24); // WAVE_FORMAT_EXTENSIBLE
                bool isFloat = tag == 3 && bits == 32;
                if (channels < 1 || !(isFloat || (tag == 1 && (bits == 16 || bits == 32))))
                    throw new NotSupportedException("Format suara perangkat tidak didukung.");

                // 0x00020000 = loopback; buffer 200 ms dalam satuan 100 ns.
                Check(client.Initialize(0, 0x00020000, 2000000, 0, format, IntPtr.Zero));
                var captureId = typeof(IAudioCaptureClient).GUID;
                Check(client.GetService(ref captureId, out captureObject));
                var capture = (IAudioCaptureClient)captureObject;
                Check(client.Start());
                rate = samplesPerSecond;
                available = true;
                Problem = "";

                var floats = new float[0];
                var shorts = new short[0];
                var ints = new int[0];
                int checkedAt = Environment.TickCount;
                while (!stop.WaitOne(15))
                {
                    uint packet;
                    Check(capture.GetNextPacketSize(out packet));
                    while (packet > 0)
                    {
                        IntPtr data;
                        uint frames, flags;
                        ulong devicePosition, time;
                        Check(capture.GetBuffer(out data, out frames, out flags, out devicePosition, out time));
                        int count = (int)frames * channels;
                        if (floats.Length < count) { floats = new float[count]; shorts = new short[count]; ints = new int[count]; }
                        if ((flags & 2) != 0) Array.Clear(floats, 0, count);          // AUDCLNT_BUFFERFLAGS_SILENT
                        else if (isFloat) Marshal.Copy(data, floats, 0, count);
                        else if (bits == 16) { Marshal.Copy(data, shorts, 0, count); for (int i = 0; i < count; i++) floats[i] = shorts[i] / 32768f; }
                        else { Marshal.Copy(data, ints, 0, count); for (int i = 0; i < count; i++) floats[i] = ints[i] / 2147483648f; }
                        Check(capture.ReleaseBuffer(frames));
                        Store(floats, (int)frames, channels);
                        Check(capture.GetNextPacketSize(out packet));
                    }
                    // Perangkat default bisa diganti pengguna saat EqWin terbuka.
                    if (follow && Environment.TickCount - checkedAt > 2000)
                    {
                        checkedAt = Environment.TickCount;
                        if (DefaultId(enumerator) != opened) break;
                    }
                }
                client.Stop();
            }
            finally
            {
                if (format != IntPtr.Zero) Marshal.FreeCoTaskMem(format);
                foreach (var com in new[] { captureObject, clientObject, device, enumeratorObject })
                    if (com != null) Marshal.ReleaseComObject(com);
            }
        }

        void Store(float[] samples, int frames, int channels)
        {
            lock (gate)
            {
                for (int i = 0; i < frames; i++)
                {
                    float left = samples[i * channels], right = channels > 1 ? samples[i * channels + 1] : left;
                    peakLeft = Math.Max(peakLeft, Math.Abs(left));
                    peakRight = Math.Max(peakRight, Math.Abs(right));
                    ring[position] = (left + right) / 2;
                    position = (position + 1) % ring.Length;
                }
                if (frames > 0) lastData = Environment.TickCount;
            }
        }

        // Antarmuka Core Audio; urutan metode mengikuti vtable aslinya.
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
            [PreserveSig] int OpenPropertyStore(int access, out IntPtr store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }

        [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioClient
        {
            [PreserveSig] int Initialize(int shareMode, int flags, long duration, long periodicity, IntPtr format, IntPtr session);
            [PreserveSig] int GetBufferSize(out uint frames);
            [PreserveSig] int GetStreamLatency(out long latency);
            [PreserveSig] int GetCurrentPadding(out uint frames);
            [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
            [PreserveSig] int GetMixFormat(out IntPtr format);
            [PreserveSig] int GetDevicePeriod(out long normal, out long minimum);
            [PreserveSig] int Start();
            [PreserveSig] int Stop();
            [PreserveSig] int Reset();
            [PreserveSig] int SetEventHandle(IntPtr handle);
            [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
        }

        [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioCaptureClient
        {
            [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong time);
            [PreserveSig] int ReleaseBuffer(uint frames);
            [PreserveSig] int GetNextPacketSize(out uint frames);
        }
    }
}
