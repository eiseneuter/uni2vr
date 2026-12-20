// The right side of the window: every option of the menu in the game, for the selected profile or for all games. Built from the same list (shared\Options.cs),
// in the same two columns, all groups one below the other. Drawn like the menu in the game: switches, value buttons with arrows, sliders with step buttons.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GUVR
{
    // Conditions and key names in the shared files ask here: the values of the profile that is shown
    static class Cfg
    {
        public static Func<string, string> Get = k => null;
        public static string S(string k, string d) { return Options.Fixed(k) ?? Get(Options.Alias(k)) ?? d; }
        public static bool B(string k, bool d) { string v = S(k, d ? "1" : "0"); return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase); }
    }
}

namespace GUVR.App
{
    enum Kind { Tab, Section, Note, Choice, Slider, Pair, Effect }
    class Item
    {
        public Kind kind; public string label, key, def, help; public string[] vals, names; public float min, max, step, mul; public string unit; public Cond show; public Item second; public bool full; public int col = -1; public float knob = -1;
        public bool Check { get { return kind == Kind.Effect || (kind == Kind.Choice && vals.Length == 2 && Options.IsSwitchValue(vals[0], vals[1])); } }
        public IEnumerable<string> Keys { get { if (key != null && kind != Kind.Effect) yield return key; if (second != null) yield return second.key; } }
    }

    // all options on one sheet that scrolls
    class Sheet : Control
    {
        public readonly List<Item> Items = new List<Item>(); public Func<Item, bool> Own = i => false; public Action<string, string> Put = (k, v) => { }; public Action<Item> Undo = i => { }; public event Action<string> Help;
        struct Cell { public Item i; public RectangleF r; }
        readonly List<Cell> cells = new List<Cell>(); float scroll, total, k = 1; Item hot, drag, nudge; int part, nudgeDir; Point mouse; bool bar; float barAt; readonly Timer repeat = new Timer { Interval = 380 }, slide = new Timer { Interval = 15 };
        Font bold, head, small; string tipNow, tipShown;
        public Sheet() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); repeat.Tick += (s, e) => { repeat.Interval = 70; if (nudge != null) Step(nudge, nudgeDir); }; slide.Tick += (s, e) => Invalidate(); }
        protected override void Dispose(bool d) { if (d) { repeat.Dispose(); slide.Dispose(); } base.Dispose(d); }
        float RowH { get { return 32 * k; } } float Gap { get { return 8 * k; } } float BarW { get { return 10 * k; } }
        float Room { get { return Math.Max(0, total - Height); } }

        // ---- where everything goes: the same columns as in the game ----
        public void Arrange()
        {
            k = Theme.Scale(this); cells.Clear(); List<Item> vis = Items.Where(i => i.show == null || i.show()).ToList(); int n = vis.Count; int[] c = new int[n], h = new int[n], co = new int[n], ro = new int[n];
            for (int q = 0; q < n; q++) { Item i = vis[q]; c[q] = i.full ? 2 : i.col; h[q] = 1; }
            Options.Arrange(c, h, co, ro); float w = Width - BarW - 8 * k, cw = (w - Gap) / 2, extra = 0;
            for (int q = 0; q < n; q++)
            {
                Item i = vis[q]; if (i.kind == Kind.Tab) extra += (q == 0 ? 0 : 18) * k; if (i.kind == Kind.Section) extra += 4 * k;
                float x = co[q] == 1 ? cw + Gap : 0, y = ro[q] * RowH + extra, hh = h[q] * RowH; if (i.kind == Kind.Tab) { hh += 4 * k; extra += 4 * k; }
                cells.Add(new Cell { i = i, r = new RectangleF(x, y, co[q] == 2 ? w : cw, hh) });
            }
            total = (cells.Count == 0 ? 0 : cells.Max(q => q.r.Bottom)) + 12 * k; scroll = Math.Max(0, Math.Min(scroll, Room)); Invalidate();
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Arrange(); }
        public void Top() { scroll = 0; Invalidate(); }

        // ---- values ----
        static string Def(Item i) { return i.key != null && i.key.StartsWith("Map") ? Bind.PadDefault(Array.IndexOf(Bind.Ids, i.key.Substring(3))) : i.def; }
        public static List<string> Kept() { return Cfg.S("KeepEffects", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList(); }
        static int Index(Item i)
        {
            if (i.kind == Kind.Effect) return Kept().Contains(i.key) ? 1 : 0;
            string d = Def(i), v = Cfg.S(i.key, d); if (v == "true") v = "1"; if (v == "false") v = "0"; int n = Array.FindIndex(i.vals, q => q.Equals(v, StringComparison.OrdinalIgnoreCase)); return n >= 0 ? n : Math.Max(0, Array.FindIndex(i.vals, q => q.Equals(d, StringComparison.OrdinalIgnoreCase)));
        }
        static float Num(Item i) { float v; return float.TryParse(Cfg.S(i.key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : float.Parse(i.def, CultureInfo.InvariantCulture); }
        void SetIndex(Item i, int n)
        {
            n = (n + i.names.Length) % i.names.Length; if (i.kind == Kind.Effect) { List<string> k = Kept(); k.Remove(i.key); if (n == 1) k.Add(i.key); Put("KeepEffects", string.Join(",", k)); return; }
            Put(i.key, i.vals[n]); if (i.key.StartsWith("Combo") && n > 0) Double(i);
        }
        void SetNum(Item i, float v) { v = Math.Max(i.min, Math.Min(i.max, (float)Math.Round(v / i.step) * i.step)); if (Math.Abs(v - Num(i)) < i.step * .01f) return; Put(i.key, v.ToString("0.####", CultureInfo.InvariantCulture)); }
        void Step(Item i, int dir) { SetNum(i, Num(i) + dir * i.step); }
        // one combination, one option: the newest one wins
        void Double(Item changed)
        {
            Item me = Items.FirstOrDefault(x => x == changed || x.second == changed); if (me == null || me.second == null) return; string a = Cfg.S(me.key, "none"), b = Cfg.S(me.second.key, "none");
            foreach (Item r in Items.Where(x => x != me && x.kind == Kind.Pair && x.key.StartsWith("Combo")).ToList()) { string c = Cfg.S(r.key, "none"), d = Cfg.S(r.second.key, "none"); if ((c == a && d == b) || (c == b && d == a)) { Put(r.key, "none"); Put(r.second.key, "none"); Help?.Invoke(Lang.F("This combination belonged to “{0}”, it is now empty there.", Lang.T(r.label))); } }
        }

        // ---- the parts of a row ----
        RectangleF Ctl(Cell c, int line = 0) { RectangleF r = c.r; float w = c.i.Check ? 110 * k : Math.Min(210 * k, r.Width * .52f); if (c.i.kind == Kind.Pair) w = c.i.full ? Math.Min(w * 2, r.Width * .66f) : r.Width - 110 * k; return new RectangleF(r.Right - w - 6 * k, r.Y + line * RowH + 4 * k, w, RowH - 8 * k); }
        RectangleF UndoBox(Cell c) { RectangleF a = Ctl(c); return new RectangleF(a.X - 30 * k, c.r.Y + (RowH - 22 * k) / 2, 22 * k, 22 * k); }
        Cell Shown(Cell c) { c.r = new RectangleF(c.r.X, c.r.Y - scroll, c.r.Width, c.r.Height); return c; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Theme.Bg); if (bold == null) { bold = new Font(Font, FontStyle.Bold); head = new Font(Font.FontFamily, Font.Size * 1.3f); small = new Font(Font.FontFamily, Font.Size * .85f, FontStyle.Bold); }
            bool moving = false; tipNow = null;
            foreach (Cell c0 in cells)
            {
                Cell c = Shown(c0); if (c.r.Bottom < 0 || c.r.Y > Height) continue; Item i = c.i; RectangleF r = c.r; bool on = i == hot;
                if (i.kind == Kind.Tab) { Theme.Text(g, Lang.T(i.label), head, new RectangleF(r.X + 2 * k, r.Y, r.Width, r.Height - 8 * k), Theme.Fg, Theme.Left); using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, r.X, r.Bottom - 6 * k, r.Right, r.Bottom - 6 * k); continue; }
                if (i.kind == Kind.Section) { Theme.Text(g, Lang.T(i.label).ToUpper(), small, new RectangleF(r.X + 4 * k, r.Y + 8 * k, r.Width, r.Height - 8 * k), Theme.Accent2, Theme.Left); continue; }
                if (i.kind == Kind.Note) { if (!string.IsNullOrEmpty(i.label)) Theme.Text(g, Lang.T(i.label), Font, new RectangleF(r.X + 10 * k, r.Y, r.Width - 12 * k, r.Height), Theme.Dim, Theme.Left); continue; }
                Theme.Fill(g, new RectangleF(r.X, r.Y + 2 * k, r.Width, r.Height - 4 * k), on ? Theme.Hover : Theme.Surface, Theme.Radius * k);
                bool mine = Own(i); RectangleF a = Ctl(c); float lw = a.X - r.X - (mine ? 42 : 16) * k; Theme.Text(g, Lang.T(i.label), mine ? bold : Font, new RectangleF(r.X + 10 * k, r.Y, lw, RowH), Theme.Fg, Theme.Left); if (on && Theme.Cut(g, Lang.T(i.label), mine ? bold : Font, lw)) tipNow = Lang.T(i.label);
                if (mine) { RectangleF u = UndoBox(c); bool uh = on && part == 9; if (uh) Theme.Fill(g, u, Theme.Raised, 4 * k); Theme.Text(g, "×", Font, u, uh ? Theme.Fg : Theme.Dim, Theme.Center); }
                if (i.kind == Kind.Slider) Slider(g, i, a, on);
                else if (i.Check)
                {
                    bool yes = Index(i) == 1; float to = yes ? 1 : 0; if (i.knob < 0) i.knob = to; i.knob += Math.Sign(to - i.knob) * Math.Min(.2f, Math.Abs(to - i.knob)); if (i.knob != to) moving = true;
                    Theme.Text(g, Lang.T(i.names[yes ? 1 : 0]), Font, new RectangleF(a.X, a.Y, a.Width - 46 * k, a.Height), yes ? Theme.Fg : Theme.Dim, Theme.Right); Switch.Draw(g, a.Right - 38 * k, a.Y + (a.Height - 20 * k) / 2, k, i.knob, yes, on);
                }
                else if (i.kind == Kind.Pair) { float w = (a.Width - 22 * k) / 2; Value(g, i, new RectangleF(a.X, a.Y, w, a.Height), on && part / 10 == 0 ? part % 10 : -1); Theme.Text(g, "+", Font, new RectangleF(a.X + w, a.Y, 22 * k, a.Height), Theme.Dim, Theme.Center); Value(g, i.second, new RectangleF(a.Right - w, a.Y, w, a.Height), on && part / 10 == 1 ? part % 10 : -1); }
                else Value(g, i, a, on ? part % 10 : -1);
            }
            if (moving) slide.Start(); else slide.Stop(); if (tipNow != tipShown) { tipShown = tipNow; Theme.Tip.SetToolTip(this, tipNow); }
            if (Room > 0) { float h = Math.Max(30 * k, Height * Height / total), y = scroll / Room * (Height - h); Theme.Fill(g, new RectangleF(Width - BarW + 3 * k, 0, BarW - 6 * k, Height), Theme.Mix(Theme.Bg, Theme.Track, .35f), 3 * k); Theme.Fill(g, new RectangleF(Width - BarW + 3 * k, y, BarW - 6 * k, h), bar ? Theme.Accent : Theme.Track, 3 * k); }
        }
        // value button: ‹ value ›, many values open a list. part: 1 back, 2 middle, 3 on
        void Value(Graphics g, Item i, RectangleF a, int hp)
        {
            Theme.Fill(g, a, hp > 0 ? Theme.Hover : Theme.Raised, 5 * k); Theme.Stroke(g, a, hp > 0 ? Theme.Accent : Theme.Line, 5 * k); float aw = 24 * k;
            Theme.Text(g, "‹", head, new RectangleF(a.X, a.Y - 2 * k, aw, a.Height), hp == 1 ? Theme.Accent : Theme.Dim, Theme.Center); Theme.Text(g, "›", head, new RectangleF(a.Right - aw, a.Y - 2 * k, aw, a.Height), hp == 3 ? Theme.Accent : Theme.Dim, Theme.Center);
            Theme.Text(g, Lang.T(i.names[Index(i)]) + (i.names.Length > 6 ? "  ▾" : ""), Font, new RectangleF(a.X + aw, a.Y, a.Width - 2 * aw, a.Height), Theme.Fg, Theme.Center);
        }
        float NumW { get { return 52 * k; } } float NudgeW { get { return 22 * k; } }
        RectangleF Track(RectangleF a) { return new RectangleF(a.X + NudgeW + 12 * k, a.Y, a.Width - NumW - 2 * NudgeW - 24 * k, a.Height); }
        void Slider(Graphics g, Item i, RectangleF a, bool on)
        {
            RectangleF t = Track(a), lo = new RectangleF(a.X, a.Y + (a.Height - NudgeW) / 2, NudgeW, NudgeW), hi = new RectangleF(t.Right + 12 * k, lo.Y, NudgeW, NudgeW); float val = Num(i), f = Math.Max(0, Math.Min(1, (val - i.min) / (i.max - i.min))), cy = a.Y + a.Height / 2;
            for (int n = 0; n < 2; n++) { RectangleF b = n == 0 ? lo : hi; bool h = on && part == (n == 0 ? 1 : 3); Theme.Fill(g, b, h ? Theme.Accent : Theme.Raised, 5 * k); if (!h) Theme.Stroke(g, b, Theme.Line, 5 * k); Theme.Text(g, n == 0 ? "‹" : "›", head, new RectangleF(b.X, b.Y - 2 * k, b.Width, b.Height), h ? Color.White : Theme.Fg, Theme.Center); }
            Theme.Fill(g, new RectangleF(t.X, cy - 2 * k, t.Width, 4 * k), Theme.Track, 2 * k); Theme.Fill(g, new RectangleF(t.X, cy - 2 * k, Math.Max(4 * k, t.Width * f), 4 * k), Theme.Accent, 2 * k);
            float kx = t.X + t.Width * f, kd = (on && part == 2 || drag == i ? 16 : 14) * k; RectangleF kb = new RectangleF(kx - kd / 2, cy - kd / 2, kd, kd); Theme.Fill(g, kb, Color.White, kd / 2); Theme.Stroke(g, kb, Theme.Accent, kd / 2);
            Theme.Text(g, Math.Round(val * i.mul).ToString("0") + (i.unit == "" ? "" : " " + i.unit), Font, new RectangleF(a.Right - NumW, a.Y, NumW, a.Height), Theme.Fg, Theme.Right);
        }

        // ---- mouse ----
        bool Find(Point p, out Cell c, out int pt)
        {
            pt = 0; c = default(Cell); foreach (Cell q0 in cells)
            {
                Cell q = Shown(q0); if (!q.r.Contains(p) || q.i.kind == Kind.Tab || q.i.kind == Kind.Section || q.i.kind == Kind.Note) continue; c = q; RectangleF a = Ctl(q);
                if (Own(q.i) && UndoBox(q).Contains(p)) { pt = 9; return true; }
                if (q.i.kind == Kind.Slider) { RectangleF t = Track(a); pt = p.X >= a.X && p.X < t.X - 4 * k ? 1 : p.X > t.Right + 4 * k && p.X < t.Right + 12 * k + NudgeW ? 3 : p.X >= t.X - 4 * k && p.X <= t.Right + 4 * k ? 2 : 0; return true; }
                if (q.i.Check) { pt = p.X >= a.X - 20 * k ? 2 : 0; return true; }
                if (q.i.kind == Kind.Pair)
                {
                    float w = (a.Width - 22 * k) / 2; RectangleF a1 = new RectangleF(a.X, a.Y, w, a.Height), a2 = new RectangleF(a.Right - w, a.Y, w, a.Height);
                    for (int s = 0; s < 2; s++) { RectangleF b = s == 0 ? a1 : a2; if (p.X >= b.X && p.X <= b.Right && p.Y >= b.Y - 6 * k && p.Y <= b.Bottom + 6 * k) { pt = s * 10 + (p.X < b.X + 24 * k ? 1 : p.X > b.Right - 24 * k ? 3 : 2); return true; } }
                    return true;
                }
                pt = p.X < a.X ? 0 : p.X < a.X + 24 * k ? 1 : p.X > a.Right - 24 * k ? 3 : 2; return true;
            }
            return false;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); mouse = e.Location;
            if (bar) { float h = Math.Max(30 * k, Height * Height / total); scroll = Math.Max(0, Math.Min(Room, (e.Y - barAt) / Math.Max(1, Height - h) * Room)); Invalidate(); return; }
            if (drag != null) { foreach (Cell dc in cells) if (dc.i == drag) { RectangleF t = Track(Ctl(Shown(dc))); SetNum(drag, drag.min + (drag.max - drag.min) * (e.X - t.X) / t.Width); } Invalidate(); return; }
            Cell c; int pt; Item was = hot; int wp = part; hot = Find(e.Location, out c, out pt) ? c.i : null; part = pt; Cursor = hot != null && pt > 0 ? Cursors.Hand : Cursors.Default;
            if (hot != was || (part == 9) != (wp == 9)) Help?.Invoke(hot == null ? "" : pt == 9 ? Lang.T(Profile.ForGame ? "Remove this profile's own value. Then the setting for all games applies again." : "Back to the default value.") : Lang.T(hot.help));
            if (hot != was || part != wp) Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (drag == null && !bar) { hot = null; Invalidate(); } }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); Focus(); if (e.Button != MouseButtons.Left) return;
            if (e.X > Width - BarW - 2 && Room > 0) { float h = Math.Max(30 * k, Height * Height / total), y = scroll / Room * (Height - h); barAt = e.Y >= y && e.Y <= y + h ? e.Y - y : h / 2; bar = true; OnMouseMove(e); return; }
            Cell c; int pt; if (!Find(e.Location, out c, out pt)) return; Item i = c.i;
            if (pt == 9) { Undo(i); return; }
            if (i.kind == Kind.Slider) { if (pt == 1 || pt == 3) { nudge = i; nudgeDir = pt == 1 ? -1 : 1; Step(i, nudgeDir); repeat.Interval = 380; repeat.Start(); } else if (pt == 2) { drag = i; OnMouseMove(e); } return; }
            if (i.Check) { SetIndex(i, Index(i) + 1); return; }
            Item v = i.kind == Kind.Pair && pt >= 10 ? i.second : i; int p = pt % 10; if (p == 0) { if (i.kind == Kind.Pair) return; p = 2; }
            if (p == 1) SetIndex(v, Index(v) - 1); else if (p == 3) SetIndex(v, Index(v) + 1); else if (v.names.Length > 6) List(v, e.Location); else SetIndex(v, Index(v) + 1);
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = null; nudge = null; repeat.Stop(); if (bar) { bar = false; Invalidate(); } }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); scroll = Math.Max(0, Math.Min(Room, scroll - e.Delta * RowH * 2.5f / 120)); OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, mouse.X, mouse.Y, 0)); Invalidate(); }
        void List(Item v, Point at)
        {
            ContextMenuStrip m = Theme.Menu(this); int now = Index(v); for (int n = 0; n < v.names.Length; n++) { int pick = n; ToolStripMenuItem t = new ToolStripMenuItem(Lang.T(v.names[n])) { Checked = n == now }; t.Click += (s, e) => SetIndex(v, pick); m.Items.Add(t); }
            m.Closed += (s, e) => BeginInvoke((Action)m.Dispose); m.Show(this, at);
        }
    }

    class Profile : Options
    {
        public static bool ForGame;
        public readonly TableLayoutPanel View = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = new Padding(0) };
        readonly Sheet sheet = new Sheet { Dock = DockStyle.Fill, Margin = new Padding(0) }; readonly Label title = new Label(), help = new Label(); readonly Panel manual = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Visible = false, Margin = new Padding(0) };
        readonly Func<string> sel; Ini own, rule, all; Item last;
        public readonly Btn Reset = new Btn(), All = new Btn(), Language = new Btn(); public readonly Switch Dev = new Switch(); public bool Helping { get { return manual.Visible; } }

        public Profile(Func<string> selected, string text)
        {
            sel = selected; View.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); View.RowStyles.Add(new RowStyle(SizeType.AutoSize)); View.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); View.RowStyles.Add(new RowStyle(SizeType.Absolute, 58)); View.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            title.AutoSize = true; title.Font = new Font(Lang.Font, 13); title.ForeColor = Theme.Fg; title.Margin = new Padding(0, 0, 0, 6); View.Controls.Add(title, 0, 0);
            Panel body = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) }; body.Controls.Add(sheet); body.Controls.Add(manual); View.Controls.Add(body, 0, 1);
            sheet.Font = new Font(Lang.Font, 9.25f); sheet.Help += s => help.Text = s; sheet.Put = (k, v) => { Put(k, v); Load(); }; sheet.Own = i => sel() != null && i.Keys.Any(k => own.Get(k) != null); sheet.Undo = i => { foreach (string k in i.Keys) Put(k, null); Load(); };
            help.Dock = DockStyle.Fill; help.ForeColor = Theme.Dim; help.Margin = new Padding(2, 6, 0, 4); help.AutoSize = false; View.Controls.Add(help, 0, 2);
            TableLayoutPanel btn = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) }; btn.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); for (int n = 0; n < 3; n++) btn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            Btn[] bs = { All, Reset, Language }; for (int n = 0; n < 3; n++) { bs[n].Margin = new Padding(n == 0 ? 0 : 4, 0, n == 2 ? 0 : 4, 0); btn.Controls.Add(bs[n], n, 0); } View.Controls.Add(btn, 0, 3);
            Language.Text = Lang.Codes.First(c => c.StartsWith(Lang.Code + "|")).Split('|')[1] + "  ▾"; Language.Icon = Flags.Make(Lang.Code, 21, 14); Tell(Language, "Language of Uni2VR and of the menu in the game."); Tell(All, "Copies this profile's values into the settings for all games."); Tell(Reset, "Back to the defaults.");
            // the manual, with the developer switch at its end
            LinkLabel m = new LinkLabel { AutoSize = true, MaximumSize = new Size(760, 0), Text = text, ForeColor = Theme.Fg, LinkColor = Theme.Accent, ActiveLinkColor = Theme.Accent2, VisitedLinkColor = Theme.Accent, LinkBehavior = LinkBehavior.HoverUnderline, Margin = new Padding(0), Location = new Point(4, 4) }; m.Links.Clear(); foreach (System.Text.RegularExpressions.Match u in System.Text.RegularExpressions.Regex.Matches(text, @"https://\S+|\S+@\S+\.\w+")) m.Links.Add(u.Index, u.Length, u.Value.Contains("@") && !u.Value.StartsWith("http") ? "mailto:" + u.Value : u.Value); m.LinkClicked += (s, e) => { try { System.Diagnostics.Process.Start((string)e.Link.LinkData); } catch (Exception) { } }; manual.Controls.Add(m); Theme.Scrollbars(manual);
            Dev.Text = Lang.T("Developer: voice notes per game"); Dev.Size = new Size(460, 30); manual.Controls.Add(Dev); m.SizeChanged += (s, e) => Dev.Location = new Point(4, m.Bottom + 24);
            Build(); cond = null; col = -1; Choice("Auto Attach", "AutoAttach", "1", "Off: Uni2VR leaves this game alone until you click Attach Now in this window.", "0|Off", "1|On"); Choice("Legacy Graphics (Direct3D 9)", "Dx9", "1", "Only for older games. Applies at the next start.", "0|Force Direct3D 11", "1|Game Default");
        }
        void Tell(Control c, string text) { c.MouseEnter += (s, e) => help.Text = Lang.T(text); }
        public void ShowHelp(bool on) { manual.Visible = on; sheet.Visible = !on; help.Text = ""; Load(); }

        // ---- the list becomes items ----
        Item New(Kind k, string label, string key, string text) { Item i = new Item { kind = k, label = label, key = key, help = text, show = cond, col = col }; sheet.Items.Add(i); last = i; return i; }
        protected override void Add(string tab) { New(Kind.Tab, tab, null, null).full = true; }
        protected override void Section(string s) { New(Kind.Section, s, null, null).full = true; }
        protected override void Note(string s) { New(Kind.Note, s, null, null).full = true; }
        protected override void Full() { if (last != null) last.full = true; }
        protected override void Stats() { }   // only the game knows
        protected override void Button(string label, string text) { }   // only of use inside the game
        protected override void Choice(string label, string key, string def, string text, params string[] o) { Choose(label, key, def, text, o); }
        Item Choose(string label, string key, string def, string text, string[] o) { Item i = New(Kind.Choice, label, key, text); i.def = def; i.vals = o.Select(x => x.Split('|')[0]).ToArray(); i.names = o.Select(x => x.Split('|')[1]).ToArray(); return i; }
        protected override void Slider(string label, string key, float def, float min, float max, float step, float mul, string unit, string text) { Item i = New(Kind.Slider, label, key, text); i.def = def.ToString(CultureInfo.InvariantCulture); i.min = min; i.max = max; i.step = step; i.mul = mul; i.unit = unit; }
        protected override void Pair(string label, string k1, string d1, string k2, string d2, string text, string[] o1, string[] o2) { Item i = Choose(label, k1, d1, text, o1); i.kind = Kind.Pair; Item b = Choose(label, k2, d2, text, o2); sheet.Items.Remove(b); i.second = b; last = i; }
        protected override void Effect(string label, string key, string text) { Item i = New(Kind.Effect, label, key, text); i.names = new[] { "Off", "Game Default" }; i.vals = new[] { "0", "1" }; }

        // ---- values ----
        void Put(string k, string v) { string g = sel(); Ini f = g == null ? Ini.Global : Ini.For(g); string off = Unset(k); if (off != null && v != null && Cfg.B(off, true)) f.Set(off, "0"); f.Set(k, v); f.Save(); Read(); }
        void Read() { string g = sel(); all = Ini.Global; own = g == null ? all : Ini.For(g); rule = g == null ? null : new Ini(Path.Combine(Engine.Root, "rules", g + ".ini")); ForGame = g != null; Cfg.Get = k => own.Get(k) ?? (rule == null ? null : rule.Get(k)) ?? all.Get(k); }
        public void Load()
        {
            Read(); string g = sel(); title.Text = manual.Visible ? Lang.T("Help") : g == null ? Lang.T("Settings for all games") : Lang.F("Profile: {0}", own.Get("GameTitle") ?? g); All.Enabled = g != null && !manual.Visible; Reset.Enabled = !manual.Visible; sheet.Arrange();
        }
        public void Picked() { sheet.Top(); }
        IEnumerable<string> Keys() { return sheet.Items.SelectMany(i => i.Keys); }
        public void Clear() { string g = sel(); Ini f = g == null ? Ini.Global : Ini.For(g); foreach (string k in Keys()) f.Set(k, null); f.Set("KeepEffects", null); f.Save(); Load(); }
        // what belongs to one game only stays there
        public void ToAll() { string g = sel(); if (g == null) return; Ini from = Ini.For(g), to = Ini.Global; string[] not = { "View", "BodyView", "BodyUp", "BodyForward", "WorldSize", "HandScale", "HandX", "HandY", "HandZ", "CamX", "CamY", "CamZ", "AutoAttach", "Dx9", "KeyMap" }; foreach (string k in Keys()) if (!not.Contains(k) && from.Get(k) != null) to.Set(k, from.Get(k)); if (from.Get("KeepEffects") != null) to.Set("KeepEffects", from.Get("KeepEffects")); to.Save(); help.Text = Lang.T("Now applies to all games without their own value. Weapon size and offsets, world scale and camera type stay in this profile only."); }
    }
}
