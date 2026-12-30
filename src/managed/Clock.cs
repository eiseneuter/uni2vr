#if !UNITY43 && !IL2CPP
// The game's clock as GUVR reads it. Some studios changed their engine: ReCore's Unity 5.4 counts time, unscaledTime, fixedTime and timeSinceLevelLoad
// in double instead of float, and a call compiled for float is "not found" there in every frame. The getters are bound once, to whatever the engine has.
using System;
using System.Reflection;

namespace GUVR
{
    static class Time
    {
        static Func<float> Bind(string name)
        {
            PropertyInfo p = typeof(UnityEngine.Time).GetProperty(name, BindingFlags.Static | BindingFlags.Public); MethodInfo g = p == null ? null : p.GetGetMethod();
            if (g == null) return delegate { return 0f; };
            if (p.PropertyType == typeof(float)) return (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), g);
            if (p.PropertyType == typeof(double)) { Func<double> d = (Func<double>)Delegate.CreateDelegate(typeof(Func<double>), g); Native.guvr_log("the engine counts Time." + name + " in double"); return delegate { return (float)d(); }; }
            return delegate { return Plain.Number(g.Invoke(null, null)); };
        }
        static readonly Func<float> unscaled = Bind("unscaledTime"), game = Bind("time"), fix = Bind("fixedTime");
        static readonly Func<float> level = Bind("timeSinceLevelLoad");
        public static float timeSinceLevelLoad { get { return level(); } }
        public static float unscaledTime { get { return unscaled(); } }
        public static float time { get { return game(); } }
        public static float fixedTime { get { return fix(); } }
        public static float unscaledDeltaTime { get { return UnityEngine.Time.unscaledDeltaTime; } }
        public static float deltaTime { get { return UnityEngine.Time.deltaTime; } }
        public static float fixedDeltaTime { get { return UnityEngine.Time.fixedDeltaTime; } }
        public static float realtimeSinceStartup { get { return UnityEngine.Time.realtimeSinceStartup; } }
        public static int frameCount { get { return UnityEngine.Time.frameCount; } }
        public static float timeScale { get { return UnityEngine.Time.timeScale; } set { UnityEngine.Time.timeScale = value; } }
        // may be stripped from the game's C#, and Unity's native side of it as well (Golden Light): then it is 0 and stays so
        static bool noCapture;
        public static int captureFramerate { get { if (!noCapture) try { return Cap0(); } catch (MissingMethodException) { noCapture = true; } return 0; } set { if (!noCapture) try { Cap0(value); } catch (MissingMethodException) { noCapture = true; } } }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] static int Cap0() { return UnityEngine.Time.captureFramerate; }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] static void Cap0(int v) { UnityEngine.Time.captureFramerate = v; }
    }
}
#endif
