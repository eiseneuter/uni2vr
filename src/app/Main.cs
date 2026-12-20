using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Uni2VR - Unity Games in VR")]
[assembly: System.Reflection.AssemblyVersion(GUVR.Options.Version + ".0.0")]

namespace GUVR.App
{
    static class Program
    {
        [STAThread] static int Main(string[] a)
        {
            bool first; using (Mutex m = new Mutex(true, "GUVR_App", out first))
            {
                if (!first && !(a.Length > 1 && a[0] == "--start") && !(a.Length > 0 && a[0] == "--list")) { if (a.Length == 0) MessageBox.Show(Lang.T("Uni2VR is already running."), "Uni2VR"); return 1; }
                Engine.Init(); if (a.Length > 1 && a[0] == "--start") return Test(a);
                if (a.Length > 0 && a[0] == "--list") { File.WriteAllLines(Path.Combine(Engine.Root, "logs", "games.txt"), Game.Scan(new string[0]).Select(g => (g.Vr ? "VR  " : "FLAT") + "\t" + g.AppId + "\t" + g.Unity + "\t" + (g.X64 ? "x64" : "x86") + "\t" + g.State + "\t" + g.Name)); return 0; }
                if (a.Length > 0 && a[0] == "--sim") Engine.Simulate = 1; Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); Application.ThreadException += (s, e) => Fault(e.Exception); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); do { MainForm.Again = false; Lang.Use(Ini.Global.Get("Language") ?? "en"); Theme.Use(Ini.Global.Get("Theme") == "light"); Application.Run(new MainForm()); } while (MainForm.Again); return 0;
            }
        }
        // GUVR.exe --start <exe> [simulate] [seconds] [extra game arguments]: without window, for tests
        // An error in the window must not stop it: it goes to logs\app.log, the next poll simply tries again.
        public static void Fault(Exception e) { try { File.AppendAllText(Path.Combine(Engine.Root, "logs", "app.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + e + "\r\n\r\n"); } catch (Exception) { } }
        static int Test(string[] a)
        {
            Game g = Game.FromExe(a[1]); if (g == null || !g.Ok) return 2; int sim = a.Length > 2 ? int.Parse(a[2]) : 0, sec = a.Length > 3 ? int.Parse(a[3]) : 60;
            int pid; string err = null; Process[] on = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(a[1])); if (on.Length > 0) pid = on[0].Id; else err = Engine.Launch(g, (Engine.Args(g) + " " + (a.Length > 4 ? a[4] : "")).Trim(), out pid, sim); if (pid == 0) return 4; Process p = Process.GetProcessById(pid); if (!Engine.Early.Contains(pid)) { Thread.Sleep(1500); err = Engine.Inject(g, pid, sim); } File.WriteAllText(Path.Combine(Engine.Root, "logs", "host_test.txt"), err ?? "ok"); if (err != null) return 3; p.WaitForExit(sec * 1000); return 0;
        }
    }

    // No game list: GUVR waits for a Unity game, however it was started, and takes it over. What is kept per game is a profile.
    class MainForm : Form
    {
        static Color Bg { get { return Theme.Bg; } } static Color Fg { get { return Theme.Fg; } } static Color Dim { get { return Theme.Dim; } } static Color Accent { get { return Theme.Accent; } } static Color Good { get { return Theme.Good; } } static Color Warn { get { return Theme.Warn; } }
        readonly Grid list = new Grid(); readonly Switch auto = new Switch(); readonly Btn vr = new Btn(), act = new Btn(), quit = new Btn(), log = new Btn(), imp = new Btn(), exp = new Btn(), del = new Btn(), txt = new Btn(), dir = new Btn(), help = new Btn(), mode = new Btn(), rec = new Btn();
        readonly Label head = new Label(), info = new Label(); readonly Card card = new Card(); readonly TableLayoutPanel below = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, Margin = new Padding(0) }; readonly Profile profile;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(); bool loading, busy; string listed = "";
        Game now; string error; readonly HashSet<int> tried = new HashSet<int>(); Action next;
        // developer: spoken notes per game profile, from the button until the game has ended
        readonly Voice voice = new Voice(); string recKey; int recPid; DateTime lostAt = DateTime.MinValue;

        // buttons of one row: all the same width, the same gaps
        static TableLayoutPanel Even(TableLayoutPanel t, params Control[] cs)
        {
            t.SuspendLayout(); t.Controls.Clear(); t.ColumnStyles.Clear(); t.RowStyles.Clear(); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); t.ColumnCount = cs.Length;
            for (int n = 0; n < cs.Length; n++) { t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cs.Length)); cs[n].Margin = new Padding(n == 0 ? 0 : 4, 0, n == cs.Length - 1 ? 0 : 4, 0); cs[n].Dock = DockStyle.Fill; t.Controls.Add(cs[n], n, 0); }
            t.ResumeLayout(); return t;
        }
        public MainForm()
        {
            Text = "Uni2VR v" + Options.Version + " - Unity Games in VR"; Font = new Font(Lang.Font, 9.25f); BackColor = Bg; ForeColor = Fg; AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(1380, 820); MinimumSize = new Size(1180, 640); StartPosition = FormStartPosition.CenterScreen; HandleCreated += (s, e) => Theme.Frame(this);
            TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(14) }; t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 560)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); Controls.Add(t);
            TableLayoutPanel left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Margin = new Padding(0, 0, 18, 0) }; left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (RowStyle r in new[] { new RowStyle(SizeType.Absolute, 120), new RowStyle(SizeType.Absolute, 42), new RowStyle(SizeType.Absolute, 34), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 48), new RowStyle(SizeType.Absolute, 34) }) left.RowStyles.Add(r); t.Controls.Add(left, 0, 0);
            // what is going on: tinted green, amber when something needs attention
            card.Dock = DockStyle.Fill; card.Padding = new Padding(16, 10, 16, 10); card.Margin = new Padding(0, 0, 0, 8); left.Controls.Add(card, 0, 0);
            TableLayoutPanel ct = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent, Margin = new Padding(0) }; ct.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); ct.RowStyles.Add(new RowStyle(SizeType.AutoSize)); ct.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); ct.RowStyles.Add(new RowStyle(SizeType.AutoSize)); card.Controls.Add(ct);
            head.AutoSize = true; head.Font = new Font(Lang.Font, 13); head.BackColor = Color.Transparent; head.Margin = new Padding(0, 0, 0, 6); ct.Controls.Add(head, 0, 0); info.Dock = DockStyle.Fill; info.BackColor = Color.Transparent; info.ForeColor = Theme.Mix(Fg, Dim, .35f); info.Margin = new Padding(0); ct.Controls.Add(info, 0, 1);
            act.Primary = true; act.Dock = DockStyle.None; act.Size = new Size(200, 30); act.Visible = false; act.Margin = new Padding(0, 6, 0, 0); ct.Controls.Add(act, 0, 2);
            // the row under it: automatic VR, profile folder, help, light or dark, quit the game
            auto.Text = Lang.T("Auto Switch to VR"); auto.Checked = Ini.Global.Get("AutoAttach") != "0"; dir.Text = Lang.T("Profile Folder"); help.Text = Lang.T("Help"); quit.Text = Lang.T("Quit Game"); quit.Enabled = false;
            if (Theme.Light) mode.Glyph = Theme.Moon; else mode.Glyph = Theme.Sun; TableLayoutPanel tools = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 5, Margin = new Padding(0, 0, 0, 8) }; tools.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foreach (ColumnStyle c in new[] { new ColumnStyle(SizeType.Percent, 37), new ColumnStyle(SizeType.Percent, 25), new ColumnStyle(SizeType.Percent, 14), new ColumnStyle(SizeType.Absolute, 40), new ColumnStyle(SizeType.Percent, 24) }) tools.ColumnStyles.Add(c);
            Control[] tc = { auto, dir, help, mode, quit }; for (int n = 0; n < tc.Length; n++) { tc[n].Dock = DockStyle.Fill; tc[n].Margin = new Padding(n == 0 ? 0 : 4, 0, n == 4 ? 0 : 4, 0); tools.Controls.Add(tc[n], n, 0); } left.Controls.Add(tools, 0, 1);
            // the heading of the list with the filter on the same line
            TableLayoutPanel ph = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 6) }; ph.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); ph.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); ph.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            ph.Controls.Add(new Label { Text = Lang.T("Profiles").ToUpper(), AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.Accent2, Font = new Font(Lang.Font, 8.5f, FontStyle.Bold), Margin = new Padding(2, 0, 12, 0) }, 0, 0);
            Search find = new Search(Lang.T("Filter")) { Anchor = AnchorStyles.Right, Width = 240, Height = 26, Margin = new Padding(0) }; find.Box.TextChanged += (s, e) => list.Filter(find.Box.Text); ph.Controls.Add(find, 1, 0); left.Controls.Add(ph, 0, 2);
            Card lc = new Card { Dock = DockStyle.Fill, Padding = new Padding(4), Margin = new Padding(0) }; list.Dock = DockStyle.Fill; list.Font = Font; list.AllGames = Lang.T("All Games (Default)"); list.Heads = new[] { "", Lang.T("Game"), Lang.T("Playable"), Lang.T("Modified") }; lc.Controls.Add(list); left.Controls.Add(lc, 0, 3);
            vr.Text = Lang.T("Start in VR"); vr.Primary = true; vr.Font = new Font(Lang.Font, 10.5f, FontStyle.Bold); vr.Margin = new Padding(0, 8, 0, 6); left.Controls.Add(vr, 0, 4);
            imp.Text = Lang.T("Import"); exp.Text = Lang.T("Export"); del.Text = Lang.T("Remove"); txt.Text = Lang.T("Open"); log.Text = Lang.T("Log File"); left.Controls.Add(below, 0, 5); Buttons();
            profile = new Profile(() => Sel, Lang.T(Help) + "\n\n" + Lang.T("Developer") + "\nEisen\nhttps://eisenvibe.vercel.app\nhttps://youtube.com/@vr.injektor\nrostrausch@gmail.com"); profile.View.Margin = new Padding(0); t.Controls.Add(profile.View, 1, 0); profile.All.Text = Lang.T("Apply to All Games"); profile.Reset.Text = Lang.T("Reset to Defaults"); profile.All.Click += (s, e) => profile.ToAll();
            profile.Dev.Checked = Ini.Global.Get("DevTools") == "1"; VoiceLabel();
            profile.Dev.CheckedChanged += (s, e) => { Ini f = Ini.Global; f.Set("DevTools", profile.Dev.Checked ? "1" : "0"); f.Save(); VoiceLabel(); }; rec.Click += (s, e) => ToggleVoice(); FormClosing += (s, e) => voice.Stop();
            profile.Language.Click += (s, e) => { ContextMenuStrip m = Theme.Menu(this); m.ShowImageMargin = true; m.ImageScalingSize = new Size(24, 16); foreach (string c in Lang.Codes) { string code = c.Split('|')[0]; ToolStripMenuItem i = new ToolStripMenuItem(c.Split('|')[1], Flags.Make(code, 24, 16)) { Font = code == Lang.Code ? new Font(Font, FontStyle.Bold) : Font }; i.Click += (o, a) => { if (code == Lang.Code) return; Ini f = Ini.Global; f.Set("Language", code); f.Save(); Again = true; Close(); }; m.Items.Add(i); } m.Show(profile.Language, new Point(0, 0), ToolStripDropDownDirection.AboveRight); };
            mode.Click += (s, e) => { Ini f = Ini.Global; f.Set("Theme", Theme.Light ? "dark" : "light"); f.Save(); Again = true; Close(); };
            help.Click += (s, e) => { profile.ShowHelp(!profile.Helping); help.Active = profile.Helping; help.Invalidate(); };
            profile.Reset.Click += (s, e) => { if (MessageBox.Show(this, Lang.T(Sel == null ? "Reset all settings for all games to the defaults? Values in single profiles stay." : "Remove all own values of this profile? Then the settings for all games apply."), "Uni2VR", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) profile.Clear(); };
            txt.Click += (s, e) => { string k = Sel, f = k == null ? Path.Combine(Engine.Root, "settings.ini") : Path.Combine(Profiles, k + ".ini"); if (!File.Exists(f)) File.WriteAllText(f, ""); Process.Start("notepad.exe", "\"" + f + "\""); };
            auto.CheckedChanged += (s, e) => { Ini f = Ini.Global; f.Set("AutoAttach", auto.Checked ? "1" : "0"); f.Save(); }; act.Click += (s, e) => { if (next != null) next(); }; quit.Click += async (s, e) => await EndGame();
            list.Picked += () => { if (profile.Helping) { profile.ShowHelp(false); help.Active = false; help.Invalidate(); } LoadOptions(); }; list.Started += async () => await StartVr(); list.Dropped += f => ImportFiles(f);
            vr.Click += async (s, e) => await StartVr(); imp.Click += (s, e) => Import(); exp.Click += (s, e) => Export(); del.Click += (s, e) => Remove(); dir.Click += (s, e) => Open(Profiles);
            log.Click += (s, e) => { string k = Sel ?? (now == null ? "" : now.Key), f = Path.Combine(Engine.Root, "logs", k + ".log"); Open(File.Exists(f) ? f : Path.Combine(Engine.Root, "logs")); };
            timer.Interval = 1000; timer.Tick += async (s, e) => await Tick(); Shown += async (s, e) => { Fill(); await Tick(); timer.Start(); }; Show(Fg, Lang.T("Looking for running games..."), "", null, null); LoadOptions();
        }
        bool recShown; void Buttons() { recShown = rec.Visible; if (rec.Visible) Even(below, imp, exp, del, txt, log, rec); else Even(below, imp, exp, del, txt, log); }
        static void Open(string p) { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); }
        void Show(Color c, string h, string i, string button, Action a)
        {
            bool warn = c == Warn; head.ForeColor = warn ? Warn : Fg; head.Text = h; info.Text = i; act.Visible = button != null; if (button != null) act.Text = button; next = a; quit.Enabled = now != null;
            card.Tint(Theme.Mix(Theme.Surface, warn ? Warn : Good, Theme.Light ? .12f : .14f));
        }
        async Task EndGame()
        {
            Game g = now; if (g == null || MessageBox.Show(this, Lang.F("Quit {0}? Unsaved progress is lost.", g.Name), "Uni2VR", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            quit.Enabled = false; try
            {
                using (Process p = Process.GetProcessById(g.Pid))
                {
                    p.CloseMainWindow(); if (await Task.Run(() => p.WaitForExit(6000))) return;
                    if (MessageBox.Show(this, Lang.F("{0} does not respond. Force it to quit?", g.Name), "Uni2VR", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) p.Kill();
                }
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { }   // already gone
            catch (System.ComponentModel.Win32Exception e) { MessageBox.Show(this, Lang.T("The game cannot be ended:") + " " + e.Message, "Uni2VR"); }
            finally { quit.Enabled = true; }
        }

        // ---- running games ----
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow(); [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        async Task Tick()
        {
            if (busy) return; busy = true;
            try
            {
                Dictionary<int, string> run = await Task.Run(() => Proc.UnityGames()); if (now != null && !run.ContainsKey(now.Pid)) { now = null; error = null; }
                int pid = run.ContainsKey(Engine.GamePid) ? Engine.GamePid : run.Keys.OrderByDescending(Proc.Started).FirstOrDefault();
                if (pid != 0 && (now == null || now.Pid != pid)) { string exe = run[pid]; now = await Task.Run(() => Game.FromRunning(exe)); error = null; if (now != null) { now.Pid = pid; Select(now.Key); } }
                Fill(); Recording();
                if (now == null) { if (DateTime.Now < waitUntil) return; wanted = null; Show(Fg, Lang.T("Ready"), Lang.T("Pick a game profile and press “Start in VR”, or start it normally through your launcher. Uni2VR detects the start and switches it to VR. The headset should already be connected."), null, null); return; }
                if (now.Pid == Engine.GamePid)
                {
                    // the game may take the focus from this window: Windows only lets the program in front give it away
                    if (GetForegroundWindow() == Handle && (Ini.For(now.Key).Get("KeepFront") ?? Ini.Global.Get("KeepFront")) == "1") AllowSetForegroundWindow(now.Pid);
                    string st = Engine.Status; if (st == "NEED_GPU")
                    {
                        if (gpuAsked == now.Pid) return; if (Engine.FastGpu(now.Exe)) { gpuAsked = now.Pid; await Restart(Engine.Args(now), "runs on the same graphics card as the headset"); return; }
                        Show(Warn, now.Name, Lang.T("The game runs on another graphics card than the headset. Connect the monitor to the graphics card that drives the headset and restart the game."), null, null); return;
                    }
                    if (st == "NEED_EARLY") { if (Engine.Early.Contains(now.Pid)) { Ini f = Ini.For(now.Key); f.Set("Early9", "0"); f.Save(); /* did not work: the slow way then */ } await Restart(Engine.Args(now), "is loaded from the start (Direct3D 9)"); return; }
                    if (st == "NO_PLAYER")
                    {
                        if (!Proc.CommandLine(now.Pid).Contains("-force-d3d11")) { Show(Warn, now.Name, Lang.T("The game itself reports an error at startup."), null, null); return; }
                        Ini f = Ini.For(now.Key); if ((f.Get("Dx9") ?? Ini.Global.Get("Dx9")) != "0") { Show(Warn, now.Name, Lang.T("The game does not start."), null, null); return; } f.Set("Dx9", "1"); f.Save(); await Restart(Engine.Args(now), "runs with its own graphics API, it does not start with Direct3D 11", true); return;
                    }
                    if (st != "NEED_D3D11") { bool bad = st.StartsWith("Error") || st.StartsWith("No ") || st.Contains("failed") || st.Contains("not supported"); Show(bad ? Warn : Good, now.Name, (st == "" ? Lang.T("Loading...") : Status(st)) + "\n" + Lang.T("Settings in game: hold both sticks pressed for 0.5 seconds."), null, null); return; }
                    if (Proc.CommandLine(now.Pid).Contains("-force-d3d11")) { Show(Warn, now.Name, Lang.T("This game offers neither Direct3D 11 nor Direct3D 9. Uni2VR cannot display it."), null, null); return; }
                    await Restart(("-force-d3d11 " + Engine.Args(now).Replace("-force-d3d11", "")).Trim(), "uses Direct3D 11"); return;
                }
                if (error != null) { Show(Warn, now.Name, error, Lang.T("Try Again"), async () => await Attach()); return; }
                if (now.AntiCheat) { Show(Warn, now.Name, Lang.T("The game has anti-cheat protection. Uni2VR stays out so your account does not get banned."), null, null); return; }
                if (now.Il2Cpp && !now.X64) { Show(Warn, now.Name, Lang.T("The game is a 32-bit IL2CPP program. Uni2VR does not support that."), null, null); return; }
                bool asked = wanted == now.Key; if (now.Vr && !asked) { Show(Warn, now.Name, Lang.T("The game seems to have its own VR support, so Uni2VR does not attach on its own."), Lang.T("Attach Anyway"), async () => await Attach()); return; }
                string own = Ini.For(now.Key).Get("AutoAttach"); if (!asked && (!auto.Checked || own == "0")) { Show(Fg, now.Name, Lang.T("Running, but without VR yet."), Lang.T("Attach Now"), async () => await Attach()); return; }
                if (tried.Add(now.Pid)) await Attach();
            }
            catch (Exception e) { Program.Fault(e); }
            finally { busy = false; }
        }
        // ---- spoken notes (developer) ----
        void ToggleVoice()
        {
            if (voice.Running) { voice.Stop(); VoiceLabel(); return; }
            string k = now != null ? now.Key : Sel; if (k == null) { MessageBox.Show(this, Lang.T("Pick a game in the list first, or start it."), "Uni2VR"); return; }
            string err = voice.Start(Path.Combine(Engine.Root, "notes", k, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".wav")); if (err != null) { MessageBox.Show(this, err, "Uni2VR"); return; }
            recKey = k; recPid = now != null && now.Key == k ? now.Pid : 0; lostAt = DateTime.MinValue; VoiceLabel();
        }
        // the game ended: the note ends too. A restart of the same game (graphics interface) is waited for.
        void Recording()
        {
            if (!voice.Running) return; bool here = now != null && now.Key == recKey;
            if (here) { recPid = now.Pid; lostAt = DateTime.MinValue; } else if (recPid != 0) { if (lostAt == DateTime.MinValue) lostAt = DateTime.Now; else if ((DateTime.Now - lostAt).TotalSeconds > 20) voice.Stop(); }
            VoiceLabel();
        }
        void VoiceLabel()
        {
            rec.Visible = profile.Dev.Checked || voice.Running; if (rec.Visible != recShown) Buttons(); rec.Text = voice.Running ? "\u25A0 " + Lang.T("Stop Voice Note") + "  " + (DateTime.Now - voice.Started).ToString(@"m\:ss") : "\u25CF " + Lang.T("Record Voice Note");
            rec.Danger = voice.Running; rec.Invalidate();
        }
        // Starts the selected game, through Steam if it comes from there. Everything else happens when the running game is found.
        string wanted; DateTime waitUntil;
        async Task StartVr()
        {
            string k = Sel; if (k == null) { waitUntil = DateTime.Now.AddSeconds(8); Show(Warn, Lang.T("No game selected"), Lang.T("Click a game in the list below first. If it is missing, start it once normally and Uni2VR adds it."), null, null); return; } if (now != null && now.Key == k) { if (now.Pid != Engine.GamePid) { wanted = k; await Attach(); } return; }
            Ini f = Ini.For(k); string exe = f.Get("GameExe"), app = f.Get("SteamAppId") ?? "", name = f.Get("GameTitle") ?? k;
            if (exe == null || !File.Exists(exe)) { Show(Fg, name, Lang.T("Searching the Steam libraries for the game..."), null, null); waitUntil = DateTime.Now.AddSeconds(30); Game g = await Task.Run(() => Game.Scan(new string[0]).FirstOrDefault(x => x.Key.Equals(k, StringComparison.OrdinalIgnoreCase))); if (g == null) { waitUntil = DateTime.Now.AddSeconds(15); Show(Warn, name, Lang.T("The game is not installed or not from Steam. Start it once yourself so Uni2VR remembers where it is."), null, null); return; } exe = g.Exe; app = g.AppId; f.Set("GameExe", exe); if (app != "") f.Set("SteamAppId", app); f.Save(); }
            wanted = k; waitUntil = DateTime.Now.AddSeconds(90); Show(Fg, name, Lang.T("Starting..."), null, null);
            // Unity 4, 5 and 2017 need their graphics arguments from the start: through Steam the game would come up without them and have to start a second time (slow, and now and then it did not come back).
            // So these start directly, with Steam's app id in their environment, as Steam itself does.
            Game first = app == "" ? null : await Task.Run(() => Game.FromExe(exe)); bool direct = first != null && (first.Unity.StartsWith("4.") || first.Unity.StartsWith("5.") || first.Unity.StartsWith("2017."));
            try { if (app != "" && !direct) Open("steam://rungameid/" + app); else { Game g = first ?? Game.FromExe(exe); if (g != null && app != "") g.AppId = app; int pid; string bad = g == null ? Lang.T("This is not a Unity game.") : await Task.Run(() => Engine.Launch(g, Engine.Args(g), out pid)); if (bad != null) { waitUntil = DateTime.Now.AddSeconds(15); Show(Warn, name, bad, null, null); } } }
            catch (System.ComponentModel.Win32Exception e) { waitUntil = DateTime.Now.AddSeconds(15); Show(Warn, name, Lang.T("Start failed:") + " " + e.Message, null, null); }
        }
        async Task Attach()
        {
            Game g = now; if (g == null) return; bool mine = !busy; busy = true;
            try
            {
                Ini f = Ini.For(g.Key); if (f.Get("GameTitle") != g.Name || f.Get("GameExe") != g.Exe) { f.Set("GameTitle", g.Name); f.Set("GameExe", g.Exe); if (g.AppId != "") f.Set("SteamAppId", g.AppId); f.Save(); } Select(g.Key);
                // Unity 4 and 5 need their arguments from the start, newer ones only if they turn out to draw with Direct3D 12
                if ((g.Unity.StartsWith("4.") || g.Unity.StartsWith("5.") || g.Unity.StartsWith("2017.")) && !Engine.Fits(g)) { await Restart(Engine.Args(g), "draws in a way that fits VR"); return; }
                Show(Fg, g.Name, Lang.T("Loading Uni2VR..."), null, null); error = await Task.Run(() => Engine.Inject(g, g.Pid)); if (error != null) Show(Warn, g.Name, error, Lang.T("Try Again"), async () => await Attach());
            }
            finally { if (mine) busy = false; }
        }
        // A freshly started game is restarted at once; one that has been running for a while may hold unsaved progress, so the player decides.
        int gpuAsked;
        async Task Restart(string add, string why, bool asked = false)
        {
            Game g = now; if (g == null) return; if (!asked && (DateTime.Now - Proc.Started(g.Pid)).TotalSeconds > 45) { Show(Warn, g.Name, Lang.F("The game must restart once so it {0}. Unsaved progress is lost.", Lang.T(why)), Lang.T("Restart Game"), async () => await Restart(add, why, true)); return; }
            Show(Fg, g.Name, Lang.F("The game restarts once so it {0}...", Lang.T(why)), null, null); string e = await Task.Run(() => Engine.Restart(g, add)); now = null; if (e != null) Show(Warn, g.Name, e, null, null);
        }

        // ---- profiles ----
        static string Profiles { get { return Path.Combine(Engine.Root, "games"); } }
        string Sel { get { return list.Selected; } }
        void Select(string key) { Fill(); list.Pick(key); LoadOptions(); }
        void Fill()
        {
            List<FileInfo> f = new DirectoryInfo(Profiles).GetFiles("*.ini").ToList(); string run = now == null ? "" : now.Key, state = run + "|" + string.Join("|", f.Select(x => x.Name + x.LastWriteTime.Ticks)); if (state == listed) return; listed = state;
            string keep = Sel; list.Rows.Clear(); list.Rows.Add(new Entry { Key = null, Title = list.AllGames });
            foreach (FileInfo x in f) { string k = Path.GetFileNameWithoutExtension(x.Name); if (k.Trim() == "") continue;   /* a file without a name is no profile */ list.Rows.Add(new Entry { Key = k, Title = Ini.For(k).Get("GameTitle") ?? k, File = x.Name, Fav = Library.Fav(k), Play = Library.Play(k), Changed = x.LastWriteTime, Running = now != null && k == run }); }
            list.Pick(keep); LoadOptions();
        }
        void Import() { using (OpenFileDialog d = new OpenFileDialog { Filter = Lang.T("Uni2VR profile") + " (*.ini)|*.ini", Multiselect = true, Title = Lang.T("Import Profiles") }) if (d.ShowDialog(this) == DialogResult.OK) ImportFiles(d.FileNames); }
        void ImportFiles(string[] files)
        {
            foreach (string s in files) { string to = Path.Combine(Profiles, Path.GetFileName(s)); if (string.Equals(Path.GetFullPath(s), to, StringComparison.OrdinalIgnoreCase)) continue; if (File.Exists(to) && MessageBox.Show(this, Lang.F("The profile {0} already exists. Overwrite it?", Path.GetFileNameWithoutExtension(s)), "Uni2VR", MessageBoxButtons.YesNo) != DialogResult.Yes) continue; File.Copy(s, to, true); File.SetLastWriteTime(to, DateTime.Now); }
            Fill();
        }
        void Export() { string k = Sel; if (k == null) return; using (SaveFileDialog d = new SaveFileDialog { Filter = Lang.T("Uni2VR profile") + " (*.ini)|*.ini", FileName = k + ".ini", Title = Lang.T("Export Profile (keep the file name)") }) if (d.ShowDialog(this) == DialogResult.OK) File.Copy(Path.Combine(Profiles, k + ".ini"), d.FileName, true); }
        void Remove() { string k = Sel; if (k == null || MessageBox.Show(this, Lang.F("Delete the profile {0}? The defaults then apply to the game again.", Ini.For(k).Get("GameTitle") ?? k), "Uni2VR", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return; File.Delete(Path.Combine(Profiles, k + ".ini")); Fill(); }

        void LoadOptions() { if (loading || profile == null) return; profile.Load(); auto.Checked = Ini.Global.Get("AutoAttach") != "0"; vr.Enabled = exp.Enabled = del.Enabled = Sel != null; }
        // status lines of the game, written in English: shown in the chosen language
        static string Status(string st) { const string va = "VR active ("; if (st.StartsWith(va) && st.EndsWith(" per eye)")) return Lang.F("VR active ({0} per eye)", st.Substring(va.Length, st.Length - va.Length - 9)); return Lang.T(st); }
        public static bool Again;
        const string Help = "Settings in game\nHold both sticks pressed for 0.5 seconds, or press Home on the keyboard: the menu then also appears on the monitor and works with the mouse. Everything applies at once and is saved per game. Changes in this window also apply to the running game.\n\nKeyboard in game\nHome = menu\nEnd = recenter\nPage Up, Page Down = world scale\n\nTouch controllers\nSticks, triggers, A/B/X/Y like an Xbox pad, grips = LB/RB\nMenu button short = Start\n\nIn menus: the main hand controller is the mouse, trigger = click, Xbox B = back (X on the controller), also closes inventory and map\n\nIn first person: the main hand aims, right/left trigger = fire/aim, right stick turns\n\nIn third person: hold the left trigger, then the hand aims";
    }
}
