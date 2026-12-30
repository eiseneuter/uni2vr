// Script Unity calls around the production EyeDepth and its real P/Invoke boundary.
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace UnityEngine
{
    class MonoBehaviour { public bool enabled = true; }
    class Effect : MonoBehaviour { void OnRenderImage() { } }
    enum RenderingPath { Forward, Deferred }
    struct Rect { public float x, y, width, height; }
    struct Vector3 { public float x,y,z; public Vector3(int x, int y, int z) { this.x=x; this.y=y; this.z=z; } }
    struct Quaternion { public float x,y,z,w; }
    struct Matrix4x4
    {
        public float first;
        public float this[int i] { get { return i == 0 ? first : 0; } }
        public Matrix4x4 inverse { get { return this; } }
        public static Matrix4x4 TRS(Vector3 p, Quaternion r, Vector3 s) { return new Matrix4x4(); }
    }
    class Transform { public Vector3 position = new Vector3(2,4,6); public Quaternion rotation = new Quaternion { y=.6f, w=.8f }; }
    static class Mathf { public static float Abs(float n) { return Math.Abs(n); } }
    static class SystemInfo { public static bool usesReversedZBuffer { get { return true; } } }
    class RenderTexture
    {
        public int width = 64, height = 48, antiAliasing = 1, depth = 24;
        public bool IsCreated() { return true; }
        public IntPtr GetNativeTexturePtr() { return new IntPtr(12); }
        public IntPtr GetNativeDepthBufferPtr() { return new IntPtr(22); }
    }
    class Camera
    {
        public int GetInstanceID() { return 123; }
        public RenderTexture targetTexture = new RenderTexture();
        public Matrix4x4 projectionMatrix, worldToCameraMatrix;
        public Transform transform = new Transform();
        public int commandBufferCount { get; set; }
        public bool allowHDR { get; set; }
        public bool orthographic, effect;
        public float nearClipPlane = .25f, farClipPlane = 200;
        public RenderingPath actualRenderingPath = RenderingPath.Forward;
        public Rect rect = new Rect { width = 1, height = 1 };
        public MonoBehaviour[] GetComponents<T>() { return effect ? new MonoBehaviour[] { new Effect() } : new MonoBehaviour[0]; }
    }
}

namespace GUVR
{
    static class Native { public static void guvr_log(string msg) { throw new Exception(msg); } }
    static class Cfg
    {
        public static bool optIn, warp;
        public static bool B(string key, bool value) { return key == "SubmitDepth" && optIn || key == "ExperimentalSpaceWarp" && warp || value; }
    }
    static class Entry { public static bool Dx11 = true; public static object D3D12; }
    static class Depth12
    {
        public static int witnesses;
        public static void Witness(int token, int eye, RenderTexture source, IntPtr color, IntPtr depth, bool reversed)
        {
            if (token != 267 || eye != 1 || color != source.GetNativeTexturePtr() ||
                depth != source.GetNativeDepthBufferPtr() || !reversed) throw new Exception("bad D3D12 witness");
            ++witnesses;
        }
    }
    static class Ty { public static Type Of(object o) { return o.GetType(); } }
    static class Quality { public static bool OwnPipeline; }
    sealed class Shading : EyeDepth.Scene
    {
        Camera current;
        public int Owned(Camera c) { return c == current ? 2 : 0; }
        public void Render(Camera c, RenderTexture t, int token, int eye) {
            current = c;
            c.commandBufferCount += 2;
            try { Bare.Render(c); }
            finally { current = null; c.commandBufferCount -= 2; }
        }
    }
    static class Bare
    {
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)] static extern int test_captures();
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)] static extern int test_poses();
        static EyeDepth pass = new EyeDepth();
        static int renders;
        static bool witness = true, change;
        public static void Render(Camera c)
        {
            ++renders;
            if (witness) pass.BeforeRender(c);
            if (change) c.nearClipPlane = 1;
        }
        static void Run(Camera c, int expected, int token = 267, bool reticle = false, bool laser = false)
        {
            float[] f = new float[23]; f[18] = f[21] = -1; f[19] = f[20] = 1;
            int before = renders;
            pass.Begin(token, reticle, laser);
            pass.Render(c, c.targetTexture, new IntPtr(12), 1, f, new Matrix4x4(), 2);
            if (renders != before + 1 || test_captures() != expected) throw new Exception("depth capture mismatch");
        }
        static void Main()
        {
            EyeDepth.Enable();
            Run(new Camera(), 0);
            Cfg.optIn = true;
            EyeDepth.Enable();
            Run(new Camera(), 0, 3);
            Run(new Camera(), 1);
            Run(new Camera { effect = true }, 1);
            Run(new Camera { orthographic = true }, 1);
            Run(new Camera { allowHDR = true }, 1);
            Run(new Camera { commandBufferCount = 1 }, 1);
            Run(new Camera { rect = new Rect { width = .5f, height = 1 } }, 1);
            Run(new Camera { projectionMatrix = new Matrix4x4 { first = 1 } }, 1);
            Run(new Camera { targetTexture = new RenderTexture { antiAliasing = 4 } }, 1);
            Quality.OwnPipeline = true; Run(new Camera(), 1); Quality.OwnPipeline = false;
            witness = false; Run(new Camera(), 1); witness = true;
            change = true; Run(new Camera(), 1); change = false;
            Run(new Camera(), 1, reticle: true);
            Run(new Camera(), 1, laser: true);
            Run(new Camera(), 1, reticle: true, laser: true);
            Run(new Camera(), 2);
            if (test_poses() != 0) throw new Exception("motion enabled by default");
            Cfg.warp = true; EyeDepth.Enable();
            Run(new Camera(), 1);
            Run(new Camera { allowHDR = true }, 1);
            if (test_poses() != 1) throw new Exception("motion pose mismatch");
            if (Depth12.witnesses != 0) throw new Exception("D3D11 routed to D3D12");
            Entry.Dx11 = false; Entry.D3D12 = new object();
            EyeDepth.Enable();
            Run(new Camera(), 1);
            Run(new Camera { targetTexture = new RenderTexture { antiAliasing = 4 } }, 1);
            Run(new Camera(), 1, reticle: true);
            if (Depth12.witnesses != 1 || test_poses() != 2) throw new Exception("D3D12 depth capture mismatch");
            pass.scene = new Shading();
            Run(new Camera(), 2);
            Run(new Camera { commandBufferCount = 1 }, 2);
            if (Depth12.witnesses != 2) throw new Exception("VRS depth command ownership");
            Console.WriteLine("depth: managed capture and " + IntPtr.Size * 8 + "-bit ABI passed");
        }
    }
}
