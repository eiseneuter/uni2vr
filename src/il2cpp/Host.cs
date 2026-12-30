// Life inside an IL2CPP game: there are no components of ours, so the moments of a frame come from the game's own managed engine layer (hooks in src/core/il2cpp.cpp).
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace GUVR
{
    public static class Boot
    {
        static int tries;
        // started by the loader on Unity's main thread. A crash inside the game's library counts as an error like any other: it shows up in the log with the way to it.
        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions, System.Security.SecurityCritical]
        public static int Start(string unused)
        {
            if (IntPtr.Size == 4 && Host.Started) return 1;
            System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;   // like Unity's own: numbers with a point
            // The window of some games is there before the game's own code is (Electrician Simulator): then its classes cannot be read yet. 2 = try again in a moment.
            if (tries++ < 60) try { IntPtr k = Il.Class("UnityEngine.Application"); if (k == IntPtr.Zero) throw new Exception("no classes"); Il.Method(k, "get_unityVersion", 0); Il.Method(Il.Class("UnityEngine.SystemInfo"), "get_graphicsDeviceVersion", 0); }
                catch (Exception e) { if (tries == 1) Native.guvr_log("the game is not ready yet: " + e.Message); Il.Forget(); return 2; }
            try
            {
                if (IntPtr.Size == 4) Host.Prepare32();
                else Il.Direct = Il.il2cpp_resolve_icall("UnityEngine.Component::get_transform_Injected") != IntPtr.Zero;
                Entry.Init();
                return 0;
            }
            catch (Exception e)
            {
                Native.guvr_log("start: " + e);
                if (IntPtr.Size == 4)
                {
                    Host.Abort32();
                    Native.guvr_status("Error: 32-bit IL2CPP startup failed. " + e.Message);
                    return 3; // Keep this specific status in the launcher.
                }
                return 1;
            }
        }
    }

    static unsafe class Host
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Moment(); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void OfCamera(IntPtr cam, int render);
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)] internal static extern int guvr_il2cpp_hooks(IntPtr move, IntPtr canvases, IntPtr force, IntPtr cull, IntPtr render, IntPtr enumerator, Moment end, Moment layout, OfCamera cam, IntPtr quit, Moment leave);
        static Moment end, layout, leave; static OfCamera cam; static GameObject home; static GObj wait; static int errors;   // held: the game's side only knows their addresses

        static IntPtr Code(string type, string name, int argc) { IntPtr k = Il.Class("UnityEngine." + type), m = k == IntPtr.Zero ? k : Il.Method(k, name, argc); if (m == IntPtr.Zero) { Native.guvr_log("not in this game: " + type + "." + name); return m; } return *(IntPtr*)m; }
        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions, System.Security.SecurityCritical]
        static void Safe(Action a) { try { a(); } catch (Exception e) { if (errors++ < 10) Native.guvr_log("host: " + e); } }

        const CallingConvention Cd = CallingConvention.Cdecl;
        [DllImport("guvr_core", CallingConvention = Cd)] internal static extern int guvr_il2cpp_hooks32(IntPtr[] methods, IntPtr enumerator, Moment end, Moment layout, OfCamera camera, Moment quit);
        [DllImport("guvr_core", CallingConvention = Cd)] internal static extern int guvr_il2cpp_started32();
        [DllImport("guvr_core", CallingConvention = Cd)] static extern void guvr_il2cpp_abort32();
        [DllImport("guvr_core", CallingConvention = Cd)] static extern void guvr_pad_early();
        [DllImport("GameAssembly", CallingConvention = Cd)] static extern void il2cpp_gc_wbarrier_set_field(IntPtr obj, IntPtr field, IntPtr value);
        [DllImport("GameAssembly", CallingConvention = Cd)] static extern IntPtr il2cpp_class_get_field_from_name(IntPtr owner, string name);
        [DllImport("GameAssembly", CallingConvention = Cd)] static extern UIntPtr il2cpp_field_get_offset(IntPtr field);

        static IntPtr[] methods;
        static IntPtr runner;
        public static bool Started { get; private set; }
        static IntPtr Require(string type, string name, int count)
        {
            X86Method fn = X86Method.Find(type, name, count);
            if (fn == null) throw new MissingMethodException("x86 IL2CPP needs " + type + "." + name);
            return fn.method;
        }

        public static void Prepare32()
        {
            Started = true;
            if (!System.Text.RegularExpressions.Regex.IsMatch(Application.unityVersion ?? "", @"^(2019\.4|6000\.0)\.\d+[fp]\d+$")) throw new GameException("unsupported x86 Unity version");
            IntPtr obj = Il.Class("UnityEngine.Object");
            IntPtr cached = obj == IntPtr.Zero ? IntPtr.Zero : il2cpp_class_get_field_from_name(obj, "m_CachedPtr");
            if (cached == IntPtr.Zero || (int)il2cpp_field_get_offset(cached) != GObj.CachedAt)
                throw new GameException("unsupported UnityEngine.Object layout");
            methods = new[] {
                Require("SetupCoroutine", "InvokeMoveNext", 2), Require("Canvas", "SendWillRenderCanvases", 0),
                Require("Canvas", "ForceUpdateCanvases", 0), Require("Camera", "FireOnPreCull", 1),
                Require("Camera", "FireOnPreRender", 1), Require("Application", "Internal_ApplicationQuit", 0)
            };
            Require("GameObject", ".ctor", 1);
            Require("GameObject", "AddComponent(Type)", 1);
            Require("Object", "DontDestroyOnLoad", 1);
            Require("Object", "Destroy", 2);
            Require("Object", "set_hideFlags", 1);
            Require("MonoBehaviour", "StartCoroutine(IEnumerator)", 1);
            Require("SystemInfo", "get_graphicsDeviceVersion", 0);
            Require("QualitySettings", "get_activeColorSpace", 0);
            Require("Camera", "get_main", 0);
            Require("Camera", "Render", 0);
            Require("Component", "get_transform", 0);
            Require("Time", "get_unscaledDeltaTime", 0);
            Require("Time", "get_unscaledTime", 0);
            Require("Time", "get_frameCount", 0);
            Require("Screen", "get_width", 0);
            Require("Screen", "get_height", 0);
            Require("Behaviour", "get_enabled", 0);
            Require("Behaviour", "set_enabled", 1);
            Require("GameObject", "GetComponentsInternal", 6);
            Require("GameObject", "GetComponent(Type)", 1);
            if (X86Method.Find("Object", "FindObjectsOfType", 2) == null && X86Method.Find("Object", "FindObjectsOfType(Type)", 1) == null)
                Require("Object", "FindObjectsByType", 3);
            foreach (string name in new[] { "targetTexture", "projectionMatrix", "fieldOfView", "cullingMask", "rect", "aspect" })
            {
                Require("Camera", "get_" + name, 0);
                Require("Camera", "set_" + name, 1);
            }
            foreach (string name in new[] { "position", "rotation" })
            {
                Require("Transform", "get_" + name, 0);
                Require("Transform", "set_" + name, 1);
            }
            if (X86Method.Find("Camera", "get_allCameras", 0) == null)
            {
                Require("Camera", "get_allCamerasCount", 0);
                Require("Camera", "GetAllCamerasImpl", 1);
            }
            if (X86Method.Find("RenderTexture", ".ctor(Int32,Int32,Int32,RenderTextureFormat)", 4) == null)
                Require("RenderTexture", ".ctor(Int32,Int32,Int32,RenderTextureFormat,RenderTextureReadWrite)", 5);
            Require("RenderTexture", "get_active", 0);
            Require("RenderTexture", "set_active", 1);
            Require("RenderTexture", "get_width", 0);
            Require("RenderTexture", "get_height", 0);
            Require("RenderTexture", "Create", 0);
            Require("RenderTexture", "IsCreated", 0);
            Require("RenderTexture", "Release", 0);
            Require("Texture", "GetNativeTexturePtr", 0);
            Require("GL", "IssuePluginEvent", 2);
            if (X86Method.Find("GL", "Clear", 3) == null) Require("GL", "GLClear", 4);
            Require("Graphics", "Blit", 2);
            // Never instantiate an arbitrary game script just to run a coroutine.
            runner = Il.Class("UnityEngine.EventSystems.EventTrigger");
            if (runner == IntPtr.Zero) runner = Il.Class("UnityEngine.UI.LayoutElement");
            if (runner == IntPtr.Zero || Il.Class("UnityEngine.WaitForEndOfFrame") == IntPtr.Zero)
                throw new GameException("no x86 coroutine host");
        }

        static void Release32()
        {
            end = layout = leave = null;
            cam = null;
            home = null;
            wait = null;
            Keep = null;
            Rig.I = null;
            Il.ReleaseAll();
        }

        public static void Abort32()
        {
            if (methods != null) guvr_il2cpp_abort32();
            if (home != null) Safe(delegate { UnityEngine.Object.Destroy(home); });
            if (Rig.I != null) Safe(Rig.I.Quit);
            Release32();
        }

        public static void Start(Rig rig)
        {
            bool win32 = IntPtr.Size == 4;
            IntPtr move = win32 ? methods[0] : Code("SetupCoroutine", "InvokeMoveNext", 2); if (move == IntPtr.Zero) throw new GameException("no way to the end of the frame");
            IntPtr k = win32 ? runner : Harmless(); if (k == IntPtr.Zero) throw new GameException("no component to run on"); home = new GameObject("GUVR"); UnityEngine.Object.DontDestroyOnLoad(home); home.hideFlags = HideFlags.HideAndDontSave;
            MonoBehaviour b = home.AddComponent(GType.Get(k)) as MonoBehaviour; if (b == null) throw new GameException("component refused"); Native.guvr_log("runs on " + Ty.Of(b).FullName);
            // a list with one entry, "wait for the end of the frame". The hook keeps it from ever moving on.
            IntPtr eof = Il.Class("UnityEngine.WaitForEndOfFrame"), list = Il.il2cpp_array_new(Il.Class("System.Object"), (UIntPtr)1);
            if (list == IntPtr.Zero) throw new GameException("cannot allocate coroutine list");
            GObj hold = new GObj(); hold.Take(list);
            if (eof != IntPtr.Zero)
            {
                wait = new GObj(); wait.Take(Il.il2cpp_object_new(eof));
                if (wait.ptr == IntPtr.Zero) throw new GameException("cannot allocate end-of-frame wait");
                if (win32) il2cpp_gc_wbarrier_set_field(list, list + Il.ArrayData, wait.ptr);
                else *(IntPtr*)((byte*)list + Il.ArrayData) = wait.ptr;
            }
            else Native.guvr_log("WaitForEndOfFrame is not in this game");
            GObj en = new GObj();
            if (win32) en.Take(X86Method.Enumerator(list));
            else
            {
                IntPtr get = Il.Method(Il.il2cpp_object_get_class(list), "GetEnumerator", 0);
                if (get == IntPtr.Zero) throw new GameException("no enumerator");
                en.Take(Il.Invoke(get, list, null));
            }
            if (en.ptr == IntPtr.Zero) throw new GameException("empty enumerator");
            Keep = new object[] { hold, en };
            end = delegate { rig.EndOfFrame(); }; leave = delegate { Safe(rig.Quit); }; layout = delegate { Safe(rig.Canvases); }; cam = delegate(IntPtr c, int r) { Safe(delegate { Camera x = Wrap.As<Camera>(c); if (x == null) return; rig.KeepProjection(x, r == 1); if (r == 0) rig.SeenRendering(x); }); };
            if (win32)
            {
                end = delegate { Safe(rig.EndOfFrame); };
                leave = delegate
                {
                    try { Safe(rig.Quit); }
                    finally { Safe(Release32); Native.guvr_log("x86 IL2CPP frame callbacks stopped"); }
                };
                if (guvr_il2cpp_hooks32(methods, en.ptr, end, layout, cam, leave) != 1)
                    throw new GameException("could not install x86 frame callbacks");
                if (b.Run(en.ptr) == IntPtr.Zero || guvr_il2cpp_started32() != 1)
                    throw new GameException("x86 frame callback was not reached");
                guvr_pad_early(); // Only touch the game's input after a successful startup.
                Native.guvr_log("x86 IL2CPP frame callbacks active");
                return;
            }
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
