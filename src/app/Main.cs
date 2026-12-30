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
[assembly: System.Reflection.AssemblyProduct("Uni2VR")]
[assembly: System.Reflection.AssemblyCompany("Eisen")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 Eisen, PolyForm Noncommercial License 1.0.0, https://github.com/eiseneuter/uni2vr")]
[assembly: System.Reflection.AssemblyDescription("Plays flat Unity games in VR")]
[assembly: System.Reflection.AssemblyVersion(GUVR.Options.Version + ".0.0")]

namespace GUVR.App
{
    static class Program
    {
        [STAThread] static int Main(string[] a)
        {
            bool first; using (Mutex m = new Mutex(true, "GUVR_App", out first))
            {
                // started again by itself with administrator rights: the first window is just closing, the game it was for goes on
                if (a.Length > 0 && a[0] == "--admin") { if (!first) try { first = m.WaitOne(10000); } catch (AbandonedMutexException) { first = true; } if (a.Length > 1) MainForm.Carry = a[1]; }
                if (!first && !(a.Length > 1 && a[0] == "--start") && !(a.Length > 0 && (a[0] == "--list" || a[0] == "--profiles"))) { if (a.Length == 0) MessageBox.Show(Lang.T("Uni2VR is already running."), "Uni2VR"); return 1; }
                Game prefixGame = null;
                if (a.Length > 0 && a[0] == "--same-prefix")
                {
                    prefixGame = a.Length == 2 ? LaunchPlan.PrefixGame(a[1]) : null;
                    string problem = LaunchPlan.Problem(prefixGame);
                    if (problem != null) { MessageBox.Show(problem, "Uni2VR"); return 2; }
                }
                Engine.Init(); if (a.Length > 1 && a[0] == "--start") return Test(a);
                if (a.Length > 0 && a[0] == "--profiles") { Lang.Use(Ini.Global.Get("Language") ?? "en"); Profiles.Upgrade(null); ProfileText.All(null); return 0; }   // writes the comments of all profiles anew
                if (a.Length > 0 && a[0] == "--list") { File.WriteAllLines(Path.Combine(Engine.Root, "logs", "games.txt"), Game.Scan(new string[0]).Select(g => (g.Vr ? "VR  " : "FLAT") + "\t" + g.AppId + "\t" + g.Unity + "\t" + (g.X64 ? "x64" : "x86") + "\t" + g.State + "\t" + g.Name)); return 0; }
                if (a.Length > 0 && a[0] == "--sim") Engine.Simulate = 1; Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); Application.ThreadException += (s, e) => Fault(e.Exception); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); do { MainForm.Again = false; Lang.Use(Ini.Global.Get("Language") ?? "en"); Theme.Use(Ini.Global.Get("Theme") == "light"); Application.Run(new MainForm(prefixGame)); } while (MainForm.Again); return 0;
            }
        }
        // GUVR.exe --start <exe> [simulate] [seconds] [extra game arguments]: without window, for tests
        // An error in the window must not stop it: it goes to logs\app.log, the next poll simply tries again.
        public static void Fault(Exception e) { Engine.Log("ERROR " + e); }
        static int Test(string[] a)
        {
            Game g = Game.FromExe(a[1]); if (g == null || !g.Ok) return 2; int sim = a.Length > 2 ? int.Parse(a[2]) : 0, sec = a.Length > 3 ? int.Parse(a[3]) : 60;
            int pid; string err = null; Process[] on = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(a[1])); if (on.Length > 0) pid = on[0].Id; else err = Engine.Launch(g, (Engine.Args(g) + " " + (a.Length > 4 ? a[4] : "")).Trim(), out pid, sim); if (pid == 0) return 4; Process p = Process.GetProcessById(pid); if (!Engine.Early.Contains(pid)) { Thread.Sleep(Environment.GetEnvironmentVariable("UNI2VR_DATA") != null ? 100 : 1500); /* a test comes before the Uni2VR that may be open */ err = Engine.Inject(g, pid, sim); } File.WriteAllText(Path.Combine(Engine.Root, "logs", "host_test.txt"), err ?? "ok"); if (err != null) return 3; Engine.Hold(pid); if (p.WaitForExit(sec * 1000)) Engine.LetGo(); return 0;
        }
    }

    // No game list: GUVR waits for a Unity game, however it was started, and takes it over. What is kept per game is a profile.
    class MainForm : Form
    {
        static Color Bg { get { return Theme.Bg; } } static Color Fg { get { return Theme.Fg; } } static Color Dim { get { return Theme.Dim; } } static Color Accent { get { return Theme.Accent; } } static Color Good { get { return Theme.Good; } } static Color Warn { get { return Theme.Warn; } }
        readonly Grid list = new Grid(); readonly Switch auto = new Switch(); readonly Btn vr = new Btn(), flat = new Btn(), exe = new Btn(), act = new Btn(), quit = new Btn(), log = new Btn(), imp = new Btn(), exp = new Btn(), del = new Btn(), txt = new Btn(), dir = new Btn(), help = new Btn(), mode = new Btn(), rec = new Btn();
        readonly Label head = new Label(), info = new Label(); readonly Card card = new Card(); readonly TableLayoutPanel below = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, Margin = new Padding(0) }; readonly Profile profile;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(); bool loading, busy; string listed = "";
        Game now; string error; readonly HashSet<int> tried = new HashSet<int>(); Action next;
        // the developer build: spoken notes per game, switches for single fixes (src\managed\Fixes.cs)
#if DEV
        const bool Dev = true; readonly Voice voice = new Voice(); string recKey; int recPid; DateTime lostAt = DateTime.MinValue;
#else
        const bool Dev = false;
#endif

        // buttons of one row: all the same width, the same gaps
        static TableLayoutPanel Even(TableLayoutPanel t, params Control[] cs)
        {
            t.SuspendLayout(); t.Controls.Clear(); t.ColumnStyles.Clear(); t.RowStyles.Clear(); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); t.ColumnCount = cs.Length;
            for (int n = 0; n < cs.Length; n++) { t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cs.Length)); cs[n].Margin = new Padding(n == 0 ? 0 : 4, 0, n == cs.Length - 1 ? 0 : 4, 0); cs[n].Dock = DockStyle.Fill; t.Controls.Add(cs[n], n, 0); }
            t.ResumeLayout(); return t;
        }
        readonly Game prefixGame;
        public MainForm(Game prefixGame = null)
        {
            this.prefixGame = prefixGame;
            exe.Enabled = prefixGame == null;
            Text = "Uni2VR " + Options.Named + (Dev ? " developer build" : "") + " - Unity Games in VR"; Font = Theme.Letters(9.25f); BackColor = Bg; ForeColor = Fg; AutoScaleMode = AutoScaleMode.None;   /* see Grow */ ClientSize = new Size(1420, 820); MinimumSize = new Size(1180, 640); using (Stream ico = typeof(MainForm).Assembly.GetManifestResourceStream("app.ico")) Icon = new Icon(ico); StartPosition = FormStartPosition.CenterScreen; HandleCreated += (s, e) => Theme.Frame(this);
            TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(14) }; t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 600)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); Controls.Add(t);
            TableLayoutPanel left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Margin = new Padding(0, 0, 18, 0) }; left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (RowStyle r in new[] { new RowStyle(SizeType.Absolute, 120), new RowStyle(SizeType.Absolute, 42), new RowStyle(SizeType.Absolute, 34), new RowStyle(SizeType.Percent, 100), new RowStyle(SizeType.Absolute, 48), new RowStyle(SizeType.Absolute, 34) }) left.RowStyles.Add(r); t.Controls.Add(left, 0, 0);
            // what is going on: tinted green, amber when something needs attention
            card.Dock = DockStyle.Fill; card.Padding = new Padding(16, 10, 16, 10); card.Margin = new Padding(0, 0, 0, 8); left.Controls.Add(card, 0, 0);
            TableLayoutPanel ct = new Rows { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, BackColor = Color.Transparent, Margin = new Padding(0) }; ct.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); ct.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); ct.RowStyles.Add(new RowStyle(SizeType.AutoSize)); ct.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); ct.RowStyles.Add(new RowStyle(SizeType.AutoSize)); card.Controls.Add(ct);
            head.AutoSize = true; head.Font = Theme.Letters(13); head.BackColor = Color.Transparent; head.Margin = new Padding(0, 0, 0, 6); ct.Controls.Add(head, 0, 0); info.Dock = DockStyle.Fill; info.BackColor = Color.Transparent; info.ForeColor = Theme.Mix(Fg, Dim, .35f); info.Margin = new Padding(0); ct.Controls.Add(info, 0, 1); ct.SetColumnSpan(info, 2);
            Btn coffee = new Btn { Text = "Buy me a coffee", Own = Color.FromArgb(255, 221, 0), Icon = Theme.Cup(Theme.Px(18)), Dock = DockStyle.None, Size = new Size(148, 28), Margin = new Padding(8, 0, 0, 4), TabStop = false }; coffee.Click += (s, e) => Open("https://buymeacoffee.com/eisenvibe"); ct.Controls.Add(coffee, 1, 0);
            act.Primary = true; act.Dock = DockStyle.None; act.Size = new Size(200, 30); act.Visible = false; act.Margin = new Padding(0, 6, 0, 0); ct.Controls.Add(act, 0, 2); ct.SetColumnSpan(act, 2);
            // the row under it: automatic VR, any game by its exe, profile folder, help, light or dark, quit the game
            auto.Text = Lang.T("Auto Switch to VR"); auto.Checked = Ini.Global.Get("AutoAttach") != "0"; dir.Text = Lang.T("Profile Folder"); help.Text = Lang.T("Help"); exe.Text = Lang.T("Choose EXE"); quit.Text = Lang.T("Quit Game"); quit.Enabled = false;
            if (Theme.Light) mode.Glyph = Theme.Moon; else mode.Glyph = Theme.Sun; TableLayoutPanel tools = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 6, Margin = new Padding(0, 0, 0, 8) }; tools.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Control[] tc = { auto, exe, dir, help, mode, quit }; foreach (Control c in tc) tools.ColumnStyles.Add(c == mode ? new ColumnStyle(SizeType.Absolute, 40) : new ColumnStyle(SizeType.Percent, TextRenderer.MeasureText(c.Text, Font).Width + Theme.Px(c == auto ? 62 : 26)));   /* every language gets the room its words need */
             for (int n = 0; n < tc.Length; n++) { tc[n].Dock = DockStyle.Fill; tc[n].Margin = new Padding(n == 0 ? 0 : 4, 0, n == tc.Length - 1 ? 0 : 4, 0); tools.Controls.Add(tc[n], n, 0); } left.Controls.Add(tools, 0, 1);
            // the heading of the list with the filter on the same line
            TableLayoutPanel ph = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 6) }; ph.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); ph.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); ph.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            ph.Controls.Add(new Label { Text = Lang.T("Profiles").ToUpper(), AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.Accent2, Font = Theme.Letters(8.5f, FontStyle.Bold), Margin = new Padding(2, 0, 12, 0) }, 0, 0);
            Search find = new Search(Lang.T("Filter")) { Anchor = AnchorStyles.Right, Width = 240, Height = 26, Margin = new Padding(0) }; find.Box.TextChanged += (s, e) => list.Filter(find.Box.Text); ph.Controls.Add(find, 1, 0); left.Controls.Add(ph, 0, 2);
            Card lc = new Card { Dock = DockStyle.Fill, Padding = new Padding(4), Margin = new Padding(0) }; list.Dock = DockStyle.Fill; list.Font = Font; list.AllGames = Lang.T("All Games (Default)"); list.Heads = new[] { "", Lang.T("Game"), Lang.T("Diagnosis"), Lang.T("Modified") }; lc.Controls.Add(list); left.Controls.Add(lc, 0, 3);
            vr.Text = Lang.T("Start in VR"); vr.Primary = true; vr.Font = Theme.Letters(10.5f, FontStyle.Bold); flat.Text = Lang.T("Start Flat"); flat.Font = vr.Font; TableLayoutPanel start = Even(new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, Margin = new Padding(0, 8, 0, 6) }, vr, flat); start.ColumnStyles[0].Width = 64; start.ColumnStyles[1].Width = 36; left.Controls.Add(start, 0, 4);
            imp.Text = Lang.T("Import"); exp.Text = Lang.T("Export"); del.Text = Lang.T("Remove"); txt.Text = Lang.T("Open"); log.Text = Lang.T("Log File"); left.Controls.Add(below, 0, 5); Buttons();
            profile = new Profile(() => Sel, string.Join("\n\n", new[] { HelpFirst, Help, HelpPadMenu, HelpProfiles, HelpSpeed, Tips, HelpWorse, HelpLimits }.Select(x => Names(Lang.T(x)))) + "\n\n" + Lang.T("License\nUni2VR is free for noncommercial use, and the source code is public. Videos and streams are allowed, also with ads. Commercial use, for example in a VR arcade, needs the permission of the developer. The license texts are in the folder licenses:") + "\n" + "%LOCALAPPDATA%\\Uni2VR\\licenses" /* not the full path: it holds the name of the Windows user */ + "\nhttps://polyformproject.org/licenses/noncommercial/1.0.0" + "\n\n" + Lang.T("Developer") + "\nEisen\n" + Site + "\nhttps://eisenvibe.vercel.app\nhttps://github.com/eiseneuter/uni2vr\nhttps://youtube.com/@vr.injektor\nhttps://youtube.com/@DictvmDub\nrostrausch@gmail.com"); profile.View.Margin = new Padding(0); t.Controls.Add(profile.View, 1, 0); profile.All.Text = Lang.T("Apply to All Games"); profile.Reset.Text = Lang.T("Reset to Defaults"); profile.All.Click += (s, e) => profile.ToAll();
            VoiceLabel(); Grow();
#if DEV
            rec.Click += (s, e) => ToggleVoice(); FormClosing += (s, e) => { voice.Stop(); ProfileText.Spread(now == null ? null : now.Key); };
#endif
            profile.Language.Click += (s, e) => { ContextMenuStrip m = Theme.Menu(this); m.ShowImageMargin = true; m.ImageScalingSize = new Size(Theme.Px(24), Theme.Px(16)); foreach (string c in Lang.Codes) { string code = c.Split('|')[0]; ToolStripMenuItem i = new ToolStripMenuItem(c.Split('|')[1], Flags.Make(code, Theme.Px(24), Theme.Px(16))) { Font = code == Lang.Code ? new Font(Font, FontStyle.Bold) : Font }; i.Click += (o, a) => { if (code == Lang.Code) return; Ini f = Ini.Global; f.Set("Language", code); f.Save(); Again = true; Close(); }; m.Items.Add(i); } m.Show(profile.Language, new Point(0, 0), ToolStripDropDownDirection.AboveRight); };
            mode.Click += (s, e) => { Ini f = Ini.Global; f.Set("Theme", Theme.Light ? "dark" : "light"); f.Save(); Again = true; Close(); };
            help.Click += (s, e) => { profile.ShowHelp(!profile.Helping); help.Active = profile.Helping; help.Invalidate(); };
            profile.Reset.Click += (s, e) => { if (MessageBox.Show(this, Lang.T(Sel == null ? "Reset all settings for all games to the defaults? Values in single profiles stay." : "Remove all own values of this profile? Then the settings for all games apply."), "Uni2VR", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) profile.Clear(); };
            txt.Click += (s, e) => { string k = Sel, f = k == null ? Path.Combine(Engine.Root, "settings.ini") : Profiles.Of(k); if (k != null && (now == null || now.Key != k)) ProfileText.One(k); if (!File.Exists(f)) { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, ""); } Process.Start("notepad.exe", "\"" + f + "\""); };
            auto.CheckedChanged += (s, e) => { Ini f = Ini.Global; f.Set("AutoAttach", auto.Checked ? "1" : "0"); f.Save(); }; act.Click += (s, e) => { if (next != null) next(); }; quit.Click += async (s, e) => await EndGame();
            list.Picked += () => { if (profile.Helping) { profile.ShowHelp(false); help.Active = false; help.Invalidate(); } LoadOptions(); }; list.Started += async () => await StartVr(); list.Dropped += f => ImportFiles(f);
            vr.Click += async (s, e) => await StartVr(); flat.Click += async (s, e) => await StartFlat(); exe.Click += async (s, e) => await StartExe(); imp.Click += (s, e) => Import(); exp.Click += (s, e) => Export(); del.Click += (s, e) => Remove(); dir.Click += (s, e) => { string k = Sel, f = k == null ? null : Profiles.Of(k); if (f == null || !File.Exists(f)) Open(Profiles.Dir); else Process.Start("explorer.exe", "/select,\"" + f + "\""); };
            log.Click += (s, e) => { string k = Sel ?? (now == null ? "" : now.Key), f = Path.Combine(Engine.Root, "logs", k + ".log"); Open(File.Exists(f) ? f : Path.Combine(Engine.Root, "logs")); };
            timer.Interval = 1000; timer.Tick += async (s, e) => await Tick();
            Shown += async (s, e) =>
            {
                Engine.Log("Uni2VR " + Options.Version + ", " + Environment.OSVersion.VersionString + ", automatic VR " + (auto.Checked ? "on" : "off"));
                if (prefixGame == null) Fill(); else { Remember(prefixGame); Select(prefixGame.Key); }
                await Tick(); if (!IsDisposed) timer.Start();
            };
            FormClosed += (s, e) => timer.Dispose(); Show(Fg, Lang.T("Looking for running games..."), "", null, null); LoadOptions();
        }
        // the sizes above are those at 100 %: rows, buttons, gaps and the window grow with the scaling of Windows, as far as the screen has room
        void Grow()
        {
            if (Theme.K <= 1) return; Scale(new SizeF(Theme.K, Theme.K)); Rectangle r = Screen.PrimaryScreen.WorkingArea; MinimumSize = new Size(Math.Min(MinimumSize.Width, r.Width), Math.Min(MinimumSize.Height, r.Height)); Size = new Size(Math.Min(Width, r.Width), Math.Min(Height, r.Height));
        }
        void Buttons() { if (Dev) Even(below, imp, exp, del, txt, log, rec); else Even(below, imp, exp, del, txt, log); }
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
        string listFault; async Task Tick()
        {
            if (busy || IsDisposed) return; busy = true;
            try
            {
                Dictionary<int, string> run = await Task.Run(() => Proc.UnityGames()); if (IsDisposed) return;
                if (now != null && !run.ContainsKey(now.Pid)) { Gone(); if (again11 != null) { Game g = again11; again11 = null; await Again11(g); return; } }
                // the newest one that can be read: another Unity program in the background must not hide the game
                foreach (int pid in run.ContainsKey(Engine.GamePid) ? new[] { Engine.GamePid } : run.Keys.OrderByDescending(Proc.Started).ToArray())
                {
                    if (now != null && now.Pid == pid) break;
                    string exe = run[pid]; if (prefixGame != null && !prefixGame.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase)) continue;
                    Game g = await Task.Run(() => Game.FromRunning(exe, pid)); if (IsDisposed) return;
                    if (g == null) { Proc.Once(pid, "looks like a Unity game, but its data cannot be read: " + exe); continue; } Found(g); break;
                }
                try { Fill(); } catch (Exception e) { if (listFault != e.Message) { listFault = e.Message; Program.Fault(e); } }   // trouble with a profile must not keep the game out of VR
                Recording();
                if (now == null)
                {
                    if (DateTime.Now < waitUntil) return; wanted = null;
                    if (prefixGame != null) { Show(Fg, prefixGame.Name, prefixGame.Exe, null, null); return; }
                    Show(Fg, Lang.T("Ready"), Lang.T("New game: start it once the usual way (Steam, desktop, Store) while this window is open. Only then does it appear below as a profile.") + "\n" + Lang.T("Known game: connect the headset, pick the game below and press “Start in VR”."), null, null); return;
                }
                if (now.Pid == Engine.GamePid)
                {
                    Engine.Hold(now.Pid);
                    // the game may take the focus from this window: Windows only lets the program in front give it away
                    if (GetForegroundWindow() == Handle) AllowSetForegroundWindow(now.Pid);
                    string st = Engine.Status; if (st != said) { said = st; Engine.Log(now.Key + ": " + st); } if (st == "NEED_GPU")
                    {
                        if (gpuAsked == now.Pid) return; if (Engine.FastGpu(now.Exe)) { gpuAsked = now.Pid; await Restart(Engine.Args(now), "runs on the same graphics card as the headset"); return; }
                        Show(Warn, now.Name, Lang.T("The game runs on another graphics card than the headset. Connect the monitor to the graphics card that drives the headset and restart the game."), null, null); return;
                    }
                    if (st == "NEED_EARLY") { if (Engine.Early.Contains(now.Pid)) { Ini f = Ini.For(now.Key); f.Set("Early9", "0"); f.Save(); /* did not work: the slow way then */ } await Restart(Engine.Args(now), "is loaded from the start (Direct3D 9)"); return; }
                    if (st == "NO_PLAYER")
                    {
                        if (!Proc.CommandLine(now.Pid).Contains("-force-d3d11")) { if (Engine.Newer(now) && !Engine.Use12(now) && tried11.Add(now.Key)) { made11 = now.Key; await Restart(Engine.Args(now), "uses Direct3D 11"); return; } Show(Warn, now.Name, Lang.T("The game itself reports an error at startup."), null, null); return; }
                        Ini f = Ini.For(now.Key); if ((f.Get("Dx9") ?? Ini.Global.Get("Dx9")) != "0") { Show(Warn, now.Name, Lang.T("The game does not start."), null, null); return; } f.Set("Dx9", "1"); f.Save(); await Restart(Engine.Args(now), "runs with its own graphics API, it does not start with Direct3D 11", true); return;
                    }
                    if (made11 == now.Key && (st.StartsWith("VR active") || st.StartsWith("Active"))) { made11 = null; Note11(now); } if (st != "NEED_D3D11") { bool bad = st.StartsWith("Error") || st.StartsWith("No ") || st.Contains("failed") || st.Contains("not supported"); Show(bad ? Warn : Good, now.Name, (st == "" ? Lang.T("Loading...") : Status(st)) + "\n" + Lang.T("Settings in game: hold both sticks pressed for 0.3 seconds."), null, null); return; }
                    if (Proc.CommandLine(now.Pid).Contains("-force-d3d11")) { Show(Warn, now.Name, Lang.T("This game offers neither Direct3D 11 nor Direct3D 9. Uni2VR cannot display it."), null, null); return; }
                    made11 = now.Key; await Restart(("-force-d3d11 " + Engine.Args(now).Replace("-force-d3d12", "").Replace("-force-d3d11", "")).Trim(), "uses Direct3D 11"); return;
                }
                if (error != null) { Failed(now); return; }
                if (now.AntiCheat) { Show(Warn, now.Name, Lang.T("The game has anti-cheat protection. Uni2VR stays out so your account does not get banned."), null, null); return; }
                if (now.StoreApp != "" && Store.Boxed(now.Pid)) { Show(Warn, now.Name, Lang.T("This Store app runs sealed off by Windows (UWP). Uni2VR cannot get in. The Steam or Epic version of the game works."), null, null); return; }
                if (now.Il2Cpp && !now.X64) { Show(Warn, now.Name, Lang.T("The game is a 32-bit IL2CPP program. Uni2VR does not support that."), null, null); return; }
                if (askPid == now.Pid) return; /* the question whether it may restart stays until it is answered */
                if (flatPid == now.Pid) { Show(Fg, now.Name, Lang.T("Running flat, without VR."), Lang.T("Inject Now"), async () => { flatPid = 0; await Attach(true); }); return; }
                bool asked = wanted == now.Key; if (now.Vr && !asked) { Show(Warn, now.Name, Lang.T("The game seems to have its own VR support, so Uni2VR does not attach on its own."), Lang.T("Inject Anyway"), async () => await Attach(true)); return; }
                string own = Ini.For(now.Key).Get("AutoAttach"); if (!asked && (!auto.Checked || own == "0")) { Show(Fg, now.Name, Lang.T("Running, but without VR yet."), Lang.T("Inject Now"), async () => await Attach(true)); return; }
                if (tried.Add(now.Pid)) await Attach();
            }
            catch (Exception e) { Program.Fault(e); }
            finally { busy = false; }
        }
        // A start in VR counts for the one start that was asked for. When that game has ended, the next start from the desktop follows the switch again (some games end at once and come back through their launcher: that still belongs to it).
        IntPtr watch; string line = "", made11; Game again11; readonly HashSet<string> tried11 = new HashSet<string>(); string said; int flatPid; DateTime foundAt, askedAt; string askedKey; bool flatAsked;
        void Gone()
        {
            int code = Proc.CodeOf(watch); string last = now.Pid == Engine.GamePid ? Engine.Status : ""; bool vr = now.Pid == Engine.GamePid || tried.Contains(now.Pid), forced = line.Contains("-force-d3d11"), reached = last.StartsWith("Active") || last.StartsWith("VR active");
            if (vr && error == null && now.StoreApp == "" && Engine.Try11(now, line, code, (DateTime.Now - foundAt).TotalSeconds, last) && tried11.Add(now.Key)) again11 = now;
            Game over = forced && vr && !reached && Engine.Newer(now) && Engine.Crashed(code) ? now : null; if (over != null) { Ini f = Ini.For(over.Key); if (f.Get("Force11") != null) { f.Set("Force11", null); f.Save(); } }
            Engine.LetGo(); string how = Proc.EndOf(watch); watch = IntPtr.Zero; Engine.Log(now.Key + ", pid " + now.Pid + ": " + how); try { string f = Path.Combine(Engine.Root, "logs", now.Key + ".log"); if (now.Pid == Engine.GamePid && File.Exists(f)) File.AppendAllText(f, "window: the game " + how + "\r\n"); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            // The wait after a start ends with the game, otherwise the card keeps showing the old state with its button. Not if another game was started from here in the meantime.
            string name = now.Name; now = null; error = null; said = null; if (askedAt < foundAt) { if ((DateTime.Now - foundAt).TotalSeconds < 20 && DateTime.Now < waitUntil) { if (waitUntil > DateTime.Now.AddSeconds(30)) waitUntil = DateTime.Now.AddSeconds(30); Show(Fg, name, Lang.T("Starting..."), null, null); } else { wanted = null; flatAsked = false; waitUntil = DateTime.MinValue; } }
            if (over != null && made11 == over.Key) { made11 = null; wanted = null; waitUntil = DateTime.Now.AddSeconds(20); Show(Warn, name, Lang.T("The game does not start."), null, null); }   // neither with its own graphics interface nor with 11
        }
        // crashed at its start: once more with Direct3D 11, a single time
        async Task Again11(Game g)
        {
            Engine.Log("crashed at the start, once more with Direct3D 11: " + g.Key); made11 = wanted = g.Key; waitUntil = DateTime.Now.AddSeconds(90); Show(Fg, g.Name, Lang.F("The game restarts once so it {0}...", Lang.T("uses Direct3D 11")), null, null);
            string old = line, e = await Task.Run(() => Engine.Restart(g, Engine.Args(g), old)); if (e != null) { waitUntil = DateTime.Now.AddSeconds(15); Show(Warn, g.Name, e, null, null); }
        }
        // Arguments the player gave the game in Steam would be lost with a direct start, such a game keeps its way through Steam.
        void Note11(Game g)
        {
            if (!Engine.Newer(g) || g.StoreApp != "" || !line.Contains("-force-d3d11")) return; string l = line.Trim(); int q = l.StartsWith("\"") ? l.IndexOf('"', 1) + 1 : l.IndexOf(' '); if (q <= 0 || l.Substring(q).Replace("-force-d3d11", "").Trim() != "") return;
            Ini f = Ini.For(g.Key); if (f.Get("Force11") == "1") return; f.Set("Force11", "1"); f.Save(); Engine.Log(g.Key + ": works with Direct3D 11, from now on right from the start");
        }
        void Found(Game g)
        {
            now = g; error = null; said = null; if (g == null) return; foundAt = DateTime.Now; watch = Proc.Watch(g.Pid); line = Proc.CommandLine(g.Pid); Engine.Log("game found: " + g.Name + " (" + g.Exe + "), pid " + g.Pid + ", Unity " + g.Unity + ", " + g.State + (g.StoreApp == "" ? "" : ", store app " + g.StoreApp) + (wanted == g.Key ? ", VR was asked for" : ""));
            if (flatAsked) { flatAsked = false; flatPid = g.Pid; } /* a game with VR of its own gets a profile only when the player injects it all the same */ bool has = File.Exists(Profiles.Of(g.Key)); if (g.Ok && !has) { string from = Shops.For(g); if (from != null) { Shops.Move(from, g); if (wanted == from) wanted = g.Key; has = true; } }
            if (has && g.Vr && g.VrGuess && Ini.For(g.Key).Get("Uni2VRVersion") != null) g.Vr = false;   // only a guess from its files, but somebody has played it with Uni2VR
            if (g.Ok && (!g.Vr || has || wanted == g.Key)) { Remember(g); has = true; } if (has) Select(g.Key);
        }
        // the profile: created the first time a game is seen
        static void Remember(Game g)
        {
            // outside Steam a game is only known by its exe: a title that is there already says more. Numbers of another shop would start the wrong program.
            Ini f = Ini.For(g.Key); string title = f.Get("GameTitle"), app = g.AppId != "" ? g.AppId : Shops.InSteam(g.Exe) ? f.Get("SteamAppId") : null, store = g.StoreApp != "" ? g.StoreApp : Store.Is(g.Exe) ? f.Get("StoreApp") : null; if (g.AppId == "" && !string.IsNullOrEmpty(title) && g.Name == Path.GetFileNameWithoutExtension(g.Exe)) g.Name = title;
            if (title == g.Name && f.Get("GameExe") == g.Exe && f.Get("SteamAppId") == app && f.Get("StoreApp") == store) return; f.Set("GameTitle", g.Name); f.Set("GameExe", g.Exe); f.Set("SteamAppId", app); f.Set("StoreApp", store); f.Save(); ProfileText.One(g.Key);
        }
        // any game by its exe, also one that is not in the list yet
        async Task StartExe(string profile = null)
        {
            string file; using (OpenFileDialog d = new OpenFileDialog { Filter = Lang.T("Programs") + " (*.exe)|*.exe", Title = Lang.T("Choose the game to start in VR") }) { if (d.ShowDialog(this) != DialogResult.OK) return; file = d.FileName; }
            Game g = await Task.Run(() => { Game n = Game.Near(file); return n == null ? null : Game.FromRunning(n.Exe) ?? n; }); if (IsDisposed) return; string name = g == null ? Path.GetFileName(file) : g.Name;
            string bad = LaunchPlan.Problem(g); Engine.Log("exe chosen: " + file + (bad == null ? "" : ": " + bad));
            if (bad != null) { waitUntil = DateTime.Now.AddSeconds(15); Show(Warn, name, bad, null, null); return; }
            if (profile != null) { if (!Give(profile, g)) return; } else if (!File.Exists(Profiles.Of(g.Key))) { string from = Shops.For(g); if (from != null) Shops.Move(from, g); }
            Remember(g); Select(g.Key); await StartVr();
        }
        // The player says or the search has found that this profile is for this game. false: there is one already and it shall stay.
        bool Give(string profile, Game g)
        {
            if (profile.Equals(g.Key, StringComparison.OrdinalIgnoreCase)) return true; if (File.Exists(Profiles.Of(g.Key)) && MessageBox.Show(this, Lang.F("The profile {0} already exists. Overwrite it?", g.Key), "Uni2VR", MessageBoxButtons.YesNo) != DialogResult.Yes) return false; Shops.Move(profile, g); return true;
        }
        // The game as it is, without VR. The automatic switch goes off with it, otherwise the next start would be in VR again.
        async Task StartFlat()
        {
            string k = Sel; if (k != null && now != null && now.Key == k) { waitUntil = DateTime.Now.AddSeconds(8); Show(Warn, now.Name, Lang.T("The game is already running. Quit it first."), null, null); return; }
            if (k != null) auto.Checked = false; await StartVr(true);
        }
#if DEV
        // ---- spoken notes (developer) ----
        void ToggleVoice()
        {
            if (voice.Running) { voice.Stop(); VoiceLabel(); return; }
            string k = now != null ? now.Key : Sel; if (k == null) { MessageBox.Show(this, "Pick a game in the list first, or start it.", "Uni2VR"); return; }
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
            rec.Text = voice.Running ? "\u25A0 " + "Stop Voice Note" + "  " + (DateTime.Now - voice.Started).ToString(@"m\:ss") : "\u25CF " + "Record Voice Note";
            rec.Danger = voice.Running; rec.Invalidate();
        }
#else
        void Recording() { } void VoiceLabel() { }
#endif
        // Starts the selected game, through Steam or Epic if it comes from there. Everything else happens when the running game is found.
        public static string Carry; string wanted = Taken(); DateTime waitUntil; static string Taken() { string k = Carry; Carry = null; return k; }
        bool searching; async Task StartVr(bool plain = false)
        {
            string k = Sel; if (k == null) { waitUntil = DateTime.Now.AddSeconds(8); Show(Warn, Lang.T("No game selected"), Lang.T("Click a game in the list below first. If it is missing, start it once normally and Uni2VR adds it."), null, null); return; } if (now != null && now.Key == k) { if (now.Pid != Engine.GamePid) { wanted = k; await Attach(true); } return; }
            // A second click while the first start is still on its way would open the game twice: both would draw into the headset, and everything is seen double. Once the game was there and has ended it may start again.
            if (k == askedKey && askedAt > foundAt && (DateTime.Now - askedAt).TotalSeconds < 20) { Engine.Log("start asked twice, the first one is still on its way: " + k); return; } askedKey = k; askedAt = DateTime.Now;
            Ini f = Ini.For(k); string exe = f.Get("GameExe"), app = f.Get("SteamAppId") ?? "", store = f.Get("StoreApp") ?? "", name = f.Get("GameTitle") ?? k;
            if (prefixGame != null && (k != prefixGame.Key || exe != prefixGame.Exe))
            {
                askedKey = null; waitUntil = DateTime.Now.AddSeconds(8); Show(Warn, prefixGame.Name, prefixGame.Exe, null, null); return;
            }
            if (prefixGame == null && (exe == null || !File.Exists(exe) && !(store != "" && Store.Is(exe) && Directory.Exists(Path.GetDirectoryName(exe)))))
            {
                Show(Fg, name, Lang.T("Searching for the game on this PC..."), null, null); waitUntil = DateTime.Now.AddSeconds(90); if (searching) return; searching = true; Game g; try { g = await Task.Run(() => Shops.Find(k)); } finally { searching = false; } if (IsDisposed) return;
                if (g == null) { askedKey = null; waitUntil = DateTime.Now.AddSeconds(60); Show(Warn, name, Lang.T("The game was not found on this PC. Choose its EXE, or start the game once yourself."), Lang.T("Choose EXE"), async () => await StartExe(k)); return; }
                Engine.Log("profile " + k + ": found at " + g.Exe); if (!Give(k, g)) { askedKey = null; waitUntil = DateTime.MinValue; Select(g.Key); return; } Remember(g); askedKey = k = g.Key; Select(k); f = Ini.For(k); exe = g.Exe; app = f.Get("SteamAppId") ?? ""; store = f.Get("StoreApp") ?? "";
            }
            if (app != "" && !Shops.InSteam(exe)) app = "";   // a number from the PC of somebody else
            // The same game once more, flat or in VR, beside a running one only causes confusion
            if (await Task.Run(() => Proc.Running(exe)) != 0) { Engine.Log("not started, it is already running: " + exe); askedKey = null; waitUntil = DateTime.Now.AddSeconds(8); Show(Warn, name, Lang.T("The game is already running. Quit it first."), null, null); return; }
            wanted = plain ? null : k; flatAsked = plain; waitUntil = DateTime.Now.AddSeconds(90); Show(Fg, name, Lang.T("Starting..."), null, null);
            try
            {
                LaunchPlan plan = await Task.Run(() => LaunchPlan.For(exe, app, store, plain, f.Get("Force11") == "1", prefixGame));
                if (plan.Url != null)
                {
                    if (app == "") waitUntil = DateTime.Now.AddSeconds(150);
                    Engine.Log((app == "" ? "start through Epic: " + exe : "start through Steam: " + app) + (plain ? " (flat)" : ""));
                    Open(plan.Url); return;
                }
                Game g = plan.Player; int pid;
                string bad = plan.Error ?? await Task.Run(() => Engine.Launch(g, plain ? "" : Engine.Args(g), out pid, -1, plain));
                if (bad != null) { askedKey = null; waitUntil = DateTime.Now.AddSeconds(15); Show(Warn, name, bad, null, null); }
            }
            catch (System.ComponentModel.Win32Exception e) { askedKey = null; waitUntil = DateTime.Now.AddSeconds(15); Show(Warn, name, Lang.T("Start failed:") + " " + e.Message, null, null); }
        }
        // A launcher with administrator rights hands them to its games, and Windows then lets only programs with the same rights in.
        void Failed(Game g)
        {
            if (prefixGame != null || error != Engine.NoAccess || Engine.Admin) Show(Warn, g.Name, error, Lang.T("Try Again"), async () => await Attach());
            else Show(Warn, g.Name, Lang.T("The game runs as administrator. Uni2VR needs the same rights to get in."), Lang.T("Start as Administrator"), () =>
            {
                try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--admin \"" + g.Key + "\"") { UseShellExecute = true, Verb = "runas" }); Engine.Log("starting again as administrator for " + g.Key); Close(); }
                catch (System.ComponentModel.Win32Exception e) { Engine.Log("no administrator rights: " + e.Message); }
            });
        }
        // running: the player asked for it in the middle of a running game
        async Task Attach(bool running = false)
        {
            Game g = now; if (g == null) return;
            if (prefixGame != null && !g.Ok) { Show(Warn, g.Name, LaunchPlan.Problem(g), null, null); return; }
            bool mine = !busy; busy = true;
            try
            {
                Remember(g); Select(g.Key);
                // Unity 4 and 5 need their arguments from the start, newer ones only if they turn out to draw with Direct3D 12
                if ((g.Unity.StartsWith("4.") || g.Unity.StartsWith("5.") || g.Unity.StartsWith("2017.")) && !Engine.Fits(g)) { await Restart(Engine.Args(g), "draws in a way that fits VR", false, running); return; }
                ProfileText.Versions(g); Show(Fg, g.Name, Lang.T("Loading Uni2VR..."), null, null); error = await Task.Run(() => Engine.Inject(g, g.Pid)); if (error != null) Failed(g);
            }
            finally { if (mine) busy = false; }
        }
        // A freshly started game is restarted at once; one that has been running for a while may hold unsaved progress, so the player decides.
        // Somebody who injects into a running game is asked in any case: a game that vanishes without a word looks like a crash (DeadCore).
        int gpuAsked, askPid;
        async Task Restart(string add, string why, bool asked = false, bool ask = false)
        {
            Game g = now; if (g == null) return; if (!asked && (ask || (DateTime.Now - Proc.Started(g.Pid)).TotalSeconds > 45)) { askPid = g.Pid; Show(Warn, g.Name, Lang.F("The game must restart once so it {0}. Unsaved progress is lost.", Lang.T(why)), Lang.T("Restart Game"), async () => await Restart(add, why, true)); return; }
            Show(Fg, g.Name, Lang.F("The game restarts once so it {0}...", Lang.T(why)), null, null); Engine.Log("restart: " + why); if (watch != IntPtr.Zero) { Proc.EndOf(watch); watch = IntPtr.Zero; } wanted = g.Key; waitUntil = DateTime.Now.AddSeconds(90); string e = await Task.Run(() => Engine.Restart(g, add)); now = null; if (e != null) Show(Warn, g.Name, e, null, null);
        }

        // ---- profiles ----
        string Sel { get { return list.Selected; } }
        void Select(string key) { Fill(); list.Pick(key); LoadOptions(); }
        void Fill()
        {
            Profiles.Tidy(); Profiles.Upgrade(now == null ? null : now.Key); ProfileText.Spread(now == null ? null : now.Key); List<FileInfo> f = Profiles.All(); string run = now == null ? "" : now.Key, state = run + "|" + File.GetLastWriteTime(Path.Combine(Engine.Root, "library.ini")).Ticks + "|" + string.Join("|", f.Select(x => x.Name + x.LastWriteTime.Ticks)); if (state == listed) return; listed = state; ProfileText.All(run == "" ? null : run);
            string keep = Sel; list.Rows.Clear(); list.Rows.Add(new Entry { Key = null, Title = list.AllGames });
            foreach (FileInfo x in f) { string k = Path.GetFileNameWithoutExtension(x.Name); list.Rows.Add(new Entry { Key = k, Title = new Ini(x.FullName).Get("GameTitle") ?? k, File = x.Name, Fav = Library.Fav(k), Issues = Library.Issues(k), Runs = Library.Runs(k), Changed = x.LastWriteTime, Running = now != null && k == run }); }
            list.Pick(keep); LoadOptions();
        }
        void Import() { using (OpenFileDialog d = new OpenFileDialog { Filter = Lang.T("Uni2VR profile") + " (*.ini)|*.ini", Multiselect = true, Title = Lang.T("Import Profiles") }) if (d.ShowDialog(this) == DialogResult.OK) ImportFiles(d.FileNames); }
        void ImportFiles(string[] files)
        {
            bool done = false; foreach (string s in files)
            {
                string made = Profiles.VersionOf(s), file = Path.GetFileName(s); if (string.Equals(Path.GetFullPath(s), Profiles.Of(Path.GetFileNameWithoutExtension(s)), StringComparison.OrdinalIgnoreCase)) continue;
                if (made == null) { MessageBox.Show(this, Lang.F("{0} is not a Uni2VR profile.", file), "Uni2VR", MessageBoxButtons.OK, MessageBoxIcon.Warning); continue; }
                if (Profiles.Newer(s, made) &&   /* earlier ones are brought to the format of this version */
                     MessageBox.Show(this, Lang.F("{0} was made with Uni2VR {1}, this is {2}. Some settings may be missing or act differently. Import it anyway?", file, Options.NameOf(made), Options.Named), "Uni2VR", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) continue;
                string key = Shops.Target(s); if (File.Exists(Profiles.Of(key)) && MessageBox.Show(this, Lang.F("The profile {0} already exists. Overwrite it?", key), "Uni2VR", MessageBoxButtons.YesNo) != DialogResult.Yes) continue; Shops.Take(s, key); done = true;
            }
            Fill(); if (done && now == null) { waitUntil = DateTime.Now.AddSeconds(30); Show(Fg, Lang.T("Profile imported"), Lang.T("The game itself has to be installed, no matter from which store. Then choose it in the list and press Start in VR."), null, null); }
        }
        void Export() { string k = Sel; if (k == null) return; using (SaveFileDialog d = new SaveFileDialog { Filter = Lang.T("Uni2VR profile") + " (*.ini)|*.ini", FileName = k + ".ini", Title = Lang.T("Export Profile (keep the file name)") }) if (d.ShowDialog(this) == DialogResult.OK) File.WriteAllLines(d.FileName, Shops.Share(Profiles.Of(k))); }
        void Remove() { string k = Sel; if (k == null || MessageBox.Show(this, Lang.F("Delete the profile {0}? The defaults then apply to the game again.", Ini.For(k).Get("GameTitle") ?? k), "Uni2VR", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return; Profiles.Delete(k); Fill(); }

        void LoadOptions() { if (loading || profile == null) return; profile.Load(); auto.Checked = Ini.Global.Get("AutoAttach") != "0"; exp.Enabled = del.Enabled = Sel != null; vr.Enabled = flat.Enabled = Sel != null && (prefixGame == null || Sel == prefixGame.Key); }
        // status lines of the game, written in English: shown in the chosen language
        static string Status(string st) { const string va = "VR active ("; if (st.StartsWith(va) && st.EndsWith(" per eye)")) return Lang.F("VR active ({0} per eye)", st.Substring(va.Length, st.Length - va.Length - 9)); return Lang.T(st); }
        public static bool Again;
        // {name of an option}: shown as it is called in the language of the window
        const string Tips = "Tips\n• The controls do not respond: change \"{Input Device}\" or \"{Game Type}\" on the \"{Controls}\" page.\n• Re-center at the press of a button: press End on the keyboard, or use your headset's own recenter button.\n• You slowly slide out of the middle while playing: Uni2VR brings you back gently by itself, while the view moves anyway.\n• Aiming or turning feels wrong: \"{Recalibrate}\" in the title bar of the menu in the game.\n• The crosshair overshoots or trembles: lower \"{Pointer Speed}\".\n• HUD or menus sit in the wrong place: change \"{Y Height}\", \"{Size}\" and \"{Z Distance}\" under HUD.\n• The world looks too large or too small: change \"{World Scale}\".\n• The picture is too dark: check the brightness or gamma in the game's own settings first, then lower \"{Contrast}\".\n• Odd effects: check the graphics settings in the game first, then try out \"{Effects}\".\n• The game stops responding once another window is in front: switch on \"{Keep Game in Foreground}\".\n• An old game (made before Unity 2018) stays black: switch on \"{D3D Compatibility}\", it forces Direct3D 11. If fog, water or colors are wrong then, switch it off again. Restart the game each time. Newer games use Direct3D 11 by default.";
        static string Names(string t) { return System.Text.RegularExpressions.Regex.Replace(t, @"\{(.+?)\}", m => Lang.T(m.Groups[1].Value)); }
        const string HelpFirst = "First start\nConnect the headset, start Uni2VR and then the game as usual, from Steam, a launcher or a shortcut. With \"{Auto Switch to VR}\" on, Uni2VR recognizes it and adds it to the list. If it does not, add the game with \"{Choose EXE}\".\nYou can play with the Touch controllers, a gamepad, or keyboard and mouse.";
        const string HelpPadMenu = "Menu in game with a gamepad\nBoth sticks (L3 + R3) held for 0.3 seconds = open and close\nD-Pad = move the selection and the sliders\nA = select, B = close\nLB/RB = change the page\nRight stick = scroll";
        const string HelpProfiles = "Profiles\nEvery game has its own profile with all settings. \"{Export}\" saves it as a file, \"{Import}\" takes one from others. The game itself has to be installed.";
        const string HelpSpeed = "Performance\nSwitch on \"{Show FPS}\": it also shows how busy CPU and GPU are. The one that slows the game down turns orange.\n• GPU: switch on \"{Skip Unseen Edge}\", \"{Foveated Rendering}\" (NVIDIA only) or \"{Dynamic Resolution}\", or lower \"{Resolution Scale}\".\n• CPU: switch on \"{Occlusion Culling}\" and reduce \"{Shadows}\".\n• Expensive: \"{Fix Clipping Objects}\", and \"{View Distance}\" or \"{Resolution Scale}\" above 100 %.\n• Lower graphics settings in the game help too.\n• Still not smooth? The free program OFXR-Bridge adds extra frames in between. Start it before the game and turn off the frame interpolation of your VR software (ASW, SSW, Motion Smoothing). It is a beta and not part of Uni2VR:\nhttps://github.com/tig3rmast3r/OFXR-Bridge";
        const string HelpWorse = "It does not get better?\nTick the matching points under \"{Diagnosis}\" and rate the game. They are saved in the profile. If you share it, others see what does not work yet.";
        const string HelpLimits = "The limits\nUni2VR cannot replace a game that was built for VR. Forced camera moves can still make you feel sick. Glitches and crashes happen, so save often.";
        /* the website: button at the top of the help, first link at its end */
        public const string Site = "https://www.uni2vr.workers.dev";
        const string Help = "Settings in game\nHold both sticks pressed for 0.3 seconds, or press Ins on the keyboard: the menu then also appears on the monitor and works with the mouse. Everything applies at once and is saved per game. Changes in this window also apply to the running game.\n\nKeyboard in game\nIns = open menu\nDel = close menu\nEnd = recenter\n\nTouch controllers\nSticks, triggers, A/B/X/Y like an Xbox pad, grips = LB/RB\nMenu button short = Start\nMenu button held for 0.3 seconds = Back (Xbox)\n\nIn menus: the main hand controller is the mouse, trigger = click, Xbox B = back (X on the controller), also closes inventory and map\n\nIn first person: the main hand aims, right/left trigger = fire/aim, right stick turns\n\nIn third person: hold the left trigger, then the hand aims";
    }
}
