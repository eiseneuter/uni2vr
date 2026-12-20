// Unity 4 games run on Direct3D 9, GUVR needs 11. Some of their own shaders were never compiled for it: Unity then draws foliage black and clouds as solid sheets.
// Unity names those shaders in its log file; materials that use them get the closest standard shader of the game (in memory only).
#if UNITY4
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GUVR
{
    static class ShaderRescue
    {
        static readonly Dictionary<string, bool> broken = new Dictionary<string, bool>(); static readonly Dictionary<int, bool> done = new Dictionary<int, bool>(); static readonly Dictionary<string, bool> told = new Dictionary<string, bool>(); static long at; static float next;
        // Unity's own shaders name a fallback on purpose
        static readonly string[] own = { "Hidden/", "Reflective/", "Particles/", "Nature/", "FX/", "Mobile/", "Legacy Shaders/", "Self-Illumin/", "Lightmapped/", "VertexLit", "Diffuse", "Bumped", "Specular", "Parallax", "Decal", "RenderFX/", "Sprites/", "GUI/", "UI/", "FallbackDiffuse", "Unlit/", "Transparent/Diffuse", "Transparent/Bumped", "Transparent/Specular", "Transparent/VertexLit", "Transparent/Cutout/Diffuse", "Transparent/Cutout/Bumped", "Transparent/Cutout/VertexLit", "Transparent/Cutout/Soft" };
        static void ReadLog()
        {
            string f = Path.Combine(Application.dataPath, "output_log.txt"); if (!File.Exists(f)) return;
            using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (s.Length < at) at = 0; if (s.Length == at) return; s.Seek(at, SeekOrigin.Begin); byte[] b = new byte[Math.Min(s.Length - at, 4 << 20)]; int n = s.Read(b, 0, b.Length), last = Array.LastIndexOf(b, (byte)10, Math.Max(0, n - 1)); if (last < 0) { if (n == 4 << 20) at += n; return; } at += last + 1;
                foreach (string l in System.Text.Encoding.UTF8.GetString(b, 0, last).Split('\n'))
                {
                    const string k = "Shader Unsupported: '"; int i = l.IndexOf(k); if (i < 0) continue; i += k.Length; int e = l.IndexOf("' - ", i); if (e < 0) continue; string name = l.Substring(i, e - i); if (l.IndexOf("Setting to default shader", e) > 0) dead[name] = true;
                    bool skip = false; foreach (string o in own) if (name.StartsWith(o)) skip = true; if (!skip) broken[name] = true;
                }
            }
        }
        // Image effects whose shader Unity replaced by the magenta default one would paint over the whole picture
        static readonly Dictionary<string, bool> dead = new Dictionary<string, bool>();
        public static string Dead(MonoBehaviour b)
        {
            if (dead.Count == 0 || !Cfg.B("ShaderRescue", true)) return null; const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
            bool image = false; string found = null;
            for (Type t = Ty.Of(b); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                if (t.GetMethod("OnRenderImage", all) != null) image = true;
                foreach (System.Reflection.FieldInfo f in t.GetFields(all))
                {
                    Shader s = null; if (f.FieldType == typeof(Shader)) s = f.GetValue(b) as Shader; else if (f.FieldType == typeof(Material)) { Material m = f.GetValue(b) as Material; if (m != null) s = m.shader; }
                    if (s != null && dead.ContainsKey(s.name)) found = s.name;
                }
                foreach (string d in dead.Keys) if (d.Substring(d.LastIndexOf('/') + 1) == t.Name) found = d;
            }
            return image ? found : null;
        }
        static Shader First(params string[] names) { foreach (string n in names) { Shader s = Shader.Find(n); if (s != null && s.isSupported) return s; } return null; }
        static Shader Pick(Renderer r, Material m)
        {
            string n = m.shader.name.ToLower(); bool bump = m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null;
            if (r is ParticleSystemRenderer || Ty.Of(r).Name == "ParticleRenderer") return First(n.Contains("add") ? "Particles/Additive" : "Particles/Alpha Blended", "Particles/Alpha Blended", "Particles/Alpha Blended Premultiply", "Transparent/Diffuse", "Sprites/Default");
            if (m.renderQueue >= 3000) return bump ? First("Transparent/Bumped Diffuse", "Transparent/Diffuse") : First("Transparent/Diffuse");
            if (m.HasProperty("_Cutoff") || m.renderQueue == 2450) return bump ? First("Transparent/Cutout/Bumped Diffuse", "Transparent/Cutout/Diffuse", "Transparent/Cutout/VertexLit") : First("Transparent/Cutout/Diffuse", "Transparent/Cutout/VertexLit");
            return bump ? First("Bumped Diffuse", "Diffuse") : First("Diffuse");
        }
        // Beams of light, glow and hot air: no ordinary shader looks right, as solid shapes they would block the view. Also the ones still switched off, like the lamp in the pocket.
        static bool Beam(string n) { n = n.ToLower(); return n.Contains("glow") || n.Contains("distort") || n.Contains("haze") || (n.Contains("light") && (n.Contains("vol") || n.Contains("beam") || n.Contains("shaft") || n.Contains("cone"))); }
        static int sweptLevel = -1, sweptBroken;
        static void Sweep()
        {
            int level = Application.loadedLevel; if (level == sweptLevel && broken.Count == sweptBroken) return; sweptLevel = level; sweptBroken = broken.Count;
            foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(Renderer)))
            {
                Renderer r = o as Renderer; if (r == null || !r.enabled || r is ParticleSystemRenderer || Ty.Of(r).Name == "ParticleRenderer") continue; Material m = r.sharedMaterial; if (m == null || m.shader == null || !broken.ContainsKey(m.shader.name) || !Beam(m.shader.name)) continue;
                r.enabled = false; string n = m.shader.name; if (!told.ContainsKey(n)) { told[n] = true; Native.guvr_log("glow without Direct3D 11 version hidden: " + n + " on " + r.name); }
            }
        }
        public static void Scan()
        {
            if (Time.unscaledTime < next || !Cfg.B("ShaderRescue", true)) return; next = Time.unscaledTime + 2f; try { ReadLog(); } catch (Exception e) { next = float.MaxValue; Native.guvr_log("shader rescue: " + e.Message); return; } if (broken.Count == 0) return; Sweep();
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>()) foreach (Material m in r.sharedMaterials)
            {
                if (m == null || m.shader == null || done.ContainsKey(m.GetInstanceID())) continue; done[m.GetInstanceID()] = true; string n = m.shader.name; if (!broken.ContainsKey(n) || !m.HasProperty("_MainTex")) continue;
                Shader s = Pick(r, m); if (!told.ContainsKey(n)) { told[n] = true; Native.guvr_log("shader without Direct3D 11 version: " + n + " -> " + (s == null ? "no replacement in this game" : s.name)); }
                if (s != null) { int q = m.renderQueue; m.shader = s; if (q >= 2450 && s.renderQueue < 3000) m.renderQueue = q; }
            }
        }
    }
}
#endif
