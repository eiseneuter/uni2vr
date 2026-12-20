// GUIText / GUITexture: Unity's first GUI system (until 2018), drawn on the screen by a GUILayer component of any camera. Subtitles, hints and inventories of many older games.
// In an eye texture it would sit at infinity and at different places per eye, so it is drawn to the panel instead. All by reflection: newer Unity versions do not have these types.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GUVR
{
    static class OldGui
    {
        static bool searched; static Type layer, element; static MethodInfo hitTest, screenRect; static Camera cam; static float nextScan; static readonly List<Behaviour> cross = new List<Behaviour>();
        static readonly List<Behaviour> paused = new List<Behaviour>(); static bool any, logged; static object[] one = new object[1];

        static bool Ready()
        {
            if (!searched)
            {
                searched = true; layer = Rig.FindType("UnityEngine.GUILayer"); element = Rig.FindType("UnityEngine.GUIElement"); if (element == null || layer == null || !Ty.Is(typeof(Behaviour), layer)) { layer = null; return false; }
                hitTest = layer.GetMethod("HitTest", new Type[] { typeof(Vector3) }); screenRect = element.GetMethod("GetScreenRect", new Type[] { typeof(Camera) });
            }
            return layer != null;
        }
        static Behaviour Of(Camera c) { Behaviour b = c == null ? null : c.GetComponent(layer) as Behaviour; return b != null && b.enabled ? b : null; }

        // every few seconds is enough: it only matters whether this game uses the system at all
        public static void Scan(bool hideCross, Camera main)
        {
            if (!Ready() || Time.unscaledTime < nextScan) return; nextScan = Time.unscaledTime + 2f; cross.Clear(); any = false;
            foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(element))
            {
                Behaviour b = o as Behaviour; if (b == null || !b.enabled) continue; any = true; if (!hideCross || main == null || screenRect == null || Ty.Of(b).Name != "GUITexture") continue;
                one[0] = main; Rect r = (Rect)screenRect.Invoke(b, one); float h = Screen.height;   // small and exactly in the middle: the flat crosshair, the world reticle replaces it
                if (r.width > 0 && r.width < h * .12f && r.height < h * .12f && Mathf.Abs(r.center.x - Screen.width * .5f) < h * .015f && Mathf.Abs(r.center.y - h * .5f) < h * .015f) cross.Add(b);
            }
        }
        // the eyes are drawn without it
        public static void Pause(Camera c) { if (!any || !Ready()) return; Behaviour b = Of(c); if (b != null) { b.enabled = false; paused.Add(b); } }
        public static void Resume() { foreach (Behaviour b in paused) if (b != null) b.enabled = true; paused.Clear(); }

        public static bool Draw(Camera from, RenderTexture target, bool hideCross)
        {
            if (!any || !Ready() || Of(from) == null) return false;
            if (cam == null)
            {
                // looks at an empty spot with almost no depth, so nothing of the scene gets in
                GameObject go = new GameObject("GUVR old GUI"); UnityEngine.Object.DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideAndDontSave; go.transform.position = new Vector3(0, -9000, 0); cam = go.AddComponent<Camera>(); go.AddComponent(layer);
                cam.enabled = false; cam.orthographic = true; cam.orthographicSize = .01f; cam.nearClipPlane = .01f; cam.farClipPlane = .02f; cam.clearFlags = CameraClearFlags.Nothing; cam.renderingPath = RenderingPath.Forward; cam.depth = 99;
            }
            cam.cullingMask = from.cullingMask; cam.rect = from.rect; List<Behaviour> off = null;
            if (hideCross) foreach (Behaviour b in cross) if (b != null && b.enabled) { b.enabled = false; (off ?? (off = new List<Behaviour>())).Add(b); }
            cam.targetTexture = target; try { Bare.Render(cam); } finally { cam.targetTexture = null; if (off != null) foreach (Behaviour b in off) b.enabled = true; }
            if (!logged) { logged = true; Native.guvr_log("old GUI (GUIText, GUITexture) goes to the panel"); } return true;
        }
        // is one of its pictures or texts under the pointer?
        public static bool Hit(Camera c, Vector2 uv)
        {
            if (!any || !Ready() || hitTest == null) return false; Behaviour b = Of(c); if (b == null) return false;
            one[0] = new Vector3(uv.x * Screen.width, (1 - uv.y) * Screen.height, 0); UnityEngine.Object o = hitTest.Invoke(b, one) as UnityEngine.Object; return o != null;
        }
    }
}
