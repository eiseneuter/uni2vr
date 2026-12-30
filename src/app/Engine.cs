using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace GUVR.App
{
    // Unpacks the embedded parts, starts games and loads GUVR into the running process. Game folders are never touched.
    static class Engine
    {
        public static readonly string Root = Environment.GetEnvironmentVariable("UNI2VR_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Uni2VR"); static string bin;   /* UNI2VR_DATA: another data folder, for tests */
        static MemoryMappedFile map; static MemoryMappedViewAccessor view;

        public static void Init()
        {
            Assembly a = Assembly.GetExecutingAssembly(); string id; using (SHA1 h = SHA1.Create()) using (FileStream f = File.OpenRead(a.Location)) id = BitConverter.ToString(h.ComputeHash(f), 0, 5).Replace("-", "");
            Migrate(); bin = Path.Combine(Root, "bin", id); foreach (string d in new[] { "logs", "games", "rules" }) Directory.CreateDirectory(Path.Combine(Root, d));
            Unpack(); int me = Process.GetCurrentProcess().Id; bool other = Process.GetProcesses().Any(p => p.Id != me && (p.ProcessName.TrimStart('_').StartsWith("Uni2VR", StringComparison.OrdinalIgnoreCase) || p.ProcessName.TrimStart('_').StartsWith("Uni2VR", StringComparison.OrdinalIgnoreCase)));
            if (!other) foreach (string old in Directory.GetDirectories(Path.Combine(Root, "bin"))) if (!old.EndsWith(id)) try { Directory.Delete(old, true); } catch (Exception) { }   // still used by a running game
            map = MemoryMappedFile.CreateOrOpen("Local\\GUVR_Shared" + (Environment.GetEnvironmentVariable("UNI2VR_DATA") != null ? "_Test" : ""), 792); view = map.CreateViewAccessor(0, 792);
            byte[] r = new byte[520]; Encoding.Unicode.GetBytes(Root, 0, Root.Length, r, 0); view.WriteArray(268, r, 0, r.Length); view.Write(0, 0x52565547u);
        }
        // Until v1.16 the program was called GUVR: its settings, profiles and notes move along once.
        static void Migrate()
        {
            string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GUVR"); if (Directory.Exists(Root) || !Directory.Exists(old)) return;
            try { Directory.Move(old, Root); return; } catch (Exception) { }   // a running game still holds files in bin: copy what matters instead
            foreach (string d in new[] { "games", "rules", "notes" }) { string from = Path.Combine(old, d); if (!Directory.Exists(from)) continue; foreach (string f in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) { string to = Path.Combine(Root, d, f.Substring(from.Length + 1)); Directory.CreateDirectory(Path.GetDirectoryName(to)); try { File.Copy(f, to, false); } catch (Exception) { } } }
            foreach (string f in new[] { "settings.ini", "library.ini" }) { string from = Path.Combine(old, f); Directory.CreateDirectory(Root); if (File.Exists(from)) try { File.Copy(from, Path.Combine(Root, f), false); } catch (Exception) { } }
        }
        // Puts the embedded parts in place. Again before every start: another version of GUVR or a virus scanner may have removed them meanwhile.
        static void Unpack()
        {
            Assembly a = Assembly.GetExecutingAssembly(); foreach (string n in a.GetManifestResourceNames())
            {
                if (n.StartsWith("bin/GUVR.")) { Write(a, n, Path.Combine(bin, "x64", n.Substring(4))); Write(a, n, Path.Combine(bin, "x86", n.Substring(4))); }
                else if (n.StartsWith("bin/")) Write(a, n, Path.Combine(bin, n.Substring(4).Replace('/', '\\'))); else if (n.StartsWith("rules/") || n.StartsWith("licenses/")) Write(a, n, Path.Combine(Root, n.Replace('/', '\\')));
            }
        }
        static void Write(Assembly a, string res, string file)
        {
            byte[] d; using (Stream s = a.GetManifestResourceStream(res)) using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); d = m.ToArray(); }
            Directory.CreateDirectory(Path.GetDirectoryName(file)); if (File.Exists(file) && File.ReadAllBytes(file).SequenceEqual(d)) return; File.WriteAllBytes(file, d);
        }
        public static string NoAccess { get { return Lang.T("No access to the game."); } }
        public static bool Admin { get { using (System.Security.Principal.WindowsIdentity i = System.Security.Principal.WindowsIdentity.GetCurrent()) return new System.Security.Principal.WindowsPrincipal(i).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); } }
        // Keys the mod held for the player when the game ended: nobody else would let them go, Windows keeps them pressed for every other program.
        static MemoryMappedFile held; static int heldPid; [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra); [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra); [DllImport("user32.dll")] static extern uint MapVirtualKey(uint c, uint how);
        public static void Hold(int pid) { if (held != null && heldPid == pid) return; if (held != null) LetGo(); try { held = MemoryMappedFile.OpenExisting("Local\\Uni2VR_Held_" + pid); heldPid = pid; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        public static void LetGo()
        {
            if (held == null) return; byte[] b = new byte[520]; try { using (MemoryMappedViewAccessor v = held.CreateViewAccessor(0, 520, MemoryMappedFileAccess.Read)) v.ReadArray(0, b, 0, 520); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } held.Dispose(); held = null; int n = 0;
            for (int k = 1; k < 512; k++) if (b[k] != 0) { n++; int vk = k & 255; bool ext = k > 255 || vk >= 0x21 && vk <= 0x2E || vk == 0xA3 || vk == 0xA5 || vk == 0x6F; keybd_event((byte)vk, (byte)MapVirtualKey((uint)vk, 0), 2u | (ext ? 1u : 0), UIntPtr.Zero); }
            uint[] up = { 4, 0x10, 0x40, 0x100, 0x100 }; for (int i = 0; i < 5; i++) if (b[512 + i] != 0) { n++; mouse_event(up[i], 0, 0, i == 3 ? 1u : i == 4 ? 2u : 0, UIntPtr.Zero); } if (n > 0) Log("the game ended with " + n + " keys held, let go");
        }
        public static int GamePid { get { return view.ReadInt32(8); } }
        public static string Status { get { byte[] b = new byte[256]; view.ReadArray(12, b, 0, 256); int n = Array.IndexOf(b, (byte)0); return Encoding.UTF8.GetString(b, 0, n < 0 ? 256 : n); } }

        // Every game keeps the graphics interface it was made for: many Unity 4 games start with Direct3D 11 as well, but their own shaders then draw fog, water or colours wrong (The Wild Eternal, even without VR).
        // From 2018 on there is no Direct3D 9 any more, and Direct3D 11 stays the default unless Dx12=1. Dx9=0 in the profile forces 11 for an old game.
        // Unity 4 draws in a thread of its own, which is worth half as many pictures again. Only with Direct3D 11 that thread waits for the window and the window for that thread when a game switches to fullscreen: frozen for good (The Guest, when loading).
        // Windows has no Direct3D 9 at all while no monitor hangs on the graphics card (switched off, remote picture only): old games end with "Failed to initialize player", but most of them can do 11 as well.
        [DllImport("d3d9.dll")] static extern IntPtr Direct3DCreate9(uint version); delegate int Caps9(IntPtr self, uint adapter, int type, IntPtr caps); delegate uint Release9(IntPtr self); static bool has9 = true; static DateTime asked9;
        static bool Has9()
        {
            if ((DateTime.Now - asked9).TotalSeconds < 5) return has9; asked9 = DateTime.Now; has9 = true; IntPtr o = IntPtr.Zero, m = IntPtr.Zero;
            try { o = Direct3DCreate9(32); if (o == IntPtr.Zero) return has9; m = Marshal.AllocHGlobal(1024); IntPtr t = Marshal.ReadIntPtr(o); has9 = ((Caps9)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(t, 14 * IntPtr.Size), typeof(Caps9)))(o, 0, 1, m) >= 0; ((Release9)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(t, 2 * IntPtr.Size), typeof(Release9)))(o); }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { } finally { if (m != IntPtr.Zero) Marshal.FreeHGlobal(m); } return has9;
        }
        public static bool Use12(Game g) { return Newer(g) && (Ini.For(g.Key).Get("Dx12") ?? Ini.Global.Get("Dx12")) == "1"; }
        public static string Args(Game g) { int major; if (!int.TryParse(g.Unity.Split('.')[0], out major)) return ""; return major >= 2018 ? (Use12(g) ? "-force-d3d12" : "-force-d3d11") : major < 2018 && ((Ini.For(g.Key).Get("Dx9") ?? Ini.Global.Get("Dx9")) == "0" || !Has9()) ? major < 5 ? "-force-d3d11 -force-gfx-direct" : "-force-d3d11" : ""; }
        // Unity 4 draws with Direct3D 9, that is known without trying. Unity 5 games say so when they do.
        public static bool Fits(Game g) { if (g.Unity.StartsWith("4.") && Args(g) == "" && !Early.Contains(g.Pid)) return false; string line = Proc.CommandLine(g.Pid); return Args(g).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(line.Contains); }
        // Newer games draw with Direct3D 12 if they like, which only shows once they run. Force11=1 is noted in the profile as soon as such a game has worked with 11, then it gets 11 from the first start on.
        public static bool Newer(Game g) { int major; return int.TryParse(g.Unity.Split('.')[0], out major) && major >= 2018; }
        // It crashed soon after its start, before the picture was in VR, and nobody had asked for Direct3D 11: that may help. Ended by the player or the task manager is no crash.
        public static bool Crashed(int code) { uint c = unchecked((uint)code); return c >= 0xC0000000 && c < 0xCF000000 && c != 0xC000013A; }
        public static bool Try11(Game g, string line, int code, double seconds, string status) { return Newer(g) && !Use12(g) && Crashed(code) && seconds < 90 && !line.Contains("-force-d3d11") && !status.StartsWith("Active") && !status.StartsWith("VR active"); }
        // Ends the game and starts it again with other graphics arguments. Returns an error text or null.
        public static string Restart(Game g, string add, string line = null)
        {
            string old = (line ?? Proc.CommandLine(g.Pid)).Trim(); int q = old.StartsWith("\"") ? old.IndexOf('"', 1) + 1 : old.IndexOf(' '); string args = q > 0 && q < old.Length ? old.Substring(q).Trim() : ""; args = args.Replace("-force-d3d12", "").Replace("-force-d3d11", "").Replace("-force-gfx-direct", "");
            try { using (Process p = Process.GetProcessById(g.Pid)) { p.Kill(); if (!p.WaitForExit(10000)) return Lang.T("The game cannot be ended."); } } catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { } catch (System.ComponentModel.Win32Exception e) { return Lang.T("The game cannot be ended:") + " " + e.Message; }
            int pid; return Launch(g, (args + " " + add).Trim(), out pid);
        }
        // Old Unity versions may draw with Direct3D 9. There GUVR has to be inside before the game creates its graphics: the game is started, stands still, takes GUVR in and then runs.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct StartInfo { public int cb; public string a, b, c; public int x, y, w, h, cx, cy, fill, flags; public short show, n; public IntPtr r, i, o, e; }
        [StructLayout(LayoutKind.Sequential)] struct ProcInfo { public IntPtr process, thread; public int pid, tid; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string exe, StringBuilder line, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref StartInfo si, out ProcInfo pi);
        [DllImport("kernel32.dll")] static extern uint ResumeThread(IntPtr t); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        public static readonly HashSet<int> Early = new HashSet<int>();
        // One copy of a game at a time, whoever asks: two starts at the same moment (also from two windows of this program) wait for each other, and the second one finds the game running.
        public static string Launch(Game g, string args, out int pid, int simulate = -1, bool flat = false)
        {
            pid = 0; using (System.Threading.Mutex m = new System.Threading.Mutex(false, "Local\\Uni2VR_Start"))
            {
                bool mine; try { mine = m.WaitOne(30000); } catch (System.Threading.AbandonedMutexException) { mine = true; }
                try { if (Proc.Running(g.Exe) != 0) { Log("not started, it is already running: " + g.Exe); return Lang.T("The game is already running. Quit it first."); } return LaunchNow(g, args, out pid, simulate, flat); } finally { if (mine) m.ReleaseMutex(); }
            }
        }
        static string LaunchNow(Game g, string args, out int pid, int simulate, bool flat)
        {
            if (g.StoreApp != "") { Log("start of the store app " + g.StoreApp + " " + args); return Store.Start(g.StoreApp, args, out pid); }
            Log("start" + (flat ? " (flat)" : "") + ": " + g.Exe + " " + System.Text.RegularExpressions.Regex.Replace(args, "(?i)((?:auth|epic|user|account|token|pass|ticket|login)[^\\s=\"]*=)(\"[^\"]*\"|\\S+)", "$1..."));
            pid = 0; int major; bool early = !flat && int.TryParse(g.Unity.Split('.')[0], out major) && major < 2018 /* the last with Direct3D 9 is 2017.2 */ && !args.Contains("-force-d3d11"); string dir = Path.GetDirectoryName(g.Exe);
            string[] names = { "SteamAppId", "SteamGameId" }, old = names.Select(Environment.GetEnvironmentVariable).ToArray(); if (g.AppId != "") foreach (string n in names) Environment.SetEnvironmentVariable(n, g.AppId);
            try
            {
                StartInfo s = new StartInfo { cb = Marshal.SizeOf(typeof(StartInfo)) }; ProcInfo p; if (!CreateProcess(g.Exe, new StringBuilder("\"" + g.Exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false, early ? 4u : 0u, IntPtr.Zero, dir, ref s, out p)) return Lang.T("Start failed:") + " " + new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message;
                pid = p.pid; string err = null; if (early) { view.Write(788, 1); err = Inject(g, pid, simulate); for (int i = 0; err == null && view.ReadInt32(788) != 0 && i < 100; i++) System.Threading.Thread.Sleep(50); view.Write(788, 0); Early.Add(pid); ResumeThread(p.thread); }
                CloseHandle(p.thread); CloseHandle(p.process); return err;
            }
            finally { for (int i = 0; i < 2; i++) Environment.SetEnvironmentVariable(names[i], old[i]); }
        }
        // PCs with two graphics chips: the Windows setting "Grafikleistung" of one program, 2 = the fast one. False if it is already set.
        public static bool FastGpu(string exe)
        {
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
            {
                string old = k.GetValue(exe) as string ?? ""; if (old.Contains("GpuPreference=2;")) return false;
                k.SetValue(exe, "GpuPreference=2;" + string.Concat(old.Split(';').Where(x => x != "" && !x.StartsWith("GpuPreference=")).Select(x => x + ";"))); return true;
            }
        }
        // returns an error text or null
        public static int Simulate; // GUVR.exe --sim: the normal window, but games run without a headset, for tests
        // "Start in VR" and the search for running games may find the same game at the same moment. A second attach would only wipe the connection to it: the window then knew nothing about the game any more.
        static readonly object gate = new object(); static string attached = "";
        public static string Inject(Game g, int pid, int simulate = -1) { lock (gate) { string id = pid + " " + Proc.Started(pid).Ticks; if (attached == id && GamePid == pid) return null; string bad = InjectNow(g, pid, simulate); if (bad == null) { attached = id; for (int i = 0; GamePid != pid && i < 40; i++) System.Threading.Thread.Sleep(50); } return bad; } }
        static string InjectNow(Game g, int pid, int simulate)
        {
            if (!g.Ok) return g.AntiCheat ? Lang.T("The game has anti-cheat protection. Uni2VR stays out so your account does not get banned.") : Lang.T(Game.Unsupported32);
            if (simulate < 0) simulate = Simulate;
            string oldVersion = Path.Combine(Path.GetDirectoryName(g.Exe), "GUVR", "GUVR.Managed.dll"); if (File.Exists(oldVersion)) return Lang.T("The game folder still holds the old GUVR version (version.dll and folder GUVR). Please remove them.");
            view.Write(4, simulate); view.Write(8, 0); view.WriteArray(12, new byte[256], 0, 256); string d = Path.Combine(bin, g.X64 ? "x64" : "x86");
            try { Unpack(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { if (!File.Exists(Path.Combine(d, "guvr_loader.dll"))) return Lang.T("Uni2VR cannot unpack its files:") + " " + e.Message; }
            string dll = Path.Combine(d, "guvr_loader.dll"); int code; try { code = g.X64 ? Attach64(pid, dll) : Attach32(d, pid, dll); } catch (System.ComponentModel.Win32Exception e) { Log("attach: " + e.Message); return Lang.T("Attaching not possible (antivirus?):") + " " + e.Message; }
            Log("attach to " + g.Key + ", pid " + pid + ", Unity " + g.Unity + (g.X64 ? ", 64" : ", 32") + " bit" + (g.Il2Cpp ? ", IL2CPP" : ", Mono") + ": " + (code == 0 ? "ok" : "code " + code));
            switch (code) { case 0: return null; case -1: return Lang.T("Attaching takes too long"); case 2: return NoAccess; case 7: return Lang.T("The game did not load Uni2VR (antivirus?)"); default: return Lang.T("Attaching failed, code") + " " + code; }
        }
        // Windows loads a DLL into another process only from a process of the same bitness: 64-bit games from here, 32-bit games need a small helper program (src\inject). Same codes in both.
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid); [DllImport("kernel32.dll")] static extern IntPtr VirtualAllocEx(IntPtr p, IntPtr at, IntPtr size, int type, int protect); [DllImport("kernel32.dll")] static extern bool VirtualFreeEx(IntPtr p, IntPtr at, IntPtr size, int type);
        [DllImport("kernel32.dll")] static extern bool WriteProcessMemory(IntPtr p, IntPtr at, byte[] b, IntPtr size, IntPtr written); [DllImport("kernel32.dll")] static extern IntPtr CreateRemoteThread(IntPtr p, IntPtr sec, IntPtr stack, IntPtr start, IntPtr arg, int flags, IntPtr id); [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms); [DllImport("kernel32.dll")] static extern bool GetExitCodeThread(IntPtr h, out int code);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n); [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr m, string n);
        static int Attach64(int pid, string dll)
        {
            IntPtr p = OpenProcess(0x0002 | 0x0400 | 0x0008 | 0x0020 | 0x0010, false, pid); if (p == IntPtr.Zero) return 2; IntPtr m = IntPtr.Zero, t = IntPtr.Zero; bool done = true;
            try
            {
                if (!Proc.Is64(p)) return 3; byte[] b = Encoding.Unicode.GetBytes(dll + "\0"); m = VirtualAllocEx(p, IntPtr.Zero, (IntPtr)b.Length, 0x3000, 4); if (m == IntPtr.Zero || !WriteProcessMemory(p, m, b, (IntPtr)b.Length, IntPtr.Zero)) return 4;
                t = CreateRemoteThread(p, IntPtr.Zero, IntPtr.Zero, GetProcAddress(GetModuleHandle("kernel32.dll"), "LoadLibraryW"), m, 0, IntPtr.Zero); if (t == IntPtr.Zero) return 5;
                if (WaitForSingleObject(t, 15000) != 0) { done = false; return 6; } int r; GetExitCodeThread(t, out r); return r != 0 ? 0 : 7;
            }
            finally { if (m != IntPtr.Zero && done) VirtualFreeEx(p, m, IntPtr.Zero, 0x8000); if (t != IntPtr.Zero) CloseHandle(t); CloseHandle(p); }
        }
        static int Attach32(string d, int pid, string dll) { using (Process p = Process.Start(new ProcessStartInfo(Path.Combine(d, "Uni2VR.Attach32.exe"), pid + " \"" + dll + "\"") { UseShellExecute = false, CreateNoWindow = true })) return p.WaitForExit(20000) ? p.ExitCode : -1; }

        // logs\app.log: what this window does and sees. Kept small: beyond half a megabyte the older half goes.
        static readonly object logLock = new object(); public static void Log(string s)
        {
            lock (logLock) try { string f = Path.Combine(Root, "logs", "app.log"); FileInfo i = new FileInfo(f); if (i.Exists && i.Length > 500000) { string t = File.ReadAllText(f); File.WriteAllText(f, t.Substring(t.IndexOf('\n', t.Length / 2) + 1)); } File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + s + "\r\n"); } catch (Exception) { }
        }
    }

    // settings.ini = all games, games\<title>\<exe>.ini = one game (see Profiles)
    class Ini
    {
        readonly string file; readonly List<string> lines = new List<string>(); public Ini(string f) { file = f; if (File.Exists(f)) lines.AddRange(File.ReadAllLines(f)); }
        // settings of the player: brought to the format of this version, on disk with the next Save
        public bool Old { get; private set; }
        public static Ini Settings(string f) { Ini i = new Ini(f); if (i.lines.Count == 0) i.lines.Add(Formats.Key + "=" + Formats.Now); else i.Old = Formats.Upgrade(i.lines); return i; }
        public string[] Lines { get { return lines.ToArray(); } }
        public string Get(string k) { string l = lines.LastOrDefault(x => x.TrimStart().StartsWith(k + "=", StringComparison.OrdinalIgnoreCase)); if (l == null) return null; return l.Substring(l.IndexOf('=') + 1).Trim(); }
        public void Set(string k, string v) { lines.RemoveAll(x => x.TrimStart().StartsWith(k + "=", StringComparison.OrdinalIgnoreCase)); if (v != null) lines.Add(k + "=" + v); }
        public void Save() { if (Old) { Profiles.Keep(file); Old = false; } Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllLines(file, lines); }
        public static Ini Global { get { return Settings(Path.Combine(Engine.Root, "settings.ini")); } }
        public static Ini For(string key) { return Profiles.For(key); }
    }
}
