// The look of the window: calm surfaces, small rounded corners, one accent color, dark or light. The controls look like the menu in the game.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GUVR.App
{
    static class Theme
    {
        public static bool Light; public const float Radius = 6;
        public static Color Bg, Surface, Raised, Line, Hover, Fg, Dim, Accent, AccentHover, Accent2, Good, Warn, Bad, Track;
        static Theme() { Use(false); }
        public static void Use(bool light)
        {
            Light = light;
            // light: paper white on a cool sky tone; dark: midnight blue. Violet for what can be switched, coral for headings.
            if (light) { Bg = Color.FromArgb(234, 239, 247); Surface = Color.White; Raised = Color.FromArgb(242, 245, 251); Line = Color.FromArgb(208, 217, 233); Hover = Color.FromArgb(225, 233, 248); Fg = Color.FromArgb(24, 32, 52); Dim = Color.FromArgb(94, 106, 132); Accent = Color.FromArgb(118, 76, 230); AccentHover = Color.FromArgb(100, 60, 212); Accent2 = Color.FromArgb(226, 88, 58); Good = Color.FromArgb(22, 150, 100); Warn = Color.FromArgb(200, 128, 20); Bad = Color.FromArgb(205, 58, 70); Track = Color.FromArgb(196, 207, 228); }
            else { Bg = Color.FromArgb(16, 20, 30); Surface = Color.FromArgb(25, 31, 45); Raised = Color.FromArgb(34, 42, 60); Line = Color.FromArgb(50, 61, 86); Hover = Color.FromArgb(41, 51, 74); Fg = Color.FromArgb(228, 234, 245); Dim = Color.FromArgb(142, 155, 182); Accent = Color.FromArgb(146, 104, 255); AccentHover = Color.FromArgb(166, 130, 255); Accent2 = Color.FromArgb(255, 136, 102); Good = Color.FromArgb(64, 196, 140); Warn = Color.FromArgb(242, 180, 74); Bad = Color.FromArgb(226, 84, 92); Track = Color.FromArgb(60, 73, 102); }
        }
        public static Color Mix(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
        // the whole text when a label had to be shortened
        public static readonly ToolTip Tip = new ToolTip { InitialDelay = 350, ReshowDelay = 100, AutoPopDelay = 15000 };
        public static bool Cut(Graphics g, string s, Font f, float w) { return TextRenderer.MeasureText(g, s, f, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width > w; }
        public static void Sun(Graphics g, RectangleF r)
        {
            SmoothingMode m = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, d = Math.Min(r.Width, r.Height);
            using (Pen p = new Pen(Color.FromArgb(255, 160, 40), d * .09f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) for (int n = 0; n < 8; n++) { double a = n * Math.PI / 4; g.DrawLine(p, cx + (float)Math.Cos(a) * d * .3f, cy + (float)Math.Sin(a) * d * .3f, cx + (float)Math.Cos(a) * d * .46f, cy + (float)Math.Sin(a) * d * .46f); }
            using (Brush b = new SolidBrush(Color.FromArgb(255, 200, 50))) g.FillEllipse(b, cx - d * .2f, cy - d * .2f, d * .4f, d * .4f); g.SmoothingMode = m;
        }
        public static void Moon(Graphics g, RectangleF r)
        {
            SmoothingMode m = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, d = Math.Min(r.Width, r.Height) * .8f;
            using (GraphicsPath a = new GraphicsPath()) using (GraphicsPath b = new GraphicsPath()) { a.AddEllipse(cx - d / 2, cy - d / 2, d, d); b.AddEllipse(cx - d / 2 + d * .34f, cy - d / 2 - d * .2f, d, d); using (Region q = new Region(a)) { q.Exclude(b); using (Brush br = new SolidBrush(Color.FromArgb(108, 120, 235))) g.FillRegion(br, q); } }
            using (Brush s = new SolidBrush(Color.FromArgb(255, 200, 50))) { g.FillEllipse(s, cx + d * .26f, cy - d * .34f, d * .14f, d * .14f); g.FillEllipse(s, cx + d * .42f, cy - d * .06f, d * .09f, d * .09f); } g.SmoothingMode = m;
        }
        public static float Scale(Control c) { return c.DeviceDpi / 96f; }
        // what lies behind a control: the card it sits on, or its parent
        public static Color BackOf(Control c) { for (Control p = c.Parent; p != null; p = p.Parent) { Card k = p as Card; if (k != null) return k.Fill; if (p.BackColor != Color.Transparent) return p.BackColor; } return Bg; }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height)); if (d < 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
        public static void Fill(Graphics g, RectangleF r, Color c, float rad = Radius) { SmoothingMode m = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath p = Round(r, rad)) using (Brush b = new SolidBrush(c)) g.FillPath(b, p); g.SmoothingMode = m; }
        public static void Stroke(Graphics g, RectangleF r, Color c, float rad = Radius) { SmoothingMode m = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath p = Round(new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), rad)) using (Pen q = new Pen(c)) g.DrawPath(q, p); g.SmoothingMode = m; }
        public static void Text(Graphics g, string s, Font f, RectangleF r, Color c, TextFormatFlags how) { TextRenderer.DrawText(g, s, f, Rectangle.Round(r), c, how | TextFormatFlags.NoPrefix); }
        public const TextFormatFlags Left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine, Center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine, Right = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string list);
        static int Ref(Color c) { return c.R | c.G << 8 | c.B << 16; }
        // title bar in the colors of the window, small rounded corners (Windows 11)
        public static void Frame(Form f)
        {
            try { int dark = Light ? 0 : 1, small = 3, cap = Ref(Bg), text = Ref(Fg), border = Ref(Line); DwmSetWindowAttribute(f.Handle, 20, ref dark, 4); DwmSetWindowAttribute(f.Handle, 33, ref small, 4); DwmSetWindowAttribute(f.Handle, 35, ref cap, 4); DwmSetWindowAttribute(f.Handle, 36, ref text, 4); DwmSetWindowAttribute(f.Handle, 34, ref border, 4); }
            catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        }
        // scroll bars of text boxes and lists in the window's colors
        public static void Scrollbars(Control c) { if (c.IsHandleCreated) Scroll(c); else c.HandleCreated += (s, e) => Scroll(c); }
        static void Scroll(Control c) { try { SetWindowTheme(c.Handle, Light ? "Explorer" : "DarkMode_Explorer", null); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } }

        // drop-down menus (language, long value lists) in the window's colors
        public static ContextMenuStrip Menu(Control owner)
        {
            ContextMenuStrip m = new ContextMenuStrip { Renderer = new Paint(), ShowImageMargin = false, Font = owner.Font, BackColor = Surface, ForeColor = Fg, Padding = new Padding(2) }; return m;
        }
        class Paint : ToolStripProfessionalRenderer
        {
            public Paint() : base(new Colors()) { RoundedEdges = false; }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Selected ? Color.White : Fg; base.OnRenderItemText(e); }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { if (e.Item.Selected) Fill(e.Graphics, new RectangleF(2, 0, e.Item.Width - 4, e.Item.Height), Accent, 4); }
        }
        class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Surface; } }
            public override Color MenuBorder { get { return Line; } }
            public override Color MenuItemBorder { get { return Accent; } }
            public override Color ImageMarginGradientBegin { get { return Surface; } }
            public override Color ImageMarginGradientMiddle { get { return Surface; } }
            public override Color ImageMarginGradientEnd { get { return Surface; } }
        }
    }

    // small flags for the languages, drawn so they look the same on every Windows
    static class Flags
    {
        static void H(Graphics g, Rectangle r, params Color[] c) { for (int n = 0; n < c.Length; n++) using (Brush b = new SolidBrush(c[n])) g.FillRectangle(b, r.X, r.Y + r.Height * n / c.Length, r.Width, r.Height * (n + 1) / c.Length - r.Height * n / c.Length); }
        static void V(Graphics g, Rectangle r, params Color[] c) { for (int n = 0; n < c.Length; n++) using (Brush b = new SolidBrush(c[n])) g.FillRectangle(b, r.X + r.Width * n / c.Length, r.Y, r.Width * (n + 1) / c.Length - r.Width * n / c.Length, r.Height); }
        static void Star(Graphics g, float cx, float cy, float rad, Color c) { PointF[] p = new PointF[10]; for (int n = 0; n < 10; n++) { double a = -Math.PI / 2 + n * Math.PI / 5; float q = n % 2 == 0 ? rad : rad * .42f; p[n] = new PointF(cx + (float)Math.Cos(a) * q, cy + (float)Math.Sin(a) * q); } using (Brush b = new SolidBrush(c)) g.FillPolygon(b, p); }
        public static Bitmap Make(string code, int w, int h)
        {
            Bitmap bmp = new Bitmap(w, h); using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; Rectangle r = new Rectangle(0, 0, w, h); Color red = Color.FromArgb(206, 32, 41), white = Color.White, blue = Color.FromArgb(0, 56, 147);
                switch (code)
                {
                    case "de": H(g, r, Color.Black, Color.FromArgb(221, 0, 0), Color.FromArgb(255, 206, 0)); break;
                    case "fr": V(g, r, Color.FromArgb(0, 35, 149), white, Color.FromArgb(237, 41, 57)); break;
                    case "it": V(g, r, Color.FromArgb(0, 146, 70), white, Color.FromArgb(206, 43, 55)); break;
                    case "ro": V(g, r, Color.FromArgb(0, 43, 127), Color.FromArgb(252, 209, 22), Color.FromArgb(206, 17, 38)); break;
                    case "es": H(g, r, Color.FromArgb(170, 21, 27), Color.FromArgb(241, 191, 0), Color.FromArgb(241, 191, 0), Color.FromArgb(170, 21, 27)); break;
                    case "pl": H(g, r, white, Color.FromArgb(220, 20, 60)); break;
                    case "ru": H(g, r, white, Color.FromArgb(0, 57, 166), Color.FromArgb(213, 43, 30)); break;
                    case "pt": using (Brush b = new SolidBrush(Color.FromArgb(0, 156, 59))) g.FillRectangle(b, r); using (Brush b = new SolidBrush(Color.FromArgb(254, 223, 0))) g.FillPolygon(b, new[] { new PointF(w / 2f, h * .12f), new PointF(w * .9f, h / 2f), new PointF(w / 2f, h * .88f), new PointF(w * .1f, h / 2f) }); using (Brush b = new SolidBrush(Color.FromArgb(0, 39, 118))) g.FillEllipse(b, w / 2f - h * .22f, h * .28f, h * .44f, h * .44f); break;
                    case "tr": using (Brush b = new SolidBrush(Color.FromArgb(227, 10, 23))) g.FillRectangle(b, r); using (Brush b = new SolidBrush(white)) g.FillEllipse(b, w * .2f, h * .22f, h * .56f, h * .56f); using (Brush b = new SolidBrush(Color.FromArgb(227, 10, 23))) g.FillEllipse(b, w * .26f, h * .28f, h * .45f, h * .45f); Star(g, w * .62f, h * .5f, h * .17f, white); break;
                    case "ja": using (Brush b = new SolidBrush(white)) g.FillRectangle(b, r); using (Brush b = new SolidBrush(Color.FromArgb(188, 0, 45))) g.FillEllipse(b, w / 2f - h * .3f, h * .2f, h * .6f, h * .6f); break;
                    case "ko": using (Brush b = new SolidBrush(white)) g.FillRectangle(b, r); using (Brush b = new SolidBrush(Color.FromArgb(205, 46, 58))) g.FillPie(b, w / 2f - h * .27f, h * .23f, h * .54f, h * .54f, 180, 180); using (Brush b = new SolidBrush(Color.FromArgb(0, 71, 160))) g.FillPie(b, w / 2f - h * .27f, h * .23f, h * .54f, h * .54f, 0, 180); break;
                    case "zh": using (Brush b = new SolidBrush(Color.FromArgb(238, 28, 37))) g.FillRectangle(b, r); Star(g, w * .2f, h * .3f, h * .2f, Color.FromArgb(255, 255, 0)); break;
                    case "zt": using (Brush b = new SolidBrush(Color.FromArgb(254, 0, 0))) g.FillRectangle(b, r); using (Brush b = new SolidBrush(Color.FromArgb(0, 0, 149))) g.FillRectangle(b, 0, 0, w / 2, h / 2); using (Brush b = new SolidBrush(white)) g.FillEllipse(b, w / 4f - h * .13f, h / 4f - h * .13f, h * .26f, h * .26f); break;
                    default: using (Brush b = new SolidBrush(Color.FromArgb(1, 33, 105))) g.FillRectangle(b, r); using (Pen p = new Pen(white, h * .2f)) { g.DrawLine(p, 0, 0, w, h); g.DrawLine(p, 0, h, w, 0); } using (Pen p = new Pen(Color.FromArgb(200, 16, 46), h * .08f)) { g.DrawLine(p, 0, 0, w, h); g.DrawLine(p, 0, h, w, 0); }
                        using (Brush b = new SolidBrush(white)) { g.FillRectangle(b, w / 2f - h * .17f, 0, h * .34f, h); g.FillRectangle(b, 0, h / 2f - h * .17f, w, h * .34f); } using (Brush b = new SolidBrush(Color.FromArgb(200, 16, 46))) { g.FillRectangle(b, w / 2f - h * .1f, 0, h * .2f, h); g.FillRectangle(b, 0, h / 2f - h * .1f, w, h * .2f); } break;
                }
                using (Pen p = new Pen(Color.FromArgb(60, 0, 0, 0))) g.DrawRectangle(p, 0, 0, w - 1, h - 1);
            }
            return bmp;
        }
    }

    // a surface with rounded corners; children that are transparent show it through
    // a search field: a rounded field with a magnifier in front, a grey hint while it is empty and a cross to empty it. Esc empties it as well.
    class Search : Card
    {
        public readonly TextBox Box = new TextBox { BorderStyle = BorderStyle.None };
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
        public Search(string hint)
        {
            Fill = Theme.Surface; Box.BackColor = Fill; Box.ForeColor = Theme.Fg; Controls.Add(Box); Cursor = Cursors.IBeam;
            Box.HandleCreated += (s, e) => SendMessage(Box.Handle, 0x1501, (IntPtr)1, hint);   // EM_SETCUEBANNER: the hint stays while the field has the focus
            Box.TextChanged += (s, e) => Invalidate(); Box.GotFocus += (s, e) => Invalidate(); Box.LostFocus += (s, e) => Invalidate();
            Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { Box.Text = ""; e.SuppressKeyPress = true; } };
        }
        RectangleF Cross { get { float k = Theme.Scale(this); return new RectangleF(Width - 24 * k, 0, 24 * k, Height); } }
        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); float k = Theme.Scale(this); int x = (int)(28 * k); Box.SetBounds(x, (Height - Box.Height) / 2, Math.Max(10, Width - x - (int)(26 * k)), Box.Height); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Cursor = Box.Text != "" && Cross.Contains(e.Location) ? Cursors.Hand : Cursors.IBeam; }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (Box.Text != "" && Cross.Contains(e.Location)) Box.Text = ""; Box.Focus(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); Graphics g = e.Graphics; float k = Theme.Scale(this); g.SmoothingMode = SmoothingMode.AntiAlias; RectangleF r = ClientRectangle;
            Theme.Stroke(g, r, Box.Focused ? Theme.Accent : Theme.Line, Radius * k);
            float cx = 14 * k, cy = Height / 2f - 1 * k, rad = 4.5f * k;
            using (Pen p = new Pen(Theme.Dim, 1.6f * k)) { g.DrawEllipse(p, cx - rad, cy - rad, rad * 2, rad * 2); g.DrawLine(p, cx + rad * .7f, cy + rad * .7f, cx + rad * 1.6f, cy + rad * 1.6f); }
            if (Box.Text != "") { RectangleF c = Cross; float mx = c.X + c.Width / 2 - 2 * k, my = Height / 2f, d = 3.5f * k; using (Pen p = new Pen(Theme.Dim, 1.6f * k)) { g.DrawLine(p, mx - d, my - d, mx + d, my + d); g.DrawLine(p, mx - d, my + d, mx + d, my - d); } }
        }
    }

    class Card : Panel
    {
        public Color Fill = Theme.Surface; public float Radius = Theme.Radius;
        public Card() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaintBackground(PaintEventArgs e) { using (Brush b = new SolidBrush(Theme.BackOf(this))) e.Graphics.FillRectangle(b, ClientRectangle); Theme.Fill(e.Graphics, ClientRectangle, Fill, Radius * Theme.Scale(this)); }
        public void Tint(Color c) { Fill = c; Invalidate(true); }
    }

    // a flat button with small rounded corners. Primary: filled with the accent.
    class Btn : Button
    {
        public bool Primary, Danger, Active; public Image Icon; public Action<Graphics, RectangleF> Glyph; bool hover, down;
        public Btn() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Cursor = Cursors.Hand; Margin = new Padding(0); Dock = DockStyle.Fill; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); Invalidate(); using (Graphics g = CreateGraphics()) Theme.Tip.SetToolTip(this, Glyph == null && Theme.Cut(g, Text, Font, Width - 10 - (Icon == null ? 0 : Icon.Width + 6)) ? Text : null); }
        protected override void OnMouseLeave(EventArgs e) { hover = down = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; base.OnMouseUp(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Theme.BackOf(this)); float k = Theme.Scale(this); RectangleF r = new RectangleF(1, 1, Width - 2, Height - 2);
            bool strong = Primary || Danger || Active; Color fill = !Enabled ? Theme.Mix(Theme.BackOf(this), Theme.Raised, .6f) : Danger ? (hover ? Theme.Mix(Theme.Bad, Color.White, .1f) : Theme.Bad) : Primary || Active ? (hover ? Theme.AccentHover : Theme.Accent) : hover ? Theme.Hover : Theme.Raised;
            if (down && Enabled) fill = Theme.Mix(fill, Color.Black, .1f); Theme.Fill(g, r, fill, Theme.Radius * k); if (!strong && Enabled) Theme.Stroke(g, r, Theme.Line, Theme.Radius * k);
            if (Focused && ShowFocusCues) Theme.Stroke(g, new RectangleF(2, 2, Width - 4, Height - 4), Theme.Light ? Theme.Accent : Color.White, Theme.Radius * k);
            if (Glyph != null) { float d = Math.Min(Width, Height) * .62f; Glyph(g, new RectangleF((Width - d) / 2, (Height - d) / 2, d, d)); return; }
            Color tc = !Enabled ? Theme.Dim : strong ? Color.White : Theme.Fg; if (Icon == null) { Theme.Text(g, Text, Font, new RectangleF(4, 0, Width - 8, Height), tc, Theme.Center); return; }
            int tw = Math.Min(Width - Icon.Width - 16, TextRenderer.MeasureText(g, Text, Font).Width), x = (Width - Icon.Width - 6 - tw) / 2; g.DrawImage(Icon, x, (Height - Icon.Height) / 2, Icon.Width, Icon.Height); Theme.Text(g, Text, Font, new RectangleF(x + Icon.Width + 6, 0, tw + 2, Height), tc, Theme.Left);
        }
    }

    // on/off as a switch like in the game. Still a check box for keyboard and screen readers.
    class Switch : CheckBox
    {
        float knob = -1; bool hover; readonly Timer move = new Timer { Interval = 15 };
        public Switch() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true); AutoSize = false; Cursor = Cursors.Hand; Margin = new Padding(0); move.Tick += (s, e) => { float to = Checked ? 1 : 0; knob += Math.Sign(to - knob) * Math.Min(.15f, Math.Abs(to - knob)); if (knob == to) move.Stop(); Invalidate(); }; }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); if (IsHandleCreated && Visible) move.Start(); else knob = Checked ? 1 : 0; Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void Dispose(bool d) { if (d) move.Dispose(); base.Dispose(d); }
        public static void Draw(Graphics g, float x, float y, float k, float knob, bool on, bool hover)
        {
            float w = 36 * k, h = 20 * k; Theme.Fill(g, new RectangleF(x, y, w, h), on ? Theme.Accent : hover ? Theme.Mix(Theme.Track, Theme.Fg, .15f) : Theme.Track, h / 2);
            float d = h - 6 * k; Theme.Fill(g, new RectangleF(x + 3 * k + knob * (w - h), y + 3 * k, d, d), Color.White, d / 2);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Theme.BackOf(this)); if (knob < 0) knob = Checked ? 1 : 0; float k = Theme.Scale(this);
            Draw(g, 2 * k, (Height - 20 * k) / 2, k, knob, Checked, hover); if (Focused && ShowFocusCues) Theme.Stroke(g, new RectangleF(0, (Height - 24 * k) / 2, 40 * k, 24 * k), Theme.Accent, 12 * k);
            Theme.Text(g, Text, Font, new RectangleF(46 * k, 0, Width - 46 * k, Height), Theme.Fg, Theme.Left);
        }
    }
}
