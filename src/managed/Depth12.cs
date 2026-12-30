using System;
using System.Reflection;
using UnityEngine;

namespace GUVR
{
    // Sample the attachment while Unity owns it. Only the provider-owned copy
    // crosses queues, together with color under Direct12's graphics fence.
    sealed class Depth12
    {
#if UNITY4
        internal static RenderTexture Stage(int token, int eye, RenderTexture source) { return null; }
        internal static void Reset() { }
#else
        struct Capture
        {
            public int token;
            public RenderTexture source;
            public IntPtr color, depth;
            public bool reversed;
        }
        static readonly Capture[] captures = new Capture[2];
        static Depth12 reader;
        static bool failed;
        readonly MethodInfo bind, uv;
        readonly object depth, point;
        readonly PropertyInfo filter;
        readonly RenderTextureFormat format;
        Material copy;
        RenderTexture stage;

        internal static void Witness(int token, int eye, RenderTexture source, IntPtr color, IntPtr depth, bool reversed)
        {
            captures[eye] = new Capture { token = token, source = source, color = color, depth = depth, reversed = reversed };
        }

        internal static void Reset()
        {
            Array.Clear(captures, 0, captures.Length);
            failed = false;
            if (reader == null) return;
            if (reader.stage != null) { reader.stage.Release(); UnityEngine.Object.Destroy(reader.stage); }
            if (reader.copy != null) UnityEngine.Object.Destroy(reader.copy);
            reader = null;
        }

        // Shared scratch image. Queue CopyTexture before calling Stage again.
        internal static RenderTexture Stage(int token, int eye, RenderTexture source)
        {
            if (failed || token == 0 || eye < 0 || eye > 1) return null;
            Capture c = captures[eye];
            if (c.token != token) return null;
            captures[eye] = new Capture();
            try
            {
                if (source == null || source != c.source || !source.IsCreated() || source.antiAliasing != 1 ||
                    source.GetNativeTexturePtr() != c.color || EyeDepth.Pointer(source) != c.depth) return null;
                RenderTexture previous = RenderTexture.active;
                bool srgb = Bare.SrgbWrite;
                try
                {
                    Bare.SrgbWrite = false;
                    if (reader == null)
                    {
                        reader = new Depth12();
                        reader.Probe(c.reversed);
                    }
                    if (reader.stage == null) reader.stage = reader.Output(source.width, source.height);
                    if (!reader.stage.IsCreated() || reader.stage.width != source.width || reader.stage.height != source.height)
                        return null;
                    reader.Draw(source, reader.stage);
                    return reader.stage;
                }
                finally { RenderTexture.active = previous; Bare.SrgbWrite = srgb; }
            }
            catch (Exception e)
            {
                failed = true;
                Native.guvr_log("D3D12 depth disabled: " + e.Message);
                return null;
            }
        }

        Depth12()
        {
            Type element = Ty.Find("UnityEngine.Rendering.RenderTextureSubElement");
            if (element == null) throw new NotSupportedException("RenderTextureSubElement");
            depth = Ty.Parse(element, "Depth");
            bind = Ty.Find("UnityEngine.Material").GetMethod("SetTexture", new Type[] {
                typeof(string), Ty.Find("UnityEngine.RenderTexture"), element });
            uv = Ty.Find("UnityEngine.GL").GetMethod("TexCoord2", new Type[] { typeof(float), typeof(float) });
            filter = Ty.Find("UnityEngine.Texture").GetProperty("filterMode");
            if (bind == null || uv == null || filter == null || !filter.CanRead || !filter.CanWrite)
                throw new NotSupportedException("depth sampling APIs");
            point = Ty.Parse(filter.PropertyType, "Point");
            format = (RenderTextureFormat)Convert.ToInt32(Ty.Parse(Ty.Find("UnityEngine.RenderTextureFormat"), "RFloat"));
        }

        RenderTexture Output(int w, int h)
        {
            RenderTexture t = new RenderTexture(w, h, 0, format);
            t.hideFlags = HideFlags.HideAndDontSave;
            if (t.Create() && t.format == format) return t;
            UnityEngine.Object.Destroy(t);
            throw new NotSupportedException("RFloat render target");
        }

        // A combined render texture blit reads color, even when its RenderBuffer
        // names depth. Explicitly bind the depth subelement, then draw 1:1.
        void Draw(RenderTexture source, RenderTexture destination)
        {
            object before = filter.GetValue(source, null);
            try
            {
                filter.SetValue(source, point, null);
                RenderTexture.active = destination;
                bind.Invoke(copy, new object[] { "_MainTex", source, depth });
                GL.PushMatrix();
                try
                {
                    GL.LoadPixelMatrix(0, 1, 0, 1);
                    if (!copy.SetPass(0)) throw new NotSupportedException("depth copy shader pass");
                    GL.Begin(GL.QUADS);
                    try
                    {
                        GL.Color(Color.white);
                        Corner(0, 0); Corner(0, 1); Corner(1, 1); Corner(1, 0);
                    }
                    finally { GL.End(); }
                }
                finally { GL.PopMatrix(); }
            }
            finally { filter.SetValue(source, before, null); }
        }

        void Corner(float x, float y)
        {
            uv.Invoke(null, new object[] { x, y });
            GL.Vertex(new Vector3(x, y, 0));
        }

        // Read only an 8x8 synthetic pattern once. Distinct depth values on
        // adjacent rows detect color substitution, inversion and precision loss.
        void Probe(bool reversed)
        {
            Type gl = Ty.Find("UnityEngine.GL");
            MethodInfo clear = gl.GetMethod("Clear", new Type[] { typeof(bool), typeof(bool), typeof(Color), typeof(float) });
            MethodInfo viewport = gl.GetMethod("Viewport", new Type[] { typeof(Rect) });
            if (clear == null || viewport == null) throw new NotSupportedException("depth probe APIs");
            TextureFormat raw = (TextureFormat)Convert.ToInt32(Ty.Parse(Ty.Find("UnityEngine.TextureFormat"), "RFloat"));
            RenderTexture src = new RenderTexture(8, 8, 24, RenderTextureFormat.ARGB32), dst = null;
            Texture2D sample = null;
            try
            {
                if (!src.Create()) throw new NotSupportedException("depth probe source");
                dst = Output(8, 8);
                sample = new Texture2D(8, 8, raw, false);
                const float upper = .1234567f, lower = .694321f;
                RenderTexture.active = src;
                clear.Invoke(null, new object[] { true, true, Color.black, upper });
                viewport.Invoke(null, new object[] { new Rect(0, 0, 8, 4) });
                try { clear.Invoke(null, new object[] { true, true, Color.white, lower }); }
                finally { viewport.Invoke(null, new object[] { new Rect(0, 0, 8, 8) }); }
                foreach (string name in new string[] { "Hidden/BlitCopy", "Unlit/Texture" })
                {
                    Shader shader = Shader.Find(name);
                    if (shader == null || !shader.isSupported) continue;
                    copy = new Material(shader);
                    copy.hideFlags = HideFlags.HideAndDontSave;
                    Draw(src, dst);
                    sample.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
                    if (Mathf.Abs(sample.GetPixel(2, 3).r - (reversed ? 1 - lower : lower)) < .000001f &&
                        Mathf.Abs(sample.GetPixel(5, 4).r - (reversed ? 1 - upper : upper)) < .000001f)
                    {
                        Native.guvr_log("D3D12 raw eye depth verified with " + name);
                        return;
                    }
                    UnityEngine.Object.Destroy(copy);
                    copy = null;
                }
                throw new NotSupportedException("raw eye depth probe failed");
            }
            finally
            {
                RenderTexture.active = null;
                UnityEngine.Object.Destroy(src);
                if (dst != null) UnityEngine.Object.Destroy(dst);
                if (sample != null) UnityEngine.Object.Destroy(sample);
            }
        }
#endif
    }
}
