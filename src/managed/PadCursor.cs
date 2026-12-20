// Some games draw a cursor of their own and move it only with the left stick as long as a gamepad is connected; they ignore the mouse then.
// Such a cursor is found by its name, proven by pushing it with the stick, and then steered to where the VR pointer points.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GUVR
{
    class PadCursor
    {
        Component dot; bool proven; float nextLook, away, push, fast = .8f; int fails; Vector2 last, from; float sent; bool had; readonly List<int> no = new List<int>();
        public static bool Named(string n) { return n.IndexOf("cursor", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("pointer", StringComparison.OrdinalIgnoreCase) >= 0; }
        public static bool IsOne(Transform t) { for (int i = 0; i < 4 && t != null; i++, t = t.parent) if (t.GetComponent<Canvas>() != null) return false; else if (Named(t.name)) return true; return false; }
        void Look(Vector2 want)
        {
            dot = null; proven = false; float best = 9; Vector2 at; foreach (Component c in UiProbe.Drawn()) { if (no.Contains(c.GetInstanceID()) || !IsOne(c.transform) || !UiProbe.Place(c, out at)) continue; float d = (at - want).magnitude; if (d < best) { best = d; dot = c; } }
            away = push = 0; had = false;
        }
        // want: where the pointer points, 0..1 from the top left. True: the left stick (x, y) belongs to the cursor now. near: it has arrived
        public bool Steer(Vector2 want, float dt, out float x, out float y, out bool near)
        {
            x = y = 0; near = false; if (fails > 4) return false; Vector2 at; if (dot == null || !dot.gameObject.activeInHierarchy || !UiProbe.Place(dot, out at)) { if (Time.unscaledTime < nextLook) return false; nextLook = Time.unscaledTime + 1; Look(want); if (dot == null || !UiProbe.Place(dot, out at)) return false; }
            dt = Mathf.Clamp(dt, .002f, .1f); float wide = Screen.width / (float)Mathf.Max(1, Screen.height); Vector2 e = want - at; e.x *= wide; float far = e.magnitude; Vector2 seen = at - last; seen.x *= wide; float v = had ? seen.magnitude / dt : 0; last = at; had = true;
            if (!proven)
            {
                // a cursor that follows the mouse needs no help
                if (push <= 0) { away = far > .05f && v < .05f ? away + dt : 0; if (away < .5f) return false; from = at; }
                push += dt; Vector2 went = at - from; went.x *= wide; if (went.magnitude > .015f && went.x * e.x + went.y * e.y > .5f * went.magnitude * far) { proven = true; fails = 0; Native.guvr_log("the game's own cursor listens to the left stick (" + dot.name + "), it follows the pointer now"); }
                else if (push > .6f) { no.Add(dot.GetInstanceID()); fails++; dot = null; return false; }
                x = e.x / far * .7f; y = -e.y / far * .7f; return true;
            }
            if (sent > .3f && v > .02f) fast = Mathf.Lerp(fast, Mathf.Clamp(v / ((sent - .2f) / .8f), .1f, 6), 1 - Mathf.Exp(-dt * 5)); near = far < .03f; if (far < .008f) { sent = 0; return true; }
            sent = Mathf.Clamp(.2f + .8f * far * 7 / fast, .22f, 1); x = e.x / far * sent; y = -e.y / far * sent; return true;
        }
    }
}
