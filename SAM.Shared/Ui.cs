using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static SAM.Shared.Preferences;

namespace SAM.Shared
{
    internal static class Ui
    {
        private static readonly float Scale = GetScale();
        private static float GetScale()
        {
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            var screen = Screen.PrimaryScreen.WorkingArea;
            float limit = Math.Min(screen.Width / 900f, screen.Height / 620f);
            return Math.Max(1f, Math.Min(limit, g.DpiX / 96f));
        }

        public static int Px(int units) => (int)Math.Round(units * Scale);
        public static int Units(int pixels) => (int)Math.Round(pixels / Scale);
        public static void Place(Control c, int x, int y, int width, int height) =>
            c.SetBounds(Px(x), Px(y), Px(Math.Max(0, width)), Px(Math.Max(0, height)));

        private static Font Face(int size, bool bold = false) => new("Segoe UI", Px(size),
            bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        public static readonly Font Title = Face(25, true);
        public static readonly Font Heading = Face(16, true);
        public static readonly Font Body = Face(14);
        public static readonly Font Strong = Face(14, true);
        public static readonly Font Small = Face(12);
        public static readonly Font Caption = Face(12, true);

        public static Color Hex(int rgb) => Color.FromArgb(unchecked((int)0xff000000) | rgb);
        private static Color Palette(int dark, int light) => Hex(Dark ? dark : light);
        public static Color Page => Palette(0x10141e, 0xf3f6fa);
        public static Color Card => Palette(0x1b2230, 0xffffff);
        public static Color Hover => Palette(0x273246, 0xe7eef6);
        public static Color Line => Palette(0x303b4e, 0xd4dee9);
        public static Color Ink => Palette(0xf2f6ff, 0x182338);
        public static Color Muted => Palette(0xa2b1c8, 0x51637b);
        public static Color Accent => Palette(0x60e5bc, 0x086957);
        public static Color Tint => Palette(0x163b38, 0xd4f4eb);
        public static Color Warning => Palette(0xffc362, 0x955400);
        public static Color Danger => Palette(0xff9297, 0xb42738);

        public static void Box(Graphics g, Rectangle rect, int radius, Color fill, Color? stroke = null)
        {
            int d = Math.Min(Px(radius * 2), Math.Min(rect.Width, rect.Height) - 1);
            if (d < 1) return;
            using var path = new GraphicsPath();
            path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
            path.AddArc(rect.Right - d - 1, rect.Top, d, d, 270, 90);
            path.AddArc(rect.Right - d - 1, rect.Bottom - d - 1, d, d, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - d - 1, d, d, 90, 90);
            path.CloseFigure();
            using var brush = new SolidBrush(fill);
            g.FillPath(brush, path);
            if (stroke.HasValue)
            {
                using var pen = new Pen(stroke.Value);
                g.DrawPath(pen, path);
            }
        }

        public static void Label(Graphics g, string value, Font font, Color color, Rectangle rect,
            TextFormatFlags align = TextFormatFlags.Left)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            TextRenderer.DrawText(g, value, font, rect, color, align | TextFormatFlags.NoPrefix |
                TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping);
        }

        public static void Trophy(Graphics g, int x, int y)
        {
            var state = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(Scale, Scale);
            using var pen = new Pen(Accent, 2.4f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(pen, 4, 5, 16, 16, 90, 95);
            g.DrawArc(pen, 22, 5, 16, 16, 0, 90);
            g.DrawLine(pen, 4, 12, 12, 12);
            g.DrawLine(pen, 30, 12, 38, 12);
            g.DrawLine(pen, 21, 23, 21, 32);
            g.DrawLine(pen, 14, 33, 28, 33);
            using var fill = new SolidBrush(Accent);
            g.FillPie(fill, 11, 6, 20, 20, 0, 180);
            g.FillRectangle(fill, 11, 7, 20, 10);
            g.Restore(state);
        }
    }

    internal enum ButtonKind { Normal, Tab, Primary, Danger, Risk }

    internal sealed class ActionButton : Button
    {
        public ButtonKind Kind { get; set; }
        private bool _selected;
        public bool Selected { get => _selected; set { _selected = value; Invalidate(); } }
        private bool _hot;
        public ActionButton(string text, Action onClick, ButtonKind kind = ButtonKind.Normal)
        {
            Text = text;
            Kind = kind;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = Ui.Strong;
            Cursor = Cursors.Hand;
            Click += (_, __) => onClick();
            DoubleBuffered = true;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hot = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool primary = Enabled && Kind == ButtonKind.Primary;
            var fill = primary ? Ui.Accent : Selected ? Ui.Tint : _hot && Enabled ? Ui.Hover :
                Kind == ButtonKind.Tab ? Parent.BackColor : Ui.Card;
            var text = !Enabled ? Ui.Muted : Kind == ButtonKind.Risk ? Ui.Warning : primary ? Ui.Page : Selected ? Ui.Accent :
                Kind == ButtonKind.Danger ? Ui.Danger : Kind == ButtonKind.Tab && !_hot ? Ui.Muted : Ui.Ink;
            Ui.Box(g, ClientRectangle, 8, fill, Focused && ShowFocusCues ? Ui.Accent :
                Kind == ButtonKind.Risk && Enabled ? Ui.Warning : Kind == ButtonKind.Normal && !Selected ? Ui.Line : (Color?)null);
            Ui.Label(g, Text, Font, text, ClientRectangle, TextFormatFlags.HorizontalCenter);
        }
    }

    internal sealed class SearchBox : Panel
    {
        public TextBox Input { get; } = new() { BorderStyle = BorderStyle.None, Font = Ui.Body };
        private readonly Label _hint = new() { Font = Ui.Body, TextAlign = ContentAlignment.MiddleLeft };

        public string Hint
        {
            set { Input.AccessibleName = _hint.Text = value; }
        }

        public SearchBox()
        {
            DoubleBuffered = true;
            Cursor = Cursors.IBeam;
            Controls.AddRange(new Control[] { _hint, Input });
            _hint.Click += (_, __) => Input.Focus();
            Input.TextChanged += (_, __) => UpdateHint();
            Input.GotFocus += (_, __) => UpdateHint();
            Input.LostFocus += (_, __) => UpdateHint();
            Input.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape) { Input.Clear(); e.SuppressKeyPress = true; }
            };
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            BackColor = Ui.Page;
            Input.BackColor = _hint.BackColor = Ui.Card;
            Input.ForeColor = Ui.Ink;
            _hint.ForeColor = Ui.Muted;
            UpdateHint();
        }

        private void UpdateHint()
        {
            _hint.Visible = Input.TextLength == 0;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.X >= Width - Ui.Px(32)) Input.Clear();
            Input.Focus();
            base.OnMouseDown(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Input.SetBounds(Ui.Px(38), (Height - Input.PreferredHeight) / 2, Math.Max(0, Width - Ui.Px(72)), Input.PreferredHeight);
            _hint.Bounds = new Rectangle(Input.Left + 2, 2, Input.Width - 2, Math.Max(0, Height - 4));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Ui.Box(g, ClientRectangle, 9, Ui.Card, Input.Focused ? Ui.Accent : Ui.Line);
            int x = Ui.Px(14), y = Height / 2 - Ui.Px(7);
            using var pen = new Pen(Ui.Muted, Ui.Px(2));
            g.DrawEllipse(pen, x, y, Ui.Px(11), Ui.Px(11));
            g.DrawLine(pen, x + Ui.Px(10), y + Ui.Px(10), x + Ui.Px(15), y + Ui.Px(15));
            if (Input.TextLength > 0) Ui.Label(g, "×", Ui.Heading, Ui.Muted,
                new Rectangle(Width - Ui.Px(30), 0, Ui.Px(25), Height), TextFormatFlags.HorizontalCenter);
        }
    }
}
