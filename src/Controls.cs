// Kontrol gambar sendiri bertema gelap.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EqWin
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(9, 11, 17);
        public static readonly Color Panel = Color.FromArgb(19, 23, 34);
        public static readonly Color Field = Color.FromArgb(12, 15, 24);
        public static readonly Color Raised = Color.FromArgb(32, 38, 55);
        public static readonly Color Line = Color.FromArgb(37, 44, 63);
        public static readonly Color Text = Color.FromArgb(236, 240, 250);
        public static readonly Color Dim = Color.FromArgb(124, 136, 164);
        public static readonly string[] AccentNames = { "Hijau", "Biru", "Ungu", "Oranye" };
        static readonly Color[] Accents = { Color.FromArgb(0, 205, 130), Color.FromArgb(72, 163, 255), Color.FromArgb(167, 132, 255), Color.FromArgb(255, 158, 66) };
        public static Color Accent = Accents[0];
        public static readonly Color OnAccent = Color.FromArgb(8, 18, 24);

        // Mengembalikan indeks yang dipakai; nilai di luar daftar kembali ke hijau.
        public static int UseAccent(int index)
        {
            if (index < 0 || index >= Accents.Length) index = 0;
            Accent = Accents[index];
            return index;
        }
        public static readonly Color Warn = Color.FromArgb(244, 112, 96);
        public static readonly Color Amber = Color.FromArgb(240, 180, 60);

        static readonly Color[] Bands =
        {
            Color.FromArgb(255, 140, 60), Color.FromArgb(250, 184, 50), Color.FromArgb(225, 215, 60),
            Color.FromArgb(150, 220, 60), Color.FromArgb(70, 210, 90), Color.FromArgb(40, 210, 160),
            Color.FromArgb(45, 200, 225), Color.FromArgb(65, 140, 245), Color.FromArgb(115, 95, 240),
            Color.FromArgb(175, 85, 225)
        };
        public static Color Band(int i) { return Bands[i % Bands.Length]; }

        // Faktor skala layar (1 = 100%). Tata letak dan gambar ditulis dalam piksel 100%.
        public static float Scale = 1;
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        // Ukuran huruf dalam poin, diikat ke Scale dan bukan ke DPI sistem.
        public static Font MakeFont(float points, bool semibold = false)
        {
            return new Font(semibold ? "Segoe UI Semibold" : "Segoe UI", points * 96 / 72 * Scale, GraphicsUnit.Pixel);
        }

        // TextRenderer tidak mengikuti transformasi Graphics, jadi koordinatnya dihitung sendiri.
        public static void Label(Graphics g, string text, Font font, Color color, float x, float y)
        {
            var state = g.Save();
            g.ResetTransform();
            TextRenderer.DrawText(g, text, font, new Point(S(x), S(y)), color);
            g.Restore(state);
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, Color color, RectangleF r, float radius)
        {
            using (var b = new SolidBrush(color))
            using (var p = Round(r, radius)) g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, Color color, RectangleF r, float radius)
        {
            using (var pen = new Pen(color))
            using (var p = Round(r, radius)) g.DrawPath(pen, p);
        }

        public static void Center(Graphics g, string text, Font font, Color color, RectangleF r)
        {
            var state = g.Save();
            g.ResetTransform();
            TextRenderer.DrawText(g, text, font, new Rectangle(S(r.X), S(r.Y), S(r.Width), S(r.Height)), color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            g.Restore(state);
        }

        // Lambang EqWin: tiga fader. Sama dengan assets\EqWin.ico.
        public static void Logo(Graphics g, RectangleF r)
        {
            float u = r.Width / 64f;
            using (var pen = new Pen(Accent, 6 * u) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                foreach (var x in new[] { 14, 32, 50 }) g.DrawLine(pen, r.X + x * u, r.Y + 8 * u, r.X + x * u, r.Y + 56 * u);
            var knobs = new[] { new PointF(14, 22), new PointF(32, 44), new PointF(50, 28) };
            using (var b = new SolidBrush(Color.White))
                foreach (var k in knobs) g.FillEllipse(b, r.X + (k.X - 8) * u, r.Y + (k.Y - 8) * u, 16 * u, 16 * u);
        }
    }

    abstract class Painted : Control
    {
        protected Painted()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
        }

        // Ukuran dalam piksel 100%, dipakai semua Draw.
        protected float W { get { return Width / Theme.Scale; } }
        protected float H { get { return Height / Theme.Scale; } }
        protected RectangleF Area_ { get { return new RectangleF(0, 0, W, H); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.ScaleTransform(Theme.Scale, Theme.Scale);
            Draw(e.Graphics);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Theme.Dim) { DashStyle = DashStyle.Dot })
                    e.Graphics.DrawRectangle(pen, 0, 0, W - 1, H - 1);
        }

        protected abstract void Draw(Graphics g);
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnForeColorChanged(EventArgs e) { Invalidate(); base.OnForeColorChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    }

    // Kotak nilai membulat (hanya tampil).
    class Pill : Painted
    {
        public Color Fill = Theme.Field;
        protected override void Draw(Graphics g)
        {
            Theme.Fill(g, Fill, new RectangleF(0, 0, W - 1, H - 1), 5);
            Theme.Center(g, Text, Font, ForeColor, Area_);
        }
    }

    // Titik penanda status koneksi.
    class Dot : Painted
    {
        protected override void Draw(Graphics g)
        {
            float cx = W / 2f, cy = H / 2f;
            using (var glow = new SolidBrush(Color.FromArgb(45, ForeColor))) g.FillEllipse(glow, cx - 14, cy - 14, 28, 28);
            using (var core = new SolidBrush(ForeColor)) g.FillEllipse(core, cx - 7, cy - 7, 14, 14);
        }
    }

    class LogoMark : Painted
    {
        protected override void Draw(Graphics g) { Theme.Logo(g, new RectangleF(0, 0, W - 1, H - 1)); }
    }

    // Dasar knob dan fader: nilai, keyboard, roda mouse, klik ganda = nilai awal.
    abstract class ValueControl : Painted
    {
        public double Min = 0, Max = 100, Default = 0, Step = 1;
        public event EventHandler ValueChanged;
        double value;
        protected bool Hover;

        public double Value
        {
            get { return value; }
            set
            {
                var v = Dsp.Clamp(value, Min, Max);
                if (v == this.value) return;
                this.value = v;
                progress = 1;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        // Nilai yang digambar; berbeda dari Value hanya selama animasi.
        double from;
        float progress = 1;
        protected double Shown { get { return progress >= 1 ? value : from + (value - from) * progress; } }
        protected double Ratio { get { return (Shown - Min) / (Max - Min); } }

        public void Glide(double previous)
        {
            if (Math.Abs(previous - value) < 1e-6) return;
            from = previous;
            Motion.Run(this, this, 260, p => { progress = p; Invalidate(); });
        }

        protected ValueControl() { SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, true); TabStop = true; Cursor = Cursors.Hand; }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right) Value += Step;
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left) Value -= Step;
            else if (e.KeyCode == Keys.Home) Value = Default;
            base.OnKeyDown(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e) { Value += Math.Sign(e.Delta) * Step; base.OnMouseWheel(e); }
        protected override void OnDoubleClick(EventArgs e) { Value = Default; base.OnDoubleClick(e); }
    }

    class Knob : ValueControl
    {
        public bool Logarithmic;
        public double WarnAbove = double.MaxValue;
        int lastY;
        double position;

        double ToPos(double v) { return Logarithmic ? Math.Log(v / Min) / Math.Log(Max / Min) : (v - Min) / (Max - Min); }
        double FromPos(double p) { return Logarithmic ? Min * Math.Pow(Max / Min, p) : Min + p * (Max - Min); }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); lastY = e.Y; position = ToPos(Value); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y != lastY)
            {
                position = Dsp.Clamp(position + (lastY - e.Y) / (150.0 * Theme.Scale), 0, 1);
                lastY = e.Y;
                Value = FromPos(position);
            }
            base.OnMouseMove(e);
        }

        protected override void Draw(Graphics g)
        {
            float size = Math.Min(W, H) - 4;
            float width = size > 90 ? 5 : size > 45 ? 3.5f : 2.5f;
            float cx = W / 2, cy = H / 2;
            bool ticks = size > 55;
            float ring = size / 2 - (ticks ? 8 : 2);
            var r = new RectangleF(cx - ring, cy - ring, ring * 2, ring * 2);
            float sweep = (float)(270 * Dsp.Clamp(ToPos(Shown), 0, 1));
            var color = Shown > WarnAbove ? Theme.Warn : Theme.Accent;
            // Knob dua arah (gain, balance) terisi dari tengah, bukan dari kiri.
            float start = Min < 0 ? 270 : 135, length = 135 + sweep - start;

            if (ticks)
                for (int i = 0; i <= 18; i++)
                {
                    double t = (135 + i * 15) * Math.PI / 180;
                    float angle = 135 + i * 15;
                    bool lit = angle >= Math.Min(start, start + length) - 1 && angle <= Math.Max(start, start + length) + 1 && Math.Abs(length) > 0.5f;
                    float x = cx + (float)Math.Cos(t) * (size / 2 - 2), y = cy + (float)Math.Sin(t) * (size / 2 - 2);
                    using (var b = new SolidBrush(lit ? color : Theme.Line)) g.FillEllipse(b, x - 1.3f, y - 1.3f, 2.6f, 2.6f);
                }

            using (var track = new Pen(Theme.Raised, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(track, r, 135, 270);
            if (Math.Abs(length) > 0.5f)
            {
                using (var glow = new Pen(Color.FromArgb(Hover ? 80 : 45, color), width + 5) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(glow, r, start, length);
                using (var arc = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(arc, r, start, length);
            }

            var cap = RectangleF.Inflate(r, -width - 3, -width - 3);
            using (var shadow = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillEllipse(shadow, cap.X, cap.Y + 3, cap.Width, cap.Height);
            using (var b = new LinearGradientBrush(RectangleF.Inflate(cap, 1, 1), Color.FromArgb(58, 67, 92), Color.FromArgb(22, 27, 40), 90f))
                g.FillEllipse(b, cap);
            using (var rim = new Pen(Hover ? color : Color.FromArgb(72, 84, 112))) g.DrawEllipse(rim, cap);

            double a = (135 + sweep) * Math.PI / 180;
            float distance = cap.Width / 2 - Math.Max(4, cap.Width * 0.13f), dot = Math.Max(2.2f, cap.Width * 0.055f);
            float px = cx + (float)Math.Cos(a) * distance, py = cy + (float)Math.Sin(a) * distance;
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, px - dot, py - dot, dot * 2, dot * 2);
        }
    }

    class Fader : ValueControl
    {
        const int Margin_ = 10;
        void FromY(int y) { Value = Math.Round((Max - (Max - Min) * (y / Theme.Scale - Margin_) / (H - 2.0 * Margin_)) * 10) / 10; }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left && e.Clicks == 1) FromY(e.Y); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) FromY(e.Y); base.OnMouseMove(e); }

        protected override void Draw(Graphics g)
        {
            float cx = W / 2f, top = Margin_, h = H - 2 * Margin_;
            using (var tick = new Pen(Theme.Line))
                for (int i = 0; i <= 8; i++)
                {
                    float y = top + h * i / 8, len = i % 4 == 0 ? 7 : 3;
                    g.DrawLine(tick, cx - 10 - len, y, cx - 10, y);
                    g.DrawLine(tick, cx + 10, y, cx + 10 + len, y);
                }
            Theme.Fill(g, Color.FromArgb(4, 6, 10), new RectangleF(cx - 4, top - 3, 8, h + 6), 4);
            Theme.Stroke(g, Theme.Line, new RectangleF(cx - 4, top - 3, 8, h + 6), 4);

            float thumb = top + h * (float)(1 - Ratio);
            float zero = top + h * (float)(Max / (Max - Min));
            if (Enabled && Math.Abs(thumb - zero) > 1)
            {
                var fill = new RectangleF(cx - 2, Math.Min(thumb, zero), 4, Math.Abs(thumb - zero));
                using (var glow = new SolidBrush(Color.FromArgb(55, Theme.Accent))) g.FillRectangle(glow, RectangleF.Inflate(fill, 4, 0));
                using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, fill);
            }

            var cap = new RectangleF(cx - 13, thumb - 9, 26, 18);
            Theme.Fill(g, Color.FromArgb(110, 0, 0, 0), new RectangleF(cap.X, cap.Y + 3, cap.Width, cap.Height), 5);
            using (var path = Theme.Round(cap, 5))
            using (var metal = new LinearGradientBrush(RectangleF.Inflate(cap, 1, 1), Color.FromArgb(104, 117, 148), Color.FromArgb(42, 50, 70), 90f))
                g.FillPath(metal, path);
            Theme.Stroke(g, Hover && Enabled ? Theme.Accent : Color.FromArgb(128, 142, 175), cap, 5);
            using (var line = new Pen(Enabled ? Theme.Accent : Theme.Dim, 2)) g.DrawLine(line, cx - 8, thumb, cx + 8, thumb);
        }
    }

    // Tombol datar. Icon: "" (teks), "down" (dropdown), "check" (kotak centang berwarna).
    class FlatBtn : Painted
    {
        public string Icon = "";
        public bool Checked, Primary;
        public Glyph Glyph;
        public Color HoverFill = Color.Empty;
        public Color Swatch = Color.Empty; // kosong = warna aksen
        public Color Fill = Theme.Raised;
        bool hover;

        public FlatBtn() { SetStyle(ControlStyles.StandardDoubleClick, false); SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void Draw(Graphics g)
        {
            var r = new RectangleF(0, 0, W - 1, H - 1);
            if (Icon == "check")
            {
                float s = Math.Min(W, H) - 4;
                var box = new RectangleF((W - s) / 2, (H - s) / 2, s, s);
                Theme.Fill(g, Checked ? (Swatch.IsEmpty ? Theme.Accent : Swatch) : Theme.Field, box, 4);
                if (!Checked) Theme.Stroke(g, hover ? Theme.Dim : Theme.Line, box, 4);
                else
                    using (var pen = new Pen(Theme.OnAccent, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLines(pen, new[] { new PointF(box.X + s * .25f, box.Y + s * .52f), new PointF(box.X + s * .43f, box.Y + s * .70f), new PointF(box.X + s * .76f, box.Y + s * .32f) });
                return;
            }

            var back = Primary ? Theme.Accent : Fill;
            if (hover) back = !HoverFill.IsEmpty ? HoverFill : back == Color.Transparent ? Theme.Raised : ControlPaint.Light(back, 0.2f);
            if (back != Color.Transparent) Theme.Fill(g, back, r, 6);

            var text = Area_;
            if (Icon == "down")
            {
                text.Width -= 24;
                text.X += 8;
                using (var pen = new Pen(Theme.Dim, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, new[] { new PointF(W - 19, H / 2f - 2), new PointF(W - 15, H / 2f + 2), new PointF(W - 11, H / 2f - 2) });
            }
            var ink = Primary ? Theme.OnAccent : ForeColor;
            if (Glyph != Glyph.None) Glyphs.Draw(g, Glyph, ink, W / 2, H / 2);
            else Theme.Center(g, Text, Font, ink, text);
        }
    }

    // Saklar bentuk pil.
    class Toggle : Painted
    {
        bool on;
        float position;
        public event EventHandler CheckedChanged;
        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                float start = position, target = on ? 1 : 0;
                Motion.Run(this, this, 160, p => { position = start + (target - start) * p; Invalidate(); });
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }
        public Toggle() { SetStyle(ControlStyles.Selectable, true); SetStyle(ControlStyles.StandardDoubleClick, false); TabStop = true; Cursor = Cursors.Hand; }
        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Checked = !Checked; base.OnKeyDown(e); }
        protected override void Draw(Graphics g)
        {
            var r = new RectangleF(1, 1, W - 3, H - 3);
            Theme.Fill(g, on ? Theme.Accent : Theme.Raised, r, r.Height / 2);
            float d = r.Height - 6;
            using (var b = new SolidBrush(on ? Color.White : Theme.Dim))
                g.FillEllipse(b, r.Left + 3 + (r.Width - d - 6) * position, r.Top + 3, d, d);
        }
    }

    // Pilihan bersegmen dengan penanda yang bergeser.
    class Segmented : Painted
    {
        public string[] Items = new string[0];
        public Action<int> Picked;
        int selected, hover = -1;
        float position;

        public Segmented() { SetStyle(ControlStyles.Selectable, true); SetStyle(ControlStyles.StandardDoubleClick, false); TabStop = true; Cursor = Cursors.Hand; }

        public int Selected
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                float start = position;
                selected = value;
                Motion.Run(this, this, 220, p => { position = start + (selected - start) * p; Invalidate(); });
            }
        }

        int At(int x) { return Math.Max(0, Math.Min(Items.Length - 1, x * Items.Length / Math.Max(1, Width))); }
        void Pick(int i) { if (i >= 0 && i < Items.Length && Picked != null) Picked(i); }
        protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.X); if (i != hover) { hover = i; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) Pick(At(e.X)); base.OnMouseDown(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Pick(selected - 1);
            else if (e.KeyCode == Keys.Right) Pick(selected + 1);
            base.OnKeyDown(e);
        }

        protected override void Draw(Graphics g)
        {
            var frame = new RectangleF(0, 0, W - 1, H - 1);
            Theme.Fill(g, Theme.Field, frame, H / 2 - 1);
            Theme.Stroke(g, Theme.Line, frame, H / 2 - 1);
            float w = (W - 6) / Math.Max(1, Items.Length);
            var pill = new RectangleF(3 + position * w, 3, w, H - 7);
            Theme.Fill(g, Color.FromArgb(50, Theme.Accent), RectangleF.Inflate(pill, 2, 2), H / 2 - 1);
            Theme.Fill(g, Theme.Accent, pill, pill.Height / 2);
            for (int i = 0; i < Items.Length; i++)
                Theme.Center(g, Items[i], Font, Math.Abs(position - i) < 0.5f ? Theme.OnAccent : i == hover ? Theme.Text : Theme.Dim,
                             new RectangleF(3 + i * w, 2, w, H - 5));
        }
    }

    // Panel membulat. BackColor = warna isi, Outer = warna di balik sudut.
    class Card : Panel
    {
        public Color Outer = Theme.Back;
        public bool Border = true;

        public Card()
        {
            BackColor = Theme.Panel;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Outer);
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(Theme.Scale, Theme.Scale);
            var r = new RectangleF(0, 0, Width / Theme.Scale - 1, Height / Theme.Scale - 1);
            Theme.Fill(g, BackColor, r, 14);
            if (Border)
            {
                Theme.Stroke(g, Theme.Line, r, 14);
                using (var shine = new Pen(Color.FromArgb(28, 255, 255, 255))) g.DrawLine(shine, 14, 1, r.Width - 14, 1);
            }
            g.Restore(state);
        }
    }

    // Titik yang bisa diseret di grafik: satu per band.
    class Handle
    {
        public double Freq, Gain;
        public bool MoveFreq, MoveGain, Enabled;
    }

    class ResponseGraph : Painted
    {
        public List<Band> Bands = new List<Band>();
        public List<Handle> Handles = new List<Handle>();
        public bool Active = true;
        public bool CanAdd;                         // mode Expert: tambah/hapus band dari grafik
        public Action<int, double, double> Moved;   // indeks, frekuensi, gain
        public Action<int, int> Wheeled;            // indeks, arah
        public Action<int> ResetRequested, RemoveRequested;
        public Action<double, double> AddRequested; // frekuensi, gain
        const double Range = 24;
        int drag = -1, hover = -1;
        Point pressed;
        bool moving;

        public ResponseGraph() { SetStyle(ControlStyles.Selectable, true); }

        public float[] Spectrum;   // tinggi 0..1 per pita logaritmik, atau null

        double[] morphFrom;
        float morph = 1;
        double TotalAt(int i) { return Active ? Dsp.ResponseDb(Bands, Freq(i / 340.0)) : 0; }

        // Kurva sebelum perubahan, untuk diteruskan ke Morph.
        public double[] Samples()
        {
            var result = new double[341];
            for (int i = 0; i < result.Length; i++) result[i] = TotalAt(i);
            return result;
        }

        public void Morph(double[] previous)
        {
            morphFrom = previous;
            Motion.Run(this, this, 280, p => { morph = p; Invalidate(); });
        }

        float Y(double db) { return (float)(H / 2.0 - Dsp.Clamp(db, -Range, Range) / Range * (H / 2.0 - 6)); }
        float X(double f) { return (float)(Math.Log10(f / 20.0) / 3 * (W - 1)); }
        static double Freq(double t) { return 20 * Math.Pow(1000, t); }
        double FreqAt(int x) { return Math.Round(Freq(Dsp.Clamp(x / Theme.Scale / (W - 1), 0, 1))); }
        double DbAt(int y) { return Math.Round(Dsp.Clamp((H / 2.0 - y / Theme.Scale) / (H / 2.0 - 6) * Range, -Range, Range) * 10) / 10; }
        static Color ColorOf(double freq) { return Theme.Band((int)(Math.Log10(Dsp.Clamp(freq, 20, 20000) / 20.0) / 3 * 9.99)); }

        // Posisi titik dalam piksel kontrol.
        public Point HandlePoint(int i) { return new Point(Theme.S(X(Handles[i].Freq)), Theme.S(Y(Handles[i].Gain))); }

        int HitTest(Point p)
        {
            int best = -1;
            double nearest = 12 * Theme.Scale;
            for (int i = 0; i < Handles.Count; i++)
            {
                var h = HandlePoint(i);
                double d = Math.Sqrt((h.X - p.X) * (h.X - p.X) + (h.Y - p.Y) * (h.Y - p.Y));
                if (d <= nearest) { nearest = d; best = i; }
            }
            return best;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int hit = HitTest(e.Location);
            if (e.Button == MouseButtons.Left) { drag = hit; pressed = e.Location; moving = false; }
            else if (e.Button == MouseButtons.Right && hit >= 0 && CanAdd && RemoveRequested != null) { hover = -1; RemoveRequested(hit); }
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (drag >= 0 && drag < Handles.Count && e.Button == MouseButtons.Left)
            {
                // Klik biasa tidak boleh menggeser nilai: tunggu sampai pointer benar-benar diseret.
                moving |= Math.Abs(e.X - pressed.X) > 2 || Math.Abs(e.Y - pressed.Y) > 2;
                var h = Handles[drag];
                if (moving && Moved != null) Moved(drag, h.MoveFreq ? FreqAt(e.X) : h.Freq, h.MoveGain ? DbAt(e.Y) : h.Gain);
            }
            else
            {
                int hit = HitTest(e.Location);
                Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
                if (hit != hover) { hover = hit; Invalidate(); }
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) { drag = -1; Invalidate(); base.OnMouseUp(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int hit = HitTest(e.Location);
            if (hit >= 0 && Wheeled != null) Wheeled(hit, Math.Sign(e.Delta));
            base.OnMouseWheel(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int hit = HitTest(e.Location);
                drag = -1;
                if (hit >= 0) { if (ResetRequested != null) ResetRequested(hit); }
                else if (CanAdd && AddRequested != null) AddRequested(FreqAt(e.X), DbAt(e.Y));
            }
            base.OnMouseDoubleClick(e);
        }

        PointF[] Curve(Func<double, double> db)
        {
            var pts = new PointF[341];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new PointF(i / 340f * (W - 1), Y(db(Freq(i / 340.0))));
            return pts;
        }

        PointF[] Under(PointF[] line)
        {
            return new List<PointF>(line) { new PointF(W - 1, Y(0)), new PointF(0, Y(0)) }.ToArray();
        }

        protected override void Draw(Graphics g)
        {
            var frame = new RectangleF(0, 0, W - 1, H - 1);
            Theme.Fill(g, Theme.Field, frame, 12);
            var state = g.Save();
            using (var clip = Theme.Round(frame, 12)) g.SetClip(clip);

            using (var grid = new Pen(Color.FromArgb(27, 33, 49)))
            using (var zero = new Pen(Color.FromArgb(66, 77, 108)))
            {
                foreach (var db in new[] { -18, -12, -6, 0, 6, 12, 18 })
                    g.DrawLine(db == 0 ? zero : grid, 0, Y(db), W, Y(db));
                foreach (var f in new[] { 50, 100, 200, 500, 1000, 2000, 5000, 10000 })
                    g.DrawLine(grid, X(f), 0, X(f), H);
            }

            if (Spectrum != null)
            {
                float step = (W - 1) / Spectrum.Length;
                using (var bar = new SolidBrush(Color.FromArgb(48, Theme.Accent)))
                using (var cap = new SolidBrush(Color.FromArgb(150, Theme.Accent)))
                    for (int i = 0; i < Spectrum.Length; i++)
                    {
                        float height = Spectrum[i] * (H - 20);
                        if (height < 1) continue;
                        g.FillRectangle(bar, i * step + 1, H - height, step - 2, height);
                        g.FillRectangle(cap, i * step + 1, H - height, step - 2, 2);
                    }
            }

            var total = new PointF[341];
            for (int i = 0; i < total.Length; i++)
            {
                double db = TotalAt(i);
                if (morph < 1 && morphFrom != null) db = morphFrom[i] + (db - morphFrom[i]) * morph;
                total[i] = new PointF(i / 340f * (W - 1), Y(db));
            }
            if (Active)
            {
                foreach (var band in Bands)
                {
                    var current = band;
                    using (var fill = new SolidBrush(Color.FromArgb(26, ColorOf(band.Freq)))) g.FillPolygon(fill, Under(Curve(f => Dsp.BandDb(current, f))));
                }
                using (var fill = new LinearGradientBrush(new RectangleF(0, -1, W, H + 2), Color.Empty, Color.Empty, 90f))
                {
                    fill.InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(120, Theme.Accent), Color.FromArgb(10, Theme.Accent), Color.FromArgb(120, Theme.Accent) },
                        Positions = new[] { 0f, 0.5f, 1f }
                    };
                    g.FillPolygon(fill, Under(total));
                }
            }
            using (var glow = new Pen(Color.FromArgb(60, Theme.Accent), 6)) if (Active) g.DrawLines(glow, total);
            using (var pen = new Pen(Active ? Theme.Accent : Theme.Dim, 2)) g.DrawLines(pen, total);

            // Label digambar setelah kurva supaya tidak tertimpa.
            foreach (var db in new[] { -12, 0, 12 })
                Theme.Label(g, (db > 0 ? "+" : "") + db + " dB", Font, Theme.Dim, 4, Y(db) - 13);
            foreach (var f in new[] { 50, 100, 200, 500, 1000, 2000, 5000, 10000 })
                Theme.Label(g, f >= 1000 ? (f / 1000) + "k" : f.ToString(), Font, Theme.Dim, X(f) + 1, H - 16);

            for (int i = 0; i < Handles.Count; i++)
            {
                var h = Handles[i];
                bool lit = i == drag || i == hover;
                float x = X(h.Freq), y = Y(h.Gain), r = lit ? 7 : 5;
                var color = h.Enabled && Active ? ColorOf(h.Freq) : Theme.Dim;
                if (lit) using (var halo = new SolidBrush(Color.FromArgb(70, color))) g.FillEllipse(halo, x - r - 4, y - r - 4, 2 * r + 8, 2 * r + 8);
                using (var fill = new SolidBrush(color)) g.FillEllipse(fill, x - r, y - r, 2 * r, 2 * r);
                using (var ring = new Pen(Color.White, 1.2f)) g.DrawEllipse(ring, x - r, y - r, 2 * r, 2 * r);
            }

            int shown = drag >= 0 ? drag : hover;
            if (shown >= 0 && shown < Handles.Count)
            {
                var h = Handles[shown];
                var info = (h.Freq >= 1000 ? (h.Freq / 1000).ToString("0.##") + " kHz" : h.Freq.ToString("0") + " Hz") +
                           (h.MoveGain ? "   " + h.Gain.ToString("+0.0;-0.0;0.0") + " dB" : "");
                var box = new RectangleF(W - 142, 8, 134, 20);
                Theme.Fill(g, Theme.Raised, box, 5);
                Theme.Center(g, info, Font, Theme.Text, box);
            }
            g.Restore(state);
            Theme.Stroke(g, Theme.Line, frame, 12);
        }
    }

    class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Panel; } }
        public override Color MenuBorder { get { return Theme.Line; } }
        public override Color MenuItemBorder { get { return Theme.Raised; } }
        public override Color MenuItemSelected { get { return Theme.Raised; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Panel; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Panel; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Panel; } }
    }

}
