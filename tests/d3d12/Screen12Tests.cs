// Script Unity's frame callbacks. A marker value stands for a window with UI drawn over the ground.
using System;
using GUVR;
using UnityEngine;

namespace UnityEngine
{
    enum RenderTextureFormat { ARGB32 }
    enum HideFlags { HideAndDontSave }
    enum ColorSpace { Gamma, Linear }
    static class QualitySettings { public static ColorSpace activeColorSpace = ColorSpace.Linear; }
    static class Screen { public static int width = 800, height = 600; }
    static class Time { public static int frameCount; }
    struct Color {
        public readonly float r;
        public Color(float r, float g, float b, float a) { this.r = r; }
    }
    class Object { public static void Destroy(RenderTexture t) { if (t.IsCreated()) throw new Exception("still live"); } }
    class RenderTexture : Object
    {
        public static RenderTexture active;
        public static int live;
        public HideFlags hideFlags;
        public int width, height, value;
        bool created;
        public RenderTexture(int w, int h, int d, RenderTextureFormat format) { width = w; height = h; }
        public void Create() { created = true; ++live; }
        public bool IsCreated() { return created; }
        public void Release() { created = false; --live; }
    }
    static class GL {
        public static int window;
        public static void Clear(bool depth, bool color, Color c) {
            if (RenderTexture.active == null) window = (int)c.r;
            else RenderTexture.active.value = (int)c.r;
        }
    }
    static class ScreenCapture {
        public static int calls;
        public static bool fail;
        public static void CaptureScreenshotIntoRenderTexture(RenderTexture target) {
            if (fail || RenderTexture.active != null || !target.IsCreated()) throw new Exception("capture failed");
            ++calls;
            target.value = GL.window;
        }
    }
}

namespace GUVR
{
    static class Ty {
        public static bool stripped;
        public static Type Find(string name) { return stripped ? null : typeof(ScreenCapture); }
    }
    static class Bare {
        public static bool SrgbWrite;
        public static void Blit(RenderTexture sample, RenderTexture target) {
            if (!SrgbWrite || !sample.IsCreated()) throw new Exception("invalid blit");
            RenderTexture.active = target;
            target.value = sample.value;
        }
    }
}

class Screen12Tests
{
    static void Check(bool ok) { if (!ok) throw new Exception("screen capture assertion failed"); }
    static void Main()
    {
        Ty.stripped = true;
        try { new Screen12(); throw new Exception("accepted missing API"); }
        catch (NotSupportedException) {}
        Ty.stripped = false;
        Screen12 screen = new Screen12();
        var black = new RenderTexture(800, 600, 24, RenderTextureFormat.ARGB32);
        var white = new RenderTexture(800, 600, 24, RenderTextureFormat.ARGB32);
        RenderTexture.active = white;
        Action<int> sample = delegate(int expected) {
            ++Time.frameCount;
            screen.Ground();
            Check(GL.window == expected && RenderTexture.active == white);
            GL.window += 10 * Time.frameCount;
            screen.Ground(); // another canvas callback must leave the UI intact
            int before = ScreenCapture.calls;
            screen.Capture();
            screen.Capture();
            screen.Ground();
            Check(ScreenCapture.calls == before + 1 && GL.window == 0 && RenderTexture.active == white);
        };
        sample(0);
        screen.Draw(black, white);
        Check(black.value == 0 && white.value == 1);
        sample(1);
        screen.Draw(black, white);
        Check(black.value == 10 && white.value == 21 && RenderTexture.active == white && !Bare.SrgbWrite);
        white.value = 99; // cursor drawn on the panel cannot leak into a saved sample
        sample(0);
        screen.Draw(black, white);
        Check(black.value == 30 && white.value == 21);
        Screen.width = 1024;
        sample(1);
        screen.Draw(black, white);
        Check(black.value == 0 && white.value == 1);
        sample(0); // a skipped VR ticket still collects both phases
        sample(1);
        screen.Draw(black, white);
        Check(black.value == 50 && white.value == 61 && RenderTexture.live == 2);
        ++Time.frameCount;
        screen.Capture(); // no ground for this frame
        sample(0);
        screen.Draw(black, white);
        Check(black.value == 0 && white.value == 1);
        ++Time.frameCount;
        screen.Ground();
        ScreenCapture.fail = true;
        try { screen.Capture(); throw new Exception("capture failure ignored"); }
        catch (System.Reflection.TargetInvocationException) {}
        Check(GL.window == 0 && RenderTexture.active == white);
        screen.Release();
        Check(RenderTexture.live == 0);
        screen = new Screen12();
        try {
            for (int i = 0; i < 3; ++i) { ++Time.frameCount; screen.Capture(); }
            throw new Exception("missing canvas callbacks ignored");
        } catch (NotSupportedException) {}
        Console.WriteLine("D3D12 managed screen capture tests passed");
    }
}
