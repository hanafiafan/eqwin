// Ikon tombol, menu, dan dialog bertema gelap.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EqWin
{
    enum Glyph { None, Close, Minimize, Maximize, Restore, Menu, Trash, Save, Reset }

    static class Glyphs
    {
        // Digambar sebagai garis supaya tajam di semua skala, tanpa bergantung pada huruf simbol.
        public static void Draw(Graphics g, Glyph glyph, Color color, float cx, float cy)
        {
            var state = g.Save();
            g.TranslateTransform(cx - 8, cy - 8);
            using (var p = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                switch (glyph)
                {
                    case Glyph.Close:
                        g.DrawLine(p, 4, 4, 12, 12); g.DrawLine(p, 12, 4, 4, 12); break;
                    case Glyph.Minimize:
                        g.DrawLine(p, 4, 8, 12, 8); break;
                    case Glyph.Maximize:
                        g.DrawRectangle(p, 4, 4, 8, 8); break;
                    case Glyph.Restore:
                        g.DrawRectangle(p, 3.5f, 6, 6.5f, 6.5f);
                        g.DrawLines(p, new[] { new PointF(6, 6), new PointF(6, 3.5f), new PointF(12.5f, 3.5f), new PointF(12.5f, 10), new PointF(10, 10) }); break;
                    case Glyph.Menu:
                        foreach (var y in new[] { 4, 8, 12 }) g.DrawLine(p, 2.5f, y, 13.5f, y);
                        break;
                    case Glyph.Trash:
                        g.DrawLine(p, 3, 4.5f, 13, 4.5f);
                        g.DrawLines(p, new[] { new PointF(6, 4.5f), new PointF(6.5f, 2.5f), new PointF(9.5f, 2.5f), new PointF(10, 4.5f) });
                        g.DrawLines(p, new[] { new PointF(4.5f, 4.5f), new PointF(5.2f, 13.5f), new PointF(10.8f, 13.5f), new PointF(11.5f, 4.5f) });
                        g.DrawLine(p, 8, 7, 8, 11); break;
                    case Glyph.Save:
                        g.DrawLines(p, new[] { new PointF(4, 14), new PointF(4, 2.5f), new PointF(12, 2.5f), new PointF(12, 14), new PointF(8, 10.5f), new PointF(4, 14) });
                        g.DrawLine(p, 8, 4.8f, 8, 8.2f); g.DrawLine(p, 6.3f, 6.5f, 9.7f, 6.5f); break;
                    case Glyph.Reset:
                        g.DrawArc(p, 3, 3, 10, 10, -60, 300);
                        g.DrawLines(p, new[] { new PointF(2.8f, 3.2f), new PointF(3.6f, 6.6f), new PointF(7, 5.8f) }); break;
                }
            g.Restore(state);
        }
    }

    class MenuRenderer : ToolStripProfessionalRenderer
    {
        public MenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Theme.Panel); }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.Fill(e.Graphics, Theme.Raised, new RectangleF(4, 1, e.Item.Width - 9, e.Item.Height - 2), 5);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.ForeColor;
            base.OnRenderItemText(e);
            var item = e.Item as ToolStripMenuItem;
            if (item == null || !item.Checked) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float x = Math.Min(item.Width, e.ToolStrip.Width) - Theme.S(22), y = item.Height / 2f, s = Theme.Scale;
            using (var pen = new Pen(Theme.Accent, 2 * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                e.Graphics.DrawLines(pen, new[] { new PointF(x, y), new PointF(x + 4 * s, y + 4 * s), new PointF(x + 11 * s, y - 4 * s) });
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Dim;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 10, e.Item.Height / 2, e.Item.Width - 10, e.Item.Height / 2);
        }
    }

    // Dialog tanpa bingkai yang senada dengan jendela utama.
    class Dialog : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);

        public int Result;
        public TextBox Input;
        readonly int cancel;

        public Dialog(string title, string message, string input, bool danger, string[] buttons)
        {
            const int width = 420, pad = 22;
            cancel = buttons.Length - 1;
            Result = cancel;
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            Font = Theme.MakeFont(9.5f);

            var heading = new Label { Text = title, Font = Theme.MakeFont(12, true), UseMnemonic = false };
            heading.SetBounds(Theme.S(pad), Theme.S(18), Theme.S(width - 2 * pad), Theme.S(26));
            Controls.Add(heading);
            int y = 52;

            if (!string.IsNullOrEmpty(message))
            {
                var body = new Label { Text = message, ForeColor = Theme.Dim, UseMnemonic = false };
                var size = TextRenderer.MeasureText(message, Font, new Size(Theme.S(width - 2 * pad), int.MaxValue), TextFormatFlags.WordBreak);
                int height = Math.Min(size.Height + Theme.S(6), Theme.S(360));
                body.SetBounds(Theme.S(pad), Theme.S(y), Theme.S(width - 2 * pad), height);
                Controls.Add(body);
                y += (int)Math.Ceiling(height / Theme.Scale) + 8;
            }
            if (input != null)
            {
                var frame = new Card { Outer = Theme.Panel, BackColor = Theme.Field };
                frame.SetBounds(Theme.S(pad), Theme.S(y), Theme.S(width - 2 * pad), Theme.S(34));
                Input = new TextBox { Text = input, BorderStyle = BorderStyle.None, BackColor = Theme.Field, ForeColor = Theme.Text, Font = Theme.MakeFont(10), MaxLength = 80 };
                Input.SetBounds(Theme.S(10), Theme.S(8), Theme.S(width - 2 * pad - 20), Theme.S(18));
                frame.Controls.Add(Input);
                Controls.Add(frame);
                y += 42;
            }

            // Tombol rata kanan; yang pertama adalah tindakan utama.
            y += 8;
            int right = width - pad;
            var made = new List<Control>();
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                int index = i;
                var button = new FlatBtn { Text = buttons[i], AccessibleName = buttons[i], Font = Theme.MakeFont(9.5f, i == 0) };
                button.Primary = i == 0 && !danger;
                if (i == 0 && danger) { button.Fill = Theme.Warn; button.ForeColor = Theme.OnAccent; }
                int w = Math.Max(88, (int)(TextRenderer.MeasureText(buttons[i], button.Font).Width / Theme.Scale) + 28);
                right -= w;
                button.SetBounds(Theme.S(right), Theme.S(y), Theme.S(w), Theme.S(32));
                button.Click += delegate { Choose(index); };
                made.Insert(0, button);
                right -= 8;
            }
            foreach (var c in made) Controls.Add(c);
            ClientSize = new Size(Theme.S(width), Theme.S(y + 32 + 18));
        }

        void Choose(int index) { Result = index; DialogResult = DialogResult.OK; Close(); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2;
            DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
            int border = ColorTranslator.ToWin32(Theme.Line);
            DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (Input != null) { Input.Focus(); Input.SelectAll(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape) { Choose(cancel); return true; }
            // Enter pada tombol yang sedang fokus ditangani tombol itu sendiri.
            if (key == Keys.Enter && !(ActiveControl is FlatBtn)) { Choose(0); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }
    }

    static class Dialogs
    {
        static int Run(IWin32Window owner, Dialog dialog)
        {
            if (owner == null) dialog.StartPosition = FormStartPosition.CenterScreen;
            dialog.ShowDialog(owner);
            return dialog.Result;
        }

        // Mengembalikan indeks tombol; Esc = tombol terakhir.
        public static int Show(IWin32Window owner, string title, string message, params string[] buttons)
        {
            using (var d = new Dialog(title, message, null, false, buttons.Length > 0 ? buttons : new[] { "OK" })) return Run(owner, d);
        }

        public static bool Confirm(IWin32Window owner, string title, string message, string action)
        {
            using (var d = new Dialog(title, message, null, true, new[] { action, "Batal" })) return Run(owner, d) == 0;
        }

        public static string Ask(IWin32Window owner, string title, string initial)
        {
            using (var d = new Dialog(title, null, initial ?? "", false, new[] { "OK", "Batal" }))
                return Run(owner, d) == 0 ? d.Input.Text.Trim() : null;
        }
    }
}
