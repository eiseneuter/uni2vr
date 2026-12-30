// Optional direct depth from the same Unity render pass as the submitted color.
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace GUVR
{
    sealed class EyeDepth
    {
        public bool recentered;
#if UNITY4
        public static void Enable()
        {
            if (Cfg.B("SubmitDepth", false)) Native.guvr_log("Depth and SpaceWarp are unavailable on Unity 4");
        }
        public void Begin(int slot, bool reticle, bool laser) { }
        public void BeforeRender(Camera c) { }
        public void Render(Camera c, RenderTexture target, IntPtr color, int eye, float[] f, Matrix4x4 projection, float scale) { Bare.Render(c); }
#else
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct Id { public ulong generation, pair; }
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct Pose { public float qx, qy, qz, qw, x, y, z; }
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)] static extern void guvr_space_warp_enable();
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)] static extern void guvr_space_warp_pose(int token, int eye, int camera, ref Pose world);
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct Eye
        {
            public int size, version;
            public Id id;
            public int eye, width, height, reversed;
            public float nearZ, farZ, metresPerUnit, left, right, up, down;
            public IntPtr color, resource;
        }
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)] static extern void guvr_depth_enable();
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)] static extern int guvr_depth_ticket(int slot, out Id id, int recentered);
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)] static extern void guvr_depth_eye(int slot, ref Eye e);

#if IL2CPP
        // Require actual managed methods. Missing metadata must not be treated as a false reversed-Z flag.
        static readonly Fn buffer = new Fn("RenderTexture", "GetNativeDepthBufferPtr", 0, "-"),
            reversed = new Fn("SystemInfo", "get_usesReversedZBuffer", 0, "-"),
            commands = new Fn("Camera", "get_commandBufferCount", 0, "-"),
            view = new Fn("Camera", "get_worldToCameraMatrix", 0, "-");
        static bool Available() { return buffer.Managed && reversed.Managed && commands.Managed && view.Managed; }
        internal static IntPtr Pointer(RenderTexture t) { return buffer.P(t); }
        static bool Reversed() { return reversed.B(); }
        static int Commands(Camera c) { return commands.I(c); }
        static Matrix4x4 View(Camera c) { return view.S<Matrix4x4>(c); }
#else
        static readonly MethodInfo buffer = typeof(RenderTexture).GetMethod("GetNativeDepthBufferPtr", Type.EmptyTypes);
        static readonly PropertyInfo reversed = typeof(SystemInfo).GetProperty("usesReversedZBuffer"),
            commands = typeof(Camera).GetProperty("commandBufferCount");
        static bool Available() { return buffer != null && buffer.ReturnType == typeof(IntPtr) && reversed != null && commands != null; }
        internal static IntPtr Pointer(RenderTexture t) { return (IntPtr)buffer.Invoke(t, null); }
        static bool Reversed() { return (bool)reversed.GetValue(null, null); }
        static int Commands(Camera c) { return (int)commands.GetValue(c, null); }
        static Matrix4x4 View(Camera c) { return c.worldToCameraMatrix; }
#endif
        static readonly PropertyInfo hdr = typeof(Camera).GetProperty("allowHDR") ?? typeof(Camera).GetProperty("hdr");
        static bool enabled;
        static void Disable(Exception e) { enabled = false; Native.guvr_log("eye depth unavailable: " + e.Message); }

        public static void Enable()
        {
            if (!Cfg.B("SubmitDepth", false)) return;
            if (!Entry.Dx11 && Entry.D3D12 == null) { Native.guvr_log("Depth and SpaceWarp require Direct3D 11 or 12"); return; }
            try
            {
                if (hdr == null || !Available() || Marshal.SizeOf(typeof(Eye)) != (IntPtr.Size == 8 ? 84 : 76))
                {
                    Native.guvr_log("Depth and SpaceWarp unavailable. Unity camera or depth metadata is missing");
                    return;
                }
                guvr_depth_enable();
                enabled = true;
                if (Cfg.B("ExperimentalSpaceWarp", false)) guvr_space_warp_enable();
            }
            catch (Exception e) { Disable(e); }
        }

        Eye data;
        Camera current;
        RenderTexture texture;
        Matrix4x4 expected, expectedView;
        int token;
        bool active, witnessed, motion;
        public void Begin(int slot, bool reticle, bool laser)
        {
            token = slot;
            active = false;
            if (!enabled || reticle || laser) return;
            try
            {
                int capture = guvr_depth_ticket(slot, out data.id, recentered ? 1 : 0);
                active = capture != 0 && !Quality.OwnPipeline;
                motion = capture == 2;
                recentered = false;
            }
            catch (Exception e) { Disable(e); }
        }

        // The only command buffers allowed in a direct depth draw are
        // the provider's own shading-rate setup and restore on this camera.
        internal interface Scene {
            void Render(Camera camera, RenderTexture target, int token, int eye);
            int Owned(Camera camera);
        }
        internal Scene scene { get; set; }
        void Draw(Camera c, RenderTexture target, int eye)
        {
            if (scene != null) scene.Render(c, target, token, eye);
            else Bare.Render(c);
        }
        bool Direct(Camera c)
        {
            if (c.orthographic || c.actualRenderingPath != RenderingPath.Forward || Commands(c) != (scene == null ? 0 : scene.Owned(c)) ||
                (bool)hdr.GetValue(c, null)) return false;
            // An image effect can redirect the camera through a temporary color/depth pair.
            const BindingFlags methods = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (MonoBehaviour b in c.GetComponents<MonoBehaviour>())
            {
                if (b == null || !b.enabled) continue;
                for (Type t = Ty.Of(b); t != null && t.FullName != "UnityEngine.MonoBehaviour"; t = t.BaseType)
                    if (t.GetMethod("OnRenderImage", methods) != null) return false;
            }
            return true;
        }

        bool Matches(Camera c)
        {
            Rect r = c.rect;
            if (c.targetTexture != texture || r.x != 0 || r.y != 0 || r.width != 1 || r.height != 1 ||
                c.nearClipPlane != data.nearZ || c.farClipPlane != data.farZ || !Direct(c)) return false;
            Matrix4x4 p = c.projectionMatrix, v = View(c);
            for (int n = 0; n < 16; ++n)
                if (p[n] != expected[n] || !(Mathf.Abs(v[n] - expectedView[n]) < .001f)) return false;
            return true;
        }

        public void BeforeRender(Camera c)
        {
            if (!active || current == null || c != current) return;
            try { witnessed = Matches(c); }
            catch (Exception e) { active = false; Disable(e); }
        }

        public void Render(Camera c, RenderTexture target, IntPtr color, int eye, float[] f, Matrix4x4 projection, float scale)
        {
            if (!active) { Draw(c, target, eye); return; }
            try
            {
                int o = 14 + 4 * eye;
                data.size = Marshal.SizeOf(typeof(Eye)); data.version = 1;
                data.eye = eye; data.color = color; data.width = target.width; data.height = target.height;
                data.nearZ = c.nearClipPlane; data.farZ = c.farClipPlane; data.metresPerUnit = 1 / scale;
                data.left = f[o]; data.right = f[o + 1]; data.up = f[o + 2]; data.down = f[o + 3];
                texture = target; expected = projection;
                expectedView = Matrix4x4.TRS(c.transform.position, c.transform.rotation, new Vector3(1, 1, -1)).inverse;
                witnessed = false; current = c;
            }
            catch (Exception e) { active = false; Disable(e); }
            try { Draw(c, target, eye); }
            finally { current = null; }
            if (!active || !witnessed) return;
            try
            {
                if (!Matches(c) || !target.IsCreated() || target.antiAliasing != 1 || target.depth <= 0 ||
                    target.GetNativeTexturePtr() != color) return;
                data.reversed = Reversed() ? 1 : 0;
                data.resource = Pointer(target);
                if (data.resource == IntPtr.Zero || data.resource == color) return;
                guvr_depth_eye(token, ref data);
                if (Entry.D3D12 != null) Depth12.Witness(token, eye, target, color, data.resource, data.reversed != 0);
                if (motion)
                {
                    // Handedness and units match the native OpenXR eye poses.
                    Vector3 p = c.transform.position;
                    Quaternion q = c.transform.rotation;
                    Pose pose = new Pose { qx = -q.x, qy = -q.y, qz = q.z, qw = q.w, x = p.x / scale, y = p.y / scale, z = -p.z / scale };
                    guvr_space_warp_pose(token, eye, c.GetInstanceID(), ref pose);
                }
            }
            catch (Exception e) { active = false; Disable(e); }
        }
#endif
    }
}
