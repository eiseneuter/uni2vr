// The profile list: favorite star, game, how playable it is in VR, last change. A click on a column head sorts by it.
// Favorites and ratings live in library.ini, so marking a game does not count as a change of its profile.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GUVR.App
{
    class Entry { public string Key, Title, File; public bool Fav, Running; public int Play; public DateTime Changed; }

    static class Library
    {
        static Ini Ini { get { return new Ini(Path.Combine(Engine.Root, "library.ini")); } }
        public static bool Fav(string k) { return Ini.Get(k + ".Favorite") == "1"; }
        public static int Play(string k) { int v; return int.TryParse(Ini.Get(k + ".Playable"), out v) ? Math.Max(0, Math.Min(100, v)) : 0; }
        public static void Set(string k, string what, string v) { Ini f = Ini; f.Set(k + "." + what, v); f.Save(); }
    }

    class Grid : Control
    {
        public readonly List<Entry> Rows = new List<Entry>(); public string AllGames = "All Games (Default)"; public string[] Heads = { "", "Game", "Playable", "Modified" };
        string tipNow, tipShown; public event Action Picked, Started; public event Action<string[]> Dropped;
        int sort = 3, hover = -1, hoverCol = -1, sizing = -1; bool desc = true; float scroll, k = 1, playW = 96, timeW = 128, sizeFrom, sizeAt; Entry chosen; bool bar; float barAt;
        public Grid() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); AllowDrop = true; string s = Ini.Global.Get("ProfileSort") ?? "3d"; int n; if (int.TryParse(s.Substring(0, 1), out n)) sort = n; desc = s.EndsWith("d"); string[] w = (Ini.Global.Get("ProfileCols") ?? "").Split(','); float a, b; if (w.Length == 2 && float.TryParse(w[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a) && float.TryParse(w[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out b)) { playW = a; timeW = b; } }
        float HeadH { get { return 28 * k; } } float RowH { get { return 30 * k; } } float StarW { get { return 34 * k; } } float PlayW { get { return playW * k; } } float TimeW { get { return timeW * k; } }
        float Room { get { return Math.Max(0, (Shown().Count) * RowH - (Height - HeadH)); } }
        public string Selected { get { return chosen == null ? null : chosen.Key; } }

        // the default row first, then the profiles in the chosen order
        List<Entry> Shown()
        {
            IEnumerable<Entry> p = Rows.Where(r => r.Key != null);
            if (filter != "") p = p.Where(r => r.Title.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 || (r.File ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
            Func<Entry, IComparable> by = sort == 0 ? (Func<Entry, IComparable>)(r => r.Fav) : sort == 1 ? r => r.Title.ToLowerInvariant() : sort == 2 ? (Func<Entry, IComparable>)(r => r.Play) : r => r.Changed;
            p = desc ? p.OrderByDescending(by).ThenBy(r => r.Title) : p.OrderBy(by).ThenBy(r => r.Title); return Rows.Where(r => r.Key == null).Concat(p).ToList();
        }
        // only the profiles whose name or ini file contains this text; the default row always stays
        string filter = "";
        public void Filter(string s) { filter = (s ?? "").Trim(); scroll = 0; if (chosen != null) Visible_(chosen); Invalidate(); }
        public void Pick(string key) { chosen = Rows.FirstOrDefault(r => r.Key == key) ?? Rows.FirstOrDefault(r => r.Key == null); Visible_(chosen); Invalidate(); }
        void Visible_(Entry e) { int n = Shown().IndexOf(e); if (n < 0) return; float y = n * RowH, room = Height - HeadH; if (y < scroll) scroll = y; else if (y + RowH > scroll + room) scroll = y + RowH - room; }

        // columns: star, game, playable, changed
        RectangleF Col(int c, float y, float h) { float w = Width - 10 * k; return c == 0 ? new RectangleF(0, y, StarW, h) : c == 1 ? new RectangleF(StarW, y, w - StarW - PlayW - TimeW, h) : c == 2 ? new RectangleF(w - PlayW - TimeW, y, PlayW, h) : new RectangleF(w - TimeW, y, TimeW, h); }
        RectangleF PlayBox(float y) { RectangleF c = Col(2, y, RowH); float w = Math.Min(c.Width - 16 * k, 76 * k); return new RectangleF(c.X + 8 * k, y + 5 * k, w, RowH - 10 * k); }
        // the edges between the columns can be dragged: 1 = game | playable, 2 = playable | changed
        int EdgeAt(int x, int y) { if (y >= HeadH) return -1; for (int c = 2; c <= 3; c++) if (Math.Abs(x - Col(c, 0, 1).X) <= 5 * k) return c - 1; return -1; }

        protected override void OnPaint(PaintEventArgs e)
        {
            k = Theme.Scale(this); Graphics g = e.Graphics; g.Clear(Theme.Surface); Font small = new Font(Font.FontFamily, Font.Size * .85f), bold = new Font(Font.FontFamily, Font.Size * .85f, FontStyle.Bold), star = new Font(Font.FontFamily, Font.Size * 1.45f);
            tipNow = null; List<Entry> list = Shown(); g.SetClip(new RectangleF(0, HeadH, Width, Height - HeadH));
            for (int n = 0; n < list.Count; n++)
            {
                Entry r = list[n]; float y = HeadH + n * RowH - scroll; if (y + RowH < HeadH || y > Height) continue; bool sel = r == chosen, hov = n == hover;
                if (sel || hov) Theme.Fill(g, new RectangleF(4 * k, y + 2 * k, Width - 18 * k, RowH - 4 * k), sel ? Theme.Mix(Theme.Surface, Theme.Accent, Theme.Light ? .14f : .22f) : Theme.Hover, 5 * k);
                if (sel) Theme.Fill(g, new RectangleF(4 * k, y + 8 * k, 3 * k, RowH - 16 * k), Theme.Accent, 1.5f * k);
                if (r.Key == null) { Theme.Text(g, r.Title, Font, Col(1, y, RowH), Theme.Dim, Theme.Left); continue; }
                Theme.Text(g, r.Fav ? "★" : "☆", star, Col(0, y, RowH), r.Fav ? Color.FromArgb(232, 178, 40) : hov && hoverCol == 0 ? Theme.Fg : Theme.Dim, Theme.Center);
                RectangleF c1 = Col(1, y, RowH); Size tw = TextRenderer.MeasureText(g, r.Title, Font); float tx = Math.Min(tw.Width, c1.Width * .7f);
                Theme.Text(g, r.Title, Font, new RectangleF(c1.X, y, tx + 4, RowH), r.Running ? Theme.Accent2 : Theme.Fg, Theme.Left); if (hov) tipNow = r.Title + "  (" + r.File + ")"; Theme.Text(g, "(" + r.File + ")" + (r.Running ? "  · " + Lang.T("running") : ""), small, new RectangleF(c1.X + tx + 8 * k, y, c1.Width - tx - 10 * k, RowH), Theme.Dim, Theme.Left);
                RectangleF pb = PlayBox(y); bool ph = hov && hoverCol == 2; Theme.Fill(g, pb, ph ? Theme.Hover : Theme.Raised, 4 * k); if (r.Play > 0) Theme.Fill(g, new RectangleF(pb.X, pb.Y, Math.Max(8 * k, pb.Width * r.Play / 100f), pb.Height), Theme.Mix(Theme.Raised, Rate(r.Play), .55f), 4 * k);
                Theme.Stroke(g, pb, ph ? Theme.Accent : Theme.Line, 4 * k); Theme.Text(g, r.Play + " %", small, pb, Theme.Fg, Theme.Center);
                Theme.Text(g, r.Changed.ToString("g"), small, Col(3, y, RowH), Theme.Dim, Theme.Left);
            }
            if (tipNow != tipShown) { tipShown = tipNow; Theme.Tip.SetToolTip(this, tipNow); }
            g.ResetClip(); using (Brush b = new SolidBrush(Theme.Surface)) g.FillRectangle(b, 0, 0, Width, HeadH); using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, 8 * k, HeadH - 1, Width - 8 * k, HeadH - 1);
            for (int c = 0; c < 4; c++) { RectangleF h = Col(c, 0, HeadH); string t = c == 0 ? "★" : Lang.T(Heads[c]); if (c == sort) t += desc ? "  ▾" : "  ▴"; bool hh = hover == -2 && hoverCol == c; Theme.Text(g, t, bold, c == 2 ? new RectangleF(h.X + 12 * k, 0, h.Width, HeadH) : h, c == sort || hh ? Theme.Fg : Theme.Dim, c == 0 ? Theme.Center : Theme.Left); }
            if (Room > 0) { float all = Height - HeadH, h = Math.Max(24 * k, all * all / (all + Room)), y = HeadH + scroll / Room * (all - h); Theme.Fill(g, new RectangleF(Width - 9 * k, y, 5 * k, h), bar ? Theme.Accent : Theme.Track, 2.5f * k); }
            small.Dispose(); bold.Dispose(); star.Dispose();
        }
        public static Color Rate(int p) { return p >= 70 ? Theme.Good : p >= 40 ? Theme.Warn : p > 0 ? Theme.Bad : Theme.Track; }

        int RowAt(int y) { if (y < HeadH) return -2; int n = (int)((y - HeadH + scroll) / RowH); return n < Shown().Count ? n : -1; }
        int ColAt(int x) { for (int c = 0; c < 4; c++) { RectangleF r = Col(c, 0, 1); if (x >= r.X && x < r.Right) return c; } return -1; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (sizing > 0) { float d = (sizeFrom - e.X) / k; if (sizing == 1) playW = Math.Max(60, Math.Min(400, sizeAt + d)); else timeW = Math.Max(70, Math.Min(400, sizeAt + d)); Invalidate(); return; }
            if (EdgeAt(e.X, e.Y) > 0) { Cursor = Cursors.VSplit; return; }
            if (bar) { float all = Height - HeadH, h = Math.Max(24 * k, all * all / (all + Room)); scroll = Math.Max(0, Math.Min(Room, (e.Y - HeadH - barAt) / Math.Max(1, all - h) * Room)); Invalidate(); return; }
            int r = RowAt(e.Y), c = ColAt(e.X); if (r != hover || c != hoverCol) { hover = r; hoverCol = c; Invalidate(); }
            List<Entry> l = Shown(); bool hand = r == -2 || (r >= 0 && l[r].Key != null && (c == 0 || c == 2 && PlayBox(HeadH + r * RowH - scroll).Contains(e.Location))); Cursor = hand ? Cursors.Hand : Cursors.Default;
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = hoverCol = -1; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); Focus(); if (e.Button != MouseButtons.Left) return;
            if (e.X > Width - 12 * k && Room > 0 && e.Y > HeadH) { float all = Height - HeadH, h = Math.Max(24 * k, all * all / (all + Room)), y = HeadH + scroll / Room * (all - h); barAt = e.Y >= y && e.Y <= y + h ? e.Y - y : h / 2; bar = true; return; }
            int edge = EdgeAt(e.X, e.Y); if (edge > 0) { sizing = edge; sizeFrom = e.X; sizeAt = edge == 1 ? playW : timeW; return; }
            int r = RowAt(e.Y), c = ColAt(e.X); if (r == -2) { if (c < 0) return; if (sort == c) desc = !desc; else { sort = c; desc = c != 1; } Ini f = Ini.Global; f.Set("ProfileSort", sort + (desc ? "d" : "a")); f.Save(); Invalidate(); return; }
            if (r < 0) return; Entry x = Shown()[r];
            if (x.Key != null && c == 0) { x.Fav = !x.Fav; Library.Set(x.Key, "Favorite", x.Fav ? "1" : null); Invalidate(); return; }
            float y0 = HeadH + r * RowH - scroll; if (x.Key != null && c == 2 && PlayBox(y0).Contains(e.Location)) { Rate(x, PlayBox(y0)); return; }
            if (chosen != x) { chosen = x; Invalidate(); Picked?.Invoke(); }
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); bar = false; if (sizing > 0) { sizing = -1; Ini f = Ini.Global; f.Set("ProfileCols", playW.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + timeW.ToString(System.Globalization.CultureInfo.InvariantCulture)); f.Save(); } }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); int r = RowAt(e.Y), c = ColAt(e.X); if (r >= 0 && c != 0 && c != 2 && Shown()[r].Key != null) Started?.Invoke(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); scroll = Math.Max(0, Math.Min(Room, scroll - e.Delta * RowH * 3 / 120)); Invalidate(); }
        protected override bool IsInputKey(Keys key) { return key == Keys.Up || key == Keys.Down || base.IsInputKey(key); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); List<Entry> l = Shown(); int n = l.IndexOf(chosen); if (e.KeyCode == Keys.Enter && chosen != null && chosen.Key != null) { Started?.Invoke(); return; }
            if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down) return; n = Math.Max(0, Math.Min(l.Count - 1, n + (e.KeyCode == Keys.Up ? -1 : 1))); if (n < l.Count && l[n] != chosen) { chosen = l[n]; Visible_(chosen); Invalidate(); Picked?.Invoke(); }
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); scroll = Math.Max(0, Math.Min(Room, scroll)); }
        // profiles dropped from the Explorer are imported
        protected override void OnDragEnter(DragEventArgs e) { base.OnDragEnter(e); string[] f = e.Data.GetData(DataFormats.FileDrop) as string[]; e.Effect = f != null && f.Any(x => x.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)) ? DragDropEffects.Copy : DragDropEffects.None; }
        protected override void OnDragDrop(DragEventArgs e) { base.OnDragDrop(e); string[] f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) Dropped?.Invoke(f.Where(x => x.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)).ToArray()); }

        // how playable: ten points open upwards, the mouse fills them, a click keeps the value
        void Rate(Entry x, RectangleF at)
        {
            Dots d = new Dots(x.Play) { Font = Font }; d.Size = new Size((int)(64 * k), (int)(10 * 22 * k + 64 * k)); ToolStripControlHost host = new ToolStripControlHost(d) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = d.Size };
            ToolStripDropDown pop = new ToolStripDropDown { Padding = Padding.Empty, Margin = Padding.Empty, BackColor = Theme.Surface, DropShadowEnabled = true }; pop.Items.Add(host);
            d.Done += v => { x.Play = v; Library.Set(x.Key, "Playable", v == 0 ? null : v.ToString()); pop.Close(); Invalidate(); }; pop.Closed += (s, e) => BeginInvoke((Action)pop.Dispose);
            pop.Show(this, new Point((int)(at.X + at.Width / 2 - d.Width / 2), (int)at.Y), ToolStripDropDownDirection.AboveRight);
        }
        class Dots : Control
        {
            readonly int was; int over = -1; public event Action<int> Done;
            public Dots(int now) { was = now; SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true); Cursor = Cursors.Hand; }
            float K { get { return Theme.Scale(this); } }
            // 0 at the bottom (below the lowest point), 100 at the top
            int At(int y) { float k = K, top = 34 * k, step = 22 * k; int n = (int)((y - top) / step); return y < top ? 100 : n >= 10 ? 0 : (10 - n) * 10; }
            protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int v = At(e.Y); if (v != over) { over = v; Invalidate(); } }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = -1; Invalidate(); }
            protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); Done?.Invoke(At(e.Y)); }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; float k = K; g.Clear(Theme.Surface); using (Pen p = new Pen(Theme.Line)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1); int v = over >= 0 ? over : was;
                Theme.Text(g, v + " %", Font, new RectangleF(0, 4 * k, Width, 26 * k), Theme.Fg, Theme.Center); Color c = Grid.Rate(v);
                for (int n = 0; n < 10; n++) { float y = 34 * k + n * 22 * k + 4 * k, d = 14 * k; int val = (10 - n) * 10; RectangleF r = new RectangleF((Width - d) / 2, y, d, d); if (val <= v) Theme.Fill(g, r, c, d / 2); else Theme.Stroke(g, r, Theme.Dim, d / 2); }
                Theme.Text(g, "0", Font, new RectangleF(0, 34 * k + 10 * 22 * k, Width, 26 * k), over == 0 ? Theme.Fg : Theme.Dim, Theme.Center);
            }
        }
    }
}
