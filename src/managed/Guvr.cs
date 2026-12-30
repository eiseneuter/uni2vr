// GUVR managed layer (Mono, .NET 3.5). Anchor = the game's active cameras, rendered once more per eye at end of frame.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace GUVR
{
    static class Native
    {
        const string D = "guvr_core";
#if UNITY4
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_queue_event(int slot);
        public static void Submit(IntPtr e, int slot) { guvr_queue_event(slot); }
#else
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_queue_event(int slot);
        public static void Submit(IntPtr e, int slot) { Bare.PluginEvent(e, slot); }
#endif
        [DllImport(D, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)] public static extern void guvr_log(string s); [DllImport(D, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)] public static extern void guvr_mark(string s);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_init(int simulate, int dx12);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr guvr_fovea_event(int mark);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_foveation_options(int gaze, int visibility);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_poll(); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_load([In, Out] float[] o); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_fps(float fps, float cpu, float gpu); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_foveate(int w, int h);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_create_session(IntPtr tex, float scale, out int w, out int h);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_begin_frame([In, Out] float[] f);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_room_tracking(int slot);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_set_frame(int slot, IntPtr l, IntPtr r, IntPtr ui, IntPtr menu, IntPtr white, float[] quads, float[] more);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_quit();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern float guvr_memory(); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_tiny9();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern float guvr_panel_solid(float u, float v);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_post(int aa, float sharpness);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_tone(float black);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr guvr_render_event();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_input([In, Out] float[] f);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_take_recenter();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_portal_state(int slot);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr guvr_root();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr guvr_game();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr guvr_profile();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_gui(IntPtr t); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_mirror(IntPtr t); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_simulate(); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_was_early(); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_screen(IntPtr black, IntPtr white); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_grounds(IntPtr black, IntPtr white);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_pad(int on, int buttons, float lt, float rt, float lx, float ly, float rx, float ry);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_pad_init(IntPtr inputType);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_pad_known();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_pad_arrive(); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_pad_raw(); [DllImport(D, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)] public static extern int guvr_pad_raw_start(string window); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_pad_reads(); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_keys_asked();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_pad_claim();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_pad_state([Out] byte[] to);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_find(string s);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_found();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_pad_wants();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_mouse_move(int dx, int dy, int wheel);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_mouse_to(float u, float v);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_panel_touch(float u, float v);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_panel_full();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_client(out int w, out int h);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_mouse_button(int b, int down);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_click_lost();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_key(int vk, int down);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_walk(int on, float x, float y, int arrows, float bend);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_walk_step();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_walk_exact();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_focus(int asked); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_pad_copy(int on); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_real_keys(); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_mouse_at([In, Out] float[] o); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_real_pad([In, Out] float[] o); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_pad_block(int on); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_vram([In, Out] float[] o); [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_front(int on);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_pulse(int hand, float amp);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_lefty(int on);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)] public static extern void guvr_menu_font(string family);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_out_scale(float s);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_terminate();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_menu_open();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_desk(int on);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_desk_mouse([In, Out] float[] o);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_hotkey(int vk);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_menu_begin();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_menu_end();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_menu_dot(float x, float y, float r);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_menu_clip(float x, float y, float w, float h);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_curve(float radius);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_hud_live(int on);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_hud_off(int on);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_panel_count();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern float guvr_period();
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_menu_box(float x, float y, float w, float h, float round, uint argb);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)] public static extern void guvr_menu_text(float x, float y, float w, float h, string s, float size, uint argb, int align, int bold);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_source_size(int w, int h);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_eye_size(out int w, out int h);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_symmetric(int on);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_panel(int cells);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_cull_init(IntPtr type);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_keep_init(IntPtr type, IntPtr cam, IntPtr[] code, int n, IntPtr[] look, int nl);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_keep_view(float[] proj, float[] view);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_keep(int on);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_grass_init(IntPtr cam, IntPtr group, IntPtr[] code, int n);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_cursor_init(IntPtr type, int unity4);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int guvr_cursor_free(int on);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern void guvr_cull(int on, float[] wide, float px, float py, float[] pos, float nearby);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)] public static extern void guvr_status(string s);
        [DllImport(D, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)] public static extern void guvr_axis(string name, string pos, string neg, string apos, string aneg, float dead, float sens, int invert, int type, int axis, int joy);
    }

#if !IL2CPP
    // Sits on every camera of the game. Post processing components reset the projection right before culling; this one comes after them.
    public class CamHook : MonoBehaviour
    {
        Camera c; void Awake() { c = GetComponent<Camera>(); }
        void OnPreCull() { if (Rig.I == null) return; Rig.I.KeepProjection(c); Rig.I.SeenRendering(c); Effects.KeepDepth(c); }
        void OnPreRender() { if (Rig.I != null) Rig.I.KeepProjection(c, true); }
    }
#endif
    static class Cfg
    {
        static readonly Dictionary<string, string> V = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static string[] files = new string[0]; static long stamp; static string own;
        // the Uni2VR window brings profiles out of the folders of earlier versions, the player may move one at any time
        static void Follow() { if (Disk.Exists(own)) return; string f = Marshal.PtrToStringUni(Native.guvr_profile()); if (f == own) return; own = f; files[2] = f; }
        static long Stamp() { Follow(); long t = 0; foreach (string p in files) t = t * 31 + (Disk.Exists(p) ? Disk.Changed(p) : 1); return t; }
        // later files win: general settings, shipped knowledge about a game, the user's own values for a game
        public static void Open(string root, string game) { own = Marshal.PtrToStringUni(Native.guvr_profile()); files = new[] { Path.Combine(root, "settings.ini"), Path.Combine(Path.Combine(root, "rules"), game + ".ini"), own }; Reload(); }
        public static void Save(string k, string v) { Set(k, v); Flush(); }
        static readonly List<string> dirty = new List<string>(); static float flushAt;
        // works at once, reaches the file a moment later (sliders change many times per second)
        public static void Set(string k, string v) { V[k] = v; nums.Remove(k); if (!dirty.Contains(k)) dirty.Add(k); flushAt = Time.unscaledTime + 1f; }
        public static void FlushLater() { if (dirty.Count > 0 && Time.unscaledTime > flushAt) Flush(); }
        public static void Flush() { flushAt = Time.unscaledTime + 1f; if (dirty.Count > 0 && Write(dirty.ToArray(), true)) dirty.Clear(); }
        // back to the general settings
        public static void Reset(string[] keys) { Flush(); if (Write(keys, false)) { stamp = 0; Reload(); } }
        static bool Write(string[] keys, bool keep)
        {
            try
            {
                Follow(); string[] was = Disk.Lines(own); List<string> l = was != null ? new List<string>(was) : new List<string>(); if (l.Count == 0) l.Add(Formats.Key + "=" + Formats.Now);
                foreach (string key in keys) { string k = key; l.RemoveAll(delegate(string x) { return x.Trim().StartsWith(k + "=", StringComparison.OrdinalIgnoreCase); }); if (keep) l.Add(k + "=" + V[k]); }
                Disk.MakeDir(Path.GetDirectoryName(own)); bool seen = Stamp() == stamp; if (!Disk.WriteLines(own, l.ToArray())) { Native.guvr_log("save: " + own + " cannot be written"); return false; } if (seen) stamp = Stamp(); return true;
            }
            catch (IOException e) { Native.guvr_log("save: " + e.Message); return false; }
        }
        // for the log: what this game's profile says, and what the player ticked as not working in the diagnosis of the Uni2VR window
        public static void Tell()
        {
            string[] l = Disk.Lines(own); if (l != null) { string s = ""; foreach (string x in l) if (x.Trim() != "" && x[0] != ';' && !x.StartsWith("Game", StringComparison.OrdinalIgnoreCase) && !x.StartsWith("AimStick", StringComparison.OrdinalIgnoreCase)) s += (s == "" ? "" : ", ") + x.Trim(); Native.guvr_log("profile: " + s); }
            string key = Path.GetFileNameWithoutExtension(own) + ".Issues="; string[] d = Disk.Lines(Path.Combine(Path.GetDirectoryName(files[0]), "library.ini")); if (d != null) foreach (string x in d) if (x.StartsWith(key, StringComparison.OrdinalIgnoreCase)) Native.guvr_log("the player's diagnosis: " + x.Substring(key.Length));
        }
        // ---- the player's diagnosis, shared with the list of the Uni2VR window ----
        static string Library { get { return Path.Combine(Path.GetDirectoryName(files[0]), "library.ini"); } } static string Name { get { return Path.GetFileNameWithoutExtension(own); } }
        static string Noted(string what) { string key = Name + "." + what + "=", v = ""; string[] d = Disk.Lines(Library); if (d != null) foreach (string x in d) if (x.StartsWith(key, StringComparison.OrdinalIgnoreCase)) v = x.Substring(key.Length).Trim(); return v; }
        static void Note(string what, string v) { string key = Name + "." + what + "="; string[] d = Disk.Lines(Library); List<string> l = d == null ? new List<string>() : new List<string>(d); l.RemoveAll(delegate(string x) { return x.StartsWith(key, StringComparison.OrdinalIgnoreCase); }); if (v != "") l.Add(key + v); if (!Disk.WriteLines(Library, l.ToArray())) Native.guvr_log("save: " + Library + " cannot be written"); }
        public static int Runs; public static readonly List<string> Issues = new List<string>();
        public static void ReadDiagnosis() { string i = Noted("Issues"); Runs = Diagnosis.Step(Noted("Runs"), i); Issues.Clear(); foreach (string x in i.Split(',')) if (x.Trim() != "" && x.Trim() != Diagnosis.Old) Issues.Add(x.Trim()); }
        public static void WriteDiagnosis() { Note("Runs", Runs == 0 ? "" : Runs.ToString()); Note("Issues", string.Join(",", Issues.ToArray())); Note("RatedVersion", Runs == 0 ? "" : Options.Version); }
        // true when one of the files changed
        public static bool Reload()
        {
            long t = Stamp(); if (t == stamp) return false; if (dirty.Count > 0) { Flush(); t = Stamp(); } stamp = t;
            try { V.Clear(); nums.Clear(); foreach (string f in files) Load(f); } catch (IOException) { stamp = 0; return false; }
            return true;
        }
        public static string[] List(string k) { return S(k, "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries); }
        static void Load(string file)
        {
            string[] all = Disk.Lines(file); if (all == null) return;
            foreach (string raw in all)
            {
                string l = raw.Trim(); int i = l.IndexOf('=');
                if (l.Length == 0 || l[0] == ';' || l[0] == '[' || i < 1) continue;
                V[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim();
            }
        }
        static readonly Dictionary<string, float> nums = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);   // read every frame: parsed once, no garbage
        public static string S(string k, string d) { string f = Options.Fixed(k); if (f != null) return f; k = Options.Alias(k); string v; return V.TryGetValue(k, out v) ? v : d; }
        public static float F(string k, float d) { float r; if (nums.TryGetValue(k, out r)) return float.IsNaN(r) ? d : r; bool ok = float.TryParse(S(k, ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r); nums[k] = ok ? r : float.NaN; return ok ? r : d; }
        public static bool B(string k, bool d) { string v = S(k, d ? "1" : "0"); return v == "1" || (v.Length == 4 && v.ToLower() == "true"); }
    }

    public static class Entry
    {
#if IL2CPP
        static IntPtr Handle(Type t) { return IntPtr.Zero; } static IntPtr[] CullCode(bool look) { return Il.CullCode(look); }
#else
        static IntPtr Handle(Type t) { return t.TypeHandle.Value; } static IntPtr[] CullCode(bool look) { return new IntPtr[0]; }
#endif
        // Option: what the game's own culling wants to hide stays visible (keep.cpp). Without the option nothing is touched.
        static int keep; static bool keepReady;
        public static void Keep()
        {
            GrassView.Look(); int want = Cfg.B("KeepObjects", false) ? 1 : 0; if (want == 1) Instanced.Look(); if (want == keep) return; keep = want; if (want == 0) Instanced.Back();
            try { if (want == 1 && !keepReady) { keepReady = true; IntPtr[] c = CullCode(false), l = CullCode(true); int got = Native.guvr_keep_init(Handle(typeof(Renderer)), Handle(typeof(Camera)), c, c.Length, l, l.Length); Native.guvr_log("keep objects visible: hooks " + got); } Native.guvr_keep(want); } catch (Exception e) { Native.guvr_log("keep objects visible: " + e.Message); }
        }
        public static void FoveationOptions()
        {
            bool on = Dx11 && Bare.CanMark && Cfg.B("Foveated", false);
#if !IL2CPP && !UNITY4
            if (D3D12 != null) {
                if (Cfg.B("Foveated", false)) {
                    if (Rates == null) Rates = SceneRates12.TryCreate();
                } else if (Rates != null) { Rates.Dispose(); Rates = null; }
                on = Rates != null;
            }
#endif
            Native.guvr_foveation_options(on && Cfg.B("GazeFoveation", false) ? 1 : 0, on && Cfg.B("VisibilityMask", false) ? 1 : 0);
        }
#if !IL2CPP && !UNITY4
        internal static SceneRates12 Rates;
#endif
        internal static Direct12 D3D12;
        public static bool Dx11 = true, RevZ; public static void Init()
        {
            Cfg.Open(Marshal.PtrToStringUni(Native.guvr_root()), Marshal.PtrToStringUni(Native.guvr_game())); Fixes.Look();
            string dx = SystemInfo.graphicsDeviceVersion;
            if (dx.StartsWith("Direct3D 12") && Cfg.B("Dx12", false)) {
                try { D3D12 = new Direct12(); }
                catch (Exception e) {
                    Native.guvr_log("D3D12 unavailable: " + e);
                    Native.guvr_status("D3D12 not supported by this player. Disable Direct3D 12 and restart the game.");
                    return;
                }
            }
            Native.guvr_init(Native.guvr_simulate(), D3D12 != null ? 1 : 0);
            Native.guvr_log("Unity " + Application.unityVersion + ", " + SystemInfo.graphicsDeviceVersion + ", color space " + QualitySettings.activeColorSpace);
            Cfg.Tell(); try { Stripped.Check(); } catch (Exception e) { Native.guvr_log("stripping check: " + e.Message); }
#if DEV && !UNITY4 && !IL2CPP
            if (Cfg.B("RescueTest", false)) Bare.TestRescue();
#endif
            Dx11 = dx.StartsWith("Direct3D 11"); { /* Unity 5.5 and later keep depth reversed on Direct3D 11: near planes close to the eye cost no precision there */ string[] ver = Application.unityVersion.Split('.'); int ma = 0, mi = 0; if (ver.Length > 1) { int.TryParse(ver[0], out ma); int.TryParse(ver[1], out mi); } RevZ = D3D12 != null || Dx11 && (ma > 5 || ma == 5 && mi >= 5); } if (!Dx11 && D3D12 == null && !dx.StartsWith("Direct3D 9")) { Native.guvr_log("needs Direct3D 11 or 9"); Native.guvr_status("NEED_D3D11"); return; }
            EyeDepth.Enable();
            if (!Dx11 && D3D12 == null && Native.guvr_was_early() == 0 && Cfg.B("Early9", true)) { Native.guvr_log("Direct3D 9: Uni2VR has to be there from the start"); Native.guvr_status("NEED_EARLY"); return; }
            try { InputTable.Load(); } catch (Exception e) { Native.guvr_log("input table: " + e.Message); }
#if IL2CPP
            // The legacy input, cursor and culling hooks call Unity icalls
            // directly. Only the shared OS input path is available on Win32.
            if (IntPtr.Size == 8)
            {
#endif
            try { Native.guvr_pad_init(Handle(typeof(Input))); } catch (Exception e) { Native.guvr_log("gamepad: " + e.Message); }
#if UNITY4
            Native.guvr_cursor_init(Handle(typeof(Screen)), 1);
#else
            Native.guvr_cursor_init(Handle(typeof(Cursor)), 0);
#endif
            try { Native.guvr_cull_init(Handle(typeof(GeometryUtility))); } catch (Exception e) { Native.guvr_log("culling: " + e.Message); }
#if IL2CPP
            }
            new Rig().Wake();
#else
            GameObject go = new GameObject("GUVR");
            UnityEngine.Object.DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<Rig>(); go.AddComponent<GuiBegin>(); go.AddComponent<GuiEnd>();
#endif
            Native.guvr_status("Active in game, waiting for the headset");
        }
    }

#if !IL2CPP
    // Old IMGUI interfaces draw straight to the screen: first and last OnGUI call redirect them into a texture.
    // OnGUI also is the first moment after the flat rendering: coroutines that wait for the end of the frame come later, and film sequences switch their cameras there.
    public class GuiBegin : MonoBehaviour { void OnGUI() { if (Rig.I != null) Rig.I.ResumeFlat(); Bare.GuiDepth(int.MaxValue); if (Event.current.type == EventType.Repaint && Rig.I != null) Rig.I.BeginGui(); } }
    public class GuiEnd : MonoBehaviour { void OnGUI() { Bare.GuiDepth(int.MinValue); if (Event.current.type == EventType.Repaint && Rig.I != null) { Rig.I.EndGui(); } } }

#else
    public class RigBase
    {
        protected static T[] FindObjectsOfType<T>() where T : UnityEngine.Object { return UnityEngine.Object.FindObjectsOfType<T>(); } protected static UnityEngine.Object[] FindObjectsOfType(Type t) { return UnityEngine.Object.FindObjectsOfType(t); }
        protected static void Destroy(UnityEngine.Object o) { UnityEngine.Object.Destroy(o); } protected static void DontDestroyOnLoad(UnityEngine.Object o) { UnityEngine.Object.DontDestroyOnLoad(o); }
    }
#endif

#if IL2CPP
    public partial class Rig : RigBase
#else
    public partial class Rig : MonoBehaviour
#endif
    {
        const int UiLayerMask = 1 << 5;
        RenderTexture probe, uiRT, uiWT; IntPtr uiWPtr; readonly RenderTexture[] eye = new RenderTexture[2]; readonly IntPtr[] eyePtr = new IntPtr[2]; IntPtr uiPtr;
        bool ready; int w, h; readonly float[] f = new float[23]; IntPtr renderEvent; readonly IntPtr[] foveaEvent = new IntPtr[3];
        bool haveCenter; Vector3 center; float centerYaw;
        float close = 1, closeWant = 1, closeAt; public float userScale = 1, autoScale = 1, uiHeight, uiScale = 1; public float worldScale { get { return userScale * autoScale * close; } } public bool lockHorizon; public static Rig I; Controls ctl; bool rendering; Vector3 uiCenter; float nextDebug; Camera main;
        Camera uiCam; readonly List<Canvas> canvases = new List<Canvas>(); string lastCams = ""; int errors;

        internal struct Shot { public Camera cam; public Vector3 pos, real; public Quaternion rot; public Vector3 lp; public Quaternion lr; public Rect rect; public bool over; public float fov; public RenderTexture rt; }
        readonly List<Shot> world = new List<Shot>(); readonly List<Camera> ui = new List<Camera>();

        public static void Log(string s) { Native.guvr_log(s); }

#if IL2CPP
        public void Wake()
#else
        void Awake()
#endif
        {
            I = this; ReadCfg(); ctl = new Controls(this);
#if !IL2CPP && !UNITY4 && !UNITY43
            ListenUnity();
#endif
            renderEvent = Native.guvr_render_event();
            for (int i = 0; i < foveaEvent.Length; ++i) foveaEvent[i] = Native.guvr_fovea_event(i);
#if IL2CPP
            Host.Start(this);
#else
            Canvas.willRenderCanvases += PauseFlat; StartCoroutine(Loop());
#endif
        }

        // values that the in-game menu changes while playing
        string keepFx; bool taa; int msaa = 1; float resScale = 1, baseRes = 1, autoRes = 1;
        public void Apply()
        {
            userScale = Cfg.F("WorldSize", 1f); lockHorizon = Cfg.B("LockHorizon", true); uiHeight = Cfg.F("UiHeight", 0); uiScale = Cfg.F("UiScale", 1f); string k = Cfg.S("KeepEffects", ""); if (k != keepFx) { keepFx = k; Effects.ReadCfg(); }
            Entry.FoveationOptions();
            string a = Cfg.S("AntiAliasing", "smaa").ToLower(); if (a == "taa" || a.StartsWith("msaa")) a = "calm"; if (a == "ssaa") a = "smaa";   /* no longer offered, still in old profiles */ taa = a == "calm" || a == "calmsharp"; taaSharp = a == "calmsharp"; smooth = a != "none"; baseRes = Cfg.F("ResolutionScale", 1f); if (!Cfg.B("ResolutionAuto", false)) autoRes = 1; resScale = Mathf.Clamp(baseRes * autoRes * memRes, .3f, 2.5f); if (Cfg.S("Reticle", "auto") == "0") { Cfg.Set("Reticle", "auto"); Cfg.Set("ReticleShow", "never"); } Native.guvr_symmetric(Fixes.On(Fix.SameEyes) && !Cfg.B("SkipEdge", false) ? 1 : 0); Native.guvr_front(Cfg.B("KeepFront", false) ? 1 : 0); calmShake = Array.IndexOf(Cfg.List("KeepEffects"), "camerashake") < 0; ResetHandContact(); Native.guvr_lefty(Cfg.S("MainHand", "right") == "left" ? 1 : 0); Lang.Use(Cfg.S("Language", "en")); Native.guvr_menu_font(Lang.Font); Quality.Changed(); Native.guvr_post(a == "fxaa" ? 1 : a == "none" ? 0 : a == "calm" ? 4 : a == "calmsharp" ? 5 : 2, Cfg.F("Sharpness", .5f)); Native.guvr_tone((1 - Mathf.Clamp(Cfg.F("Contrast", 1), .5f, 1.5f)) * .25f);
        }
        bool smooth, calmShake = true; // games drawn the simple way may smooth their edges in hardware: the eyes get what the game has chosen
        void GameMsaa() { int n = !smooth || main == null ? 1 : Mathf.Clamp(Quality.Samples(main), 1, 4); msaa = n > 2 ? 4 : n > 1 ? 2 : 1; }

        // ---- frames per second, and a resolution that follows them ----
        float fpsTime, fpsSum, fpsOld, autoAt, autoWait; int fpsCount, autoIdle; public float Fps = 60; void Count()
        {
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime; if (dt <= 0 || dt > .3f) { fpsTime = now; fpsSum = 0; fpsCount = 0; return; } fpsSum += dt; fpsCount++; if (now - fpsTime < .5f) return; float one = fpsSum / fpsCount; Fps = 1 / one; fpsTime = now; fpsSum = 0; fpsCount = 0;
            float want = Native.guvr_period(); if (!Cfg.B("ResolutionAuto", false) || want < .004f || ctl.menu.open || ctl.mode == Controls.Mode.Menu || now < autoAt) { autoSum = 0; autoN = 0; return; } autoSum += one; if (++autoN < 5) return; float avg = autoSum / autoN; autoSum = 0; autoN = 0;
            if (avg > want * 1.12f && (autoRes > .61f || autoIdle > 0))
            {
                // Four steps down without any gain: the processor is the brake, less detail would be for nothing. One or two steps say little, a headset goes from half its rate to the full one at once.
                if (fpsOld > 0 && avg > fpsOld * .94f) { if (++autoIdle > 3 || autoRes < .61f) { autoRes = Mathf.Min(1, autoRes + .1f * autoIdle); autoIdle = 0; fpsOld = 0; autoAt = now + 90; autoWait = now + 90; resScale = Mathf.Clamp(baseRes * autoRes * memRes, .3f, 2.5f); Log("resolution: lowering it does not help, the processor is the limit. Back to " + Mathf.RoundToInt(autoRes * 100) + " %"); return; } } else autoIdle = 0;
                fpsOld = avg; autoRes -= .1f; autoAt = now + 2; autoWait = now + 30;
            }
            else if (avg < want * 1.03f && autoRes < .99f && now > autoWait) { fpsOld = 0; autoIdle = 0; autoRes = Mathf.Min(1, autoRes + .1f); autoAt = now + 2; autoWait = now + 20; } else return;
            resScale = Mathf.Clamp(baseRes * autoRes * memRes, .3f, 2.5f); Log("resolution follows the frame rate: " + Mathf.RoundToInt(autoRes * 100) + " % at " + (1 / avg).Txt("F0") + " frames per second");
        }
        float autoSum; int autoN;
        // ---- video memory: while a level loads, the old and the new one lie in it side by side, and our pictures on top can be too much (the game ends or freezes). ----
        // Close to the limit the pictures for the eyes shrink at once, and grow back when there has been room again for a while.
        float memRes = 1, memCalm, memAt, memLast; readonly float[] vram = new float[2]; void VideoMemory()
        {
            if (!Fixes.On(Fix.MemorySafe) || Native.guvr_vram(vram) == 0) return; float now = Time.unscaledTime, part = vram[0] / vram[1], rise = (vram[0] - memLast) / Mathf.Max(.05f, now - memAt); memAt = now; memLast = vram[0]; float to = memRes;
            if (part > .97f) to = .5f; else if (part > .92f || part > .85f && rise > 500) to = Mathf.Min(memRes, .7f); if (to < memRes) { memCalm = now; Memory(to, part); return; }
            if (memRes >= 1) return; if (part > .8f || rise > 100) { memCalm = now; return; } if (now - memCalm > (memRes < .7f ? 2 : 4)) { memCalm = now; Memory(memRes < .7f ? .7f : 1, part); }
        }
        void Memory(float to, float part) { bool less = to < memRes; memRes = to; resScale = Mathf.Clamp(baseRes * autoRes * memRes, .3f, 2.5f); if (less) MakeEyes(); Log("video memory " + Mathf.RoundToInt(vram[0]) + " of " + Mathf.RoundToInt(vram[1]) + " MB (" + Mathf.RoundToInt(part * 100) + " %): eye pictures at " + Mathf.RoundToInt(memRes * 100) + " %"); }

        // ---- the log: how things stand, whenever something about it changed, and at the latest once a minute ----
        string stateWas = ""; float stateAt; readonly float[] mouseAt = new float[2]; void State()
        {
            string s = "mode " + ctl.mode + (ctl.firstPerson ? ", first person" : ", third person") + (ctl.desk ? ", played with real gamepad or keyboard" : "") + ", buttons " + UiProbe.flat + "+" + UiProbe.world.Count + (UiProbe.menu ? " (menu)" : "") + ", mouse " + (Mouse.Locked ? "locked" : "free") + (Mouse.Visible ? " visible" : " hidden") + (Time.timeScale == 0 ? ", time stands still" : "") + ", world cameras " + world.Count + ", UI cameras " + ui.Count + ", canvases " + canvases.Count + (OnScreen ? ", UI from the window" : "") + (guiRT != null ? ", old GUI" : "") + (main != null ? ", main camera " + main.name : ", no main camera") + ", window " + Screen.width + "x" + Screen.height;
            float now = Time.unscaledTime; if (s == stateWas && now < stateAt) return; stateWas = s; stateAt = now + 60; Log("state: " + s + "; " + Mathf.RoundToInt(Fps) + " fps" + (Cfg.B("ShowFps", false) && load[0] >= 0 ? " (CPU " + (int)load[0] + " %, GPU " + (int)load[1] + " %)" : "") + ", memory " + (int)Native.guvr_memory() + " MB" + (Native.guvr_vram(vram) != 0 ? ", video memory " + (int)vram[0] + " of " + (int)vram[1] + " MB" : ""));
        }
        public void ReadCfg()
        {
            if (Bind.Settle(Cfg.Set)) Log("button mapping: something was assigned twice, sorted out"); Apply(); pinned.Clear();
            foreach (string e in Cfg.List("SetFields"))   // Namespace.Class.field=number
            {
                int q = e.IndexOf('='), d = q < 0 ? -1 : e.LastIndexOf('.', q); if (d < 1) continue; Type t = FindType(e.Substring(0, d));
                FieldInfo fi = t == null ? null : t.GetField(e.Substring(d + 1, q - d - 1), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); Log("SetFields " + e + (fi != null ? " ok" : " not found")); if (fi == null) continue;
                Pin p; p.type = t; p.field = fi; p.value = Convert.ChangeType(float.Parse(e.Substring(q + 1), System.Globalization.CultureInfo.InvariantCulture), fi.FieldType); p.targets = new List<UnityEngine.Object>(); pinned.Add(p);
            }
        }
        struct Pin { public Type type; public FieldInfo field; public object value; public List<UnityEngine.Object> targets; }
        readonly List<Pin> pinned = new List<Pin>();
        // Every camera drawn by hand, our own UI camera too, makes Unity update the canvases again. Only the time between LateUpdate and the end of the frame may pause the cameras, or they would be off while the game's code runs.
        bool late;
#if IL2CPP
        // called by Host: the moment the game's canvases are laid out, and the end of the frame
        public void Canvases() { if (rendering) return; LateUpdate(); PauseFlat(); }
        public void EndOfFrame() { Gm.Mark("us: start"); try { Frame(); Hotkeys(); Mirror(); } catch (Exception e) { ResetRoom(); if (errors++ < 20) Log("frame error: " + e); } Il.Sweep(); }
        public void Quit() { OnApplicationQuit(); }
#endif
        void FixedUpdate() { if (ready && Fixes.On(Fix.WalkPerStep)) Native.guvr_walk_step(); }   // keys between two directions: one share per physics step (pad.cpp)
        void LateUpdate() { late = true; FovAgain(); if (ready) foreach (Pin p in pinned) foreach (UnityEngine.Object o in p.targets) if (o != null) p.field.SetValue(o, p.value);
#if UNITY43
            Canvas.Tell();   // no canvases, no message before drawing: this is the last moment we get
#endif
        }

        Material opaque; Material Opaque() { if (opaque == null) { Shader s = Shader.Find("Hidden/BlitCopy"); if (s != null) { opaque = new Material(s); opaque.hideFlags = HideFlags.HideAndDontSave; } } return opaque; }
        // Keyboard, whatever way the game itself reads it. Works without a headset too.
        readonly float[] noHands = new float[48]; void Hotkeys()
        {
            if (Native.guvr_hotkey(0x2D) != 0) ctl.menu.Desk();   // Ins opens, Del closes
            if (Native.guvr_hotkey(0x2E) != 0) ctl.menu.Close();
            if (Native.guvr_hotkey(0x23) != 0) { if (InPortal) centerAt = 0; haveCenter = false; Log("recenter"); }
            if (ctl.menu.open && ctl.menu.frame != Time.frameCount) { ctl.menu.Update(noHands, Time.unscaledDeltaTime); Cfg.FlushLater(); }
        }

#if !IL2CPP
        IEnumerator Loop()
        {
            WaitForEndOfFrame eof = new WaitForEndOfFrame();
            while (true)
            {
                yield return eof;
                try { frameWatch.Reset(); frameWatch.Start(); Frame(); Hotkeys(); Mirror(); frameMs = (float)frameWatch.Elapsed.TotalMilliseconds; }
                catch (Exception e) { ResetRoom(); if (errors++ < 20) Log("frame error: " + e); }
            }
        }

#endif
        static bool KeyHeld(KeyCode k) { try { return Input.GetKey(k); } catch (Exception) { return false; } }   // for the log only; refused by games on the new input system alone
        StereoPortal portal;
        public bool InPortal { get { return portal != null; } }
        bool portalUnavailable;
        float retryPortal;
        bool BeginView(int slot)
        {
            // Latch the selection for the whole pair, including changes made
            // by the settings menu while the controllers are being processed.
            bool want = Cfg.B("StereoPortal", false);
            int state = want ? Native.guvr_portal_state(slot) : 0;
            if (state < 0)
            {
                if (!portalUnavailable) Log("Stereo Portal unavailable, using the normal view");
                want = false;
            }
            portalUnavailable = state < 0;
            if (want != InPortal)
            {
                portal = want ? new StereoPortal() : null;
                haveCenter = false;
                centerAt = 0;
                cursorInWorld = carrying = OnWorldButton = false;
                WorldButton = null;
                ResetHandContact();
                ctl.ChangeView();
                mid.Reset();
                midGone = 0;
            }
            if (InPortal && !StereoPortal.Tracked(state == 1, HeadPos(0), HeadPos(1), HeadRot(0), HeadRot(1), f)) return false;
            int recenter = Native.guvr_take_recenter();
            if (InPortal ? (recenter & 2) != 0 : recenter != 0)
            {
                ResetHandContact();
                ctl.ResetTwoHand();
                centerAt = Time.unscaledTime + .7f;
            }
            if (centerAt > 0 && Time.unscaledTime > centerAt) { centerAt = 0; haveCenter = false; }
            if (!haveCenter) { CenterView(); if (ctl.menu.open) ctl.menu.Place(); }
            return !InPortal || portal.Pair(HeadPos(0), HeadPos(1), HeadRot(0), HeadRot(1), f);
        }

        void SkipView()
        {
            ResetHandContact();
            if (InPortal) ctl.Suspend();
            else ctl.ResetTwoHand();
        }

        void Frame()
        {
            if (screen12 != null) CaptureScreen12();
            Hitches(); late = false; ResumeFlat(); SkinBack(); FovBack(); if (Entry.D3D12 != null && !Entry.D3D12.Finish()) { UiHome(); return; }
            int state = GameVr.Gone() ? Native.guvr_poll() : 0;
            if (state == 3) ctl.RestorePhysicalPad();
            if (state != 2) ResetRoom();
            if (state == 1 && !Setup()) { UiHome(); return; }
            if (state == 0 || state == 3) { SkipView(); UiHome(); if (ready) { ready = false; RestoreCanvases(); Veil.Restore(); if (state != 3 || Entry.D3D12 == null) Native.guvr_status("Headset disconnected, waiting"); } return; }
            Effects.FrameLimits();
            int slot = Native.guvr_begin_frame(f); if (slot == -3) { UiHome(); return; } if (slot < 0 || f[22] <= .5f) ResetRoom();
            if (slot == -2) { if (lastSlot >= 0) Native.Submit(renderEvent, lastSlot); return; } if (slot >= 0) lastSlot = slot;
            if (slot < 0) { SkipView(); UiHome(); return; } { int ew, eh; Native.guvr_eye_size(out ew, out eh); if (ew > 0 && (ew != baseW || eh != baseH)) { baseW = ew; baseH = eh; MakeEyes(); } }
            IntPtr l = IntPtr.Zero, r = IntPtr.Zero, u = IntPtr.Zero, mn = IntPtr.Zero, uw = IntPtr.Zero; float[] quad = null;
            try
            {
                if (f[22] > 0.5f)
                {
                    if (!BeginView(slot))
                    {
                        SkipView();
                        Native.guvr_cull(0, null, 0, 0, null, 0);
                        CullingOff();
                        // Keep launcher changes available on either side of
                        // the plane, even when there is no pose to render.
                        if (Time.unscaledTime >= retryPortal)
                        {
                            retryPortal = Time.unscaledTime + .5f;
                            Cfg.FlushLater();
                            if (Cfg.Reload()) ReadCfg();
                        }
                        return;
                    }
                    Count(); CheckEyes(); if (!InPortal) Settle(); Cfg.FlushLater(); RunJobs();
                    Gm.Mark("us: collect"); Collect(); int ms = MainShot(); bool w3 = ms >= 0; if (w3 && main != world[ms].cam) { main = world[ms].cam; ResetHandContact(); ctl.Reset(); sameView = 0; foreach (Job j in jobs) j.next = 0; burst = true; Slow.Forget(); crossAll = null; Person(); }
                    Level(w3); mainYaw = w3 ? Yaw(world[ms].rot) : 0; AutoMid(ms, Time.unscaledDeltaTime); if (!ctl.firstPerson && ms >= 0) Body.Watch(ctl.Walking, world[ms].real, Time.unscaledDeltaTime); Gm.Mark("us: controls"); ctl.Update(w3, w3 ? world[ms].real : Vector3.zero, w3 ? world[ms].rot : Quaternion.identity, ctl.viewYaw + Mathf.DeltaAngle(centerYaw, RoomYaw(HeadRot(0))), Time.unscaledDeltaTime); Lean(w3, w3 ? world[ms].rot : Quaternion.identity, Time.unscaledDeltaTime);
                    WalkRoom(ms, slot);
                    NewInput.Frame(); NewInput.Watch(); NewInput.List(); Rewired.Frame(); FollowHud(); Ears.Place(ms < 0 ? Vector3.zero : bodyOn ? world[ms].pos : world[ms].real, Room() * (Head() - center) * worldScale, ToWorld(HeadRot(0)), bodyOn);
                    string dbg = Cfg.S("Debug", "0"); if (dbg != "0" && Bare.AnyKeyDown) foreach (KeyCode k in new KeyCode[] { KeyCode.Return, KeyCode.Space, KeyCode.Escape, KeyCode.E, KeyCode.Mouse0, KeyCode.Mouse1, KeyCode.JoystickButton0, KeyCode.JoystickButton7 }) if (Input.GetKeyDown(k)) Log("game sees " + k + (k == KeyCode.Mouse0 ? " at " + Input.mousePosition : "")); if (dbg != "0" && (dbg == "2" || Time.unscaledTime > nextDebug)) { nextDebug = Time.unscaledTime + .5f; Log(ctl.Debug() + (w3 ? " pos " + world[ms].pos.Txt("F2") + " cam " + world[ms].real.Txt("F2") : "") + " W=" + KeyHeld(KeyCode.W) + " Up=" + KeyHeld(KeyCode.UpArrow) + (Mouse.Locked ? " locked" : " free")); }
                    if (!InPortal) UpdateHandContact(ms);
                    Gm.Mark("us: aim, ui"); Aim(); HideUi(); NoScreen(); Alive(eye[0], ref eyePtr[0]); Alive(eye[1], ref eyePtr[1]); Alive(uiRT, ref uiPtr); Alive(uiWT, ref uiWPtr); Jitter();
                    // These draws write color only. Use the same decision for both eyes and depth capture.
                    drawReticle = aimShot >= 0;
                    drawLaser = !InPortal && (ctl.menu.pointing || (ctl.rayOn && Cfg.B("AimShow", true))) && Cfg.B("AimBeam", true);
#if !IL2CPP && !UNITY4
                    depthPass.scene = Entry.Rates;
#endif
                    depthPass.Begin(slot, drawReticle, drawLaser);
                    Native.guvr_cull(0, null, 0, 0, null, 0); CullingOff(); LookForFilm(); if (!OnScreen) Pixels.Away(uiCam, canvases); bool uiLast = w3 && Quality.Hd && byHand.Count == 0 && Fixes.On(Fix.UiLast); Gm.Mark("us: render ui"); if (!uiLast) RenderUi(); Gm.Mark("us: before eyes");
                    Native.guvr_panel(ctl.cursorOn && !cursorInWorld ? 8 : 0); Native.guvr_curve(PanelRadius()); Native.guvr_hud_live(folLive && folOn && !HudInWorld ? 1 : 0);
                    Native.guvr_cull(0, null, 0, 0, null, 0); CullingOff();
                    try
                    {
                        Effects.BeforeEyes(); if (w3) { Twins.Look(world[ms].cam, world[ms].real, world[ms].rot, world[ms].fov); Domes.Look(world[ms].real); } Pinned.Begin(); foreach (Shot q in world) if (!q.over) Pinned.Set(q.cam, q.real, q.rot, q.pos, Anchor(q), q.fov, ctl.mode == Controls.Mode.Menu, worldScale); ByHand(uiRT); bool noHud = HudOff(w3, w3 ? world[ms].real : Vector3.zero); Native.guvr_hud_off(noHud ? 1 : 0); HudHide.Look(noHud, world, w3 ? world[ms].cam : null, w3 ? world[ms].real : Vector3.zero, w3 ? world[ms].rot : Quaternion.identity, worldScale); drawnBy.Clear(); foreach (Shot q in world) if (q.cam != null) drawnBy.Add(q.cam); try { TwoSizes.Before(drawnBy); Pinned.On(); HudHide.On(); if (w3 && !InPortal && !Tilted) Billboards.On(ToWorld(Head()), mainYaw); FarOut(ms); Gm.Mark("drawing the left eye"); RenderEye(0); ByHand(uiWT); Gm.Mark("drawing the right eye"); if (Quality.Hd) Hdrp.Again(); RenderEye(1); if (uiLast) { Gm.Mark("panel"); Pinned.Off(); RenderUi(); } /* in HDRP the first camera of a frame decides about the light of the sky, and the panel has no sky */ Gm.Mark("Uni2VR"); } finally { TwoSizes.After(); FarBack(); ByHand(null); HudHide.Off(); Pinned.Off(); Billboards.Off(); Domes.Off(); }
                    }
                    finally { Effects.AfterEyes(); }
                    Body.Show(); if (!InPortal) { FovWide(ms); WideCulling(ms); } Entry.Keep();
                    quad = QuadPose(); More(ms); l = eyePtr[0]; r = eyePtr[1]; u = uiPtr; uw = uiWPtr; if (ctl.menu.open) mn = new IntPtr(1);
                }
                else SkipView();
            }
            finally
            {
                UiHome(); Body.Show(); RenderTexture.active = null;   // a texture left active crashes the game when it is released later
                if (Entry.D3D12 != null) {
#if !IL2CPP && !UNITY4
                    if (Entry.Rates != null) Entry.Rates.FinishPair();
#endif
                    mirOk = false;
                    if (l != IntPtr.Zero && !OnScreen && Screen.width >= 64) {
                        try { Panel(ref mirRT, ref mirPtr); mirOk = Entry.D3D12.ReadMirror(slot, mirRT); }
                        catch (Exception) { mirOk = false; }
                    }
                    ctl.menu.OnMonitor(mirOk);
                    ShowLoad();
                    Entry.D3D12.Copy(slot, l == IntPtr.Zero || r == IntPtr.Zero ? null : eye,
                        u == IntPtr.Zero ? null : uiRT, uw == IntPtr.Zero ? null : uiWT, mn != IntPtr.Zero, quad, more);
                } else {
                    if (l != IntPtr.Zero) AskMirror(); ctl.menu.OnMonitor(mirOk); ShowLoad(); Native.guvr_set_frame(slot, l, r, u, mn, uw, quad, l == IntPtr.Zero ? null : more);
                    Native.Submit(renderEvent, slot);
                }
                Gm.Mark("the game");   // always, otherwise the XR frame stays open
            }
        }

        public bool FirstPerson { get { return ctl != null && ctl.firstPerson; } } public Transform PlayerBody { get { return bodyRoot; } } void UiHome() { if (!OnScreen) Pixels.Home(uiCam, canvases); } public bool GameCursor { get { return !OnScreen && Pixels.Cursor(uiCam); } }

        // ---- searches through the scene: never more than one per frame, and the longer one takes the rarer it runs. All at once they were a hitch several times a second in large scenes. ----
        int lastSlot = -1; class Job { public string name, mark; public float every, next, cost; public Act run; public Steps steps; public IEnumerator at; public float spent; public bool told; public float max, sum; public int count; } delegate IEnumerator Steps();
        // Debug: every picture that took much longer than usual, with the search of ours that ran in it, and every 20 seconds what the searches cost
        float hitchMs, hitchUsual, hitchTell, frameMs; string hitchJob = ""; int hitches, hitchOurs; readonly System.Diagnostics.Stopwatch frameWatch = new System.Diagnostics.Stopwatch();
        void Hitches()
        {
            if (Cfg.S("Debug", "0") == "0") return; float d = Time.unscaledDeltaTime * 1000, now = Time.unscaledTime; if (d <= 0) return; if (hitchUsual == 0) hitchUsual = d;
            if (d > hitchUsual * 1.7f && d > hitchUsual + 10) { hitches++; if (hitchMs > (d - hitchUsual) * .4f) hitchOurs++; Log("hitch " + d.Txt("F0") + " ms, usual " + hitchUsual.Txt("F0") + ", search '" + hitchJob + "' " + hitchMs.Txt("F1") + " ms, all of Uni2VR " + frameMs.Txt("F0") + " ms"); } else hitchUsual = Mathf.Lerp(hitchUsual, d, .05f);
            hitchMs = 0; hitchJob = ""; if (now < hitchTell) return; string s = ""; List<Job> l = new List<Job>(jobs); l.Sort(delegate(Job a, Job b) { return b.sum.CompareTo(a.sum); }); foreach (Job j in l) { if (j.max > 1) s += " " + j.name + " " + j.count + "x max " + j.max.Txt("F0") + " sum " + j.sum.Txt("F0") + ","; j.max = j.sum = 0; j.count = 0; }
            if (hitchTell > 0) Log("hitches in 20 s: " + hitches + ", from searches " + hitchOurs + ", usual " + hitchUsual.Txt("F0") + " ms; searches (ms):" + s); hitches = hitchOurs = 0; hitchTell = now + 20;
        }
        readonly List<Job> jobs = new List<Job>(); bool burst = true; readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        void Job_(string n, float every, Act a) { Job j = new Job(); j.name = n; j.mark = "Uni2VR, search " + n; j.every = every; j.run = a; jobs.Add(j); }
        // Searches that take long in a big world go in small steps, a little in every picture: all at once they held the game for up to half a second, again and again (Sunkenland).
        void Job_(string n, float every, Steps a) { Job_(n, every, (Act)null); jobs[jobs.Count - 1].steps = a; }
        void Step(Job j, float now, float most)
        {
            Gm.Mark(j.mark); if (j.at == null) { j.at = j.steps(); j.spent = 0; } watch.Reset(); watch.Start(); bool more = true;
            try { do more = j.at.MoveNext(); while (more && watch.Elapsed.TotalMilliseconds < most); } catch (Exception e) { more = false; if (errors++ < 20) Log(j.name + ": " + e); }
            float ms = (float)watch.Elapsed.TotalMilliseconds; j.spent += ms; j.sum += ms; j.count++; if (ms > j.max) j.max = ms; if (ms > hitchMs) { hitchMs = ms; hitchJob = j.name; } if (more) return;
            j.at = null; j.next = now + Mathf.Clamp(j.spent * .03f, j.every, j.every * 5);
        }
        void MakeJobs()
        {
            Job_("settings", .3f, delegate { Fixes.Look(); if (Cfg.Reload()) { Log("config reloaded"); ReadCfg(); Hurry(); } }); Job_("canvases", .5f, ScanCanvases); Job_("pixels", .3f, delegate { if (!OnScreen) Pixels.Scan(uiCam, canvases); }); Job_("twins", 1, delegate { Twins.Scan(); Twins.Hook(Hook); }); Job_("domes", 2, (Steps)Domes.Scan); Job_("sprites", .5f, delegate { Billboards.Scan(main != null ? main.transform : null, mainYaw); }); Job_("effects", .5f, delegate { Effects.Scan(Bare.AllCameras); }); Job_("menu", .3f, delegate { UiProbe.Scan(uiCam, ui, main); });
            Job_("fields", 1, delegate
            {
                foreach (Pin p in pinned) { p.targets.Clear(); p.targets.AddRange(FindObjectsOfType(p.type)); }
                foreach (string e in Cfg.List("ShaderFloats")) { int q = e.IndexOf('='); if (q > 0) Shader.SetGlobalFloat(e.Substring(0, q), float.Parse(e.Substring(q + 1), System.Globalization.CultureInfo.InvariantCulture)); }
            });
#if UNITY4
            if (Entry.Dx11) Job_("shaders", 1, ShaderRescue.Scan);
#endif
            Job_("video memory", .2f, VideoMemory); Job_("state", 3, State); Job_("volumes", 2, (Steps)Effects.ScanVolumes); Job_("crosshair", 2, (Steps)FindCrosshair); Job_("center cursor", 1, FindCenter); Job_("shakers", 2, Shakers); Job_("bobbing", 2, Bobbers); Job_("veil", 2, (Steps)Veil.Scan); Job_("memory", 2, MemoryGuard.Check); Job_("pictures", .1f, MemoryGuard.Pictures); Job_("idle cameras", 2, FindIdleCams); Job_("window", 2, FitWindow); Job_("quality", 2, delegate { GameMsaa(); Quality.Scan(); }); Job_("ears", 1, Ears.Scan); Job_("figures", 2, delegate { int m = MainShot(); if (m >= 0) Figures.Look(ToWorld(Head()), worldScale); }); Job_("held", 1, delegate { FindHeld(); ScanArms(); }); Job_("trees", 3, Quality.ScanTrees); Job_("old gui", 2, delegate { OldGui.Scan(ctl.firstPerson, main); if (Cfg.S("Debug", "0") != "0") Inspect(); });
            Job_("old gui use", 4, delegate { if (canvases.Count + ui.Count == 0) oldGui = UsesOldGui(); }); Job_("person", 1, Person); Job_("figure", 2, delegate { int m = MainShot(); if (m >= 0 && !ctl.firstPerson) Body.Search(world[m].real, world[m].rot); }); Job_("eye height", .2f, AutoScale);
        }
        // a setting was changed: every search runs again at once, one per frame, first what the player waits for
        public void Hurry() { Slow.Forget(); Surfaces.Forget(); foreach (Job j in jobs) j.next = j.name == "held" || j.name == "effects" || j.name == "volumes" || j.name == "veil" || j.name == "crosshair" || j.name == "quality" ? -1 : 0; Body.Hurry(); }
        // another weapon came into the hand: its arms are looked for at once, not only when it is their turn
        int heldSig; void NewHeld() { int sig = 0; foreach (Shot s in world) { if (s.cam == null) continue; Transform t = s.cam.transform; for (int c = 0; c < t.childCount; c++) { Transform k = t.GetChild(c); if (k.gameObject.activeInHierarchy) sig = sig * 31 + k.GetInstanceID(); } } if (sig == heldSig) return; heldSig = sig; foreach (Job j in jobs) if (j.name == "held") j.next = -1; }
        void RunJobs()
        {
            NewHeld(); WatchLoose();
            if (jobs.Count == 0) MakeJobs(); float now = Time.unscaledTime; Job pick = null;
            Job half = null; foreach (Job j in jobs) if (j.at != null) { half = j; break; }
            if (half != null) Step(half, now, burst ? 6 : 1.5f);
            foreach (Job j in jobs) { if (now < j.next || j.steps != null && (half != null || j.at != null)) continue; if (burst && j.steps == null) Run(j, now); else if (pick == null || j.next < pick.next) pick = j; }
            if (pick != null && pick.steps != null) Step(pick, now, burst ? 6 : 1.5f); else if (!burst && pick != null) Run(pick, now); burst = false; Gm.Mark("Uni2VR");
        }
        void Run(Job j, float now)
        {
            Gm.Mark(j.mark); watch.Reset(); watch.Start(); try { j.run(); } catch (Exception e) { if (errors++ < 20) Log(j.name + ": " + e); } float ms = (float)watch.Elapsed.TotalMilliseconds; j.cost = j.cost == 0 ? ms : Mathf.Lerp(j.cost, ms, .4f); j.sum += ms; j.count++; if (ms > j.max) j.max = ms; if (ms > hitchMs) { hitchMs = ms; hitchJob = j.name; }
            j.next = now + Mathf.Clamp(j.cost * .3f, j.every, j.every * 5); if (!burst && j.cost > 3 && !j.told) { j.told = true; Log("search '" + j.name + "' takes " + j.cost.Txt("F1") + " ms, now every " + (j.next - now).Txt("F1") + " s"); }
        }
        // One glance is no proof: the body may be switched off for a moment, or somebody else stands in the camera. With the same camera the answer only changes when it stays different for a while.
        int sameView, otherView, calmView; Camera askedCam; void Person()
        {
            if (main == null) return; if (sameView > 4 && sameView++ % 5 != 0) return; Transform body = bodyRoot; CharacterController man = who; bool fp = IsFirstPerson(main), fresh = askedCam != main; askedCam = main;
            if (!fp && ctl.firstPerson && !fresh && body != null && main.transform.IsChildOf(body) && Vector3.Distance(main.transform.position, body.position) < 2.5f * worldScale) { fp = true; bodyRoot = body; who = man; }
            /* a wall may push the camera into the figure for some seconds: the longer it has been seen from behind, the more proof it takes */ if (otherView == 0) calmView = fresh ? 0 : sameView; sameView = fp == ctl.firstPerson ? sameView + 1 : 0; if (fp == ctl.firstPerson) otherView = 0; else if (!fresh && ++otherView < (ctl.firstPerson ? 4 : Mathf.Min(8, 2 + calmView / 8))) { if (ctl.firstPerson) { bodyRoot = body; who = man; } return; } otherView = 0;
            if (fp != ctl.firstPerson) { ctl.firstPerson = fp; autoScale = 1; tall = 0; heights.Clear(); steps.Clear(); Log("view: " + (fp ? "first person" : "third person" + (whyNot == "" ? "" : ", " + whyNot))); if (!fp) LogTree(main.transform); }
        }
        void OnApplicationQuit() {
            try {
                ResetRoom();
                if (Entry.D3D12 != null && Entry.D3D12.Finish()) {
#if !IL2CPP && !UNITY4
                    if (Entry.Rates != null) { Entry.Rates.Dispose(); Entry.Rates = null; }
#endif
                    Entry.D3D12.Reset();
                }
            }
            finally { Native.guvr_quit(); }
        }

        // ---- for the core: where the middle of the panel belongs in the world, and how the eyes stand in the world (temporal anti-aliasing) ----
        readonly float[] more = new float[44]; float jx, jy; int jn;
        static float Halton(int i, int b) { float f = 1, r = 0; while (i > 0) { f /= b; r += f * (i % b); i /= b; } return r; }
        // the picture shifts by up to half a pixel; mixed, that is as soft as a pixel wide. "Calm, sharper" shifts half as far: less calm on fine lines, clearly sharper
        bool taaSharp; void Jitter() { if (InPortal || !taa) { jx = jy = 0; return; } float k = taaSharp ? .5f : 1; jn = jn % 8 + 1; jx = (Halton(jn, 2) - .5f) * k; jy = (Halton(jn, 3) - .5f) * k; }
        void More(int ms)
        {
            Array.Clear(more, 0, more.Length);
            if (InPortal)
            {
                more[43] = 1;
                for (int i = 0; i < 2; i++)
                {
                    StereoPortal.View view = portal.eyes[i];
                    Put4(1 + i * 12, view.center);
                    Put4(5 + i * 12, view.right);
                    Put4(9 + i * 12, view.up);
                }
                return;
            }
            if (ms < 0) return; Shot s = world[ms]; Quaternion anchor = Anchor(s), unyaw = Quaternion.Euler(0, -centerYaw, 0); bool icon = aimShot >= 0 && ctl.mode == Controls.Mode.Aim && Fixes.On(Fix.HudCenter); more[0] = icon ? 1 : 0;
            Vector3 right = s.rot * Vector3.right, up = s.rot * Vector3.up; float d = Mathf.Max((aimPoint - s.pos).magnitude, .4f * worldScale), tall = 2 * d * Mathf.Tan(s.fov * .5f * Mathf.Deg2Rad); if (icon && !HudInWorld) { Vector3 pp; Quaternion pq; float pw, ph; UiPlane(out pp, out pq, out pw, out ph); tall = Mathf.Min(tall, d * ph / Mathf.Max(.3f, (pp - Head()).magnitude)); }   /* never larger than the rest of the HUD appears */
            bool item = carrying && ctl.cursorOn && cursorInWorld; /* the picture of the item hangs on the cursor: it is shown where the beam holds it, not on the panel */ if (item) { more[0] = 2; more[41] = ctl.cursor.x - .5f; more[42] = ctl.cursor.y - .5f; right = anchor * unyaw * HeadRot(0) * Vector3.right; up = anchor * unyaw * HeadRot(0) * Vector3.up; tall = 2 * Mathf.Max((carryPoint - s.real).magnitude, .4f * worldScale) * Mathf.Max(Mathf.Tan(s.fov * .5f * Mathf.Deg2Rad), .27f); /* never smaller than on the panel, however long the lens of the game */ }
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = s.pos + anchor * (unyaw * (HeadPos(i) - center) * worldScale); Quaternion q = anchor * unyaw * HeadRot(i); int o = 25 + i * 8; more[o] = 1; more[o + 1] = q.x; more[o + 2] = q.y; more[o + 3] = q.z; more[o + 4] = q.w; more[o + 5] = p.x / worldScale; more[o + 6] = p.y / worldScale; more[o + 7] = p.z / worldScale;
                if (!icon && !item) continue; float kx = jx, ky = jy; jx = jy = 0; Matrix4x4 m = Projection(i, .05f, 1000) * Matrix4x4.TRS(p, q, new Vector3(1, 1, -1)).inverse; jx = kx; jy = ky; Vector3 c = item ? carryPoint : aimPoint; Put4(1 + i * 12, m * new Vector4(c.x, c.y, c.z, 1)); Put4(5 + i * 12, m * new Vector4(right.x * tall, right.y * tall, right.z * tall, 0)); Put4(9 + i * 12, m * new Vector4(up.x * tall, up.y * tall, up.z * tall, 0));
            }
        }
        void Put4(int o, Vector4 v) { more[o] = v.x; more[o + 1] = v.y; more[o + 2] = v.z; more[o + 3] = v.w; }

        bool Setup()
        {
            if (probe == null) probe = new RenderTexture(16, 16, 0);
            if (!probe.IsCreated()) probe.Create();
            if (Native.guvr_create_session(probe.GetNativeTexturePtr(), 1f, out baseW, out baseH) == 0) return false;
            if (Entry.D3D12 != null) Entry.D3D12.Reset();
            MakeEyes(); haveCenter = false; ready = true; Native.guvr_status("VR active (" + w + " x " + h + " per eye)"); return true;
        }
        // Eye textures and the headset pictures follow the settings, only supersampling is scaled down by the core.
        int baseW, baseH, haveMsaa, wantMsaa; float haveScale, wantScale, eyesAt;
        void MakeEyes()
        {
            haveMsaa = wantMsaa = msaa; haveScale = wantScale = resScale; Native.guvr_out_scale(Mathf.Min(1, resScale)); /* above 100 % the headset gets its own size, scaled down with care by the core */ w = Mathf.Min(8192, (int)(baseW * resScale) & ~3); h = Mathf.Min(8192, (int)(baseH * resScale) & ~3);
            for (int i = 0; i < 2; i++)
            {
                if (eye[i] != null) { RenderTexture.active = null; eye[i].Release(); Destroy(eye[i]); }
                eye[i] = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32); eye[i].antiAliasing = msaa; eye[i].hideFlags = HideFlags.HideAndDontSave; eye[i].Create();
                eyePtr[i] = eye[i].GetNativeTexturePtr();
            }
            Native.guvr_source_size(eye[0].width, eye[0].height);
            Log("eye textures " + w + "x" + h + (msaa > 1 ? ", MSAA " + msaa + "x" : ""));
        }
        void CheckEyes()
        {
            if (wantMsaa != msaa || wantScale != resScale) { wantMsaa = msaa; wantScale = resScale; eyesAt = Time.unscaledTime + .3f; }
            if ((haveMsaa != msaa || haveScale != resScale) && Time.unscaledTime > eyesAt) MakeEyes();
        }
        // Without a connected monitor (switched off while playing in the headset) Unity starts with a picture of 0 x 0: no menu, no mouse
        float screenAt;
        void NoScreen() { if (Screen.width > 63 && Screen.height > 63 || Time.unscaledTime < screenAt) return; screenAt = Time.unscaledTime + 5; Log("no monitor, the game has no picture size: using 1280 x 720"); Plain.Size(1280, 720); }
        // Unity throws all render textures away when the game changes resolution, quality or anti-aliasing, the old pointer is dead then
        void Alive(RenderTexture t, ref IntPtr p) { if (t == null || t.IsCreated()) return; t.Create(); p = t.GetNativeTexturePtr(); Log("graphics settings changed, texture " + t.width + "x" + t.height + " renewed"); }
        public string EyeInfo() { return w + " x " + h; }
        static readonly PropertyInfo allowMsaa = typeof(Camera).GetProperty("allowMSAA");
        static void Allow(PropertyInfo p, Camera c, bool on) { if (p.CanWrite) p.SetValue(c, on, null); else Bare.Allow(c, p == allowMsaa, on); }

        // ---- poses: OpenXR is right handed (-Z forward), Unity left handed (+Z forward) ----
        Vector3 HeadPos(int i) { return new Vector3(f[i * 7], f[i * 7 + 1], -f[i * 7 + 2]); }
        Quaternion HeadRot(int i) { return new Quaternion(-f[i * 7 + 3], -f[i * 7 + 4], f[i * 7 + 5], f[i * 7 + 6]); }
        // direction in the game world, and in the room of the player
        public static float Yaw(Quaternion q) { return RoomYaw(Tilted ? Untilt * q : q); }
        static float RoomYaw(Quaternion q)
        {
            Vector3 d = q * Vector3.forward; if (Mathf.Abs(d.y) > 0.98f) d = (d.y > 0 ? -1f : 1f) * (q * Vector3.up);
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }
        float centerAt, mainYaw;
        public Vector3 Head() { return (HeadPos(0) + HeadPos(1)) * .5f; } public float LookYaw { get { return Yaw(ToWorld(HeadRot(0))); } } public Camera Main { get { return main; } } public float HeadYaw() { return RoomYaw(HeadRot(0)); } public Quaternion HeadTurn() { return HeadRot(0); } public Quaternion EyeTurn() { return ToWorld(HeadRot(0)); }
        public void Recenter()
        {
            // A controller shortcut can arrive after Pair. Never change the
            // HUD plane without changing both projections in the same frame.
            if (InPortal) { haveCenter = false; centerAt = 0; }
            else CenterView();
        }
        void CenterView()
        {
            ResetHandContact();
            ctl.ResetTwoHand();
            depthPass.recentered = true;
            ResetRoom();
            ctl.NoSlip();
            if (InPortal)
            {
                portal.Recenter(Head(), HeadRot(0), HeadRot(1));
                center = portal.Origin;
                centerYaw = RoomYaw(portal.Facing);
            }
            else { center = Straight(); centerYaw = RoomYaw(HeadRot(0)); }
            uiCenter = center;
            haveCenter = true;
        }
        // Where the eyes are once the player looks straight ahead: looking down carries them forward and down about the neck. Centring on that would leave them beside the place set for the camera as soon as the
        // player looks up again. Whoever lies on their back and looks up has no straight ahead, there the eyes count as they are.
        Vector3 Straight()
        {
            Quaternion h = HeadRot(0); Vector3 n = new Vector3(0, .1f, .1f); /* from the neck to the eyes */ return Head() + (Quaternion.Euler(0, RoomYaw(h), 0) * n - h * n) * Mathf.Clamp01((.8f - (h * Vector3.forward).y) / .3f);
        }
        // The player sets the place of the camera in the menu: from here on it counts from the middle, as after a re-center. Otherwise the value would also make up for where the head has wandered to since,
        // the next re-center takes that away, the camera is wrong again, and every correction adds to the last.
        float setAt = -99; public void Setting(string key)
        {
            if (InPortal) return;
            if (!key.StartsWith("Cam") && key != "BodyUp" && key != "BodyForward") return; bool first = Time.unscaledTime - setAt > 3; setAt = Time.unscaledTime; if (!first || !haveCenter) return;
            Vector3 d = Straight() - center; center += d; uiCenter += d; mid.Reset(); if (d.magnitude > .03f) Log("camera being set: counted from the middle, the head was " + d.Txt("F2") + " m beside it");
        }

        // In the first seconds the headset is often still being put on: the height taken then would leave menu and world too low. Once the head has stayed elsewhere for a moment, that place counts. Lasts until the first seconds of play: at the title screen the headset may lie on the table for minutes.
        float settlePlay, settleFor; Vector3 settleAt; void Settle()
        {
            if (settlePlay > 12 || !haveCenter || !Fixes.On(Fix.HeadSettles)) return; bool menu = ctl.mode == Controls.Mode.Menu; if (!menu) settlePlay += Time.unscaledDeltaTime; Vector3 h = Straight(); if ((h - settleAt).sqrMagnitude > .0036f) { settleAt = h; settleFor = 0; return; }
            settleFor += Time.unscaledDeltaTime; if (settleFor < .8f) return; Vector3 d = h - center; bool aside = menu && d.x * d.x + d.z * d.z > .09f; if (Mathf.Abs(d.y) < .1f && !aside) return;
            if (!Fixes.May(Fix.HeadSettles, "the head came to rest elsewhere")) { settlePlay = 99; return; } Log("head settled, " + d.Txt("F2") + " m from the start"); if (menu) { Recenter(); if (ctl.menu.open) ctl.menu.Place(); } else center.y = uiCenter.y = h.y;
        }
        readonly AutoCenter mid = new AutoCenter(); float midGone, midYaw, midLog; Vector3 midAt; void AutoMid(int ms, float dt)
        {
            if (InPortal || roomscale.Active || !haveCenter || !Fixes.On(Fix.AutoCenter)) { mid.Reset(); midGone = 0; return; } if (ms < 0) midGone += dt;
            bool aim = ctl.mode == Controls.Mode.Aim, free = aim && ctl.firstPerson && ctl.hasView && lean == 0; float y = free ? ctl.viewYaw : mainYaw, d = Mathf.DeltaAngle(midYaw, y); Vector3 at = ms < 0 ? midAt : world[ms].real; float way = (at - midAt).magnitude / Mathf.Max(worldScale, .01f); midYaw = y; midAt = at;
            Vector3 h = Straight(); float hy = RoomYaw(HeadRot(0)); if (ms >= 0 && midGone > 1 && !ctl.menu.open && mid.Off(h, hy, center, centerYaw)) { Log("auto re-center: new scene, " + (h - center).Txt("F2") + " m, " + Mathf.DeltaAngle(centerYaw, hy).Txt("F0") + " degrees"); Recenter(); mid.Reset(); } if (ms >= 0) midGone = 0;
            bool play = ms >= 0 && !ctl.menu.open && ctl.mode != Controls.Mode.Menu && Time.timeScale > 0, moving = play && (way > .3f * dt && way < 1 || Mathf.Abs(d) > 15 * dt && Mathf.Abs(d) < 25);
            if (!mid.Step(h, hy, center, centerYaw, moving, play && free, play ? d : 0, dt) || !play) return; center += mid.move; uiCenter += mid.move; centerYaw = Mathf.Repeat(centerYaw + mid.turn, 360); if (free) midYaw = ctl.viewYaw = Mathf.Repeat(ctl.viewYaw + mid.turn, 360);
            if (Time.unscaledTime > midLog) { midLog = Time.unscaledTime + 60; Log("auto re-center: at work"); }
        }
        // Unity 4: an image effect on a camera that builds on what is there takes that from the window, where the last loading screen still stands (Magnetic: Cage Closed, colour correction on its HUD camera).
        class Grab { public MonoBehaviour[] fx; public int at; } readonly Dictionary<int, Grab> grabs = new Dictionary<int, Grab>(); void NoGrab(Camera c)
        {
            if (!OnlyEnabled || Solid(c) || !Fixes.On(Fix.PanelNoGrab)) return; int id = c.GetInstanceID(); Grab g; if (!grabs.TryGetValue(id, out g) || Time.frameCount - g.at > 120)
            {
                bool first = g == null; List<MonoBehaviour> l = new List<MonoBehaviour>(); foreach (MonoBehaviour b in c.GetComponents<MonoBehaviour>()) if (b != null && Ty.Of(b).GetMethod("OnRenderImage", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null) { l.Add(b); if (first) Log("effect off on the HUD camera " + c.name + ": " + Ty.Of(b).Name); }
                if (grabs.Count > 50) grabs.Clear(); g = new Grab(); g.fx = l.ToArray(); g.at = Time.frameCount; grabs[id] = g;
            }
            foreach (MonoBehaviour b in g.fx) if (b != null && b.enabled) b.enabled = false;
        }
        // Small round planets, walking on walls: "up" is where the player's body has its head, not the axis of the world. Everything the view does (level horizon, turning, aiming, walking) counts from there.
        // Only for bodies that make their own gravity and stand tilted for a while; all other games keep the world as it is.
        public static Quaternion Tilt = Quaternion.identity, Untilt = Quaternion.identity; public static bool Tilted; public static Vector3 Up { get { return Tilted ? Tilt * Vector3.up : Vector3.up; } }
        float tiltFor, groundAt; Transform ground; Quaternion groundRot;
        void Level(bool on)
        {
            if (on && !ctl.firstPerson) { if (Tilted) Upright(); tiltFor = 0; return; } Transform b = on ? bodyRoot : null; if (b == null || main == null || !main.transform.IsChildOf(b)) { tiltFor = 0; return; }
            Vector3 u = b.rotation * Vector3.up; if (!Tilted)
            {
                Rigidbody r = null; for (Transform t = b; t != null && r == null; t = t.parent) r = t.GetComponent<Rigidbody>(); bool own = Fixes.On(Fix.OwnGravity) && who == null && r != null && !r.isKinematic && !r.useGravity;
                if (!own || Vector3.Angle(u, Vector3.up) < 12 || Mathf.Abs(Vector3.Dot(main.transform.rotation * Vector3.right, u)) > .1f || ctl.Walking) { tiltFor = 0; return; } if ((tiltFor += Time.unscaledDeltaTime) < 1 || !Fixes.May(Fix.OwnGravity, b.name + " stands tilted")) return;
                Tilted = true; Tilt = Turned(Vector3.up, u); Untilt = Quaternion.Inverse(Tilt); ground = null; heights.Clear(); steps.Clear(); tall = 0; autoScale = 1; eyeKnown = false; ctl.Reset(); ctl.UnlearnTurns(); Log("the body stands tilted by " + Vector3.Angle(u, Vector3.up).Txt("F0") + " degrees and has its own gravity (" + b.name + "): its head is up"); return;
            }
            // the ground itself may turn (a planet, a ship): the view turns along
            if (Time.unscaledTime > groundAt) { groundAt = Time.unscaledTime + .25f; Transform g = Below(b); if (g != ground) { ground = g; if (g != null) groundRot = g.rotation; } }
            if (ground != null) { Quaternion now = ground.rotation, d = now * Quaternion.Inverse(groundRot); groundRot = now; if (Mathf.Abs(d.w) > .996f) Tilt = d * Tilt; }
            Tilt = Turned(Tilt * Vector3.up, u) * Tilt; float n = 1 / Mathf.Sqrt(Tilt.x * Tilt.x + Tilt.y * Tilt.y + Tilt.z * Tilt.z + Tilt.w * Tilt.w); Tilt = new Quaternion(Tilt.x * n, Tilt.y * n, Tilt.z * n, Tilt.w * n); Untilt = Quaternion.Inverse(Tilt);
        }
        void Upright() { Tilted = false; Tilt = Untilt = Quaternion.identity; ground = null; eyeKnown = false; ctl.Reset(); }
        Transform Below(Transform b)
        {
            if (b.parent != null) return b.parent; float best = 30 * worldScale; Transform r = null; foreach (RaycastHit x in Physics.RaycastAll(b.position + Up * .5f * worldScale, -Up, best, -5)) if (!x.collider.isTrigger && x.distance < best && !x.collider.transform.IsChildOf(b)) { best = x.distance; Rigidbody k = x.collider.attachedRigidbody; r = k != null ? k.transform : x.collider.transform; } return r;
        }
        // the shortest turn from one direction to another (both of length 1)
        static Quaternion Turned(Vector3 a, Vector3 b)
        {
            float w = 1 + Vector3.Dot(a, b); if (w < 1e-4f) { Vector3 s = Mathf.Abs(a.x) < .8f ? Vector3.Cross(a, Vector3.right).normalized : Vector3.Cross(a, Vector3.up).normalized; return new Quaternion(s.x, s.y, s.z, 0); }
            Vector3 c = Vector3.Cross(a, b); float n = 1 / Mathf.Sqrt(c.x * c.x + c.y * c.y + c.z * c.z + w * w); return new Quaternion(c.x * n, c.y * n, c.z * n, w * n);
        }

        // Turns the view about the head, not about the room centre
        public void TurnView(float deg)
        {
            Vector3 head = (HeadPos(0) + HeadPos(1)) * .5f; Quaternion u = Quaternion.Euler(0, -centerYaw, 0), a = Quaternion.Euler(0, ctl.viewYaw, 0); Vector3 off = a * (u * (head - center)); ctl.viewYaw += deg;
            center = head - Quaternion.Inverse(u) * (Quaternion.Inverse(Quaternion.Euler(0, ctl.viewYaw, 0)) * off);
        }
        public void SaveUi() { System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture; Cfg.Save("UiHeight", uiHeight.ToString("F2", c)); Cfg.Save("UiScale", uiScale.ToString("F2", c)); Cfg.Save("WorldSize", userScale.ToString("F2", c)); Cfg.Save("LockHorizon", lockHorizon ? "1" : "0"); }

        // "follows the view": the panel goes with the head at once, without gliding or lagging (user wish). While something is being chosen on it, it stands still.
        float folYaw, folPitch, folSeenX, folSeenY, folOff; Vector3 folAt; bool folOn, folGo; static string HudMode { get { return Cfg.S("HudMode", "room"); } }
        bool folLive; int folOn2; void FollowHud()
        {
            folLive = false;
            if (InPortal || HudMode != "follow") { folOn = false; return; } Quaternion h = HeadRot(0); Vector3 d = h * Vector3.forward; float y = RoomYaw(h), x = -Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg, turnY = Mathf.DeltaAngle(folSeenY, y), turnX = x - folSeenX; folSeenY = y; folSeenX = x; if (!folOn) { folOn = true; folYaw = y; /* VR often begins while the player still looks down at the hands or the keyboard: a menu belongs to eye level */ folPitch = Mathf.Clamp(x, -30, 0); folAt = Head(); folOff = 0; return; }
            /* an item is on its way from the inventory into the world: the panel goes along with the head, so looking up lifts it off the place the item is meant for */ if (carrying) { folLive = true; folYaw += turnY; folPitch += turnX; folOff = 0; return; }
            Vector3 at = Head(); float dy = Mathf.DeltaAngle(folYaw, y), k = 1; 
            /* only a real menu stands still. Many games show the mouse while they are played, that alone is none: there the panel goes along like everywhere else */
            if (ctl.mode == Controls.Mode.Menu && (MainShot() < 0 || Time.timeScale == 0 || UiProbe.menu && UiProbe.flat >= 4))
            {
                /* a menu stands at eye level, wherever the player happened to look when it came up; only whoever lies back and keeps looking up gets it up there. It also comes along when the head is suddenly elsewhere: the headset was still on the table or on the lap when VR began */
                x = x > -28 ? 0 : x; Vector3 gap = at - folAt; bool away = Mathf.Abs(gap.y) > .1f || gap.x * gap.x + gap.z * gap.z > .16f; bool off = Mathf.Abs(x - folPitch) > 14 || Mathf.Abs(dy) > 32 || away; folOff = off ? folOff + Time.unscaledDeltaTime : 0; if (folOff > .6f || Mathf.Abs(x - folPitch) > 14 && folOn2 != 1) folGo = true; folOn2 = 1; if (!folGo) return; k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 8); if (Mathf.Abs(x - folPitch) + Mathf.Abs(dy) < 2 && gap.magnitude < .03f) folGo = false;
            }
            else { folOn2 = 0; folGo = false; folLive = true; }
            folOff = 0; folYaw += dy * k; folPitch += (x - folPitch) * k; folAt = Vector3.Lerp(folAt, at, k);
        }
        // "as in the game": the panel is the game camera's own picture, so names and markers lie on the things they belong to. Menus come to the usual place.
        bool HudInWorld { get { return !InPortal && HudMode == "world" && MainShot() >= 0 && (ctl.mode != Controls.Mode.Menu || ctl.cursorGame) && Time.timeScale > 0; } }
        float PanelRadius() { if (InPortal) return 0; float c = Mathf.Clamp01(Cfg.F("UiCurve", 0)); return c < .03f || HudInWorld ? 0 : Cfg.F("UiDistance", 2.5f) * .7f / c; }   // 70 %: the panel is equally far everywhere, above that it bends around the player more
        // UI plane, fixed in the room in front of the recentered head, centre raised above eye level
        void UiPlane(out Vector3 p, out Quaternion q, out float width, out float height)
        {
            if (InPortal) { p = portal.Center; q = portal.Facing; width = StereoPortal.Width; height = StereoPortal.Height; return; }
            if (HudInWorld)
            {
                Shot s = world[MainShot()]; float far = 8; Quaternion back = Quaternion.Inverse(Room()); Vector3 at = center + back * (s.real - s.pos) / worldScale; q = back * s.rot; p = at + q * Vector3.forward * far; height = 2 * far * Mathf.Tan(s.fov * .5f * Mathf.Deg2Rad); width = height * Screen.width / Screen.height; return;
            }
            if (folOn) { float far = Cfg.F("UiDistance", 2.5f); width = Cfg.F("UiWidth", 2.4f) * uiScale; height = width * Screen.height / Screen.width; p = folAt + Quaternion.Euler(folPitch, folYaw, 0) * new Vector3(0, uiHeight, far); q = Quaternion.LookRotation(p - folAt); return; }
            float dist = Cfg.F("UiDistance", 2.5f); width = Cfg.F("UiWidth", 2.4f) * uiScale; height = width * Screen.height / Screen.width; Quaternion y = Quaternion.Euler(0, centerYaw, 0);
            p = uiCenter + y * new Vector3(0, uiHeight, dist); q = Quaternion.LookRotation(p - uiCenter);   // faces the eyes
        }
        float[] QuadPose() { Vector3 p; Quaternion q; float a, b; UiPlane(out p, out q, out a, out b); float[] o = new float[18]; PutQuad(o, 0, p, q, a, b); Menu m = ctl.menu; PutQuad(o, 9, m.pos, m.rot, m.width, m.height); return o; }
        static void PutQuad(float[] o, int i, Vector3 p, Quaternion q, float a, float b) { o[i] = p.x; o[i + 1] = p.y; o[i + 2] = -p.z; o[i + 3] = -q.x; o[i + 4] = -q.y; o[i + 5] = q.z; o[i + 6] = q.w; o[i + 7] = a; o[i + 8] = b; }
        // uv: 0..1, origin top left
        public bool PointAtUi(Vector3 o, Quaternion r, out Vector2 uv)
        {
            if (InPortal) return portal.Hit(o, r, out uv);
            Vector3 p; Quaternion q; float a, b; UiPlane(out p, out q, out a, out b); float far; return PointAt(p, q, a, b, PanelRadius(), o, r, out uv, out far);
        }
        // Where the pointer moves the mouse: buttons in the 3D world, then the UI panel, then whatever the ray hits in the world.
        public bool cursorInWorld; float cursorDist; bool oldGui; readonly Dictionary<Type, bool> hasGui = new Dictionary<Type, bool>();
#if IL2CPP
        static bool Mine(MonoBehaviour b) { return false; }
#else
        static bool Mine(MonoBehaviour b) { return b is GuiBegin || b is GuiEnd; }
#endif
        bool HasGui(Type t) { bool g; if (hasGui.TryGetValue(t, out g)) return g; for (Type q = t; q != null && q != typeof(MonoBehaviour) && !g; q = q.BaseType) g = q.GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) != null; return hasGui[t] = g; }
        bool UsesOldGui()
        {
            foreach (MonoBehaviour b in FindObjectsOfType<MonoBehaviour>())
            {
                if (b.enabled && !Mine(b) && HasGui(Ty.Of(b))) return true;
            }
            return false;
        }
        // Is there anything at this place of the panel? A HUD is mostly empty, and what the pointer seems to touch there is the world behind it.
        bool OnPanel(Vector2 uv)
        {
            if (canvases.Count == 0 && ui.Count == 0 && !oldGui) return false; if (Time.timeScale == 0 && /* a menu that hangs in the world while the panel is empty: the dot belongs there (Rain of Reflections) */ (UiProbe.flat > 0 || UiProbe.world.Count == 0) || (UiProbe.sure && UiProbe.flat > 0) || UiProbe.Near(uv) || UiProbe.Touch(uv)) return true; float n = Native.guvr_panel_solid(uv.x, uv.y); if (n < 0) return UiProbe.flat > 0;
            // menus the game built all by itself: the mouse is free, but nothing is known to be clickable. Then whatever is drawn under the pointer counts.
            return n > .3f || (UiProbe.flat == 0 && UiProbe.world.Count == 0 && !Mouse.Locked && Mouse.Visible && Native.guvr_panel_touch(uv.x, uv.y) == 1);
        }
        // holding: the trigger is down, so panel and world must not change places
        public bool OnWorldButton; public Component WorldButton; float nextPoint; public bool PointMouse(Vector3 o, Quaternion r, bool holding, out Vector2 uv)
        {
            bool inWorld = cursorInWorld; cursorInWorld = carrying = false;
            bool panel = PointAtUi(o, r, out uv);
            if (InPortal) return panel;
            int m = MainShot(); if (Cfg.B("Debug", false) && Time.unscaledTime > nextPoint) { nextPoint = Time.unscaledTime + 3; Log("pointer: panel " + panel + " at " + uv.Txt("F2") + ", clickable on the panel " + UiProbe.flat + " (sleeping " + UiProbe.sleeping + ") in the world " + UiProbe.world.Count + (UiProbe.world.Count > 0 && UiProbe.world[0].r != null ? " " + UiProbe.world[0].r.name : "") + ", canvases " + canvases.Count + " ui cameras " + ui.Count + " old gui " + oldGui + " drawn here " + Native.guvr_panel_solid(uv.x, uv.y).Txt("F2") + " " + Native.guvr_panel_touch(uv.x, uv.y) + " mouse " + (Mouse.Locked ? "locked" : "free") + (Mouse.Visible ? " visible" : " hidden")); string sp = " sure " + UiProbe.sure + " near " + UiProbe.Near(uv) + " spots"; foreach (UiProbe.Spot q in UiProbe.spots) sp += " " + (q.c == null ? "-" : q.c.name) + " " + q.r.x.Txt("F2") + "," + q.r.y.Txt("F2") + "+" + q.r.width.Txt("F2") + "," + q.r.height.Txt("F2"); if (m >= 0) { int cn = 0; foreach (RaycastHit x in Physics.RaycastAll(ToWorld(o), ToWorld(r) * Vector3.forward, 1000, -1)) if (++cn < 9) sp += " | hit " + x.collider.name + " layer " + x.collider.gameObject.layer + " " + x.distance.Txt("F2") + (x.collider.isTrigger ? " trigger" : ""); } Log("pointer:" + sp); if (m >= 0 && Sparse()) { string l = "colliders " + live.Count + ":"; foreach (Collider c in live) if (c != null) l += " " + c.name + "/" + c.gameObject.layer + "/" + Ty.Of(c).Name + " " + (c.bounds.center - world[m].real).magnitude.Txt("F1") + ":1"; Log(l); } } if (m < 0) return panel; Vector3 wo = ToWorld(o), wd = ToWorld(r) * Vector3.forward; float best = float.MaxValue; Vector2 w = uv, s;
            float small = float.MaxValue, sheet = float.MaxValue; Vector2 sheetAt = Vector2.zero; foreach (UiProbe.Target t in UiProbe.world)
            {
                if (t.r == null || t.cam == null) continue; /* a camera of its own for menus may stand anywhere in the world */ Vector3 ro = wo, rd = wd; int own = ShotOf(t.cam); if (own >= 0 && own != m) { Quaternion room = Anchor(world[own]) * Quaternion.Euler(0, -centerYaw, 0); ro = world[own].pos + room * (o - center) * worldScale; rd = room * r * Vector3.forward; }
                Pinned.Ray(t.r, ref ro, ref rd); Vector3 n = t.r.forward; float k = Vector3.Dot(rd, n); if (Mathf.Abs(k) < .02f) continue; float d = Vector3.Dot(t.r.position - ro, n) / k; if (d <= 0 || d > best * 1.0005f) continue;
                Vector3 hit = ro + rd * d; if (d < sheet && ToScreen(t.cam, hit, out s)) { sheet = d; sheetAt = s; } if (!Live.Area(t.r).Contains(t.r.InverseTransformPoint(hit)) || !ToScreen(t.cam, hit, out s)) continue; Rect a = Live.Area(t.r); float size = a.width * a.height; if (d > best * .9995f && size >= small) continue; /* several on one sheet: the smallest one is meant */ small = size; best = d; w = s; WorldButton = t.r;
            }
            OnWorldButton = best < float.MaxValue; if (!OnWorldButton) WorldButton = null; if (best == float.MaxValue)
            {
                if (panel && (holding ? !inWorld && !Carried(uv) : OnPanel(uv) || OldGui.Hit(world[m].cam, uv))) return true; if (panel && UiProbe.flat > 0) UiProbe.wanted = Time.unscaledTime;
                /* a camera far away from what it shows (a diorama seen through a long lens) needs the ray to reach as far as it sees: a point short of it lands elsewhere on the screen */ float reach = Mathf.Max(200f * Mathf.Max(worldScale, 1f), world[m].cam.farClipPlane * .95f), d = Cast(wo, wd, reach); if (d > reach - 1f || (d > 1.5f * worldScale && Sparse())) d = Surface(wo, wd, d, d > reach - 1f); if (panel && d > reach - 1f && UiProbe.flat > 0 && !(holding && inWorld)) return true; /* only sky behind a menu: the pointer stays on the menu */ if ((d > reach - 1f || Time.timeScale == 0) && sheet < d) { /* beside the buttons of a menu in the world the dot stays on the menu */ cursorInWorld = true; cursorDist = sheet; uv = sheetAt; return true; } float pd; Vector3 pp; Camera pc; if ((d > reach - 1f || Time.timeScale == 0) && Fixes.On(Fix.PinDistance) && Pinned.Hit(wo, wd, out pd, out pp, out pc) && pd < d && ToScreen(pc, pp, out s)) { cursorInWorld = true; cursorDist = pd; uv = s; return true; } cursorInWorld = true; cursorDist = d; if (!ToScreen(world[m].cam, wo + wd * d, out s)) { if (panel && Cfg.S("Pointer", "auto") != "always") { cursorInWorld = false; return true; } return false; } best = d; w = s; if (holding && carry && Time.unscaledTime - carryAt < .5f) { carrying = true; carryPoint = wo + wd * d; carryAt = Time.unscaledTime; }
            }
            cursorInWorld = true; cursorDist = best; uv = w; if (Cfg.B("Debug", false) && Time.unscaledTime > nextWorldPoint) { nextWorldPoint = Time.unscaledTime + 3; Log("pointer in the world at " + w.Txt("F2") + ", " + best.Txt("F1") + " away, seen by " + world[m].cam.name); } return true;
        }
        float nextWorldPoint;
        int ShotOf(Camera c) { for (int i = 0; i < world.Count; i++) if (world[i].cam == c) return i; return -1; }
        // the topmost camera that shows this layer
        public Camera Showing(int layer) { for (int i = world.Count - 1; i >= 0; i--) if (!world[i].over && (world[i].cam.cullingMask & (1 << layer)) != 0 && Solid(world[i].cam) == false) return world[i].cam; return main; }
        static bool ToScreen(Camera c, Vector3 p, out Vector2 uv) { Vector3 s = c.WorldToScreenPoint(p); uv = new Vector2(s.x / Screen.width, 1 - s.y / Screen.height); return s.z > 0 && uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1; }
        public static bool PointAt(Vector3 p, Quaternion q, float a, float b, Vector3 o, Quaternion r, out Vector2 uv) { float far; return PointAt(p, q, a, b, 0, o, r, out uv, out far); }
        // radius: of the cylinder the panel lies on, 0 = flat. far: how far the ray goes
        public static bool PointAt(Vector3 p, Quaternion q, float a, float b, float radius, Vector3 o, Quaternion r, out Vector2 uv, out float far)
        {
            uv = Vector2.zero; far = 3; if (radius > .1f)
            {
                Quaternion i = Quaternion.Inverse(q); Vector3 s = i * (o - p) + new Vector3(0, 0, radius), g = i * (r * Vector3.forward); float A = g.x * g.x + g.z * g.z, B = s.x * g.x + s.z * g.z, C = s.x * s.x + s.z * s.z - radius * radius, D = B * B - A * C; if (A < 1e-6f || D < 0) return false;
                float t = (-B + Mathf.Sqrt(D)) / A; if (t < 0) return false; Vector3 hit = s + g * t; uv = new Vector2(Mathf.Atan2(hit.x, hit.z) * radius / a + .5f, .5f - hit.y / b); far = t; return uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1;
            }
            Vector3 d = r * Vector3.forward, n = q * Vector3.forward; float k = Vector3.Dot(d, n); if (k < .05f) return false; far = Vector3.Dot(p - o, n) / k;
            Vector3 l = Quaternion.Inverse(q) * (o + d * far - p); uv = new Vector2(l.x / a + .5f, .5f - l.y / b); return uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1;
        }
        // Debug: Inspect=1 writes everything that is drawn into the log, largest first. Inspect=<object name> hides that object.
        void SaveTextures(string by)
        {
#if !IL2CPP
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "guvr_tex"); Disk.MakeDir(dir); RenderTexture old = RenderTexture.active; int n = 0;
            foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(RenderTexture)))
            {
                RenderTexture t = (RenderTexture)o; if (!t.IsCreated() || t.width < 8) continue; RenderTexture k = RenderTexture.GetTemporary(Mathf.Min(t.width, 700), Mathf.Min(t.height, 700), 0, RenderTextureFormat.ARGB32); Bare.Blit(t, k); RenderTexture.active = k;
                Texture2D d = new Texture2D(k.width, k.height, TextureFormat.ARGB32, false); d.ReadPixels(new Rect(0, 0, k.width, k.height), 0, 0); d.Apply(); RenderTexture.active = old; RenderTexture.ReleaseTemporary(k);
                string f = by + "_" + (n++) + "_" + t.name + "_" + t.width + "x" + t.height + "_" + t.format + ".png"; foreach (char c in System.IO.Path.GetInvalidFileNameChars()) f = f.Replace(c, '-'); Disk.Write(System.IO.Path.Combine(dir, f), Bare.Png(d)); Destroy(d);
            }
            RenderTexture.active = old;
#endif
        }
        bool trace; void Trace(Camera by)
        {
            if (Cfg.S("Inspect", "") == "textures") { SaveTextures(by.name); return; }
            Log("  after " + by.name + " drew at " + by.transform.position.Txt("F2") + " turn " + (by.transform.rotation * Vector3.forward).Txt("F2") + ":"); foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(Camera))) { Camera c = (Camera)o; RenderTexture t = c.targetTexture; Log("  camera " + c.name + " on " + c.enabled + " at " + c.transform.position.Txt("F2") + " turn " + (c.transform.rotation * Vector3.forward).Txt("F2") + " fov " + c.fieldOfView.Txt("F1") + " aspect " + c.aspect.Txt("F2") + " proj " + c.projectionMatrix[0, 0].Txt("F3") + " " + c.projectionMatrix[1, 1].Txt("F3") + " clip " + c.nearClipPlane + ".." + c.farClipPlane + (t == null ? "" : " to " + t.name + " " + t.width + "x" + t.height)); }
            foreach (MonoBehaviour b in by.GetComponents<MonoBehaviour>()) { if (b == null || !b.enabled) continue; string s = ""; foreach (FieldInfo f in Ty.Of(b).GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)) { if (s.Length > 4000) break; object v = null; try { v = f.GetValue(f.IsStatic ? null : b); } catch (Exception) { } string deep = ""; if (v != null && !v.GetType().IsPrimitive && !v.GetType().IsEnum && !(v is UnityEngine.Object) && !(v is string) && v.GetType().Assembly == Ty.Of(b).Assembly && !v.GetType().IsArray) foreach (FieldInfo g in v.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) { object z = null; try { z = g.GetValue(v); } catch (Exception) { } deep += (deep == "" ? "{" : ", ") + g.Name + "=" + (z == null ? "-" : z.ToString()); } s += " " + f.Name + "=" + (deep != "" ? deep + "}" : v == null ? "-" : v.ToString().Replace("\n", "|").Replace("\r", "")); } Log("  fields of " + Ty.Of(b).Name + ":" + s); }
        }
        string inspected = ""; void Inspect()
        {
            string want = Cfg.S("Inspect", ""); if (want == inspected) return; inspected = want; if (want == "") return;
#if DEV && !IL2CPP
            if (want == "cross") { CrossPaint.Tell(); return; }
#endif
            if (want == "cameras" || want == "textures") { trace = true; return; } List<Renderer> all = new List<Renderer>(); foreach (Renderer r in FindObjectsOfType<Renderer>()) if (r.enabled && Bare.Visible(r)) all.Add(r);
            foreach (Canvas c in FindObjectsOfType<Canvas>()) { string s = "  canvas " + c.name + " " + c.renderMode + " cam " + (c.worldCamera != null ? c.worldCamera.name : "-") + " on " + c.enabled + " layer " + c.gameObject.layer + " at " + c.transform.position.Txt("F1") + " scale " + c.transform.lossyScale.Txt("F3") + " dist " + c.planeDistance + " order " + c.sortingOrder + (c.isRootCanvas ? " root" : "") + ":"; foreach (CanvasRenderer cr in c.GetComponentsInChildren<CanvasRenderer>()) if (s.Length < 900) s += " " + cr.name + " " + cr.GetAlpha().Txt("F1") + " " + cr.transform.position.Txt("F0"); Log(s); }
            Log("  ui camera mask " + uiCam.cullingMask.ToString("X") + " path " + Bare.ActualPath(uiCam) + " size " + uiCam.orthographicSize + " rect " + uiCam.rect + " " + uiCam.pixelWidth + "x" + uiCam.pixelHeight + " at " + uiCam.transform.position + " near " + uiCam.nearClipPlane + " far " + uiCam.farClipPlane + " flags " + uiCam.clearFlags + " msaa " + QualitySettings.antiAliasing + " screen " + Screen.width + "x" + Screen.height + " rt " + uiRT.width + "x" + uiRT.height + " aspect " + uiCam.aspect + " proj " + uiCam.projectionMatrix.Txt("F3").Replace("\n", "|") + " ui cams " + ui.Count);
            Trees.Tell(); if (want != "1") { foreach (Renderer r in all) if (r.name == want) { r.enabled = false; Log("hidden: " + want); } return; }
            all.Sort(delegate(Renderer a, Renderer b) { return b.bounds.size.sqrMagnitude.CompareTo(a.bounds.size.sqrMagnitude); }); int n = 0;
            foreach (Renderer r in all) { if (++n > 60) break; string m = ""; foreach (Material x in Bare.Shared(r)) if (x != null && x.shader != null) m += " {" + x.name + " | " + x.shader.name + (x.shader.isSupported ? "" : " UNSUPPORTED") + " q" + x.renderQueue + "}"; Log("  drawn: " + r.name + " " + Ty.Of(r).Name + " layer " + r.gameObject.layer + " size " + r.bounds.size.Txt("F0") + " at " + r.bounds.center.Txt("F0") + m); }
            Type g = FindType("UnityEngine.GUIElement"); if (g != null) foreach (UnityEngine.Object o in FindObjectsOfType(g)) { Component c = (Component)o; PropertyInfo t = Ty.Of(o).GetProperty("text"); Log("  old GUI: " + Ty.Of(o).Name + " " + c.name + " layer " + c.gameObject.layer + " at " + c.transform.position + (t != null ? " '" + t.GetValue(o, null) + "'" : "")); }
            foreach (Camera c in Resources.FindObjectsOfTypeAll(typeof(Camera))) Log("  camera " + c.name + (c.enabled ? "" : " off") + (c.gameObject.activeInHierarchy ? "" : " asleep") + " mask " + c.cullingMask.ToString("X") + " depth " + c.depth + " clear " + c.clearFlags + " fov " + c.fieldOfView + (c.orthographic ? " ortho " + c.orthographicSize : "") + " rect " + c.rect + " at " + c.transform.position + " to " + (c.targetTexture == null ? "screen" : c.targetTexture.name + " " + c.targetTexture.width + "x" + c.targetTexture.height));
#if !IL2CPP
            string gs = ""; foreach (MonoBehaviour b in Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour))) { bool has; if (b != null && !Mine(b) && (has = HasGui(Ty.Of(b))) && gs.Length < 3000) gs += " " + Ty.Of(b).Name + " on " + b.name + (b.enabled && b.gameObject.activeInHierarchy ? "" : " (off)") + ";"; } Log("  scripts with OnGUI:" + gs); foreach (string msg in new string[] { "OnRenderObject", "OnPostRender", "OnPreRender", "OnWillRenderObject" }) { string who2 = ""; foreach (MonoBehaviour b in Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour))) if (b != null && !Mine(b)) for (Type q = Ty.Of(b); q != null && q != typeof(MonoBehaviour); q = q.BaseType) if (q.GetMethod(msg, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) != null) { string e = " " + q.Name + " on " + b.name + (b.enabled && b.gameObject.activeInHierarchy ? "" : " (off)") + ";"; if (who2.IndexOf(e) < 0 && who2.Length < 1500) who2 += e; } Log("  scripts with " + msg + ":" + who2); }
            try { WorldTexts(); } catch (Exception) { }   /* a game without TextMesh */
#endif
            string sn = ""; Dictionary<string, int> cnt = new Dictionary<string, int>(); foreach (MonoBehaviour b in FindObjectsOfType<MonoBehaviour>()) { string k = Ty.Of(b).FullName + "@" + b.gameObject.layer; int v; cnt.TryGetValue(k, out v); cnt[k] = v + 1; if (v == 0) sn += " " + k + "(" + b.name + ")"; } for (int i = 0; i < sn.Length; i += 900) Log("  scripts:" + sn.Substring(i, Mathf.Min(900, sn.Length - i)));
            Type l = FindType("UnityEngine.GUILayer"); if (l != null) foreach (UnityEngine.Object o in FindObjectsOfType(l)) Log("  GUILayer on " + o.name); Log("  device " + SystemInfo.graphicsDeviceVersion + " shader level " + SystemInfo.graphicsShaderLevel);
        }
#if !IL2CPP
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] void WorldTexts()
        {
            foreach (TextMesh t in Resources.FindObjectsOfTypeAll(typeof(TextMesh))) if (t.gameObject.activeInHierarchy || t.text != "") Log((t.gameObject.activeInHierarchy ? "" : "  asleep") + (t.GetComponent<Renderer>() == null || t.GetComponent<Renderer>().enabled ? "" : "  not drawn") + "  text in the world: '" + t.text + "' layer " + t.gameObject.layer + " at " + t.transform.position);
        }
#endif
        // Some games pick the largest resolution of all monitors, which their window never gets: then the mouse misses every button, and the UI panel would be absurdly wide.
        int oddSeen, oddFixes; void FitWindow()
        {
            int cw, ch; if (oddFixes > 3 || !Fixes.On(Fix.FitWindow) || Native.guvr_client(out cw, out ch) == 0) return; int w = Screen.width, h = Screen.height; bool wide = w > h * 2.5f, odd = Mathf.Abs(w - cw) > cw * .03f || Mathf.Abs(h - ch) > ch * .03f;
            if (!wide && !odd) { oddSeen = 0; return; } if (++oddSeen < 2) return; oddSeen = 0; oddFixes++; if (cw > ch * 2.5f) cw = ch * 16 / 9; Log("picture " + w + "x" + h + " does not fit its window, now " + cw + "x" + ch); Plain.Size(cw, ch);
        }
        Vector2 sentCursor; public void MoveCursor(Vector2 uv, bool again, float still = 0 /* smaller movements than this stay unsent */) { if (still > 0 && !again && (uv - sentCursor).magnitude < still) return; if (again) sentCursor = new Vector2(-9, -9); if (Mathf.Abs(uv.x - sentCursor.x) * Screen.width + Mathf.Abs(uv.y - sentCursor.y) * Screen.height < 2) return; sentCursor = Vector2.Lerp(sentCursor, uv, (uv - sentCursor).magnitude > .05f ? 1 : .5f); if (Native.guvr_mouse_to(sentCursor.x, sentCursor.y) == 0) sentCursor = new Vector2(-9, -9); }

        // ---- tracking space -> game world ----
        // Games seen from above: with a level horizon the playing field would lie far down at the player's feet. Once the camera has looked down steeply and steadily for a while, the world is tilted so far that the field lies a little below eye level.
        float lean, leanTo, leanAt, leanFor, leanNot;
        void Lean(bool on, Quaternion r, float dt)
        {
            on = on && lockHorizon && !ctl.firstPerson && !InBody && ctl.mode != Controls.Mode.Aim && Fixes.On(Fix.LiftTopView); if (!on) { lean = leanTo = leanFor = leanNot = 0; return; }
            float p = -Mathf.Asin(Mathf.Clamp((r * Vector3.forward).y, -1, 1)) * Mathf.Rad2Deg, was = leanAt;
            if (p > (leanTo > 0 ? 28 : 35)) { leanNot = 0; if (Mathf.Abs(p - leanAt) > 4) { leanAt = p; leanFor = 0; } else leanFor += dt; if (leanFor > 2) { float t = Mathf.Min(p - 18, 60); if (leanTo == 0) Log("camera looks down by " + p.Txt("0") + " degrees, the playing field is lifted"); if (Mathf.Abs(t - leanTo) > 1) leanTo = t; } }
            else { leanFor = 0; leanAt = p; leanNot += dt; if (Mathf.Abs(p - was) > 10) lean = leanTo = 0; /* a cut */ else if (leanNot > .5f) leanTo = 0; }
            lean += Mathf.Clamp(leanTo - lean, -dt * 35, dt * 35);
        }
        Quaternion Room() { int m = MainShot(); if (InPortal && m >= 0) return world[m].rot * Quaternion.Inverse(portal.Facing); return (m < 0 || lockHorizon || ctl.mode == Controls.Mode.Aim ? Tilt * Quaternion.Euler(lean, ctl.viewYaw, 0) : Quaternion.Euler(0, -ctl.slip, 0) * world[m].rot) * Quaternion.Euler(0, -centerYaw, 0); }
        Vector3 ToWorld(Vector3 p) { int m = MainShot(); return (m < 0 ? Vector3.zero : world[m].pos) + Room() * (p - center) * worldScale; }
        Quaternion ToWorld(Quaternion q) { return Room() * q; }
        public Vector3 EyePoint(Vector3 p) { return ToWorld(p); } public Vector3 HandTarget(Vector3 p, Quaternion q) { Vector3 o = ToWorld(p); Quaternion r = ToWorld(q); return o + r * Vector3.forward * Mathf.Max(2f, handDepth.Step(Around(o, r, 100f))); }
        int MainShot() { int r = -1; for (int n = 0; n < world.Count; n++) if (!world[n].over && (r < 0 || world[n].cam == Camera.main)) r = n; return r; }
        float nextCast;
        // An item pulled out of an inventory: once it has left the bar the pointer goes on into the world, where it is to be used. Sliders and scroll bars keep the pointer.
        bool carry, carrying; float carryAt; Vector3 carryPoint; bool Carried(Vector2 uv) { if (Time.unscaledTime - carryAt > .3f) carry = UiProbe.Loose(uv); carryAt = Time.unscaledTime; return carry && !UiProbe.sure && Time.timeScale != 0 && !UiProbe.Near(uv) && Native.guvr_panel_solid(uv.x, uv.y) <= .3f; }
        // Games that switch their colliders on only for the moment of a click (Boxes: Lost Fragments): then the outlines of what can be seen tell how far away it is. Rooms the hand is inside of do not count.
        struct Outline { public Transform t; public Bounds b; } readonly List<Outline> outlines = new List<Outline>(); float outlinesAt = -9; bool sparse; float sparseAt = -99; readonly List<Collider> live = new List<Collider>();
        bool Sparse() { if (Time.unscaledTime < sparseAt) return sparse; live.Clear(); Collider[] all = FindObjectsOfType<Collider>(); if (all.Length < 300) foreach (Collider c in all) if (c != null && c.enabled) live.Add(c); sparse = all.Length < 300 && live.Count < 9; sparseAt = Time.unscaledTime + (sparse ? 1 : all.Length < 300 ? 5 : 30); return sparse; }
        float Surface(Vector3 o, Vector3 d, float reach, bool nothing)
        {
            if (Time.unscaledTime > outlinesAt + 1)
            {
                outlinesAt = Time.unscaledTime; outlines.Clear(); int m = MainShot(); if (m >= 0) foreach (MeshRenderer r in FindObjectsOfType<MeshRenderer>())
                {
                    if (!r.enabled || (world[m].cam.cullingMask & 1 << r.gameObject.layer) == 0 || !Bare.Visible(r)) continue; bool clear = false; foreach (Material x in Bare.Shared(r)) if (x == null || x.renderQueue >= 2990) clear = true; if (clear) continue;
                    Outline l = new Outline(); l.b = r.bounds; MeshFilter f = r.GetComponent<MeshFilter>(); Mesh h = f == null ? null : f.sharedMesh; if (h != null && (r.transform.InverseTransformPoint(l.b.center) - h.bounds.center).magnitude < h.bounds.extents.magnitude * .02f) { l.t = r.transform; l.b = h.bounds; } /* else: many things baked into one mesh */ outlines.Add(l);
                }
            }
            float best = reach; Vector3 e = o + d; for (int i = 0; i < outlines.Count; i++)
            {
                Outline l = outlines[i]; Vector3 p = o, q = d; if (!ReferenceEquals(l.t, null)) { if (l.t == null) continue; p = l.t.InverseTransformPoint(o); q = l.t.InverseTransformPoint(e) - p; }
                Vector3 lo = l.b.min - p, hi = l.b.max - p; float a = 0, b = best; bool ok = true; for (int k = 0; k < 3 && ok; k++) { if (Mathf.Abs(q[k]) < 1e-7f) { ok = lo[k] <= 0 && hi[k] >= 0; continue; } float t0 = lo[k] / q[k], t1 = hi[k] / q[k]; if (t0 > t1) { float t = t0; t0 = t1; t1 = t; } if (t0 > a) a = t0; if (t1 < b) b = t1; ok = a <= b; }
                if (ok && a > .2f * worldScale && a < best) best = a;
            }
            // the hand reaches into the outline of a big thing, such as the table the box stands on: as far away as the nearest thing that can be used
            if (nothing && best >= reach && Sparse()) { float side = .5f; foreach (Collider c in live) if (c != null) { Vector3 to = c.bounds.center - o; float on = Vector3.Dot(to, d), off = (to - d * on).magnitude; if (on > .2f * worldScale && off < side * on) { side = off / on; best = on; } } }
            return best;
        }
        float Cast(Vector3 o, Vector3 d, float best, bool see = true)
        {
            Transform self = main == null ? null : main.transform.root, man = ctl.firstPerson ? null : Body.Root; float start = best, solid = best; see = see && Fixes.On(Fix.VisibleSurface);
            foreach (RaycastHit x in Physics.RaycastAll(o, d, best, -5))
            {
                Collider c = x.collider; if (c.isTrigger || x.distance >= best || x.distance <= .3f || c.transform.root == self || (man != null && c.transform.IsChildOf(man))) continue; bool near = x.distance <= 1.5f * worldScale; if (near && !Visible(c)) continue;
                if (x.distance < solid) solid = x.distance; if (!see) { best = solid; continue; } float s = Surfaces.At(c, near, o, d, x.distance, worldScale); if (s < best) best = s;
            }
            return best < start ? best : solid;   // nothing to be seen behind an invisible wall: the wall counts, as before
        }
        // Invisible walls, carrying and reaching zones right in front of the player: the reticle would hang in the air there and be seen double.
        readonly Dictionary<int, bool> visible = new Dictionary<int, bool>();
        bool Visible(Collider c)
        {
            bool v; int id = c.GetInstanceID(); if (visible.TryGetValue(id, out v)) return v; if (visible.Count > 2000) visible.Clear(); if (c is TerrainCollider) return visible[id] = true;
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>()) if (r.enabled) return visible[id] = true;
            Transform up = c.transform.parent; if (up != null) { Bounds b = c.bounds; foreach (Renderer r in up.GetComponentsInChildren<Renderer>()) if (r.enabled && Box.Meet(r.bounds, b)) return visible[id] = true; }
            Log("invisible in front of the player, ignored for the reticle: " + c.name); return visible[id] = false;
        }

        // First person: the camera sits inside the player's body, or carries a weapon / arms
        static string whyNot = "", inFront; float manLog; CharacterController saidSeat; bool IsFirstPerson(Camera c)
        {
            whyNot = "";            Vector3 p = c.transform.position; foreach (CharacterController k in FindObjectsOfType<CharacterController>()) if (Near(k.bounds, p)) { who = k; bodyRoot = k.transform; return true; } who = null; bodyRoot = null; if (Cfg.B("Debug", false) && Time.unscaledTime > manLog) { manLog = Time.unscaledTime + 5; string ml = "figures:"; foreach (CharacterController k in FindObjectsOfType<CharacterController>()) ml += " | " + k.name + (k.enabled ? "" : " (off)") + " feet " + (p - k.transform.position).Txt("F2") + " below the camera, bounds " + k.bounds.center.Txt("F2") + " size " + k.bounds.size.Txt("F2"); Log(ml); }
            for (Transform t = c.transform.parent; t != null; t = t.parent) { CapsuleCollider k = t.GetComponent<CapsuleCollider>(); if (k != null && !k.isTrigger) { Bounds b = k.bounds; b.Expand(.5f); if (Plain.Holds(b, p)) { bodyRoot = t; return true; } } }
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>()) if ((r is MeshRenderer || r is SkinnedMeshRenderer) && r.enabled && (r.bounds.center - p).magnitude < 1.5f) return true;
            // The body may be switched off, lie on another branch or carry an odd shape. A camera that stands right above the feet of something that moves like a player looks out of its eyes.
            if (Above(c, c.transform, p)) return true;
            // Some cameras do not hang on the player but run after a second camera that does, to glide more smoothly. Same place, same direction: it counts for both.
            foreach (Camera o in Bare.AllCameras) if (o != c && !o.orthographic && o.transform.parent != null && (o.transform.position - p).sqrMagnitude < .02f * worldScale * worldScale && Vector3.Angle(o.transform.rotation * Vector3.forward, c.transform.rotation * Vector3.forward) < 6 && Above(c, o.transform, p)) return true;
            // While the figure sits, lies or wakes up the game switches its CharacterController off: it has no size then and holds nothing, and the camera of such games hangs on nothing at all. But it still stands right below the eyes.
            if (Fixes.On(Fix.SeatedFigure)) foreach (CharacterController k in FindObjectsOfType<CharacterController>())
            {
                if (k.enabled) continue; Vector3 d = p - k.transform.position; float u = worldScale; if (d.y < .2f * u || d.y > 2.2f * u || new Vector2(d.x, d.z).magnitude > .45f * u || InFront(c, k.transform)) continue;
                who = k; bodyRoot = k.transform; if (saidSeat != k) { saidSeat = k; Log("the figure " + k.name + " is switched off right below the camera, still first person"); } return true;
            }
            /* learned in an earlier session: this camera turned on the spot */ if (c != spins && Cfg.S("SpinCam", "") == c.name) { spins = c; Log("the camera " + c.name + " turned on the spot before, seen as first person"); }
            return c == spins;
        }
        // "from" hangs somewhere on a player whose feet are below p
        bool Above(Camera c, Transform from, Vector3 p)
        {
            for (Transform t = from.parent; t != null; t = t.parent)
            {
                CharacterController k = t.GetComponent<CharacterController>(); Rigidbody b = t.GetComponent<Rigidbody>(); bool named = Bare.Tag(t.gameObject) == "Player" || t.name.IndexOf("player", StringComparison.OrdinalIgnoreCase) >= 0; if (k == null && b == null && !named) continue;
                Vector3 d = p - t.position; float side = new Vector2(d.x, d.z).magnitude; if (d.y < -.3f || d.y > 8 || side > Mathf.Max(.5f, d.y * .4f)) { whyNot = t.name + " is " + d.Txt("F2") + " away"; continue; } if (k == null && b == null && d.y < .4f) continue; if (InFront(c, t)) { whyNot = inFront + " of " + t.name + " stands in front"; continue; } bodyRoot = t; if (c != eyesOf) { eyesOf = c; Log("the camera sits above " + t.name + ", seen as first person"); } return true;
            }
            return false;
        }
        Camera eyesOf, spins; public void TurnsInPlace(float radius) { if (main == null || spins == main) return; spins = main; Cfg.Save("SpinCam", main.name); Log("the camera turns on the spot (" + radius.Txt("F2") + "), seen as first person"); sameView = 0; otherView = 9; askedCam = main; Person(); }
        // the player's figure stands before the camera: somebody looks over its shoulder
        static bool InFront(Camera c, Transform body)
        {
            Transform t = c.transform; Quaternion back = Quaternion.Inverse(t.rotation); foreach (SkinnedMeshRenderer r in body.GetComponentsInChildren<SkinnedMeshRenderer>()) { if (!r.enabled || (c.cullingMask & 1 << r.gameObject.layer) == 0) continue; Bounds b = r.bounds; if (b.size.magnitude < .8f) continue; Vector3 l = back * (b.center - t.position); if (l.z > .9f && Mathf.Abs(l.x) < l.z) { inFront = r.name + " " + b.size.Txt("F1") + " at " + l.Txt("F2"); return true; } } return false;
        }

        // The flat picture nobody looks at costs a third of the frame time, so the game's world cameras pause between the last LateUpdate and the end of the frame.
        // An empty scene instead would make automatic exposure believe it is night.
        readonly List<Camera> paused = new List<Camera>();
        // Games may force the canvases to update in the middle of a frame. Cameras paused that early would be missing for the rest of the game's code, and what it switches off meanwhile would come back.
        bool early;
#if IL2CPP
        static bool Forced() { return false; }   // the hook sorts those calls out
#else
        static bool Forced() { System.Diagnostics.StackTrace t = new System.Diagnostics.StackTrace(false); for (int i = 0; i < t.FrameCount; i++) { MethodBase m = t.GetFrame(i).GetMethod(); if (m != null && m.Name == "ForceUpdateCanvases") return true; } return false; }
#endif
#if !IL2CPP && !UNITY4 && !UNITY43
        // Some games draw their camera a second time from its own scripts at the first picture of a frame (ReCore). With the flat picture left out that first picture is our left eye:
        // Unity refuses ("Recursive culling with the same camera") and that eye keeps only the sky and the far land. Heard in Unity's own log, the flat picture is drawn again, for this game from now on.
        // each way in a method of its own: in a game that stripped its C# one of them may be missing (Golden Light has no Type.GetEvent)
        void ListenUnity() { try { Listen0(); } catch (Exception) { try { Listen1(); } catch (Exception x) { Log("Unity's log is not heard: " + x.Message); } } }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] void Listen0() { EventInfo e = typeof(Application).GetEvent("logMessageReceived"); if (e == null) throw new MissingMemberException(); e.AddEventHandler(null, new Application.LogCallback(UnityLog)); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] void Listen1() { Application.logMessageReceived += UnityLog; }
        int recursive; void UnityLog(string msg, string stack, LogType t)
        {
            if (msg == null || !rendering || !msg.StartsWith("Recursive culling") || !Cfg.B("SkipFlatRender", true) || ++recursive < 3) return;
            Cfg.Save("SkipFlatRender", "0"); Log("Unity refuses to draw the eyes first (the game draws its camera again at the first picture of a frame): the flat picture is drawn again, for this game from now on");
        }
#endif
        void PauseFlat() { if (ready) Ground(); if (!ready || !late || rendering || paused.Count > 0) return; if (Forced()) { if (!early) { early = true; Log("the game updates its canvases within the frame"); } return; } SkinScale(); if (!OnScreen) Pixels.Away(uiCam, canvases); Body.Hide(); if (!Cfg.B("SkipFlatRender", true)) return;
            // all of them, in Unity's own order: of two cameras with the same depth the one enabled last is on top, and enabling them again must not change that
            foreach (Camera c in Bare.AllCameras) if (c != null && c != uiCam && (c.targetTexture == null ? c.cullingMask != 0 && !IsUi(c) && (!helpers.Contains(c) || ForEyes(c)) : Twins.Has(c) || c == pictureCam)) paused.Add(c); 
            // They stay enabled and only get an empty picture area, which Unity skips: the game's code may still switch cameras between here and the end of the frame (its film sequences do), and Camera.main keeps working.
            pausedRect.Clear(); byRect = !rectFails && !Quality.OwnPipeline && Fixes.On(Fix.PauseByRect); asleep = byRect && hangs && Waker(); foreach (Camera c in paused) { pausedRect.Add(c.rect); if (byRect) c.rect = new Rect(0, 0, 0, 0); if (!byRect || asleep) c.enabled = false; }
            // Canvases hanging in the world: right after this Unity queues them for every enabled camera. A paused camera would keep them, and the first eye would get them twice, so every menu would look more solid in one eye than in the other. So for this one moment the cameras are switched off; a tiny camera of ours, the first to be drawn, wakes them up.
        }
        readonly List<Rect> pausedRect = new List<Rect>(); bool byRect, hangs, asleep; Camera waker; RenderTexture wakerTo;
        bool Waker()
        {
            if (!Fixes.On(Fix.UiOnce)) { if (waker != null) waker.enabled = false; return false; }
            if (waker == null) { GameObject go = new GameObject("GUVR waker"); DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideAndDontSave; go.transform.position = new Vector3(0, -5000, 0); waker = go.AddComponent<Camera>(); wakerTo = new RenderTexture(16, 16, 16, RenderTextureFormat.ARGB32); wakerTo.hideFlags = HideFlags.HideAndDontSave; waker.targetTexture = wakerTo; waker.renderingPath = RenderingPath.Forward; waker.orthographic = true; waker.clearFlags = CameraClearFlags.Depth; waker.cullingMask = 0; waker.nearClipPlane = .1f; waker.farClipPlane = 1; waker.depth = -1000; if (hdrProp != null) Allow(hdrProp, waker, false); if (allowMsaa != null) Allow(allowMsaa, waker, false); Hook(waker); Log("menus hang in the world, drawn once per eye"); return false; }
            waker.enabled = true; return true;
        }
        void WakeCams() { if (!asleep) return; asleep = false; foreach (Camera c in paused) if (c != null) c.enabled = true; }
        public void ResumeFlat() { for (int i = 0; i < paused.Count; i++) { Camera c = paused[i]; if (c == null) continue; if (!byRect) c.enabled = true; else { if (asleep) c.enabled = true; if (c.rect.width == 0) c.rect = pausedRect[i]; } } asleep = false; paused.Clear(); }
#if !IL2CPP
        void OnDisable() { ResetRoom(); }
        void OnDestroy() { ResetRoom(); Canvas.willRenderCanvases -= PauseFlat; ResumeFlat(); I = null; }
#endif
        // Some games keep their UI camera disabled and draw it by hand, often in the middle of the main camera's image effects. Caught drawing to the screen once, it draws to the panel from then on.
        readonly List<Camera> byHand = new List<Camera>();
        static bool PureUi(Camera c) { return (c.cullingMask == 0 || c.cullingMask == UiLayerMask) && (c.clearFlags == CameraClearFlags.Depth || c.clearFlags == CameraClearFlags.Nothing); }   // others are helpers for lights, maps, reflections
        // Some games switch their world camera off and draw it from a script into a picture of the screen's size, which an effect then lays on the screen (The Signal From TÃ¶lva).
        // Uni2VR only took cameras that are switched on, so the eyes stayed black. Seen drawing like that, the camera counts for the eyes as well.
        readonly Dictionary<Camera, int> scriptDrawn = new Dictionary<Camera, int>();
        void ScriptDraws(Camera c) { RenderTexture t = c.targetTexture; if (t == null || t.width < Screen.width / 2 || t.height < Screen.height / 2 || c.cullingMask == 0 || IsUi(c)) return; if (!scriptDrawn.ContainsKey(c)) Log("the game draws " + c.name + " itself while it is switched off (into " + t.width + "x" + t.height + "): the eyes draw it too"); scriptDrawn[c] = Time.frameCount; }
        bool ScriptDrawn(Camera c) { int f; return c != null && !c.enabled && scriptDrawn.TryGetValue(c, out f) && Time.frameCount - f < 10 && c.gameObject.activeInHierarchy; }
        // Nothing in the world to draw: then nobody but the game's script draws such a camera, and its menu went to the window alone (title of Gone Home). It is drawn once more, to the panel.
        readonly Dictionary<Camera, int> handSeen = new Dictionary<Camera, int>(); bool handOurs, handTold;
        // Often that camera is empty itself: its script draws the real menu cameras straight to the window. Those are the ones the panel needs.
        readonly List<Camera> handInner = new List<Camera>(), handNow = new List<Camera>();
        // a camera that sees nothing at all and is drawn by hand: its script puts the whole picture together out of cameras that are switched off, in the world too (Gone Home)
        int composedAt = -99; bool Composed { get { return Time.frameCount - composedAt <= 3; } }   // in the world that happens in the middle of the main camera, so while the eyes are drawn
        // the thing in the player's hand has a camera of its own there: it belongs to the eyes
        bool InnerHand(Camera c) { return c != null && !c.enabled && !c.orthographic && c.cullingMask != 0 && !IsUi(c) && c.targetTexture == null && c != uiCam && c != waker && c.clearFlags == CameraClearFlags.Depth; }
        bool InnerMenu(Camera c) { return c != null && !c.enabled && c.orthographic && c.cullingMask != 0 && c.targetTexture == null && c != uiCam && c != waker && (c.clearFlags == CameraClearFlags.Depth || c.clearFlags == CameraClearFlags.Nothing); }
        bool HandMenu(RenderTexture to, Color ground, bool first)
        {
            if (byHand.Count == 0 || world.Count > 0 && !Composed || !Fixes.On(Fix.HandMenu)) { if (handInner.Count > 0) handInner.Clear(); return first; }
            handNow.Clear(); foreach (Camera c in handInner) { int n; if (InnerMenu(c) && c.gameObject.activeInHierarchy && handSeen.TryGetValue(c, out n) && Time.frameCount - n <= 3) handNow.Add(c); } if (handNow.Count == 0) { if (world.Count > 0) return first; handNow.AddRange(byHand); } else handNow.Sort(delegate(Camera a, Camera b) { return a.depth.CompareTo(b.depth); });
            foreach (Camera c in handNow)
            {
                int f; if (c == null || c.enabled || !handSeen.TryGetValue(c, out f) || Time.frameCount - f > 3) continue; if (!handTold) { handTold = true; Fixes.May(Fix.HandMenu, c.name); }
                CameraClearFlags cf = c.clearFlags; Color bg = c.backgroundColor; bool hdr = hdrProp != null && (bool)hdrProp.GetValue(c, null), ms = allowMsaa != null && (bool)allowMsaa.GetValue(c, null); RenderTexture was = c.targetTexture;
                if (first) { c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = ground; } if (hdr) Allow(hdrProp, c, false); if (ms) Allow(allowMsaa, c, false); c.targetTexture = to; handOurs = true;
                try { Bare.Render(c); } finally { handOurs = false; c.targetTexture = was; c.clearFlags = cf; c.backgroundColor = bg; if (hdr) Allow(hdrProp, c, true); if (ms) Allow(allowMsaa, c, true); } first = false;
            }
            return first;
        }
        void SeenInner(Camera c)
        {
            if (byHand.Contains(c)) { if (c.cullingMask == 0) composedAt = Time.frameCount; return; } if (world.Count > 0 && !Composed || !Fixes.On(Fix.HandMenu)) return;   // whatever we draw ourselves has a picture of ours as its target
            if (InnerMenu(c)) { handSeen[c] = Time.frameCount; if (!handInner.Contains(c)) { handInner.Add(c); Log("menu camera drawn by the game's script: " + c.name); } }
            else if (world.Count > 0 && InnerHand(c)) { if (!scriptDrawn.ContainsKey(c)) Log("camera for things in the hand drawn by the game's script: " + c.name); scriptDrawn[c] = Time.frameCount; }
        }
        int leaks; bool rectFails; public void SeenRendering(Camera c) { if (handOurs) return; if (byHand.Count > 0 && c != null && !c.enabled) SeenInner(c); if (c != null && !rendering && byHand.Count > 0 && byHand.Contains(c)) handSeen[c] = Time.frameCount; if (c != null && !c.enabled && !rendering && c != waker && c != uiCam) ScriptDraws(c); if (rendering && !twinDraw) { Twins.Inside(c); InnerFit(c); } if (c == waker) { if (c != null) WakeCams(); return; } if (byRect && !rendering && paused.Contains(c) && ++leaks > 3 && !rectFails) { rectFails = true; Log("this Unity draws cameras without a picture area, they are switched off instead"); } if (c.enabled || c == uiCam || c.targetTexture != null || !PureUi(c) || paused.Contains(c) || world.Exists(delegate(Shot s) { return s.cam == c; }) || byHand.Contains(c)) return; byHand.Add(c); Log("UI camera drawn by hand: " + c.name); }
        void FindIdleCams() { foreach (Camera c in FindObjectsOfType<Camera>()) if (!c.enabled && c != uiCam && c.targetTexture == null && (PureUi(c) || byHand.Count > 0 && (world.Count == 0 || Composed) && (InnerMenu(c) || InnerHand(c)))) Hook(c); byHand.RemoveAll(delegate(Camera c) { return c == null; }); }
        void ByHand(RenderTexture t) { foreach (Camera c in byHand) if (c != null && !c.enabled) c.targetTexture = t; }
        // must stay the last component of the camera
#if IL2CPP
        static void Hook(Camera c) { }   // hooks see all cameras
#else
        static void Hook(Camera c) { MonoBehaviour[] m = c.GetComponents<MonoBehaviour>(); if (m.Length > 0 && m[m.Length - 1] is CamHook) return; CamHook h = c.GetComponent<CamHook>(); if (h != null) Destroy(h); c.gameObject.AddComponent<CamHook>(); }
#endif
        Camera eyeCam; Matrix4x4 eyeProj; readonly EyeDepth depthPass = new EyeDepth();
        public void KeepProjection(Camera c, bool beforeRender = false)
        {
            if (!rendering || c != eyeCam) return;
            Project(c, eyeProj);
            if (beforeRender) depthPass.BeforeRender(c);
        }
        // A camera the game draws by hand while the eye is drawn (outlines of things to use, masks, the sky into a picture), standing where the game's camera stands: its picture is laid over
        // the eye's picture, so it has to be taken from the eye, with the eye's lens. Otherwise outlines sit beside the things. Right after the eye it is back where it was.
        struct Fit { public Camera c; public Vector3 lp; public Quaternion lr; } readonly List<Fit> fits = new List<Fit>(); readonly List<Camera> fitSaid = new List<Camera>(); int eyeNow; Vector3 shotReal; Quaternion shotRot;
        void InnerFit(Camera c)
        {
            if (c == null || c == eyeCam || eyeCam == null || c.targetTexture == null || c.orthographic || Rig.Own(c.targetTexture) || !Fixes.On(Fix.FitInner)) return; foreach (Fit x in fits) if (x.c == c) return;
            Transform t = c.transform, e = eyeCam.transform; float u = worldScale; bool atEye = (t.position - e.position).magnitude < .02f * u && TurnOf(t.rotation, e.rotation) < 1.5f, atGame = (t.position - shotReal).magnitude < .02f * u && TurnOf(t.rotation, shotRot) < 1.5f; if (!atEye && !atGame) return;
            Matrix4x4 m = c.projectionMatrix; if (Mathf.Abs(m[0, 2]) > 1e-4f || Mathf.Abs(m[1, 2]) > 1e-4f) return;   // a lens of its own (or already the eye's)
            Fit f; f.c = c; f.lp = t.localPosition; f.lr = t.localRotation; fits.Add(f); if (atGame && !atEye) { t.position = e.position; t.rotation = e.rotation; } Project(c, Projection(eyeNow, c.nearClipPlane, c.farClipPlane));
            if (!fitSaid.Contains(c)) { fitSaid.Add(c); Log("camera " + c.name + " is drawn by the game while the eyes are drawn: it takes the eye's place and lens"); }
        }
        void FitsBack() { foreach (Fit f in fits) if (f.c != null) { f.c.ResetProjectionMatrix(); f.c.transform.localPosition = f.lp; f.c.transform.localRotation = f.lr; } fits.Clear(); }
        // Temporal anti-aliasing (also after it was switched off) lets transparent objects use a second matrix, "nonJittered": particles and glass would sit at wrong places in both eyes.
        static readonly PropertyInfo plainProj = typeof(Camera).GetProperty("nonJitteredProjectionMatrix"), clearJitter = typeof(Camera).GetProperty("useJitteredProjectionMatrixForTransparentRendering"); static readonly object[] noIndex = null;
        static void Project(Camera c, Matrix4x4 m)
        {
            c.projectionMatrix = m; if (plainProj == null || clearJitter == null) return;
            if (!(bool)clearJitter.GetValue(c, noIndex)) plainProj.SetValue(c, m, noIndex);
        }

        // ---- cameras ----
        // Universal Render Pipeline: "overlay" cameras (held items, weapons) are drawn together with their base camera and cannot be drawn alone
        static bool urpSearched; static Type urpData; static PropertyInfo urpType;
        static bool IsOverlay(Camera c)
        {
            if (!urpSearched) { urpSearched = true; urpData = FindType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData"); if (urpData != null) urpType = urpData.GetProperty("renderType"); }
            if (urpType == null) return false; Component d = c.GetComponent(urpData); return d != null && Convert.ToInt32(urpType.GetValue(d, null)) == 1;
        }
        void StackedOn(int i, Vector3 hp, Quaternion hr)
        {
            foreach (Shot s in world) if (s.over)
            {
                Quaternion a = Anchor(s); Transform t = s.cam.transform; t.position = s.pos + a * hp; t.rotation = a * hr; s.cam.rect = new Rect(0, 0, 1, 1); s.cam.targetTexture = eye[i]; Lens(s.cam, i); s.cam.projectionMatrix = Projection(i, s.cam.nearClipPlane, s.cam.farClipPlane);
            }
        }
        void StackedOff() { foreach (Shot s in world) if (s.over && s.cam != null) { s.cam.targetTexture = null; s.cam.ResetProjectionMatrix(); Bare.ResetAspect(s.cam); s.cam.fieldOfView = s.fov; s.cam.rect = s.rect; s.cam.transform.localPosition = s.lp; s.cam.transform.localRotation = s.lr; } }
        Quaternion Anchor(Shot s) { if (InPortal) return s.rot; float y = Yaw(s.rot); bool free = (ctl.mode == Controls.Mode.Aim || (ctl.mode == Controls.Mode.Menu && ctl.firstPerson && ctl.hasView)) && Mathf.Abs(Mathf.DeltaAngle(y, mainYaw)) < 1f; float slip = Mathf.Abs(Mathf.DeltaAngle(y, mainYaw)) < 1f ? ctl.slip : 0; float calm = Mathf.Abs(Mathf.DeltaAngle(y, mainYaw)) < 1f ? shakeYaw : 0; return free ? Tilt * Quaternion.Euler(lean, ctl.viewYaw, 0) : lockHorizon ? Tilt * Quaternion.Euler(lean, y - slip + calm, 0) : Quaternion.Euler(0, calm - slip, 0) * s.rot; }
        // Field of view and aspect, not only the matrix: many image effects compute their fog and reflections from these two.
        // lopsided pictures ("Skip Unseen Edge"): the smallest even view around them, for everything that asks the camera for its angle
        void Lens(Camera c, int i)
        {
            if (InPortal)
            {
                c.aspect = StereoPortal.Width / StereoPortal.Height;
                c.fieldOfView = 2 * Mathf.Atan(StereoPortal.Height / (2 * portal.eyes[i].distance)) * Mathf.Rad2Deg;
                return;
            }
            int o = 14 + i * 4; float r = Mathf.Max(f[o + 1], -f[o]), t = Mathf.Max(f[o + 2], -f[o + 3]); if (r < .1f || t < .1f) return; c.aspect = r / t; c.fieldOfView = 2 * Mathf.Atan(t) * Mathf.Rad2Deg;
        }
        // Option: the game's own camera gets a wider lens while the game's code runs, for games that hide things by their own field of view. Everything in here keeps counting with the lens the game chose.
        Camera wideCam; float wideGame, wideOurs, wideWant;
        void FovBack() { if (wideCam != null && Mathf.Abs(wideCam.fieldOfView - wideOurs) < .01f) wideCam.fieldOfView = wideGame; wideCam = null; }
        void FovAgain() { if (wideCam == null) return; float now = wideCam.fieldOfView; if (Mathf.Abs(now - wideOurs) < .01f) return; wideGame = now; if (now < wideWant) wideCam.fieldOfView = wideWant; wideOurs = wideCam.fieldOfView; }
        void FovWide(int ms)
        {
            if (ms < 0) return; Shot s = world[ms]; if (s.cam.orthographic) return; float ty = Mathf.Max(f[16], f[20]); Quality.See(s.fov, ty); if (!Cfg.B("WideFov", false) || ctl.mode == Controls.Mode.Menu) return;
            wideWant = Mathf.Min(2 * Mathf.Atan(Mathf.Max(ty, Mathf.Max(f[15], f[19]) / Mathf.Max(s.cam.aspect, .1f)) * 1.1f) * Mathf.Rad2Deg, 130); if (s.fov >= wideWant) return; wideCam = s.cam; wideGame = s.fov; s.cam.fieldOfView = wideWant; wideOurs = s.cam.fieldOfView; if (!saidWide) { saidWide = true; Log("field of view for the game " + wideGame.Txt("0") + " -> " + wideOurs.Txt("0")); }
        }
        bool saidWide, saidFar;
        // Option: farther than the game draws, also what it hides per layer
        static float Farther { get { return Mathf.Clamp(Cfg.F("ViewDistance", 1), 1, 4); } } Camera farCam; float farGame; float[] farLayers;
        void FarOut(int ms)
        {
            float k = Farther; if (ms < 0 || k <= 1) return; farCam = world[ms].cam; farGame = farCam.farClipPlane; farCam.farClipPlane = farGame * k; farLayers = null;
            try { float[] l = Layers(farCam); if (l != null) { bool any = false; float[] m = new float[l.Length]; for (int i = 0; i < l.Length; i++) { m[i] = l[i] * k; any |= l[i] != 0; } if (any) { SetLayers(farCam, m); farLayers = l; } } } catch (Exception) { }
            if (!saidFar) { saidFar = true; Log("view distance " + farGame.Txt("0") + " -> " + (farGame * k).Txt("0") + (farLayers != null ? ", layers too" : "")); }
        }
        void FarBack() { if (farCam != null) { farCam.farClipPlane = farGame; if (farLayers != null) SetLayers(farCam, farLayers); } farCam = null; farLayers = null; }
#if IL2CPP
        static float[] Layers(Camera c) { return c.layerCullDistances; } static void SetLayers(Camera c, float[] v) { c.layerCullDistances = v; }
#else
        static readonly PropertyInfo layerProp = typeof(Camera).GetProperty("layerCullDistances");
        static float[] Layers(Camera c) { return layerProp == null || !layerProp.CanWrite ? null : layerProp.GetValue(c, null) as float[]; } static void SetLayers(Camera c, float[] v) { layerProp.SetValue(c, v, null); }
#endif
        // Games that cull by themselves get the headset's view, a little wider because it is one frame old.
        readonly float[] seeP = new float[16], seeV = new float[16], wide = new float[16], camAt = new float[3];
        void WideCulling(int ms)
        {
            if (ms < 0 || !Fixes.On(Fix.WideCulling)) return; Shot s = world[ms]; int o = 14; float tx = Mathf.Max(f[o + 1], f[o + 5]) * 1.25f, ty = Mathf.Max(f[o + 2], f[o + 6]) * 1.25f, n = .02f, fa = s.cam.farClipPlane * Farther;
            Matrix4x4 p = Matrix4x4.zero; p[0, 0] = 1 / tx; p[1, 1] = 1 / ty; p[2, 2] = -(fa + n) / (fa - n); p[2, 3] = -2 * fa * n / (fa - n); p[3, 2] = -1;
            Quaternion r = ToWorld(HeadRot(0)); Vector3 at = ToWorld(Head()) - r * Vector3.forward * .5f * worldScale; if (GrassView.On || Cfg.B("KeepObjects", false)) { Matrix4x4 v = Matrix4x4.TRS(at, r, new Vector3(1, 1, -1)).inverse; for (int i = 0; i < 16; i++) { seeP[i] = p[i]; seeV[i] = v[i]; } Native.guvr_keep_view(seeP, seeV); } p = p * Matrix4x4.TRS(at, r, new Vector3(1, 1, -1)).inverse; for (int i = 0; i < 16; i++) wide[i] = p[i];
            Vector3 g = s.cam.transform.position; camAt[0] = g.x; camAt[1] = g.y; camAt[2] = g.z; float py = 1 / Mathf.Tan((wideCam == s.cam ? wideOurs : s.fov) * .5f * Mathf.Deg2Rad); Native.guvr_cull(1, wide, py / s.cam.aspect, py, camAt, 3 * worldScale); Culling(s.cam, p);
        }
        // Render pipelines of their own and CullingGroups ask the camera for its culling matrix, not GeometryUtility: while the game works it gets the headset's view as well.
        Camera culled;
#if IL2CPP
        void Culling(Camera c, Matrix4x4 m) { if (!c.HasCulling) return; c.SetCulling(m); culled = c; }
        void CullingOff() { if (culled != null) culled.ResetCulling(); culled = null; }
#elif UNITY4
        void Culling(Camera c, Matrix4x4 m) { } void CullingOff() { }
#else
        static PropertyInfo cullProp; static MethodInfo cullReset; static bool cullSought;
        void Culling(Camera c, Matrix4x4 m) { if (!cullSought) { cullSought = true; cullProp = typeof(Camera).GetProperty("cullingMatrix"); cullReset = typeof(Camera).GetMethod("ResetCullingMatrix", Type.EmptyTypes); } if (cullProp == null || cullReset == null) return; cullProp.SetValue(c, m, null); culled = c; }
        void CullingOff() { if (culled != null && cullReset != null) cullReset.Invoke(culled, null); culled = null; }
#endif
        // Where the eyes belong: in third person optionally into the head of the character, and never below the ground.
        // Flat games put the near plane far out (30 cm and more, flight games metres): in the headset an arm, a weapon or the cockpit wall comes closer than that and is cut open.
        // The eyes see from 3 cm on; inside a figure's head (eyes of the figure) from 8 cm, so its own face stays out. Without reversed depth the far plane sets a limit, else distant things would flicker.
        float Near(float game, float far)
        {
            float u = worldScale, want = bodyOn ? .08f * u : Mathf.Min(game, Cfg.F("NearClip", .03f) * u), floor = Mathf.Min(far * 1e-6f, game); /* as close as the setting says, also in games without reversed depth: a near plane of decimeters lets the player look through floors and walls when leaning, and that is worse than a distant flicker */
            float r = Mathf.Max(Mathf.Max(want, floor), 1e-4f);
            string nk = Mathf.RoundToInt(r * 1000) + "/" + Mathf.RoundToInt(game * 1000); if (saidNears.Count < 20 && saidNears.Add(nk)) { Log("near plane for the eyes " + r.Txt("0.####") + " m (the game: " + game.Txt("0.####") + ", far " + far.Txt("0.#") + (bodyOn ? ", own body" : "") + ")"); }
            return r;
        }
        readonly HashSet<string> saidNears = new HashSet<string>();
        bool bodyOn; float lift; public bool InBody { get { return bodyOn; } }
        void Place()
        {
            bodyOn = false; int m = MainShot(); if (m < 0) { lift = 0; return; } if (haveCenter) Body.Front = Yaw(Room()) + centerYaw; Vector3 from = world[m].pos, to = from; if (Body.On && !ctl.firstPerson && (Camera.main == null || world[m].cam == Camera.main) /* not in film sequences */ && Body.Eye(from, world[m].rot, Time.unscaledDeltaTime, out to)) bodyOn = true;
            if (ctl.steady && !bodyOn && Body.Figure) to = Orbit(from, world[m].rot); else orbOn = false;
            if (!ctl.firstPerson && haveCenter)
            {
                float down = -(Head().y - center.y) * worldScale, gap = .3f * worldScale, want = 0, top = .05f; RaycastHit hit; if (down + gap > 0 && Physics.Raycast(to + Vector3.up * top, Vector3.down, out hit, down + gap + top, -5) && !hit.collider.isTrigger) want = down + gap + top - hit.distance;
                lift = Mathf.Lerp(lift, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime * (want > lift ? 12 : 3))); to.y += lift;
            }
            else lift = 0;
            Shake(Cabin.In(from), Yaw(world[m].rot) - Cabin.Yaw); shakePos = Cabin.Out(shakePos); if (!(ctl.firstPerson && eyeKnown) && !bodyOn) to += shakePos;
            if (ctl.firstPerson) { to = Anchored(from, world[m].rot); Vector3 even = Cabin.Out(Paced(Vector3.zero, Cabin.In(eyeKnown && bodyRoot != null ? bodyRoot.position : from))); if (eyeKnown) to += even; else to += even * (1 - shAmt) + shakePos; /* both take out the same jerk of the physics steps: together they would put it back in the other way round */ if (!Tilted) to += Cabin.Out(Steady(Cabin.In(to))); else calmOn = false; }
            Vector3 off = new Vector3(Cfg.F("CamX", 0), Cfg.F("CamY", 0), Cfg.F("CamZ", 0)); if (off != Vector3.zero) to += Tilt * Quaternion.Euler(0, bodyOn ? LookYaw : ctl.firstPerson && ctl.hasView && ctl.mode != Controls.Mode.Pad ? BodyYaw(Yaw(world[m].rot)) : Yaw(world[m].rot), 0) * off * worldScale;   // the player's own camera offset: sideways, up, forward along the view (in first person the player's, the game's camera follows the hand)
            to += Pushed(to) + Tele(world[m]); if (bodyOn) { Vector3 e = Straight() - center; e = Room() * e * worldScale + push; e.y = 0; Body.Under = e; } Wobble(from, to); Cabin.Eyes(to); if (to == from) return; Vector3 d = to - from; for (int n = 0; n < world.Count; n++) if ((world[n].pos - from).sqrMagnitude < 1) { Shot s = world[n]; s.pos += d; world[n] = s; }
        }
        // A camera hundreds of metres away with a field of view of one degree (a flat, drawing-like picture): without the zoom the thing it shows is a dot on the horizon. The eyes go forward to where
        // it fills the view as it fills the picture. Scopes stay as they are: they zoom less and belong to somebody who aims.
        float teleAt, teleFar; Camera teleOf; float teleFov; bool saidTele; Vector3 Tele(Shot s)
        {
            float v = s.fov; if (v >= 12 || v <= 0 || s.cam.orthographic || bodyOn || ctl.mode == Controls.Mode.Aim || Mouse.Locked || ctl.firstPerson && bodyRoot != null && s.cam.transform.IsChildOf(bodyRoot) || !Fixes.On(Fix.TeleCamera)) { teleOf = null; return Vector3.zero; }
            Vector3 f = s.rot * Vector3.forward; float open = Mathf.Tan(v * Mathf.Deg2Rad / 2); if (s.cam != teleOf || Time.unscaledTime > teleAt || Mathf.Abs(teleFov - v) > .5f)
            {
                teleOf = s.cam; teleFov = v; teleAt = Time.unscaledTime + 1; float best = 0; Renderer hit = null; Quaternion q = Quaternion.Inverse(s.rot); foreach (Renderer r in FindObjectsOfType<Renderer>())
                {
                    if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer) || (s.cam.cullingMask & 1 << r.gameObject.layer) == 0 || r.transform.IsChildOf(s.cam.transform)) continue; Bounds b = r.bounds; Vector3 l = q * (b.center - s.pos); float half = b.extents.magnitude, d = l.z; if (d < 1 || d - half < 1 || half > d * .5f) continue;
                    float frame = d * open; if (half < frame * .15f || Mathf.Abs(l.x) > half + frame * .1f || Mathf.Abs(l.y) > half + frame * .1f || half > frame * 12) continue; float score = 1 / d; if (score > best) { best = score; hit = r; }
                }
                float far = hit == null ? 0 : 1 / best; if (far > 0 || teleFar > 0 && !saidTele) teleFar = far; if (far > 0 && !saidTele && Fixes.May(Fix.TeleCamera, "field of view " + v.Txt("F1") + ", " + hit.name + " is " + far.Txt("F0") + " away")) saidTele = true;
            }
            if (teleFar <= 0 || !saidTele) return Vector3.zero; float k = Mathf.Clamp01((12 - v) / 6), near = teleFar * open / Mathf.Tan(25 * Mathf.Deg2Rad); return f * (teleFar - Mathf.Max(near, .5f * worldScale)) * k * (near < teleFar ? 1 : 0);
        }
        // Camera shake (a crash, explosions, an earthquake): the whole world trembles around the player, and at the picture rate of the headset every tremble is seen twice.
        // Found by its quick turns of direction; then the view follows a calm copy of the camera. Slow movement and cuts pass unchanged, without shaking nothing lags.
        float shYaw, shYawV, shRawYaw, shRawV, shAmt, shGoal, shWin, shakeYaw; Vector3 shPos, shPosV, shRaw, shRawPV, shakePos; bool shOn, saidShake; int shFlips;
        void Shake(Vector3 p, float yaw)
        {
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, .001f, .1f), u = worldScale;
            if (!calmShake || Time.timeScale == 0 || ctl.mode == Controls.Mode.Menu && !ctl.firstPerson) { shOn = false; shakeYaw = 0; shakePos = Vector3.zero; shAmt = shGoal = 0; return; }
            if (!shOn || (p - shRaw).magnitude > 1.5f * u || Mathf.Abs(Mathf.DeltaAngle(shRawYaw, yaw)) > 30) { shOn = true; shPos = shRaw = p; shYaw = shRawYaw = yaw; shYawV = shRawV = 0; shPosV = shRawPV = Vector3.zero; shakeYaw = 0; shakePos = Vector3.zero; shAmt = shGoal = 0; return; }
            // turns of direction: fast movement that goes back right away
            float v = Mathf.DeltaAngle(shRawYaw, yaw) / dt; Vector3 pv = (p - shRaw) / dt; if (v * shRawV < 0 && Mathf.Abs(v) > 12 && Mathf.Abs(shRawV) > 12) shFlips++; if (Vector3.Dot(pv, shRawPV) < 0 && pv.magnitude > .25f * u && shRawPV.magnitude > .25f * u) shFlips++; shRawYaw = yaw; shRawV = v; shRaw = p; shRawPV = pv;
            shWin += dt; if (shWin > .5f) { bool shaking = shFlips >= 4; if (shFlips > 0 && Cfg.B("Debug", false)) Log("camera shake: " + shFlips + " turns of direction in half a second"); shWin = 0; shFlips = 0; if (shaking && !saidShake) { saidShake = true; Log("the camera shakes: the view follows it calmly"); } shGoal = shaking ? 1 : 0; } shAmt += Mathf.Clamp(shGoal - shAmt, -dt, dt * 4); /* fades in and out: every step of the strength would be a jerk */
            // a tracking filter keeps up with steady movement and leaves out the trembling
            float a = 1 - Mathf.Exp(-dt * 5), b = a * a / (2 - a); float gy = shYaw + shYawV * dt, my = Mathf.DeltaAngle(gy, yaw); shYaw = gy + my * a; shYawV += my * (b / dt);
            Vector3 gp = shPos + shPosV * dt, mp = p - gp; shPos = gp + mp * a; shPosV += mp * (b / dt);
            shakeYaw = Mathf.Clamp(Mathf.DeltaAngle(yaw, shYaw), -8, 8) * shAmt; Vector3 o = (shPos - p) * shAmt; shakePos = o.magnitude > .3f * u ? o.normalized * .3f * u : o;
        }
        // The player leans or walks into a wall: the view stops in front of it. The way goes from where the game has the eyes (inside the figure: from its middle) to the head, and a little space is kept to all sides.
        Vector3 push; bool Wall(Vector3 o, Vector3 d, float far, out float hit)
        {
            hit = far; bool any = false; Transform self = main == null ? null : main.transform.root, man = ctl.firstPerson ? bodyRoot : Body.Root;
            foreach (RaycastHit x in Physics.RaycastAll(o, d, far, -5)) { Collider c = x.collider; if (c.isTrigger || x.distance >= hit || x.distance <= 0 || c is CharacterController || (man != null && c.transform.IsChildOf(man)) || (self != null && c.transform.root == self && man == null)) continue; Rigidbody b = c.attachedRigidbody; if (b != null && !b.isKinematic) continue; if (!Visible(c)) continue; hit = x.distance; any = true; } return any;
        }
        static readonly Vector3[] round = { Vector3.forward, new Vector3(0, 0, -1), new Vector3(-1, 0, 0), Vector3.right, new Vector3(.7f, 0, .7f), new Vector3(-.7f, 0, .7f), new Vector3(.7f, 0, -.7f), new Vector3(-.7f, 0, -.7f), Vector3.up };
        Vector3 Pushed(Vector3 at)
        {
            if (!haveCenter || !Fixes.On(Fix.WallPush) || ctl.mode == Controls.Mode.Menu && Time.timeScale == 0) { push = Vector3.zero; return push; } float u = worldScale, space = .16f * u, hit; Vector3 off = Room() * (Head() - center) * u, eye = at + off, from = at, want = Vector3.zero;
            if (bodyOn) { Vector3 m = Body.At; if ((m - at).magnitude < 6 * u) from = new Vector3(m.x, at.y, m.z); } Vector3 way = eye - from; float len = way.magnitude;
            if (len > .02f && Wall(from, way / len, len + space, out hit)) want = way / len * (Mathf.Max(0, hit - space) - len); Vector3 p = eye + want; Quaternion turn = Tilt * Quaternion.Euler(0, ctl.viewYaw, 0);
            foreach (Vector3 r in round) { Vector3 d = turn * r; if (Wall(p, d, space, out hit)) p -= d * (space - hit); } want = p - eye; if (want.magnitude > len + space * 2) want = want.normalized * (len + space * 2);
            push = Vector3.Lerp(push, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime * (want.sqrMagnitude > push.sqrMagnitude ? 30 : 8))); if (push.magnitude < .001f * u && want == Vector3.zero) push = Vector3.zero; return push;
        }
        // The hand turns the game's camera about the figure, the player's eyes stay where they were: the place beside the figure as seen at the start, only distance and side follow.
        bool orbOn; Vector3 orb; float orbPitch; Vector3 Orbit(Vector3 p, Quaternion q)
        {
            Vector3 pivot = Body.HeadAt, l = Quaternion.Inverse(q) * (p - pivot); Vector3 d = q * Vector3.forward; if (!orbOn) { orbOn = true; orb = l; orbPitch = -Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg; } else orb = Vector3.Lerp(orb, l, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 6)); return pivot + Quaternion.Euler(orbPitch, ctl.viewYaw, 0) * orb;
        }
        // The game's camera sits a bit in front of the axis the body turns about, and nods about the neck. The hand aims with that camera, so every movement of the hand would push the player's eyes around.
        // Like UEVR, which hangs the view on the pawn: the place comes from the body, the offset of the eyes is learned while the camera looks ahead, and turned with the player instead of the hand.
        Transform bodyRoot, anchoredTo; Vector3 eyeOff; bool eyeKnown, saidAnchor; Vector3 Anchored(Vector3 p, Quaternion rot)
        {
            if (ctl.mode == Controls.Mode.Pad || bodyRoot == null || main == null || !main.transform.IsChildOf(bodyRoot)) { eyeKnown = false; return p; }
            float u = worldScale, cy = Yaw(rot), ay = BodyYaw(cy), pitch = Mathf.Abs(Mathf.DeltaAngle(0, Mathf.Asin(Mathf.Clamp((Untilt * rot * Vector3.forward).y, -1, 1)) * Mathf.Rad2Deg)), dt = Time.unscaledDeltaTime; if (pitch > 85) return eyeKnown ? bodyRoot.position + Tilt * (Quaternion.Euler(0, ay, 0) * new Vector3(eyeOff.x, 0, eyeOff.z) + new Vector3(0, eyeOff.y, 0)) : p;
            Vector3 l = Quaternion.Inverse(Quaternion.Euler(0, cy, 0)) * (Untilt * (p - bodyRoot.position)); if (new Vector2(l.x, l.z).magnitude > .7f * u) { eyeKnown = false; return p; }
            if (ctl.mode == Controls.Mode.Menu && (!eyeKnown || anchoredTo != bodyRoot)) return p; if (!eyeKnown || anchoredTo != bodyRoot) { eyeKnown = true; anchoredTo = bodyRoot; eyeOff = l; if (!saidAnchor) { saidAnchor = true; Log("view hangs on the body: " + bodyRoot.name + ", eyes at " + l.Txt("F2")); } }
            float steep = Mathf.Clamp01((pitch - 8) / 14); Vector3 dev = l - eyeOff; bool side = Mathf.Abs(Mathf.DeltaAngle(cy, ay)) < 25;
            if (new Vector2(dev.x, dev.z).magnitude > .4f * u) { eyeOff.x = l.x; eyeOff.z = l.z; } else if (steep == 0 && side) { float k = 1 - Mathf.Exp(-dt * 2); eyeOff.x += dev.x * k; eyeOff.z += dev.z * k; }
            // height: crouching, stairs and jumps always count. Only what nodding alone can do is taken out.
            float y = l.y; if (steep == 0) eyeOff.y = l.y; else { y = Mathf.Lerp(l.y, eyeOff.y, steep * Mathf.Clamp01((.35f - Mathf.Abs(dev.y) / u) / .15f)); eyeOff.y = Mathf.Lerp(eyeOff.y, l.y, 1 - Mathf.Exp(-dt * (Mathf.Abs(dev.y) > .2f * u ? 8 : .3f))); }
            return bodyRoot.position + Tilt * (Quaternion.Euler(0, ay, 0) * new Vector3(eyeOff.x, 0, eyeOff.z) + new Vector3(0, y, 0));
        }
        // Which way the body faces for the eyes: with "the figure turns with the head" the real direction of the game's camera (the body turns along), held still while a trigger turns it to the hand; else the player's own turn
        float bodyYaw; float BodyYaw(float cy) { if (!ctl.HeadTurnsBody && !bodyOn) return ctl.viewYaw; if (!ctl.HandTurns) bodyYaw = cy; return bodyYaw; }
        // Games that move the player in FixedUpdate (UFPS and many controllers) move the camera only when a physics step ran: at 50 steps and 90 headset pictures it stands still
        // in some pictures and jumps twice as far in others, walking judders. Found by watching it; then the place is drawn between the last two steps, like Rigidbody interpolation.
        Vector3 paceA, paceB, paceLast; float paceFixed = -1, paceStepAt; float paceAgainst; int paceFor, paceFrames, paceStill, paceMoved; bool paced, saidPace; float paceLog;
        // Below the rate of the physics steps no picture stands still: some get one step, some two, and walking judders all the same. There the way fits the number of steps, not the time that went by.
        float slowAt; int slowN, slowMixed, slowFirst, slowSure; readonly float[] slowSum = new float[4]; bool SlowSteps(float way, int n)
        {
            float dt = Time.time - slowAt; slowAt = Time.time; if (n < 1 || n > 6 || dt <= 0 || way < .5f * worldScale * dt) { slowN = 0; return false; } if (slowN == 0) { slowFirst = n; slowMixed = 0; for (int i = 0; i < 4; i++) slowSum[i] = 0; }
            float a = way / n, b = way / dt; slowN++; if (n != slowFirst) slowMixed++; slowSum[0] += a; slowSum[1] += a * a; slowSum[2] += b; slowSum[3] += b * b; if (slowN < 30) return false;
            float ma = slowSum[0] / slowN, mb = slowSum[2] / slowN, ca = Mathf.Sqrt(Mathf.Max(0, slowSum[1] / slowN - ma * ma)) / ma, cb = Mathf.Sqrt(Mathf.Max(0, slowSum[3] / slowN - mb * mb)) / mb; bool yes = slowMixed >= 3 && slowN - slowMixed >= 3 && cb > .08f && ca < cb * .35f; slowN = 0; slowSure = yes ? slowSure + 1 : 0; return slowSure >= 2;
        }
        Vector3 Paced(Vector3 to, Vector3 p)
        {
            if (!Fixes.On(Fix.SmoothSteps) || Time.timeScale == 0 || ctl.mode == Controls.Mode.Menu) { paceFixed = -1; return to; } float u = worldScale; /* height too: on a slope it changes in the same physics steps */ bool step = Time.fixedTime != paceFixed, moved = (p - paceLast).sqrMagnitude > 1e-8f;
            if (paceFixed < 0 || (p - paceLast).magnitude > 1.5f * u) { paceFixed = Time.fixedTime; paceA = paceB = paceLast = p; paceStepAt = Time.fixedTime; return to; }
            int steps = step ? Mathf.Max(1, Mathf.RoundToInt((Time.fixedTime - paceFixed) / Mathf.Max(Time.fixedDeltaTime, .001f))) : 0; if (!paced && step && SlowSteps((p - paceLast).magnitude, steps)) paceFor = 21;
            paceFixed = Time.fixedTime; paceLast = p;
            if (step) { if (moved) { paceA = p - (p - paceB) / steps; /* only the last of several steps */ paceB = p; paceStepAt = Time.fixedTime; } }
            else if (moved) { paceAgainst++; paceFor = Mathf.Max(0, paceFor - 4); /* a nudge from a door or a stair is no proof against: counting all over again left The Story of Henry Bishop juddering for a minute */ } else if ((paceB - paceA).sqrMagnitude > 1e-6f && Time.fixedTime - paceStepAt < .1f) paceFor++;   // standing between steps while walking
            if (step && paceAgainst > 0) paceAgainst = Mathf.Max(0, paceAgainst - .3f); /* one stray picture is no reason to let the walk judder again */ if (paceAgainst > 2 && paced) { paced = false; Log("the camera moves in every picture again, no in-between places"); } if (paceAgainst > 2) { paceAgainst = 0; paceFor = 0; }
            if (!paced && paceFor > 20) { paced = true; if (!saidPace) { saidPace = true; Log("the player moves only in physics steps (" + Mathf.RoundToInt(1 / Time.fixedDeltaTime) + " per second): drawn between them"); } }
            paceFrames++; if (!moved) paceStill++; else paceMoved++; if (Cfg.B("Debug", false) && Time.unscaledTime > paceLog && (paceB - paceA).sqrMagnitude > 1e-6f) { paceLog = Time.unscaledTime + 2; Log("walking pictures: " + paceFrames + ", standing " + paceStill + ", physics steps per second " + Mathf.RoundToInt(1 / Time.fixedDeltaTime) + ", between steps " + paced); paceFrames = paceStill = paceMoved = 0; }
            if (!paced || (paceB - p).sqrMagnitude > 1e-8f) { Even(p, p); return to; } if ((paceB - paceA).magnitude > 1f * u) return to;
            float t = Mathf.Clamp01((Time.time - paceStepAt) / Mathf.Max(Time.fixedDeltaTime, .001f)); Vector3 o = p + (Vector3.Lerp(paceA, paceB, t) - paceB); Even(p, o); return to + (o - p);
        }
        // Debug: how much the view goes sideways to and fro while walking, the game's camera and what is shown (root mean square of the sideways speed, units per second)
        Vector3 wbA, wbB, wbDir; readonly float[] wb = new float[3]; float wbLog;
        void Wobble(Vector3 game, Vector3 shown)
        {
            if (!Cfg.B("Debug", false)) return; float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f); Vector3 vg = (game - wbA) / dt, vs = (shown - wbB) / dt; wbA = game; wbB = shown; vg.y = vs.y = 0; if (vg.magnitude > 30 || vs.magnitude > 30) return;
            wbDir = Vector3.Lerp(wbDir, vs, 1 - Mathf.Exp(-dt * 2)); if (wbDir.magnitude < .3f * worldScale) return; Vector3 side = Vector3.Cross(Vector3.up, wbDir.normalized); float sg = Vector3.Dot(vg, side), ss = Vector3.Dot(vs, side); wb[0]++; wb[1] += sg * sg; wb[2] += ss * ss;
            if (Time.unscaledTime < wbLog || wb[0] < 30) return; wbLog = Time.unscaledTime + 2; Log("sideways unrest of the walk: game " + Mathf.Sqrt(wb[1] / wb[0]).Txt("F2") + ", shown " + Mathf.Sqrt(wb[2] / wb[0]).Txt("F2") + " per second, speed " + wbDir.magnitude.Txt("F2")); wb[0] = wb[1] = wb[2] = 0;
        }
        // Debug: how even the steps of the picture are, before and after (spread of the step length / mean step length)
        Vector3 evIn, evOut; float[] ev = new float[6]; float evLog;
        void Even(Vector3 a, Vector3 b)
        {
            if (!Cfg.B("Debug", false)) return; float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f), x = (a - evIn).magnitude, y = (b - evOut).magnitude; evIn = a; evOut = b; if (x > 1) return; x /= dt; y /= dt; /* speeds: the length of a step depends on how long the picture took */ ev[0]++; ev[1] += x; ev[2] += x * x; ev[3] += y; ev[4] += y * y;
            if (Time.unscaledTime < evLog || ev[0] < 30) return; evLog = Time.unscaledTime + 2; float n = ev[0], mi = ev[1] / n, mo = ev[3] / n; if (mi > 1e-4f) Log("step evenness of the walk: game " + (Mathf.Sqrt(Mathf.Max(0, ev[2] / n - mi * mi)) / mi).Txt("F2") + ", shown " + (Mathf.Sqrt(Mathf.Max(0, ev[4] / n - mo * mo)) / Mathf.Max(mo, 1e-5f)).Txt("F2") + " (0 = even)"); for (int i = 0; i < 6; i++) ev[i] = 0;
        }
        // Head bobbing: the camera swings up and down and sideways with every step. A tracking filter that carries the walking speed along follows steady walking, stairs and slopes
        // without lagging behind; only the quick swing of the steps and small bumps of the ground stay out. Sideways only while the direction of walking is steady, else turns would shake the view.
        Vector3 bobAt, bobGo, bobDir, swayAt, swayGo; float swayK; bool calmOn; Vector3 Steady(Vector3 p)
        {
            if (!Cfg.B("NoHeadBob", true) || ctl.mode == Controls.Mode.Menu) { calmOn = false; return Vector3.zero; } float dt = Mathf.Clamp(Time.unscaledDeltaTime, .001f, .1f), u = worldScale;
            if (!calmOn || (p - bobAt).magnitude > .6f * u) { bobAt = swayAt = p; bobGo = swayGo = Vector3.zero; calmOn = true; return Vector3.zero; }
            float a = 1 - Mathf.Exp(-dt * 6), b = a * a / (2 - a); Vector3 guess = bobAt + bobGo * dt, miss = p - guess; bobAt = guess + miss * a; bobGo += miss * (b / dt);
            /* the swing of the steps (up and down twice, sideways once a second) is too slow for the quick filter: the place shown follows a slower one, the quick one gives speed and direction */ float a2 = 1 - Mathf.Exp(-dt * 1.5f), b2 = a2 * a2 / (2 - a2); Vector3 guess2 = swayAt + swayGo * dt, miss2 = p - guess2; swayAt = guess2 + miss2 * a2; swayGo += miss2 * (b2 / dt);
            Vector3 ds = swayAt - p; if (Mathf.Abs(ds.y) > .3f * u) { swayAt.y = bobAt.y = p.y; swayGo.y = bobGo.y = 0; ds.y = 0; } float y = Mathf.Clamp(ds.y, -.08f * u, .08f * u);
            Vector3 flat = new Vector3(bobGo.x, 0, bobGo.z); float speed = flat.magnitude; if (speed < .3f * u) { bobDir = Vector3.zero; swayK = 0; return new Vector3(0, y, 0); }
            // With keys the path of a figure turned by the aiming hand zigzags (the game smooths its keys, the body turns at once): what the player wants is steady, so that is the way, not the zigzag
            float want = ctl.wantDir; bool byWant = !float.IsNaN(want) && ctl.mode == Controls.Mode.Aim;
            Vector3 dir = byWant ? Quaternion.Euler(0, want, 0) * Vector3.forward : flat / speed; float turn = bobDir == Vector3.zero ? 90 : Vector3.Angle(bobDir, dir) / dt; bobDir = dir; Vector3 side = Vector3.Cross(Vector3.up, dir); float wide = byWant ? .12f * u : .06f * u;
            float steady = Mathf.Clamp01(1 - turn / 60) * Mathf.Clamp01((speed - .3f * u) / (.5f * u));
            swayK = swayK + Mathf.Clamp(steady - swayK, -dt * 3, dt * 3); /* fades in and out, never jumps */ return side * Mathf.Clamp(Vector3.Dot(ds, side), -wide, wide) * swayK + new Vector3(0, y, 0);
        }
        // Camera scripts that keep their bobbing as a strength (UFPS: BobAmplitude): set to nothing, the old value is kept for the way back.
        class Bobbed { public Component c; public FieldInfo f; public object old; } readonly List<Bobbed> bobbed = new List<Bobbed>();
        void Amplitude(Component x)
        {
            try
            {
                foreach (FieldInfo f in Ty.Of(x).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    string n = f.Name.ToLowerInvariant(); if (n.Contains("bob") && Cfg.B("Debug", false) && bobSeen.Add(Ty.Of(x).Name + "." + f.Name)) Log("bobbing field: " + Ty.Of(x).Name + "." + f.Name + " " + f.FieldType.Name); bool use = n.Contains("bob") && n.Contains("use") && f.FieldType == typeof(bool); /* Standard Assets: FirstPersonController.m_UseHeadBob */ if (!use && (!n.Contains("bob") || !n.Contains("amplitude"))) continue; object v = f.GetValue(x), zero = null;
                    if (use) zero = false; else if (v is Vector4) zero = new Vector4(0, 0, 0, 0); else if (v is Vector3) zero = Vector3.zero; else if (v is float) zero = 0f; if (zero == null) continue;
                    bool known = false; foreach (Bobbed k in bobbed) if (k.c == x && k.f == f) known = true; if (!known) { Bobbed z = new Bobbed(); z.c = x; z.f = f; z.old = v; bobbed.Add(z); } f.SetValue(x, zero); /* the game may set it again with a new state */ if (!saidBob) { saidBob = true; Log("head bobbing of the game off: " + Ty.Of(x).Name + "." + f.Name); }
                }
            }
            catch (Exception e) { if (Cfg.B("Debug", false)) Log("bobbing: " + e.Message); }
        }
        // Shake scripts on the camera (Shaker, CameraShake): they move the camera again each time it draws, so in the headset each eye trembles its own way and everything is seen twice.
        // With "calm camera shake" they are off, and back when the option is off.
        readonly List<Behaviour> shakers = new List<Behaviour>();
        void Shakers()
        {
            if (!calmShake) { foreach (Behaviour x in shakers) if (x != null) x.enabled = true; shakers.Clear(); return; }
            int m = MainShot(); if (m < 0 || world[m].cam == null) return; int up = 0;
            for (Transform t = world[m].cam.transform; t != null && up < 4; t = t.parent, up++) foreach (MonoBehaviour x in t.GetComponents<MonoBehaviour>())
            {
                if (x == null || !x.enabled || shakers.Contains(x)) continue; string n = Ty.Of(x).Name.ToLowerInvariant(); if (!n.Contains("shake") || n.Contains("controller") || n.Contains("follow") || n.Contains("orbit") || n.Contains("look") || n.Contains("player") || n.Contains("manager")) continue;
                x.enabled = false; shakers.Add(x); Log("camera shake of the game off: " + Ty.Of(x).Name + " on " + x.name);
            }
        }
        // The game's own bobbing scripts on the camera go off with the option and come back without it.
        readonly List<Behaviour> bobbers = new List<Behaviour>(); bool saidBob; readonly HashSet<string> bobSeen = new HashSet<string>();
        void Bobbers()
        {
            bool on = Cfg.B("NoHeadBob", true) && ctl.firstPerson; if (!on) { foreach (Behaviour x in bobbers) if (x != null) x.enabled = true; bobbers.Clear(); foreach (Bobbed z in bobbed) try { if (z.c != null) z.f.SetValue(z.c, z.old); } catch (Exception) { } bobbed.Clear(); return; }
            int m = MainShot(); if (m < 0) return; int up = 0;
            for (Transform t = world[m].cam.transform; t != null && up < 4; t = t.parent, up++) foreach (MonoBehaviour x in t.GetComponents<MonoBehaviour>())
            {
                if (x == null || !x.enabled || bobbers.Contains(x)) continue; if (Cfg.B("Debug", false) && bobSeen.Add(Ty.Of(x).Name)) Log("bobbing check: " + Ty.Of(x).Name + " on " + x.name); Amplitude(x); string n = Ty.Of(x).Name.ToLowerInvariant(); if (!n.Contains("bob") || n.Contains("bobber") && n.Contains("fish")) continue;
                x.enabled = false; bobbers.Add(x); if (!saidBob) { saidBob = true; Log("head bobbing of the game off: " + Ty.Of(x).Name); }
            }
        }
        // Not every game uses metres. In first person the eye height of the player tells the scale: a world built for 2.4 m tall people looks gigantic otherwise.
        // Only a height that stays the same for three seconds counts. Single values are worthless: at an edge, on a jump or on a table the ground is far below, and the world shrank more and more.
        // Puzzle boxes and other small things seen from a hand's breadth away (Boxes: Lost Fragments): in the headset they would stand right before the eyes, nearer than the hand and its pointer.
        // The world grows until the nearest thing that can be used is at arm's length. Only where nobody walks, with a free pointer and a handful of things to click.
        void Closer()
        {
            int m = MainShot(); if (ctl.firstPerson || bodyOn || m < 0 || world[m].cam.orthographic || !Cfg.B("WorldScaleAuto", true)) { close = closeWant = 1; return; }
            if (Time.unscaledTime > closeAt)
            {
                closeAt = Time.unscaledTime + .25f; if (ctl.mode == Controls.Mode.Menu && !Mouse.Locked && Mouse.Visible && Time.timeScale > 0)
                {
                    float near = 9; Vector3 e = world[m].real, f = world[m].rot * Vector3.forward; if (Sparse()) foreach (Collider c in live) if (c != null && c.enabled) { Bounds b = c.bounds; Vector3 to = b.center - e; float d = to.magnitude; if (d > .01f && Vector3.Dot(to, f) > d * .7f) near = Mathf.Min(near, Mathf.Max(d - b.extents.magnitude, d * .6f)); }
                    float want = near > 8 ? near == 9 && live.Count > 0 && close < 1 ? closeWant : 1 : Mathf.Clamp(near / .55f, .1f, 1); if (Mathf.Abs(want - closeWant) > .12f * closeWant || want == 1) { if (want != closeWant) Log("nearest thing to use " + near.Txt("F2") + " away, close-up scale " + want.Txt("F2")); closeWant = want; }
                }
            }
            close = Mathf.Abs(close - closeWant) < .004f ? closeWant : Mathf.Lerp(close, closeWant, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 4));
        }
        float tall; Vector3 walkAt; CharacterController who; readonly List<float> heights = new List<float>(); readonly List<bool> steps = new List<bool>(); void AutoScale()
        {
            if (!ctl.firstPerson || !Cfg.B("WorldScaleAuto", true)) { if (!bodyOn) autoScale = 1; return; } if (ctl.mode != Controls.Mode.Aim || main == null) return; Vector3 p = main.transform.position; float eye;
            if (who != null && !who.enabled && who == saidSeat) return; /* sitting or lying: no measure for the size of the world */ if (who != null && who.enabled && Near(who.bounds, p)) { if (!who.isGrounded) return; eye = p.y - who.bounds.min.y; } else { eye = Cast(p, -Up, 12, false); if (eye >= 12) return; } if (eye < .2f) return;
            Vector3 w = Untilt * (p - walkAt); w.y = 0; walkAt = p; heights.Add(eye); steps.Add(w.magnitude > .1f && w.magnitude < 5); if (heights.Count > 15) { heights.RemoveAt(0); steps.RemoveAt(0); } if (heights.Count < 15) return;
            List<float> l = new List<float>(heights); l.Sort(); float m = l[7]; if (l[12] - l[2] > .08f * m) return; int walked = 0; foreach (bool b in steps) if (b) walked++;
            if (m < 1.32f && walked < 8) return; /* lying or sitting: a small world only counts when the player walks around at this height */ if (tall > 0 && (Mathf.Abs(m - tall) < tall * .04f || (m < tall && m > tall * .45f))) return; /* crouching */
            if (tall > 0 && m > tall && walked < 8) return; tall = m; float want = m / 1.65f; want = want > .8f && want < 1.22f ? 1 : Mathf.Clamp(want, .4f, 3f);
            if (Mathf.Abs(want - autoScale) > .03f) { autoScale = want; Log("eyes are " + m.Txt("F2") + " units above the ground" + (who != null ? " (" + who.name + ")" : "") + ", world scale " + want.Txt("F2")); }
        }
        static bool Near(Bounds b, Vector3 p) { b.Expand(.5f); return Box.Contains(b, p); }
        readonly List<Camera> glass = new List<Camera>(); static bool Solid(Camera c) { return Full(c.rect) && Fresh(c); }
        static bool Fresh(Camera c) { return (c.clearFlags == CameraClearFlags.Skybox || c.clearFlags == CameraClearFlags.Color) && !(Fixes.On(Fix.HdrpLayers) && Hdrp.Keeps(c)); }   // starts with a picture of its own
        static bool Full(Rect r) { return r.x <= .001f && r.y <= .001f && r.width >= .999f && r.height >= .999f; }
        // Lens flares belong to a glass lens, not to eyes. As a flat layer (ProFlares and others) they would lie on the panel as a coloured veil.
        static readonly Dictionary<int, bool> flare = new Dictionary<int, bool>(); static bool Flares(Camera c)
        {
            bool f; int id = c.GetInstanceID(); if (flare.TryGetValue(id, out f)) return f; f = Fixes.On(Fix.HideFlares) && c.name.IndexOf("flare", StringComparison.OrdinalIgnoreCase) >= 0; foreach (MonoBehaviour b in c.GetComponents<MonoBehaviour>()) if (b != null && b.enabled && Ty.Of(b).Name.IndexOf("flare", StringComparison.OrdinalIgnoreCase) >= 0 && Fixes.On(Fix.HideFlares))
                /* "BloomAndLensFlares" is an image effect any camera may have, the one of the main menu too (DeadCore): the effect goes, the camera stays */ if (Ty.Of(b).GetMethod("OnRenderImage", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) == null) f = true; else if (!f) { b.enabled = false; Log("effect off on the flat camera " + c.name + ": " + Ty.Of(b).Name); }
            if (f) Log("layer of lens flares left out: " + c.name); return flare[id] = f;
        }
        // A camera of its own for menus may also see other layers (3D things in the menu). It carries a canvas, adds to the picture and neither sees the ordinary world nor holds a model.
        readonly List<Camera> canvasCams = new List<Camera>(), saidCams = new List<Camera>(); void FindCanvasCams(Canvas[] all)
        {
            canvasCams.Clear(); pictureUi.Clear(); hangs = false; if (pictureCam != null) foreach (Canvas v in all) if (v.isRootCanvas && v.enabled && v.renderMode == RenderMode.ScreenSpaceCamera && v.worldCamera != null && v.worldCamera != pictureCam && v.worldCamera.targetTexture == pictureCam.targetTexture && !pictureUi.Contains(v.worldCamera)) pictureUi.Add(v.worldCamera);
            foreach (Canvas v in all)
            {
                if (v.isRootCanvas && v.enabled && v.renderMode != RenderMode.ScreenSpaceOverlay && (v.worldCamera != uiCam || v.renderMode == RenderMode.WorldSpace)) hangs = true;
                Camera c = v.isRootCanvas && v.enabled && v.renderMode == RenderMode.ScreenSpaceCamera ? v.worldCamera : null; if (c == null || c == uiCam || canvasCams.Contains(c) || (c.cullingMask & 1) != 0 || (c.cullingMask & UiLayerMask) == 0 || (c.clearFlags != CameraClearFlags.Depth && c.clearFlags != CameraClearFlags.Nothing)) continue;
                bool model = false; foreach (Renderer r in c.GetComponentsInChildren<Renderer>()) if (r is SkinnedMeshRenderer || r is MeshRenderer) model = true; if (model) continue; canvasCams.Add(c);
                // bloom and colours on a menu camera turn the clear parts of the panel into a grey sheet
                if (!IsUi(c)) foreach (MonoBehaviour b in c.GetComponents<MonoBehaviour>()) if (b != null && b.enabled && Ty.Of(b).GetMethod("OnRenderImage", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null) { b.enabled = false; Log("effect off on the menu camera: " + Ty.Of(b).Name); }
                if (!saidCams.Contains(c) && !IsUi(c)) { saidCams.Add(c); Log("menu camera goes to the panel: " + c.name); }
            }
        }
        static bool IsUi(Camera c) { return c.orthographic || c.cullingMask == UiLayerMask; }
        // A second world camera that does not walk along with the player's camera (a sky drawn first, a 3D sky box in miniature): the head may move it only as much as the game
        // moves it along with the player. Moved fully, distant mountains would come close and go along with every movement of the head.
        class Along { public Vector3 main, self; public float dm, ds, k = 1; public bool told, known; } readonly Dictionary<int, Along> along = new Dictionary<int, Along>();
        float Follows(Shot s, Shot m)
        {
            if (s.cam == m.cam || !Fixes.On(Fix.SkyParallax)) return 1; int id = s.cam.GetInstanceID(); Along a; if (!along.TryGetValue(id, out a)) { a = new Along(); a.main = m.real; a.self = s.real; if ((s.real - m.real).magnitude > 2 * worldScale) a.k = 0; /* it stands somewhere else altogether: a sky box in miniature, infinitely far away until the player's steps tell more (Through the Woods: mountains in front of the trees while nobody walked) */ along[id] = a; return a.k; }
            float dm = (m.real - a.main).magnitude, ds = (s.real - a.self).magnitude; if (dm < 1e-4f) return a.k; a.main = m.real; a.self = s.real; if (dm > 3 * worldScale || ds > 3 * worldScale) return a.k;
            a.dm += dm; a.ds += ds; if (!a.known && a.dm > .3f * worldScale) { a.known = true; a.k = Mathf.Clamp01(a.ds / a.dm); if (a.k > .9f) a.k = 1; /* the first steps already tell: starting at 1 and nearing the truth slowly made the sky go along with the head for the first metres */ } if (a.dm > 2 * worldScale) { a.k = Mathf.Lerp(a.k, Mathf.Clamp01(a.ds / a.dm), .5f); a.dm *= .5f; a.ds *= .5f; if (Cfg.B("Debug", false)) Log("camera " + s.cam.name + " along " + a.k.Txt("F3")); if (!a.told && Mathf.Abs(a.k - 1) > .2f) { a.told = true; Log("camera " + s.cam.name + " moves along with the player's camera by " + a.k.Txt("F2") + ": the head moves it by as much"); } }
            return a.k;
        }
        Shot MakeShot(Camera c) { Transform t = c.transform; Shot s; s.cam = c; s.pos = s.real = t.position; s.rot = t.rotation; s.lp = t.localPosition; s.lr = t.localRotation; s.rect = c.rect; s.over = IsOverlay(c); s.fov = c.fieldOfView; s.rt = c.targetTexture; return s; }
        // Some games draw the world into a picture of screen size first (Katamari, deliberately coarse pixels) and a 2D camera then shows that picture: in the headset it would be a flat screen.
        // When no camera draws a fresh world picture onto the screen, the eyes take the one that draws the picture, and what shows it is switched off meanwhile.
        readonly List<Camera> inPicture = new List<Camera>(), pictureUi = new List<Camera>(); Camera pictureCam; readonly List<Behaviour> shownBy = new List<Behaviour>(); readonly List<Renderer> shownOn = new List<Renderer>(); int pictureAsked; static Type rawImage; static PropertyInfo rawTex; static bool rawSought;
        void PictureWorld(Camera[] all)
        {
            Camera best = null;
#if IL2CPP
            if (false)
#else
            if (Fixes.On(Fix.PictureWorld))
#endif
            {
                bool fresh = false; foreach (Shot s in world) if (!s.over && Full(s.rect) && (s.cam.clearFlags == CameraClearFlags.Skybox || s.cam.clearFlags == CameraClearFlags.SolidColor)) fresh = true;
                if (!fresh)
                {
                    float area = 0, aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
                    foreach (Camera c in all)
                    {
                        if (c == null || c == uiCam || c == waker || !c.enabled || c.orthographic || IsUi(c) || c.cullingMask == 0) continue; RenderTexture r = c.targetTexture; if (r == null || r == wakerTo) continue;
                        float a = r.width * r.height; bool small = r.width < Screen.width * .3f; if (r.width < 128 || Mathf.Abs((float)r.width / Mathf.Max(1, r.height) - aspect) > .15f || a <= area || !Full(c.rect) && c != pictureCam) continue;
                        if (c != pictureCam && (!Shows(r) || small && !Fills())) continue; best = c; area = a;
                    }
                }
            }
            if (best != pictureCam) { ShowAgain(); pictureCam = best; if (best != null) { Shows(best.targetTexture); foreach (Behaviour b in shownBy) b.enabled = false; foreach (Renderer r in shownOn) r.enabled = false; Log("the world is drawn into a picture first (" + best.name + ", " + best.targetTexture.width + "x" + best.targetTexture.height + "): the eyes take that camera, the flat picture is switched off (" + (shownBy.Count + shownOn.Count) + ")"); } }
            if (best != null) { world.Insert(0, MakeShot(best)); Hook(best); foreach (Camera u in ui) if (!glass.Contains(u)) glass.Add(u); }   // the menu cameras lay over that picture: their own ground must stay see-through
            // menus drawn into that same picture go to the panel, below what the screen shows on top of it
            inPicture.Clear(); if (best != null) { foreach (Camera u in all) if (u != null && u != best && u != uiCam && u != waker && u.enabled && u.cullingMask != 0 && u.targetTexture == best.targetTexture && !Twins.Has(u) && (IsUi(u) || pictureUi.Contains(u))) inPicture.Add(u); for (int i = inPicture.Count - 1; i >= 0; i--) { Camera u = inPicture[i]; ui.Insert(0, u); if (!glass.Contains(u)) glass.Add(u); if (!saidCams.Contains(u)) { saidCams.Add(u); Log("menu inside that picture, goes to the panel: " + u.name); } } }
        }
        // A picture much smaller than the window is the world only if it is stretched over all of it (A Short Hike: 384 x 216), else a map or a mirror.
        bool Fills()
        {
#if IL2CPP || UNITY43
            return false;
#else
            Vector3[] p = new Vector3[8];
            foreach (Behaviour b in shownBy)
            {
                RectTransform t = b.transform as RectTransform; if (t == null) continue; Canvas k = null; for (Transform u = t; u != null; u = u.parent) { Canvas x = u.GetComponent<Canvas>(); if (x != null) k = x; } if (k == null) continue;
                t.GetWorldCorners(p); for (int i = 0; i < 4; i++) p[i + 4] = p[i]; if (Wide(p, k.renderMode == RenderMode.ScreenSpaceOverlay ? null : k.worldCamera)) return true;
            }
            foreach (Renderer x in shownOn) { Vector3 a = x.bounds.min, z = x.bounds.max; for (int i = 0; i < 8; i++) p[i] = new Vector3((i & 1) == 0 ? a.x : z.x, (i & 2) == 0 ? a.y : z.y, (i & 4) == 0 ? a.z : z.z); foreach (Camera u in ui) if (u != null && (u.cullingMask & 1 << x.gameObject.layer) != 0 && Wide(p, u)) return true; }
            return false;
#endif
        }
        // do these corners reach over nearly the whole screen?
        static bool Wide(Vector3[] p, Camera c)
        {
            float x0 = 9, y0 = 9, x1 = -9, y1 = -9; foreach (Vector3 q in p) { Vector3 v = c == null ? new Vector3(q.x / Screen.width, q.y / Screen.height, 0) : c.WorldToViewportPoint(q); x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); y0 = Mathf.Min(y0, v.y); y1 = Mathf.Max(y1, v.y); }
            return Mathf.Min(x1, 1) - Mathf.Max(x0, 0) > .8f && Mathf.Min(y1, 1) - Mathf.Max(y0, 0) > .8f;
        }
        // who shows this picture: a RawImage of the UI or a material of a mesh. Without either it is no screen (a map, a mirror, a reflection).
        bool Shows(RenderTexture r)
        {
#if IL2CPP
            return false;
#else
            if (Time.frameCount - pictureAsked < 30 && pictureCam == null && shownBy.Count == 0 && shownOn.Count == 0) return false; pictureAsked = Time.frameCount; shownBy.Clear(); shownOn.Clear();
            if (!rawSought) { rawSought = true; rawImage = FindType("UnityEngine.UI.RawImage"); if (rawImage != null) rawTex = rawImage.GetProperty("texture"); }
            if (rawImage != null && rawTex != null) foreach (UnityEngine.Object o in FindObjectsOfType(rawImage)) { Behaviour b = o as Behaviour; if (b != null && b.enabled && b.gameObject.activeInHierarchy && rawTex.GetValue(o, null) as Texture == r) shownBy.Add(b); }
            foreach (Renderer x in FindObjectsOfType<Renderer>()) { if (!x.enabled || !x.gameObject.activeInHierarchy) continue; Material m = x.sharedMaterial; if (m != null && m.HasProperty("_MainTex") && m.mainTexture == r) shownOn.Add(x); /* without the property Unity complains in its log for every material */ }
            return shownBy.Count + shownOn.Count > 0;
#endif
        }
        void ShowAgain() { foreach (Behaviour b in shownBy) if (b != null) b.enabled = true; foreach (Renderer r in shownOn) if (r != null) r.enabled = true; shownBy.Clear(); shownOn.Clear(); }
        void Collect()
        {
            world.Clear(); ui.Clear(); glass.Clear(); Camera[] all = Bare.AllCameras; if (scriptDrawn.Count > 0) { List<Camera> more = new List<Camera>(all); foreach (Camera h in scriptDrawn.Keys) if (ScriptDrawn(h) && !more.Contains(h)) more.Add(h); all = more.ToArray(); } bool changed = false; int sig = all.Length;
            for (int i = 1; i < all.Length; i++) { Camera c = all[i]; int k = i; while (k > 0 && all[k - 1].depth > c.depth) { all[k] = all[k - 1]; k--; } all[k] = c; }   // stable, unlike Array.Sort: equal depths keep their order
            foreach (Camera c in all)
            {
                if (c == null || c == uiCam || (c.targetTexture != null && !ScriptDrawn(c)) || c.cullingMask == 0) continue; /* mask 0: letterbox/clear-only cameras */ bool isUi = IsUi(c) || canvasCams.Contains(c); if (isUi && Flares(c)) continue;
                if (isUi) { ui.Add(c); continue; }
                Shot s = MakeShot(c);
                // a menu camera with a background of its own between two 3D cameras: on the screen it lies behind the later one, on the panel it would be a wall in front of it
                if (!s.over && Fixes.On(Fix.SkipCovered)) foreach (Camera u in ui) if (!glass.Contains(u)) { glass.Add(u); if (Solid(u)) world.Clear(); }
                world.Add(s); if (!s.over) Hook(c); if (!s.over && ui.Count > 0 && Solid(c) && Fixes.On(Fix.SkipCovered)) ui.Clear(); /* drawn over on the screen as well */
            }
            PictureWorld(all);
            // a later camera that starts with a fresh, full picture hides everything before it
            if (Fixes.On(Fix.SkipCovered)) for (int n = world.Count - 1; n > 0; n--)
            {
                Shot s = world[n]; if (s.over || !Full(s.rect) || !Fresh(s.cam)) continue;
                for (int k = n - 1; k >= 0; k--) if (!world[k].over) { Helper(world[k].cam); world.RemoveAt(k); } break;
            }
            Insets();
            if (InPortal) { bodyOn = orbOn = false; lift = 0; close = closeWant = 1; }
            else { Closer(); Place(); }
            foreach (Shot s in world) sig = sig * 31 + s.cam.GetInstanceID(); if (sig != lastSig) { lastSig = sig; changed = true; }
            if (changed) { string key = ""; foreach (Shot s in world) key += s.cam.GetInstanceID() + ","; string names = ""; foreach (Camera c in all) if (c != null && c != uiCam && c.targetTexture == null && c.cullingMask != 0) names += " [" + (IsUi(c) ? "UI " : "World ") + c.name + " depth=" + c.depth + " mask=" + c.cullingMask.ToString("X") + " clear=" + c.clearFlags + (IsOverlay(c) ? " stacked" : "") + " path=" + Bare.ActualPath(c) + " fov=" + (int)c.fieldOfView + "]"; if (key != lastCams) { lastCams = key; Log("cameras:" + names); foreach (Shot s in world) { LogComponents(s.cam); LogTree(s.cam.transform); if (Cfg.S("Debug", "0") != "0" && !Solid(s.cam)) { string seen = ""; int cnt = 0; foreach (Renderer r in FindObjectsOfType<Renderer>()) if (r.enabled && (s.cam.cullingMask & 1 << r.gameObject.layer) != 0 && ++cnt < 25) seen += " " + r.name; Log("  sees " + cnt + ":" + seen); } }
                    // no world camera on: which are off, and by what (the component or its object), to tell a game's own switch from a stuck one
#if !IL2CPP && !UNITY4 && !UNITY43
                    if (world.Count == 0 && Cfg.B("Debug", false)) { string off = ""; foreach (Camera c in Resources.FindObjectsOfTypeAll<Camera>()) if (c != null && c != uiCam && c != waker && c.hideFlags == HideFlags.None && !IsUi(c) && !(c.enabled && c.gameObject.activeInHierarchy)) off += " [" + c.name + (c.enabled ? "" : " off") + (c.gameObject.activeInHierarchy ? "" : " object inactive") + "]"; if (off != "") Log("cameras switched off:" + off); }
#endif
                    } }
        }
        // A small picture in the picture: a map, a rear mirror, a monitor. It belongs to its place on the panel. Drawn over the eyes in full size it would bury the whole world.
        readonly List<Camera> insets = new List<Camera>(), saidInsets = new List<Camera>(); void Insets()
        {
            insets.Clear(); if (world.Count < 2 || !Fixes.On(Fix.Insets)) return; bool whole = false; foreach (Shot s in world) if (!s.over && Full(s.rect)) whole = true; if (!whole) return;
            for (int n = world.Count - 1; n >= 0; n--) { Shot s = world[n]; if (s.over || s.rect.width * s.rect.height > .4f || s.cam == Camera.main) continue; world.RemoveAt(n); if (s.rect.width <= 0 || s.rect.height <= 0) continue; insets.Insert(0, s.cam); if (!saidInsets.Contains(s.cam)) { saidInsets.Add(s.cam); Log("small picture in the picture, goes to the panel: " + s.cam.name + " " + s.rect.width.Txt("F2") + " x " + s.rect.height.Txt("F2")); } }
        }
#if IL2CPP
        static void Inset(Camera c, RenderTexture to) { c.targetTexture = to; try { Bare.Render(c); } finally { c.targetTexture = null; } }
#else
        // Older deferred rendering ignores the small area and fills the whole texture: first into a texture of its own, then to its place.
        Material copy; RenderTexture insetRT; int insetFrame; Camera insetOf; void Inset(Camera c, RenderTexture to)
        {
            Rect r = c.rect; int iw = Mathf.Max(16, Mathf.RoundToInt(r.width * to.width)), ih = Mathf.Max(16, Mathf.RoundToInt(r.height * to.height)); if (insetRT != null && (insetRT.width != iw || insetRT.height != ih)) { insetRT.Release(); Destroy(insetRT); insetRT = null; }
            if (insetRT == null) { insetRT = new RenderTexture(iw, ih, 24, RenderTextureFormat.ARGB32); insetRT.hideFlags = HideFlags.HideAndDontSave; insetOf = null; }
            // both grounds of the panel get the same picture
            if (insetOf != c || insetFrame != Time.frameCount) { insetOf = c; insetFrame = Time.frameCount; float asp = c.aspect; c.rect = new Rect(0, 0, 1, 1); c.targetTexture = insetRT; c.aspect = asp; try { Bare.Render(c); } finally { c.targetTexture = null; Bare.ResetAspect(c); c.rect = r; } }
            RenderTexture old = RenderTexture.active; RenderTexture.active = to; GL.PushMatrix(); GL.LoadPixelMatrix(0, to.width, 0, to.height); if (copy == null) { Shader cs = Shader.Find("Hidden/BlitCopy"); copy = cs == null ? Over() : new Material(cs); copy.hideFlags = HideFlags.HideAndDontSave; } Material m = copy; m.mainTexture = insetRT; m.SetPass(0); GL.Begin(GL.QUADS); GL.Color(Color.white); for (int i = 0; i < 4; i++) { float u = i == 1 || i == 2 ? 1 : 0, v = i > 1 ? 1 : 0; GL.TexCoord2(u, v); GL.Vertex3((r.x + u * r.width) * to.width, (r.y + v * r.height) * to.height, 0); } GL.End(); GL.PopMatrix(); RenderTexture.active = old;
        }
#endif
        int lastSig;
        // A camera nobody can see, drawing only a few chosen layers, works for something else: maps of the ground from above, for example, from which water takes its depth and colour. It keeps drawing in the game's own way.
        readonly List<Camera> helpers = new List<Camera>();
        void Helper(Camera c) { if (helpers.Contains(c)) return; int few = 0; for (int i = 0; i < 32; i++) if ((c.cullingMask & 1 << i) != 0) few++; if (few > 8) return; helpers.RemoveAll(delegate(Camera x) { return x == null; }); helpers.Add(c); Log("camera that works for another one, left alone: " + c.name); }
        // Such a camera prepares something for the main one, a mask of the characters for example, and its scripts throw that away once the main camera has used it. So it has to work again right before each eye, from where the eye is.
        // Whatever it draws into the eye itself is covered by the main camera, as on the screen.
        readonly Dictionary<Camera, int> aides = new Dictionary<Camera, int>(); bool ForEyes(Camera c) { int f; return aides.TryGetValue(c, out f) && Time.frameCount - f < 3; }   // then it need not run for the flat picture: nobody would take what it makes there
        void DrawHelpers(int i, RenderTexture to, Vector3 hp, Quaternion hr)
        {
            if (helpers.Count == 0 || !Fixes.On(Fix.HelperCameras)) return; int ms = MainShot(); if (ms < 0 || !Full(world[ms].rect)) return; Shot s = world[ms]; Quaternion a = Anchor(s);
            foreach (Camera c in helpers)
            {
                if (c == null || (!c.enabled && !paused.Contains(c)) || !c.gameObject.activeInHierarchy || c.targetTexture != null || c.depth > s.cam.depth || c.orthographic) continue; Transform t = c.transform; if ((t.position - s.real).sqrMagnitude > 1e-4f * worldScale * worldScale || Vector3.Angle(t.rotation * Vector3.forward, s.cam.transform.rotation * Vector3.forward) > .5f) continue;
                bool works = false; foreach (MonoBehaviour b in c.GetComponents<MonoBehaviour>()) if (b != null && b.enabled && Ty.Of(b).Name != "CamHook") works = true; if (!works) continue; if (!aides.ContainsKey(c)) Log("works again for each eye: " + c.name); aides[c] = Time.frameCount;
                Vector3 lp = t.localPosition; Quaternion lr = t.localRotation; Rect r = c.rect; float fov = c.fieldOfView; rendering = true;
                try { t.position = s.pos + a * hp; t.rotation = a * hr; c.rect = new Rect(0, 0, 1, 1); c.targetTexture = to; Lens(c, i); Project(c, Projection(i, c.nearClipPlane, c.farClipPlane)); Bare.Render(c); }
                finally { rendering = false; c.targetTexture = null; c.ResetProjectionMatrix(); Bare.ResetAspect(c); c.fieldOfView = fov; c.rect = r; t.localPosition = lp; t.localRotation = lr; }
            }
        }
        static void LogComponents(Camera c) { string n = ""; foreach (MonoBehaviour b in c.GetComponents<MonoBehaviour>()) if (b != null) n += " " + Ty.Of(b).Name + (b.enabled ? "" : "(off)"); Log("  " + c.name + ":" + n); }

        bool saidSquashed; static bool Squashed(Vector3 v) { return Mathf.Abs(v.x) < 1e-5f || Mathf.Abs(v.y) < 1e-5f || Mathf.Abs(v.z) < 1e-5f; }
        // A second HDR camera on top (weapon, hands) usually carries the exposure for the whole picture. On the screen both share one HDR picture;
        // an 8 bit eye texture in between would cut off everything bright before it gets there.
        RenderTexture between;
        RenderTexture Between()
        {
            int n = 0; bool onTop = false; if (hdrProp != null) foreach (Shot s in world) { if (s.over) continue; if (!(bool)hdrProp.GetValue(s.cam, null)) return Gone(); if (n++ > 0 && !Solid(s.cam)) onTop = true; }
            if (!onTop || !Fixes.On(Fix.SharedHdr) || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)) return Gone();
            if (between != null && (between.width != w || between.height != h || between.antiAliasing != eye[0].antiAliasing)) Gone();
            if (between == null) { between = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf); between.antiAliasing = eye[0].antiAliasing; between.hideFlags = HideFlags.HideAndDontSave; Log("several HDR cameras share one picture"); }
            if (!between.IsCreated()) between.Create(); return between;
        }
        public static bool Crossish(string n) { return n != null && IsCross(n); }
        public static bool Own(RenderTexture t) { Rig r = I; return r != null && (t == r.eye[0] || t == r.eye[1] || t == r.between || t == r.uiRT || t == r.uiWT || t == r.guiRT || t == r.mirRT); }
        RenderTexture Gone() { if (between != null) { between.Release(); Destroy(between); between = null; } return null; }
        void DrawTwins(int i, Vector3 hp, Quaternion hr) { int ms = MainShot(); if (ms < 0) return; Shot s = world[ms]; Quaternion a = Anchor(s); rendering = twinDraw = true; try { Twins.Draw(i, s.pos + a * hp, a * hr, Projection, s.cam.nearClipPlane, Near(s.cam.nearClipPlane, s.cam.farClipPlane)); } finally { rendering = twinDraw = false; } } bool twinDraw;
        Texture film; readonly List<Camera> filmCams = new List<Camera>(); void LookForFilm() { film = null; if (OnScreen) return; filmCams.Clear(); foreach (Shot s in world) if (s.cam != null) filmCams.Add(s.cam); try { film = Films.Now(ui, filmCams); } catch (Exception e) { if (!saidFilm) { saidFilm = true; Log("film: " + e.Message); } } } bool saidFilm;
        void DrawFilm(RenderTexture to)
        {
            // the whole picture stays visible, with black bars where its shape differs from the window
            float a = (float)film.width / Mathf.Max(1, film.height) / ((float)to.width / to.height), sx = a < 1 ? 1 / a : 1, sy = a > 1 ? a : 1; if (Mathf.Abs(a - 1) < .02f) sx = sy = 1; if (sx == 1 && sy == 1) Bare.Blit(film, to); else Bare.Blit(film, to, new Vector2(sx, sy), new Vector2((1 - sx) / 2, (1 - sy) / 2)); RenderTexture.active = null; if (sx == 1 && sy == 1 || !Lines()) return;
            RenderTexture old = RenderTexture.active; RenderTexture.active = to; GL.PushMatrix(); GL.LoadPixelMatrix(0, 1, 0, 1); lineMat.SetPass(0); GL.Begin(GL.QUADS); GL.Color(Color.black); float bx = (1 - 1 / sx) / 2, by = (1 - 1 / sy) / 2;
            for (int k = 0; k < 2; k++) { float x0 = bx > 0 ? (k == 0 ? 0 : 1 - bx) : 0, x1 = bx > 0 ? x0 + bx : 1, y0 = by > 0 ? (k == 0 ? 0 : 1 - by) : 0, y1 = by > 0 ? y0 + by : 1; Bare.Vertex(new Vector3(x0, y0, 0)); Bare.Vertex(new Vector3(x0, y1, 0)); Bare.Vertex(new Vector3(x1, y1, 0)); Bare.Vertex(new Vector3(x1, y0, 0)); }
            GL.End(); GL.PopMatrix(); RenderTexture.active = old;
        }
        readonly List<Camera> drawnBy = new List<Camera>();
        void RenderEye(int i)
        {
            RenderTexture old = RenderTexture.active;
            bool heldChildren = false, fovea = false;
            try
            {
                RenderTexture to = film != null ? eye[i] : Between();
                if (to == null) to = eye[i];
                try { RenderTexture.active = to; GL.Clear(true, true, Color.black); }
                finally { RenderTexture.active = old; }
                if (film != null) return;

                Quaternion unyaw = Quaternion.Euler(0, -centerYaw, 0);
                Vector3 hp = (InPortal ? portal.eyes[i].offset : unyaw * (HeadPos(i) - center)) * worldScale;
                Quaternion hr = InPortal ? Quaternion.identity : unyaw * HeadRot(i);
                try
                {
                    HideParked(true); HideArms(true); heldChildren = true; HoldChildren();
                    int dome = MainShot(); if (dome >= 0) Domes.On(world[dome].pos + Anchor(world[dome]) * hp - world[dome].real);
                    DrawTwins(i, hp, hr);
                    if (Entry.D3D12 == null && !InPortal && Cfg.B("Foveated", false) && Bare.CanMark)
                    {
                        Native.guvr_foveate(to.width, to.height);
                        Native.Submit(foveaEvent[i], lastSlot);
                        fovea = true;
                    }
                    DrawHelpers(i, to, hp, hr);
                    int msx = MainShot(); for (int n = 0; n < world.Count; n++)
                    {
                        Shot s = world[n]; if (s.over) continue; Transform t = s.cam.transform;
                        Quaternion anchor = Anchor(s); Vector3 ls = t.localScale; bool occ = Bare.Occlusion(s.cam); float near = s.cam.nearClipPlane;
                        // Below a parent of size zero nothing can be moved: both eyes would see the world from the same point. Such a camera leaves its parent while the eyes are drawn.
                        Transform up = t.parent; int place = 0; bool flatParent = up != null && Squashed(up.lossyScale); if (flatParent) { place = t.GetSiblingIndex(); if (!saidSquashed) { saidSquashed = true; Log("the camera hangs below something of size zero (" + up.name + "), freed while drawing"); } }
                        try
                        {
                            rendering = true;
                            if (flatParent) { t.SetParent(null, false); t.localScale = Vector3.one; }
                            /* uneven scale would shear the weapon as the head turns */ if ((Mathf.Abs(ls.x - ls.y) > 0.001f || Mathf.Abs(ls.x - ls.z) > 0.001f) && Fixes.On(Fix.EvenCameraScale)) t.localScale = new Vector3(ls.x, ls.x, ls.x);
                            t.position = s.pos + anchor * hp * (msx >= 0 ? Follows(s, world[msx]) : 1); t.rotation = anchor * hr; StackedOn(i, hp, hr); PlaceChildren(t); s.cam.rect = new Rect(0, 0, 1, 1);
                            s.cam.targetTexture = to; Lens(s.cam, i); s.cam.nearClipPlane = Near(near, s.cam.farClipPlane); Bare.Occlusion(s.cam, occ && Cfg.B("OcclusionCulling", false)); eyeProj = Projection(i, s.cam.nearClipPlane, s.cam.farClipPlane); eyeCam = s.cam; eyeNow = i; shotReal = s.real; shotRot = s.rot; Project(s.cam, eyeProj); OldGui.Pause(s.cam);
                            if (!InPortal && msx == 0 && world.Count == 1 && to == eye[i] && !taa && jx == 0 && jy == 0)
                                depthPass.Render(s.cam, to, eyePtr[i], i, f, eyeProj, worldScale);
#if !IL2CPP && !UNITY4
                            else if (Entry.Rates != null && !InPortal && msx == n && to == eye[i])
                                Entry.Rates.Render(s.cam, to, lastSlot, i);
#endif
                            else Bare.Render(s.cam);
                            if (trace && i == 1) Trace(s.cam);
                        }
                        finally
                        {
                            rendering = false;
                            try
                            {
                                FitsBack(); OldGui.Resume(); s.cam.targetTexture = s.rt; s.cam.ResetProjectionMatrix(); Bare.ResetAspect(s.cam); s.cam.fieldOfView = s.fov; s.cam.nearClipPlane = near; Bare.Occlusion(s.cam, occ); s.cam.rect = s.rect;
                            }
                            finally
                            {
                                try { try { ReleaseChildren(); } finally { StackedOff(); } }
                                finally
                                {
                                    if (t != null)
                                    {
                                        if (flatParent) { t.SetParent(up, false); t.SetSiblingIndex(place); }
                                        t.localScale = ls; t.localPosition = s.lp; t.localRotation = s.lr;
                                    }
                                }
                            }
                        }
                        if (n == aimShot) { aimEyePos = s.pos + anchor * hp; aimEyeRot = anchor * hr; }
                    }
                }
                finally
                {
                    try { if (fovea) Native.Submit(foveaEvent[2], lastSlot); }
                    finally { Domes.Off(); HideParked(false); HideArms(false); }
                }
                if (to != eye[i]) Bare.Blit(to, eye[i]);
            }
            finally
            {
                try { if (heldChildren) ReleaseScale(); }
                finally { RenderTexture.active = old; }
            }
            if (drawReticle) DrawReticle(i);
            if (drawLaser) DrawLaser(i);
            if (i == 1) trace = false;
        }

        // ---- first person aim: the untouched game camera is the aim ray, the reticle sits where it hits ----
        // When to show it: always, never, while aiming, walking or standing. Short pauses do not make it flicker.
        float showSince; bool showing; bool ReticleWanted()
        {
            string s = Cfg.S("ReticleShow", "always"); bool now = s == "never" ? false : s == "aim" ? ctl.Aiming : s == "walk" ? ctl.Walking : s == "stand" ? !ctl.Walking : true;
            if (now == showing) showSince = Time.unscaledTime; else if (Time.unscaledTime - showSince > (now ? .05f : .25f) || s == "never") { showing = now; showSince = Time.unscaledTime; } return showing;
        }
        // The distance glides instead of jumping over every gap, leaf and edge. Counted in 1/distance, because that is what the two eyes see.
        class Glide { float inv; bool on; public void Reset() { on = false; } public float Step(float d) { float want = 1 / Mathf.Max(d, .05f); if (!on) { on = true; inv = want; } else inv = Mathf.Lerp(inv, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 9)); return 1 / inv; } }
        readonly Glide aimDepth = new Glide(), handDepth = new Glide(); readonly float[] five = new float[5]; static readonly Vector3[] star = { Vector3.zero, new Vector3(.012f, 0, 0), new Vector3(-.012f, 0, 0), new Vector3(0, .012f, 0), new Vector3(0, -.012f, 0) };
        // the middle one of five rays close together: a twig or a hole between two boards does not count
        float Around(Vector3 o, Quaternion q, float best) { for (int i = 0; i < 5; i++) five[i] = Cast(o, (q * (Vector3.forward + star[i])).normalized, best); Array.Sort(five); return five[2]; }
        bool drawReticle, drawLaser;
        int aimShot = -1; Vector3 aimPoint, aimEyePos; Quaternion aimEyeRot; Material lineMat;
        void Aim()
        {
            aimShot = -1; if (InPortal || !ReticleWanted() || ctl.mode == Controls.Mode.Menu || ctl.mode == Controls.Mode.Pad && !ctl.firstPerson && ctl.handValid && !ctl.headAim || ctl.mode == Controls.Mode.Aim && bodyOn && !ctl.HandAims && !ctl.steady && ctl.TwoHandWeight == 0) { aimDepth.Reset(); return; }   /* third person: the hand aims only while the aim trigger is held, before that a reticle would follow the camera and not the hand. Through the eyes of the figure the camera follows the head calmly until a trigger is pulled: a reticle would only lag behind the view */
            aimShot = MainShot(); if (aimShot < 0) return; Shot s = world[aimShot];
            // AimLoop already corrects the gameplay camera for the blended hand target and pitch limit.
            Quaternion look = ctl.mode == Controls.Mode.Aim && (ctl.leadYaw != 0 || ctl.leadPitch != 0) ? Tilt * Quaternion.Euler(Controls.Pitch(s.rot) + ctl.leadPitch, Yaw(s.rot) + ctl.leadYaw, 0) : s.rot; Vector3 dir = look * Vector3.forward; if (Cfg.B("Debug", false) && Time.unscaledTime > nextCast) { nextCast = Time.unscaledTime + 3; string h = ""; foreach (RaycastHit x in Physics.RaycastAll(s.real, dir, 30, -5)) { Renderer rr = x.collider.GetComponentInChildren<Renderer>(); h += " | " + x.distance.Txt("F2") + " " + Ty.Of(x.collider).Name + " " + x.collider.name + " layer " + x.collider.gameObject.layer + (x.collider.isTrigger ? " trigger" : "") + (rr == null ? " no renderer" : rr.enabled ? "" : " hidden") + " root " + x.collider.transform.root.name; } Log("aim ray:" + h); } /* behind the figure nothing can be aimed at */ float skip = !ctl.firstPerson && Body.Figure ? Mathf.Max(0, Vector3.Dot(Body.HeadAt - s.real, dir)) : 0; aimPoint = s.real + dir * aimDepth.Step(skip + Around(s.real + dir * skip, look, Cfg.F("ReticleMaxDistance", 60f)));
        }
        bool Lines()
        {
            if (lineMat != null) return true; Shader sh = Shader.Find("Hidden/Internal-Colored");
#if UNITY4
            if (sh == null)
            {
                lineMat = new Material("Shader \"GUVR/Lines\" { SubShader { Pass { Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off ZTest Always Lighting Off Fog { Mode Off } BindChannels { Bind \"vertex\", vertex Bind \"color\", color } } } }");
                lineMat.hideFlags = HideFlags.HideAndDontSave; lineMat.shader.hideFlags = HideFlags.HideAndDontSave; return true;
            }
#endif
            if (sh == null) return false;
            lineMat = new Material(sh); lineMat.hideFlags = HideFlags.HideAndDontSave; lineMat.SetInt("_SrcBlend", 5); lineMat.SetInt("_DstBlend", 10); lineMat.SetInt("_Cull", 0); lineMat.SetInt("_ZWrite", 0); lineMat.SetInt("_ZTest", 8); return true;
        }
        // Pointer ray from the controller to the UI panel, drawn in tracking space
        const float DotSize = .007f;   // of its distance from the eyes: the dot looks the same size everywhere, in the world, on the panel and on our menu
        float DotOn(Vector3 p, Quaternion q, float a, float b, float round) { Vector2 uv; float far; PointAt(p, q, a, b, round, ctl.aimPos, ctl.aimRot, out uv, out far); return Mathf.Clamp((ctl.aimPos + ctl.aimRot * Vector3.forward * far - Head()).magnitude / Mathf.Max(b, .01f), .1f, 12) * DotSize; }
        public float MenuDot { get { return DotOn(ctl.menu.pos, ctl.menu.rot, ctl.menu.width, ctl.menu.height, 0); } } float PanelDot { get { Vector3 p; Quaternion q; float a, b; UiPlane(out p, out q, out a, out b); return DotOn(p, q, a, b, PanelRadius()); } }   // as a share of the height of the picture
        void DrawLaser(int i)
        {
            if (!Lines()) return; Vector3 p; Quaternion q; float a, b; UiPlane(out p, out q, out a, out b); bool mn = ctl.menu.pointing, inWorld = cursorInWorld && !mn; Vector2 uv; float far; if (mn) PointAt(ctl.menu.pos, ctl.menu.rot, ctl.menu.width, ctl.menu.height, 0, ctl.aimPos, ctl.aimRot, out uv, out far); else PointAt(p, q, a, b, PanelRadius(), ctl.aimPos, ctl.aimRot, out uv, out far); if (inWorld) far = Mathf.Min(cursorDist / worldScale, 90) /* farther away it would not be drawn, and nobody sees the difference */; Vector3 d = ctl.aimRot * Vector3.forward, e = ctl.aimPos + d * far, side = Vector3.Cross(d, HeadPos(i) - ctl.aimPos).normalized * .002f, a1 = ctl.aimPos + d * Mathf.Min(.15f, far), a2 = ctl.aimPos + d * Mathf.Min(.3f, far); Color full = new Color(.35f, .8f, 1, .6f), none = new Color(.35f, .8f, 1, 0); // 15 cm, then it fades out over the same length: the dot shows where it points
            RenderTexture old = RenderTexture.active;
            bool pushed = false, drawing = false;
            try
            {
                RenderTexture.active = eye[i];
                GL.PushMatrix(); pushed = true;
                GL.LoadProjectionMatrix(Projection(i, 0.02f, 100f)); GL.modelview = Matrix4x4.TRS(HeadPos(i), HeadRot(i), new Vector3(1, 1, -1)).inverse; lineMat.SetPass(0); GL.Begin(GL.QUADS); drawing = true;
                GL.Color(full); Bare.Vertex(ctl.aimPos - side); Bare.Vertex(ctl.aimPos + side); Bare.Vertex(a1 + side); Bare.Vertex(a1 - side); Bare.Vertex(a1 - side); Bare.Vertex(a1 + side); GL.Color(none); Bare.Vertex(a2 + side); Bare.Vertex(a2 - side); if (inWorld) { Vector3 keep = aimPoint, to = e - HeadPos(i), x = Vector3.Cross(Vector3.up, to).normalized, y = Vector3.Cross(to, x).normalized; float z = to.magnitude * DotSize; aimPoint = e; Ring(x * z, y * z, 0, 1.3f, new Color(0, 0, 0, .7f)); Ring(x * z, y * z, 0, .9f, new Color(.35f, .8f, 1, 1)); aimPoint = keep; }
            }
            finally
            {
                try { if (drawing) GL.End(); }
                finally
                {
                    try { if (pushed) GL.PopMatrix(); }
                    finally { RenderTexture.active = old; }
                }
            }
        }
        // Frames per second and how busy processor and graphics card are: drawn by the core as a layer above HUD, menus and loading screens (fps.h)
        readonly float[] load = { -1, -1 };
        void ShowLoad() { bool on = Cfg.B("ShowFps", false); if (on) Native.guvr_load(load); Native.guvr_fps(on ? Mathf.Min(Fps, 999) : -1, load[0], load[1]); }
        void DrawReticle(int i)
        {
            if (!Lines()) return;
            Vector3 d = aimPoint - aimEyePos; float size = d.magnitude * Cfg.F("ReticleSize", 0.005f); Quaternion face = Quaternion.LookRotation(d, aimEyeRot * Vector3.up); Vector3 x = face * Vector3.right * size, y = face * Vector3.up * size;
            RenderTexture old = RenderTexture.active;
            bool pushed = false, drawing = false;
            try
            {
                RenderTexture.active = eye[i];
                GL.PushMatrix(); pushed = true;
                GL.LoadProjectionMatrix(Projection(i, 0.05f, 1000f)); GL.modelview = Matrix4x4.TRS(aimEyePos, aimEyeRot, new Vector3(1, 1, -1)).inverse; lineMat.SetPass(0); GL.Begin(GL.QUADS); drawing = true;
                string shape = Cfg.S("ReticleShape", "dot"); Color dark = new Color(0, 0, 0, .55f), light = Tint(Cfg.S("ReticleColor", "white"));
                if (shape != "dot" && shape != "cross") { Ring(x, y, .72f, 1.08f, dark); Ring(x, y, .80f, 1f, light); } if (shape == "ring") { Ring(x, y, 0, .22f, dark); Ring(x, y, 0, .15f, light); } if (shape == "dot") { Ring(x, y, 0, .5f, dark); Ring(x, y, 0, .36f, light); }
                if (shape == "cross") for (int n = 0; n < 2; n++) for (int k = 0; k < 4; k++) { Vector3 a = k == 0 ? x : k == 1 ? -x : k == 2 ? y : -y, c = k < 2 ? y : x; float g = n == 0 ? .06f : 0, t = n == 0 ? .13f : .07f; GL.Color(n == 0 ? dark : light); Bare.Vertex(aimPoint + a * (.3f - g) - c * t); Bare.Vertex(aimPoint + a * (1 + g) - c * t); Bare.Vertex(aimPoint + a * (1 + g) + c * t); Bare.Vertex(aimPoint + a * (.3f - g) + c * t); }
            }
            finally
            {
                try { if (drawing) GL.End(); }
                finally
                {
                    try { if (pushed) GL.PopMatrix(); }
                    finally { RenderTexture.active = old; }
                }
            }
        }
        static Color Tint(string c)
        {
            switch (c) { case "green": return new Color(.3f, 1, .35f, .95f); case "red": return new Color(1, .25f, .2f, .95f); case "cyan": return new Color(.2f, .9f, 1, .95f); case "yellow": return new Color(1, .92f, .2f, .95f); case "magenta": return new Color(1, .3f, .95f, .95f); }
            return new Color(1, 1, 1, .92f);
        }
        void Ring(Vector3 x, Vector3 y, float a, float b, Color c)
        {
            GL.Color(c); const int N = 24;
            for (int k = 0; k < N; k++) { float p = k * Mathf.PI * 2 / N, q = (k + 1) * Mathf.PI * 2 / N; Vector3 u = x * Mathf.Cos(p) + y * Mathf.Sin(p), v = x * Mathf.Cos(q) + y * Mathf.Sin(q); Bare.Vertex(aimPoint + u * a); Bare.Vertex(aimPoint + u * b); Bare.Vertex(aimPoint + v * b); Bare.Vertex(aimPoint + v * a); }
        }

        // The game's flat crosshair floats in the wrong place, the world reticle replaces it. Found by object or class name.
        readonly List<CanvasRenderer> hidden = new List<CanvasRenderer>(); static readonly string[] CrossNames = { "crosshair", "reticle", "reticule", "aimdot", "centerdot" };
        static bool IsCross(string n) { n = n.ToLowerInvariant().Replace(" ", "").Replace("_", ""); foreach (string c in CrossNames) if (n.Contains(c)) return true; return false; }
        public static Type FindType(string n) { return Ty.Find(n); }
        readonly Dictionary<int, bool> crossNamed = new Dictionary<int, bool>();   // by instance: has it, or something close above it, a crosshair's name?
        // Switched off means off, in third person and between two aims as well. Only someone who plays with the real gamepad or mouse and has no reticle of ours keeps the game's one; menus may show a crosshair to choose.
        bool CrossOff { get { return !InPortal && Cfg.S("HideCrosshair", "1") != "0" && (aimShot >= 0 || ctl.mode != Controls.Mode.Menu && !ctl.desk); } }
        // Third person games in which the middle of the picture chooses what is used or hit, all the time and not only while a trigger is held: they show a small cursor there (Cornerstone). Through the eyes of the figure the hand then aims all the time as well,
        // else there would be nothing to point with. One that shows only now and then still counts for a while.
        int centerSeen, centerGone; public bool CenterAims { get { return centerSeen > 1 && Fixes.On(Fix.CenterCursor); } }
        void FindCenter()
        {
            if (!bodyOn) { centerSeen = centerGone = 0; return; }
#if !UNITY43
            if (ctl.mode != Controls.Mode.Aim || !Mouse.Locked || UiProbe.menu) return; bool hit = false; foreach (Canvas c in canvases)
            {
                if (c == null || !c.enabled || hit) continue; RectTransform whole = c.transform as RectTransform; if (whole == null) continue; whole.GetWorldCorners(four); float all = (four[1] - four[0]).magnitude; if (all <= 0) continue;
                foreach (CanvasRenderer r in c.GetComponentsInChildren<CanvasRenderer>())
                {
                    Vector2 at; RectTransform t = r.transform as RectTransform; if (t == null || !PadCursor.IsOne(t) && !IsCross(t.name) || Picture(r) == null || !UiProbe.Shown_(r) || !UiProbe.Place(r, out at) || Mathf.Abs(at.x - .5f) > .02f || Mathf.Abs(at.y - .5f) > .03f) continue;
                    t.GetWorldCorners(four); float tall = (four[1] - four[0]).magnitude; if (tall <= 0 || tall > all * .2f) continue; hit = true; if (centerSeen == 1) Fixes.May(Fix.CenterCursor, "the game aims with " + r.name + " in the middle of the picture, the hand aims all the time"); break;
                }
            }
            if (hit) { centerSeen = Math.Min(centerSeen + 1, 2); centerGone = 0; } else if (++centerGone > 30) centerSeen = 0;
#endif
        }
        UnityEngine.Object[] crossAll; int crossRuns, crossCanvases; float crossMs;
        IEnumerator FindCrosshair()
        {
            if (Cfg.S("HideCrosshair", "1") == "0") { foreach (CanvasRenderer r in hidden) if (r != null) r.SetAlpha(1f); hidden.Clear(); foreach (Behaviour x in drawnCross) if (x != null) x.enabled = true; drawnCross.Clear(); yield break; }
            DrawnCross(); yield return null; IEnumerator painted = CrossPaint.Scan(); while (painted.MoveNext()) yield return null;
            // the sleeping ones too: many games wake their crosshair only while aiming, and it must be gone from its first picture on
            if (crossNamed.Count > 200000) crossNamed.Clear();
            // the list itself cannot be fetched in steps: where that takes long, it is used several times, unless new menus came
            if (crossAll == null || crossMs < 3 || ++crossRuns >= 6 || crossCanvases != canvases.Count) { crossRuns = 0; crossCanvases = canvases.Count; double t0 = watch.Elapsed.TotalMilliseconds; crossAll = Resources.FindObjectsOfTypeAll(typeof(CanvasRenderer)); crossMs = (float)(watch.Elapsed.TotalMilliseconds - t0); yield return null; }
            List<CanvasRenderer> fresh = new List<CanvasRenderer>(); foreach (UnityEngine.Object o in crossAll)
            {
                yield return null;
                CanvasRenderer r = o as CanvasRenderer; if (r == null) continue; int id = r.GetInstanceID(); bool hit;
                if (!crossNamed.TryGetValue(id, out hit))
                {
                    int up = 0; for (Transform t = r.transform; t != null && up < 4 && !hit; t = t.parent, up++) { Canvas c = t.GetComponent<Canvas>(); if (c != null && c.isRootCanvas) break; hit = IsCross(t.name); if (!hit) foreach (MonoBehaviour b in t.GetComponents<MonoBehaviour>()) if (b != null && IsCross(Ty.Of(b).Name)) { hit = true; break; } }
                    crossNamed[id] = hit;
                }
                if (hit || ctl.firstPerson && r.gameObject.activeInHierarchy && Lasting(r)) fresh.Add(r);
            }
            foreach (CanvasRenderer r in hidden) if (r != null && !fresh.Contains(r)) r.SetAlpha(1f); hidden.Clear(); hidden.AddRange(fresh);
            if (steadySeen.Count > 400) steadySeen.Clear();
            if (hidden.Count > 0 && !crossLogged) { crossLogged = true; Log("flat crosshair hidden (" + hidden[0].name + ", " + hidden.Count + " parts)"); }
        }
        // A crosshair without a telling name: something small exactly in the middle of the picture that is there all the time while the player looks around.
        // Hints for things in reach ("open", a hand) sit in the same place but come and go. If its picture changes later, it is such a hint after all and shows.
        readonly Dictionary<int, int> steadySeen = new Dictionary<int, int>(); readonly Dictionary<int, object> dotPicture = new Dictionary<int, object>(); static Type image; static PropertyInfo spriteOf, alphaOf; static bool imageAsked; static readonly Vector3[] four = new Vector3[4];
        static object Picture(CanvasRenderer r) { if (!imageAsked) { imageAsked = true; image = FindType("UnityEngine.UI.Image"); if (image != null) { spriteOf = image.GetProperty("sprite"); alphaOf = image.GetProperty("color"); } } if (image == null || spriteOf == null) return null; Component c = r.GetComponent(image); Behaviour b = c as Behaviour; return b == null || !b.enabled ? null : spriteOf.GetValue(c, null) ?? "plain"; }
#if UNITY43
        bool Lasting(CanvasRenderer r) { return false; }   // no canvases there
#else
        bool Lasting(CanvasRenderer r)
        {
            RectTransform t = r.transform as RectTransform; int id = r.GetInstanceID(); if (t == null || ctl.mode != Controls.Mode.Aim || !Mouse.Locked || UiProbe.menu) return dotPicture.ContainsKey(id) && Same(r, id); if (dotPicture.ContainsKey(id)) return Same(r, id);
            Canvas c = r.GetComponentInParent<Canvas>(); Vector2 at; if (c == null || !c.enabled || !UiProbe.Place(r, out at) || Mathf.Abs(at.x - .5f) > .008f || Mathf.Abs(at.y - .5f) > .012f || !UiProbe.Shown_(r)) { steadySeen.Remove(id); return false; }
            Transform root = c.transform; for (Transform q = root.parent; q != null; q = q.parent) if (q.GetComponent<Canvas>() != null) root = q; RectTransform whole = root as RectTransform; if (whole == null) return false; whole.GetWorldCorners(four); float all = (four[1] - four[0]).magnitude; t.GetWorldCorners(four); float tall = (four[1] - four[0]).magnitude; if (all <= 0 || tall <= 0 || tall > all * .09f) return false;
            object p = Picture(r); if (p == null) return false; int n; steadySeen.TryGetValue(id, out n); steadySeen[id] = ++n; if (n < 5) return false; dotPicture[id] = p; Log("something small stays in the middle all the time, taken for the crosshair: " + r.name); return true;
        }
#endif
        bool Same(CanvasRenderer r, int id) { object p = Picture(r); return p == null || p.Equals(dotPicture[id]); }
        // Crosshairs drawn by a script with OnGUI on the player (UFPS vp_SimpleCrosshair and the like): that script goes off.
        readonly List<Behaviour> drawnCross = new List<Behaviour>(); bool saidDrawn;
        void DrawnCross()
        {
            int m = MainShot(); if (m < 0 || world[m].cam == null) return; Transform top = world[m].cam.transform; for (int up = 0; up < 4 && top.parent != null; up++) top = top.parent;
            foreach (MonoBehaviour x in top.GetComponentsInChildren<MonoBehaviour>())
            {
                if (x == null || !x.enabled || !IsCross(Ty.Of(x).Name) || x.GetComponent<CanvasRenderer>() != null) continue; MethodInfo g = null; try { g = Ty.Of(x).GetMethod("OnGUI", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance); } catch (Exception) { } if (g == null) continue;
                x.enabled = false; drawnCross.Add(x); if (!saidDrawn) { saidDrawn = true; Log("flat crosshair of the game off: " + Ty.Of(x).Name + " (drawn with OnGUI)"); }
            }
        }
        bool crossLogged; void HideUi() { Veil.Apply(); bool on = CrossOff; CrossPaint.Apply(!InPortal && Cfg.S("HideCrosshair", "1") != "0" && (on || !ctl.desk)); /* in menus as well: no crosshair is needed there, and giving it back brings it back for good in some games */ foreach (CanvasRenderer c in hidden) if (c != null) { bool dot = dotPicture.Count > 0 && dotPicture.ContainsKey(c.GetInstanceID()); c.SetAlpha((on || dot && ctl.mode == Controls.Mode.Aim) && (!dot || Same(c, c.GetInstanceID())) ? 0f : 1f); } }
        // Objects parented to the camera (weapon, arms, lamp) must stay where the game put them, otherwise they are glued to each eye: no depth, head locked.
        // With a tracked hand the weapon moves from the face into the hand.
        struct Kid { public Transform t, cam; public float size; public Vector3 pos, lp, ls; public Quaternion rot, lr; public bool isCam; }
        readonly List<Kid> kids = new List<Kid>(); static int Depth(Transform t) { int d = 0; while (t != null) { d++; t = t.parent; } return d; }
        // Flat games often put small arms right in front of the camera: on a screen that looks like normal arms further away, in VR they are a doll's. Held things are enlarged until they would be at arm's length.
        readonly Dictionary<string, float> nearKnown = new Dictionary<string, float>(); readonly Dictionary<string, bool> giants = new Dictionary<string, bool>(); string nearKey = ""; float nearAt;
        // The box around an arm mesh says little, its bones do: the ones furthest in front are the fingers.
        static bool Fingers(SkinnedMeshRenderer r, Vector3 eye, Quaternion back, out Vector3 at)
        {
            at = Vector3.zero; List<Vector3> l = new List<Vector3>(); foreach (Transform b in r.bones) if (b != null) l.Add(back * (b.position - eye)); if (l.Count == 0) return false;
            l.Sort(delegate(Vector3 a, Vector3 b) { return b.z.CompareTo(a.z); }); int n = Mathf.Max(1, l.Count / 4); for (int i = 0; i < n; i++) at += l[i]; at /= n; return true;
        }
        float NearModel(Shot s)
        {
            s.pos = s.real;
            if (!Cfg.B("HandScaleAuto", true)) return 1; Transform t = s.cam.transform; string key = worldScale.Txt("F1"); List<Transform> parts = new List<Transform>(); foreach (Shot o in world) { Transform u = o.cam.transform; for (int c = 0; c < u.childCount; c++) { Transform q = u.GetChild(c); if (q.gameObject.activeInHierarchy && q.GetComponent<Camera>() == null) parts.Add(q); } } foreach (Transform q in extra) if (q != null && q.gameObject.activeInHierarchy) parts.Add(q); foreach (Transform q in parts) key += "," + q.GetInstanceID();
            float known; if (key != nearKey) { nearKey = key; nearAt = Time.time + .7f; } if (nearKnown.TryGetValue(key, out known)) return known; if (Time.time < nearAt) return 1;
            float sum = 0, weight = 0, reach = 1; string names = ""; Quaternion back = Quaternion.Inverse(s.rot);
            /* second round: nothing within reach, but something further out hangs on the camera. Such a weapon is built many times too large, on a monitor nobody can tell */
            for (int round = 0; round < 2 && weight == 0 && (round == 0 || Fixes.On(Fix.GiantWeapons)); round++, reach = 4) foreach (Transform part in parts) foreach (Renderer r in part.GetComponentsInChildren<Renderer>()) { if (!r.enabled || (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) || !Drawn(r.gameObject.layer)) continue; Bounds b = r.bounds; Vector3 d = back * (b.center - s.pos); float big = b.extents.magnitude; SkinnedMeshRenderer k = r as SkinnedMeshRenderer; if (round == 1 && k == null && (s.cam.cullingMask & (1 << r.gameObject.layer)) != 0) continue; /* that far out only arms or what a camera for weapons draws, no rain and no sky */ if (k != null && !Fingers(k, s.pos, back, out d)) continue; if (k == null && (big > 1.2f * worldScale * reach || Mathf.Abs(d.x) + Mathf.Abs(d.y) < .01f * worldScale && big > d.z * 1.5f /* fills the whole view from its exact middle: a helper of the picture, not a thing in the hand */)) continue; if (big < .004f * worldScale || d.z < .02f || d.magnitude > 1.5f * worldScale * reach || Mathf.Min(b.size.x, Mathf.Min(b.size.y, b.size.z)) < .0005f /* screen quads */) continue; sum += d.magnitude * big; weight += big; if (names.Length < 400) names += " " + r.name + " [" + (r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name + " " + r.sharedMaterial.renderQueue : "-") + "] " + d.Txt("F2") + " size " + (2 * big).Txt("F2"); }
            float want = 1; if (weight > 0) { want = .45f * worldScale / (sum / weight); bool giant = sum / weight > 1.5f * worldScale && Fixes.May(Fix.GiantWeapons, "a weapon built far too large"); want = giant ? Mathf.Clamp(want, .15f, .5f) : want > .6f && want < 1.7f ? 1 : Mathf.Clamp(want, .5f, 3); if (giant) giants[key] = true; Log("held:" + names + " -> scale " + want.Txt("F2")); } LogHeld(parts); nearKnown[key] = want; return want;
        }
        // for the log: how the parts of the thing in the hand hang together
        int treeLogs; void LogHeld(List<Transform> parts) { if (!Cfg.B("Debug", false) || treeLogs++ > 3) return; foreach (Transform p in parts) { Log("part " + p.name + " scale " + p.lossyScale.Txt("F3")); foreach (Renderer r in p.GetComponentsInChildren<Renderer>()) { SkinnedMeshRenderer k = r as SkinnedMeshRenderer; string up = ""; Transform q = k != null && k.bones.Length > 0 && k.bones[0] != null ? k.bones[0] : r.transform; for (int i = 0; q != null && i < 12; i++, q = q.parent) up += " < " + q.name + " " + q.localScale.x.Txt("F2"); Log("  " + r.name + " " + (k != null ? "skinned, bones " + k.bones.Length : "solid") + " on " + r.enabled + r.gameObject.activeInHierarchy + " layer " + r.gameObject.layer + " size " + r.bounds.size.magnitude.Txt("F2") + up); } } }
        bool Drawn(int layer) { foreach (Shot s in world) if ((s.cam.cullingMask & (1 << layer)) != 0) return true; return false; }
        // Weapons that do not hang on the camera: drawn only by a camera for held things, or moved by a script so that they follow every nod of the camera.
        class Trail { public Vector3 at; public Quaternion rot; public float pitch; public int good; public float seen; }
        readonly List<Transform> extra = new List<Transform>(); readonly Dictionary<int, Trail> trails = new Dictionary<int, Trail>(); readonly List<int> saidHeld = new List<int>(); int heldParts;
        public string HeldNote() { return ctl.firstPerson && heldParts == 0 ? "Uni2VR currently sees no weapon and no arms. Draw a weapon in game and aim up and down briefly." : null; }
        // A thing the game holds up to be looked at (a letter, a photo) is drawn over the picture by an HDRP camera that keeps it, and the game lets go of the mouse to turn it: the game places it, not the hand.
        bool Shown(Transform t, int bit)
        {
            if (!Fixes.On(Fix.HdrpLayers)) return false; bool kept = false; foreach (Shot s in world) if ((s.cam.cullingMask & bit) != 0 && Hdrp.Keeps(s.cam)) kept = true; if (!kept) return false;
            return Mouse.FreedByGame && Fixes.May(Fix.HdrpLayers, t.name + " is shown, not held");
        }
        void FindHeld()
        {
            extra.Clear(); places.RemoveAll(delegate(Transform x) { return x == null; }); int m = MainShot(); heldParts = 0; if (m < 0 || !ctl.firstPerson) { trails.Clear(); loose.Clear(); watched.Clear(); mixed = 0; return; } Camera mc = world[m].cam; Vector3 eye = world[m].real; Quaternion back = Quaternion.Inverse(world[m].rot); Vector3 fw = world[m].rot * Vector3.forward; float pitch = Mathf.Asin(Mathf.Clamp(fw.y, -1, 1)) * Mathf.Rad2Deg, now = Time.unscaledTime;
            Renderer[] all = FindObjectsOfType<Renderer>(); FindLoose(all, m);
            foreach (Renderer r in all)
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.enabled) continue; Bounds b = r.bounds; Vector3 l = back * (b.center - eye); if (l.magnitude > 1.6f * worldScale || b.extents.magnitude > 1.6f * worldScale) continue; Transform t = r.transform; int bit = 1 << r.gameObject.layer; bool mine = false, top = false;
                foreach (Shot s in world) { if (t.IsChildOf(s.cam.transform)) mine = true; if (s.cam != mc && !s.over && !Solid(s.cam) && (s.cam.cullingMask & bit) != 0) top = true; } top &= (mc.cullingMask & bit) == 0; if (top && Shown(t, bit)) continue; if (top && !mine && InRoom(r)) continue; if ((top || mine) && Parked(r, eye, back, true)) continue; if (mine) { heldParts++; continue; }
                /* what is drawn with the weapon but sits behind the eyes (wings, a cape) is no weapon */ if (top ? l.z < -.05f * worldScale : !(Trails(t, l, back, pitch, now) || Known(t, l))) { if (top && !saidHeld.Contains(t.GetInstanceID())) { saidHeld.Add(t.GetInstanceID()); Log("behind the eyes, not held: " + t.name + " at " + l.Txt("F2")); } continue; }
                /* a skinned mesh moves with its bones, not with its own place in the tree */ SkinnedMeshRenderer sk = r as SkinnedMeshRenderer; if (sk != null && top) { Transform[] bo = sk.bones; Transform rb = bo.Length > 0 ? bo[0] : null; if (rb != null && !mc.transform.IsChildOf(rb)) t = rb; }
                /* arms and weapon move as one: up to the top of the figure they belong to. Limbs often carry colliders, the walking player does too */ for (int up = 0; up < (top ? 40 : 8) && t.parent != null && !mc.transform.IsChildOf(t.parent) && (top ? t.parent.GetComponent<CharacterController>() == null && AllTop(t.parent, mc) : t.parent.GetComponent<Collider>() == null) && AllNear(t.parent, eye); up++) t = t.parent;
                if (!top && Fixes.On(Fix.VehicleParts) && Aboard(t) && Fixes.May(Fix.VehicleParts, t.name + " is part of a vehicle, no weapon")) continue; heldParts++; if (top && !saidHeld.Contains(-t.GetInstanceID())) { saidHeld.Add(-t.GetInstanceID()); Log("held root " + t.name + " of " + r.name + ", above: " + (t.parent == null ? "-" : t.parent.name + ", " + blocker + ", " + mc.transform.IsChildOf(t.parent))); } if (extra.Contains(t) || extra.Exists(delegate(Transform x) { return t.IsChildOf(x); })) continue; extra.RemoveAll(delegate(Transform x) { return x.IsChildOf(t); }); extra.Add(t); if (!top && !places.Contains(t)) places.Add(t); int id = t.GetInstanceID(); if (!saidHeld.Contains(id)) { saidHeld.Add(id); Log("held thing beside the camera: " + t.name + " at " + l.Txt("F2") + " size " + b.size.Txt("F2") + (top ? " (drawn by a camera of its own)" : " (follows the camera)")); }
            }
        }
        // Things a game draws with a camera of their own are not always held: see Loose. The ones near the player are watched closely, so that a thing picked up or put down is noticed at once.
        readonly Loose loose = new Loose(); readonly List<Renderer> watched = new List<Renderer>(); int mixed; float watchAt;
        int LookLoose(Renderer r, int m) { Vector3 at = r.bounds.center, e = world[m].real; if (Tilted) { at = Untilt * at; e = Untilt * e; } return loose.Look(r.GetInstanceID(), at, e, Yaw(world[m].rot), Controls.Pitch(world[m].rot), worldScale, (mixed & (1 << r.gameObject.layer)) != 0); }
        void FindLoose(Renderer[] all, int m)
        {
            watched.Clear(); if (!Fixes.On(Fix.LooseThings)) return; Camera mc = world[m].cam; int own = 0; foreach (Shot s in world) if (s.cam != mc && !s.over && !Solid(s.cam)) own |= s.cam.cullingMask; own &= ~mc.cullingMask; if (own == 0) return;
            foreach (Renderer r in all)
            {
                int bit = 1 << r.gameObject.layer; if ((own & bit) == 0 || !r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue; bool mine = false; foreach (Shot s in world) if (r.transform.IsChildOf(s.cam.transform)) mine = true; if (mine) continue;
                float d = (r.bounds.center - world[m].real).magnitude; /* the same camera draws things far away in the room: what comes near is not held just because of its camera */ if (d > 5 * worldScale) mixed |= bit; LookLoose(r, m); if (d < 3 * worldScale) watched.Add(r);
            }
        }
        void WatchLoose()
        {
            if (watched.Count == 0 || Time.unscaledTime < watchAt) return; watchAt = Time.unscaledTime + .1f; int m = MainShot(); if (m < 0) return; bool news = false;
            foreach (Renderer r in watched) { if (r == null) continue; int id = r.GetInstanceID(), was = loose.State(id); if (LookLoose(r, m) != was) news = true; } if (news) foreach (Job j in jobs) if (j.name == "held") j.next = -1;
        }
        bool Standing(Renderer r)
        {
            if (!Fixes.On(Fix.LooseThings)) return false; int k = loose.State(r.GetInstanceID()); if (k == Loose.Stands) return true; if ((mixed & (1 << r.gameObject.layer)) == 0 || who != null && r.transform.IsChildOf(who.transform)) return false;
            if (k == Loose.Unknown) return true; int m = MainShot(); return m >= 0 && (r.bounds.center - world[m].real).magnitude > 1.2f * worldScale;   // further away than an arm reaches
        }
        bool InRoom(Renderer r)
        {
            if (!Standing(r)) return false; int id = r.GetInstanceID();
            if (!Fixes.May(Fix.LooseThings, r.name + " stands in the room, not held")) return false; parked.Remove(id); return true;
        }
        // Where a weapon was found once, the next one is a weapon as well: no need to aim up and down after every change.
        readonly List<Transform> places = new List<Transform>(); bool Known(Transform t, Vector3 l)
        {
            if (l.z < .05f || !Fixes.On(Fix.HeldAgain)) return false; foreach (Transform p in places) if (t != p && t.IsChildOf(p)) return true; return false;
        }
        // Things that belong to the weapon camera but never come into the flat picture (folded wings, lowered arms): the wide view of a headset would show them, so they are left out until the game moves them into its picture.
        class Park { public Renderer r; public float since; public bool off, was; } readonly Dictionary<int, Park> parked = new Dictionary<int, Park>(); readonly List<Park> hiddenNow = new List<Park>(); float parkAt, share;
        bool Parked(Renderer r, Vector3 eye, Quaternion back, bool scan)
        {
            int id = r.GetInstanceID(); Park p; parked.TryGetValue(id, out p); if (InFlat(r, eye, back)) { if (scan && !saidHeld.Contains(-id) && Cfg.B("Debug", false)) { saidHeld.Add(-id); Log("in the flat picture: " + r.name + " " + share.Txt("F2")); } if (p != null) { parked.Remove(id); if (p.off) Log("comes into the flat picture: " + r.name); } return false; }
            if (p == null) { if (parked.Count > 300) parked.Clear(); p = new Park(); p.r = r; p.since = Time.time; parked[id] = p; } if (!p.off && Time.time - p.since > 2.5f) { p.off = true; Log("not in the flat picture, left out: " + r.name + " " + share.Txt("F2")); } return p.off;
        }
        bool InFlat(Renderer r, Vector3 eye, Quaternion back)
        {
            float fov = 0; foreach (Shot s in world) if ((s.cam.cullingMask & (1 << r.gameObject.layer)) != 0) fov = Mathf.Max(fov, s.fov); if (fov == 0) return true; float y = Mathf.Tan(fov * .5f * Mathf.Deg2Rad) * .97f, x = y * Screen.width / Mathf.Max(1, Screen.height); SkinnedMeshRenderer k = r as SkinnedMeshRenderer;
            /* only a tip that peeps out behind the weapon does not count */ if (Shapes(r, eye, back)) { int n = 0; foreach (Vector3 d in shape) if (d.z > 0 && Mathf.Abs(d.x) < x * d.z && Mathf.Abs(d.y) < y * d.z) n++; share = n / (float)shape.Count; return share > .12f; }
            if (k != null) { Transform[] l = k.bones; if (l.Length == 0) return true; foreach (Transform b in l) { if (b == null) continue; Vector3 d = back * (b.position - eye); if (d.z > 0 && Mathf.Abs(d.x) < x * d.z && Mathf.Abs(d.y) < y * d.z) return true; } return false; }
            // a box that reaches past the edges without a corner inside still counts as seen
            Bounds o = r.bounds; Vector3 c = back * (o.center - eye), e = o.extents; float big = e.magnitude; return c.z + big > 0 && Mathf.Abs(c.x) - big < x * (c.z + big) && Mathf.Abs(c.y) - big < y * (c.z + big);
        }
        // a few hundred points of the real shape, seen from the eye. A skinned mesh often names all bones of the figure, so bones alone say little
        readonly List<Vector3> shape = new List<Vector3>(); bool Shapes(Renderer r, Vector3 eye, Quaternion back)
        {
            shape.Clear();
#if !IL2CPP
            try
            {
                SkinnedMeshRenderer k = r as SkinnedMeshRenderer; Vector3[] v; Matrix4x4 m; if (k != null) { if (k.sharedMesh == null) return false; if (baked == null) { baked = new Mesh(); baked.hideFlags = HideFlags.HideAndDontSave; } k.BakeMesh(baked); v = baked.vertices; m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one); }
                else { MeshFilter f = r.GetComponent<MeshFilter>(); Mesh s = f == null ? null : f.sharedMesh; if (s == null || !s.isReadable) return false; v = s.vertices; m = Bare.World(r); }
                if (v.Length == 0) return false; int step = Mathf.Max(1, v.Length / 400); for (int i = 0; i < v.Length; i += step) shape.Add(back * (m.MultiplyPoint3x4(v[i]) - eye)); return true;
            }
            catch (Exception) { return false; }
#else
            return false;
#endif
        }
#if !IL2CPP
        Mesh baked;
#endif
        void HideParked(bool hide)
        {
            if (!hide) { foreach (Park p in hiddenNow) if (p.r != null) p.r.enabled = true; hiddenNow.Clear(); return; } int m = MainShot(); if (m < 0 || parked.Count == 0 || !ctl.firstPerson) return; Quaternion back = Quaternion.Inverse(world[m].rot); List<Park> off = null;
            foreach (KeyValuePair<int, Park> a in parked) if (a.Value.off) { if (off == null) off = new List<Park>(); off.Add(a.Value); } if (off == null) return; bool look = Time.unscaledTime > parkAt; if (look) parkAt = Time.unscaledTime + .06f; foreach (Park p in off) if (p.r != null && p.r.enabled && (!look || Parked(p.r, world[m].real, back, false))) { Lively.Part(p.r); p.r.enabled = false; hiddenNow.Add(p); }
        }
        static bool Solid3(Renderer r) { return r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer); }   // not particles, they fly anywhere
        bool AllTop(Transform t, Camera mc) { foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) if (Solid3(r)) { if ((mc.cullingMask & (1 << r.gameObject.layer)) != 0) { blocker = r.name + " layer " + r.gameObject.layer; return false; } /* one rune must not bring the whole gate along */ if (Standing(r)) { blocker = r.name + " stands"; return false; } } return true; } static string blocker = "";
        bool AllNear(Transform t, Vector3 eye) { foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) if (Solid3(r) && (r.bounds.center - eye).magnitude > 2.5f * worldScale) { blocker = r.name + " far"; return false; } return true; }
        // A body turns with the player but does not nod with the camera. What keeps its place in front of the camera while that looks up and down is held.
        // At the wheel of a car, a ship or a plane the whole cockpit follows the view just as a weapon does. A thing that belongs to a body much larger than a person is no weapon: it stays where the vehicle has it.
        readonly Dictionary<int, bool> bodies = new Dictionary<int, bool>(); bool Aboard(Transform t)
        {
            for (Transform u = t; u != null; u = u.parent)
            {
                bool walker = main != null && main.transform.IsChildOf(u); if (walker && u.GetComponent<CharacterController>() != null) return false; Rigidbody b = u.GetComponent<Rigidbody>(); if (b == null) continue; /* a body shaped like a person, however much hangs on it */ if (walker && u.GetComponent<CapsuleCollider>() != null) return false; int id = b.GetInstanceID(); bool big; if (bodies.TryGetValue(id, out big)) { if (big || walker) return big; continue; }
                bool any = false; Vector3 lo = Vector3.zero, hi = Vector3.zero; foreach (MeshRenderer r in u.GetComponentsInChildren<MeshRenderer>()) { if (!r.enabled) continue; Bounds o = r.bounds; if (any) { Vector3 p = o.min, q = o.max; lo = new Vector3(Mathf.Min(lo.x, p.x), Mathf.Min(lo.y, p.y), Mathf.Min(lo.z, p.z)); hi = new Vector3(Mathf.Max(hi.x, q.x), Mathf.Max(hi.y, q.y), Mathf.Max(hi.z, q.z)); } else { lo = o.min; hi = o.max; any = true; } } float size = (hi - lo).magnitude; big = size > 3.6f * worldScale;
                bodies[id] = big; if (big) Log(t.name + " belongs to a vehicle, no weapon: " + u.name + ", " + size.Txt("F1") + " across"); /* the player's own body comes before whatever carries the player */ if (big || walker) return big;
            }
            return false;
        }
        bool Trails(Transform t, Vector3 l, Quaternion back, float pitch, float now)
        {
            int id = t.GetInstanceID(); Trail a; Quaternion q = back * t.rotation; if (!trails.TryGetValue(id, out a)) { if (trails.Count > 500) trails.Clear(); a = new Trail(); trails[id] = a; a.at = l; a.rot = q; a.pitch = pitch; return false; }
            float turned = Mathf.Abs(pitch - a.pitch); if (turned < 7) return a.good > 1; Vector3 f = q * Vector3.forward, g = a.rot * Vector3.forward, u = q * Vector3.up, w = a.rot * Vector3.up; float off = Mathf.Max(Vector3.Angle(f, g), Vector3.Angle(u, w));
            if (off < turned * .35f && (l - a.at).magnitude < .12f * worldScale && l.z > .05f) a.good++; else a.good = Mathf.Min(0, a.good - 1); a.at = l; a.rot = q; a.pitch = pitch; return a.good > 1;
        }
        void HoldChildren()
        {
            kids.Clear(); int m = MainShot(); Vector3 grip = Vector3.zero, hand = Vector3.zero; Quaternion turn = Quaternion.identity; float size = 1, near; bool held = m >= 0 && ctl.mode == Controls.Mode.Aim && ctl.firstPerson && !ctl.headAim && Cfg.B("WeaponInHand", true); if (held) { size = Cfg.F("HandScale", 1); hand = ToWorld(ctl.PlayAimPos); near = NearModel(world[m]); grip = world[m].real + world[m].rot * new Vector3(Cfg.F("HandX", .14f), Cfg.F("HandY", -.16f), Cfg.F("HandZ", .4f)) * worldScale / near; /* arms drawn far in front come closer, but do not shrink all the way: they would look like toys */ size *= Mathf.Max(near, giants.ContainsKey(nearKey) ? 0 : Cfg.F("HandShrink", .75f));
                // The model turns about its grip even when the game camera follows the head or lags behind.
                Vector3 f = world[m].rot * Vector3.forward, up = Up;
                Quaternion q = ToWorld(ctl.PlayAimRot);
                Vector3 h = q * Vector3.forward;
                bool followsHand = ctl.handValid && Fixes.On(Fix.WeaponTurnsWithHand);
                float weight = ctl.TwoHandWeight;
                bool level = Mathf.Abs(Vector3.Dot(f, up)) < .97f && Mathf.Abs(Vector3.Dot(h, up)) < .97f;
                if (followsHand && level)
                    turn = Quaternion.LookRotation(h, up) * Quaternion.Inverse(Quaternion.LookRotation(f, up));
                if (weight > 0)
                    turn = Quaternion.Slerp(turn, q * Quaternion.Inverse(world[m].rot), weight);
            }
            foreach (Shot s in world) { Transform t = s.cam.transform; for (int c = 0; c < t.childCount; c++) { Kid k; k.t = t.GetChild(c); k.cam = t; k.isCam = k.t.GetComponent<Camera>() != null; k.ls = k.t.localScale; k.pos = k.t.position; k.size = held && !k.isCam ? size : 1; k.rot = k.t.rotation; if (held && !k.isCam) { Rested(k.t, s.real, s.rot, ref k.pos, ref k.rot); k.pos = hand + turn * (k.pos - grip) * size; k.rot = turn * k.rot; if (size != 1) k.t.localScale = k.ls * size; } k.lp = k.t.localPosition; k.lr = k.t.localRotation; kids.Add(k); } }
            if (held) foreach (Transform t in extra) { if (t == null || !t.gameObject.activeInHierarchy) continue; Kid k; k.t = t; k.size = size; k.cam = world[m].cam.transform; k.isCam = false; k.ls = t.localScale; Vector3 tp = t.position; Quaternion tq = t.rotation; Rested(t, world[m].real, world[m].rot, ref tp, ref tq); k.pos = hand + turn * (tp - grip) * size; if (size != 1) t.localScale = k.ls * size; k.rot = turn * tq; k.lp = t.localPosition; k.lr = t.localRotation; kids.Add(k); }
            kids.Sort(delegate(Kid a, Kid b) { return Depth(a.t).CompareTo(Depth(b.t)); });
        }
        // The game moves its weapon about in front of the camera: drawn and put away, swinging while walking, raised for a map. In the hand that only jerks the weapon about.
        // So the hand holds the weapon at its place of rest: a new place counts once it has stayed for a while (aiming down the sights, another weapon), parts of it still move (reloading, a lighter).
        class Rest { public Vector3 p, ap, hp, wp, mp; public Quaternion r, ar, hr, wr, mr; public float since, at, wide; public bool known, sure, moved; public int frame, count; } readonly Dictionary<int, Rest> rests = new Dictionary<int, Rest>();
        static float TurnOf(Quaternion a, Quaternion b) { return Mathf.Max(Vector3.Angle(a * Vector3.forward, b * Vector3.forward), Vector3.Angle(a * Vector3.up, b * Vector3.up)); }
        static bool Away(Rest a, float u) { return (a.p - a.hp).magnitude > .1f * u || TurnOf(a.r, a.hr) > 10; }
        void Rested(Transform t, Vector3 cp, Quaternion cq, ref Vector3 pos, ref Quaternion rot)
        {
            if (!Fixes.On(Fix.WeaponRest)) return; int id = t.GetInstanceID(); Quaternion back = Quaternion.Inverse(cq); Vector3 lp = back * (pos - cp); Quaternion lq = back * rot; Rest a; float now = Time.unscaledTime, u = worldScale;
            if (!rests.TryGetValue(id, out a)) { if (rests.Count > 200) rests.Clear(); a = new Rest(); a.ap = lp; a.ar = lq; a.since = now; a.frame = -1; rests[id] = a; }
            if (a.frame != Time.frameCount)
            {
                a.frame = Time.frameCount;
                if ((lp - a.ap).magnitude > .015f * u || TurnOf(lq, a.ar) > 3) { a.ap = lp; a.ar = lq; a.since = now; }
                else
                {
                    bool far = a.sure && ((a.ap - a.p).magnitude > .25f * u || TurnOf(a.ar, a.r) > 40), stayed = now - a.since > (far ? 4f : 1.5f);
                    if (stayed || !a.known && now - a.since > .3f) { if (!a.known || (a.ap - a.p).magnitude > .05f * u || TurnOf(a.ar, a.r) > 8) a.at = now; a.p = a.ap; a.r = a.ar; a.known = true; if (stayed && !a.sure) { a.sure = true; a.hp = a.p; a.hr = a.r; } if (a.sure && now - a.at > 20) { if (Away(a, u)) a.moved = true; a.hp = a.p; a.hr = a.r; } }
                }
                // A weapon that sways all the time never stands still. It rests in the middle of its swaying: counts only while the hand holds it somewhere else than at its usual place.
                if (a.count == 0 || (lp - a.wp).magnitude > .08f * u || TurnOf(lq, a.wr) > 10) { a.wp = a.mp = lp; a.wr = a.mr = lq; a.wide = now; a.count = 1; }
                else
                {
                    a.count++; a.mp = a.mp + (lp - a.mp) * (1f / a.count); a.mr = Quaternion.Slerp(a.mr, lq, 1f / a.count);
                    if ((!a.sure || a.moved || Away(a, u)) && now - a.wide > (a.sure ? 3 : 1.5f) && (!a.known || !a.sure || (a.mp - a.p).magnitude > .05f * u || TurnOf(a.mr, a.r) > 8)) { a.p = a.mp; a.r = a.mr; a.at = now; a.moved = false; a.known = true; if (!a.sure) { a.sure = true; a.hp = a.p; a.hr = a.r; } }
                }
                // lowered for a long while (charging, a terminal) and raised again: back at its usual place it counts at once, swaying or not
                if (a.sure && Away(a, u) && (lp - a.hp).magnitude < .06f * u && TurnOf(lq, a.hr) < 8) { a.p = a.hp; a.r = a.hr; a.at = now; }
            }
            if (a.known) { pos = cp + cq * a.p; rot = cq * a.r; }
        }
        // Arms of the game hang on the weapon in their own pose (often both hands on it). With the weapon in the real hand they float about: each side can be left out, for the eyes only.
        readonly List<Renderer> arms = new List<Renderer>(), armsOff = new List<Renderer>(); readonly Dictionary<int, char> sides = new Dictionary<int, char>();
        static readonly string[] armWords = { "hand", "arm", "arms", "glove", "gloves", "finger", "fingers", "fist", "sleeve", "wrist", "forearm", "upperarm" };
        // by the words of the name: hand_left, L_Arm, lhand, arms_fp. Not armor, alarm, handle.
        static char ArmSide(string n)
        {
            List<string> w = new List<string>(); string cur = ""; foreach (char ch in n.ToLowerInvariant()) { if (ch >= 'a' && ch <= 'z') cur += ch; else { if (cur != "") w.Add(cur); cur = ""; } } if (cur != "") w.Add(cur);
            bool arm = false, l = false, r = false;
            foreach (string x in w)
            {
                if (x == "l" || x == "left") l = true; else if (x == "r" || x == "right") r = true;
                foreach (string a in armWords)
                {
                    if (x == a || x == a + "s") arm = true;
                    else if (x == "l" + a || x == "left" + a || x == a + "l" || x == a + "left") { arm = true; l = true; }
                    else if (x == "r" + a || x == "right" + a || x == a + "r" || x == a + "right") { arm = true; r = true; }
                }
            }
            return !arm ? '\0' : l && !r ? 'l' : r && !l ? 'r' : 'b';
        }
        // Arms that hang on the player's body beside the camera (Rememoried): only a branch in which nothing else is drawn. A whole figure keeps its arms.
        void OnBody(List<Transform> roots)
        {
            if (bodyRoot == null || main == null || !main.transform.IsChildOf(bodyRoot) || !Fixes.On(Fix.ArmsOnBody)) return; for (int c = 0; c < bodyRoot.childCount; c++)
            {
                Transform k = bodyRoot.GetChild(c); if (main.transform.IsChildOf(k) || roots.Contains(k)) continue; int n = 0; bool only = true; foreach (Renderer r in k.GetComponentsInChildren<Renderer>()) { if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue; n++; if (ArmSide(r.name) == '\0' && (r.transform.parent == null || ArmSide(r.transform.parent.name) == '\0')) only = false; } if (n > 0 && only && Fixes.May(Fix.ArmsOnBody, k.name + " of " + bodyRoot.name)) roots.Add(k);
            }
        }
        void ScanArms()
        {
            arms.Clear(); int m = MainShot(); if (m < 0 || !ctl.firstPerson) return; List<Transform> roots = new List<Transform>(); foreach (Shot s in world) if (s.cam != null) for (int c = 0; c < s.cam.transform.childCount; c++) { Transform k = s.cam.transform.GetChild(c); if (k.GetComponent<Camera>() == null) roots.Add(k); } roots.AddRange(extra); OnBody(roots);
            foreach (Transform t in roots) { if (t == null) continue; foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) { if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue; int id = r.GetInstanceID(); char c; if (!sides.TryGetValue(id, out c)) { if (sides.Count > 500) sides.Clear(); c = ArmSide(r.name); if (c == '\0' && r.transform.parent != null && r.transform != t) c = ArmSide(r.transform.parent.name); sides[id] = c; if (c != '\0') Log("arm of the game (" + (c == 'l' ? "left" : c == 'r' ? "right" : "both sides") + "): " + r.name); } if (c != '\0') arms.Add(r); } }
        }
        void HideArms(bool hide)
        {
            if (!hide) { foreach (Renderer r in armsOff) if (r != null) r.enabled = true; armsOff.Clear(); return; } if (ctl.mode != Controls.Mode.Aim || ctl.headAim || !Cfg.B("WeaponInHand", true)) return; bool l = Cfg.B("HideLeftArm", true), rr = Cfg.B("HideRightArm", true); if (!l && !rr) return;
            foreach (Renderer r in arms) { if (r == null || !r.enabled) continue; char c; sides.TryGetValue(r.GetInstanceID(), out c); if (c == 'l' && l || c == 'r' && rr || c == 'b' && l && rr) { Lively.Part(r); r.enabled = false; armsOff.Add(r); } }
        }
        void PlaceChildren(Transform cam) { foreach (Kid k in kids) if (k.t != cam && !world.Exists(delegate(Shot s) { return s.over && s.cam.transform == k.t; })) { k.t.position = k.pos; k.t.rotation = k.rot; } }
        void ReleaseChildren() { foreach (Kid k in kids) if (k.t != null) { k.t.localPosition = k.lp; k.t.localRotation = k.lr; } }
        // Unity works out the shape of arms and hands (skinned meshes) once per frame, right after the canvases, and draws it later without looking at the scale again. Armour on a hand would shrink, the hand inside would not.
        // So what will be scaled for the hand already has its new size at that moment, and gets its own back before anything measures it.
        struct Pre { public Transform t; public Vector3 ls; } readonly List<Pre> pre = new List<Pre>(); readonly Dictionary<int, bool> skinned = new Dictionary<int, bool>();
        void SkinScale()
        {
            SkinBack(); foreach (Kid k in kids) { if (k.t == null || k.isCam || k.size == 1 || k.size == 0) continue; int id = k.t.GetInstanceID(); bool has; if (!skinned.TryGetValue(id, out has) || Time.frameCount % 90 == 0) { if (skinned.Count > 300) skinned.Clear(); skinned[id] = has = k.t.GetComponentInChildren<SkinnedMeshRenderer>() != null; } if (!has) continue; Pre p; p.t = k.t; p.ls = k.t.localScale; pre.Add(p); k.t.localScale = p.ls * k.size; }
        }
        void SkinBack() { foreach (Pre p in pre) if (p.t != null) p.t.localScale = p.ls; pre.Clear(); }
        void ReleaseScale() { foreach (Kid k in kids) if (k.t != null && k.t.localScale != k.ls) k.t.localScale = k.ls; }
        static void LogTree(Transform t)
        {
            string up = ""; for (Transform q = t; q != null; q = q.parent) up += " < " + q.name + " " + q.localScale.Txt("F2"); Log("  parents:" + up);
            for (int c = 0; c < t.childCount; c++) { Transform q = t.GetChild(c); Log("  child " + q.name + (q.gameObject.activeSelf ? "" : " (inactive)") + " pos=" + q.localPosition.Txt("F3") + " rot=" + q.localEulerAngles.Txt("F1") + " scale=" + q.localScale.Txt("F2") + " children=" + q.childCount); }
        }
        Matrix4x4 Projection(int i, float n, float fa)
        {
            if (InPortal) return portal.eyes[i].Projection(n, fa);
            int o = 14 + i * 4; float l = f[o], r = f[o + 1], t = f[o + 2], b = f[o + 3]; Matrix4x4 m = Matrix4x4.zero;
            m[0, 0] = 2 / (r - l); m[0, 2] = (r + l) / (r - l) + jx * 2 / w; m[1, 1] = 2 / (t - b); m[1, 2] = (t + b) / (t - b) + jy * 2 / h; m[2, 2] = -(fa + n) / (fa - n); m[2, 3] = -2 * fa * n / (fa - n); m[3, 2] = -1; return m;
        }

        // ---- UI: overlay canvases belong to no camera, so they get one of ours ----
        // "Show HUD" off. While our own menu is open the answer from before counts, so the switch in it shows at once what it does.
        readonly HudGate gate = new HudGate(); bool gateMenu, gateTold; string gateSays = ""; bool HudOff(bool w3, Vector3 at)
        {
            bool off = !Cfg.B("HudVisible", true); if (!ctl.menu.open)
            {
                Vector3 p = Body.On && Body.Figure ? Body.At : at; HudGate.In g = new HudGate.In(); g.world = w3; g.frozen = Time.timeScale == 0; g.menu = ctl.mode == Controls.Mode.Menu; g.buttons = UiProbe.flat + UiProbe.world.Count; g.chosen = UiProbe.Chosen;
                g.stick = ctl.WalkStick; g.x = p.x; g.y = p.y; g.z = p.z; g.unit = worldScale; g.opener = ctl.Opener || Native.guvr_hotkey(0x1B) != 0; g.painted = Native.guvr_panel_count(); g.scene = w3 ? main.GetInstanceID() : 0; gateSays = "controls " + ctl.mode + ", " + g.buttons + " buttons" + (g.chosen ? ", one selected" : "") + ", " + g.painted + " cells painted"; gate.Step(g, Time.unscaledDeltaTime, Time.unscaledTime);
            }
            if (off && (!gateTold || gate.Show != gateMenu)) { gateTold = true; gateMenu = gate.Show; Log("HUD off: panel " + (gate.Show ? "shown, " + gate.Why : "hidden") + " (" + gateSays + ")"); } if (!off) gateTold = false;
            return off && film == null && !gate.Show;
        }
        void ScanCanvases()
        {
            if (uiCam == null)
            {
                GameObject go = new GameObject("GUVR UI"); DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideAndDontSave; 
                uiCam = go.AddComponent<Camera>(); uiCam.enabled = false; uiCam.renderingPath = RenderingPath.Forward; uiCam.orthographic = true; uiCam.clearFlags = CameraClearFlags.Depth; uiCam.nearClipPlane = 0.1f; uiCam.farClipPlane = 2 * Pixels.Plane; uiCam.depth = 100; uiCam.backgroundColor = new Color(0, 0, 0, 0); /* URP clears with this color, and HDR there has no alpha */ if (hdrProp != null) Allow(hdrProp, uiCam, false); if (allowMsaa != null) Allow(allowMsaa, uiCam, false);
            }
            canvases.RemoveAll(delegate(Canvas c) { return c == null; });
            if (!askedScreen) {
                askedScreen = true;
                string source = Cfg.S("UiFrom", "auto");
                OnScreen = source == "screen" || source == "auto" && Quality.Homemade;
                if (OnScreen && Entry.D3D12 != null) {
                    try { screen12 = new Screen12(); }
                    catch (Exception e) { StopScreen12(e); }
                }
                if (OnScreen) Log("menus are taken from the game window");
            }
            Canvas[] every = FindObjectsOfType<Canvas>();
            if (Cfg.B("Debug", false) && Time.unscaledTime > nextTree) { nextTree = Time.unscaledTime + 10; foreach (Canvas v in every) { string path = v.name; for (Transform u = v.transform.parent; u != null; u = u.parent) path = u.name + "/" + path; Log("canvas " + path + " root " + v.isRootCanvas + " on " + v.enabled + " " + v.renderMode + " cam " + (v.worldCamera == null ? "-" : v.worldCamera.name + (v.worldCamera.targetTexture != null ? " (picture)" : "")) + (v.worldCamera == null ? "" : " [on " + v.worldCamera.enabled + " mask " + v.worldCamera.cullingMask.ToString("X") + " depth " + v.worldCamera.depth + " " + v.worldCamera.clearFlags + " ortho " + v.worldCamera.orthographic + (v.worldCamera.targetTexture != null ? " to " + v.worldCamera.targetTexture.name + " " + v.worldCamera.targetTexture.width + " same " + (pictureCam != null && pictureCam.targetTexture == v.worldCamera.targetTexture) : "") + "]") + " layer " + v.gameObject.layer + " plane " + v.planeDistance + " order " + v.sortingOrder + " at " + v.transform.position.Txt("F2") + " scale " + v.transform.lossyScale.x.Txt("F4") + " shows " + v.GetComponentsInChildren<CanvasRenderer>().Length); } }
            FindCanvasCams(every); Pinned.Scan(every, uiCam, canvasCams); foreach (Canvas c in every)
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (OnScreen) { if (!canvases.Contains(c)) canvases.Add(c); continue; }
                c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = uiCam; c.planeDistance = Pixels.Plane;
                if (!canvases.Contains(c)) { canvases.Add(c); Log("captured overlay canvas " + c.name); }
            }
            // Our camera sees only the layers of the menus it draws. Seeing everything, a sky dome or a cloud layer of the game big enough to reach down there would stick to the HUD.
            int mask = 1 << 5; foreach (Canvas c in every) if (c != null && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceCamera && c.worldCamera == uiCam) mask |= 1 << c.gameObject.layer; if (uiCam.cullingMask != mask) uiCam.cullingMask = mask;
        }
        static readonly PropertyInfo hdrProp = typeof(Camera).GetProperty("allowHDR") ?? typeof(Camera).GetProperty("hdr");
        void RestoreCanvases()
        {
            Pixels.Release();
            if (screen12 != null) { screen12.Release(); screen12 = null; OnScreen = askedScreen = false; }
            else if (OnScreen && Entry.D3D12 == null) Native.guvr_screen(IntPtr.Zero, IntPtr.Zero);
            foreach (Canvas c in canvases) if (c != null && c.worldCamera == uiCam) { c.worldCamera = null; c.renderMode = RenderMode.ScreenSpaceOverlay; }
            canvases.Clear();
        }
        Screen12 screen12;
        Exception groundError12;
        void StopScreen12(Exception e)
        {
            OnScreen = false;
            groundError12 = null;
            if (screen12 != null) {
                screen12.Release();
                screen12 = null;
                Bare.ResetAspect(uiCam);
                Pixels.Home(uiCam, canvases);
            }
            Log("D3D12 window capture unavailable, using camera UI: " + e.GetBaseException().Message);
        }
        void CaptureScreen12()
        {
            try {
                if (groundError12 != null) throw groundError12;
                screen12.Capture();
            } catch (Exception e) {
                StopScreen12(e);
                ScanCanvases();
            }
        }
        float nextTree; bool whitePhase; int groundFrame; RenderTexture[] grounds; bool askedScreen; public bool OnScreen; public Camera Overlay { get { return uiCam; } }
        // Canvases that stay on the window measure in its pixels. Our camera stands so that it sees the same numbers, for everything that asks where a button is.
        bool FromScreen()
        {
            if (!OnScreen) return false;
            Panel(ref uiRT, ref uiPtr); Panel(ref uiWT, ref uiWPtr);
            float sw = uiRT.width, sh = uiRT.height; uiCam.transform.position = new Vector3(sw / 2, sh / 2, -100); uiCam.orthographicSize = sh / 2; uiCam.aspect = sw / sh; uiCam.farClipPlane = 2000;
            if (Entry.D3D12 != null) {
                try { screen12.Draw(uiRT, uiWT); }
                catch (Exception e) { StopScreen12(e); ScanCanvases(); Pixels.Away(uiCam, canvases); return false; }
            } else if (Native.guvr_screen(uiPtr, uiWPtr) == 0) { OnScreen = false; Log("no way to the window"); return false; }
            if (ctl.cursorOn && !cursorInWorld) { DrawCursor(uiRT); DrawCursor(uiWT); }
            return true;
        }
        // The ground has to be drawn by Unity itself: with linear colours it collects the window's picture in a texture of its own first, which nobody clears when no camera draws there.
        void Ground()
        {
            if (Entry.D3D12 != null) {
                if (screen12 != null && late && !rendering && groundError12 == null) {
                    try { screen12.Ground(); }
                    catch (Exception e) { groundError12 = e; } // Change canvas ownership only at end of frame.
                }
                return;
            }
            if (!OnScreen || uiPtr == IntPtr.Zero || groundFrame == Time.frameCount) return; groundFrame = Time.frameCount; whitePhase = !whitePhase; if (grounds == null) { grounds = new RenderTexture[2]; for (int i = 0; i < 2; i++) { RenderTexture t = grounds[i] = new RenderTexture(16, 16, 0, RenderTextureFormat.ARGB32); t.hideFlags = HideFlags.HideAndDontSave; t.Create(); } Native.guvr_grounds(grounds[0].GetNativeTexturePtr(), grounds[1].GetNativeTexturePtr()); } Native.Submit(renderEvent, 66);
            Bare.Blit(grounds[whitePhase ? 1 : 0], (RenderTexture)null); Native.Submit(renderEvent, whitePhase ? 65 : 64);
        }
        void RenderUi()
        {
            if (FromScreen()) return;
            // once on black and once on white ground: the core gets the real transparency from the difference
            Panel(ref uiRT, ref uiPtr); Panel(ref uiWT, ref uiWPtr); guiApart = guiUsed && guiRT != null && Native.guvr_gui(guiRT.GetNativeTexturePtr()) != 0; Urp.Watch(Time.unscaledDeltaTime); Urp.ExtrasOff(); try { DrawUi(uiRT, new Color(0, 0, 0, 0)); DrawUi(uiWT, new Color(1, 1, 1, 0)); } finally { Urp.ExtrasOn(); } if (guiApart && ctl.cursorOn && !cursorInWorld) DrawCursor(guiRT); /* it lies on top of all, so the pointer goes on top of it */ guiUsed = false;
        }
        static void Panel(ref RenderTexture t, ref IntPtr p)
        {
            int sw = Mathf.Max(64, Screen.width), sh = Mathf.Max(64, Screen.height); if (t != null && t.width == sw && t.height == sh) return; if (t != null) { RenderTexture.active = null; t.Release(); Destroy(t); }
            t = new RenderTexture(sw, sh, 24, RenderTextureFormat.ARGB32); t.hideFlags = HideFlags.HideAndDontSave; t.Create(); p = t.GetNativeTexturePtr();
        }
#if UNITY4
        const bool OnlyEnabled = true;   // Unity 4.6 leaves out the canvases of a camera that is switched off
#else
        const bool OnlyEnabled = false;
#endif
        readonly List<Camera> flatCams = new List<Camera>(); void DrawUi(RenderTexture to, Color ground)
        {
            RenderTexture old = RenderTexture.active; RenderTexture.active = to; GL.Clear(true, true, ground); RenderTexture.active = old; if (film != null) DrawFilm(to);
            // A camera that only clears depth builds on what is there. With HDR, MSAA or an image effect Unity takes that from the window instead of our texture: the panel would be an opaque copy of the last picture.
            List<Camera> flat = flatCams; flat.Clear(); foreach (Camera c in ui) flat.Add(c); bool ours = canvases.Count > 0, stacked = false; if (flat.Count > 0) { if (ours) flat.Add(uiCam); stacked = Fixes.On(Fix.StackedMenus) && Urp.On(flat); } try {
            bool first = film == null; foreach (Camera c in ui)
            {
                if (stacked && !first) break; NoGrab(c); CameraClearFlags cf = c.clearFlags; Color bg = c.backgroundColor; bool see = (glass.Contains(c) && Solid(c)) || (first && !Solid(c)), hdr = hdrProp != null && (bool)hdrProp.GetValue(c, null), ms = allowMsaa != null && (bool)allowMsaa.GetValue(c, null); CameraClearFlags on = first || inPicture.Count == 0 ? CameraClearFlags.SolidColor : CameraClearFlags.Depth; first = false;
                RenderTexture home = c.targetTexture, small = home != null && inPicture.Contains(c) ? home : null, own = null; if (small != null) { own = RenderTexture.GetTemporary(small.width, small.height, 24, RenderTextureFormat.ARGB32); if (on == CameraClearFlags.Depth) Bare.Blit(to, own); } // drawn at the size its layout is made for
#if !IL2CPP
                if (own != null) own.filterMode = small.filterMode;
#endif
                object[] hd = see && Hdrp.Used ? Hdrp.Clear(c, ground) : null; if (see) { c.clearFlags = on; c.backgroundColor = ground; } if (hdr) Allow(hdrProp, c, false); if (ms) Allow(allowMsaa, c, false); c.targetTexture = own != null ? own : to;
                /* A camera inside an overlay menu that shows an item there: 20 km below the world, numbers are too coarse for something the size of a hand. It is drawn where the game put it. */ bool inside = false; if (!OnScreen) foreach (Canvas v in canvases) if (v != null && v.worldCamera == uiCam && c.transform.IsChildOf(v.transform)) inside = true; if (inside) Pixels.Home(uiCam, canvases); if (stacked) for (int i = 1; i < flat.Count; i++) Bare.Render(flat[i]); /* draws nothing by itself, but without it Unity does not get the menu ready for a camera in a stack */
                try { Bare.Render(c); } finally { if (inside) Pixels.Away(uiCam, canvases); c.targetTexture = small; if (own != null) { Bare.Blit(own, to); RenderTexture.active = null; RenderTexture.ReleaseTemporary(own); } Hdrp.Back(hd); if (see) { c.clearFlags = cf; c.backgroundColor = bg; } if (hdr) Allow(hdrProp, c, true); if (ms) Allow(allowMsaa, c, true); }
            }
            foreach (Camera c in insets) { Inset(c, to); first = false; } first = HandMenu(to, ground, first);
            bool oldDrawn = false; foreach (Shot s in world) if (s.cam != null) oldDrawn |= OldGui.Draw(s.cam, to, CrossOff);
            if (ours && !stacked) { bool alone = first && !oldDrawn; uiCam.clearFlags = alone ? CameraClearFlags.SolidColor : CameraClearFlags.Depth; uiCam.backgroundColor = ground; uiCam.targetTexture = to; if (Hdrp.Used) Hdrp.Ground(uiCam, ground); uiCam.enabled = OnlyEnabled; Bare.Render(uiCam); uiCam.enabled = false; }
            } finally { if (stacked) Urp.Off(); }
            if (guiUsed && guiRT != null && !guiApart) { Bare.Blit(guiRT, to, Over()); RenderTexture.active = null; }
            if (ctl.cursorOn && !cursorInWorld && !guiApart) DrawCursor(to);
        }
        RenderTexture guiRT; bool guiUsed, guiApart; Material over;
        Material Over() { if (over == null) { Shader s = Shader.Find("UI/Default"); if (s == null) s = Shader.Find("Sprites/Default"); if (s == null) s = Shader.Find("Unlit/Transparent"); over = new Material(s); over.hideFlags = HideFlags.HideAndDontSave;
#if !IL2CPP
            over.SetVector("_ClipRect", new Vector4(-1e5f, -1e5f, 1e5f, 1e5f)); over.SetInt("unity_GUIZTestMode", 8); /* both only come from a canvas: a game without one would have everything cut away */
#endif
            } return over; }
        void DrawCursor(RenderTexture to)
        {
            if (!Lines()) return; if (ctl.desk) { DrawArrow(to); return; } if (!Cfg.B("AimShow", true)) return; RenderTexture old = RenderTexture.active; RenderTexture.active = to; GL.PushMatrix(); GL.LoadPixelMatrix(0, Screen.width, 0, Screen.height); lineMat.SetPass(0); GL.Begin(GL.QUADS);
            Vector3 keep = aimPoint; aimPoint = new Vector3(ctl.cursor.x * Screen.width, (1 - ctl.cursor.y) * Screen.height, 0); float s = Screen.height * PanelDot; Ring(new Vector3(s, 0, 0), new Vector3(0, s, 0), 0, 1.3f, new Color(0, 0, 0, .7f)); Ring(new Vector3(s, 0, 0), new Vector3(0, s, 0), 0, .9f, new Color(.35f, .8f, 1, 1)); aimPoint = keep;
            GL.End(); GL.PopMatrix(); RenderTexture.active = old;
        }
        // the real mouse: an arrow like the one on the desktop
        static readonly float[] arrowAt = { 0, 0, 0, 16, 3.7f, 12.6f, 11.3f, 11.3f }; void DrawArrow(RenderTexture to)
        {
            RenderTexture old = RenderTexture.active; RenderTexture.active = to; GL.PushMatrix(); GL.LoadPixelMatrix(0, Screen.width, 0, Screen.height); lineMat.SetPass(0); GL.Begin(GL.QUADS); float x = ctl.cursor.x * Screen.width, y = (1 - ctl.cursor.y) * Screen.height, s = Screen.height * .0019f;
            for (int n = 0; n < 2; n++) { GL.Color(n == 0 ? new Color(0, 0, 0, .9f) : Color.white); float k = n == 0 ? 1.28f : 1, o = n == 0 ? 1.4f : 0; for (int i = 0; i < 8; i += 2) Bare.Vertex(new Vector3(x + (arrowAt[i] * k - o) * s, y - (arrowAt[i + 1] * k - o * 1.4f) * s, 0)); }
            GL.End(); GL.PopMatrix(); RenderTexture.active = old;
        }
        // Desktop window: the left eye with the menu over it, put together by the core. It goes to the window as the very last thing of a frame, whatever the game's own drawing left there.
        RenderTexture mirRT; IntPtr mirPtr; bool mirOk;
#if UNITY4
        void AskMirror() { } void Mirror() { }
#else
        void AskMirror() { mirOk = false; if (OnScreen || Screen.width < 64) return; Panel(ref mirRT, ref mirPtr); Alive(mirRT, ref mirPtr); mirOk = Native.guvr_mirror(mirPtr) != 0; }
        void Mirror()
        {
            if (OnScreen || !ready) return; RenderTexture from = mirOk ? mirRT : null; float v = 1;
#if IL2CPP
            if (from == null) { from = eye[0]; v = Mathf.Min(1, (float)Screen.height / Screen.width * w / h); }
#endif
            if (from == null || !from.IsCreated()) return;
            Camera m = Camera.main; RenderTexture held = m != null ? m.targetTexture : null; if (held != null) m.targetTexture = null;   // "to the window" means to the texture of the main camera when it has one
            bool srgb = Bare.SrgbWrite; Bare.SrgbWrite = QualitySettings.activeColorSpace == ColorSpace.Linear; try { if (v < 1) Bare.Blit(from, null, new Vector2(1, v), new Vector2(0, (1 - v) / 2)); else Bare.Blit(from, null); } finally { Bare.SrgbWrite = srgb; RenderTexture.active = null; if (held != null) m.targetTexture = held; }
        }
#endif
#if !IL2CPP
        public void BeginGui()
        {
            if (Entry.D3D12 != null && OnScreen) { guiUsed = guiApart = false; return; }
            if (!ready) return; if (guiRT == null || guiRT.width != Screen.width || guiRT.height != Screen.height) { if (guiRT != null) { RenderTexture.active = null; guiRT.Release(); Destroy(guiRT); } guiRT = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32); guiRT.hideFlags = HideFlags.HideAndDontSave; guiRT.Create(); }
            RenderTexture.active = guiRT; GL.Clear(false, true, new Color(0, 0, 0, 0)); guiUsed = true;
        }
        // Desktop window: left eye plus UI of the last frame
        bool noDraw;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] void Mirror0(Rect full, float v, bool srgb) { Material om = Opaque(); if (om != null) om.mainTexture = eye[0]; Graphics.DrawTexture(full, eye[0], new Rect(0, (1 - v) / 2, 1, v), 0, 0, 0, 0, new Color(.5f, .5f, .5f, .5f), om); /* bloom and the like leave anything in the alpha of the picture */ Bare.SrgbWrite = srgb; GUI.DrawTexture(full, uiRT, ScaleMode.StretchToFill, true); if (guiApart) GUI.DrawTexture(full, guiRT, ScaleMode.StretchToFill, true); }
        public void EndGui()
        {
            if (!guiUsed) return; RenderTexture.active = null; if (mirOk || !ready || eye[0] == null || uiRT == null || !eye[0].IsCreated() || !uiRT.IsCreated()) return; float a = (float)Screen.height / Screen.width * w / h, v = Mathf.Min(1, a);
            Rect full = new Rect(0, 0, Screen.width, Screen.height); bool srgb = Bare.SrgbWrite; Bare.SrgbWrite = QualitySettings.activeColorSpace == ColorSpace.Linear; if (!noDraw) try { Mirror0(full, v, srgb); } catch (MissingMethodException) { noDraw = true; Log("the game has no DrawTexture in its C#: the desktop window shows the left eye only"); } if (noDraw) { Bare.Blit(eye[0], null, new Vector2(1, v), new Vector2(0, (1 - v) / 2)); } Bare.SrgbWrite = srgb;
        }
#endif
    }
}
