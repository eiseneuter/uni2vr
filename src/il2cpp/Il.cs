// Games built with IL2CPP have no .NET runtime. GUVR brings the one of Windows into the process (loader) and talks to the game through the functions GameAssembly.dll exports.
// This file: the raw interface, objects that must not be collected, calls of methods by name. Where the game's build left a method out, the engine function behind it is called directly.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GUVR
{
    [System.Security.SuppressUnmanagedCodeSecurity]
    static unsafe class Il
    {
        const string G = "GameAssembly", C = "guvr_core"; const CallingConvention Cd = CallingConvention.Cdecl;
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_domain_get();
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr* il2cpp_domain_get_assemblies(IntPtr d, out UIntPtr n);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_assembly_get_image(IntPtr a);
        [DllImport(G, CallingConvention = Cd)] public static extern UIntPtr il2cpp_image_get_class_count(IntPtr i);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_image_get_class(IntPtr i, UIntPtr n);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_from_name(IntPtr image, [MarshalAs(UnmanagedType.LPStr)] string ns, [MarshalAs(UnmanagedType.LPStr)] string name);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_get_name(IntPtr k);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_get_namespace(IntPtr k);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_get_parent(IntPtr k);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_get_fields(IntPtr k, ref IntPtr it);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_get_methods(IntPtr k, ref IntPtr it);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_get_properties(IntPtr k, ref IntPtr it);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_get_type(IntPtr k);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_from_type(IntPtr t);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_get_element_class(IntPtr k);
        [DllImport(G, CallingConvention = Cd)] public static extern int il2cpp_class_get_rank(IntPtr k);
        [DllImport(G, CallingConvention = Cd)] public static extern int il2cpp_class_get_flags(IntPtr k);
        [DllImport(G, CallingConvention = Cd)] public static extern int il2cpp_class_value_size(IntPtr k, IntPtr align);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_class_enum_basetype(IntPtr k);
        [DllImport(G, CallingConvention = Cd)][return: MarshalAs(UnmanagedType.I1)] public static extern bool il2cpp_class_is_enum(IntPtr k);
        [DllImport(G, CallingConvention = Cd)][return: MarshalAs(UnmanagedType.I1)] public static extern bool il2cpp_class_is_valuetype(IntPtr k);
        [DllImport(G, CallingConvention = Cd)][return: MarshalAs(UnmanagedType.I1)] public static extern bool il2cpp_class_is_generic(IntPtr k);
        [DllImport(G, CallingConvention = Cd)][return: MarshalAs(UnmanagedType.I1)] public static extern bool il2cpp_class_is_assignable_from(IntPtr k, IntPtr o);
        [DllImport(G, CallingConvention = Cd)] public static extern void il2cpp_runtime_class_init(IntPtr k);
        [DllImport(G, CallingConvention = Cd)] public static extern int il2cpp_type_get_type(IntPtr t);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_type_get_object(IntPtr t);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_field_get_name(IntPtr f);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_field_get_type(IntPtr f);
        [DllImport(G, CallingConvention = Cd)] public static extern int il2cpp_field_get_flags(IntPtr f);
        [DllImport(G, CallingConvention = Cd)] public static extern void il2cpp_field_get_value(IntPtr o, IntPtr f, void* v);
        [DllImport(G, CallingConvention = Cd)] public static extern void il2cpp_field_set_value(IntPtr o, IntPtr f, void* v);
        [DllImport(G, CallingConvention = Cd)] public static extern void il2cpp_field_static_get_value(IntPtr f, void* v);
        [DllImport(G, CallingConvention = Cd)] public static extern void il2cpp_field_static_set_value(IntPtr f, void* v);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_method_get_name(IntPtr m);
        [DllImport(G, CallingConvention = Cd)] public static extern uint il2cpp_method_get_param_count(IntPtr m);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_method_get_param(IntPtr m, uint i);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_method_get_return_type(IntPtr m);
        [DllImport(G, CallingConvention = Cd)] public static extern uint il2cpp_method_get_flags(IntPtr m, IntPtr impl);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_property_get_name(IntPtr p);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_property_get_get_method(IntPtr p);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_property_get_set_method(IntPtr p);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_object_get_class(IntPtr o);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_object_unbox(IntPtr o);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_object_new(IntPtr k);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_value_box(IntPtr k, void* v);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_runtime_invoke(IntPtr m, IntPtr o, void** args, out IntPtr exc);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_string_new_utf16([MarshalAs(UnmanagedType.LPWStr)] string s, int n);
        [DllImport(G, CallingConvention = Cd)] public static extern int il2cpp_string_length(IntPtr s);
        [DllImport(G, CallingConvention = Cd)] public static extern char* il2cpp_string_chars(IntPtr s);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_array_new(IntPtr elem, UIntPtr n);
        [DllImport(G, CallingConvention = Cd)] public static extern uint il2cpp_array_length(IntPtr a);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_gchandle_new(IntPtr o, [MarshalAs(UnmanagedType.I1)] bool pinned);
        [DllImport(G, CallingConvention = Cd)] public static extern void il2cpp_gchandle_free(IntPtr h);
        [DllImport(G, CallingConvention = Cd)] public static extern void il2cpp_format_exception(IntPtr e, byte* b, int n);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_resolve_icall([MarshalAs(UnmanagedType.LPStr)] string name);
        [DllImport(C, CallingConvention = Cd)] static extern ulong guvr_icall(IntPtr f, ulong* a, int n, int floating, out int failed);
        [DllImport(G, CallingConvention = Cd)] public static extern IntPtr il2cpp_gchandle_get_target(IntPtr h);

        [DllImport(G, CallingConvention = Cd)][return: MarshalAs(UnmanagedType.I1)] public static extern bool il2cpp_type_is_byref(IntPtr t);
        public static readonly int ArrayData = 4 * IntPtr.Size;   // object header, bounds, length
        public static string Utf(IntPtr p) { return p == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(p); }
        public static string Str(IntPtr s) { return s == IntPtr.Zero ? null : new string(il2cpp_string_chars(s), 0, il2cpp_string_length(s)); }
        public static IntPtr New(string s) { return s == null ? IntPtr.Zero : il2cpp_string_new_utf16(s, s.Length); }
        public static bool Direct;   // Unity 2023 and later: engine functions take the engine's own pointer instead of the managed object

        [DllImport(G, CallingConvention = Cd)] static extern IntPtr il2cpp_class_get_declaring_type(IntPtr k);
        [DllImport(G, CallingConvention = Cd)] static extern IntPtr il2cpp_image_get_name(IntPtr i);
        // the functions of all classes of the game that are there for culling (keep.cpp; same names there)
        // look: not those, but the ones that draw instanced things and ask what the camera sees
        public static IntPtr[] CullCode(bool look)
        {
            if (IntPtr.Size == 4) return new IntPtr[0];
            List<IntPtr> code = new List<IntPtr>(); string[] marks = look ? new[] { "instancer", "instancing", "indirect", "vegetation" } : new[] { "culling", "culler", "cullable", "frustum", "occludee" }; int said = 0;
            foreach (IntPtr i in Images)
            {
                string img = Utf(il2cpp_image_get_name(i)); if (img.StartsWith("UnityEngine") || img.StartsWith("mscorlib") || img.StartsWith("System")) continue; int n = (int)il2cpp_image_get_class_count(i);
                for (int c = 0; c < n; c++)
                {
                    IntPtr k = il2cpp_image_get_class(i, (UIntPtr)c); bool yes = false; for (IntPtr o = k; o != IntPtr.Zero && !yes; o = il2cpp_class_get_declaring_type(o)) { string s = Utf(il2cpp_class_get_name(o)).ToLowerInvariant(); foreach (string m in marks) yes |= s.Contains(m); }
                    if (!yes) continue; int had = code.Count; IntPtr it = IntPtr.Zero, x; while ((x = il2cpp_class_get_methods(k, ref it)) != IntPtr.Zero) { IntPtr f = *(IntPtr*)x; if (f != IntPtr.Zero) code.Add(f); } if (code.Count > had && said++ < 20) Native.guvr_log("the game hides things by itself: " + Utf(il2cpp_class_get_name(k)));
                }
            }
            return code.ToArray();
        }
        // the functions of one class, the ones made inside it included
        public static IntPtr[] Code(string full)
        {
            if (IntPtr.Size == 4) return new IntPtr[0];
            List<IntPtr> code = new List<IntPtr>(); IntPtr k = Class(full), it = IntPtr.Zero, x; if (k == IntPtr.Zero) return code.ToArray();
            while ((x = il2cpp_class_get_methods(k, ref it)) != IntPtr.Zero) { IntPtr f = *(IntPtr*)x; if (f != IntPtr.Zero) code.Add(f); } return code.ToArray();
        }
        public static void Forget() { images = null; classes.Clear(); }
        static IntPtr[] images; public static IntPtr[] Images { get { if (images == null) { UIntPtr n; IntPtr* a = il2cpp_domain_get_assemblies(il2cpp_domain_get(), out n); images = new IntPtr[(int)n]; for (int i = 0; i < images.Length; i++) images[i] = il2cpp_assembly_get_image(a[i]); } return images; } }
        static readonly Dictionary<string, IntPtr> classes = new Dictionary<string, IntPtr>();
        public static IntPtr Class(string full)
        {
            IntPtr k; if (classes.TryGetValue(full, out k)) return k; int d = full.LastIndexOf('.'); string ns = d < 0 ? "" : full.Substring(0, d), n = full.Substring(d + 1);
            foreach (IntPtr i in Images) { k = il2cpp_class_from_name(i, ns, n); if (k != IntPtr.Zero) break; } classes[full] = k; return k;
        }
        public static IntPtr Method(IntPtr k, string name, int argc)
        {
            for (; k != IntPtr.Zero; k = il2cpp_class_get_parent(k)) { IntPtr it = IntPtr.Zero, m; while ((m = il2cpp_class_get_methods(k, ref it)) != IntPtr.Zero) if ((argc < 0 || il2cpp_method_get_param_count(m) == argc) && !il2cpp_method_is_generic(m) && Utf(il2cpp_method_get_name(m)) == name) return m; } return IntPtr.Zero;
        }
        // name with the classes of its parameters, for functions that exist in several forms: "Blit(Texture,RenderTexture)"
        public static IntPtr Form(IntPtr k, string form)
        {
            int p = form.IndexOf('('); string name = form.Substring(0, p); string[] types = form.Substring(p + 1, form.Length - p - 2).Split(',');
            for (; k != IntPtr.Zero; k = il2cpp_class_get_parent(k))
            {
                IntPtr it = IntPtr.Zero, m; while ((m = il2cpp_class_get_methods(k, ref it)) != IntPtr.Zero)
                {
                    if (il2cpp_method_get_param_count(m) != types.Length || Utf(il2cpp_method_get_name(m)) != name || il2cpp_method_is_generic(m)) continue; bool same = true;
                    for (uint i = 0; i < types.Length && same; i++) same = Utf(il2cpp_class_get_name(il2cpp_class_from_type(il2cpp_method_get_param(m, i)))) == types[i]; if (same) return m;
                }
            }
            return IntPtr.Zero;
        }
        [DllImport(G, CallingConvention = Cd)][return: MarshalAs(UnmanagedType.I1)] public static extern bool il2cpp_method_is_generic(IntPtr m);
        public static IntPtr TypeObject(IntPtr k) { return k == IntPtr.Zero ? IntPtr.Zero : il2cpp_type_get_object(il2cpp_class_get_type(k)); }

        public static IntPtr Invoke(IntPtr m, IntPtr self, void** args)
        {
            IntPtr e, r = il2cpp_runtime_invoke(m, self, args, out e); if (e == IntPtr.Zero) return r; byte* b = stackalloc byte[600]; b[0] = 0; il2cpp_format_exception(e, b, 599); string s = new string((sbyte*)b); throw new GameException(Utf(il2cpp_method_get_name(m)) + ": " + s.Split('\n')[0]);
        }
        // Integers and floating point numbers travel in different registers. The core puts every value into both, so one way fits all functions.
        public static ulong Raw(IntPtr f, ulong* a, int n, bool floating) { int bad; ulong r = guvr_icall(f, a, n, floating ? 1 : 0, out bad); if (bad != 0) throw new GameException("engine function failed"); return r; }

        // handles of collected wrappers: the finalizer runs on a thread the game does not know
        // Only the loader's Unity thread creates and frees these handles. Late
        // CLR finalizers may still enqueue after a terminal x86 shutdown.
        static readonly HashSet<IntPtr> live = new HashSet<IntPtr>();
        public static IntPtr Hold(IntPtr obj)
        {
            IntPtr h = il2cpp_gchandle_new(obj, false);
            if (IntPtr.Size == 4)
            {
                if (h == IntPtr.Zero) throw new GameException("IL2CPP handle allocation failed");
                live.Add(h);
            }
            return h;
        }
        public static void ReleaseAll()
        {
            foreach (IntPtr h in live) il2cpp_gchandle_free(h);
            live.Clear();
        }
        static readonly ConcurrentQueue<IntPtr> dead = new ConcurrentQueue<IntPtr>(); public static void Drop(IntPtr h) { dead.Enqueue(h); }
        public static void Sweep() { IntPtr h; for (int i = 0; i < 4000 && dead.TryDequeue(out h); i++) if (IntPtr.Size == 8 || live.Remove(h)) il2cpp_gchandle_free(h); }
    }
    class GameException : InvalidOperationException { public GameException(string s) : base(s) { } }

    enum Kind : byte { None, Void, Int, Float, Bool, Pointer, Object, Struct, Vector3, Quaternion, Matrix, Vector2, Color, Rect, Bounds, Text, ObjectList }

    // The x64 call path uses the bits. x86 also checks the wrapper's declared type.
    unsafe struct A
    {
        public ulong v;
        public Kind k;
        public static A F(float f) { return new A { v = *(uint*)&f, k = Kind.Float }; }
        public static A I(int i) { return new A { v = (ulong)i, k = Kind.Int }; }
        public static A P(IntPtr p) { return new A { v = (ulong)(void*)p, k = Kind.Pointer }; }
        public static A B(bool b) { return new A { v = b ? 1ul : 0, k = Kind.Bool }; }
        public static A S<T>(T* p) where T : unmanaged { return new A { v = (ulong)p, k = Structure<T>() }; }
        public static A O(IntPtr o) { return new A { v = (ulong)(void*)o, k = Kind.Object }; }
        public static A O(GObj o) { return O(o == null ? IntPtr.Zero : o.ptr); }
        public static Kind Structure<T>() where T : unmanaged
        {
            if (IntPtr.Size == 4)
            {
                if (typeof(T) == typeof(UnityEngine.Vector2) && sizeof(T) == 8) return Kind.Vector2;
                if (typeof(T) == typeof(UnityEngine.Color) && sizeof(T) == 16) return Kind.Color;
                if (typeof(T) == typeof(UnityEngine.Rect) && sizeof(T) == 16) return Kind.Rect;
                if (typeof(T) == typeof(UnityEngine.Bounds) && sizeof(T) == 24) return Kind.Bounds;
                if (typeof(T) == typeof(UnityEngine.Vector3) && sizeof(T) == 12) return Kind.Vector3;
                if (typeof(T) == typeof(UnityEngine.Quaternion) && sizeof(T) == 16) return Kind.Quaternion;
                if (typeof(T) == typeof(UnityEngine.Matrix4x4) && sizeof(T) == 64) return Kind.Matrix;
            }
            return Kind.Struct;
        }
    }

    // A method of the engine's managed layer, or the engine function below it.
    unsafe sealed class Fn
    {
        readonly string type, name, form; readonly int argc; readonly string[] icalls; IntPtr method, icall; bool done, injected;
        X86Method x86;
        // icalls: names of engine functions with the same arguments, tried when the method is not in the build; "!" in front: take it before the method
        public Fn(string type, string name, int argc, params string[] icalls) { this.type = type; form = name; this.name = name.Split('(')[0]; this.argc = argc; this.icalls = icalls; }
        void Find()
        {
            done = true;
            if (IntPtr.Size == 4)
            {
                try { x86 = X86Method.Find(type, form, argc); }
                catch (EntryPointNotFoundException) { x86 = null; }
                return;
            }
            IntPtr k = Il.Class("UnityEngine." + type); if (icalls.Length > 0 && icalls[0][0] == '!' && Engine()) return;
            if (k != IntPtr.Zero) { method = form != name ? Il.Form(k, form) : Il.Method(k, name, argc); if (method != IntPtr.Zero && *(IntPtr*)method == IntPtr.Zero) method = IntPtr.Zero; if (method != IntPtr.Zero) { Il.il2cpp_runtime_class_init(k); return; } } if (!Engine()) Native.guvr_log("not in this game: " + type + "." + form);
        }
        bool Engine()
        {
            List<string> l = new List<string>(); foreach (string i in icalls) { if (i == "-") return false; string n = i.TrimStart('!'); l.Add(n.Contains("::") ? n : type + "::" + n); } l.Add(type + "::" + name);
            foreach (string n in l) foreach (string end in new[] { "_Injected", "" }) { icall = Il.il2cpp_resolve_icall("UnityEngine." + n + end); if (icall != IntPtr.Zero) { injected = end != ""; return true; } }
            foreach (string pre in new[] { "INTERNAL_", "INTERNAL_CALL_" }) { icall = Il.il2cpp_resolve_icall("UnityEngine." + type + "::" + pre + name); if (icall != IntPtr.Zero) { injected = true; return true; } } return false;
        }
        public bool Managed { get { if (!done) Find(); return x86 != null || method != IntPtr.Zero; } } public bool Ok { get { return Managed || icall != IntPtr.Zero; } }
        static ulong Obj(ulong o) { return !Il.Direct || o == 0 ? o : (ulong)GObj.Engine((IntPtr)o); }
        // a text or a row of numbers as the engine of Unity 6 takes it: address of the first one and how many
        static bool Span(IntPtr o, ulong* s)
        {
            if (o == IntPtr.Zero) return false; IntPtr k = Il.il2cpp_object_get_class(o); if (k == Il.Class("System.String")) { s[0] = (ulong)Il.il2cpp_string_chars(o); s[1] = (ulong)Il.il2cpp_string_length(o); return true; }
            if (Il.il2cpp_class_get_rank(k) == 0 || !Il.il2cpp_class_is_valuetype(Il.il2cpp_class_get_element_class(k))) return false; s[0] = (ulong)((byte*)o + Il.ArrayData); s[1] = Il.il2cpp_array_length(o); return true;
        }
        ulong Call(IntPtr self, Kind ret, void* to, int size, A* a, int n)
        {
            if (!Ok) throw new MissingMethodException(type + "." + name);
            if (IntPtr.Size == 4)
            {
                try { return x86.Call(self, ret, to, size, a, n); }
                catch { x86 = null; throw; } // Only this binding is retired.
            }
            if (method != IntPtr.Zero)
            {
                void** p = stackalloc void*[n + 1]; for (int i = 0; i < n; i++) p[i] = a[i].k == Kind.Object || a[i].k == Kind.Struct ? (void*)a[i].v : &a[i].v; IntPtr r = Il.Invoke(method, self, p); if (r == IntPtr.Zero || ret == Kind.Object || ret == Kind.ObjectList) return (ulong)r; byte* u = (byte*)Il.il2cpp_object_unbox(r);
                if (ret == Kind.Struct) { Buffer.MemoryCopy(u, to, size, size); return 0; } switch (Il.il2cpp_class_value_size(Il.il2cpp_object_get_class(r), IntPtr.Zero)) { case 1: return *u; case 2: return *(ushort*)u; case 4: return (ulong)*(int*)u; default: return *(ulong*)u; }
            }
            ulong* q = stackalloc ulong[16]; int c = 0; if (self != IntPtr.Zero) q[c++] = Obj((ulong)self); bool span = Il.Direct && injected; ulong* s = stackalloc ulong[2 * n + 2];
            for (int i = 0; i < n; i++) q[c++] = a[i].k != Kind.Object ? a[i].v : span && Span((IntPtr)a[i].v, s + 2 * i) ? (ulong)(s + 2 * i) : Obj(a[i].v); if (ret == Kind.Struct) q[c++] = (ulong)to; ulong x = Il.Raw(icall, q, c, ret == Kind.Float); if (ret == Kind.Object && Il.Direct && injected && x != 0) x = (ulong)Il.il2cpp_gchandle_get_target((IntPtr)x); return x;
        }
        static readonly A None = default(A);
        static int Pack(A* p, A a, A b, A c, A d, A e, A f) { p[0] = a; p[1] = b; p[2] = c; p[3] = d; p[4] = e; p[5] = f; int n = 0; while (n < 6 && p[n].k != Kind.None) n++;
            // A gap is an invalid signature, even if the prefix matches a getter.
            if (IntPtr.Size == 4) for (int i = n + 1; i < 6; i++) if (p[i].k != Kind.None) return -1;
            return n;
        }
        static A N(A? a) { return a.HasValue ? a.Value : None; }
        ulong Go(IntPtr self, Kind ret, void* to, int size, A? a, A? b, A? c, A? d, A? e, A? f) { A* p = stackalloc A[6]; int n = Pack(p, N(a), N(b), N(c), N(d), N(e), N(f)); return Call(self, ret, to, size, p, n); }
        public void V(GObj self = null, A? a = null, A? b = null, A? c = null, A? d = null, A? e = null, A? f = null) { Go(GObj.Live(self), Kind.Void, null, 0, a, b, c, d, e, f); GC.KeepAlive(self); }
        public int I(GObj self = null, A? a = null, A? b = null, A? c = null, A? d = null, A? e = null, A? f = null) { int r = (int)Go(GObj.Live(self), Kind.Int, null, 0, a, b, c, d, e, f); GC.KeepAlive(self); return r; }
        public bool B(GObj self = null, A? a = null, A? b = null, A? c = null, A? d = null, A? e = null, A? f = null) { bool r = (Go(GObj.Live(self), Kind.Bool, null, 0, a, b, c, d, e, f) & 0xFF) != 0; GC.KeepAlive(self); return r; }
        public IntPtr P(GObj self = null, A? a = null, A? b = null, A? c = null, A? d = null, A? e = null, A? f = null) { IntPtr r = (IntPtr)(void*)Go(GObj.Live(self), Kind.Pointer, null, 0, a, b, c, d, e, f); GC.KeepAlive(self); return r; }
        public float F(GObj self = null, A? a = null, A? b = null, A? c = null, A? d = null, A? e = null, A? f = null) { uint r = (uint)Go(GObj.Live(self), Kind.Float, null, 0, a, b, c, d, e, f); GC.KeepAlive(self); return *(float*)&r; }
        public IntPtr O(GObj self = null, A? a = null, A? b = null, A? c = null, A? d = null, A? e = null, A? f = null) { IntPtr r = (IntPtr)(void*)Go(GObj.Live(self), Kind.Object, null, 0, a, b, c, d, e, f); GC.KeepAlive(self); return r; }
         // Unity 6 injected calls return single objects as handles, but arrays as raw references.
         // The x86 runtime_invoke path already returns managed references for both.
         public IntPtr L(GObj self = null, A? a = null, A? b = null, A? c = null, A? d = null, A? e = null, A? f = null) { IntPtr r = (IntPtr)(void*)Go(GObj.Live(self), IntPtr.Size == 4 ? Kind.Object : Kind.ObjectList, null, 0, a, b, c, d, e, f); GC.KeepAlive(self); return r; }
        public T S<T>(GObj self = null, A? a = null, A? b = null, A? c = null, A? d = null, A? e = null, A? f = null) where T : unmanaged { T t = default(T); Go(GObj.Live(self), A.Structure<T>(), &t, sizeof(T), a, b, c, d, e, f); GC.KeepAlive(self); return t; }
        // Unity 2023 and later return strings and objects of engine functions in other ways: only the managed method is safe then
        public string Text(GObj self = null)
        {
            if (IntPtr.Size == 4)
            {
                IntPtr p = (IntPtr)(void*)Go(GObj.Live(self), Kind.Text, null, 0, null, null, null, null, null, null);
                GC.KeepAlive(self);
                return Il.Str(p);
            }
            if (!Ok || method != IntPtr.Zero || !Il.Direct || !injected) return Il.Str(O(self)); ulong* s = stackalloc ulong[2]; s[0] = s[1] = 0; Go(GObj.Live(self), Kind.Struct, s, 16, null, null, null, null, null, null); GC.KeepAlive(self);
            if (s[0] == 0) return null; string t = new string((char*)s[0], 0, (int)s[1]); if (free == IntPtr.Zero) free = Il.il2cpp_resolve_icall("UnityEngine.Bindings.BindingsAllocator::Free"); if (free != IntPtr.Zero && s[1] != 0) { ulong p = s[0]; Il.Raw(free, &p, 1, false); } return t;
        }
        static IntPtr free;
    }

    // Any object of the game. Holds it alive as long as this wrapper lives.
    public unsafe class GObj : System.Collections.IEnumerable
    {
        internal IntPtr ptr, handle;
        internal static IntPtr Live(GObj o) { return o == null ? IntPtr.Zero : o.ptr; }
        internal void Take(IntPtr p) { ptr = p; if (p != IntPtr.Zero) handle = Il.Hold(p); }
        ~GObj() { if (handle != IntPtr.Zero) Il.Drop(handle); }
        internal static IntPtr Engine(IntPtr o)   // UnityEngine.Object.m_CachedPtr
        {
            if (!il_isUnity(o)) return o; return *(IntPtr*)((byte*)o + CachedAt);
        }
        internal static readonly int CachedAt = 2 * IntPtr.Size;   // first field behind the object header in every version so far
        static bool il_isUnity(IntPtr o) { return Il.il2cpp_class_is_assignable_from(Il.Class("UnityEngine.Object"), Il.il2cpp_object_get_class(o)); }
        public override int GetHashCode() { return ptr.GetHashCode(); }
        public override bool Equals(object o) { GObj g = o as GObj; return !ReferenceEquals(g, null) && g.ptr == ptr; }
        public override string ToString() { return Ty.Of(this).Name; }
        // lists and arrays of the game
        public System.Collections.IEnumerator GetEnumerator()
        {
            List<object> l = new List<object>(); IntPtr k = Il.il2cpp_object_get_class(ptr), a = ptr; int n = -1;
            if (Il.il2cpp_class_get_rank(k) == 0)
            {
                GType t = GType.Get(k); GField items = t.Own("_items"), size = t.Own("_size"); if (items != null && size != null) { n = Convert.ToInt32(size.GetValue(this)); GObj arr = items.GetValue(this) as GObj; a = arr == null ? IntPtr.Zero : arr.ptr; }
                else { IntPtr get = Il.Method(k, "GetEnumerator", 0); if (get == IntPtr.Zero) return l.GetEnumerator(); GObj e = Wrap.Box(Il.Invoke(get, ptr, null)) as GObj; if (e == null) return l.GetEnumerator(); IntPtr ek = Il.il2cpp_object_get_class(e.ptr), next = Il.Method(ek, "MoveNext", 0), cur = Il.Method(ek, "get_Current", 0); if (next == IntPtr.Zero || cur == IntPtr.Zero) return l.GetEnumerator(); IntPtr self = Il.il2cpp_class_is_valuetype(ek) ? Il.il2cpp_object_unbox(e.ptr) : e.ptr; for (int i = 0; i < 10000; i++) { IntPtr ok = Il.Invoke(next, self, null); if (ok == IntPtr.Zero || *(byte*)Il.il2cpp_object_unbox(ok) == 0) break; l.Add(Wrap.Box(Il.Invoke(cur, self, null))); } GC.KeepAlive(e); return l.GetEnumerator(); }
            }
            if (a != IntPtr.Zero) { int len = (int)Il.il2cpp_array_length(a); if (n < 0 || n > len) n = len; IntPtr ek = Il.il2cpp_class_get_element_class(Il.il2cpp_object_get_class(a)); bool val = Il.il2cpp_class_is_valuetype(ek); int step = val ? Il.il2cpp_class_value_size(ek, IntPtr.Zero) : IntPtr.Size; for (int i = 0; i < n; i++) { byte* at = (byte*)a + Il.ArrayData + i * step; l.Add(Wrap.Box(val ? Il.il2cpp_value_box(ek, at) : *(IntPtr*)at)); } }
            GC.KeepAlive(this); return l.GetEnumerator();
        }
    }
}
