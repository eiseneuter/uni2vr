// In-game settings: a panel of its own in the room, opened by holding both stick clicks for 0.3 seconds. Every value works at once and is kept per game.
// Only what the pointer is on can be used, with the trigger or A. The list is pushed by pressing on a row name and moving, or with the bar at the side.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GUVR
{
    delegate void Act(); delegate string Txt();
    class Menu : Options
    {
        public const int W = 1200, H = 900; const float TabY = 62, TabH = 44, Top = 120, End = 728, RowH = 46, L = 18, R = W - 30, Half = (R - L - 10) / 2, Ctl = 270;   // Ctl: width of the part with the value
        const float HelpY = End + 8, FootY = End + 82, HintY = End + 130, BtnW = 176, BtnGap = 10;   // the footer: explanation, switches and numbers, how to use it
        enum Kind { Choice, Slider, Effect, Button, Pair, Note, Section, Stats, Tick, Steps, Step }
        class Item { public Kind kind; public string label, key, def, help; public string[] vals, names; public float min, max, step, mul; public string unit; public Act act; public Txt warn, defNow; public Cond show; public Item second; public bool full; public int col = -1; public float knob = -1; public Item[] steps; public bool check { get { return kind == Kind.Effect || kind == Kind.Tick || (kind == Kind.Choice && vals.Length == 2 && IsSwitch(vals[0], vals[1])); } } }
        class Tab { public string name; public readonly List<Item> items = new List<Item>(); public float scroll; }
        struct Cell { public Item i; public float x, y, w, h; }   // y: from the top of the list
        readonly List<Tab> tabs = new List<Tab>(); readonly Rig rig; readonly Controls ctl; Tab cur; readonly List<Item> tops = new List<Item>(), foots = new List<Item>();   // buttons in the title bar, switches in the footer
        public bool open; public Vector3 pos; public Quaternion rot = Quaternion.identity; public float width = 1.2f, height = .9f; public bool pointing;
        int tab; Vector2 px; Item drag, hot; bool dragBar; float dragX, dragW, barAt, total; string toast; float toastUntil, fps = 60, fpsShown = 60, fpsAt, oldTime = 1, quitAt; bool paused, held, resetAsked, quitAsked; readonly bool[] was = new bool[4]; readonly List<Cell> cells = new List<Cell>(); Item list, listRow, seen; int pick;

        public Menu(Rig r, Controls c)
        {
            rig = r; ctl = c;
            Build(); Row("WeaponInHand").warn = delegate { return Cfg.B("WeaponInHand", true) ? rig.HeldNote() : null; };
            for (int n = 0; n < Bind.PCount; n++) { int at = n; Row("Map" + Bind.Ids[n]).defNow = delegate { return Bind.PadDefault(at); }; }
            Row("Recalibrate").act = delegate { ctl.RemeasureAim(); ctl.RelearnWalk(); Body.Forget(); Toast("Recalibrating: walk a few steps with the left stick held forward. Aiming is measured after closing the menu."); };
            Row("Reset to Defaults").act = delegate { if (!resetAsked) { resetAsked = true; Toast("Sure? Press again."); return; } resetAsked = false; Cfg.Reset(Keys()); rig.ReadCfg(); Toast("Defaults restored"); };
            Item q = Row("Quit Game"); q.act = Quit; q.warn = delegate { return quitAt > 0 && Time.unscaledTime - quitAt > 4 ? "The game did not quit. Press again to force it." : null; };
            Row("Diagnosis").act = delegate { if (cur == diag) { SetTab(tab); return; } Cfg.ReadDiagnosis(); cur = diag; drag = null; list = null; seen = null; Layout(); };
            // a page of its own behind the button in the title bar, with the entries of the list in the Uni2VR window
            diag = new Tab(); cur = diag; Item w = New(Kind.Steps, Diagnosis.Question, null, "Click the chosen one again to clear it. Appears in the list of the Uni2VR window too."); w.full = true; w.steps = new Item[Diagnosis.Runs.Length];
            for (int n = 0; n < w.steps.Length; n++) { Item s = new Item(); s.kind = Kind.Step; s.label = Diagnosis.Runs[n]; s.key = (n + 1).ToString(); s.help = w.help; w.steps[n] = s; }
            foreach (string k in Diagnosis.Known) { string[] p = k.Split('|'); if (k[0] == '#') { col = k[1] - '1'; New(Kind.Section, p[1], null, null); } else New(Kind.Tick, p[1], p[0], "Tick what does not work in this game. Appears in the list of the Uni2VR window too.").names = new[] { "", "" }; }
            col = -1; cur = tabs[0];
        }
        readonly Tab diag;
        Item Row(string key) { foreach (Tab t in tabs) foreach (Item i in t.items) if (Is(i, key)) return i; foreach (Item i in tops) if (Is(i, key)) return i; foreach (Item i in foots) if (Is(i, key)) return i; return new Item(); }
        static bool Is(Item i, string key) { return i.key == key || (i.key == null && i.label == key); }
        protected override void Full() { cur.items[cur.items.Count - 1].full = true; }
        protected override void Effect(string label, string key, string help) { New(Kind.Effect, label, key, help).names = new[] { "Off", "Game" }; }
        protected override void Add(string n) { cur = new Tab(); cur.name = n; tabs.Add(cur); }
        Item New(Kind k, string label, string key, string help)
        {
            Item i = new Item(); i.kind = k; i.label = label; i.key = key; i.help = help; i.show = cond; i.col = col;
            if (foot) { if (k != Kind.Section) foots.Add(i); } else if (k == Kind.Button) tops.Add(i); else cur.items.Add(i); return i;
        }
        protected override void Note(string s) { New(Kind.Note, s, null, null).full = true; }
        protected override void Section(string s) { New(Kind.Section, s, null, null).full = true; }
        protected override void Stats() { New(Kind.Stats, "", null, null).full = true; }
        protected override void Pair(string label, string k1, string d1, string k2, string d2, string help, string[] o1, string[] o2) { Item i = Choose(label, k1, d1, help, o1); i.kind = Kind.Pair; i.second = Choose(label, k2, d2, help, o2); cur.items.RemoveAt(cur.items.Count - 1); }
        void Quit()
        {
            if (quitAt > 0 && Time.unscaledTime - quitAt > 4) { Native.guvr_log("the game did not quit by itself, ending it"); Native.guvr_terminate(); return; }
            if (!quitAsked) { quitAsked = true; Toast("Quit? Press again. Unsaved progress is lost."); return; }
            quitAsked = false; quitAt = Time.unscaledTime; Native.guvr_log("quit from the menu"); Close(); Application.Quit();
        }
        protected override void Choice(string label, string key, string def, string help, params string[] o) { Choose(label, key, def, help, o); }
        Item Choose(string label, string key, string def, string help, string[] o)
        {
            Item i = New(Kind.Choice, label, key, help); i.def = def; i.vals = new string[o.Length]; i.names = new string[o.Length];
            for (int n = 0; n < o.Length; n++) { string[] p = o[n].Split('|'); i.vals[n] = p[0]; i.names[n] = p[1]; } return i;
        }
        protected override void Slider(string label, string key, float def, float min, float max, float step, float mul, string unit, string help) { Item i = New(Kind.Slider, label, key, help); i.def = def.ToString(CultureInfo.InvariantCulture); i.min = min; i.max = max; i.step = step; i.mul = mul; i.unit = unit; }
        // a button that fills its place in the list
        protected override void Defaults(string label, string help, int set)
        {
            Item i = New(Kind.Note, label, null, help); i.kind = Kind.Button;
            i.act = delegate { if (!resetAsked) { resetAsked = true; Toast("Sure? Press again."); return; } resetAsked = false; Cfg.Reset(Bind.RowKeys(set)); Bind.Rest(set, Cfg.Set); rig.ReadCfg(); Toast("Defaults restored"); };
        }
        protected override void Button(string label, string help) { New(Kind.Button, label, null, help); }
        string[] Keys() { List<string> k = new List<string>(); foreach (string s in new[] { "KeepEffects", "MenuAt", "AimStickX", "AimStickY", "StickDead", "MenuPad", "NewPad" }) k.Add(s); List<Item> all = new List<Item>(foots); foreach (Tab t in tabs) all.AddRange(t.items); foreach (Item i in all) { if (i.kind == Kind.Choice || i.kind == Kind.Slider || i.kind == Kind.Pair) k.Add(i.key); if (i.second != null) k.Add(i.second.key); } return k.ToArray(); }
        void Toast(string s) { toast = s; toastUntil = Time.unscaledTime + 4 + s.Length / 25f; }   // long messages stay longer

        // ---- values ----
        // another value than Uni2VR comes with: its name gets a colour
        static bool Changed(Item i)
        {
            if (i == null || i.key == null || i.kind == Kind.Tick || i.kind == Kind.Steps) return false; if (i.kind == Kind.Slider) return Mathf.Abs(Num(i) - float.Parse(i.def, CultureInfo.InvariantCulture)) > i.step * .01f; if (i.kind == Kind.Effect) return Index(i) != 0; if (i.vals == null) return false;
            return Index(i) != Math.Max(0, Find(i.vals, i.defNow != null ? i.defNow() : i.def)) || Changed(i.second);
        }
        static float Num(Item i) { return Cfg.F(i.key, float.Parse(i.def, CultureInfo.InvariantCulture)); }
        static int Index(Item i)
        {
            if (i.kind == Kind.Tick) return Cfg.Issues.Contains(i.key) ? 1 : 0; if (i.kind == Kind.Effect) return Array.IndexOf(Cfg.List("KeepEffects"), i.key) >= 0 ? 1 : 0;
            string def = i.defNow != null ? i.defNow() : i.def, v = Cfg.S(i.key, def); if (v == "true") v = "1"; if (v == "false") v = "0"; int n = Find(i.vals, v); return n < 0 ? Math.Max(0, Find(i.vals, def)) : n;
        }
        static int Find(string[] l, string v) { for (int n = 0; n < l.Length; n++) if (string.Equals(l[n], v, StringComparison.OrdinalIgnoreCase)) return n; return -1; }
        // the small buttons beside a slider: one step each, held down they repeat. With a controller a slider alone is too delicate.
        const float Nudge = 30, ZeroX = 38 /* the button for 0, left of the slider */; Item nudge; float nudgeDir, nudgeAt;
        static float TrackX(float x) { return x + Nudge + 4; } static float TrackW { get { return Ctl - 96 - 2 * (Nudge + 4); } }
        void Nudged(Item i, float dir) { SetNum(i, Move(Num(i), dir < 0 ? -1 : 1, i.min, i.max, i.step)); }
        void SetNum(Item i, float v) { v = Mathf.Clamp(Mathf.Round(v / i.step) * i.step, i.min, i.max); if (Mathf.Abs(v - Num(i)) < i.step * .01f) return; Put(i.key, v.ToString("0.####", CultureInfo.InvariantCulture)); }
        void SetIndex(Item i, int n)
        {
            if (i.kind == Kind.Tick) { if (!Cfg.Issues.Remove(i.key)) Cfg.Issues.Add(i.key); Cfg.WriteDiagnosis(); return; }
            n = (n + i.names.Length) % i.names.Length; if (Bind.Mine(i.key)) { string other = Bind.Assign(i.key, i.vals[n], Put); if (other != null) Toast(Lang.F("“{0}” had this before and is empty now.", Lang.T(other))); return; } if (i.kind != Kind.Effect) { Put(i.key, i.vals[n]); if (i.key.StartsWith("Combo") && n > 0) Double(); return; }
            List<string> k = new List<string>(Cfg.List("KeepEffects")); k.Remove(i.key); if (n == 1) k.Add(i.key); Put("KeepEffects", string.Join(",", k.ToArray()));
        }
        // one combination, one option: the newest one wins
        void Double()
        {
            Item me = listRow; if (me == null || me.second == null) return; string a = Cfg.S(me.key, "none"), b = Cfg.S(me.second.key, "none");
            foreach (Item i in cur.items) if (i != me && i.kind == Kind.Pair && i.key.StartsWith("Combo")) { string c = Cfg.S(i.key, "none"), d = Cfg.S(i.second.key, "none"); if ((c == a && d == b) || (c == b && d == a)) { Put(i.key, "none"); Put(i.second.key, "none"); Toast(Lang.F("This combination belonged to “{0}”, it is now empty there.", Lang.T(i.label))); } }
        }
        void Put(string k, string v) { string off = Unset(k); if (off != null && Cfg.B(off, true)) Cfg.Set(off, "0"); Cfg.Set(k, v); if (!desk) rig.Setting(k); rig.Apply(); if (drag == null && nudge == null) rig.Hurry(); if (k == "PauseInMenu") Pause(v == "1"); }

        // ---- open, close ----
        public void Toggle() { if (open) Close(); else Open(); }
        // Ins: the same menu as a window on the monitor, for the mouse. In the headset it is open as well.
        bool desk, mouseRules; float deskMoved; Vector2 deskAt; readonly float[] deskV = new float[48]; public int frame; public void Desk()
        {
            if (open && desk) return; desk = true; Mouse.Desk = true; mouseRules = true; deskMoved = Time.unscaledTime; if (!open) Open(); Native.guvr_desk(1); Mouse.Free(); Native.guvr_log("menu on the monitor");
        }
        // Opened in the headset: the picture for the game's window carries the menu too. Where the core cannot make that picture (Direct3D 9, Unity 4) a window shows it, for the eyes only: the mouse goes through it.
        bool shown; float shownAt; public void OnMonitor(bool inPicture)
        {
            if (!open || desk || inPicture) { if (shown && !desk) Native.guvr_desk(0); shown = false; shownAt = Time.unscaledTime + .3f; return; }
            if (!shown && Time.unscaledTime > shownAt) { shown = true; Native.guvr_desk(2); }
        }
        void Open()
        {
            ctl.ResetTwoHand(); open = true; byPad = false; padWas = -1; list = null; drag = null; seen = null; resetAsked = quitAsked = byTrigger = grabbed = dragBar = false; Native.guvr_menu_open(); Layout(); toast = null; held = true; for (int i = 0; i < was.Length; i++) was[i] = true;
            Place(); Pause(Cfg.B("PauseInMenu", false)); Native.guvr_log("menu open");
        }
        public void Close() { if (!open) return; open = pointing = false; if (desk) { desk = mouseRules = false; Mouse.Desk = false; Native.guvr_desk(0); Mouse.Restore(); } list = null; Pause(false); Cfg.Flush(); ctl.Mute(); Native.guvr_log("menu closed"); }
        void Pause(bool on) { if (on && !paused && Time.timeScale != 0) { oldTime = Time.timeScale; Time.timeScale = 0; paused = true; } else if (!on && paused) { paused = false; if (Time.timeScale == 0) Time.timeScale = oldTime; } }
        // where the player put it last, seen from the head
        public void Place()
        {
            Vector3 at = new Vector3(0, -.22f, 1.3f); string[] s = Cfg.List("MenuAt"); float a, b, c; if (s.Length == 3 && float.TryParse(s[0], NumberStyles.Float, CultureInfo.InvariantCulture, out a) && float.TryParse(s[1], NumberStyles.Float, CultureInfo.InvariantCulture, out b) && float.TryParse(s[2], NumberStyles.Float, CultureInfo.InvariantCulture, out c)) at = new Vector3(a, b, c);
            pos = rig.Head() + Quaternion.Euler(0, rig.HeadYaw(), 0) * at; rot = Quaternion.LookRotation(pos - rig.Head());
        }
        // a grip (either one) while pointing at the menu, or the trigger on its title: it hangs on the pointing controller, the stick pulls it closer or pushes it away
        bool grabbed, gripWas, byTrigger; Vector3 hold; bool Grab(float[] v, float dt)
        {
            bool grip = v[40] > .6f || v[16] > .6f, g = byTrigger ? Pressed(v) : grip; if (g && !gripWas && pointing && !byTrigger) Take(); gripWas = grip; if (!grabbed) return false;
            if (!g || !ctl.CanPoint)
            {
                grabbed = byTrigger = false; Vector3 at = Quaternion.Inverse(Quaternion.Euler(0, rig.HeadYaw(), 0)) * (pos - rig.Head()); CultureInfo c = CultureInfo.InvariantCulture; Cfg.Set("MenuAt", at.x.ToString("F2", c) + "," + at.y.ToString("F2", c) + "," + at.z.ToString("F2", c)); return false;
            }
            hold *= 1 + (Mathf.Abs(v[42]) > .2f ? v[42] * dt : 0); hold = hold.normalized * Mathf.Clamp(hold.magnitude, .4f, 4); pos = ctl.aimPos + ctl.aimRot * hold; Vector3 d = pos - rig.Head(); if (d.magnitude > .2f) rot = Quaternion.LookRotation(d); return true;
        }
        void Take() { grabbed = true; hold = Quaternion.Inverse(ctl.aimRot) * (pos - ctl.aimPos); }
        bool Pressed(float[] v) { return v[39] > (held ? .35f : .55f) || v[44] > .5f; }   // trigger or A: both press what the pointer is on

        // ---- two options side by side, everything slides as one long sheet ----
        void Layout()
        {
            cells.Clear(); List<Item> vis = new List<Item>(); foreach (Item i in cur.items) if (i.show == null || i.show()) vis.Add(i);
            int n = vis.Count; int[] c = new int[n], h = new int[n], co = new int[n], ro = new int[n];
            for (int k = 0; k < n; k++) { Item i = vis[k]; c[k] = i.full ? 2 : i.col; h[k] = 1; }
            int rows = Arrange(c, h, co, ro);
            for (int k = 0; k < n; k++) { Cell q; q.i = vis[k]; q.x = co[k] == 1 ? L + Half + 10 : L; q.w = co[k] == 2 ? R - L : Half; q.y = ro[k] * RowH; q.h = h[k] * RowH; cells.Add(q); }
            total = rows * RowH; cur.scroll = Mathf.Clamp(cur.scroll, 0, Room);
        }
        float Room { get { return Mathf.Max(0, total - (End - Top)); } }
        const float StepW = 172; static float StepX(Cell c, int n) { return c.x + c.w - (c.i.steps.Length - n) * StepW; }   // the five buttons of the rating
        static float CtlX(Cell c) { if (c.i.kind == Kind.Steps) return StepX(c, 0); if (c.i.kind == Kind.Button) return c.x; return c.x + c.w - (c.i.kind == Kind.Pair ? PairW(c) : Ctl); }
        static float PairW(Cell c) { return c.i.full ? 2 * Ctl : c.w - 150; }   // two values side by side, in a column too
        // title bar: the buttons in the middle. Footer: the switches on the left.
        float TopX(int n) { return (W - tops.Count * BtnW - (tops.Count - 1) * BtnGap) / 2 + n * (BtnW + BtnGap); }
        const float FootW = 330, FootB = 230; static float FootX(int n) { return L + n * (FootW + 10); } float FootWidth(int n) { return foots[n].kind == Kind.Button ? FootB : FootW; }
        int TopAt() { if (!pointing || px.y < 9 || px.y > 51) return -1; for (int n = 0; n < tops.Count; n++) if (px.x >= TopX(n) && px.x < TopX(n) + BtnW) return n; return -1; }
        int FootAt() { if (!pointing || px.y < FootY || px.y > FootY + 40) return -1; for (int n = 0; n < foots.Count; n++) if (px.x >= FootX(n) && px.x < FootX(n) + FootWidth(n)) return n; return -1; }
        // the list that opens for choices with many values
        void OpenList(Item row, Item i) { listRow = row; list = i; pick = Index(i); }
        void Grid(out int cols, out int lines, out float h, out float x, out float y, out float w) { int n = list.names.Length; cols = n <= 12 ? 2 : n <= 36 ? 3 : 5; lines = (n + cols - 1) / cols; h = Mathf.Min(48, 560f / lines); x = 40; w = W - 80; y = Top + 60; }
        int ListAt() { int c, l; float h, x, y, w; Grid(out c, out l, out h, out x, out y, out w); if (px.x < x || px.x >= x + w || px.y < y || px.y >= y + l * h) return -1; int n = (int)((px.x - x) / (w / c)) * l + (int)((px.y - y) / h); return n < list.names.Length ? n : -1; }
        void Choose(int n) { Item i = list; list = null; SetIndex(i, n); listRow = null; Layout(); }
        void Use(Item row, Item i) { if (i.kind == Kind.Step) { int v = i.key[0] - '0'; Cfg.Runs = Cfg.Runs == v ? 0 : v; Cfg.WriteDiagnosis(); } else if (i.kind == Kind.Steps) { } else if (i.kind == Kind.Button) i.act(); else if (i.names.Length > 6) OpenList(row, i); else { listRow = row; SetIndex(i, Index(i) + 1); } }
        // a value button: the arrows at its ends step back and forth, the middle goes on (or opens the list)
        void Pick(Item row, Item i, float bx, float bw) { if (i.check) { Use(row, i); return; } if (px.x < bx + Nudge + 6) { listRow = row; SetIndex(i, Index(i) - 1); } else if (px.x > bx + bw - Nudge - 6) { listRow = row; SetIndex(i, Index(i) + 1); } else Use(row, i); }

        // ---- the real gamepad ----
        // The D-pad jumps from button to button in the order they are shown (left and right: the one before and after, up and down: the nearest in the row above or below), A presses it, held down on the button of a slider it repeats.
        struct Stop { public int area, n, part; public Item row, i; public float x, y, w, h; }   // area: 0 title bar, 1 tabs, 2 list, 3 footer; part: 1 and 2 the buttons of a slider; y in the list from its top
        readonly List<Stop> stops = new List<Stop>(); bool byPad; int stopArea = 1, stopN, stopPart; float padStep; Item stopItem; int padWas; float padNext; Vector2 padFrom;
        public void ByPad() { byPad = true; stopArea = 1; stopN = tab; stopItem = null; padWas = -1; padFrom = px; }
        void Stops()
        {
            stops.Clear(); Stop s = new Stop(); for (int n = 0; n < tops.Count; n++) { s.area = 0; s.n = n; s.row = s.i = tops[n]; s.x = TopX(n); s.y = 9; s.w = BtnW; s.h = 42; stops.Add(s); }
            float tw = (float)W / tabs.Count; for (int n = 0; n < tabs.Count; n++) { s.area = 1; s.n = n; s.row = s.i = null; s.x = n * tw + 3; s.y = TabY; s.w = tw - 6; s.h = TabH; stops.Add(s); }
            List<Cell> l = new List<Cell>(cells); l.Sort(delegate(Cell a, Cell b) { return a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x); }); int k = 0;
            foreach (Cell c in l) { if (c.i.kind == Kind.Steps) { for (int n = 0; n < c.i.steps.Length; n++) { s.area = 2; s.row = c.i; s.i = c.i.steps[n]; s.n = k++; s.x = StepX(c, n); s.y = c.y + 5; s.w = StepW - 6; s.h = RowH - 10; stops.Add(s); } continue; } if (c.i.kind == Kind.Slider) { s.area = 2; s.row = s.i = c.i; s.y = c.y + RowH / 2 - 14; s.h = 28; s.w = Nudge; if (HasZero(c.i.key)) { s.part = 3; s.n = k++; s.x = CtlX(c) - ZeroX; stops.Add(s); } for (s.part = 1; s.part < 3; s.part++) { s.n = k++; s.x = CtlX(c) + (s.part == 1 ? 0 : Ctl - 96 - Nudge); stops.Add(s); } s.part = 0; continue; } if (c.i.kind != Kind.Tick && c.i.kind != Kind.Choice && c.i.kind != Kind.Effect && c.i.kind != Kind.Pair && c.i.kind != Kind.Button) continue; s.area = 2; s.row = s.i = c.i; s.n = k++; s.y = c.y + 5; s.h = RowH - 10; float x = CtlX(c); if (c.i.kind == Kind.Pair) { float bw = (PairW(c) - 24) / 2; s.x = x; s.w = bw; stops.Add(s); s.i = c.i.second; s.n = k++; s.x = x + bw + 24; stops.Add(s); } else { if (c.i.kind == Kind.Button) { s.x = c.x; s.w = c.w; } else if (c.i.check) { s.x = c.x + c.w - 72; s.w = 58; s.y = c.y + 8; s.h = 30; } else { s.x = x; s.w = Ctl - 6; } stops.Add(s); } }
            for (int n = 0; n < foots.Count; n++) { s.area = 3; s.n = n; s.row = s.i = foots[n]; s.x = FootX(n); s.y = FootY; s.w = FootWidth(n); s.h = 40; stops.Add(s); }
        }
        // the place in the list; an option that has moved or gone since is found again by itself or by its number
        int At() { int near = -1; for (int k = 0; k < stops.Count; k++) { if (stops[k].area != stopArea) continue; if (stopItem != null && stops[k].i == stopItem) { if (stops[k].part == stopPart || stopPart == 0) return k; near = k; continue; } if (stopItem == null && stops[k].n == stopN) return k; if (near < 0 || stops[k].n <= stopN) near = k; } return near < 0 ? 0 : near; }
        void Go(int k) { Stop s = stops[k]; stopArea = s.area; stopN = s.n; stopItem = s.i; stopPart = s.part; resetAsked = quitAsked = false; if (s.area == 2) { float top = s.y - 5, end = End - Top; if (top - RowH < cur.scroll) cur.scroll = Mathf.Max(0, top - RowH); else if (top + 2 * RowH > cur.scroll + end) cur.scroll = Mathf.Min(Room, top + 2 * RowH - end); } }
        // the next row up or down, there the one that is nearest sideways
        int Beside(int at, int dir)
        {
            Stop s = stops[at]; int best = -1; float bestY = 1e9f, bestX = 1e9f; for (int k = 0; k < stops.Count; k++) { Stop q = stops[k]; if (k == at || (dir > 0 ? k < at : k > at)) continue; float dy = Mathf.Abs(q.area - s.area) * 10000 + (q.area == s.area ? (q.y - s.y) * dir : q.area == 2 ? (dir > 0 ? q.y : total - q.y) : 0); if (dy < 12 && q.area == s.area) continue; float dx = Mathf.Abs(q.x + q.w / 2 - s.x - s.w / 2); if (dy < bestY - 12 || (dy < bestY + 12 && dx < bestX)) { best = k; bestY = Mathf.Min(dy, dy < bestY - 12 ? dy : bestY); bestX = dx; } } return best;
        }
        // true: the gamepad moves through the menu, the pointer rests
        bool PadNav(float[] v, float dt)
        {
            float[] p = ctl.pad; if (!ctl.padThere) { byPad = false; return false; } int b = (int)p[0]; float now = Time.unscaledTime; int edge = padWas < 0 ? 0 : b & ~padWas; padWas = b; const int dirs = 15;
            if (!byPad) { if ((b & (dirs | 0x1000)) == 0 || edge == 0) return false; ByPad(); padWas = b; Stops(); if (hot != null) { stopItem = hot; stopPart = 0; foreach (Stop q in stops) if (q.i == hot) stopArea = q.area; } if ((edge & 0x1000) == 0) return true; }
            else if (Pressed(v) || (mouseRules && desk && deskV[2] > 0) || (ctl.CanPoint && pointing && (px - padFrom).magnitude > 260)) { byPad = false; return false; }
            int go = edge & dirs; if (go != 0) padNext = now + .4f; else if ((b & dirs) != 0 && now > padNext) { go = b & dirs; padNext = now + .11f; }
            if (list != null)
            {
                int c, l; float h, x, y, w; Grid(out c, out l, out h, out x, out y, out w); if (pick < 0) pick = Index(list); int to = pick + ((go & 1) != 0 ? -1 : 0) + ((go & 2) != 0 ? 1 : 0) + ((go & 4) != 0 ? -l : 0) + ((go & 8) != 0 ? l : 0); if (to >= 0 && to < list.names.Length) pick = to; if ((edge & 0x2000) != 0) list = null; else if ((edge & 0x1000) != 0) Choose(pick); return true;
            }
            Stops(); int at = At(); if ((edge & 0x100) != 0) { SetTab(tab - 1); stopArea = 1; stopN = tab; stopItem = null; return true; } if ((edge & 0x200) != 0) { SetTab(tab + 1); stopArea = 1; stopN = tab; stopItem = null; return true; }
            if (go != 0) { int to = (go & 4) != 0 ? at - 1 : (go & 8) != 0 ? at + 1 : Beside(at, (go & 2) != 0 ? 1 : -1); if (to >= 0 && to < stops.Count) Go(to); at = At(); } else if (Mathf.Abs(p[6]) > .3f) cur.scroll = Mathf.Clamp(cur.scroll - p[6] * 900 * dt, 0, Room);
            Stop s = stops[at]; hot = s.row; if (hot != null && hot != seen) { seen = hot; resetAsked = quitAsked = false; }
            if ((edge & 0x2000) != 0) { nudge = null; Close(); return true; }
            if (s.part == 3) { stopPart = 3; nudge = null; if ((edge & 0x1000) != 0) SetNum(s.i, 0); return true; }
            if (s.part != 0) { stopPart = s.part; bool press = (edge & 0x1000) != 0; if ((b & 0x1000) == 0 || (nudge != s.i && !press)) nudge = null; else if (press || now > padStep) { padStep = now + (press ? .45f : .08f); nudge = s.i; Nudged(s.i, s.part == 1 ? -1 : 1); } return true; }
            nudge = null; if ((edge & 0x1000) == 0) return true;
            if (s.area == 1) { SetTab(s.n); stopN = s.n; } else if (s.i.kind == Kind.Button) s.i.act(); else Use(s.row, s.i); return true;
        }
        // the bright frame around the button the gamepad is on; drawn before the button itself
        void Frame(int area, int n, Item i, float x, float y, float w, float h, float round) { if (!byPad || list != null || area != stopArea || (stopItem != null ? i != stopItem : n != stopN)) return; Box(x - 4, y - 4, w + 8, h + 8, 0xFFFFE27A, round + 4); }

        // ---- controllers ----
        bool Edge(int n, bool now) { bool e = now && !was[n]; was[n] = now; return e; }
        public void Update(float[] v, float dt)
        {
            if (dt > 0) fps = Mathf.Lerp(fps, 1 / dt, .03f); if (Time.unscaledTime > fpsAt) { fpsAt = Time.unscaledTime + .5f; fpsShown = fps; }
            frame = Time.frameCount; Layout(); if (PadNav(v, Mathf.Min(dt, .05f))) { pointing = false; held = true; if (open) { Layout(); Draw(); } return; } if (desk)
            {
                int on = Native.guvr_desk_mouse(deskV); if (on < 0) { Close(); return; } Vector2 at = new Vector2(deskV[0], deskV[1]); bool used = on > 0 && ((at - deskAt).sqrMagnitude > 1 || deskV[2] > 0 || deskV[3] != 0); deskAt = at; float wheel = deskV[3]; bool press = deskV[2] > 0;
                if (used) { mouseRules = true; deskMoved = Time.unscaledTime; } else if (mouseRules && Time.unscaledTime - deskMoved > .5f && (Pressed(v) || Mathf.Abs(v[42]) > .3f)) mouseRules = false;
                if (mouseRules) { Array.Clear(deskV, 0, deskV.Length); deskV[39] = press ? 1 : 0; pointing = on > 0; px = at; Layout(); if (wheel != 0 && list == null) cur.scroll = Mathf.Clamp(cur.scroll - wheel * 110, 0, Room); Use(deskV, Mathf.Min(dt, .05f)); if (open) { Layout(); Draw(); } return; }
            }
            Vector2 uv = Vector2.zero; pointing = ctl.CanPoint && Rig.PointAt(pos, rot, width, height, ctl.aimPos, ctl.aimRot, out uv);
            if (pointing) { Vector2 n = new Vector2(uv.x * W, uv.y * H); px = (n - px).magnitude > 40 ? n : Vector2.Lerp(px, n, .4f); }
            if (Grab(v, dt)) { held = Pressed(v); Draw(); return; } Layout(); Use(v, Mathf.Min(dt, .05f)); if (open) { Layout(); Draw(); }
        }
        // pressed on the name of a row: moved up or down it pushes the list like a touch screen, let go in place it works like a press on the value
        Item press; float pressY, pressScroll; bool pushing;
        public void CancelHandPress()
        {
            grabbed = byTrigger = false;
            if (byPad || (desk && mouseRules)) return;
            held = dragBar = pushing = false;
            press = drag = nudge = null;
        }
        void Use(float[] v, float dt)
        {
            bool before = held, down = Pressed(v), click = down && !before, up = !down && before; held = down; if (!down) { drag = null; dragBar = false; nudge = null; } else if (nudge != null && Time.unscaledTime > nudgeAt) { Nudged(nudge, nudgeDir); nudgeAt = Time.unscaledTime + .08f; } bool back = Edge(1, v[45] > .5f); hot = null;
            float stick = Mathf.Abs(v[42]) > .3f ? v[42] : Mathf.Abs(v[18]) > .3f ? v[18] : 0; if (stick != 0 && list == null && !pushing && drag == null) cur.scroll = Mathf.Clamp(cur.scroll - stick * 900 * dt, 0, Room);   // both sticks push the list
            if (list != null) { pick = pointing ? ListAt() : -1; if (back) list = null; else if (click && pointing) { if (pick >= 0) Choose(pick); else list = null; } return; }
            if (dragBar) cur.scroll = Mathf.Clamp((px.y - barAt - Top) / (End - Top) * total, 0, Room); if (drag != null) SetNum(drag, ValueAt((px.x - dragX) / dragW, drag.min, drag.max, drag.step));
            if (press != null || pushing) { if (down) { if (Mathf.Abs(px.y - pressY) > 12) pushing = true; if (pushing) cur.scroll = Mathf.Clamp(pressScroll - (px.y - pressY), 0, Room); } else { if (!pushing && up && press != null && press.kind != Kind.Section && press.kind != Kind.Note && press.kind != Kind.Stats) { if (press.kind != Kind.Pair && press.kind != Kind.Slider) Use(press, press); } press = null; pushing = false; } }
            Cell c = new Cell(); if (pointing && px.y >= Top && px.y < End && drag == null && !dragBar && !pushing) foreach (Cell q in cells) { float y = Top + q.y - cur.scroll; if (px.y >= y && px.y < y + q.h && px.x >= q.x && px.x < q.x + q.w) { c = q; if (q.i.kind != Kind.Note && q.i.kind != Kind.Section && q.i.kind != Kind.Stats) hot = q.i; } }
            int top = TopAt(), ft = FootAt(); if (top >= 0) hot = tops[top]; if (ft >= 0) hot = foots[ft];
            if (drag != null) hot = drag; if (hot != null && hot != seen) { seen = hot; resetAsked = quitAsked = false; }
            if (click && pointing)
            {
                if (px.y < TabY - 4) { if (px.x > W - 80) { Close(); return; } if (top >= 0) { tops[top].act(); return; } if (mouseRules) return; byTrigger = true; Take(); return; }
                if (px.y < Top - 6) SetTab((int)(px.x * tabs.Count / W));
                else if (px.y >= End) { if (ft >= 0) { if (foots[ft].kind == Kind.Button) foots[ft].act(); else SetIndex(foots[ft], Index(foots[ft]) + 1); } }
                else if (px.x > R + 2 && Room > 0) { float h = (End - Top) * (End - Top) / total, y = Top + cur.scroll / total * (End - Top); barAt = px.y >= y && px.y <= y + h ? px.y - y : h / 2; dragBar = true; }
                else if (c.i != null && c.i.kind == Kind.Slider && HasZero(c.i.key) && px.x >= CtlX(c) - ZeroX - 4 && px.x < CtlX(c) - 4) SetNum(c.i, 0);
                else if (c.i == null || c.i.kind == Kind.Note || c.i.kind == Kind.Section || c.i.kind == Kind.Stats || px.x < CtlX(c) - 14) { press = c.i; pressY = px.y; pressScroll = cur.scroll; pushing = false; }
                else
                {
                    float x = CtlX(c);
                    if (c.i.kind == Kind.Slider) { float w = Ctl - 96; if (px.x < x + Nudge) { nudge = c.i; nudgeDir = -1; nudgeAt = Time.unscaledTime + .45f; Nudged(c.i, -1); } else if (px.x >= x + w - Nudge && px.x < x + w + 4) { nudge = c.i; nudgeDir = 1; nudgeAt = Time.unscaledTime + .45f; Nudged(c.i, 1); } else if (px.x < x + w) { drag = c.i; dragX = TrackX(x); dragW = TrackW; SetNum(drag, ValueAt((px.x - dragX) / dragW, drag.min, drag.max, drag.step)); } }
                    else if (c.i.kind == Kind.Steps) { int n = Mathf.Clamp((int)((px.x - x) / StepW), 0, c.i.steps.Length - 1); Use(c.i, c.i.steps[n]); }
                    else if (c.i.kind == Kind.Pair) { float bw = (PairW(c) - 24) / 2; if (px.x < x + bw + 12) Pick(c.i, c.i, x, bw); else Pick(c.i, c.i.second, x + bw + 24, bw); }
                    else if (c.i.check || c.i.kind == Kind.Button) Use(c.i, c.i); else Pick(c.i, c.i, x, Ctl - 6);
                    if (!open) return;
                }
            }
            if (back) Close();
        }
        void SetTab(int t) { tab = (t + tabs.Count) % tabs.Count; cur = tabs[tab]; drag = null; list = null; seen = null; resetAsked = quitAsked = false; Layout(); }

        // ---- picture: only a list of boxes and texts, the core paints it ----
        const uint Bg = 0xD813161C, Solid = 0xFF171B23, Line = 0xFF292E3B, Fg = 0xFFEDF0F5, Dim = 0xFF9EA8BA, Acc = 0xFF9268FF, Hov = 0xFF3D475C, White = 0xFFFFFFFF, Other = 0xFFF2C97A;
        static void Box(float x, float y, float w, float h, uint c, float round) { Native.guvr_menu_box(x, y, w, h, round, c); }
        static void Text(float x, float y, float w, float h, string s, int size, uint c, int align) { Native.guvr_menu_text(x, y, w, h, s, size, c, align, 0); }
        bool In(float x, float w) { return pointing && px.x >= x && px.x < x + w; }
        // one button with the value on it, small arrows at its ends: there is more than one value to choose from
        void Value(float x, float y, float w, Item i, bool on)
        {
            Box(x, y + 5, w, RowH - 10, on ? Acc : Line, 7); bool lo = on && In(x, Nudge + 6), hi = on && In(x + w - Nudge - 6, Nudge + 6);
            Text(x + 2, y - 2, Nudge, RowH, "‹", 26, lo ? White : on ? 0xFFD6E6FF : Dim, 1); Text(x + w - Nudge - 2, y - 2, Nudge, RowH, "›", 26, hi ? White : on ? 0xFFD6E6FF : Dim, 1);
            string t = Lang.T(i.names[Index(i)]); float room = (w - 2 * Nudge) / Mathf.Max(1, t.Length); /* long values get a smaller font, they stay on one line */
            Text(x + Nudge, y, w - 2 * Nudge, RowH, t, room >= 11 ? 20 : room >= 9.5f ? 17 : 15, on ? White : Fg, 1);
        }
        // a switch: the knob slides over when the value changes
        static void Switch(float x, float y, Item i, bool yes, bool on)
        {
            float step = Mathf.Min(Time.unscaledDeltaTime, .05f) * 8; i.knob = i.knob < 0 ? (yes ? 1 : 0) : Mathf.Clamp01(i.knob + (yes ? step : -step));
            Box(x, y, 58, 30, yes ? Acc : on ? 0xFF6A768A : 0xFF4A5568, 15); Box(x + 4 + i.knob * 28, y + 4, 22, 22, yes ? White : 0xFFD0D6E0, 11);
        }
        void Draw()
        {
            Native.guvr_menu_begin(); Box(0, 0, W, H, Bg, 18); Native.guvr_menu_text(28, 0, 150, 58, "Uni2VR", 28, Fg, 0, 1); Text(140, 6, 130, 58, Named, 15, Dim, 0);
            bool free = list == null; int top = free ? TopAt() : -1;
            for (int n = 0; n < tops.Count; n++)
            {
                Item b = tops[n]; float x = TopX(n); bool on = n == top; Frame(0, n, b, x, 9, BtnW, 42, 7); Box(x, 9, BtnW, 42, on ? (b.label == "Quit Game" ? 0xFFBF3838 : Acc) : b.label == "Diagnosis" && cur == diag ? Acc : Line, 7);
                if (b.label == "Recalibrate") { Text(x, 6, BtnW, 30, Lang.T(b.label), 19, on ? White : Fg, 1); Text(x, 30, BtnW, 20, Lang.T("Character, Movement, Aim"), 13, on ? White : Dim, 1); }
                else Text(x, 9, BtnW, 42, Lang.T(b.label), 19, on ? White : Fg, 1);
            }
            Box(W - 66, 9, 48, 42, pointing && px.y < TabY - 4 && px.x > W - 80 ? 0xFFBF3838 : Line, 7); Text(W - 66, 5, 48, 46, "×", 32, Fg, 1);
            float tw = (float)W / tabs.Count; for (int n = 0; n < tabs.Count; n++) { bool hov = pointing && free && px.y >= TabY - 4 && px.y < Top - 6 && (int)(px.x / tw) == n; Frame(1, n, null, n * tw + 3, TabY, tw - 6, TabH, 7); Box(n * tw + 3, TabY, tw - 6, TabH, n == tab && cur != diag ? Acc : hov ? Hov : Line, 7); Text(n * tw, TabY, tw, TabH, Lang.T(tabs[n].name), 22, n == tab && cur != diag ? White : Fg, 1); }
            if (free)
            {
                Native.guvr_menu_clip(0, Top, W, End - Top); foreach (Cell c in cells)
                {
                    Item i = c.i; float y = Top + c.y - cur.scroll, x = CtlX(c); if (y + RowH < Top || y > End) continue; bool on = i == hot;
                    if (i.kind == Kind.Note) { Text(c.x + 14, y, c.w - 20, RowH, Lang.T(i.label), 19, 0xFFC4B0FF, 0); continue; }
                    if (i.kind == Kind.Stats) { Text(c.x + 14, y, c.w - 20, RowH, Lang.F("{0} per eye", rig.EyeInfo()) + "     " + Mathf.RoundToInt(fpsShown) + " FPS", 19, Dim, 0); continue; }
                    if (i.kind == Kind.Section) { Native.guvr_menu_text(c.x + 6, y + 4, c.w - 12, RowH - 6, Lang.T(i.label), 21, 0xFFFF8866, 0, 1); Box(c.x + 4, y + RowH - 5, c.w - 8, 2, 0xFF4A3A55, 0); continue; }
                    if (i.kind == Kind.Button) { Frame(2, 0, i, c.x, y + 4, c.w, RowH - 8, 7); Box(c.x, y + 4, c.w, RowH - 8, on ? 0xFFAB8AFF : Acc, 7); Text(c.x, y, c.w, RowH, Lang.T(i.label), 20, White, 1); continue; }
                    Box(c.x, y + 2, c.w, c.h - 4, on ? 0xF0263550 : 0xC01E222C, 7); Text(c.x + 14, y, c.w - 20, RowH, Lang.T(i.label), 20, Changed(i) ? Other : Fg, 0);
                    if (i.kind == Kind.Steps) { for (int n = 0; n < i.steps.Length; n++) { float sx = StepX(c, n); bool me = Cfg.Runs == n + 1, over = on && In(sx, StepW - 6); Frame(2, 0, i.steps[n], sx, y + 5, StepW - 6, RowH - 10, 7); Box(sx, y + 5, StepW - 6, RowH - 10, me ? Diagnosis.Colors[n] : over ? Hov : Line, 7); Text(sx, y, StepW - 6, RowH, Lang.T(i.steps[n].label), 19, me ? White : Fg, 1); } continue; }
                    if (i.kind == Kind.Pair) { float fw = (PairW(c) - 24) / 2; Frame(2, 0, i, x, y + 5, fw, RowH - 10, 7); Frame(2, 0, i.second, x + fw + 24, y + 5, fw, RowH - 10, 7); } else if (i.check) Frame(2, 0, i, c.x + c.w - 72, y + 8, 58, 30, 15); else if (i.kind == Kind.Choice) Frame(2, 0, i, x, y + 5, Ctl - 6, RowH - 10, 7);
                    if (i.kind == Kind.Slider) { int sp = Mathf.Max(1, stopPart); if (stopItem == i) Frame(2, 0, i, x + (sp == 1 ? 0 : sp == 3 ? -ZeroX : Ctl - 96 - Nudge), y + RowH / 2 - 14, Nudge, 28, 6); float val = Num(i), w = Ctl - 96, tx = TrackX(x), trw = TrackW, bx = tx + At(val, i.min, i.max, i.step) * trw; bool zero = HasZero(i.key), lo = on && (zero ? In(x - 4, Nudge + 4) : In(x - 14, Nudge + 14)), hi = on && In(x + w - Nudge, Nudge + 4); if (zero) { Box(x - ZeroX, y + RowH / 2 - 14, Nudge, 28, on && In(x - ZeroX - 4, ZeroX) ? Acc : Line, 6); Text(x - ZeroX, y, Nudge, RowH, "0", 20, val == 0 ? Dim : Fg, 1); } Box(x, y + RowH / 2 - 14, Nudge, 28, lo ? Acc : Line, 6); Text(x, y - 2, Nudge, RowH, "‹", 26, Fg, 1); Box(x + w - Nudge, y + RowH / 2 - 14, Nudge, 28, hi ? Acc : Line, 6); Text(x + w - Nudge, y - 2, Nudge, RowH, "›", 26, Fg, 1); Box(tx, y + RowH / 2 - 3, trw, 6, 0xFF424D5E, 3); if (bx > tx + 6) Box(tx, y + RowH / 2 - 3, bx - tx, 6, Acc, 3); Box(bx - 7, y + RowH / 2 - 13, 14, 26, White, 5); Text(x + w + 2, y, 84, RowH, Says(val, i.mul, i.unit), 20, Fg, 2); }
                    else if (i.kind == Kind.Pair) { float bw = (PairW(c) - 24) / 2; Value(x, y, bw, i, on && In(x - 10, bw + 22)); Text(x + bw, y, 24, RowH, "+", 22, Fg, 1); Value(x + bw + 24, y, bw, i.second, on && In(x + bw + 12, bw + 12)); }
                    else if (i.check) { bool yes = Index(i) == 1; Text(x, y, Ctl - 84, RowH, Lang.T(i.names[yes ? 1 : 0]), 20, yes ? Fg : Dim, 2); Switch(c.x + c.w - 72, y + 8, i, yes, on); }
                    else Value(x, y, Ctl - 6, i, on);
                }
                Native.guvr_menu_clip(0, 0, 0, 0); if (Room > 0) { float all = End - Top; Box(W - 20, Top, 10, all, Line, 5); Box(W - 20, Top + cur.scroll / total * all, 10, all * all / total, dragBar || In(R + 2, 40) ? White : Acc, 5); }
            }
            else
            {
                int c, l; float h, x, y, w; Grid(out c, out l, out h, out x, out y, out w); int now = Index(list); Box(x - 12, Top + 2, w + 24, l * h + 70, Acc, 10); Box(x - 10, Top + 4, w + 20, l * h + 66, Solid, 8); Text(x + 10, Top + 6, w - 20, 50, Lang.T(listRow.label) + (listRow.second == null ? "" : list == listRow ? "  " + Lang.T("(left)") : "  " + Lang.T("(right)")), 23, White, 0);
                for (int n = 0; n < list.names.Length; n++) { float bx = x + n / l * (w / c), by = y + n % l * h; if (n == pick || n == now) Box(bx + 2, by + 1, w / c - 4, h - 2, n == pick ? Acc : Hov, 6); Text(bx + 14, by, w / c - 20, h, Lang.T(list.names[n]), (int)Mathf.Min(22, h * .74f), n == pick ? White : Fg, 0); }
            }
            // footer: what the option under the pointer does, the two switches for the game, numbers, how to use the menu
            Item s = list != null ? listRow : hot != null ? hot : seen; string warn = toast != null && Time.unscaledTime < toastUntil ? toast : s == null || s.warn == null ? null : s.warn(); Box(L, End + 4, R - L, 2, Line, 0); Text(L + 12, HelpY, R - L - 24, 72, Lang.T(warn != null ? warn : s != null ? s.help : ""), 17, warn != null ? 0xFFFFCC66 : Fg, 0);
            int ft = free ? FootAt() : -1; for (int n = 0; n < foots.Count; n++)
            {
                Item i = foots[n]; float x = FootX(n); bool on = n == ft; Frame(3, n, i, x, FootY, i.kind == Kind.Button ? FootB : FootW, 40, 7); if (i.kind == Kind.Button) { Box(x, FootY, FootB, 40, on ? Acc : Line, 7); Text(x, FootY, FootB, 40, Lang.T(i.label), 18, on ? White : Fg, 1); continue; }
                bool yes = Index(i) == 1; Box(x, FootY, FootW, 40, on ? 0xF0263550 : 0xC01E222C, 7); Text(x + 12, FootY, FootW - 90, 40, Lang.T(i.label), 18, Changed(i) ? Other : Fg, 0); Switch(x + FootW - 68, FootY + 5, i, yes, on);
            }
            Text(L + 12, HintY, R - L - 24, 30, Lang.T(byPad ? "D-Pad: move     A: select     B: close     LB / RB: tabs     Right stick: scroll     L3 + R3 (0.3 s): open / close" : mouseRules ? "Mouse button: select     Wheel: scroll     Del / right mouse button: close     Drag title bar: move" : "Trigger / A: select     Sticks: scroll     B: close     RGrip / LGrip: move     LStick + RStick (0.3 s) / Ins, Del: open / close"), 17, Dim, 0);
            Native.guvr_menu_end(); Native.guvr_menu_dot(pointing ? px.x : -1, px.y, pointing && Rig.I != null ? Rig.I.MenuDot * 900 : 8);
        }
    }
}
