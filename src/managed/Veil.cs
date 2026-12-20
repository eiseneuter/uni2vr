// Pictures that darken or frame the edge of the screen (vignette, diving mask, frost, scope). On a monitor they end where the screen ends;
// on the floating panel in VR they are a dark rectangle in the middle of the world. They are recognized by their picture, not by name.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

#if UNITY43
using RectTransform = UnityEngine.Transform;
#endif
namespace GUVR
{
    static class Veil
    {
        static readonly List<CanvasRenderer> found = new List<CanvasRenderer>(); static readonly Dictionary<string, float[]> known = new Dictionary<string, float[]>();
        static Type graphic, text; static bool searched; static PropertyInfo color, texture; static readonly HashSet<string> logged = new HashSet<string>(); static Texture2D cpu;

        // Every two seconds. Also looks at what is switched off or faded out at the moment, so nothing flashes up first. At most four new pictures are measured per call, each only once.
        public static void Scan()
        {
            Restore(); Again(); if (!Cfg.B("HideVeil", true)) return; Wrapped();
            if (!searched) { searched = true; graphic = Rig.FindType("UnityEngine.UI.Graphic"); text = Rig.FindType("UnityEngine.UI.Text"); if (graphic != null) { color = graphic.GetProperty("color"); texture = graphic.GetProperty("mainTexture"); } }
            if (graphic == null || color == null || texture == null) return; int fresh = 0;
            foreach (Canvas cv in UnityEngine.Object.FindObjectsOfType<Canvas>()) if (cv.isRootCanvas && cv.renderMode != RenderMode.WorldSpace) foreach (CanvasRenderer r in cv.GetComponentsInChildren<CanvasRenderer>(true))
            {
                RectTransform rt = r.transform as RectTransform; if (rt == null || !Covers(rt)) continue; Component g = r.GetComponent(graphic); if (g == null || (text != null && text.IsInstanceOfType(g))) continue;
                Texture tx = texture.GetValue(g, null) as Texture; Color own = (Color)color.GetValue(g, null); bool dark = Mathf.Max(own.r, Mathf.Max(own.g, own.b)) < .2f;
                bool plain = tx == null || (tx is Texture2D && (tx.width < 16 || tx.height < 16));   // a colour without a picture: on a monitor it tints the whole view, in VR only the board it is drawn on
                if ((dark && (tx == null || tx is Texture2D)) || plain) { Dim d = new Dim(); d.r = r; d.g = g; d.name = plain && !dark ? "tint over the whole view left out: " : null; dims.Add(d); continue; }
                Texture2D t = tx as Texture2D; if (t == null || t.width < 16 || t.height < 16) continue;   // plain colours dim the whole picture on purpose, video and 3D views are no Texture2D
                Rect part = new Rect(0, 0, 1, 1); PropertyInfo sp = Ty.Of(g).GetProperty("sprite"); Sprite s = sp == null ? null : sp.GetValue(g, null) as Sprite;
                if (s != null) try { Rect q = s.textureRect; part = new Rect(q.x / t.width, q.y / t.height, q.width / t.width, q.height / t.height); } catch (Exception) { continue; }
                string key = t.GetInstanceID() + " " + part.ToString("F3"); float[] m; if (!known.TryGetValue(key, out m)) { if (++fresh > 4) continue; m = known[key] = Measure(t, part); }
                Color c = (Color)color.GetValue(g, null); float edge = m[0], mid = m[1], lo = m[2], hi = m[3], bright = Mathf.Max(m[4] * c.r, Mathf.Max(m[5] * c.g, m[6] * c.b));
                bool veil = edge - mid > .25f || (bright < .2f && lo < .35f && hi > .6f && edge > .3f && edge > mid - .05f);
                if (logged.Add(key)) Native.guvr_log("picture over the whole panel: " + r.name + " (" + t.name + ") edge " + edge.ToString("F2") + " middle " + mid.ToString("F2") + " range " + lo.ToString("F2") + ".." + hi.ToString("F2") + " brightness " + bright.ToString("F2") + (veil ? " -> darkens the edges, hidden" : ""));
                if (veil) found.Add(r); else if (bright < .15f && (mid > .9f || lo > .5f)) { Dim d = new Dim(); d.r = r; d.g = g; d.tex = mid; dims.Add(d); }   // an evenly dark sheet tints the whole monitor picture, in VR it would be a dark board in front of the world
            }
            Apply();
        }
        // Screen effects built as small transparent objects around the camera (light streaks, frost, visors): on a monitor they frame the picture, in VR they hang in front of the nose and differ for each eye
        static bool Arms(SkinnedMeshRenderer s) { string n = s.name.ToLower(); foreach (Transform t in s.bones) if (t != null) n += " " + t.name.ToLower(); foreach (string k in new[] { "hand", "arm", "finger", "thumb", "wrist", "weapon", "gun", "glove", "spine" }) if (n.Contains(k)) return true; return false; }
        static readonly List<Renderer> wraps = new List<Renderer>();
        // effects that paint a picture over the camera image; they come back with the option
        static readonly List<Behaviour> painted = new List<Behaviour>(); public static void Off(Behaviour b) { b.enabled = false; if (!painted.Contains(b)) painted.Add(b); }
        public static void Again() { if (painted.Count == 0 || Cfg.B("HideVeil", true)) return; foreach (Behaviour b in painted) if (b != null) b.enabled = true; painted.Clear(); }
        static void Wrapped()
        {
            Camera c = Rig.I == null ? null : Rig.I.Main; if (c == null) return; Vector3 p = c.transform.position;
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.GetComponent<TextMesh>() != null || r.GetComponent<Collider>() != null) continue; Bounds b = r.bounds; float size = b.extents.magnitude, far = (b.center - p).magnitude; if (Cfg.B("Debug", false) && logged.Add("at " + r.name)) Native.guvr_log("on the camera: " + r.name + " " + Ty.Of(r).Name + " size " + size.ToString("F2") + " distance " + far.ToString("F2") + " in view " + (Quaternion.Inverse(c.transform.rotation) * (b.center - p)).ToString("F2") + " extents " + b.extents.ToString("F2") + (b.Contains(p) ? " around" : "") + " pivot " + c.transform.InverseTransformPoint(r.transform.position).ToString("F2") + (r.sharedMaterial == null ? "" : " q" + r.sharedMaterial.renderQueue + " " + r.sharedMaterial.shader.name)); if (size > 1.5f || size < .03f || far > .6f || size < far * .7f) continue;
                Vector3 side = Quaternion.Inverse(c.transform.rotation) * (b.center - p); float free = size * .35f; SkinnedMeshRenderer skin = r as SkinnedMeshRenderer; if (skin == null ? Mathf.Abs(side.x) > free || Mathf.Abs(side.y) > free : !b.Contains(p) || Arms(skin)) continue;   // weapons hang below the line of sight
                bool clear = false; foreach (Material m in r.sharedMaterials) { if (m == null) continue; clear = m.renderQueue >= 2900; if (!clear) break; } if (!clear) continue;
                r.enabled = false; wraps.Add(r); if (logged.Add("wrap " + r.name)) Native.guvr_log("effect around the camera hidden: " + r.name + " size " + size.ToString("F2") + " distance " + far.ToString("F2"));
            }
        }
        // A dark, half transparent sheet over the whole screen makes a menu readable on a monitor. In the room it is a black box, so it is left out. A solid one belongs to the picture (or is a fade) and stays.
        class Dim { public CanvasRenderer r; public Component g; public bool off; public float tex = 1; public string name; } static readonly List<Dim> dims = new List<Dim>(); static bool saidDim; static readonly HashSet<string> saidTint = new HashSet<string>();
        public static void Apply()
        {
            foreach (CanvasRenderer r in found) if (r != null) r.SetAlpha(0); foreach (Renderer r in wraps) if (r != null && r.enabled) r.enabled = false; foreach (Behaviour b in painted) if (b != null && b.enabled) b.enabled = false;
            foreach (Dim d in dims) { if (d.r == null || d.g == null) continue; float a = ((Color)color.GetValue(d.g, null)).a * d.tex; bool off = a > .02f && a < .97f; if (off) { d.r.SetAlpha(0); if (d.name != null && d.r.gameObject.activeInHierarchy && saidTint.Add(d.r.name)) Native.guvr_log(d.name + d.r.name + " " + ((Color)color.GetValue(d.g, null)).ToString()); else if (!saidDim && d.r.gameObject.activeInHierarchy) { saidDim = true; Native.guvr_log("dark sheet behind a menu left out: " + d.r.name); } } else if (d.off) d.r.SetAlpha(1); d.off = off; }
        }
        public static void Restore() { foreach (Renderer r in wraps) if (r != null) r.enabled = true; wraps.Clear(); foreach (Dim d in dims) if (d.off && d.r != null) d.r.SetAlpha(1); dims.Clear(); foreach (CanvasRenderer r in found) if (r != null) r.SetAlpha(1); found.Clear(); }
        static readonly Vector3[] w = new Vector3[4];
        static bool Covers(RectTransform r)
        {
            Canvas top = null; for (Transform t = r; t != null; t = t.parent) { Canvas c = t.GetComponent<Canvas>(); if (c != null) top = c; } RectTransform full = top == null ? null : top.transform as RectTransform; if (full == null || full == r || top.renderMode == RenderMode.WorldSpace) return false;
            Rect f = Live.Area(full); if (f.width < 1 || f.height < 1) return false; r.GetWorldCorners(w); Vector3 a = full.InverseTransformPoint(w[0]), b = full.InverseTransformPoint(w[2]); float x = .04f * f.width, y = .04f * f.height;
            return Mathf.Min(a.x, b.x) <= f.xMin + x && Mathf.Max(a.x, b.x) >= f.xMax - x && Mathf.Min(a.y, b.y) <= f.yMin + y && Mathf.Max(a.y, b.y) >= f.yMax - y;
        }
        // A picture that is laid over the camera image by an effect: how much darker is its edge than its middle (seen = colour times opacity when it is painted on top)
        public static bool DarkEdge(Texture2D t)
        {
            const int N = 32; RenderTexture rt = RenderTexture.GetTemporary(N, N, 0, RenderTextureFormat.ARGB32), old = RenderTexture.active; Texture2D c = new Texture2D(N, N, TextureFormat.ARGB32, false); float e = 0, m = 0, ea = 0, ma = 0; int ne = 0, nm = 0;
            try { Graphics.Blit(t, rt); RenderTexture.active = rt; c.ReadPixels(new Rect(0, 0, N, N), 0, 0); c.Apply(); } finally { RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt); }
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { Color p = c.GetPixel(x, y); float l = Mathf.Max(p.r, Mathf.Max(p.g, p.b)); if (x < 2 || y < 2 || x > N - 3 || y > N - 3) { e += l; ea += p.a; ne++; } else if (x > 10 && x < 21 && y > 10 && y < 21) { m += l; ma += p.a; nm++; } }
            UnityEngine.Object.Destroy(c); e /= ne; m /= nm; ea /= ne; ma /= nm; Native.guvr_log("picture over the camera image: " + t.name + " edge " + e.ToString("F2") + " opacity " + ea.ToString("F2") + ", middle " + m.ToString("F2") + " opacity " + ma.ToString("F2"));
            return m - e > .2f || (ea - ma > .25f && e < .3f);
        }
        // opacity at the edge, in the middle, lowest, highest; brightest colour channel values weighted with the opacity
        static float[] Measure(Texture2D t, Rect part)
        {
            const int N = 128; RenderTexture rt = RenderTexture.GetTemporary(N, N, 0, RenderTextureFormat.ARGB32), old = RenderTexture.active; float[] o = new float[7]; o[2] = 1; float ne = 0, nm = 0, sum = 0;
            try
            {
                Graphics.Blit(t, rt); RenderTexture.active = rt; if (cpu == null) cpu = new Texture2D(N, N, TextureFormat.ARGB32, false); cpu.ReadPixels(new Rect(0, 0, N, N), 0, 0); cpu.Apply();
                for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                {
                    Color c = cpu.GetPixelBilinear(part.x + part.width * (x + .5f) / 16, part.y + part.height * (y + .5f) / 16); bool e = x == 0 || y == 0 || x == 15 || y == 15, m = x > 4 && x < 11 && y > 4 && y < 11;
                    if (e) { o[0] += c.a; ne++; } if (m) { o[1] += c.a; nm++; } o[2] = Mathf.Min(o[2], c.a); o[3] = Mathf.Max(o[3], c.a); o[4] += c.r * c.a; o[5] += c.g * c.a; o[6] += c.b * c.a; sum += c.a;
                }
            }
            finally { RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt); }
            o[0] /= ne; o[1] /= nm; for (int i = 4; i < 7; i++) o[i] /= Mathf.Max(sum, .001f); return o;
        }
    }
}
