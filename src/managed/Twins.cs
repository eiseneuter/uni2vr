// Portals, windows into another world, refraction: such games own a second camera that moves exactly like the player's camera (often from another place) and draws into a picture, which a shader then lays over the
// screen. Drawn once from the game's camera, that picture would fit neither eye and would move with the aiming hand. So these cameras are found by that behaviour and drawn again for each eye, from where the eye would be.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GUVR
{
    static class Twins
    {
        class Twin { public Camera cam; public Vector3 mp, cp; public Quaternion mq, cq; public bool on, known, told, inner; public int bad; }
        static readonly List<Twin> all = new List<Twin>(); public delegate Matrix4x4 Lens(int eye, float near, float far);

        public static void Scan()
        {
            all.RemoveAll(delegate(Twin t) { return t.cam == null || t.cam.targetTexture == null; }); if (!Cfg.B("TwinCameras", true)) { all.Clear(); return; } bool added = false;
            foreach (Camera c in UnityEngine.Object.FindObjectsOfType<Camera>()) { if (c == null || c.orthographic || Rig.Own(c.targetTexture) || c.targetTexture == null || all.Exists(delegate(Twin t) { return t.cam == c; })) continue; Twin n = new Twin(); n.cam = c; all.Add(n); added = true; }
            if (added) { all.Sort(delegate(Twin a, Twin b) { return a.cam.depth.CompareTo(b.cam.depth); }); string l = ""; foreach (Twin t in all) l += " " + t.cam.name + (t.cam.enabled ? "" : "(off)") + " " + t.cam.targetTexture.width + "x" + t.cam.targetTexture.height; Native.guvr_log("cameras into pictures:" + l); }
        }
        // A camera the game draws by itself while the player's camera draws (from a script of that camera) already follows each eye. Drawn again by us it would be culled within its own culling: Unity refuses that, and some games crash (ReCore).
        public static void Inside(Camera c) { for (int i = 0; i < all.Count; i++) { Twin t = all[i]; if (t.cam != c || t.inner) continue; t.inner = true; t.on = false; Native.guvr_log("camera " + c.name + " is drawn by the game within the player's camera: it follows the eyes by itself"); } }
        public static void Hook(Action<Camera> h) { for (int i = 0; i < all.Count; i++) if (all[i].cam != null && !all[i].inner) h(all[i].cam); }
        public static bool Has(Camera c) { for (int i = 0; i < all.Count; i++) if (all[i].on && all[i].cam == c) return true; return false; }

        // Once per frame, while all cameras stand where the game left them: does it still move like the player's camera?
        public static void Look(Camera main, Vector3 p, Quaternion q, float fov)
        {
            for (int i = 0; i < all.Count; i++)
            {
                Twin t = all[i]; Camera c = t.cam; if (t.inner || c == null || main == null || c == main || !c.gameObject.activeInHierarchy || c.targetTexture == null) { t.on = t.known = false; continue; }
                if (Mathf.Abs(c.projectionMatrix[1, 1] * Mathf.Tan(fov * Mathf.Deg2Rad / 2) - 1) > .02f) { t.on = t.known = false; continue; }
                Vector3 cp = c.transform.position; Quaternion cq = c.transform.rotation; if (!t.known) { Keep(t, p, q, cp, cq); t.known = true; continue; }
                Quaternion r = t.cq * Quaternion.Inverse(t.mq); float way = (p - t.mp).magnitude, turn = Off(q, t.mq); bool same = Off(r * q, cq) < .004f && (t.cp + r * (p - t.mp) - cp).magnitude < .01f + way * .01f;
                if (same) { if (turn > .01f || way > .05f) { t.bad = 0; if (!t.on) { t.on = true; if (!t.told) { t.told = true; Native.guvr_log("camera " + c.name + " moves with the player's camera into a picture: drawn for each eye"); } } Keep(t, p, q, cp, cq); } }
                else { Keep(t, p, q, cp, cq); if (++t.bad > 10) t.on = false; }   // once: the player went through the portal
            }
        }
        static void Keep(Twin t, Vector3 p, Quaternion q, Vector3 cp, Quaternion cq) { t.mp = p; t.mq = q; t.cp = cp; t.cq = cq; }
        static float Off(Quaternion a, Quaternion b) { return (a * Vector3.forward - b * Vector3.forward).magnitude + (a * Vector3.up - b * Vector3.up).magnitude; }

        // gameNear/eyeNear: a picture camera that shared the near plane of the player's camera keeps sharing it for the eyes, else depth-based fog and sky (Tenkoku) no longer fit the eye's picture
        public static void Draw(int eye, Vector3 p, Quaternion q, Lens lens, float gameNear, float eyeNear)
        {
            for (int i = 0; i < all.Count; i++)
            {
                Twin t = all[i]; Camera c = t.cam; if (!t.on || c == null || c.targetTexture == null) continue;
                Transform tr = c.transform; Vector3 lp = tr.localPosition, op = tr.position; Quaternion lr = tr.localRotation, or = tr.rotation, r = t.cq * Quaternion.Inverse(t.mq); Rect rect = c.rect; Matrix4x4 was = c.projectionMatrix; float near = c.nearClipPlane; bool same = Mathf.Abs(near - gameNear) < 1e-4f, cut = Mathf.Abs(was[2, 0]) + Mathf.Abs(was[2, 1]) > 1e-4f;
                try
                {
                    Vector3 np = t.cp + r * (p - t.mp); Quaternion nq = r * q; tr.position = np; tr.rotation = nq; c.rect = new Rect(0, 0, 1, 1); if (same) c.nearClipPlane = eyeNear; Matrix4x4 m = lens(eye, c.nearClipPlane, c.farClipPlane); if (cut) Cut(ref m, was, op, or, np, nq); c.projectionMatrix = m; Bare.Render(c);
                }
                finally { c.nearClipPlane = near; if (cut) c.projectionMatrix = was; else c.ResetProjectionMatrix(); c.rect = rect; tr.localPosition = lp; tr.localRotation = lr; }
            }
        }
        // Everything between the camera and the portal is cut off by a slanted near plane, hidden in the projection. The same plane in the world has to cut for the eye.
        static void Cut(ref Matrix4x4 m, Matrix4x4 was, Vector3 op, Quaternion or, Vector3 np, Quaternion nq)
        {
            Vector3 n = new Vector3(was[2, 0] + was[3, 0], was[2, 1] + was[3, 1], -(was[2, 2] + was[3, 2])); float d = was[2, 3] + was[3, 3]; Vector3 w = or * n; d -= Vector3.Dot(w, op);
            Vector3 l = Quaternion.Inverse(nq) * w; d += Vector3.Dot(w, np); Vector3 v = new Vector3(l.x, l.y, -l.z);   // Unity's cameras look along -z
            float x = ((v.x > 0 ? 1 : v.x < 0 ? -1 : 0) + m[0, 2]) / m[0, 0], y = ((v.y > 0 ? 1 : v.y < 0 ? -1 : 0) + m[1, 2]) / m[1, 1], u = (1 + m[2, 2]) / m[2, 3], dot = v.x * x + v.y * y - v.z + d * u; if (d > 0 || Mathf.Abs(dot) < 1e-6f) return;   // the eye is already behind the plane
            float s = 2 / dot; m[2, 0] = v.x * s; m[2, 1] = v.y * s; m[2, 2] = v.z * s + 1; m[2, 3] = d * s;
        }
    }
}
