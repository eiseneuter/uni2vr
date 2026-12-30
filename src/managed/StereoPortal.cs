using UnityEngine;

namespace GUVR
{
    // Metres in Unity tracking space (+Z forward). The virtual camera sits at
    // the entry point. The window and its axes stay there until recenter.
    sealed class StereoPortal
    {
        public const float Width = 1.8f, Height = 1.0125f, Depth = 2f;
        public Vector3 Origin { get; private set; }
        public Quaternion Facing { get; private set; }
        public Vector3 Center { get { return Origin + Facing * Vector3.forward * Depth; } }

        public struct View
        {
            public Vector3 offset;
            public float distance;
            public Vector4 center, right, up;

            // Unity camera space looks down -Z. The bounds at the window
            // are +/- half the window size minus the eye's lateral offset.
            public Matrix4x4 Projection(float near, float far)
            {
                Matrix4x4 m = Matrix4x4.zero;
                m[0, 0] = 2 * distance / Width;
                m[1, 1] = 2 * distance / Height;
                m[0, 2] = -2 * offset.x / Width;
                m[1, 2] = -2 * offset.y / Height;
                m[2, 2] = -(far + near) / (far - near);
                m[2, 3] = -2 * far * near / (far - near);
                m[3, 2] = -1;
                return m;
            }
        }
        public readonly View[] eyes = new View[2];

        static bool Unit(Quaternion q)
        {
            float n = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            return n > .999f && n < 1.001f;
        }

        static bool Lens(float[] f, int i)
        {
            float w = f[i + 1] - f[i], h = f[i + 2] - f[i + 3];
            return w > .01f && w < 100 && h > .01f && h < 100;
        }

        public static bool Tracked(bool fresh, Vector3 l, Vector3 r, Quaternion a, Quaternion b, float[] f)
        {
            float separation = (r - l).sqrMagnitude;
            return fresh && l.sqrMagnitude < 1e8f && r.sqrMagnitude < 1e8f &&
                separation > .0001f && separation < .04f && Unit(a) && Unit(b) && Lens(f, 14) && Lens(f, 18);
        }

        public void Recenter(Vector3 head, Quaternion left, Quaternion right)
        {
            Vector3 forward = left * Vector3.forward + right * Vector3.forward;
            if (forward.x * forward.x + forward.z * forward.z < .01f)
                forward = (left * Vector3.up + right * Vector3.up) * (forward.y > 0 ? -1 : 1);
            Facing = Quaternion.Euler(0, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 0);
            Origin = head;
        }

        // The compositor interpolates these homogeneous coordinates before
        // dividing by W. Corners may straddle the eye's near plane.
        static Vector4 Clip(Vector3 p, float[] f, int i)
        {
            float l = f[i], r = f[i + 1], t = f[i + 2], b = f[i + 3];
            return new Vector4((2 * p.x - (r + l) * p.z) / (r - l),
                               (2 * p.y - (t + b) * p.z) / (t - b), 0, p.z);
        }

        bool Eye(Vector3 position, Quaternion rotation, float[] f, int i, out View view)
        {
            view = new View();
            view.offset = Quaternion.Inverse(Facing) * (position - Origin);
            view.distance = Depth - view.offset.z;
            if (!(view.distance > .05f)) return false;
            Quaternion inv = Quaternion.Inverse(rotation);
            view.center = Clip(inv * (Center - position), f, i);
            view.right = Clip(inv * (Facing * Vector3.right * Width), f, i);
            view.up = Clip(inv * (Facing * Vector3.up * Height), f, i);
            return true;
        }

        public bool Pair(Vector3 l, Vector3 r, Quaternion a, Quaternion b, float[] f)
        {
            View first, second;
            if (!Eye(l, a, f, 14, out first) || !Eye(r, b, f, 18, out second)) return false;
            eyes[0] = first;
            eyes[1] = second;
            return true;
        }

        // Game input uses a top-left origin, unlike the Unity eye textures.
        public bool Hit(Vector3 origin, Quaternion rotation, out Vector2 uv)
        {
            uv = Vector2.zero;
            Quaternion inv = Quaternion.Inverse(Facing);
            Vector3 p = inv * (origin - Center), d = inv * (rotation * Vector3.forward);
            if (!Unit(rotation) || !(p.z < 0 && d.z > .001f)) return false;
            Vector3 hit = p - d * (p.z / d.z);
            uv = new Vector2(.5f + hit.x / Width, .5f - hit.y / Height);
            return uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1;
        }
    }
}
