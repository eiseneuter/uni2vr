// The game's own classes as System.Type, FieldInfo, PropertyInfo and MethodInfo, so the shared code looks at them the same way as under Mono.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

namespace GUVR
{
    static class Ty
    {
        public static Type Of(object o) { GObj g = o as GObj; if (!ReferenceEquals(g, null)) return g.ptr == IntPtr.Zero ? null : GType.Get(Il.il2cpp_object_get_class(g.ptr)); GEnum e = o as GEnum; return e != null ? e.type : o.GetType(); }
        // t is a kind of b; b may be one of our stand-ins for an engine class
        public static bool Is(Type b, Type t) { IntPtr x = Klass(b), y = Klass(t); return x != IntPtr.Zero && y != IntPtr.Zero && Il.il2cpp_class_is_assignable_from(x, y); }
        public static int Id(object o) { GObj g = o as GObj; return ReferenceEquals(g, null) ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o) : g.ptr.GetHashCode(); }
        public static object Enum(Type t, long v) { GType g = t as GType; return g != null ? new GEnum(g, v) : System.Enum.ToObject(t, (int)v); }
        public static object Parse(Type t, string n) { GType g = t as GType; return g != null ? new GEnum(g, g.EnumValue(n)) : System.Enum.Parse(t, n); }
        public static Type Find(string full) { IntPtr k = Il.Class(full); return k == IntPtr.Zero ? null : GType.Get(k); }

        static readonly Dictionary<Type, IntPtr> ours = new Dictionary<Type, IntPtr>();
        public static IntPtr Klass(Type t)
        {
            if (t == null) return IntPtr.Zero; GType g = t as GType; if (g != null) return g.klass; IntPtr k; if (ours.TryGetValue(t, out k)) return k; return ours[t] = Il.Class(t == typeof(UnityEngine.Object) ? "UnityEngine.Object" : t.FullName);
        }
    }

    sealed class GEnum : IConvertible
    {
        public readonly GType type; public readonly long v; public GEnum(GType t, long v) { type = t; this.v = v; }
        public override string ToString() { return type.EnumName(v); } public override int GetHashCode() { return v.GetHashCode(); } public override bool Equals(object o) { GEnum e = o as GEnum; return e != null && e.v == v && ReferenceEquals(e.type, type); }
        public TypeCode GetTypeCode() { return TypeCode.Int32; } public int ToInt32(IFormatProvider p) { return (int)v; } public long ToInt64(IFormatProvider p) { return v; } public float ToSingle(IFormatProvider p) { return v; } public double ToDouble(IFormatProvider p) { return v; } public string ToString(IFormatProvider p) { return ToString(); } public uint ToUInt32(IFormatProvider p) { return (uint)v; } public ulong ToUInt64(IFormatProvider p) { return (ulong)v; }
        public bool ToBoolean(IFormatProvider p) { return v != 0; } public byte ToByte(IFormatProvider p) { return (byte)v; } public sbyte ToSByte(IFormatProvider p) { return (sbyte)v; } public short ToInt16(IFormatProvider p) { return (short)v; } public ushort ToUInt16(IFormatProvider p) { return (ushort)v; } public char ToChar(IFormatProvider p) { return (char)v; } public decimal ToDecimal(IFormatProvider p) { return v; } public DateTime ToDateTime(IFormatProvider p) { throw new InvalidCastException(); }
        public object ToType(Type t, IFormatProvider p) { return Convert.ChangeType(v, t, p); }
    }

    sealed unsafe class GType : TypeDelegator
    {
        static readonly Dictionary<IntPtr, GType> all = new Dictionary<IntPtr, GType>(); public readonly IntPtr klass; readonly string name, ns;
        GType(IntPtr k) : base(typeof(object)) { klass = k; name = Il.Utf(Il.il2cpp_class_get_name(k)); ns = Il.Utf(Il.il2cpp_class_get_namespace(k)); }
        public static GType Get(IntPtr k) { if (k == IntPtr.Zero) return null; GType t; if (!all.TryGetValue(k, out t)) all[k] = t = new GType(k); return t; }
        // plain values as the types everybody knows, engine structures as ours
        public static Type Of(IntPtr type)
        {
            switch (Il.il2cpp_type_get_type(type)) { case 1: return typeof(void); case 2: return typeof(bool); case 3: return typeof(char); case 4: return typeof(sbyte); case 5: return typeof(byte); case 6: return typeof(short); case 7: return typeof(ushort); case 8: return typeof(int); case 9: return typeof(uint); case 10: return typeof(long); case 11: return typeof(ulong); case 12: return typeof(float); case 13: return typeof(double); case 14: return typeof(string); }
            return Get(Il.il2cpp_class_from_type(type));
        }
        public override string Name { get { return name; } } public override string Namespace { get { return ns; } } public override string FullName { get { return ns == "" ? name : ns + "." + name; } } public override string ToString() { return FullName; }
        public override Type UnderlyingSystemType { get { return this; } } public override Type BaseType { get { return Get(Il.il2cpp_class_get_parent(klass)); } }
        public override bool Equals(object o) { return ReferenceEquals(this, o); } public override bool Equals(Type o) { return ReferenceEquals(this, o); } public override int GetHashCode() { return klass.GetHashCode(); }
        public override bool IsAssignableFrom(Type c) { return Ty.Is(this, c); } public override bool IsInstanceOfType(object o) { GObj g = o as GObj; return !ReferenceEquals(g, null) && g.ptr != IntPtr.Zero && Il.il2cpp_class_is_assignable_from(klass, Il.il2cpp_object_get_class(g.ptr)); } public override bool IsSubclassOf(Type c) { return c == typeof(System.Enum) ? IsEnum : Ty.Is(c, this); }
        public override bool IsEnum { get { return Il.il2cpp_class_is_enum(klass); } } protected override bool IsValueTypeImpl() { return Il.il2cpp_class_is_valuetype(klass); } protected override TypeAttributes GetAttributeFlagsImpl() { return (TypeAttributes)Il.il2cpp_class_get_flags(klass); }

        GField[] fields; GProperty[] props;
        GField[] OwnFields() { if (fields == null) { List<GField> l = new List<GField>(); IntPtr it = IntPtr.Zero, f; while ((f = Il.il2cpp_class_get_fields(klass, ref it)) != IntPtr.Zero) l.Add(new GField(f, this)); fields = l.ToArray(); } return fields; }
        public GField Own(string n) { for (GType t = this; t != null; t = t.BaseType as GType) foreach (GField f in t.OwnFields()) if (f.Name == n) return f; return null; }
        static bool Fits(BindingFlags b, bool pub, bool stat) { return (b & (pub ? BindingFlags.Public : BindingFlags.NonPublic)) != 0 && (b & (stat ? BindingFlags.Static : BindingFlags.Instance)) != 0; }
        public override FieldInfo[] GetFields(BindingFlags b) { List<FieldInfo> l = new List<FieldInfo>(); for (GType t = this; t != null; t = (b & BindingFlags.DeclaredOnly) != 0 ? null : t.BaseType as GType) foreach (GField f in t.OwnFields()) if (Fits(b, f.IsPublic, f.IsStatic) && !(f.IsPrivate && t != this)) l.Add(f); return l.ToArray(); }
        public override FieldInfo GetField(string n, BindingFlags b) { for (GType t = this; t != null; t = (b & BindingFlags.DeclaredOnly) != 0 ? null : t.BaseType as GType) foreach (GField f in t.OwnFields()) if (f.Name == n && Fits(b, f.IsPublic, f.IsStatic) && !(f.IsPrivate && t != this)) return f; return null; }
        GProperty[] OwnProps() { if (props == null) { List<GProperty> l = new List<GProperty>(); IntPtr it = IntPtr.Zero, p; while ((p = Il.il2cpp_class_get_properties(klass, ref it)) != IntPtr.Zero) { GProperty q = new GProperty(p, this); if (q.get != IntPtr.Zero || q.set != IntPtr.Zero) l.Add(q); } props = l.ToArray(); } return props; }
        public override PropertyInfo[] GetProperties(BindingFlags b) { List<PropertyInfo> l = new List<PropertyInfo>(); for (GType t = this; t != null; t = (b & BindingFlags.DeclaredOnly) != 0 ? null : t.BaseType as GType) foreach (GProperty p in t.OwnProps()) if (Fits(b, p.Pub, p.Stat)) l.Add(p); return l.ToArray(); }
        protected override PropertyInfo GetPropertyImpl(string n, BindingFlags b, Binder binder, Type r, Type[] types, ParameterModifier[] mods) { for (GType t = this; t != null; t = t.BaseType as GType) foreach (GProperty p in t.OwnProps()) if (p.Name == n && Fits(b, p.Pub, p.Stat)) return p; return null; }
        protected override MethodInfo GetMethodImpl(string n, BindingFlags b, Binder binder, CallingConventions call, Type[] types, ParameterModifier[] mods)
        {
            for (GType t = this; t != null; t = (b & BindingFlags.DeclaredOnly) != 0 ? null : t.BaseType as GType) { IntPtr it = IntPtr.Zero, m; while ((m = Il.il2cpp_class_get_methods(t.klass, ref it)) != IntPtr.Zero) { if (Il.Utf(Il.il2cpp_method_get_name(m)) != n || (types != null && Il.il2cpp_method_get_param_count(m) != types.Length)) continue; GMethod g = new GMethod(m, t); if (Fits(b, g.IsPublic, g.IsStatic)) return g; } } return null;
        }
        public override MemberInfo[] GetMembers(BindingFlags b) { return new MemberInfo[0]; }

        // ---- enumerations ----
        string[] names; long[] values; void Values() { if (names != null) return; List<string> n = new List<string>(); List<long> v = new List<long>(); foreach (GField f in OwnFields()) if (f.IsStatic) { long x = 0; Il.il2cpp_field_static_get_value(f.field, &x); int size = Il.il2cpp_class_value_size(klass, IntPtr.Zero); if (size == 4) x = (int)x; else if (size == 2) x = (short)x; else if (size == 1) x = (byte)x; n.Add(f.Name); v.Add(x); } values = v.ToArray(); names = n.ToArray(); }
        public override string[] GetEnumNames() { Values(); return names; } public string EnumName(long v) { Values(); int i = Array.IndexOf(values, v); return i < 0 ? v.ToString() : names[i]; } public long EnumValue(string n) { Values(); int i = Array.IndexOf(names, n); if (i < 0) throw new ArgumentException(n); return values[i]; }
    }

    sealed unsafe class GField : FieldInfo
    {
        public readonly IntPtr field; readonly GType owner; readonly string name; Type type; readonly int flags; public GField(IntPtr f, GType o) { field = f; owner = o; name = Il.Utf(Il.il2cpp_field_get_name(f)); flags = Il.il2cpp_field_get_flags(f); }
        public override string Name { get { return name; } } public override Type FieldType { get { return type ?? (type = GType.Of(Il.il2cpp_field_get_type(field))); } } public override FieldAttributes Attributes { get { return (FieldAttributes)flags; } } public override Type DeclaringType { get { return owner; } } public override Type ReflectedType { get { return owner; } }
        public override RuntimeFieldHandle FieldHandle { get { throw new NotSupportedException(); } } public override object[] GetCustomAttributes(bool i) { return new object[0]; } public override object[] GetCustomAttributes(Type t, bool i) { return new object[0]; } public override bool IsDefined(Type t, bool i) { return false; }
        public override object GetValue(object o)
        {
            GObj g = o as GObj; IntPtr k = Il.il2cpp_class_from_type(Il.il2cpp_field_get_type(field)); bool val = Il.il2cpp_class_is_valuetype(k); int size = val ? Math.Max(8, Il.il2cpp_class_value_size(k, IntPtr.Zero)) : 8; byte* b = stackalloc byte[size + 8]; for (int i = 0; i < size; i++) b[i] = 0;
            if (IsLiteral && !owner.IsEnum) throw new NotSupportedException(); if (IsStatic) Il.il2cpp_field_static_get_value(field, b); else Il.il2cpp_field_get_value(g.ptr, field, b); GC.KeepAlive(g); return val ? Wrap.Value(k, b) : Wrap.Box(*(IntPtr*)b);
        }
        public override void SetValue(object o, object v, BindingFlags b, Binder binder, CultureInfo c)
        {
            GObj g = o as GObj; IntPtr k = Il.il2cpp_class_from_type(Il.il2cpp_field_get_type(field)); int size = Math.Max(64, Il.il2cpp_class_value_size(k, IntPtr.Zero)); byte* t = stackalloc byte[size]; void* p = Wrap.Argument(v, k, t); if (IsStatic) Il.il2cpp_field_static_set_value(field, p); else Il.il2cpp_field_set_value(g.ptr, field, p); GC.KeepAlive(g); GC.KeepAlive(v);
        }
    }
    sealed unsafe class GProperty : PropertyInfo
    {
        public readonly IntPtr get, set; readonly GType owner; readonly string name; readonly uint flags; public GProperty(IntPtr p, GType o) { owner = o; name = Il.Utf(Il.il2cpp_property_get_name(p)); get = Il.il2cpp_property_get_get_method(p); set = Il.il2cpp_property_get_set_method(p); flags = get != IntPtr.Zero ? Il.il2cpp_method_get_flags(get, IntPtr.Zero) : set != IntPtr.Zero ? Il.il2cpp_method_get_flags(set, IntPtr.Zero) : 0; }
        public bool Pub { get { return (flags & 7) == 6; } } public bool Stat { get { return (flags & 16) != 0; } }
        public override string Name { get { return name; } } public override Type DeclaringType { get { return owner; } } public override Type ReflectedType { get { return owner; } } public override bool CanRead { get { return get != IntPtr.Zero; } } public override bool CanWrite { get { return set != IntPtr.Zero; } } public override PropertyAttributes Attributes { get { return 0; } }
        public override Type PropertyType { get { return get != IntPtr.Zero ? GType.Of(Il.il2cpp_method_get_return_type(get)) : GType.Of(Il.il2cpp_method_get_param(set, 0)); } }
        public override MethodInfo[] GetAccessors(bool n) { return new MethodInfo[0]; } public override MethodInfo GetGetMethod(bool n) { return get == IntPtr.Zero ? null : new GMethod(get, owner); } public override MethodInfo GetSetMethod(bool n) { return set == IntPtr.Zero ? null : new GMethod(set, owner); }
        public override ParameterInfo[] GetIndexParameters() { uint n = get != IntPtr.Zero ? Il.il2cpp_method_get_param_count(get) : Il.il2cpp_method_get_param_count(set) - 1; return new ParameterInfo[n]; }
        public override object GetValue(object o, BindingFlags b, Binder binder, object[] index, CultureInfo c) { return new GMethod(get, owner).Invoke(o, b, binder, index, c); }
        public override void SetValue(object o, object v, BindingFlags b, Binder binder, object[] index, CultureInfo c) { new GMethod(set, owner).Invoke(o, b, binder, new[] { v }, c); }
        public override object[] GetCustomAttributes(bool i) { return new object[0]; } public override object[] GetCustomAttributes(Type t, bool i) { return new object[0]; } public override bool IsDefined(Type t, bool i) { return false; }
    }
    sealed unsafe class GMethod : MethodInfo
    {
        readonly IntPtr m; readonly GType owner; readonly uint flags; public GMethod(IntPtr m, GType o) { this.m = m; owner = o; flags = Il.il2cpp_method_get_flags(m, IntPtr.Zero); }
        public override string Name { get { return Il.Utf(Il.il2cpp_method_get_name(m)); } } public override Type DeclaringType { get { return owner; } } public override Type ReflectedType { get { return owner; } } public override MethodAttributes Attributes { get { return (MethodAttributes)flags; } } public override Type ReturnType { get { return GType.Of(Il.il2cpp_method_get_return_type(m)); } }
        public override object Invoke(object o, BindingFlags b, Binder binder, object[] a, CultureInfo c)
        {
            int n = a == null ? 0 : a.Length; void** p = stackalloc void*[n + 1]; byte* t = stackalloc byte[64 * n + 8]; for (int i = 0; i < n; i++) p[i] = Wrap.Argument(a[i], Il.il2cpp_class_from_type(Il.il2cpp_method_get_param(m, (uint)i)), t + 64 * i);
            GObj g = o as GObj; IntPtr self = GObj.Live(g); if (self != IntPtr.Zero && Il.il2cpp_class_is_valuetype(Il.il2cpp_object_get_class(self))) self = Il.il2cpp_object_unbox(self); object r = Wrap.Box(Il.Invoke(m, self, p)); GC.KeepAlive(o); GC.KeepAlive(a); return r;
        }
        public override MethodInfo GetBaseDefinition() { return this; } public override ICustomAttributeProvider ReturnTypeCustomAttributes { get { return null; } } public override RuntimeMethodHandle MethodHandle { get { throw new NotSupportedException(); } } public override MethodImplAttributes GetMethodImplementationFlags() { return 0; } public override ParameterInfo[] GetParameters() { return new ParameterInfo[Il.il2cpp_method_get_param_count(m)]; }
        public override object[] GetCustomAttributes(bool i) { return new object[0]; } public override object[] GetCustomAttributes(Type t, bool i) { return new object[0]; } public override bool IsDefined(Type t, bool i) { return false; }
    }

    // values of the game <-> values of ours
    static unsafe class Wrap
    {
        public static object Box(IntPtr o)
        {
            if (o == IntPtr.Zero) return null; IntPtr k = Il.il2cpp_object_get_class(o); if (Il.il2cpp_class_is_valuetype(k)) { GType t = GType.Get(k); if (t.Namespace == "System" || t.IsEnum || t.Namespace == "UnityEngine") { object v = Value(k, (byte*)Il.il2cpp_object_unbox(o)); if (v != null) return v; } return Plain(o); }
            if (k == str) return Il.Str(o); if (str == IntPtr.Zero && Il.Utf(Il.il2cpp_class_get_name(k)) == "String") { str = k; return Il.Str(o); } return Any(o, k);
        }
        static IntPtr str; static GObj Plain(IntPtr o) { GObj g = new GObj(); g.Take(o); return g; }
        public static object Value(IntPtr k, byte* p)
        {
            GType t = GType.Get(k); if (t.IsEnum) { int n = Il.il2cpp_class_value_size(k, IntPtr.Zero); return new GEnum(t, n == 4 ? *(int*)p : n == 1 ? *p : n == 2 ? *(short*)p : *(long*)p); }
            switch (t.FullName)
            {
                case "System.Boolean": return *p != 0; case "System.Int32": return *(int*)p; case "System.Single": return *(float*)p; case "System.Double": return *(double*)p; case "System.Byte": return *p; case "System.SByte": return *(sbyte*)p; case "System.Int16": return *(short*)p; case "System.UInt16": return *(ushort*)p; case "System.UInt32": return *(uint*)p; case "System.Int64": return *(long*)p; case "System.UInt64": return *(ulong*)p; case "System.IntPtr": return *(IntPtr*)p; case "System.Char": return *(char*)p;
                case "UnityEngine.Color": return *(Color*)p; case "UnityEngine.Rect": return *(Rect*)p; case "UnityEngine.Vector2": return *(Vector2*)p; case "UnityEngine.Vector3": return *(Vector3*)p; case "UnityEngine.Vector4": return *(Vector4*)p; case "UnityEngine.Quaternion": return *(Quaternion*)p; case "UnityEngine.Matrix4x4": return *(Matrix4x4*)p; case "UnityEngine.Bounds": return *(Bounds*)p; case "System.Void": return null;
            }
            IntPtr b = Il.il2cpp_value_box(k, p); return b == IntPtr.Zero ? null : Plain(b);
        }
        // pointer for a parameter or field of class k; t: 64 bytes for the value
        public static void* Argument(object v, IntPtr k, byte* t)
        {
            if (v == null) return null; GObj g = v as GObj; if (!ReferenceEquals(g, null)) return Il.il2cpp_class_is_valuetype(k) ? (void*)Il.il2cpp_object_unbox(g.ptr) : (void*)g.ptr; string s = v as string; if (s != null) return (void*)Il.New(s);
            if (v is Vector3) *(Vector3*)t = (Vector3)v; else if (v is Vector2) *(Vector2*)t = (Vector2)v; else if (v is Vector4) *(Vector4*)t = (Vector4)v; else if (v is Color) *(Color*)t = (Color)v; else if (v is Rect) *(Rect*)t = (Rect)v; else if (v is Quaternion) *(Quaternion*)t = (Quaternion)v; else if (v is Matrix4x4) *(Matrix4x4*)t = (Matrix4x4)v; else if (v is bool) *t = (bool)v ? (byte)1 : (byte)0; else if (v is IntPtr) *(IntPtr*)t = (IntPtr)v;
            else { string n = Il.il2cpp_class_is_enum(k) ? "" : Il.Utf(Il.il2cpp_class_get_name(k)); if (n == "Single") *(float*)t = Convert.ToSingle(v); else if (n == "Double") *(double*)t = Convert.ToDouble(v); else *(long*)t = Convert.ToInt64(v); } return t;
        }

        // the closest class of ours
        static readonly Dictionary<IntPtr, Func<GObj>> make = new Dictionary<IntPtr, Func<GObj>>();
        public static GObj Any(IntPtr o, IntPtr k)
        {
            Func<GObj> f; if (!make.TryGetValue(k, out f)) { for (IntPtr q = k; q != IntPtr.Zero && f == null; q = Il.il2cpp_class_get_parent(q)) if (Il.Utf(Il.il2cpp_class_get_namespace(q)) == "UnityEngine") { Type t = typeof(UnityEngine.Object).Assembly.GetType("UnityEngine." + Il.Utf(Il.il2cpp_class_get_name(q))); if (t != null && typeof(GObj).IsAssignableFrom(t) && !t.IsAbstract) f = System.Linq.Expressions.Expression.Lambda<Func<GObj>>(System.Linq.Expressions.Expression.New(t.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null))).Compile(); } if (f == null) f = delegate { return new GObj(); }; make[k] = f; }
            GObj g = f(); g.Take(o); return g;
        }
        public static T As<T>(IntPtr o) where T : GObj { return o == IntPtr.Zero ? null : Any(o, Il.il2cpp_object_get_class(o)) as T; }
        public static T[] List<T>(IntPtr a) where T : GObj { if (a == IntPtr.Zero) return new T[0]; int n = (int)Il.il2cpp_array_length(a); List<T> l = new List<T>(n); IntPtr h = Il.il2cpp_gchandle_new(a, false); for (int i = 0; i < n; i++) { T t = As<T>(((IntPtr*)((byte*)a + Il.ArrayData))[i]); if (!ReferenceEquals(t, null)) l.Add(t); } Il.il2cpp_gchandle_free(h); return l.ToArray(); }
        public static T[] Structs<T>(IntPtr a) where T : unmanaged { if (a == IntPtr.Zero) return new T[0]; T[] r = new T[(int)Il.il2cpp_array_length(a)]; for (int i = 0; i < r.Length; i++) r[i] = ((T*)((byte*)a + Il.ArrayData))[i]; return r; }
    }
}
