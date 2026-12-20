// Classes of the game, the way Mono knows them. The version for IL2CPP games is in src/il2cpp/Reflect.cs.
#if !IL2CPP
using System;
using System.Reflection;

namespace GUVR
{
    static class Ty
    {
        public static Type Of(object o) { return o.GetType(); }
        public static bool Is(Type b, Type t) { return b.IsAssignableFrom(t); }
        public static int Id(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
        public static object Enum(Type t, int v) { return System.Enum.ToObject(t, v); }
        public static object Parse(Type t, string n) { return System.Enum.Parse(t, n); }
        public static Type Find(string n) { foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) { Type t = a.GetType(n, false); if (t != null) return t; } return null; }
    }
}
#endif
