// Menus and HUDs that hang on a 3D camera of the game ("Screen Space - Camera"). Unity fits such a canvas to the camera that draws it: in the headset it would
// stick to the head and grow with the wide view of the lenses, while the game still clicks where it lies on the screen. So while the eyes are drawn it stands
// in the world, where the camera of the game has it. Right after that it is as before, the game never sees a difference.
using System.Collections.Generic;
using UnityEngine;
namespace GUVR
{
    static class Pinned
    {
        class Pin { public Canvas c; public Camera cam; public bool on, live; public Vector3 from, to; public Quaternion turn; public float k; }
        static readonly List<Pin> pins = new List<Pin>(); static readonly List<int> said = new List<int>();
        public static void Scan(Canvas[] all, Camera ui, List<Camera> flat)
        {
            pins.Clear(); if (!Cfg.B("PinCanvas", true)) return;
            foreach (Canvas v in all)
            {
                if (!v.isRootCanvas || !v.enabled || v.renderMode != RenderMode.ScreenSpaceCamera) continue; Camera c = v.worldCamera; if (c == null || c == ui || flat.Contains(c) || c.orthographic || c.targetTexture != null) continue;
                Pin p = new Pin(); p.c = v; p.cam = c; pins.Add(p); if (!said.Contains(v.GetInstanceID())) { said.Add(v.GetInstanceID()); Native.guvr_log("canvas on the 3D camera " + c.name + " stands still in the world: " + v.name); }
            }
        }
        public static void Begin() { foreach (Pin p in pins) p.live = false; }
        // real, rot: the camera as the game has it; pos, anchor: where the player stands and what is straight ahead
        public static void Set(Camera cam, Vector3 real, Quaternion rot, Vector3 pos, Quaternion anchor, float fov, bool menu)
        {
            foreach (Pin p in pins) if (p.cam == cam)
            {
                p.from = real; p.to = pos; p.turn = anchor * Quaternion.Inverse(rot); p.live = true;
                // while playing nobody can look into the far corners of the view, so a HUD moves together a little
                float half = Mathf.Tan(fov * Mathf.Deg2Rad / 2) * Screen.width / Mathf.Max(1, Screen.height); p.k = menu ? 1 : Mathf.Min(1, Cfg.F("PinWidth", .7f) / half);
            }
        }
        public static void On()
        {
            foreach (Pin p in pins)
            {
                if (!p.live || p.c == null || p.cam == null || !p.c.enabled || p.c.renderMode != RenderMode.ScreenSpaceCamera || p.c.worldCamera != p.cam) continue; Transform t = p.c.transform; Vector3 at = t.position, s = t.localScale; Quaternion q = t.rotation;
                p.c.renderMode = RenderMode.WorldSpace; p.on = true; t.position = p.to + p.turn * (at - p.from); t.rotation = p.turn * q; t.localScale = s * p.k;
            }
        }
        public static void Off() { foreach (Pin p in pins) if (p.on) { p.on = false; if (p.c != null) { p.c.renderMode = RenderMode.ScreenSpaceCamera; p.c.worldCamera = p.cam; } } }
        // A ray at what the player sees becomes the ray at the same thing where the game has it. The length along the ray stays the same.
        public static void Ray(Transform t, ref Vector3 o, ref Vector3 d)
        {
            foreach (Pin p in pins) if (p.live && p.c != null && p.cam != null && t.IsChildOf(p.c.transform))
            {
                Quaternion c = p.cam.transform.rotation, b = Quaternion.Inverse(c) * Quaternion.Inverse(p.turn); o = p.from + c * Side(b * (o - p.to), p.k); d = c * Side(b * d, p.k); return;
            }
        }
        static Vector3 Side(Vector3 v, float k) { return new Vector3(v.x / k, v.y / k, v.z); }
    }
}
