using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GUVR.App
{
    class Game
    {
        public string Name, Exe, AppId = "", Unity = "?", Note = ""; public bool X64, Il2Cpp, Vr, AntiCheat; public int Pid;
        // profile and log name; same rule in the loader. Names like game.exe say nothing, there the folder comes first.
        static readonly string[] vague = { "game", "main", "app", "start", "play", "client", "windows", "win64", "build", "launcher", "player" };
        public string Key { get { string n = Path.GetFileNameWithoutExtension(Exe); return vague.Contains(n.ToLowerInvariant()) ? Path.GetFileName(Path.GetDirectoryName(Exe)) + " " + n : n; } }
        public bool Ok { get { return !AntiCheat && (!Il2Cpp || X64); } }
        public string State { get { return AntiCheat ? "anti-cheat, blocked" : Il2Cpp && !X64 ? "32-bit IL2CPP, not supported" : Vr ? "has VR already" : "ready"; } }

        // null when the exe is no Unity game
        public static Game FromExe(string exe, string name = null)
        {
            try
            {
                string dir = Path.GetDirectoryName(exe), data = Path.Combine(dir, Path.GetFileNameWithoutExtension(exe) + "_Data"); if (!File.Exists(exe) || !Directory.Exists(data)) return null;
                string head = new[] { "globalgamemanagers", "mainData", "data.unity3d" }.Select(f => Path.Combine(data, f)).FirstOrDefault(File.Exists); if (head == null) return null;
                Game g = new Game { Exe = exe, Name = name ?? Path.GetFileNameWithoutExtension(exe) };
                byte[] b = new byte[4096]; using (FileStream s = new FileStream(head, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) s.Read(b, 0, b.Length); Match m = Regex.Match(Encoding.ASCII.GetString(b), @"\d+\.\d+\.\d+[abfp]\d+"); if (m.Success) g.Unity = m.Value;
                using (BinaryReader r = new BinaryReader(new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) { r.BaseStream.Position = 60; int o = r.ReadInt32(); r.BaseStream.Position = o + 4; g.X64 = r.ReadUInt16() == 0x8664; }
                g.Il2Cpp = File.Exists(Path.Combine(dir, "GameAssembly.dll"));
                string[] vr = { "openvr_api.dll", "ovrplugin.dll", "oculusplugin.dll", "openxr_loader.dll", "unityopenxr.dll", "oculusxrplugin.dll", "xrsdkopenvr.dll", "unity.xr.oculus.dll", "unity.xr.openxr.dll", "unity.xr.openvr.dll" };
                foreach (string sub in new[] { "Plugins", "Managed" }) { string q = Path.Combine(data, sub); if (Directory.Exists(q)) g.Vr |= Directory.GetFiles(q, "*.dll", SearchOption.AllDirectories).Any(f => vr.Contains(Path.GetFileName(f).ToLower())); }
                g.AntiCheat = new[] { "EasyAntiCheat", "BattlEye", "EasyAntiCheat_EOS" }.Any(d => Directory.Exists(Path.Combine(dir, d)));
                return g;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }
        static IEnumerable<string> FindExes(string dir, int depth)
        {
            string[] data, subs; try { data = Directory.GetDirectories(dir, "*_Data"); subs = depth > 0 ? Directory.GetDirectories(dir) : new string[0]; } catch (Exception) { yield break; }
            foreach (string d in data) yield return d.Substring(0, d.Length - 5) + ".exe";
            if (data.Length == 0) foreach (string s in subs) foreach (string e in FindExes(s, depth - 1)) yield return e;
        }
        public static string SteamPath { get { return ((string)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", "") ?? "").Replace('/', '\\'); } }
        // Some flat games ship an unused VR library of their engine version. What the Steam store says counts; the files only decide when Steam knows nothing.
        static bool KnownVr(HashSet<string> known, Game g) { return known.Count > 0 && g.AppId != "" ? known.Contains(g.AppId) : g.Vr; }
        static HashSet<string> vrKnown;
        // a game that is already running, with its name from the Steam library it lies in
        public static Game FromRunning(string exe)
        {
            Game g = FromExe(exe); if (g == null) return null; Match m = Regex.Match(exe, @"^(.*\\steamapps)\\common\\([^\\]+)\\", RegexOptions.IgnoreCase); if (!m.Success) return g;
            foreach (string acf in Directory.GetFiles(m.Groups[1].Value, "appmanifest_*.acf"))
            {
                string t; try { t = File.ReadAllText(acf); } catch (IOException) { continue; } Func<string, string> v = k => Regex.Match(t, "\"" + k + "\"\\s+\"([^\"]*)\"").Groups[1].Value; if (!v("installdir").Equals(m.Groups[2].Value, StringComparison.OrdinalIgnoreCase)) continue;
                g.AppId = v("appid"); g.Name = v("name"); if (vrKnown == null) vrKnown = SteamVr.Apps(Path.Combine(SteamPath, @"appcache\appinfo.vdf")); g.Vr = KnownVr(vrKnown, g); break;
            }
            return g;
        }
        public static List<Game> Scan(IEnumerable<string> extra)
        {
            List<Game> l = new List<Game>(); HashSet<string> vrApps = SteamVr.Apps(Path.Combine(SteamPath, @"appcache\appinfo.vdf")); string vdf = Path.Combine(SteamPath, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf)) foreach (string lib in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string apps = Path.Combine(lib, "steamapps"); if (!Directory.Exists(apps)) continue;
                foreach (string acf in Directory.GetFiles(apps, "appmanifest_*.acf"))
                {
                    string t = File.ReadAllText(acf); Func<string, string> v = k => Regex.Match(t, "\"" + k + "\"\\s+\"([^\"]*)\"").Groups[1].Value; string dir = Path.Combine(apps, "common", v("installdir")); if (!Directory.Exists(dir)) continue;
                    List<Game> found = FindExes(dir, 2).Select(e => FromExe(e, v("name"))).Where(g => g != null).ToList(); foreach (Game g in found) { g.AppId = v("appid"); g.Vr = KnownVr(vrApps, g); if (found.Count > 1) g.Name += " (" + g.Key + ")"; l.Add(g); }
                }
            }
            foreach (string e in extra) { Game g = FromExe(e); if (g != null && !l.Any(x => x.Exe.Equals(e, StringComparison.OrdinalIgnoreCase))) l.Add(g); }
            return l.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
    }

    // Steam's own knowledge (local cache): store categories 31 / 53 / 54 = VR support / VR supported / VR only
    static class SteamVr
    {
        public static HashSet<string> Apps(string file)
        {
            HashSet<string> r = new HashSet<string>(); string shards = Path.Combine(Path.GetDirectoryName(file), "appinfo");
            // since late 2026 Steam keeps its cache in 256 pieces (appcache\appinfo\appinfo_XX.vdf) instead of one file
            if (Directory.Exists(shards)) foreach (string f in Directory.GetFiles(shards, "appinfo_*.vdf")) try { Shard(Read(f), r); } catch (Exception e) when (e is IOException || e is ArgumentException || e is IndexOutOfRangeException || e is UnauthorizedAccessException) { }
            if (!File.Exists(file)) return r;
            try
            {
                byte[] d = Read(file);
                uint magic = BitConverter.ToUInt32(d, 0); bool table = magic == 0x07564429; if (!table && magic != 0x07564428) return r; int p = 8, end = d.Length; string[] names = null;
                if (table) { end = (int)BitConverter.ToInt64(d, 8); p = 16; int q = end, c = BitConverter.ToInt32(d, q); q += 4; names = new string[c]; for (int i = 0; i < c; i++) names[i] = Z(d, ref q); }
                while (p + 8 < end) { uint app = BitConverter.ToUInt32(d, p); if (app == 0) break; int size = BitConverter.ToInt32(d, p + 4), next = p + 8 + size; if (IsVr(d, p + 8 + 60, next, names)) r.Add(app.ToString()); p = next; }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is IndexOutOfRangeException) { }
            return r;
        }
        static byte[] Read(string file) { byte[] d; using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { d = new byte[s.Length]; int n = 0, k; while (n < d.Length && (k = s.Read(d, n, d.Length - n)) > 0) n += k; } return d; }
        // one piece: 32 bytes head (count, index bytes, name count, name bytes), 12 more, the index (app, offset, size, length + length bytes), the key names, then per app 20 bytes hash and its keys
        static void Shard(byte[] d, HashSet<string> r)
        {
            if (d.Length < 44 || BitConverter.ToUInt32(d, 0) != 0x0756442A) return;
            int c = BitConverter.ToInt32(d, 16), ib = BitConverter.ToInt32(d, 20), nc = BitConverter.ToInt32(d, 24), q = 44 + ib; string[] names = new string[nc]; for (int i = 0; i < nc; i++) names[i] = Z(d, ref q);
            for (int k = 0, p = 44; k < c; k++)
            {
                uint app = BitConverter.ToUInt32(d, p); int off = BitConverter.ToInt32(d, p + 4), size = BitConverter.ToInt32(d, p + 8), len = BitConverter.ToInt32(d, p + 12); p += 16 + len;
                if (IsVr(d, q + off + 20, Math.Min(d.Length, q + off + size), names)) r.Add(app.ToString());
            }
        }
        static string Z(byte[] d, ref int p) { int s = p; while (d[p] != 0) p++; return Encoding.UTF8.GetString(d, s, p++ - s); }
        static bool IsVr(byte[] d, int p, int end, string[] names)
        {
            while (p < end)
            {
                byte t = d[p++]; if (t == 8) continue; string key; if (names != null) { key = names[BitConverter.ToInt32(d, p)]; p += 4; } else key = Z(d, ref p); string v = "";
                if (t == 0) continue; if (t == 1) v = Z(d, ref p); else if (t == 2 || t == 3 || t == 4 || t == 6) { v = BitConverter.ToInt32(d, p).ToString(); p += 4; } else if (t == 7 || t == 10) p += 8; else return false;
                switch (key) { case "category_31": case "category_53": case "category_54": case "openvrsupport": case "openxrsupport": case "onlyvrsupport": case "othervrsupport": if (v != "" && v != "0") return true; break; }
            }
            return false;
        }
    }

    static class Proc
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int a, bool i, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);
        public static string PathOf(int pid) { IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return ""; try { StringBuilder s = new StringBuilder(1024); int n = s.Capacity; return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : ""; } finally { CloseHandle(h); } }
        // a closed game can stay in the list for a long time while a driver still holds on to it
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int code);
        static bool Ended(int pid) { IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return false; try { int c; return GetExitCodeProcess(h, out c) && c != 259; } finally { CloseHandle(h); } }
        public static DateTime Started(int pid) { try { using (Process p = Process.GetProcessById(pid)) return p.StartTime; } catch (Exception) { return DateTime.MinValue; } }
        public static string CommandLine(int pid) { using (System.Management.ManagementObjectSearcher s = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid)) foreach (System.Management.ManagementBaseObject o in s.Get()) using (o) return (o["CommandLine"] as string) ?? ""; return ""; }
        // pid -> exe of everything that looks like a running Unity game
        public static Dictionary<int, string> UnityGames()
        {
            Dictionary<int, string> r = new Dictionary<int, string>();
            foreach (Process p in Process.GetProcesses()) using (p) { if (p.Id < 8 || p.SessionId == 0 || Ended(p.Id)) continue; string e = PathOf(p.Id); if (e.Length > 4 && Directory.Exists(e.Substring(0, e.Length - 4) + "_Data")) r[p.Id] = e; }
            return r;
        }
    }
}
