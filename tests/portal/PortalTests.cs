using System;
using UnityEngine;

namespace GUVR
{
    static class PortalTests
    {
        static int checks;
        static readonly Quaternion front = Quaternion.identity;
        static readonly Vector3 left = new Vector3(-.032f, 0, 0), right = -left;
        static readonly float[] frame = {
            0,0,0,0,0,0,1, 0,0,0,0,0,0,1,
            -1.2f,.9f,1.1f,-.8f, -.9f,1.2f,.8f,-1.1f, 1
        };

        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            checks++;
        }

        static void Near(float actual, float expected, string name)
        {
            Check(Math.Abs(actual - expected) < .00002f, name + " got " + actual + ", expected " + expected);
        }

        static Vector2 Project(StereoPortal.View view, Vector3 point)
        {
            Vector3 p = point - view.offset;
            Vector4 clip = view.Projection(.1f, 100) * new Vector4(p.x, p.y, -p.z, 1);
            return new Vector2(clip.x / clip.w, clip.y / clip.w);
        }

        static void Corners(StereoPortal portal, int eye, Vector3 pos, Quaternion rot)
        {
            StereoPortal.View v = portal.eyes[eye];
            int k = 14 + eye * 4;
            foreach (float x in new float[] { -1, 1 })
            foreach (float y in new float[] { -1, 1 })
            {
                Vector3 corner = new Vector3(.9f * x, .50625f * y, 2);
                Vector2 ndc = Project(v, corner);
                Near(ndc.x, x, "game horizontal edge");
                Near(ndc.y, y, "game vertical edge");

                // vicon samples Unity at (0,0) on the bottom left and
                // (1,1) on the top right. Check the rays against both FOVs.
                Vector3 ray = Quaternion.Inverse(rot) * (portal.Origin + portal.Facing * corner - pos);
                float w = v.center.w + (x * v.right.w + y * v.up.w) / 2;
                float u = .5f + .5f * (v.center.x + (x * v.right.x + y * v.up.x) / 2) / w;
                float b = .5f + .5f * (v.center.y + (x * v.right.y + y * v.up.y) / 2) / w;
                Near(w, ray.z, "clip depth");
                Near(u, (ray.x / ray.z - frame[k]) / (frame[k + 1] - frame[k]), "eye U");
                Near(b, (ray.y / ray.z - frame[k + 3]) / (frame[k + 2] - frame[k + 3]), "eye V");
            }
        }

        static void Main()
        {
            Check(Controls.SelectMode(false, 0, false, true) == Controls.Mode.Aim, "default steering");
            Check(Controls.SelectMode(true, 0, false, true) == Controls.Mode.Pad, "portal keeps game steering");
            Check(Controls.SelectMode(true, 0, true, true) == Controls.Mode.Menu, "portal menu stays interactive");
            Check(Controls.SelectMode(true, 1, false, false) == Controls.Mode.Menu, "forced pointer");
            Check(Controls.SelectMode(true, 2, true, true) == Controls.Mode.Pad, "forced pad");
            Check(Controls.SelectMode(false, 0, false, true) == Controls.Mode.Aim, "restore steering on exit");

            Check(Controls.SuspendGameplay(true, Controls.Mode.Pad), "no simulated gamepad in portal");
            Check(Controls.SuspendGameplay(true, Controls.Mode.Aim), "no immersive aim in portal");
            Check(Controls.SuspendGameplay(true, Controls.Mode.Menu), "portal pointer cannot forward gamepad mappings");
            Check(!Controls.SuspendGameplay(false, Controls.Mode.Pad), "restore gamepad on exit");
            Check(!Controls.SuspendGameplay(false, Controls.Mode.Aim), "restore immersive aim on exit");

            StereoPortal portal = new StereoPortal();
            portal.Recenter(Vector3.zero, front, front);
            Check(portal.Pair(left, right, front, front, frame), "entry");
            Corners(portal, 0, left, front);
            Corners(portal, 1, right, front);
            Vector3 far = new Vector3(0, 0, 4);
            float lx = Project(portal.eyes[0], far).x;
            Near(lx, -.016f / .9f, "left disparity behind plane");
            Near(Project(portal.eyes[1], far).x, -lx, "right disparity");
            Near(Project(portal.eyes[0], new Vector3(0, 0, 1)).x, .032f / .9f, "disparity in front");

            float center = portal.eyes[0].center.x;
            Quaternion yaw = Quaternion.Euler(0, 30, 0);
            Check(portal.Pair(left, right, yaw, yaw, frame), "rotation without position change");
            Near(Project(portal.eyes[0], far).x, lx, "head rotation leaves game camera alone");
            Check(portal.eyes[0].center.x < center, "window moves left in eye when looking right");

            Vector3 lean = new Vector3(.2f, -.1f, .4f);
            Quaternion turn = Quaternion.Euler(-10, 24, 5);
            Check(portal.Pair(lean + left, lean + right, turn, turn, frame), "lean and turn");
            Corners(portal, 0, lean + left, turn);
            Corners(portal, 1, lean + right, turn);
            Near(portal.Center.x, 0, "fixed center");
            Near(portal.Center.z, 2, "fixed depth");
            Near(Project(portal.eyes[0], far).x, (.2f - .032f) * (1 - 1.6f / 3.6f) / .9f, "lean parallax");
            float before = portal.eyes[0].offset.x;
            Check(!portal.Pair(left, right + Vector3.forward * 1.96f, front, front, frame), "one eye too close");
            Near(portal.eyes[0].offset.x, before, "no partial pair");
            Check(!portal.Pair(left + Vector3.forward * 2.1f, right, front, front, frame), "crossed plane");
            Check(portal.Pair(left, right, front, front, frame), "return to window");

            Check(StereoPortal.Tracked(true, left, right, front, front, frame), "current tracked pair");
            Check(!StereoPortal.Tracked(false, left, right, front, front, frame), "cached pose");
            Check(!StereoPortal.Tracked(true, left, left, front, front, frame), "collapsed pair");
            Check(!StereoPortal.Tracked(true, left, right, new Quaternion(), front, frame), "zero orientation");
            Check(!StereoPortal.Tracked(true, left, right * float.NaN, front, front, frame), "bad position");
            float[] bad = (float[])frame.Clone();
            bad[20] = float.PositiveInfinity;
            Check(!StereoPortal.Tracked(true, left, right, front, front, bad), "bad FOV");

            Vector2 uv;
            Check(portal.Hit(new Vector3(-.45f, .253125f, 0), front, out uv), "HUD hit");
            Near(uv.x, .25f, "mouse left");
            Near(uv.y, .25f, "mouse top");
            Check(!portal.Hit(Vector3.zero, new Quaternion(), out uv), "invalid pointer pose");
            Check(!portal.Hit(Vector3.right, front, out uv), "outside window");
            Check(!portal.Hit(Vector3.forward * 3, front, out uv), "behind ray");
            Check(!portal.Hit(Vector3.zero, Quaternion.Euler(0, 90, 0), out uv), "parallel ray");

            Quaternion a = Quaternion.Euler(0, 85, 0), b = Quaternion.Euler(0, 95, 0);
            portal.Recenter(lean, a, b);
            Near(portal.Center.x, lean.x + 2, "recenter between canted eyes");
            Near(portal.Center.y, lean.y, "level window");
            Near(portal.Center.z, lean.z, "new direction");
            Check(portal.Hit(lean, Quaternion.Euler(0, 90, 0), out uv), "recentered pointer");
            Near(uv.x, .5f, "pointer center");
            Vector3 l = lean + portal.Facing * left, r = lean + portal.Facing * right;
            Check(portal.Pair(l, r, a, b, frame), "recentered pair");
            Corners(portal, 0, l, a);
            Corners(portal, 1, r, b);
            portal = new StereoPortal();
            portal.Recenter(Vector3.zero, front, front);
            Check(portal.Pair(left, right, front, front, frame), "re-enter portal");
            Near(portal.Center.x, 0, "previous anchor discarded");
            Near(Project(portal.eyes[0], far).x, lx, "initial disparity restored");
            Console.WriteLine("Stereo Portal passed " + checks + " checks");
        }
    }
}
