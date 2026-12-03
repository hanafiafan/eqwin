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
        public static readonly Color Back = Color.FromArgb(20, 28, 32);
        public static readonly Color Panel = Color.FromArgb(40, 52, 58);
        public static readonly Color Field = Color.FromArgb(27, 36, 41);
        public static readonly Color Text = Color.FromArgb(232, 238, 240);
        public static readonly Color Dim = Color.FromArgb(135, 150, 158);
        public static readonly Color Accent = Color.FromArgb(0, 200, 120);
        public static readonly Color Warn = Color.FromArgb(235, 90, 90);

        static readonly Color[] Bands =
        {
            Color.FromArgb(255, 140, 40), Color.FromArgb(255, 190, 30), Color.FromArgb(235, 225, 40),
            Color.FromArgb(160, 230, 40), Color.FromArgb(60, 220, 60), Color.FromArgb(30, 220, 150),
            Color.FromArgb(30, 210, 230), Color.FromArgb(50, 130, 250), Color.FromArgb(90, 60, 240),
            Color.FromArgb(170, 60, 230)
        };
        public static Color Band(int i) { return Bands[i % Bands.Length]; }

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

        public static void Center(Graphics g, string text, Font font, Color color, Rectangle r)
        {
            TextRenderer.DrawText(g, text, font, r, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Draw(e.Graphics);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Theme.Dim) { DashStyle = DashStyle.Dot })
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        protected abstract void Draw(Graphics g);
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    }

    // Dasar knob dan fader: nilai, keyboard, roda mouse, klik ganda = nilai awal.
    abstract class ValueControl : Painted
    {
        public double Min = 0, Max = 100, Default = 0, Step = 1;
        public event EventHandler ValueChanged;
        double value;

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
        int lastY;
        double position;

        double ToPos(double v) { return Logarithmic ? Math.Log(v / Min) / Math.Log(Max / Min) : (v - Min) / (Max - Min); }
        double FromPos(double p) { return Logarithmic ? Min * Math.Pow(Max / Min, p) : Min + p * (Max - Min); }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); lastY = e.Y; position = ToPos(Value); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y != lastY)
            {
                position = Dsp.Clamp(position + (lastY - e.Y) / 150.0, 0, 1);
                lastY = e.Y;
                Value = FromPos(position);
            }
            base.OnMouseMove(e);
        }

        protected override void Draw(Graphics g)
        {
            float size = Math.Min(Width, Height) - 4;
            var r = new RectangleF((Width - size) / 2, (Height - size) / 2, size, size);
            using (var track = new Pen(Theme.Field, 3)) g.DrawArc(track, r, 135, 270);
            float sweep = (float)(270 * Dsp.Clamp(ToPos(Value), 0, 1));
            using (var arc = new Pen(Theme.Accent, 3)) if (sweep > 0.5f) g.DrawArc(arc, r, 135, sweep);
            var inner = RectangleF.Inflate(r, -5, -5);
            using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, inner);
            double a = (135 + sweep) * Math.PI / 180;
            float cx = r.X + size / 2, cy = r.Y + size / 2, len = inner.Width / 2 - 2;
            using (var pen = new Pen(Theme.Back, 3) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(pen, cx + (float)Math.Cos(a) * len * 0.35f, cy + (float)Math.Sin(a) * len * 0.35f,
                                cx + (float)Math.Cos(a) * len, cy + (float)Math.Sin(a) * len);
        }
    }

    class Fader : ValueControl
    {
        const int Margin_ = 10;
        void FromY(int y) { Value = Math.Round((Max - (Max - Min) * (y - Margin_) / (Height - 2.0 * Margin_)) * 10) / 10; }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left && e.Clicks == 1) FromY(e.Y); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) FromY(e.Y); base.OnMouseMove(e); }

        protected override void Draw(Graphics g)
        {
            float cx = Width / 2f, top = Margin_, h = Height - 2 * Margin_;
            using (var tick = new Pen(Color.FromArgb(120, Theme.Accent), 1.5f))
                for (int i = 0; i <= 12; i++)
                {
                    float y = top + h * i / 12, len = i % 6 == 0 ? 9 : 6;
                    g.DrawLine(tick, cx - 7 - len, y, cx - 7, y);
                    g.DrawLine(tick, cx + 7, y, cx + 7 + len, y);
                }
            Theme.Fill(g, Theme.Field, new RectangleF(cx - 2, top, 4, h), 2);
            float thumb = top + h * (float)(1 - Ratio);
            var r = new RectangleF(cx - 10, thumb - 10, 20, 20);
            Theme.Fill(g, Theme.Back, r, 4);
            using (var pen = new Pen(Color.FromArgb(80, 96, 104)))
            using (var path = Theme.Round(r, 4)) g.DrawPath(pen, path);
            using (var line = new Pen(Theme.Accent, 2)) g.DrawLine(line, cx - 6, thumb, cx + 6, thumb);
        }
    }

    // Tombol datar. Icon: "" (teks), "down" (dropdown), "check" (kotak centang berwarna).
    class FlatBtn : Painted
    {
        public string Icon = "";
        public bool Active, Checked;
        public Color Swatch = Theme.Accent;
        public Color Fill = Theme.Field;
        bool hover;

        public FlatBtn() { SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, false); SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void Draw(Graphics g)
        {
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            if (Icon == "check")
            {
                float s = Math.Min(Width, Height) - 4;
                var box = new RectangleF((Width - s) / 2, (Height - s) / 2, s, s);
                Theme.Fill(g, Checked ? Swatch : Theme.Field, box, 3);
                if (Checked)
                    using (var pen = new Pen(Theme.Back, 2))
                        g.DrawLines(pen, new[] { new PointF(box.X + s * .22f, box.Y + s * .52f), new PointF(box.X + s * .42f, box.Y + s * .72f), new PointF(box.X + s * .78f, box.Y + s * .3f) });
                return;
            }
            var back = Active ? Theme.Panel : Fill;
            if (hover) back = ControlPaint.Light(back, 0.15f);
            Theme.Fill(g, back, r, 4);
            var text = ClientRectangle;
            if (Icon == "down")
            {
                text.Width -= 16;
                text.X += 4;
                using (var b = new SolidBrush(Theme.Accent))
                    g.FillPolygon(b, new[] { new PointF(Width - 17, Height / 2f - 2), new PointF(Width - 7, Height / 2f - 2), new PointF(Width - 12, Height / 2f + 4) });
            }
            Theme.Center(g, Text, Font, ForeColor, text);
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
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            Theme.Fill(g, Theme.Field, r, r.Height / 2);
            float d = r.Height - 6;
            using (var b = new SolidBrush(on ? Theme.Accent : Theme.Warn))
                g.FillEllipse(b, on ? r.Left + 3 : r.Right - d - 3, r.Top + 3, d, d);
            using (var b = new SolidBrush(Color.FromArgb(90, on ? Theme.Accent : Theme.Warn)))
                g.FillEllipse(b, on ? r.Right - d - 3 : r.Left + 3, r.Top + 3, d, d);
        }
    }

    class Card : Panel
    {
        public Card() { BackColor = Theme.Panel; DoubleBuffered = true; }
    }

    class ResponseGraph : Painted
    {
        public List<Band> Bands = new List<Band>();
        public bool Active = true;
        const double Range = 24;

        float Y(double db) { return (float)(Height / 2.0 - Dsp.Clamp(db, -Range, Range) / Range * (Height / 2.0 - 4)); }
        static double Freq(double t) { return 20 * Math.Pow(1000, t); }

        PointF[] Curve(Func<double, double> db)
        {
            var pts = new PointF[341];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new PointF(i / 340f * (Width - 1), Y(db(Freq(i / 340.0))));
            return pts;
        }

        protected override void Draw(Graphics g)
        {
            g.Clear(Theme.Field);
            using (var grid = new Pen(Color.FromArgb(45, 60, 68)))
            {
                foreach (var db in new[] { -18, -12, -6, 0, 6, 12, 18 })
                {
                    g.DrawLine(grid, 0, Y(db), Width, Y(db));
                    TextRenderer.DrawText(g, db + "dB", Font, new Point(Width - 38, (int)Y(db) - 12), Theme.Dim);
                }
                foreach (var f in new[] { 40, 100, 200, 400, 1000, 2000, 4000, 10000 })
                {
                    float x = (float)(Math.Log10(f / 20.0) / 3 * (Width - 1));
                    g.DrawLine(grid, x, 0, x, Height);
                    TextRenderer.DrawText(g, f >= 1000 ? (f / 1000) + "K" : f.ToString(), Font, new Point((int)x, Height - 15), Theme.Dim);
                }
            }
            if (Active)
                for (int i = 0; i < Bands.Count; i++)
                {
                    var band = Bands[i];
                    var line = Curve(f => Dsp.BandDb(band, f));
                    var area = new List<PointF>(line) { new PointF(Width - 1, Y(0)), new PointF(0, Y(0)) };
                    // Warna mengikuti frekuensi agar sama dengan strip band.
                    var color = Theme.Band((int)(Math.Log10(band.Freq / 20.0) / 3 * 9.99));
                    using (var fill = new SolidBrush(Color.FromArgb(75, color))) g.FillPolygon(fill, area.ToArray());
                    using (var pen = new Pen(Color.FromArgb(170, color))) g.DrawLines(pen, line);
                }
            using (var pen = new Pen(Active ? Color.White : Theme.Dim, 2))
                g.DrawLines(pen, Curve(f => Active ? Dsp.ResponseDb(Bands, f) : 0));
        }
    }

    class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Field; } }
        public override Color MenuBorder { get { return Theme.Panel; } }
        public override Color MenuItemBorder { get { return Theme.Accent; } }
        public override Color MenuItemSelected { get { return Theme.Panel; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Field; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Field; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Field; } }
    }

    static class Dialogs
    {
        public static string Ask(IWin32Window owner, string title, string initial)
        {
            using (var form = new Form
            {
                Text = title, ClientSize = new Size(280, 80), FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false,
                BackColor = Theme.Panel, ForeColor = Theme.Text, ShowInTaskbar = false
            })
            {
                var box = new TextBox { Text = initial, BackColor = Theme.Field, ForeColor = Theme.Text };
                box.SetBounds(12, 12, 256, 24);
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat };
                ok.SetBounds(104, 46, 80, 26);
                var cancel = new Button { Text = "Batal", DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat };
                cancel.SetBounds(188, 46, 80, 26);
                form.Controls.AddRange(new Control[] { box, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                return form.ShowDialog(owner) == DialogResult.OK ? box.Text.Trim() : null;
            }
        }
    }
}
