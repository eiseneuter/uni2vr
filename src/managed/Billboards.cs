// Sprites that always face the camera (enemies and items of retro shooters, trees and lamps drawn as flat pictures): the game turns them towards its own camera, and in VR
// that camera follows the aiming hand, so every movement of the hand turned the whole world of sprites along. They are found by that behaviour: they turn exactly as much
// as the game's camera turns. While the eyes are drawn they face the player's head instead; right after that they stand as the game left them.
using System.Collections.Generic;
using UnityEngine;

namespace GUVR
{
    static class Billboards
    {
#if IL2CPP || UNITY4
        public static void Scan(Transform cam, float camYaw) { }
        public static void On(Vector3 eye, float camYaw) { }
        public static void Off() { }
#else
        class Board { public Transform t; public float yaw; public int hits; public bool on; public Quaternion keep; }
        static readonly List<Board> all = new List<Board>(); static readonly List<Board> used = new List<Board>();
        static float camWas, nextList, listEvery = 5; static bool camKnown, said; static int count;

        static float YawOf(Transform t, out bool flat) { Vector3 f = t.forward; flat = Mathf.Abs(f.y) > .9f; return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }

        // the list of candidates now and then (a search over all renderers costs time in big scenes), their turning every half second
        public static void Scan(Transform cam, float camYaw)
        {
            if (!Cfg.B("FaceSprites", true) || cam == null) { all.Clear(); used.Clear(); return; }
            if (Time.unscaledTime > nextList)
            {
                System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); List<Board> fresh = new List<Board>(); Dictionary<Transform, Board> old = new Dictionary<Transform, Board>(); foreach (Board b in all) if (b.t != null && !old.ContainsKey(b.t)) old[b.t] = b;
                foreach (SpriteRenderer r in Object.FindObjectsOfType<SpriteRenderer>()) Add(r.transform, cam, old, fresh);
                foreach (MeshFilter m in Object.FindObjectsOfType<MeshFilter>()) { Mesh s = m.sharedMesh; if (s != null && s.vertexCount <= 8 && m.GetComponent<MeshRenderer>() != null) Add(m.transform, cam, old, fresh); }
                all.Clear(); all.AddRange(fresh); float ms = (float)w.Elapsed.TotalMilliseconds; listEvery = Mathf.Clamp(ms * .5f, 5, 60); nextList = Time.unscaledTime + listEvery;
            }
            float dc = camKnown ? Mathf.DeltaAngle(camWas, camYaw) : 0; camWas = camYaw; camKnown = true; bool turned = Mathf.Abs(dc) > 8; int n = 0;
            foreach (Board b in all)
            {
                if (b.t == null) continue; bool flat; float y = YawOf(b.t, out flat); float ds = Mathf.DeltaAngle(b.yaw, y); b.yaw = y; if (flat || !turned) { if (b.on) n++; continue; }
                if (Mathf.Abs(ds - dc) < 2.5f) { if (++b.hits >= 2) b.on = true; } else if (Mathf.Abs(ds - dc) > 10) { b.hits = 0; b.on = false; }
                if (b.on) n++;
            }
            used.Clear(); foreach (Board b in all) if (b.on && b.t != null && !Below(b.t)) used.Add(b);
            if (n != count && n > 0 && (!said || Cfg.B("Debug", false))) { said = true; Native.guvr_log("sprites turn with the game's camera: they face the player's head now (" + n + ")"); } count = n;
        }
        static void Add(Transform t, Transform cam, Dictionary<Transform, Board> old, List<Board> to)
        {
            if (t.IsChildOf(cam) || t.gameObject.layer == 5 || !t.gameObject.activeInHierarchy) return; Board b; if (!old.TryGetValue(t, out b)) { b = new Board(); b.t = t; bool flat; b.yaw = YawOf(t, out flat); } old.Remove(t); to.Add(b);
        }
        // a sprite below another one that turns already turns along with it
        static bool Below(Transform t) { foreach (Board o in all) if (o.on && o.t != null && o.t != t && t.IsChildOf(o.t)) return true; return false; }

        // eye: the middle between the player's eyes in the world. camYaw: where the game's camera looked when the game turned its sprites
        public static void On(Vector3 eye, float camYaw)
        {
            foreach (Board b in used)
            {
                if (b.t == null || !b.t.gameObject.activeInHierarchy) continue; Vector3 d = b.t.position - eye; d.y = 0; if (d.sqrMagnitude < 1e-6f) continue;
                b.keep = b.t.rotation; float to = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; b.t.rotation = Quaternion.Euler(0, Mathf.DeltaAngle(camYaw, to), 0) * b.keep; b.hits = b.hits | 0x10000;
            }
        }
        public static void Off() { for (int i = used.Count - 1; i >= 0; i--) { Board b = used[i]; if ((b.hits & 0x10000) == 0) continue; b.hits &= 0xFFFF; if (b.t != null) b.t.rotation = b.keep; } }
#endif
    }
}
