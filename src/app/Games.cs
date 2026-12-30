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
        public string Name, Exe, AppId = "", StoreApp = "", Unity = "?", Note = ""; public bool X64, Il2Cpp, Vr, VrGuess, AntiCheat; public int Pid;
        // profile and log name; same rule in the loader. Names like game.exe say nothing, there the folder comes first.
        static readonly string[] vague = { "game", "main", "app", "start", "play", "client", "windows", "win64", "build", "launcher", "player" };
        public string Key { get { string n = Path.GetFileNameWithoutExtension(Exe); return vague.Contains(n.ToLowerInvariant()) ? Path.GetFileName(Path.GetDirectoryName(Exe)) + " " + n : n; } }
        public const string Unsupported32 = "32-bit IL2CPP requires Unity 2019.4 or 6000.0 with the required engine methods present.";
        public bool Ok { get { return !AntiCheat && (!Il2Cpp || X64 || Regex.IsMatch(Unity ?? "", @"^(2019\.4|6000\.0)\.\d+[fp]\d+$")); } }
        public string State { get { return AntiCheat ? "anti-cheat, blocked" : !Ok ? Unsupported32 : Il2Cpp && !X64 ? "32-bit IL2CPP, checked at startup" : Vr ? "has VR already" : "ready"; } }

        // Unity version out of the first bytes of the game's data, null when it cannot be read
        static readonly Regex unity = new Regex(@"\d+\.\d+\.\d+[abfp]\d+");
        public static string UnityOf(string exe)
        {
            try
            {
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return null; string dir = Path.GetDirectoryName(exe), data = Path.Combine(dir, Path.GetFileNameWithoutExtension(exe) + "_Data"); if (!Directory.Exists(data)) data = Path.Combine(dir, "Data");
                string head = new[] { "globalgamemanagers", "mainData", "data.unity3d" }.Select(f => Path.Combine(data, f)).FirstOrDefault(File.Exists); if (head == null) return null;
                byte[] b = new byte[4096]; using (FileStream s = new FileStream(head, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) s.Read(b, 0, b.Length); Match m = unity.Match(Encoding.ASCII.GetString(b)); return m.Success ? m.Value : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { return null; }
        }

        // null when the exe is no Unity game
        public static Game FromExe(string exe, string name = null)
        {
            try
            {
                string dir = Path.GetDirectoryName(exe), data = Path.Combine(dir, Path.GetFileNameWithoutExtension(exe) + "_Data"); bool store = Store.Is(exe); if (!Directory.Exists(data)) data = Path.Combine(dir, "Data"); if (!File.Exists(exe) && !store || !Directory.Exists(data) && !store) return null;
                string head = new[] { "globalgamemanagers", "mainData", "data.unity3d" }.Select(f => Path.Combine(data, f)).FirstOrDefault(File.Exists); if (head == null && !store) return null;
                Game g = new Game { Exe = exe, Name = name ?? (store ? Store.Title(dir) : null) ?? Path.GetFileNameWithoutExtension(exe), X64 = true };
                // Windows locks some files of its store games even against reading: what cannot be read stays unknown, the running game tells the rest
                byte[] b = new byte[4096]; if (head != null) try { using (FileStream s = new FileStream(head, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) s.Read(b, 0, b.Length); } catch (Exception e) when (store && (e is IOException || e is UnauthorizedAccessException)) { }
                Match m = Regex.Match(Encoding.ASCII.GetString(b), @"\d+\.\d+\.\d+[abfp]\d+"); if (m.Success) g.Unity = m.Value;
                try { using (BinaryReader r = new BinaryReader(new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) { r.BaseStream.Position = 60; int o = r.ReadInt32(); r.BaseStream.Position = o + 4; g.X64 = r.ReadUInt16() == 0x8664; } } catch (Exception e) when (store && (e is IOException || e is UnauthorizedAccessException)) { }
                g.Il2Cpp = File.Exists(Path.Combine(dir, "GameAssembly.dll"));
                string[] vr = { "openvr_api.dll", "ovrplugin.dll", "oculusplugin.dll", "openxr_loader.dll", "unityopenxr.dll", "oculusxrplugin.dll", "xrsdkopenvr.dll", "unity.xr.oculus.dll", "unity.xr.openxr.dll", "unity.xr.openvr.dll" };
                foreach (string sub in new[] { "Plugins", "Managed" }) { string q = Path.Combine(data, sub); if (Directory.Exists(q)) g.Vr |= Directory.GetFiles(q, "*.dll", SearchOption.AllDirectories).Any(f => vr.Contains(Path.GetFileName(f).ToLower())); }
                g.VrGuess = g.Vr; g.AntiCheat = new[] { "EasyAntiCheat", "BattlEye", "EasyAntiCheat_EOS" }.Any(d => Directory.Exists(Path.Combine(dir, d)));
                return g;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }
        // the player picked an exe that is no Unity game itself (a launcher, a crash reporter): the game often lies below it
        public static Game Near(string exe) { return FromExe(exe) ?? FindExes(Path.GetDirectoryName(exe), 3).Select(e => FromExe(e)).FirstOrDefault(g => g != null); }
        public static IEnumerable<string> FindExes(string dir, int depth)
        {
            string[] data, subs; try { data = Directory.GetDirectories(dir, "*_Data"); subs = depth > 0 ? Directory.GetDirectories(dir) : new string[0]; } catch (Exception) { yield break; }
            foreach (string d in data) yield return d.Substring(0, d.Length - 5) + ".exe";
            if (data.Length == 0) foreach (string s in subs) foreach (string e in FindExes(s, depth - 1)) yield return e;
        }
        public static string SteamPath { get { return ((string)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", "") ?? "").Replace('/', '\\'); } }
        // Some flat games ship an unused VR library of their engine version. What the Steam store says counts; the files only decide when Steam knows nothing.
        static bool KnownVr(HashSet<string> known, Game g) { g.VrGuess = known.Count == 0 || g.AppId == ""; return known.Count > 0 && g.AppId != "" ? known.Contains(g.AppId) : g.Vr; }
        static HashSet<string> vrKnown;
        // a game that is already running, with its name from the Steam library it lies in
        public static Game FromRunning(string exe, int pid = 0)
        {
            Game g = FromExe(exe); if (g == null) return null; if (pid != 0) { g.Pid = pid; g.X64 = Proc.Is64(pid) ?? g.X64; g.StoreApp = Store.AppOf(pid); } Match m = Regex.Match(exe, @"^(.*\\steamapps)\\common\\([^\\]+)\\", RegexOptions.IgnoreCase); if (!m.Success) return g;
            try { FromSteam(g, m); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { Engine.Log("Steam says nothing about " + g.Key + ": " + e.Message); }
            return g;
        }
        static void FromSteam(Game g, Match m)
        {
            foreach (string acf in Directory.GetFiles(m.Groups[1].Value, "appmanifest_*.acf"))
            {
                string t; try { t = File.ReadAllText(acf); } catch (IOException) { continue; } Func<string, string> v = k => Regex.Match(t, "\"" + k + "\"\\s+\"([^\"]*)\"").Groups[1].Value; if (!v("installdir").Equals(m.Groups[2].Value, StringComparison.OrdinalIgnoreCase)) continue;
                g.AppId = v("appid"); g.Name = v("name"); if (vrKnown == null) vrKnown = SteamVr.Apps(Path.Combine(SteamPath, @"appcache\appinfo.vdf")); g.Vr = KnownVr(vrKnown, g); break;
            }
        }
        // one game by its Steam number, without going through all libraries
        public static List<Game> OfSteam(string app)
        {
            List<Game> l = new List<Game>(); string vdf = Path.Combine(SteamPath, @"steamapps\libraryfolders.vdf"); if (!Regex.IsMatch(app ?? "", @"^\d+$") || !File.Exists(vdf)) return l;
            foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
            {
                string apps = Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), "steamapps"), acf = Path.Combine(apps, "appmanifest_" + app + ".acf"); if (!File.Exists(acf)) continue; string t = File.ReadAllText(acf), at = Regex.Match(t, "\"installdir\"\\s+\"([^\"]*)\"").Groups[1].Value; if (at == "") continue;
                foreach (string e in FindExes(Path.Combine(apps, "common", at), 2)) { Game g = FromExe(e, Regex.Match(t, "\"name\"\\s+\"([^\"]*)\"").Groups[1].Value); if (g != null) { g.AppId = app; l.Add(g); } }
            }
            return l;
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
        // This is only a hint. Steam changes the format of its cache now and then, and the file can be damaged: neither may stop the search for games.
        public static HashSet<string> Apps(string file)
        {
            try { return All(file); } catch (Exception e) { Engine.Log("Steam cache not readable: " + e.GetType().Name + ", " + e.Message); return new HashSet<string>(); }
        }
        static bool Bad(Exception e) { return e is IOException || e is ArgumentException || e is IndexOutOfRangeException || e is UnauthorizedAccessException || e is OverflowException || e is OutOfMemoryException; }
        static HashSet<string> All(string file)
        {
            HashSet<string> r = new HashSet<string>(); string shards = Path.Combine(Path.GetDirectoryName(file), "appinfo");
            // since late 2026 Steam keeps its cache in 256 pieces (appcache\appinfo\appinfo_XX.vdf) instead of one file
            if (Directory.Exists(shards)) foreach (string f in Directory.GetFiles(shards, "appinfo_*.vdf")) try { Shard(Read(f), r); } catch (Exception e) when (Bad(e)) { }
            if (!File.Exists(file)) return r;
            try
            {
                byte[] d = Read(file);
                uint magic = BitConverter.ToUInt32(d, 0); bool table = magic == 0x07564429; if (!table && magic != 0x07564428) return r; int p = 8, end = d.Length; string[] names = null;
                if (table) { end = (int)BitConverter.ToInt64(d, 8); p = 16; int q = end, c = BitConverter.ToInt32(d, q); q += 4; names = new string[c]; for (int i = 0; i < c; i++) names[i] = Z(d, ref q); }
                while (p + 8 < end) { uint app = BitConverter.ToUInt32(d, p); if (app == 0) break; int size = BitConverter.ToInt32(d, p + 4), next = p + 8 + size; if (size < 0 || next < p) break; if (IsVr(d, p + 8 + 60, next, names)) r.Add(app.ToString()); p = next; }
            }
            catch (Exception e) when (Bad(e)) { }
            return r;
        }
        static byte[] Read(string file) { byte[] d; using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { d = new byte[s.Length]; int n = 0, k; while (n < d.Length && (k = s.Read(d, n, d.Length - n)) > 0) n += k; } return d; }
        // one piece: 32 bytes head (count, index bytes, name count, name bytes), 12 more, the index (app, offset, size, length + length bytes), the key names, then per app 20 bytes hash and its keys
        static void Shard(byte[] d, HashSet<string> r)
        {
            if (d.Length < 44 || BitConverter.ToUInt32(d, 0) != 0x0756442A) return;
            int c = Math.Min(BitConverter.ToInt32(d, 16), d.Length / 16), ib = BitConverter.ToInt32(d, 20), nc = BitConverter.ToInt32(d, 24), q = 44 + ib; string[] names = new string[nc]; for (int i = 0; i < nc; i++) names[i] = Z(d, ref q);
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

    // Games from the Microsoft Store and Game Pass: Windows starts them by an app id, not by their exe, and locks their exe against reading.
    // Games of the Epic launcher: many ask it who is playing. Started by their exe alone they wait for that forever and stay black (Infinifactory).
    static class Epic
    {
        static string Field(string json, string name) { Match m = Regex.Match(json, "\"" + name + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""); return m.Success ? Regex.Unescape(m.Groups[1].Value) : ""; }
        // folder and name of every installed game
        public static IEnumerable<string[]> Installed()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); if (!Directory.Exists(dir)) yield break;
            foreach (string file in Directory.GetFiles(dir, "*.item")) { string j; try { j = File.ReadAllText(file); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { continue; } yield return new[] { Field(j, "InstallLocation"), Field(j, "DisplayName") }; }
        }
        // the address the launcher starts this game with, "" if the game is not one of its own
        public static string LinkOf(string exe)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"), full = Path.GetFullPath(exe);
            try
            {
                if (Directory.Exists(dir)) foreach (string file in Directory.GetFiles(dir, "*.item"))
                {
                    string j = File.ReadAllText(file), at = Field(j, "InstallLocation").Replace('/', '\\').TrimEnd('\\'), app = Field(j, "AppName"), space = Field(j, "CatalogNamespace"), item = Field(j, "CatalogItemId");
                    if (at == "" || app == "" || !full.StartsWith(at + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                    return "com.epicgames.launcher://apps/" + (space != "" && item != "" ? Uri.EscapeDataString(space + ":" + item + ":" + app) : Uri.EscapeDataString(app)) + "?action=launch&silent=true";
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { Engine.Log("Epic games: " + e.Message); }
            return "";
        }
    }
    static class Store
    {
        public static bool Is(string exe) { return Regex.IsMatch(exe, @"\\(WindowsApps|XboxGames)\\", RegexOptions.IgnoreCase) || File.Exists(Path.Combine(Path.GetDirectoryName(exe), "MicrosoftGame.config")); }
        public static string Title(string dir)
        {
            try { string f = Path.Combine(dir, "MicrosoftGame.config"); if (File.Exists(f)) { Match m = Regex.Match(File.ReadAllText(f), "DefaultDisplayName\\s*=\\s*\"([^\"]+)\""); if (m.Success && !m.Groups[1].Value.StartsWith("ms-resource")) return System.Net.WebUtility.HtmlDecode(m.Groups[1].Value); } } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            try { string f = Path.Combine(dir, "AppxManifest.xml"); if (File.Exists(f)) { Match m = Regex.Match(File.ReadAllText(f), "<DisplayName>([^<]+)</DisplayName>"); if (m.Success && !m.Groups[1].Value.StartsWith("ms-resource")) return System.Net.WebUtility.HtmlDecode(m.Groups[1].Value); } } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            Match x = Regex.Match(dir, @"\\XboxGames\\([^\\]+)", RegexOptions.IgnoreCase); return x.Success ? x.Groups[1].Value : null;
        }
        // the id Windows starts a Store game with, out of its papers. "" if they cannot be read: the running game tells it later.
        public static string IdOf(string dir, string exe)
        {
            foreach (string f in new[] { "AppxManifest.xml", "MicrosoftGame.config" }) try
            {
                string p = Path.Combine(dir, f); if (!File.Exists(p)) continue; string t = File.ReadAllText(p), id = Regex.Match(t, "<Identity\\b[^>]*>").Value, name = Regex.Match(id, "\\bName\\s*=\\s*\"([^\"]+)\"").Groups[1].Value, by = System.Net.WebUtility.HtmlDecode(Regex.Match(id, "\\bPublisher\\s*=\\s*\"([^\"]+)\"").Groups[1].Value);
                List<string> apps = Regex.Matches(t, "<(Application|Executable)\\b[^>]*>").Cast<Match>().Select(m => m.Value).ToList(); string app = apps.FirstOrDefault(x => x.IndexOf(Path.GetFileName(exe), StringComparison.OrdinalIgnoreCase) >= 0) ?? apps.FirstOrDefault(); if (app == null) continue; app = Regex.Match(app, "\\bId\\s*=\\s*\"([^\"]+)\"").Groups[1].Value;
                if (name != "" && by != "" && app != "") return name + "_" + Shops.Publisher(by) + "!" + app;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            return "";
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p, ref int n, StringBuilder s); [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int a, bool i, int pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p, int access, out IntPtr t); [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr t, int what, out int v, int size, out int got);
        // empty for every ordinary program
        public static string AppOf(int pid) { IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return ""; try { int n = 260; StringBuilder s = new StringBuilder(n); return GetApplicationUserModelId(h, ref n, s) == 0 ? s.ToString() : ""; } finally { CloseHandle(h); } }
        // the old kind of store app runs locked up: no files, no headset, nothing comes in
        public static bool Boxed(int pid) { IntPtr h = OpenProcess(0x1000, false, pid), t = IntPtr.Zero; if (h == IntPtr.Zero) return false; try { int v, n; return OpenProcessToken(h, 8, out t) && GetTokenInformation(t, 29, out v, 4, out n) && v != 0; } finally { if (t != IntPtr.Zero) CloseHandle(t); CloseHandle(h); } }
        [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IActivation { [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string app, [MarshalAs(UnmanagedType.LPWStr)] string args, int options, out int pid); }
        [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")] class Activation { }
        public static string Start(string app, string args, out int pid) { int r = ((IActivation)new Activation()).ActivateApplication(app, args, 0, out pid); return r >= 0 ? null : Lang.T("Start failed:") + " " + new System.ComponentModel.Win32Exception(r).Message; }
    }

    static class Proc
    {
        [DllImport("kernel32.dll")] static extern bool IsWow64Process(IntPtr h, out bool wow);
        public static bool Is64(IntPtr h) { bool w; return IsWow64Process(h, out w) && !w; }
        public static bool? Is64(int pid) { IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return null; try { return Is64(h); } finally { CloseHandle(h); } }
        // how a game ended; the handle has to be taken while it still runs
        public static IntPtr Watch(int pid) { return OpenProcess(0x1000, false, pid); }
        public static int CodeOf(IntPtr h) { int c; return h != IntPtr.Zero && GetExitCodeProcess(h, out c) ? c : 0; }
        public static string EndOf(IntPtr h) { int c; if (h == IntPtr.Zero) return "ended"; try { return !GetExitCodeProcess(h, out c) ? "ended" : c == 0 ? "ended normally" : "ended with code 0x" + c.ToString("X8") + (c == unchecked((int)0xC0000005) ? " (crash: access violation)" : c == unchecked((int)0xC0000409) ? " (crash: aborted)" : c == unchecked((int)0xC0000374) ? " (crash: damaged memory)" : c == unchecked((int)0xC00000FD) ? " (crash: stack overflow)" : ""); } finally { CloseHandle(h); } }
        delegate bool EachWindow(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow f, IntPtr l); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        static HashSet<int> UnityWindows() { HashSet<int> r = new HashSet<int>(); StringBuilder s = new StringBuilder(64); EachWindow f = (h, l) => { if (GetClassName(h, s, 64) > 0 && s.ToString() == "UnityWndClass") { int p; GetWindowThreadProcessId(h, out p); r.Add(p); } return true; }; EnumWindows(f, IntPtr.Zero); GC.KeepAlive(f); return r; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int a, bool i, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);
        public static string PathOf(int pid) { IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return ""; try { StringBuilder s = new StringBuilder(1024); int n = s.Capacity; return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : ""; } finally { CloseHandle(h); } }
        // a closed game can stay in the list for a long time while a driver still holds on to it
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int code);
        static bool Ended(int pid) { IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return false; try { int c; return GetExitCodeProcess(h, out c) && c != 259; } finally { CloseHandle(h); } }
        public static DateTime Started(int pid) { try { using (Process p = Process.GetProcessById(pid)) return p.StartTime; } catch (Exception) { return DateTime.MinValue; } }
        // Straight from Windows. WMI only if that fails: its service is broken on some PCs, and then no game would be found.
        [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr h, int what, IntPtr to, int size, out int need);
        static string Line(int pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid), b = IntPtr.Zero; if (h == IntPtr.Zero) return null;
            try { int n; NtQueryInformationProcess(h, 60, IntPtr.Zero, 0, out n); if (n < 16 || n > 200000) return null; b = Marshal.AllocHGlobal(n); if (NtQueryInformationProcess(h, 60, b, n, out n) != 0) return null; int len = (ushort)Marshal.ReadInt16(b); IntPtr s = Marshal.ReadIntPtr(b, IntPtr.Size); return s == IntPtr.Zero ? null : Marshal.PtrToStringUni(s, len / 2); }
            finally { if (b != IntPtr.Zero) Marshal.FreeHGlobal(b); CloseHandle(h); }
        }
        public static string CommandLine(int pid) { return Line(pid) ?? Wmi(pid); }
        static string Wmi(int pid) { using (System.Management.ManagementObjectSearcher s = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid)) foreach (System.Management.ManagementBaseObject o in s.Get()) using (o) return (o["CommandLine"] as string) ?? ""; return ""; }
        // 0 = this program does not run
        public static int Running(string exe) { if (string.IsNullOrEmpty(exe)) return 0; string f; try { f = Path.GetFullPath(exe); } catch (Exception) { return 0; } int r = 0; foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(f))) using (p) if (r == 0 && !Ended(p.Id) && PathOf(p.Id).Equals(f, StringComparison.OrdinalIgnoreCase)) r = p.Id; return r; }
        // why a program was passed over: once per program in the log
        static readonly HashSet<int> told = new HashSet<int>(); public static void Once(int pid, string s) { lock (told) if (told.Add(pid)) Engine.Log("pid " + pid + ": " + s); }
        // pid -> exe of everything that looks like a running Unity game
        public static Dictionary<int, string> UnityGames()
        {
            Dictionary<int, string> r = new Dictionary<int, string>(); HashSet<int> windows = UnityWindows();
            foreach (Process p in Process.GetProcesses()) using (p) try
            {
                if (p.Id < 8 || p.SessionId == 0 || Ended(p.Id)) continue; string e = PathOf(p.Id); bool window = windows.Contains(p.Id); if (e.Length > 4 && (Directory.Exists(e.Substring(0, e.Length - 4) + "_Data") || Store.Is(e) && (window || File.Exists(Path.Combine(Path.GetDirectoryName(e), "UnityPlayer.dll"))) || window && Directory.Exists(Path.Combine(Path.GetDirectoryName(e), "Data")))) r[p.Id] = e;
                else if (window) Once(p.Id, "a Unity window, but not recognized as a game: " + (e == "" ? p.ProcessName + ", Windows does not tell its path (runs as another user?)" : e));
            }
            catch (Exception x) when (x is InvalidOperationException || x is System.ComponentModel.Win32Exception || x is IOException || x is ArgumentException || x is UnauthorizedAccessException) { }   // ended in the meantime, or closed to us
            return r;
        }
    }
}
