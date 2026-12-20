// Third person games through the eyes of the character: finds the player's body and its head bone, puts the camera there and hides the head while the eyes are drawn.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GUVR
{
    static class Body
    {
        static Transform root, head, model; static bool sure; static Vector3 local, headScale; static bool smooth, hidden; static float next, size = 1.7f; static string told = "";
        // Who the player is must not change because somebody else walks into the picture. It is proven by the stick: whoever walks when it is pushed is the one. After that only a new scene can change it.
        static bool proven; static readonly List<int> others = new List<int>(); static string known = ""; static Vector3 watchAt, watchCam; static float watched, gone = -1;
        public static Transform Root { get { return root; } } public static Vector3 HeadAt { get { return head != null ? head.position : Vector3.zero; } } public static Vector3 At { get { return root != null ? root.position : Vector3.zero; } }
        public static void Forget() { Show(); head = root = model = null; proven = sure = smooth = false; others.Clear(); known = ""; next = 0; gone = -1; told = ""; }
        public static void Watch(bool walking, Vector3 cam, float dt)
        {
            if (proven || root == null || !root.gameObject.activeInHierarchy) return; if (!walking || Time.timeScale == 0) { watched = 0; return; } if (watched == 0) { watchAt = root.position; watchCam = cam; } watched += dt; if (watched < 1.2f) return; watched = 0;
            float own = Flatly(root.position - watchAt), view = Flatly(cam - watchCam), near = size * .35f; if (own > near && own < size * 25) { proven = true; known = root.name; Native.guvr_log("own eyes: " + root.name + " walks with the stick, that is the player"); }
            else if (view > near * 2 && own < near * .2f && /* a camera that only swings round the figure is no walking */ Mathf.Abs(Flatly(cam - root.position) - Flatly(watchCam - watchAt)) > near) { others.Add(root.GetInstanceID()); Native.guvr_log("own eyes: " + root.name + " stands still while the player walks, somebody else"); Show(); head = root = model = null; sure = smooth = false; next = 0; }
        }
        // A plane, a car, a ship: it keeps moving although nobody touches the stick, and it never stands still like somebody on foot. Its stick must reach the game as it is, and the view goes along with it.
        public static bool Riding; static Transform rideRoot; static Vector3 rideAt; static float rideT; static int rideGo, rideStill; static bool rested;
        public static void Ride(bool idle, float dt)
        {
            if (root != rideRoot) { rideRoot = root; Riding = rested = false; rideGo = rideStill = 0; rideT = 0; } if (root == null || !sure || !root.gameObject.activeInHierarchy || Time.timeScale == 0 || !idle) { rideT = 0; return; }
            if (rideT == 0) rideAt = root.position; rideT += dt; if (rideT < .5f) return; float v = Flatly(root.position - rideAt) / rideT / Mathf.Max(size, .5f); rideT = 0; if (v > 200) return;
            if (v > 1.5f) { rideGo++; rideStill = 0; } else if (v < .15f && ++rideStill >= 2) { if (Riding) Native.guvr_log("own eyes: on foot again"); rested = true; Riding = false; rideGo = 0; }
            if (!Riding && rideGo >= (rested ? 10 : 3)) { Riding = true; Native.guvr_log("own eyes: " + root.name + " moves by itself, a vehicle. The sticks go to the game as they are"); }
        }
        static float Flatly(Vector3 v) { v.y = 0; return v.magnitude; }
        public static bool On { get { return Cfg.B("BodyView", false); } }

        public static bool Marked(Transform t) { for (; t != null; t = t.parent) { string n = t.name.ToLowerInvariant(); if (Bare.Tag(t.gameObject) == "Player" || n.Contains("player") || n.Contains("hero") || n.Contains("protagonist")) return true; } return false; }
        static int Depth(Transform t) { int d = 0; for (; t != null; t = t.parent) d++; return d; }
        static Transform HeadOf(SkinnedMeshRenderer r, Animator a)
        {
            if (a != null && a.isHuman) { Transform h = a.GetBoneTransform(HumanBodyBones.Head); if (h != null) return h; }
            Transform best = null; foreach (Transform b in r.bones) { if (b == null) continue; string n = b.name.ToLowerInvariant(); if (!n.Contains("head") || n.Contains("headlight") || n.Contains("forehead") || n.Contains("end") || n.Contains("nub")) continue; if (best == null || Depth(b) < Depth(best)) best = b; } return best;
        }
        static void Find(Vector3 cam, Quaternion rot)
        {
            Transform bestRoot = null, bestHead = null, bestModel = null; bool bestSure = false; float best = 0; SkinnedMeshRenderer skin = null;
            foreach (SkinnedMeshRenderer r in UnityEngine.Object.FindObjectsOfType<SkinnedMeshRenderer>())
            {
                if (!r.enabled) continue; Animator a = r.GetComponentInParent<Animator>(); Transform h = HeadOf(r, a); if (h == null) continue;
                float d = Vector3.Distance(h.position, cam), side = Vector3.Angle(rot * Vector3.forward, h.position - cam); CharacterController c = r.GetComponentInParent<CharacterController>(); Rigidbody b = r.GetComponentInParent<Rigidbody>();
                float score = 60 - d * 2 - side + (Marked(r.transform) ? 80 : 0) + (c != null ? 30 : b != null ? 15 : 0) + (h == head ? 60 : 0); if (d > 40 || score <= best) continue; Transform top = c != null ? c.transform : b != null ? b.transform : a != null ? a.transform : r.transform.parent != null ? r.transform.parent : r.transform; if (others.Contains(top.GetInstanceID())) continue; if (known != "" && top.name == known) { score += 200; if (score <= best) continue; }
                best = score; bestHead = h; bestModel = a != null ? a.transform : null; bestSure = c != null || Marked(r.transform); bestRoot = c != null ? c.transform : b != null ? b.transform : a != null ? a.transform : r.transform.parent != null ? r.transform.parent : r.transform; skin = r;
            }
            if (bestHead != head) { Show(); smooth = false; if (skin != null) { Vector3 e = skin.bounds.size; size = Mathf.Clamp(Mathf.Max(e.x, Mathf.Max(e.y, e.z)), .3f, 12f); } }
            head = bestHead; root = bestRoot; model = bestModel != null && root != null && bestModel.IsChildOf(root) ? bestModel : root; sure = bestSure; if (head != lastHead) { lastHead = head; refused = 0; } string s = head == null ? "no character with a head found" : "character: " + root.name + ", head " + head.name + ", size " + size.ToString("F1"); if (s != told) { told = s; Native.guvr_log("own eyes: " + s); }
        }
        static Quaternion Flat(Quaternion q) { return Quaternion.Euler(0, Rig.Yaw(q), 0); }

        // now and then is enough while the known figure is still there
        public static void Search(Vector3 cam, Quaternion rot) { bool exists = head != null && root != null, there = exists && head.gameObject.activeInHierarchy; if (there) gone = -1; else if (exists && gone < 0) gone = Time.unscaledTime;
            if (exists && proven && (there || Time.unscaledTime - gone < 8)) return; /* switched off for a moment, in a vehicle or a film */ if (there && Time.unscaledTime < next) return; next = Time.unscaledTime + 10; Transform was = root; Find(cam, rot); if (root != was) proven = false; }
        public static bool Figure { get { return sure && head != null && root != null && head.gameObject.activeInHierarchy; } }
        // Standing still, the figure turns to where the player turned with body or stick. True when it looks there. Games that turn it back every frame are left alone.
        static Transform lastHead; static int refused; static float before, wanted; static bool turned;
        public static bool Face(Camera cam, float yaw, float dt)
        {
            if (!Figure || refused > 25 || cam == null || cam.transform.IsChildOf(root)) return true; float now = Rig.Yaw(model.rotation); if (turned && Mathf.Abs(Mathf.DeltaAngle(wanted, before)) > 1 && Mathf.Abs(Mathf.DeltaAngle(now, before)) < Mathf.Abs(Mathf.DeltaAngle(now, wanted))) { if (++refused == 26) Native.guvr_log("the game turns the figure back, left alone"); } turned = false;
            float d = Mathf.DeltaAngle(now, yaw); if (Mathf.Abs(d) < 3) return true; float step = Mathf.Clamp(d, -420 * dt, 420 * dt); root.Rotate(0, step, 0, Space.World); Rigidbody b = root.GetComponent<Rigidbody>(); if (b != null) b.rotation = root.rotation; before = now; wanted = now + step; turned = true; return false;
        }

        // The animated head nods and sways with every step. Only its slow movement is followed, the position comes from the body.
        public static bool Eye(Vector3 cam, Quaternion rot, float dt, out Vector3 eye)
        {
            eye = cam; if (head == null || root == null || !head.gameObject.activeInHierarchy) return false;
            Quaternion y = Flat(root.rotation); Vector3 want = Quaternion.Inverse(y) * (head.position - root.position); if (!smooth || (want - local).magnitude > size * .6f) { local = want; smooth = true; } else local = Vector3.Lerp(local, want, 1 - Mathf.Exp(-dt * 4));
            float k = size / 1.75f; eye = root.position + y * (local + new Vector3(0, Cfg.F("BodyUp", .08f), Cfg.F("BodyForward", .05f)) * k); return true;
        }
        // Skinned meshes are computed between the last script and the rendering, so the head has to shrink before that.
        public static void Hide() { Turn(); if (!On || hidden || head == null || Rig.I == null || !Rig.I.InBody || !Cfg.B("HideHead", true)) return; headScale = head.localScale; head.localScale = Vector3.one * .0001f; hidden = true; }
        public static void Show() { Unturn(); if (!hidden) return; hidden = false; if (head != null) head.localScale = headScale; }
        // Through the eyes of the figure the body hangs below the player's eyes: while the eyes are drawn it is turned to where the player looks, about the eyes. Many games keep
        // the figure facing their own way (or turn it back), and looking down the body would stand crosswise. The game never sees the turn: right after the eyes it is back.
        static bool turnedOn; static Vector3 turnPos; static Quaternion turnRot; static Transform turnT;
        static void Turn()
        {
            if (turnedOn || !On || Riding || Time.timeScale == 0 || model == null || head == null || Rig.I == null || !Rig.I.InBody || !Cfg.B("BodyFollowsView", true)) return; float d = Mathf.DeltaAngle(Rig.Yaw(model.rotation), Rig.I.LookYaw); if (Mathf.Abs(d) < .5f) return;
            turnT = model; turnPos = model.position; turnRot = model.rotation; turnedOn = true; Vector3 o = head.position; /* about its own head: the eyes are placed from the head, so they stay where they are */ Quaternion q = Quaternion.Euler(0, d, 0); model.position = o + q * (turnPos - o); model.rotation = q * turnRot;
        }
        static void Unturn() { if (!turnedOn) return; turnedOn = false; if (turnT != null) { turnT.position = turnPos; turnT.rotation = turnRot; } }
    }
}
