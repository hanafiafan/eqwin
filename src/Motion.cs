// Animasi pendek berbasis timer UI.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EqWin
{
    static class Motion
    {
        class Tween { public object Key; public Control Owner; public Action<float> Step; public long Start; public int Duration; }

        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int param, out bool value, int flags);

        static readonly List<Tween> running = new List<Tween>();
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static Timer timer;
        public static bool Enabled = SystemAllows();

        // Mengikuti pengaturan Windows "Efek animasi".
        static bool SystemAllows()
        {
            bool on;
            return !SystemParametersInfo(0x1042, 0, out on, 0) || on;
        }

        // step menerima 0..1 (sudah dilunakkan). Animasi baru dengan key sama menggantikan yang lama.
        public static void Run(object key, Control owner, int milliseconds, Action<float> step)
        {
            running.RemoveAll(t => t.Key == key);
            if (!Enabled || !owner.IsHandleCreated || !owner.Visible)
            {
                step(1);
                return;
            }
            step(0);
            running.Add(new Tween { Key = key, Owner = owner, Step = step, Start = clock.ElapsedMilliseconds, Duration = milliseconds });
            if (timer == null)
            {
                timer = new Timer { Interval = 15 };
                timer.Tick += delegate { Tick(); };
            }
            timer.Start();
        }

        static void Tick()
        {
            foreach (var t in running.ToArray())
            {
                float p = Math.Min(1f, (clock.ElapsedMilliseconds - t.Start) / (float)t.Duration);
                if (t.Owner.IsDisposed) { running.Remove(t); continue; }
                float inverse = 1 - p;
                t.Step(1 - inverse * inverse * inverse);
                if (p >= 1) running.Remove(t);
            }
            if (running.Count == 0) timer.Stop();
        }
    }
}
