// Switches off everything that hurts in VR, by recognising effect names - no per-game knowledge needed.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GUVR
{
    static class Effects
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        // Normalised (lower case, letters only). Groups can be switched in settings.ini: Keep=vignette,grain
        static readonly string[][] Groups = {
            new[] { "motionblur", "motionblur", "amplifymotion", "radialblur", "velocitybuffer" },
            new[] { "dof", "depthoffield", "bokeh", "tiltshift", "neardofblur", "usedof", "enabledof", "fullscreenblur", "jdof" },
            new[] { "blur" },   // any other blur, by the name of the effect: see Group
            new[] { "grain", "filmgrain", "noiseandgrain", "grain", "usenoise" },
            new[] { "chromatic", "chromaticaberration", "chromaticblur", "lensaberration" },
            new[] { "vignette", "vignett", "vigneting" },
            new[] { "distortion", "lensdistortion", "twirleffect", "vortexeffect", "rainimageeffect", "screenrain", "rainscreen", "waterdrop", "raindrops", "wetlens", "wetscreen", "cameradrops", "screendrops", "fisheye", "paniniprojection", "barreldistortion" },
            new[] { "temporal", "temporalreprojection", "temporalantialiasing", "frustumjitter", "temporalaa", "ctaa", "txaa", "tssaa", "temporalsampling", "temporalfilter", "temporalsupersampling" },
            new[] { "ssr", "screenspacereflection" },
            new[] { "lensdirt", "lensdirt", "cameradirt", "usedirt", "lensflares", "anamorphicflares" },
        };
        static readonly List<string> off = new List<string>(), offGroup = new List<string>(); static bool temporal = true;
        // what was switched off, to give it back when the player wants it
        class Undo { public string group; public object owner; public Act restore; } static readonly Dictionary<string, Undo> undo = new Dictionary<string, Undo>();
        static void Remember(string group, object o, string member, Act restore)
        {
            string k = Ty.Id(o) + member; if (undo.ContainsKey(k)) return;
            if (undo.Count > 400) { List<string> dead = new List<string>(); foreach (KeyValuePair<string, Undo> x in undo) if (x.Value.owner.Equals(null)) dead.Add(x.Key); foreach (string x in dead) undo.Remove(x); }
            Undo u = new Undo(); u.group = group; u.owner = o; u.restore = restore; undo[k] = u;
        }
        static void GiveBack(string[] keep)
        {
            List<string> done = new List<string>();
            foreach (KeyValuePair<string, Undo> x in undo)
            {
                if (Array.IndexOf(keep, x.Value.group) < 0) continue; done.Add(x.Key); if (x.Value.owner.Equals(null)) continue;
                try { x.Value.restore(); Native.guvr_log("effect back: " + x.Value.group + " " + Ty.Of(x.Value.owner).Name); } catch (Exception e) { Native.guvr_log("effect back: " + e.Message); }
            }
            foreach (string k in done) undo.Remove(k);
        }
        class Info { public bool kill, focus; public List<MemberInfo> bools = new List<MemberInfo>(); public List<FieldInfo> bends = new List<FieldInfo>(); public string special; }
        static readonly Dictionary<Type, Info> types = new Dictionary<Type, Info>(); static readonly Dictionary<string, bool> logged = new Dictionary<string, bool>();
        static Type ppVolume, srpVolume; static bool searched;

        static string Norm(string s) { System.Text.StringBuilder b = new System.Text.StringBuilder(); foreach (char c in s) if (char.IsLetter(c)) b.Append(char.ToLowerInvariant(c)); return b.ToString(); }
        static bool Bad(string name) { return Group(name) != null; }
        // Blur that a game lays over the picture while something is examined, read or chosen. In VR the player looks at things alone. Blur as a part of glow, shadows or reflections stays.
        static bool Blur(string type)
        {
            if (!blurOff) return false; string n = Norm(type); if (!n.Contains("blur")) return false; foreach (string s in new[] { "bloom", "glow", "occlusion", "ssao", "shadow", "reflect", "fog", "water", "light", "mirror", "skin", "outline", "highlight" }) if (n.Contains(s)) return false;
            foreach (string[] g in Groups) for (int i = 1; i < g.Length; i++) if (n.Contains(g[i])) return false; return true;   // belongs to a group of its own
        }
        static string TypeGroup(string type) { string g = Group(type); return g != null ? g : Blur(type) ? "blur" : null; } static bool blurOff = true;
        static string Group(string name) { string n = Norm(name); for (int i = 0; i < off.Count; i++) if (n.Contains(off[i])) return offGroup[i]; return (n == "dof" || n.EndsWith("dof")) && off.Contains("depthoffield") ? "dof" : null; }
        static void Once(string s) { if (logged.ContainsKey(s)) return; logged[s] = true; Native.guvr_log(s); }

        public static void ReadCfg()
        {
            off.Clear(); offGroup.Clear(); killed.Clear(); killedFx.Clear(); types.Clear(); string[] keep = Cfg.List("KeepEffects"); temporal = true; GiveBack(keep);
            blurOff = Array.IndexOf(keep, "blur") < 0; foreach (string[] g in Groups) { if (Array.IndexOf(keep, g[0]) >= 0) { if (g[0] == "temporal") temporal = false; continue; } for (int i = 1; i < g.Length; i++) { off.Add(g[i]); offGroup.Add(g[0]); } }
        }

        // frame rate limits: the headset paces the game
        public static void FrameLimits()
        {
            if (QualitySettings.vSyncCount != 0) { QualitySettings.vSyncCount = 0; Once("VSync off"); }
            Quality.Lod(); if (Application.targetFrameRate != -1) { Once("frame limit " + Application.targetFrameRate + " off"); Application.targetFrameRate = -1; }
            if (Time.captureFramerate != 0) Time.captureFramerate = 0;
            if (!Application.runInBackground) Application.runInBackground = true;
        }

        public static void Scan(Camera[] cams)
        {
            foreach (Camera c in cams) foreach (MonoBehaviour b in c.GetComponents<MonoBehaviour>()) if (b != null && b.enabled) try { Component(b); } catch (Exception e) { Once("effect " + Ty.Of(b).Name + ": " + e.Message); }
        }
        public static void ScanVolumes()
        {
            if (!searched) { searched = true; ppVolume = Rig.FindType("UnityEngine.Rendering.PostProcessing.PostProcessVolume"); srpVolume = Rig.FindType("UnityEngine.Rendering.Volume"); if (srpVolume == null) srpVolume = Rig.FindType("UnityEngine.Experimental.Rendering.Volume"); }
            try { Volumes(ppVolume, "settings"); Volumes(srpVolume, "components"); } catch (Exception e) { Once("volumes: " + e.Message); }
        }

        // Some games draw exposure, bloom and colours in the same component as the depth of field: without it the whole picture is wrong. Its fields give it away.
        static bool Combined(Type t)
        {
            foreach (FieldInfo f in t.GetFields(All | BindingFlags.Static)) { string n = Norm(f.Name); if (n.Contains("exposure") || n.Contains("tonemap") || n.Contains("bloomtexture") || n.Contains("colorgrad")) { Once("effect stays, it also draws the picture itself: " + t.Name); return true; } } return false;
        }
        // Such a component stays, but it gets a depth picture in which everything is at the same, medium distance: exposure, glow and colours as in the game, nothing blurred any more.
        static RenderTexture evenDepth; static float evenAt = -1; static readonly PropertyInfo reversed = typeof(SystemInfo).GetProperty("usesReversedZBuffer", BindingFlags.Static | BindingFlags.Public);
        static void Focus(MonoBehaviour b, Type t)
        {
            Camera c = b.GetComponent<Camera>(); if (c == null) return; float n = c.nearClipPlane, f = c.farClipPlane, d = Mathf.Clamp(Cfg.F("FocusAt", 5), n * 1.01f, f * .999f), z = f * (d - n) / (d * (f - n)); if (reversed != null && (bool)reversed.GetValue(null, null)) z = 1 - z;
            if (evenDepth == null || !evenDepth.IsCreated()) { if (evenDepth == null) { evenDepth = new RenderTexture(4, 4, 0, RenderTextureFormat.ARGBHalf); evenDepth.hideFlags = HideFlags.HideAndDontSave; } evenDepth.Create(); evenAt = -1; }
            if (Mathf.Abs(z - evenAt) > 1e-5f) { evenAt = z; RenderTexture old = RenderTexture.active; RenderTexture.active = evenDepth; GL.Clear(false, true, new Color(z, z, z, z)); RenderTexture.active = old; }
            foreach (FieldInfo x in t.GetFields(All))
            {
                if (x.FieldType != typeof(Material)) continue; FieldInfo m = x; Material a = x.GetValue(b) as Material; if (a == null) continue; a.SetTexture("_CameraDepthTexture", evenDepth); a.SetTexture("_LastCameraDepthTexture", evenDepth);
                Remember("dof", b, "focus " + x.Name, delegate { m.SetValue(b, new Material(a.shader)); }); Once("everything in focus: " + t.Name + "." + x.Name);
            }
        }
        static Info Look(Type t)
        {
            Info n; if (types.TryGetValue(t, out n)) return n; n = new Info(); types[t] = n;
            if (t.Name == "PostProcessingBehaviour") { n.special = "v1"; return n; }
            string nn = Norm(t.Name); if (nn.Contains("screenoverlay") || nn.Contains("frosteffect") || nn.Contains("frostoverlay") || nn.Contains("bloodoverlay") || nn.Contains("screenblood") || nn.Contains("bloodscreen") || nn.Contains("screendirt") || nn.Contains("screenfrost")) { n.special = "overlay"; return n; }
            if (t.Name == "PostProcessLayer" || t.Name.EndsWith("AdditionalCameraData")) { n.special = "aa"; return n; }
            // only real image effects: a component that merely has "Vignette" in its name may be game logic
            bool image = t.GetMethod("OnRenderImage", All) != null || t.GetMethod("OnPreCull", All) != null || t.GetMethod("OnPostRender", All) != null; if (!image)
            {
                // effects drawn by a common controller have no drawing method of their own: there the name has to say it clearly
                string full = Norm(t.Name); if (Ty.Is(typeof(MonoBehaviour), t)) for (int i = 0; i < off.Count; i++) if (full == off[i] || (off[i].Length > 7 && (full.StartsWith(off[i]) || full.EndsWith(off[i])))) n.kill = true; n.kill = (n.kill || Norm(t.Name) == "blur" || Norm(t.Name) == "blureffect") && TypeGroup(t.Name) != null && !Combined(t); return n;
            }
            if (TypeGroup(t.Name) != null) { if (!Combined(t)) { n.kill = true; return n; } n.focus = TypeGroup(t.Name) == "dof"; }
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Instance | BindingFlags.Public)) if (p.PropertyType == typeof(bool) && p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0 && Bad(p.Name)) n.bools.Add(p);
            foreach (FieldInfo f in t.GetFields(All)) if (f.FieldType == typeof(bool) && !f.IsInitOnly && Bad(f.Name) && !f.Name.StartsWith("<")) n.bools.Add(f);
            /* a bent picture (old television, fish eye): straight, the rest of the effect may stay */ if (off.Contains("lensdistortion")) foreach (FieldInfo f in t.GetFields(All)) if (f.FieldType == typeof(float) && !f.IsInitOnly && !f.IsLiteral && Norm(f.Name).Contains("distortion") && !Norm(f.Name).Contains("speed")) n.bends.Add(f);
            /* colour fringes as one part of a bigger effect */ if (off.Contains("chromaticaberration")) foreach (FieldInfo f in t.GetFields(All)) if (f.FieldType == typeof(float) && !f.IsInitOnly && !f.IsLiteral && Norm(f.Name).Contains("aberration") && !Norm(f.Name).Contains("speed") && !n.bends.Contains(f)) n.bends.Add(f);
            return n;
        }
        static readonly Dictionary<Texture2D, bool> overlays = new Dictionary<Texture2D, bool>();
        static void Component(MonoBehaviour b)
        {
            Type t = Ty.Of(b); Info n = Look(t);
#if UNITY4
            string noShader = ShaderRescue.Dead(b); if (noShader != null) { b.enabled = false; if (!killed.Contains(b)) killed.Add(b); Once("effect off: " + t.Name + " (no Direct3D 11 version of " + noShader + ")"); return; }
#endif
            if (n.kill) { b.enabled = false; if (!killed.Contains(b)) killed.Add(b); /* radial blur: short hit or dash effect, the game itself switches it on next time */ if (!Norm(t.Name).Contains("radialblur")) Remember(TypeGroup(t.Name), b, "", delegate { b.enabled = true; }); Once("effect off: " + t.Name); return; }
            if (n.special == "overlay")
            {
                if (Cfg.B("HideVeil", true)) { Veil.Off(b); Once("picture over the camera image left out: " + t.Name); return; } FieldInfo tf = t.GetField("texture", All); Texture2D tx = tf == null || !b.enabled ? null : tf.GetValue(b) as Texture2D; if (tx == null) return; bool dark; if (!overlays.TryGetValue(tx, out dark)) overlays[tx] = dark = Bad("vignette") && Veil.DarkEdge(tx);
                if (dark) { b.enabled = false; Remember(Group("vignette"), b, "", delegate { b.enabled = true; }); Once("effect off: " + t.Name + " (" + tx.name + ", dark edges)"); } return;
            }
            if (n.special == "v1") { Stack1(b); return; }
            if (n.special == "aa") { if (!layers.Contains(b)) layers.Add(b); AntiAliasing(b, t); return; }
            if (n.focus) Focus(b, t);
            foreach (MemberInfo m in n.bools)
            {
                PropertyInfo p = m as PropertyInfo; FieldInfo f = m as FieldInfo;
                if (p != null ? (bool)p.GetValue(b, null) : (bool)f.GetValue(b)) { if (p != null) p.SetValue(b, false, null); else f.SetValue(b, false); Remember(Group(m.Name), b, m.Name, delegate { if (p != null) p.SetValue(b, true, null); else f.SetValue(b, true); }); Once("effect off: " + t.Name + "." + m.Name); }
            }
            foreach (FieldInfo m in n.bends) { FieldInfo f = m; float v = (float)f.GetValue(b); if (v == 0) continue; f.SetValue(b, 0f); bool fringe = Norm(f.Name).Contains("aberration"); Remember(fringe ? "chromatic" : "distortion", b, f.Name, delegate { f.SetValue(b, v); }); Once((fringe ? "no colour fringes: " : "picture no longer bent: ") + t.Name + "." + f.Name); }
        }
        // some games write their quality settings back every frame: look again right before the eyes are drawn
        static readonly List<MonoBehaviour> layers = new List<MonoBehaviour>();
        static readonly List<MonoBehaviour> killed = new List<MonoBehaviour>();   // film sequences animate effects on again every frame
        class Fx { public UnityEngine.Object o; public FieldInfo active; } static readonly List<Fx> killedFx = new List<Fx>();   // effects in volumes: autofocus scripts switch them on again all the time
        public static void BeforeEyes() { for (int i = killedFx.Count - 1; i >= 0; i--) { if (killedFx[i].o == null) killedFx.RemoveAt(i); else if ((bool)killedFx[i].active.GetValue(killedFx[i].o)) { killedFx[i].active.SetValue(killedFx[i].o, false); Once("effect came back, off again: " + Ty.Of(killedFx[i].o).Name); } } for (int i = killed.Count - 1; i >= 0; i--) { if (killed[i] == null) { killed.RemoveAt(i); continue; } if (killed[i].enabled) killed[i].enabled = false; } for (int i = layers.Count - 1; i >= 0; i--) { if (layers[i] == null) { layers.RemoveAt(i); continue; } if (Live.Is(layers[i])) AntiAliasing(layers[i], Ty.Of(layers[i])); } }
        // Post Processing v2, URP, HDRP: temporal anti-aliasing mixes both eyes
        static void AntiAliasing(MonoBehaviour b, Type t)
        {
            if (!temporal) return;
            foreach (string n in new[] { "antialiasingMode", "antialiasing" })
            {
                FieldInfo f = t.GetField(n, All); PropertyInfo p = t.GetProperty(n, All); Type e = f != null ? f.FieldType : p != null ? p.PropertyType : null; if (e == null || !e.IsEnum) continue;
                object v = f != null ? f.GetValue(b) : p.GetValue(b, null); if (!Norm(v.ToString()).StartsWith("temporal")) return;
                string pick = null; foreach (string k in Enum.GetNames(e)) if (Norm(k).StartsWith("subpixel")) pick = k; if (pick == null) foreach (string k in Enum.GetNames(e)) if (k == "None") pick = k; if (pick == null) return;
                Remember("temporal", b, n, delegate { if (f != null) f.SetValue(b, v); else p.SetValue(b, v, null); }); object o = Ty.Parse(e, pick); if (f != null) f.SetValue(b, o); else p.SetValue(b, o, null); Once("anti-aliasing: temporal -> " + pick); return;
            }
        }
        // Post Processing Stack v1: one component, effects are models inside a profile (changed in memory only)
        static void Stack1(MonoBehaviour b)
        {
            FieldInfo pf = Ty.Of(b).GetField("profile"); UnityEngine.Object prof = pf == null ? null : pf.GetValue(b) as UnityEngine.Object; if (prof == null) return;
            foreach (FieldInfo fi in Ty.Of(prof).GetFields())
            {
                object m = fi.GetValue(prof); PropertyInfo en = m == null ? null : Ty.Of(m).GetProperty("enabled"); if (en == null || !en.CanWrite || !(bool)en.GetValue(m, null)) continue; bool bad = Bad(fi.Name);
                if (temporal && fi.Name == "antialiasing") { object st = Ty.Of(m).GetProperty("settings").GetValue(m, null); FieldInfo mf = Ty.Of(st).GetField("method"); bad = mf != null && mf.GetValue(st).ToString().StartsWith("Taa"); }
                if (bad) { en.SetValue(m, false, null); string gr = Group(fi.Name); Remember(gr == null ? "temporal" : gr, m, "enabled", delegate { en.SetValue(m, true, null); }); Once("effect off: post stack v1 " + fi.Name); }
            }
        }
        // Post Processing v2 ("settings") and URP/HDRP volumes ("components"): list of effects inside a shared profile
        static void Volumes(Type t, string listName)
        {
            if (t == null) return;
            foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(t))
            {
                FieldInfo pf = t.GetField("sharedProfile"); object prof = pf == null ? null : pf.GetValue(o); FieldInfo own = t.GetField("m_InternalProfile", All); object inner = own == null ? null : own.GetValue(o);
                foreach (object pr in new[] { prof, inner })
                {
                    if (pr == null || pr.Equals(null)) continue; FieldInfo lf = Ty.Of(pr).GetField(listName); IEnumerable list = lf == null ? null : lf.GetValue(pr) as IEnumerable; if (list == null) continue;
                    foreach (object e in list)
                    {
                        if (e == null || e.Equals(null) || TypeGroup(Ty.Of(e).Name) == null) continue; FieldInfo af = Ty.Of(e).GetField("active"); if (af == null || af.FieldType != typeof(bool)) continue; UnityEngine.Object eo = e as UnityEngine.Object; if (eo != null && !killedFx.Exists(delegate(Fx x) { return x.o == eo; })) { Fx x = new Fx(); x.o = eo; x.active = af; killedFx.Add(x); } if (!(bool)af.GetValue(e)) continue;
                        af.SetValue(e, false); object ef = e; Remember(TypeGroup(Ty.Of(e).Name), ef, "active", delegate { af.SetValue(ef, true); }); Once("effect off: volume " + Ty.Of(e).Name);
                    }
                }
            }
        }
    }
}
