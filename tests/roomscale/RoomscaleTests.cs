using System;
using GUVR;
using UnityEngine;
using Sample = GUVR.RoomscaleMotion.Sample;

static class RoomscaleTests
{
    static int checks;

    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        checks++;
    }

    static void Near(Vector3 got, Vector3 expected, string name)
    {
        Check((got - expected).magnitude < .00001f, name + " got " + got.ToString("F5"));
    }

    static Sample Frame(int frame, float x)
    {
        return new Sample {
            frame = frame, camera = 1, motor = 2, scale = 2, dt = .02f, levelTime = 10 + frame * .02f,
            head = new Vector3(x, 1.7f, 0), body = new Vector3(10, 0, 5),
            room = Quaternion.Euler(0, 90, 0),
            floor = new RoomscaleMotion.Support { id = 3, rotation = Quaternion.identity },
            parent = new RoomscaleMotion.Support { id = 4, rotation = Quaternion.identity }
        };
    }

    static RoomscaleMotion Start()
    {
        var policy = new RoomscaleMotion();
        Check(!policy.Begin(Frame(1, 0)), "first sample is a baseline");
        return policy;
    }

    static void Skip(Sample sample, string name)
    {
        var policy = Start();
        Check(!policy.Begin(sample) && !policy.Active, name);
        Vector3 game = Vector3.right;
        Check(!policy.Add(Frame(3, 0), ref game), name + " sent no movement");
        Near(game, Vector3.right, "unchanged argument");
    }

    static RoomscaleMotion Queued()
    {
        var policy = Start();
        Sample step = Frame(2, .05f);
        step.head.y -= .04f;
        Check(policy.Begin(step), "walk queued");
        return policy;
    }

    static void Refuse(Sample live, string name)
    {
        var policy = Queued();
        Vector3 game = Vector3.right;
        Check(!policy.Add(live, ref game), name);
        Near(game, Vector3.right, "unchanged motion on " + name);
        Check(!policy.Add(Frame(3, 0), ref game), "no replay after " + name);
    }

    enum Flags { Sides = 1, Below = 4 }
    class Verified
    {
        public Flags Move(Vector3 v) { return Move_Injected(ref v); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)]
        private extern Flags Move_Injected(ref Vector3 v);
    }
    class StaticSelf
    {
        public Flags Move(Vector3 v) { return Move_Injected(IntPtr.Zero, ref v); }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.InternalCall)]
        private static extern Flags Move_Injected(IntPtr self, ref Vector3 v);
    }
    class Managed
    {
        public Flags Move(Vector3 v) { return Move_Injected(ref v); }
        private Flags Move_Injected(ref Vector3 v) { return Flags.Below; }
    }

    static void Main()
    {
        Check(RoomscaleBinding.Find(typeof(Verified), typeof(Flags)) != null, "verified instance binding");
        Check(RoomscaleBinding.Find(typeof(StaticSelf), typeof(Flags)) == null, "native self unsupported");
        Check(RoomscaleBinding.Find(typeof(Managed), typeof(Flags)) == null, "managed lookalike refused");
        Check(RoomscaleBinding.Find(typeof(Verified), typeof(DayOfWeek)) == null, "wrong flags refused");
        Check(RoomscaleBinding.Find(typeof(CharacterController), typeof(Flags)) == null, "IL2CPP has no binding");

        var policy = Queued();
        Vector3 moved, motion = new Vector3(0, -.02f, 0);
        Sample live = Frame(3, 0), other = live;
        other.motor++;
        Check(!policy.Add(other, ref motion), "other motor ignored");
        Check(!policy.Add(Frame(2, 0), ref motion), "same frame ignored");
        Check(!policy.Begin(Frame(2, .09f)), "duplicate sample ignored");
        Check(policy.Add(live, ref motion), "next game call");
        Near(motion, new Vector3(0, -.02f, -.1f), "yaw, scale, preserved gravity");
        Check(!policy.Add(live, ref motion), "no nested add");
        Vector3 taken = new Vector3(.03f, .12f, -.04f);
        Vector3 accepted = policy.Finish(live.body + taken, true, out moved);
        Near(accepted, new Vector3(.02f, 0, .015f), "partial slide and step up");
        Near(moved, new Vector3(.03f, 0, -.04f), "filters ignore vertical movement");
        Near(moved + live.room * (Vector3.right * .05f - accepted) * live.scale, new Vector3(0, 0, -.1f), "body plus residual");
        Near(policy.Finish(live.body + taken, false, out moved), Vector3.zero, "single consumption");
        Check(!policy.Add(live, ref motion), "multiple calls in one frame");
        live.head.x = .06f;
        live.body += taken + Vector3.right * .1f;
        Check(policy.Begin(live), "ordinary game locomotion between samples");
        live.frame++;
        motion = Vector3.zero;
        Check(policy.Add(live, ref motion), "second step");
        Near(motion, new Vector3(0, 0, -.02f), "no replay or game input in request");
        Near(policy.Finish(live.body, true, out moved), Vector3.zero, "blocked");
        Check(!policy.Begin(live), "blocked motion is not retried");

        Vector3 game = new Vector3(.2f, -.08f, -.15f);
        Vector3 room = new Vector3(0, 0, -.1f);
        live = Frame(3, 0);
        live.body.x += .2f;
        policy = Queued();
        motion = game;
        Check(policy.Add(live, ref motion), "moving player");
        Near(motion, game + room, "combined move");
        Near(policy.Finish(live.body + motion, false, out moved), Vector3.right * .05f, "only headset motion accepted");
        Near(moved, room, "no game displacement in camera correction");

        foreach (Vector3 result in new Vector3[] { game, Vector3.zero, game * .5f, room, game + room * .3f })
        {
            policy = Queued();
            motion = game;
            Check(policy.Add(live, ref motion), "moving near wall");
            Near(policy.Finish(live.body + result, true, out moved), Vector3.zero, "ambiguous combined collision");
            Near(moved, Vector3.zero, "no game movement removed");
        }
        policy = Queued();
        motion = -room;
        Check(policy.Add(live, ref motion), "opposing game movement");
        Near(policy.Finish(live.body, false, out moved), Vector3.zero, "cancelled movement gets no credit");
        policy = Queued();
        motion = game;
        Check(policy.Add(live, ref motion), "unreported blocking");
        Near(policy.Finish(live.body + game, false, out moved), Vector3.zero, "ordinary movement alone gets no credit");

        policy = Queued();
        motion = game;
        Check(policy.Add(live, ref motion), "moving over a small lateral correction");
        Near(policy.Finish(live.body + motion + Vector3.right * .001f, false, out moved), Vector3.right * .05f, "lateral game adjustment preserved");
        Near(moved, room, "filters preserve lateral adjustment");

        policy = Start();
        Sample step = Frame(2, 0);
        step.head.y += .06f;
        Check(!policy.Begin(step), "crouch");
        Check(policy.Begin(Frame(3, .04f)), "horizontal step");
        policy.Reset();
        Check(!policy.Add(Frame(4, 0), ref motion), "teardown cancels pending step");
        Check(!policy.Begin(Frame(4, .08f)), "menu, tracking loss or recenter");
        Check(policy.Begin(Frame(5, .1f)), "walk again");
        motion = Vector3.zero;
        Check(policy.Add(Frame(6, 0), ref motion), "resume");
        Near(motion, new Vector3(0, 0, -.04f), "only new step");
        Near(policy.Finish(step.body + Vector3.right, false, out moved), Vector3.zero, "teleport during sweep");
        Check(!policy.Begin(Frame(6, .11f)), "discard interrupted sweep");

        policy = Queued();
        Check(!policy.Begin(Frame(3, .07f)), "missing game call rebases");
        Check(!policy.Add(Frame(4, 0), ref motion), "late call ignored");
        Check(policy.Begin(Frame(4, .08f)), "resume after interruption");
        motion = Vector3.zero;
        Check(policy.Add(Frame(5, 0), ref motion), "resumed call");
        Near(motion, new Vector3(0, 0, -.02f), "new motion after interruption");
        Near(policy.Finish(new Vector3(float.NaN, 0, 0), false, out moved), Vector3.zero, "nonfinite result ignored");
        Check(!policy.Active, "invalid motor result resets history");
        policy = Queued();
        motion = Vector3.zero;
        Check(policy.Add(live, ref motion), "interrupted sweep");
        policy.Reset();
        Near(policy.Finish(live.body + motion, false, out moved), Vector3.zero, "teardown during sweep");
        policy = Queued();
        motion.x = float.NaN;
        Check(!policy.Add(live, ref motion), "invalid game argument");

        Refuse(Frame(4, 0), "late frame");
        live = Frame(3, 0); live.dt = .11f; Refuse(live, "long game step");
        live = Frame(3, 0); live.body.z = float.NaN; Refuse(live, "invalid position at call");
        live = Frame(3, 0); live.camera++; Refuse(live, "camera changed before call");
        live = Frame(3, 0); live.body.x += 2; Refuse(live, "teleport before call");
        live = Frame(3, 0); live.parent.id++; Refuse(live, "reparented before call");
        live = Frame(3, 0); live.floor.position.y += .01f; Refuse(live, "lift before call");
        live = Frame(3, 0); live.levelTime = .02f; Refuse(live, "scene load before call");
        live = Frame(3, 0); live.scale++; Refuse(live, "scale changed before call");

        policy = Start();
        step = Frame(2, .05f);
        step.floor.position.y += .01f;
        Check(!policy.Begin(step), "moving platform rebases");
        Sample next = Frame(3, .07f);
        next.floor = step.floor;
        Check(policy.Begin(next), "platform stopped");
        live = next; live.frame++;
        motion = Vector3.zero;
        Check(policy.Add(live, ref motion), "stopped platform");
        Near(motion, new Vector3(0, 0, -.04f), "no catch-up after platform motion");

        Skip(Frame(3, .05f), "skipped frame");
        Skip(Frame(2, .4f), "tracking jump");
        Skip(Frame(2, float.NaN), "bad pose");
        step = Frame(2, .05f); step.dt = .2f; Skip(step, "long stall");
        step = Frame(2, .05f); step.motor++; Skip(step, "changed controller");
        step = Frame(2, .05f); step.camera++; Skip(step, "changed camera");
        step = Frame(2, .05f); step.scale = 1; Skip(step, "scale change");
        step = Frame(2, .05f); step.scale = 0; Skip(step, "invalid scale");
        step = Frame(2, .05f); step.body.z += 5; Skip(step, "teleport");
        step = Frame(2, .05f); step.levelTime = .01f; Skip(step, "scene load");
        step = Frame(2, .05f); step.floor.id++; Skip(step, "new platform");
        step = Frame(2, .05f); step.floor.position.y += .01f; Skip(step, "moving floor");
        step = Frame(2, .05f); step.parent.rotation = Quaternion.Euler(0, 1, 0); Skip(step, "turning parent");
        step = Frame(2, .05f); step.parent.id = 0; Skip(step, "reparenting");
        Console.WriteLine("Roomscale passed " + checks + " checks.");
    }
}
