using System;
using System.Reflection;
using UnityEngine;

namespace GUVR
{
    // Never call an engine function or a generated method directly on x86.
    // runtime_invoke handles the platform's hidden arguments and boxed returns.
    sealed unsafe class X86Method
    {
        struct Slot
        {
            public IntPtr klass;
            public Kind kind;
            public int bytes;

            // Verify the IL2CPP type code too. A pointer, byref and a value can
            // refer to the same class and have completely different call shapes.
            public bool Match(IntPtr t, string full)
            {
                if (t == IntPtr.Zero || Il.il2cpp_type_is_byref(t)) return false;
                int code = Il.il2cpp_type_get_type(t);
                if (full == "System.Void") { kind = Kind.Void; return code == 1; }
                klass = Il.il2cpp_class_from_type(t);
                if (klass == IntPtr.Zero) return false;
                if (full.EndsWith("[]", StringComparison.Ordinal))
                {
                    kind = Kind.Object;
                    if (code != 29 || Il.il2cpp_class_get_rank(klass) != 1) return false;
                    IntPtr element = Il.il2cpp_class_get_element_class(klass);
                    if (element == IntPtr.Zero || element != Il.Class(full.Substring(0, full.Length - 2))) return false;
                    if (full == "UnityEngine.RaycastHit[]") return Il.il2cpp_class_value_size(element, IntPtr.Zero) == sizeof(RaycastHit);
                    return full == "System.Single[]" || !Il.il2cpp_class_is_valuetype(element);
                }
                if (klass != Il.Class(full)) return false;
                if (!Il.il2cpp_class_is_valuetype(klass))
                {
                    kind = full == "System.String" ? Kind.Text : Kind.Object;
                    return code == (kind == Kind.Text ? 14 : full == "System.Object" ? 28 : 18);
                }
                int expected = 17;
                switch (full)
                {
                    case "System.Boolean": kind = Kind.Bool; bytes = 1; expected = 2; break;
                    case "System.Int32": kind = Kind.Int; bytes = 4; expected = 8; break;
                    case "System.Single": kind = Kind.Float; bytes = 4; expected = 12; break;
                    case "System.IntPtr": kind = Kind.Pointer; bytes = 4; expected = 24; break;
                    case "UnityEngine.Vector2": kind = Kind.Vector2; bytes = 8; break;
                    case "UnityEngine.Vector3": kind = Kind.Vector3; bytes = 12; break;
                    case "UnityEngine.Quaternion": kind = Kind.Quaternion; bytes = 16; break;
                    case "UnityEngine.Matrix4x4": kind = Kind.Matrix; bytes = 64; break;
                    case "UnityEngine.Rect": kind = Kind.Rect; bytes = 16; break;
                    case "UnityEngine.Color": kind = Kind.Color; bytes = 16; break;
                    case "UnityEngine.Bounds": kind = Kind.Bounds; bytes = 24; break;
                    default:
                        if (!Il.il2cpp_class_is_enum(klass) || Il.il2cpp_type_get_type(Il.il2cpp_class_enum_basetype(klass)) != 8) return false;
                        kind = Kind.Int; bytes = 4; break;
                }
                return code == expected && Il.il2cpp_class_value_size(klass, IntPtr.Zero) == bytes;
            }

            public bool Instance(IntPtr obj)
            {
                return obj == IntPtr.Zero || Il.il2cpp_class_is_assignable_from(klass, Il.il2cpp_object_get_class(obj));
            }
        }

        // Most bindings are declared by the matching member in Unity.cs.
        // Spell out aliases, internal APIs and overloads that differ from the wrapper.
        sealed class Signature
        {
            public readonly bool stat;
            public readonly string result;
            public readonly string[] parameters;
            public Signature(bool stat, string result, params string[] parameters)
            {
                this.stat = stat;
                this.result = result;
                this.parameters = parameters;
            }
        }

        static Signature Expected(string type, string form, int n)
        {
            const string v = "System.Void", i = "System.Int32", b = "System.Boolean", f = "System.Single",
                s = "System.String", t = "System.Type", obj = "UnityEngine.Object", cam = "UnityEngine.Camera",
                vec = "UnityEngine.Vector3", tex = "UnityEngine.Texture", rt = "UnityEngine.RenderTexture",
                fmt = "UnityEngine.RenderTextureFormat", mat = "UnityEngine.Material", iter = "System.Collections.IEnumerator";
            switch (type + "." + form)
            {
                case "SetupCoroutine.InvokeMoveNext": return new Signature(true, v, iter, "System.IntPtr");
                case "Application.Internal_ApplicationQuit":
                case "Canvas.SendWillRenderCanvases":
                case "Canvas.ForceUpdateCanvases": return new Signature(true, v);
                case "Camera.FireOnPreCull":
                case "Camera.FireOnPreRender": return new Signature(true, v, cam);
                case "MonoBehaviour.StartCoroutine(IEnumerator)": return new Signature(false, "UnityEngine.Coroutine", iter);
                case "Object.FindObjectsOfType": return new Signature(true, obj + "[]", t, b);
                case "Object.FindObjectsByType": return new Signature(true, obj + "[]", t, "UnityEngine.FindObjectsInactive", "UnityEngine.FindObjectsSortMode");
                case "Object.Destroy": return new Signature(true, v, obj, f);
                case "Object.FindObjectFromInstanceID": return new Signature(true, obj, i);
                case "GameObject..ctor": return new Signature(false, v, s);
                case "GameObject.GetComponentsInternal": return new Signature(false, "System.Array", t, b, b, b, b, "System.Object");
                case "Transform.get_localToWorldMatrix": return new Signature(false, "UnityEngine.Matrix4x4");
                case "Camera.set_cullingMatrix": return new Signature(false, v, "UnityEngine.Matrix4x4");
                case "Camera.ResetCullingMatrix": return new Signature(false, v);
                case "Camera.GetAllCamerasImpl": return new Signature(true, i, cam + "[]");
                case "Camera.WorldToScreenPoint":
                case "Camera.WorldToViewportPoint":
                case "Camera.ViewportToWorldPoint":
                    return n == 2 ? new Signature(false, vec, vec, "UnityEngine.Camera/MonoOrStereoscopicEye") : new Signature(false, vec, vec);
                case "CanvasRenderer.GetColor": return new Signature(false, "UnityEngine.Color");
                case "CanvasRenderer.SetColor": return new Signature(false, v, "UnityEngine.Color");
                case "Rigidbody.get_interpolation": return new Signature(false, "UnityEngine.RigidbodyInterpolation");
                case "Animation.get_cullingType": return new Signature(false, "UnityEngine.AnimationCullingType");
                case "Animation.set_cullingType": return new Signature(false, v, "UnityEngine.AnimationCullingType");
                case "Animator.get_cullingMode": return new Signature(false, "UnityEngine.AnimatorCullingMode");
                case "Animator.set_cullingMode": return new Signature(false, v, "UnityEngine.AnimatorCullingMode");
                case "Renderer.set_sharedMaterials": return new Signature(false, v, mat + "[]");
                case "Shader.SetGlobalFloatImpl": return new Signature(true, v, i, f);
                case "Material.CreateWithShader": return new Signature(true, v, mat, "UnityEngine.Shader");
                case "Material..ctor(Shader)": return new Signature(false, v, "UnityEngine.Shader");
                case "Material.SetFloatImpl": return new Signature(false, v, i, f);
                case "Material.SetTextureImpl": return new Signature(false, v, i, tex);
                case "RenderTexture..ctor(Int32,Int32,Int32)": return new Signature(false, v, i, i, i);
                case "RenderTexture..ctor(Int32,Int32,Int32,RenderTextureFormat)": return new Signature(false, v, i, i, i, fmt);
                case "RenderTexture..ctor(Int32,Int32,Int32,RenderTextureFormat,RenderTextureReadWrite)": return new Signature(false, v, i, i, i, fmt, "UnityEngine.RenderTextureReadWrite");
                case "Texture2D..ctor(Int32,Int32,TextureFormat,Boolean)": return new Signature(false, v, i, i, "UnityEngine.TextureFormat", b);
                case "Texture2D.Apply": return n == 2 ? new Signature(false, v, b, b) : new Signature(false, v);
                case "Texture2D.ReadPixels": if (n == 4) return new Signature(false, v, "UnityEngine.Rect", i, i, b); break;
                case "Graphics.Internal_BlitMaterial5": return new Signature(true, v, tex, rt, mat, i, b);
                case "Graphics.Blit4": return new Signature(true, v, tex, rt, "UnityEngine.Vector2", "UnityEngine.Vector2");
                case "GL.GLClear": return new Signature(true, v, b, b, "UnityEngine.Color", f);
                case "GL.ImmediateColor": return new Signature(true, v, f, f, f, f);
                case "GL.Vertex3": return new Signature(true, v, f, f, f);
                case "GL.SetViewMatrix": return new Signature(true, v, "UnityEngine.Matrix4x4");
                case "Physics.Internal_RaycastAll": return null; // byrefs
                case "Physics.RaycastAll(Vector3,Vector3,Single,Int32,QueryTriggerInteraction)": return new Signature(true, "UnityEngine.RaycastHit[]", vec, vec, f, i, "UnityEngine.QueryTriggerInteraction");
                case "Physics.OverlapSphere(Vector3,Single,Int32,QueryTriggerInteraction)": return new Signature(true, "UnityEngine.Collider[]", vec, f, i, "UnityEngine.QueryTriggerInteraction");
                case "TerrainData.get_treeInstanceCount": return new Signature(false, i);
                case "Application.Quit": if (n == 1) return new Signature(true, v, i); break;
                case "Input.GetKeyInt":
                case "Input.GetKeyDownInt": return new Signature(true, b, "UnityEngine.KeyCode");
            }
            Type wrapper = typeof(Camera).Assembly.GetType("UnityEngine." + type);
            if (wrapper == null) return null;
            Signature found = null;
            string name = form.Split('(')[0];
            foreach (MethodInfo m in wrapper.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                if (m.Name != name || m.IsGenericMethod || m.GetParameters().Length != n) continue;
                ParameterInfo[] p = m.GetParameters();
                if (form.Contains("(") && form != m.Name + "(" + string.Join(",", Array.ConvertAll(p, x => x.ParameterType.Name)) + ")") continue;
                if (found != null) return null;
                found = new Signature(m.IsStatic, m.ReturnType.FullName, Array.ConvertAll(p, x => x.ParameterType.FullName));
            }
            return found;
        }

        internal readonly IntPtr method;
        readonly IntPtr owner;
        readonly Slot result;
        readonly Slot[] parameters;
        X86Method(IntPtr method, IntPtr owner, Slot result, Slot[] parameters)
        {
            this.method = method;
            this.owner = owner;
            this.result = result;
            this.parameters = parameters;
        }

        public static X86Method Find(string type, string form, int argc)
        {
            if (IntPtr.Size != 4 || argc < 0 || argc > 6) return null;
            Signature sig = Expected(type, form, argc);
            if (sig == null || sig.parameters.Length != argc) return null;
            return Bind(Il.Class("UnityEngine." + type), form.Split('(')[0], sig);
        }

        static X86Method Bind(IntPtr owner, string name, Signature sig)
        {
            if (owner == IntPtr.Zero || Il.il2cpp_class_is_valuetype(owner)) return null;
            IntPtr it = IntPtr.Zero, m;
            X86Method found = null;
            while ((m = Il.il2cpp_class_get_methods(owner, ref it)) != IntPtr.Zero)
            {
                if (Il.Utf(Il.il2cpp_method_get_name(m)) != name || Il.il2cpp_method_get_param_count(m) != sig.parameters.Length ||
                    Il.il2cpp_method_is_generic(m) || ((Il.il2cpp_method_get_flags(m, IntPtr.Zero) & 16) != 0) != sig.stat ||
                    *(IntPtr*)m == IntPtr.Zero) continue;
                Slot ret = new Slot();
                if (!ret.Match(Il.il2cpp_method_get_return_type(m), sig.result)) continue;
                Slot[] args = new Slot[sig.parameters.Length];
                int i = 0;
                while (i < args.Length && args[i].Match(Il.il2cpp_method_get_param(m, (uint)i), sig.parameters[i])) ++i;
                if (i != args.Length) continue;
                if (found != null) return null;
                found = new X86Method(m, sig.stat ? IntPtr.Zero : owner, ret, args);
            }
            return found;
        }

        public static IntPtr Enumerator(IntPtr list)
        {
            X86Method get = Bind(Il.Class("System.Array"), "GetEnumerator", new Signature(false, "System.Collections.IEnumerator"));
            if (get == null) throw new MissingMethodException("Array.GetEnumerator");
            return (IntPtr)(void*)get.Call(list, Kind.Object, null, 0, null, 0);
        }

        public ulong Call(IntPtr self, Kind ret, void* to, int size, A* args, int count)
        {
            if ((owner == IntPtr.Zero ? self != IntPtr.Zero : self == IntPtr.Zero || !Il.il2cpp_class_is_assignable_from(owner, Il.il2cpp_object_get_class(self))) ||
                count != parameters.Length || ret != result.kind)
                throw new GameException("x86 method signature mismatch");

            void** p = stackalloc void*[count + 1];
            for (int i = 0; i < count; ++i)
            {
                Slot slot = parameters[i];
                if (args[i].k != (slot.kind == Kind.Text ? Kind.Object : slot.kind)) throw new GameException("x86 argument type mismatch");
                if (slot.bytes == 0)
                {
                    p[i] = (void*)args[i].v;
                    if (!slot.Instance((IntPtr)p[i])) throw new GameException("x86 object type mismatch");
                }
                else if (slot.bytes > 4)
                {
                    p[i] = (void*)args[i].v;
                    if (p[i] == null) throw new GameException("missing x86 value");
                }
                else p[i] = &args[i].v;
            }

            if (result.bytes > 4 && (to == null || size != result.bytes)) throw new GameException("x86 result buffer mismatch");
            IntPtr box = Il.Invoke(method, self, p);
            if (ret == Kind.Void)
            {
                if (box != IntPtr.Zero) throw new GameException("unexpected x86 result");
                return 0;
            }
            if (result.bytes == 0)
            {
                if (!result.Instance(box)) throw new GameException("x86 reference result mismatch");
                return (ulong)(void*)box;
            }
            if (box == IntPtr.Zero || Il.il2cpp_object_get_class(box) != result.klass)
                throw new GameException("x86 boxed result mismatch");
            void* data = (void*)Il.il2cpp_object_unbox(box);
            if (data == null) throw new GameException("missing x86 boxed value");
            if (result.bytes == 1) return *(byte*)data;
            if (result.bytes == 4) return *(uint*)data;
            Buffer.MemoryCopy(data, to, size, result.bytes);
            return 0;
        }
    }
}
