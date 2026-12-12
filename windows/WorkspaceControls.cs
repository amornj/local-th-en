using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LocalThEn {
    public static class Theme {
        public static readonly Color Paper = Color.FromArgb(16, 18, 22);
        public static readonly Color Surface = Color.FromArgb(24, 26, 32);
        public static readonly Color Ink = Color.FromArgb(235, 232, 245);
        public static readonly Color Muted = Color.FromArgb(156, 154, 172);
        public static readonly Color Accent = Color.FromArgb(193, 163, 255);
        public static readonly Color Line = Color.FromArgb(48, 47, 61);
        public static readonly Color Ready = Color.FromArgb(139, 211, 176);
        public static readonly Color ReadySurface = Color.FromArgb(30, 49, 44);
        public static Button Button(string text) {
            return new SoftButton { Text = text, AutoSize = false, Size = new Size(94, 34),
                MinimumSize = new Size(72, 32), FlatStyle = FlatStyle.Flat, BackColor = Surface,
                ForeColor = Ink, Cursor = Cursors.Hand, Margin = new Padding(4),
                FlatAppearance = { BorderSize = 0 }, Padding = new Padding(6, 2, 6, 2) };
        }
        internal static GraphicsPath Rounded(RectangleF rect, float radius) {
            var path = new GraphicsPath();
            // Layout can temporarily shrink a control below its drawing inset.
            // GDI+ rejects arcs with zero or negative dimensions.
            if (rect.Width <= 0 || rect.Height <= 0) return path;
            float d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            if (d <= 0) { path.AddRectangle(rect); return path; }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90); path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90); path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure(); return path;
        }
    }
    public class SoftButton : Button {
        private bool selected;
        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }
        public SoftButton() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent == null ? Theme.Paper : Parent.BackColor);
            float scale = DeviceDpi / 96f;
            using (var path = Theme.Rounded(new RectangleF(1, 1, Width - 3, Height - 3), 12 * scale)) {
                using (var brush = new SolidBrush(selected ? Color.FromArgb(55, 44, 79) : BackColor)) e.Graphics.FillPath(brush, path);
                using (var pen = new Pen(selected ? Color.FromArgb(81, 64, 112) : Theme.Line)) e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? (selected ? Theme.Ink : ForeColor) : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -6, -6), Theme.Accent, BackColor);
        }
    }
    public sealed class SurfacePanel : Panel {
        public SurfacePanel() { BackColor = Theme.Surface; SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaintBackground(PaintEventArgs e) {
            e.Graphics.Clear(Parent == null ? Theme.Paper : Parent.BackColor); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Rounded(new RectangleF(1, 1, Width - 3, Height - 3), 18 * DeviceDpi / 96f)) {
                using (var brush = new SolidBrush(BackColor)) e.Graphics.FillPath(brush, path);
                using (var pen = new Pen(Theme.Line)) e.Graphics.DrawPath(pen, path);
            }
        }
    }
    public class NoteEditor : RichTextBox {
        public event Action SendNoteRequested;
        protected override bool ProcessCmdKey(ref Message message, Keys keyData) {
            if (keyData == (Keys.Control | Keys.Enter)) {
                if (SendNoteRequested != null) SendNoteRequested();
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }
    }
    public sealed class ScratchpadEditor : NoteEditor {
        public void InsertNote(string value) {
            if (String.IsNullOrWhiteSpace(value)) return;
            int caret = SelectionStart;
            string prefix = caret > 0 && !Char.IsWhiteSpace(Text[caret - 1]) && !Char.IsWhiteSpace(value[0]) ? "\n\n" : "";
            string suffix = caret < TextLength && !Char.IsWhiteSpace(Text[caret]) && !Char.IsWhiteSpace(value[value.Length - 1]) ? "\n\n" : "";
            // Insert, rather than replace, even if a selection is highlighted.
            Select(caret, 0); SelectedText = prefix + value + suffix;
            ScrollToCaret();
        }
    }
    public sealed class MicButton : Button {
        public bool Recording;
        public float Level;
        public MicButton() {
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Size = new Size(96, 96);
            Cursor = Cursors.Hand; AccessibleName = "Start recording";
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.Clear(Theme.Paper);
            e.Graphics.TranslateTransform(Width / 2f, Height / 2f); float s = Math.Min(Width, Height) / 100f; e.Graphics.ScaleTransform(s, s);
            if (Recording) using (var halo = new SolidBrush(Color.FromArgb(62, 43, 76))) {
                float r = 44 + 5 * Level; e.Graphics.FillEllipse(halo, -r, -r, r * 2, r * 2);
            }
            using (var brush = new SolidBrush(Enabled ? Theme.Accent : Theme.Line)) e.Graphics.FillEllipse(brush, -40, -40, 80, 80);
            using (var pen = new Pen(Theme.Paper, 2.8f)) {
                pen.StartCap = pen.EndCap = LineCap.Round;
                if (Recording) using (var brush = new SolidBrush(Theme.Paper)) e.Graphics.FillRectangle(brush, -10, -10, 20, 20);
                else {
                    using (var path = Theme.Rounded(new RectangleF(-6, -18, 12, 27), 6)) e.Graphics.DrawPath(pen, path);
                    e.Graphics.DrawArc(pen, -13, -9, 26, 27, 0, 180);
                    e.Graphics.DrawLine(pen, 0, 18, 0, 24); e.Graphics.DrawLine(pen, -7, 24, 7, 24);
                }
            }
            if (Focused && ShowFocusCues) using (var pen = new Pen(Theme.Ink)) e.Graphics.DrawEllipse(pen, -45, -45, 90, 90);
        }
    }
}
