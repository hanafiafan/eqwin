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
        public static readonly Color Back = Color.FromArgb(15, 19, 23);
        public static readonly Color Panel = Color.FromArgb(26, 32, 39);
        public static readonly Color Field = Color.FromArgb(18, 23, 29);
        public static readonly Color Raised = Color.FromArgb(39, 47, 56);
        public static readonly Color Line = Color.FromArgb(44, 54, 64);
        public static readonly Color Text = Color.FromArgb(232, 237, 242);
        public static readonly Color Dim = Color.FromArgb(132, 145, 158);
        public static readonly Color Accent = Color.FromArgb(0, 205, 130);
        public static readonly Color OnAccent = Color.FromArgb(6, 32, 22);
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
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        protected double Ratio { get { return (value - Min) / (Max - Min); } }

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
            float size = Math.Min(W, H) - 6;
            float width = size > 70 ? 6 : size > 45 ? 4 : 3;
            var r = new RectangleF((W - size) / 2, (H - size) / 2, size, size);
            using (var track = new Pen(Theme.Raised, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(track, r, 135, 270);

            float sweep = (float)(270 * Dsp.Clamp(ToPos(Value), 0, 1));
            // Knob dua arah (gain, balance) terisi dari tengah, bukan dari kiri.
            float from = Min < 0 ? 270 : 135, length = 135 + sweep - from;
            if (Math.Abs(length) > 0.5f)
                using (var arc = new Pen(Value > WarnAbove ? Theme.Warn : Theme.Accent, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(arc, r, from, length);

            var inner = RectangleF.Inflate(r, -width - 3, -width - 3);
            using (var b = new LinearGradientBrush(RectangleF.Inflate(inner, 1, 1), Color.FromArgb(62, 73, 85), Color.FromArgb(31, 38, 46), 90f))
                g.FillEllipse(b, inner);
            using (var rim = new Pen(Hover ? Theme.Accent : Color.FromArgb(70, 82, 95))) g.DrawEllipse(rim, inner);

            double a = (135 + sweep) * Math.PI / 180;
            float cx = r.X + size / 2, cy = r.Y + size / 2, len = inner.Width / 2 - 3;
            using (var pen = new Pen(Color.White, size > 45 ? 3 : 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(pen, cx + (float)Math.Cos(a) * len * 0.45f, cy + (float)Math.Sin(a) * len * 0.45f,
                                cx + (float)Math.Cos(a) * len, cy + (float)Math.Sin(a) * len);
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
                    float y = top + h * i / 8, len = i % 4 == 0 ? 8 : 4;
                    g.DrawLine(tick, cx - 9 - len, y, cx - 9, y);
                    g.DrawLine(tick, cx + 9, y, cx + 9 + len, y);
                }
            Theme.Fill(g, Theme.Raised, new RectangleF(cx - 2.5f, top, 5, h), 2.5f);

            float thumb = top + h * (float)(1 - Ratio);
            float zero = top + h * (float)(Max / (Max - Min));
            if (Enabled && Math.Abs(thumb - zero) > 1)
                using (var b = new SolidBrush(Theme.Accent))
                    g.FillRectangle(b, cx - 2.5f, Math.Min(thumb, zero), 5, Math.Abs(thumb - zero));

            var cap = new RectangleF(cx - 11, thumb - 7, 22, 14);
            Theme.Fill(g, Color.FromArgb(70, 0, 0, 0), new RectangleF(cap.X, cap.Y + 2, cap.Width, cap.Height), 5);
            Theme.Fill(g, !Enabled ? Theme.Raised : Hover ? Color.White : Color.FromArgb(214, 222, 229), cap, 5);
            using (var line = new Pen(Enabled ? Theme.Panel : Theme.Dim, 2)) g.DrawLine(line, cx - 6, thumb, cx + 6, thumb);
        }
    }

    // Tombol datar. Icon: "" (teks), "down" (dropdown), "check" (kotak centang berwarna).
    class FlatBtn : Painted
    {
        public string Icon = "";
        public bool Active, Checked, Primary;
        public Color Swatch = Theme.Accent;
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
                Theme.Fill(g, Checked ? Swatch : Theme.Field, box, 4);
                if (!Checked) Theme.Stroke(g, hover ? Theme.Dim : Theme.Line, box, 4);
                else
                    using (var pen = new Pen(Theme.OnAccent, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLines(pen, new[] { new PointF(box.X + s * .25f, box.Y + s * .52f), new PointF(box.X + s * .43f, box.Y + s * .70f), new PointF(box.X + s * .76f, box.Y + s * .32f) });
                return;
            }

            var back = Active || Primary ? Theme.Accent : Fill;
            if (hover) back = back == Color.Transparent ? Theme.Raised : ControlPaint.Light(back, 0.2f);
            if (back != Color.Transparent) Theme.Fill(g, back, r, 6);

            var text = Area_;
            if (Icon == "down")
            {
                text.Width -= 24;
                text.X += 8;
                using (var pen = new Pen(Theme.Dim, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, new[] { new PointF(W - 19, H / 2f - 2), new PointF(W - 15, H / 2f + 2), new PointF(W - 11, H / 2f - 2) });
            }
            Theme.Center(g, Text, Font, Active || Primary ? Theme.OnAccent : ForeColor, text);
        }
    }

    // Saklar bentuk pil.
    class Toggle : Painted
    {
        bool on;
        public event EventHandler CheckedChanged;
        public bool Checked
        {
            get { return on; }
            set { if (on == value) return; on = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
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
                g.FillEllipse(b, on ? r.Right - d - 3 : r.Left + 3, r.Top + 3, d, d);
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
            Theme.Fill(g, BackColor, r, 10);
            if (Border) Theme.Stroke(g, Theme.Line, r, 10);
            g.Restore(state);
        }
    }

    class ResponseGraph : Painted
    {
        public List<Band> Bands = new List<Band>();
        public bool Active = true;
        const double Range = 24;

        float Y(double db) { return (float)(H / 2.0 - Dsp.Clamp(db, -Range, Range) / Range * (H / 2.0 - 6)); }
        float X(double f) { return (float)(Math.Log10(f / 20.0) / 3 * (W - 1)); }
        static double Freq(double t) { return 20 * Math.Pow(1000, t); }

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
            Theme.Fill(g, Theme.Field, frame, 8);
            var state = g.Save();
            using (var clip = Theme.Round(frame, 8)) g.SetClip(clip);

            using (var grid = new Pen(Color.FromArgb(30, 38, 46)))
            using (var zero = new Pen(Color.FromArgb(70, 84, 98)))
            {
                foreach (var db in new[] { -18, -12, -6, 0, 6, 12, 18 })
                    g.DrawLine(db == 0 ? zero : grid, 0, Y(db), W, Y(db));
                foreach (var f in new[] { 50, 100, 200, 500, 1000, 2000, 5000, 10000 })
                    g.DrawLine(grid, X(f), 0, X(f), H);
            }

            var total = Curve(f => Active ? Dsp.ResponseDb(Bands, f) : 0);
            if (Active)
            {
                foreach (var band in Bands)
                {
                    var current = band;
                    var color = Theme.Band((int)(Math.Log10(band.Freq / 20.0) / 3 * 9.99));
                    using (var fill = new SolidBrush(Color.FromArgb(36, color))) g.FillPolygon(fill, Under(Curve(f => Dsp.BandDb(current, f))));
                }
                using (var fill = new SolidBrush(Color.FromArgb(28, Theme.Accent))) g.FillPolygon(fill, Under(total));
            }
            using (var glow = new Pen(Color.FromArgb(60, Theme.Accent), 6)) if (Active) g.DrawLines(glow, total);
            using (var pen = new Pen(Active ? Theme.Accent : Theme.Dim, 2)) g.DrawLines(pen, total);

            if (Active)
                foreach (var band in Bands)
                {
                    // Titik berwarna di frekuensi tiap band, sama dengan warna strip-nya.
                    var color = Theme.Band((int)(Math.Log10(band.Freq / 20.0) / 3 * 9.99));
                    float x = X(band.Freq), y = Y(Dsp.ResponseDb(Bands, band.Freq));
                    using (var b = new SolidBrush(color)) g.FillEllipse(b, x - 4, y - 4, 8, 8);
                    using (var ring = new Pen(Theme.Field, 1.5f)) g.DrawEllipse(ring, x - 4, y - 4, 8, 8);
                }

            // Label digambar terakhir supaya tidak tertimpa kurva.
            foreach (var db in new[] { -12, 0, 12 })
                Theme.Label(g, (db > 0 ? "+" : "") + db + " dB", Font, Theme.Dim, 4, Y(db) - 13);
            foreach (var f in new[] { 50, 100, 200, 500, 1000, 2000, 5000, 10000 })
                Theme.Label(g, f >= 1000 ? (f / 1000) + "k" : f.ToString(), Font, Theme.Dim, X(f) + 1, H - 16);
            g.Restore(state);
            Theme.Stroke(g, Theme.Line, frame, 8);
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

    static class Dialogs
    {
        public static string Ask(IWin32Window owner, string title, string initial)
        {
            using (var form = new Form
            {
                Text = title, ClientSize = new Size(Theme.S(280), Theme.S(80)), FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false,
                BackColor = Theme.Panel, ForeColor = Theme.Text, ShowInTaskbar = false, ShowIcon = false
            })
            {
                var box = new TextBox { Text = initial, BackColor = Theme.Field, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
                box.SetBounds(Theme.S(12), Theme.S(12), Theme.S(256), Theme.S(24));
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat };
                ok.SetBounds(Theme.S(104), Theme.S(46), Theme.S(80), Theme.S(26));
                var cancel = new Button { Text = "Batal", DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat };
                cancel.SetBounds(Theme.S(188), Theme.S(46), Theme.S(80), Theme.S(26));
                form.Controls.AddRange(new Control[] { box, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                return form.ShowDialog(owner) == DialogResult.OK ? box.Text.Trim() : null;
            }
        }
    }
}
