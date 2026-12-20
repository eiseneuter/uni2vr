// On an overlay canvas world coordinates are the pixels of the screen, and games count on that: cursors of their own, tooltips and dragged items get a mouse position written straight
// into "position", and places on the canvas are asked for without a camera. So while the game's code runs, our camera stands where the captured canvases have exactly those coordinates.
// Between the last canvas update of a frame and the end of our drawing all of it moves far below the world, whose things would otherwise be in the menu's picture.
using System;
using System.Collections.Generic;
using UnityEngine;
namespace GUVR
{
    static class Pixels
    {
        public const float Plane = 1000; static readonly Vector3 below = new Vector3(0, -20000, 0); static bool away;
        static void Stand(Camera ui, List<Canvas> canvases)
        {
            float w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height); if (ui.orthographicSize != h / 2) ui.orthographicSize = h / 2; Vector3 p = new Vector3(w / 2, h / 2, -Plane); if (away) p += below; ui.transform.position = p; p.z += Plane;
            foreach (Canvas c in canvases) if (c != null && c.worldCamera == ui) c.transform.position = p;
        }
        public static void Home(Camera ui, List<Canvas> canvases) { if (ui == null) return; away = false; Stand(ui, canvases); }
        public static void Away(Camera ui, List<Canvas> canvases) { if (ui == null) return; away = true; Stand(ui, canvases); }

        // The game moves a cursor of its own over the screen, for the gamepad: like a free mouse, something is there to be pointed at. One that never leaves the middle is a crosshair.
        static readonly List<CanvasRenderer> dots = new List<CanvasRenderer>(); static int gone;
        public static void Scan(Camera ui, List<Canvas> canvases)
        {
            dots.Clear(); if (ui == null || Mouse.Locked) return;
            foreach (Canvas c in canvases) if (c != null && c.enabled) foreach (CanvasRenderer r in c.GetComponentsInChildren<CanvasRenderer>()) if (PadCursor.IsOne(r.transform) && Scripted(r.transform)) dots.Add(r);
        }
        static bool Scripted(Transform t)
        {
            for (int i = 0; i < 4 && t != null; i++, t = t.parent) { if (t.GetComponent<Canvas>() != null) return false; foreach (MonoBehaviour b in t.GetComponents<MonoBehaviour>()) if (b != null && b.enabled && PadCursor.Named(Ty.Of(b).Name)) return true; } return false;
        }
        public static bool Cursor(Camera ui)
        {
            if (ui == null || dots.Count == 0 || Mouse.Locked) return false;
            foreach (CanvasRenderer r in dots)
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue; int id = r.GetInstanceID(); if (gone == id) return true; Vector3 v = ui.WorldToViewportPoint(r.transform.position);
                if (v.x >= 0 && v.y >= 0 && v.x <= 1 && v.y <= 1 && (Mathf.Abs(v.x - .5f) > .03f || Mathf.Abs(v.y - .5f) > .03f)) { gone = id; return true; }
            }
            return false;
        }
    }
}
