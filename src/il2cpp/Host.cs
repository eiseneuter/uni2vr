// Life inside an IL2CPP game: there are no components of ours, so the moments of a frame come from the game's own managed engine layer (hooks in src/core/il2cpp.cpp).
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace GUVR
{
    public static class Boot
    {
        // started by the loader on Unity's main thread. A crash inside the game's library counts as an error like any other: it shows up in the log with the way to it.
        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions, System.Security.SecurityCritical]
        public static int Start(string unused)
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;   // like Unity's own: numbers with a point
            try { Il.Direct = Il.il2cpp_resolve_icall("UnityEngine.Component::get_transform_Injected") != IntPtr.Zero; Entry.Init(); return 0; }
            catch (Exception e) { Native.guvr_log("start: " + e); return 1; }
        }
    }

    static unsafe class Host
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Moment(); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void OfCamera(IntPtr cam, int render);
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)] static extern int guvr_il2cpp_hooks(IntPtr move, IntPtr canvases, IntPtr force, IntPtr cull, IntPtr render, IntPtr enumerator, Moment end, Moment layout, OfCamera cam, IntPtr quit, Moment leave);
        static Moment end, layout, leave; static OfCamera cam; static GameObject home; static GObj wait; static int errors;   // held: the game's side only knows their addresses

        static IntPtr Code(string type, string name, int argc) { IntPtr k = Il.Class("UnityEngine." + type), m = k == IntPtr.Zero ? k : Il.Method(k, name, argc); if (m == IntPtr.Zero) { Native.guvr_log("not in this game: " + type + "." + name); return m; } return *(IntPtr*)m; }
        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions, System.Security.SecurityCritical]
        static void Safe(Action a) { try { a(); } catch (Exception e) { if (errors++ < 10) Native.guvr_log("host: " + e); } }

        public static void Start(Rig rig)
        {
            IntPtr move = Code("SetupCoroutine", "InvokeMoveNext", 2); if (move == IntPtr.Zero) throw new GameException("no way to the end of the frame");
            IntPtr k = Harmless(); if (k == IntPtr.Zero) throw new GameException("no component to run on"); home = new GameObject("GUVR"); UnityEngine.Object.DontDestroyOnLoad(home); home.hideFlags = HideFlags.HideAndDontSave;
            MonoBehaviour b = home.AddComponent(GType.Get(k)) as MonoBehaviour; if (b == null) throw new GameException("component refused"); Native.guvr_log("runs on " + Ty.Of(b).FullName);
            // a list with one entry, "wait for the end of the frame". The hook keeps it from ever moving on.
            IntPtr eof = Il.Class("UnityEngine.WaitForEndOfFrame"), list = Il.il2cpp_array_new(Il.Class("System.Object"), (UIntPtr)1); if (eof != IntPtr.Zero) { GObj w = new GObj(); w.Take(Il.il2cpp_object_new(eof)); wait = w; *(IntPtr*)((byte*)list + Il.ArrayData) = w.ptr; } else Native.guvr_log("WaitForEndOfFrame is not in this game");
            GObj hold = new GObj(); hold.Take(list); IntPtr get = Il.Method(Il.il2cpp_object_get_class(list), "GetEnumerator", 0); if (get == IntPtr.Zero) throw new GameException("no enumerator"); GObj en = new GObj(); en.Take(Il.Invoke(get, list, null)); Keep = new object[] { hold, en };
            end = delegate { rig.EndOfFrame(); }; leave = delegate { Safe(rig.Quit); }; layout = delegate { Safe(rig.Canvases); }; cam = delegate(IntPtr c, int r) { Safe(delegate { Camera x = Wrap.As<Camera>(c); if (x == null) return; rig.KeepProjection(x); if (r == 0) rig.SeenRendering(x); }); };
            int got = guvr_il2cpp_hooks(move, Code("Canvas", "SendWillRenderCanvases", 0), Code("Canvas", "ForceUpdateCanvases", 0), Code("Camera", "FireOnPreCull", 1), Code("Camera", "FireOnPreRender", 1), en.ptr, end, layout, cam, Code("Application", "Internal_ApplicationQuit", 0), leave); Native.guvr_log("frame hooks: " + got); if ((got & 1) == 0) throw new GameException("hook of the frame failed");
            b.Run(en.ptr);
        }
        static object[] Keep;

        // some component of the game that does nothing by itself
        static IntPtr Harmless()
        {
            foreach (string n in new[] { "UnityEngine.EventSystems.EventTrigger", "UnityEngine.UI.LayoutElement" }) { IntPtr k = Il.Class(n); if (k != IntPtr.Zero) return k; }
            IntPtr mono = Il.Class("UnityEngine.MonoBehaviour"); string[] life = { "Awake", "OnEnable", "Start", "Update", "LateUpdate", "FixedUpdate", "OnGUI", "OnDisable", "OnDestroy", ".cctor" };
            foreach (IntPtr i in Il.Images) { int n = (int)Il.il2cpp_image_get_class_count(i); for (int c = 0; c < n; c++) { IntPtr k = Il.il2cpp_image_get_class(i, (UIntPtr)c); if (k == IntPtr.Zero || k == mono || Il.il2cpp_class_is_generic(k) || (Il.il2cpp_class_get_flags(k) & 0x80) != 0 || !Il.il2cpp_class_is_assignable_from(mono, k)) continue; bool quiet = true; foreach (string l in life) if (Il.Method(k, l, 0) != IntPtr.Zero) { quiet = false; break; } if (quiet && Il.Method(k, ".ctor", 0) != IntPtr.Zero) return k; } }
            return IntPtr.Zero;
        }
    }
}
