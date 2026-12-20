// Unity's Mathf is plain C#, and games that strip their code keep only what they use themselves (Golden Light has no Asin and no DeltaAngle).
// Inside GUVR this one is found first, so GUVR needs nothing of Unity's. Of .NET only what Unity itself needs: Sqrt, Exp, Floor, the angles.
using System;

namespace GUVR
{
    static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI;
        public static float Abs(float v) { return v < 0 ? -v : v; }
        public static int Abs(int v) { return v < 0 ? -v : v; }
        public static float Max(float a, float b) { return a > b ? a : b; }
        public static int Max(int a, int b) { return a > b ? a : b; }
        public static float Max(params float[] v) { float m = v[0]; for (int i = 1; i < v.Length; i++) if (v[i] > m) m = v[i]; return m; }
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static int Min(int a, int b) { return a < b ? a : b; }
        public static float Min(params float[] v) { float m = v[0]; for (int i = 1; i < v.Length; i++) if (v[i] < m) m = v[i]; return m; }
        public static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }
        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
        public static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * Clamp01(t); }
        public static float Repeat(float t, float length) { return Clamp(t - (float)Math.Floor(t / length) * length, 0f, length); }
        public static float DeltaAngle(float current, float target) { float d = Repeat(target - current, 360f); if (d > 180f) d -= 360f; return d; }
        public static float Sign(float v) { return v >= 0f ? 1f : -1f; }
        public static float Sqrt(float v) { return (float)Math.Sqrt(v); }
        public static float Pow(float v, float p) { return p == 0 ? 1 : v <= 0 ? 0 : (float)Math.Exp(p * Ln(v)); }   // only for positive v, as GUVR uses it
        // Math.Log may be stripped as well: halve or double into 0.5..1, then the series of 2 artanh((m-1)/(m+1))
        static double Ln(double x) { int k = 0; while (x > 1) { x *= .5; k++; } while (x < .5) { x *= 2; k--; } double y = (x - 1) / (x + 1), y2 = y * y, t = y, sum = 0; for (int i = 1; i < 40; i += 2) { sum += t / i; t *= y2; } return 2 * sum + k * 0.69314718055994531; }
        public static float Exp(float v) { return (float)Math.Exp(v); }
        public static float Sin(float v) { return (float)Math.Sin(v); }
        public static float Cos(float v) { return (float)Math.Cos(v); }
        public static float Tan(float v) { return (float)Math.Tan(v); }
        public static float Asin(float v) { v = Clamp(v, -1, 1); return (float)Math.Atan2(v, Math.Sqrt(1.0 - v * v)); }
        public static float Atan(float v) { return (float)Math.Atan(v); }
        public static float Atan2(float y, float x) { return (float)Math.Atan2(y, x); }
        public static float Round(float v) { return (float)Math.Floor(v + .5); }
        public static int RoundToInt(float v) { return (int)Math.Floor(v + .5); }
    }

    // Bounds.Contains and Intersects are plain C# too, and may be missing as well
    static class Box
    {
        public static bool Contains(UnityEngine.Bounds b, UnityEngine.Vector3 p) { UnityEngine.Vector3 lo = b.min, hi = b.max; return p.x >= lo.x && p.x <= hi.x && p.y >= lo.y && p.y <= hi.y && p.z >= lo.z && p.z <= hi.z; }
        public static bool Meet(UnityEngine.Bounds a, UnityEngine.Bounds b) { UnityEngine.Vector3 l1 = a.min, h1 = a.max, l2 = b.min, h2 = b.max; return l1.x <= h2.x && h1.x >= l2.x && l1.y <= h2.y && h1.y >= l2.y && l1.z <= h2.z && h1.z >= l2.z; }
    }
}
