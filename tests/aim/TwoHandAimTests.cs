using System;
using UnityEngine;

namespace GUVR
{
    static class TwoHandAimTests
    {
        static void Expect(bool condition, string test)
        {
            if (!condition) throw new Exception(test);
        }

        static void Near(Vector3 actual, Vector3 expected, string test)
        {
            Expect((actual - expected).sqrMagnitude < .000001f, test);
        }

        static void Main()
        {
            var aim = new TwoHandAim();
            Quaternion raw = Quaternion.identity;
            Vector3 origin = new Vector3(.2f, -.2f, .1f);
            Vector3 right = origin + new Vector3(.3f, 0, 0);
            aim.Update(true, .5f, origin, right, raw, .1f);
            Expect(aim.Weight == 0 && aim.GripReserved, "Grip ramp cannot start aim or send Shift");
            aim.Update(true, .8f, origin, right, raw, .04f);
            Expect(aim.Weight == 0 && aim.GripReserved, "Initial hold cannot send LB");
            aim.Update(true, .8f, origin, right, raw, .05f);
            Expect(aim.Weight > 0 && aim.Weight < 1 && aim.GripReserved, "Blend in keeps the grip reserved");
            aim.Update(true, .5f, origin, right, raw, .12f);
            Near(aim.Position(Vector3.zero), origin, "Dominant grip is the pivot");
            Near(aim.Rotation(raw) * Vector3.forward, Vector3.right, "Logical dominant to support");
            Near(aim.Rotation(raw) * Vector3.up, Vector3.up, "Dominant roll reference");

            aim.Update(true, .5f, origin, origin + new Vector3(0, 0, .16f), raw, .01f);
            Vector3 forward = aim.Rotation(raw) * Vector3.forward;
            Expect(aim.Weight == 1 && forward.x > .1f && forward.z > .05f, "Distance hysteresis and rotation smoothing");
            aim.Update(true, .4f, origin, right, raw, .05f);
            Expect(aim.Weight > 0 && aim.Weight < 1, "Grip release blends out");
            aim.Update(true, .4f, origin, right, raw, .06f);
            Near(aim.Rotation(raw) * Vector3.forward, Vector3.forward, "One-handed rotation restored");
            Near(aim.Position(Vector3.zero), Vector3.zero, "One-handed position restored");

            Expect(aim.GripReserved, "Releasing through the key threshold must not press Shift");
            aim.Update(true, 0, origin, right, raw, .01f);
            Expect(!aim.GripReserved, "Neutral grip ends reservation");
            aim.Update(true, 1, origin, origin, raw, .12f);
            aim.Update(true, 1, origin, origin + Vector3.right, raw, .12f);
            Expect(aim.Weight == 0 && !aim.GripReserved, "Unusable geometry leaves regular bindings available");
            aim.Update(true, 1, right, origin, raw, .12f);
            Near(aim.Rotation(raw) * Vector3.forward, -Vector3.right, "Swapping logical grips reverses the line");
            aim.Update(false, 1, right, origin, raw, .01f);
            Expect(aim.Weight == 0 && aim.GripReserved, "Dominant loss stops aim without pressing LB");
            aim.Update(false, 0, right, origin, raw, .01f);
            Expect(!aim.GripReserved, "Neutral during recovery releases the reservation");

            aim.Update(true, 1, origin, origin + Vector3.up * .3f, raw, .12f);
            Near(aim.Rotation(raw) * Vector3.forward, Vector3.up, "Vertical pose uses dominant right for roll");
            aim.Reset();
            Expect(!aim.GripReserved, "Leaving gameplay restores normal grip bindings");
            aim.Update(true, 1, origin, right, raw, .02f);
            Expect(aim.Weight == 0, "Reset clears deliberate-hold time");
            aim.Update(true, 1, origin, right, raw, .12f);
            aim.Update(true, 1, origin, right, raw, .25f);
            Expect(aim.Weight == 0, "Stale frame resets");
            aim.Update(true, 1, origin, new Vector3(float.NaN, 0, 0), raw, .12f);
            Expect(aim.Weight == 0, "Non-finite sample resets");

            Console.WriteLine("Two-hand aim tests passed.");
        }
    }
}
