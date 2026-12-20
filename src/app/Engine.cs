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
        public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Uni2VR"); static string bin;
        static MemoryMappedFile map; static MemoryMappedViewAccessor view;

        public static void Init()
        {
            Assembly a = Assembly.GetExecutingAssembly(); string id; using (SHA1 h = SHA1.Create()) using (FileStream f = File.OpenRead(a.Location)) id = BitConverter.ToString(h.ComputeHash(f), 0, 5).Replace("-", "");
            Migrate(); bin = Path.Combine(Root, "bin", id); foreach (string d in new[] { "logs", "games", "rules" }) Directory.CreateDirectory(Path.Combine(Root, d));
            Unpack(); int me = Process.GetCurrentProcess().Id; bool other = Process.GetProcesses().Any(p => p.Id != me && (p.ProcessName.TrimStart('_').StartsWith("Uni2VR", StringComparison.OrdinalIgnoreCase) || p.ProcessName.TrimStart('_').StartsWith("Uni2VR", StringComparison.OrdinalIgnoreCase)));
            if (!other) foreach (string old in Directory.GetDirectories(Path.Combine(Root, "bin"))) if (!old.EndsWith(id)) try { Directory.Delete(old, true); } catch (Exception) { }   // still used by a running game
            map = MemoryMappedFile.CreateOrOpen("Local\\GUVR_Shared", 792); view = map.CreateViewAccessor(0, 792);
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
                else if (n.StartsWith("bin/")) Write(a, n, Path.Combine(bin, n.Substring(4).Replace('/', '\\'))); else if (n.StartsWith("rules/")) Write(a, n, Path.Combine(Root, n.Replace('/', '\\')));
            }
        }
        static void Write(Assembly a, string res, string file)
        {
            byte[] d; using (Stream s = a.GetManifestResourceStream(res)) using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); d = m.ToArray(); }
            Directory.CreateDirectory(Path.GetDirectoryName(file)); if (File.Exists(file) && File.ReadAllBytes(file).SequenceEqual(d)) return; File.WriteAllBytes(file, d);
        }
        public static int GamePid { get { return view.ReadInt32(8); } }
        public static string Status { get { byte[] b = new byte[256]; view.ReadArray(12, b, 0, 256); int n = Array.IndexOf(b, (byte)0); return Encoding.UTF8.GetString(b, 0, n < 0 ? 256 : n); } }

        // Every game keeps the graphics interface it was made for: many Unity 4 games start with Direct3D 11 as well, but their own shaders then draw fog, water or colours wrong (The Wild Eternal, even without VR).
        // From 2018 on there is no Direct3D 9 any more, and games that would use Direct3D 12 get 11. Dx9=0 in the profile forces 11 for an old game.
        // Unity 4 draws in a thread of its own, which is worth half as many pictures again. Only with Direct3D 11 that thread waits for the window and the window for that thread when a game switches to fullscreen: frozen for good (The Guest, when loading).
        // Windows has no Direct3D 9 at all while no monitor hangs on the graphics card (switched off, remote picture only): old games end with "Failed to initialize player", but most of them can do 11 as well.
        [DllImport("d3d9.dll")] static extern IntPtr Direct3DCreate9(uint version); delegate int Caps9(IntPtr self, uint adapter, int type, IntPtr caps); delegate uint Release9(IntPtr self); static bool has9 = true; static DateTime asked9;
        static bool Has9()
        {
            if ((DateTime.Now - asked9).TotalSeconds < 5) return has9; asked9 = DateTime.Now; has9 = true; IntPtr o = IntPtr.Zero, m = IntPtr.Zero;
            try { o = Direct3DCreate9(32); if (o == IntPtr.Zero) return has9; m = Marshal.AllocHGlobal(1024); IntPtr t = Marshal.ReadIntPtr(o); has9 = ((Caps9)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(t, 14 * IntPtr.Size), typeof(Caps9)))(o, 0, 1, m) >= 0; ((Release9)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(t, 2 * IntPtr.Size), typeof(Release9)))(o); }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { } finally { if (m != IntPtr.Zero) Marshal.FreeHGlobal(m); } return has9;
        }
        public static string Args(Game g) { int major; if (!int.TryParse(g.Unity.Split('.')[0], out major)) return ""; return major >= 2018 ? "-force-d3d11" : major < 2018 && ((Ini.For(g.Key).Get("Dx9") ?? Ini.Global.Get("Dx9")) == "0" || !Has9()) ? major < 5 ? "-force-d3d11 -force-gfx-direct" : "-force-d3d11" : ""; }
        // Unity 4 draws with Direct3D 9, that is known without trying. Unity 5 games say so when they do.
        public static bool Fits(Game g) { if (g.Unity.StartsWith("4.") && Args(g) == "" && !Early.Contains(g.Pid)) return false; string line = Proc.CommandLine(g.Pid); return Args(g).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(line.Contains); }
        // Ends the game and starts it again with other graphics arguments. Returns an error text or null.
        public static string Restart(Game g, string add)
        {
            string old = Proc.CommandLine(g.Pid).Trim(); int q = old.StartsWith("\"") ? old.IndexOf('"', 1) + 1 : old.IndexOf(' '); string args = q > 0 && q < old.Length ? old.Substring(q).Trim() : ""; args = args.Replace("-force-d3d11", "").Replace("-force-gfx-direct", "");
            try { using (Process p = Process.GetProcessById(g.Pid)) { p.Kill(); if (!p.WaitForExit(10000)) return Lang.T("The game cannot be ended."); } } catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { } catch (System.ComponentModel.Win32Exception e) { return Lang.T("The game cannot be ended:") + " " + e.Message; }
            int pid; return Launch(g, (args + " " + add).Trim(), out pid);
        }
        // Old Unity versions may draw with Direct3D 9. There GUVR has to be inside before the game creates its graphics: the game is started, stands still, takes GUVR in and then runs.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct StartInfo { public int cb; public string a, b, c; public int x, y, w, h, cx, cy, fill, flags; public short show, n; public IntPtr r, i, o, e; }
        [StructLayout(LayoutKind.Sequential)] struct ProcInfo { public IntPtr process, thread; public int pid, tid; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string exe, StringBuilder line, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref StartInfo si, out ProcInfo pi);
        [DllImport("kernel32.dll")] static extern uint ResumeThread(IntPtr t); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        public static readonly HashSet<int> Early = new HashSet<int>();
        public static string Launch(Game g, string args, out int pid, int simulate = -1)
        {
            pid = 0; int major; bool early = int.TryParse(g.Unity.Split('.')[0], out major) && major < 2018 /* the last with Direct3D 9 is 2017.2 */ && !args.Contains("-force-d3d11"); string dir = Path.GetDirectoryName(g.Exe);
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
        public static string Inject(Game g, int pid, int simulate = -1)
        {
            if (simulate < 0) simulate = Simulate;
            string oldVersion = Path.Combine(Path.GetDirectoryName(g.Exe), "GUVR", "GUVR.Managed.dll"); if (File.Exists(oldVersion)) return Lang.T("The game folder still holds the old GUVR version (version.dll and folder GUVR). Please remove them.");
            view.Write(4, simulate); view.Write(8, 0); view.WriteArray(12, new byte[256], 0, 256); string d = Path.Combine(bin, g.X64 ? "x64" : "x86");
            try { Unpack(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { if (!File.Exists(Path.Combine(d, "inject.exe"))) return Lang.T("Uni2VR cannot unpack its files:") + " " + e.Message; }
            try { using (Process p = Process.Start(new ProcessStartInfo(Path.Combine(d, "inject.exe"), pid + " \"" + Path.Combine(d, "guvr_loader.dll") + "\"") { UseShellExecute = false, CreateNoWindow = true }))
            {
                if (!p.WaitForExit(20000)) return Lang.T("Attaching takes too long"); switch (p.ExitCode) { case 0: return null; case 2: return Lang.T("No access to the game. If it runs as administrator, start Uni2VR that way too."); case 7: return Lang.T("The game did not load Uni2VR (antivirus?)"); default: return Lang.T("Attaching failed, code") + " " + p.ExitCode; }
            } } catch (System.ComponentModel.Win32Exception e) { return Lang.T("Attaching not possible (antivirus?):") + " " + e.Message; }
        }
    }

    // settings.ini = all games, games\<exe>.ini = one game
    class Ini
    {
        readonly string file; readonly List<string> lines = new List<string>(); public Ini(string f) { file = f; if (File.Exists(f)) lines.AddRange(File.ReadAllLines(f)); }
        public string Get(string k) { string l = lines.LastOrDefault(x => x.TrimStart().StartsWith(k + "=", StringComparison.OrdinalIgnoreCase)); return l == null ? null : l.Substring(l.IndexOf('=') + 1).Trim(); }
        public void Set(string k, string v) { lines.RemoveAll(x => x.TrimStart().StartsWith(k + "=", StringComparison.OrdinalIgnoreCase)); if (v != null) lines.Add(k + "=" + v); }
        public void Save() { File.WriteAllLines(file, lines); }
        public static Ini Global { get { return new Ini(Path.Combine(Engine.Root, "settings.ini")); } }
        public static Ini For(string key) { return new Ini(Path.Combine(Engine.Root, "games", key + ".ini")); }
    }
}
