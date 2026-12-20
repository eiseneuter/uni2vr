// Picture quality a headset needs: the same shadows for both eyes, finer shadow edges, more detail in the distance. Built-in pipeline and URP, everything in memory only.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GUVR
{
    static class Quality
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static float lodOurs; static bool told; static float nextLights;
        static readonly Dictionary<string, object> before = new Dictionary<string, object>();   // the game's own values

        public static void Changed() { nextLights = 0; }
        // The eyes see about twice the angle of the flat picture, so Unity would pick the coarse models at half the distance
        public static void Lod()
        {
            float now = Bare.LodBias; if (now == lodOurs) return; Bare.LodBias = now * 2; lodOurs = Bare.LodBias;
        }
        static int Level { get { return (int)Cfg.F("ShadowQuality", 1); } }   // 0 as in the game, 1 fine, 2 very fine

        public static void Scan()
        {
            try { Builtin(); } catch (Exception e) { Once("shadows: " + e.Message); }
            try { Pipeline(); } catch (Exception e) { Once("render pipeline: " + e.Message); }
            if (Bare.Aniso != AnisotropicFiltering.ForceEnable) { Bare.Aniso = AnisotropicFiltering.ForceEnable; Once("textures at flat angles: sharp"); }
        }
        public static void ScanTrees() { try { if (Cfg.B("FullTrees", true)) Trees.Scan(); } catch (Exception) { } }   // games without terrain do not ship the class
        static readonly List<string> said = new List<string>(); static void Once(string s) { if (said.Contains(s)) return; said.Add(s); Native.guvr_log(s); }

        static readonly PropertyInfo res = typeof(QualitySettings).GetProperty("shadowResolution", BindingFlags.Static | BindingFlags.Public), custom = typeof(Light).GetProperty("shadowCustomResolution");
        static void Builtin()
        {
            // "close fit" squeezes the shadow map around the view of each eye: edges crawl, and differently left and right
            if (Bare.ShadowFit != ShadowProjection.StableFit) Bare.ShadowFit = ShadowProjection.StableFit;
            if (Level > 0 && res != null && res.CanWrite && Convert.ToInt32(res.GetValue(null, null)) < 3) { res.SetValue(null, Ty.Enum(res.PropertyType, 3), null); Once("shadow resolution: very high"); }
            if (Time.unscaledTime < nextLights) return; nextLights = Time.unscaledTime + 4;
            foreach (Light l in UnityEngine.Object.FindObjectsOfType<Light>())
            {
                if (l.shadows == LightShadows.None || Level == 0) continue; if (l.shadows == LightShadows.Hard) l.shadows = LightShadows.Soft;
                if (custom == null || !custom.CanWrite || l.type == LightType.Directional) continue; int want = l.type == LightType.Spot ? (Level > 1 ? 4096 : 2048) : Level > 1 ? 2048 : 1024; if ((int)custom.GetValue(l, null) < want) custom.SetValue(l, want, null);
            }
        }

        static bool searched; static PropertyInfo[] assetProps;
        static object Asset()
        {
            if (!searched) { searched = true; Type g = Rig.FindType("UnityEngine.Rendering.GraphicsSettings"); List<PropertyInfo> l = new List<PropertyInfo>(); if (g != null) foreach (string n in new[] { "currentRenderPipeline", "renderPipelineAsset" }) { PropertyInfo p = g.GetProperty(n, BindingFlags.Static | BindingFlags.Public); if (p != null) l.Add(p); } assetProps = l.ToArray(); }
            foreach (PropertyInfo p in assetProps) { object a = p.GetValue(null, null); if (a != null && !a.Equals(null)) return a; } return null;
        }
        // a pipeline the game's makers wrote themselves: it draws what they had in mind and nothing else, our camera for menus stays empty
        public static bool Homemade { get { object a = Asset(); if (a == null) return false; string n = Ty.Of(a).Name; return !n.Contains("Universal") && !n.Contains("HDRender") && !n.Contains("HighDefinition") && !n.Contains("Lightweight") && !n.Contains("LWRP") && !n.Contains("URP") && !n.Contains("HDRP"); } }
        public static bool OwnPipeline { get { return Asset() != null; } }
        static void Pipeline()
        {
            object a = Asset(); if (a == null || Ty.Of(a).Name != "UniversalRenderPipelineAsset") return;
            if (!told) { told = true; Native.guvr_log("universal render pipeline: main shadows " + Get(a, "m_MainLightShadowmapResolution") + ", other shadows " + Get(a, "m_AdditionalLightsShadowmapResolution") + " (tiers " + Get(a, "m_AdditionalLightsShadowResolutionTierLow") + "/" + Get(a, "m_AdditionalLightsShadowResolutionTierMedium") + "/" + Get(a, "m_AdditionalLightsShadowResolutionTierHigh") + "), soft " + Get(a, "m_SoftShadowsSupported") + ", MSAA " + Get(a, "m_MSAA") + ", scale " + Get(a, "m_RenderScale")); }
            bool on = Level > 0; Put(a, "m_MainLightShadowmapResolution", on ? 4096 : 0, true); Put(a, "m_AdditionalLightsShadowmapResolution", on ? (Level > 1 ? 8192 : 4096) : 0, true); Put(a, "m_AdditionalLightsShadowResolutionTierLow", on ? 1024 : 0, true); Put(a, "m_AdditionalLightsShadowResolutionTierMedium", on ? 2048 : 0, true); Put(a, "m_AdditionalLightsShadowResolutionTierHigh", on ? 4096 : 0, true);
            Put(a, "m_SoftShadowsSupported", on ? 1 : 0, true); Put(a, "m_SoftShadowQuality", on ? 3 : 0, true);
            Put(a, "m_RenderScale", 1, true);
        }
        // edge smoothing in hardware the game has chosen, and can use: 1 = none
        public static int Samples(Camera c)
        {
            try { object a = Asset(); if (a != null) { if (Ty.Of(a).Name != "UniversalRenderPipelineAsset") return 1; object v = Get(a, "m_MSAA"); return v is string ? 1 : Convert.ToInt32(v); } } catch (Exception) { return 1; }
            return Bare.ActualPath(c) == RenderingPath.Forward || Bare.ActualPath(c) == RenderingPath.VertexLit ? Mathf.Max(1, QualitySettings.antiAliasing) : 1;
        }
        static object Get(object o, string n) { FieldInfo f = Field(o, n); return f == null ? "-" : f.GetValue(o); }
        static FieldInfo Field(object o, string n) { for (Type t = Ty.Of(o); t != null; t = t.BaseType) { FieldInfo f = t.GetField(n, All | BindingFlags.DeclaredOnly); if (f != null) return f; } return null; }
        // v = 0: what the game had; raise: never below that
        static void Put(object o, string n, int v, bool raise)
        {
            FieldInfo f = Field(o, n); if (f == null) return; object now = f.GetValue(o), old; string k = Ty.Id(o) + n; if (!before.TryGetValue(k, out old)) before[k] = old = now;
            object want = old; if (v != 0) { float a = Convert.ToSingle(old); if (!raise || a < v) want = f.FieldType.IsEnum ? Ty.Enum(f.FieldType, v) : Convert.ChangeType(v, f.FieldType); } if (!want.Equals(now)) f.SetValue(o, want);
        }
    }

    // Distant terrain trees are flat pictures that turn with the camera: in VR they lean over when the head nods. Real models do not.
    static class Trees
    {
        static readonly List<Terrain> grass = new List<Terrain>(); static readonly List<TerrainData> stood = new List<TerrainData>(); static bool told, looked, toldAfs; static Type afs; static FieldInfo afsTilt;
        // Debug: what kind of trees does the scene have?
        public static void Tell() { foreach (Terrain t in UnityEngine.Object.FindObjectsOfType<Terrain>()) { string s = ""; foreach (TreePrototype p in t.terrainData.treePrototypes) if (p.prefab != null) { s += " [" + p.prefab.name; foreach (Renderer r in p.prefab.GetComponentsInChildren<Renderer>(true)) s += " " + Ty.Of(r).Name + (r.sharedMaterial != null && r.sharedMaterial.shader != null ? ":" + r.sharedMaterial.shader.name : ""); s += "]"; } Native.guvr_log("  terrain " + t.name + " at " + t.transform.position + " trees " + t.terrainData.treeInstances.Length + " to " + t.treeDistance + ", pictures from " + t.treeBillboardDistance + ", models " + t.treeMaximumFullLODCount + ", grass to " + t.detailObjectDistance + s); } }
#if !IL2CPP
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] static void StillGrass(Terrain t) { stood.Add(t.terrainData); DetailPrototype[] ps = t.terrainData.detailPrototypes; int n = 0; foreach (DetailPrototype p in ps) if (p.renderMode == DetailRenderMode.GrassBillboard) { p.renderMode = DetailRenderMode.Grass; n++; } if (n > 0) { t.terrainData.detailPrototypes = ps; Native.guvr_log("grass no longer turns with the head (" + n + " kinds)"); } }
#endif
        public static void Scan()
        {
            // Advanced Foliage Shader, a common add-on, leans its tree pictures towards the camera on purpose
            if (!looked) { looked = true; afs = Rig.FindType("SetupAfs"); if (afs == null) afs = Rig.FindType("SetupAdvancedFoliageShader"); if (afs != null) afsTilt = afs.GetField("BillboardAdjustToCamera", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); }
            if (afsTilt != null && afsTilt.FieldType == typeof(bool)) foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(afs)) if ((bool)afsTilt.GetValue(o)) { afsTilt.SetValue(o, false); if (!toldAfs) { toldAfs = true; Native.guvr_log("tree pictures no longer lean towards the camera"); } }
            foreach (Terrain t in UnityEngine.Object.FindObjectsOfType<Terrain>())
            {
                float g = t.detailObjectDistance; if (g > 1 && g < 100 && !grass.Contains(t)) { grass.Add(t); t.detailObjectDistance = Mathf.Min(g * 2, 100); Native.guvr_log("grass appears at " + (int)t.detailObjectDistance + " instead of " + (int)g); }
#if !IL2CPP
                // Billboard grass turns to face the camera: in VR every blade swings round with the head. Standing grass keeps its place.
                if (Cfg.B("StillGrass", true) && t.terrainData != null && !stood.Contains(t.terrainData)) try { StillGrass(t); } catch (Exception) { stood.Add(t.terrainData); }   /* a game without terrain grass in its C# */
#endif
                float want = Mathf.Min(t.treeDistance, Cfg.F("TreeDistance", 2000)); if (t.treeBillboardDistance >= want - .5f && t.treeMaximumFullLODCount >= 5000) continue;
                if (!told) { told = true; Native.guvr_log("terrain trees: real models up to " + (int)want + " instead of " + (int)t.treeBillboardDistance + " (max " + t.treeMaximumFullLODCount + ")"); } t.treeBillboardDistance = want; t.treeMaximumFullLODCount = 5000;
            }
        }
    }
}
