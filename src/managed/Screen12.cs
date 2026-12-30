using System;
using System.Reflection;
using UnityEngine;

namespace GUVR
{
    // Keep the two most recent window samples separate from the panel textures.
    // The cursor and hand-drawn cameras modify the latter on every VR frame.
    sealed class Screen12
    {
        readonly MethodInfo capture;
        readonly RenderTexture[] samples = new RenderTexture[2];
        int grounded = -1, ended = -1, captured = -2, phase, missed, width, height;
        bool paired;

        public Screen12()
        {
            Type t = Ty.Find("UnityEngine.ScreenCapture");
#if !IL2CPP
            // Mono may not have loaded the screenshot module yet.
            if (t == null) t = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule", false);
#endif
            if (t != null) capture = t.GetMethod("CaptureScreenshotIntoRenderTexture",
                BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(RenderTexture) }, null);
            if (capture == null) throw new NotSupportedException("ScreenCapture.CaptureScreenshotIntoRenderTexture unavailable");
        }

        static void Clear(RenderTexture target, int value)
        {
            RenderTexture.active = target;
            GL.Clear(false, true, new Color(value, value, value, 0));
        }

        // Unity can invoke willRenderCanvases repeatedly, including for our own cameras.
        public void Ground()
        {
            int frame = Time.frameCount;
            if (frame == grounded || frame == ended || Screen.width < 64 || Screen.height < 64) return;
            RenderTexture old = RenderTexture.active;
            try {
                Clear(null, phase);
                width = Screen.width;
                height = Screen.height;
                grounded = frame;
            }
            finally { RenderTexture.active = old; }
        }

        static bool Fits(RenderTexture t)
        {
            return t != null && t.IsCreated() && t.width == Screen.width && t.height == Screen.height;
        }

        // Called at WaitForEndOfFrame, even if the preceding VR ticket is still in flight.
        public void Capture()
        {
            int frame = Time.frameCount;
            if (frame == ended) return;
            ended = frame;
            paired = false;
            if (frame != grounded) {
                if (Screen.width >= 64 && Screen.height >= 64 && ++missed >= 3)
                    throw new NotSupportedException("no canvas callback before window capture");
                return;
            }
            RenderTexture old = RenderTexture.active;
            try {
                if (Screen.width != width || Screen.height != height) return;
                if (!Fits(samples[phase])) {
                    Release(phase);
                    RenderTexture t = samples[phase] = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                    t.hideFlags = HideFlags.HideAndDontSave;
                    t.Create();
                    if (!t.IsCreated()) throw new InvalidOperationException("window capture texture unavailable");
                }
                RenderTexture.active = null;
                capture.Invoke(null, new object[] { samples[phase] });
                paired = unchecked(frame - captured) == 1 && Fits(samples[phase ^ 1]);
                captured = frame;
                missed = 0;
                phase ^= 1;
            } finally {
                // Do not present alternating black and white backgrounds to the monitor.
                try { Clear(null, 0); }
                finally { RenderTexture.active = old; }
            }
        }

        public void Draw(RenderTexture black, RenderTexture white)
        {
            RenderTexture old = RenderTexture.active;
            bool srgb = Bare.SrgbWrite;
            try {
                if (!paired || ended != Time.frameCount || !Fits(samples[0]) || !Fits(samples[1])) {
                    // Transparent until both backgrounds have been captured at this size.
                    Clear(black, 0);
                    Clear(white, 1);
                    return;
                }
                Bare.SrgbWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Bare.Blit(samples[0], black);
                Bare.Blit(samples[1], white);
            } finally { Bare.SrgbWrite = srgb; RenderTexture.active = old; }
        }

        void Release(int i)
        {
            if (samples[i] == null) return;
            samples[i].Release();
            UnityEngine.Object.Destroy(samples[i]);
            samples[i] = null;
        }

        public void Release() { Release(0); Release(1); }
    }
}
