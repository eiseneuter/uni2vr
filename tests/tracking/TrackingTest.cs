using System;
using GUVR;

static class TrackingTest
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void Sample(float[] v, int hand, bool valid, float trigger, float x, float click)
    {
        v[hand] = valid ? 1 : 0;
        v[hand + 1] = 2;
        v[hand + 15] = trigger;
        v[hand + 17] = x;
        v[hand + 19] = click;
        v[hand + 23] = 1;
    }

    static void Filter(ref HandInputGate gate, float[] v, int hand, bool blocked, bool lost, bool swapped = false, bool? stickBlocked = null, float? deadzone = null)
    {
        bool interrupted;
        float[] before = (float[])v.Clone();
        int physical = swapped ? 1 - hand / 24 : hand / 24;
        Check(gate.Filter(v, hand / 24, physical, deadzone ?? (hand == 0 ? .24f : .12f), out interrupted) == blocked, "Unexpected gate state");
        Check(interrupted == lost, "Unexpected loss edge");
        for (int i = 0; i < v.Length; i++)
        {
            bool action = i >= hand + 15 && i <= hand + 21 || i == hand + 23 || i == physical * 24 + 22;
            bool suppress = i == hand + 17 || i == hand + 18 ? stickBlocked ?? blocked : blocked && action;
            float expected = suppress ? 0 : before[i];
            Check(v[i] == expected, "Unexpected value at index " + i);
        }
    }

    static void CheckStickRecovery(int axis, float deflection)
    {
        var v = new float[48];
        var gate = new HandInputGate();
        const int hand = 24;
        int stick = hand + axis;

        Sample(v, hand, true, 0, 0, 0);
        v[stick] = deflection;
        Filter(ref gate, v, hand, false, false);
        Array.Clear(v, hand, 24);
        Filter(ref gate, v, hand, true, true);
        Filter(ref gate, v, hand, true, false); // Invalid zeros cannot release the stick.

        Sample(v, hand, true, 0, 0, 0);
        v[stick] = deflection;
        Filter(ref gate, v, hand, true, false); // Consume the action-neutral sample.
        for (int i = 0; i < 4; i++)
        {
            Sample(v, hand, true, .8f, 0, 1);
            v[stick] = deflection;
            v[40] = .9f;
            v[44] = v[45] = v[46] = 1;
            Filter(ref gate, v, hand, false, false, stickBlocked: true);
        }

        // A second loss still produces an edge while the stick is waiting for neutral.
        Array.Clear(v, hand, 24);
        Filter(ref gate, v, hand, true, true);
        Filter(ref gate, v, hand, true, false);
        Sample(v, hand, true, 0, 0, 0);
        v[stick] = deflection;
        Filter(ref gate, v, hand, true, false);
        v[stick] = .11f;
        Filter(ref gate, v, hand, false, false, stickBlocked: true); // Consume stick neutral.
        v[stick] = deflection;
        Filter(ref gate, v, hand, false, false);
    }

    public static void Main()
    {
        var v = new float[48];
        var left = new HandInputGate();
        var right = new HandInputGate();

        Sample(v, 0, true, .8f, -.8f, 1);
        Sample(v, 24, false, .9f, .9f, 1);
        Filter(ref left, v, 0, false, false);
        Filter(ref right, v, 24, false, false); // Never tracked, with live actions.
        Sample(v, 24, true, .9f, .9f, 1);
        Filter(ref right, v, 24, false, false); // A first valid sample may be held.

        Sample(v, 24, false, .9f, .9f, 1);
        Filter(ref right, v, 24, true, true);   // Invalid pose can carry live actions.
        Filter(ref left, v, 0, false, false);
        Array.Clear(v, 24, 24);
        Filter(ref right, v, 24, true, false); // Invalid zeros cannot re-arm.
        Sample(v, 24, true, .9f, .9f, 1);
        Filter(ref right, v, 24, true, false);
        Sample(v, 24, true, 0, -.8f, 0);
        v[40] = .8f; // A held grip still blocks action recovery.
        Filter(ref right, v, 24, true, false);
        Sample(v, 24, true, 0, 0, 0);
        v[46] = 1;
        Filter(ref right, v, 24, true, false); // A held menu button still blocks.
        Sample(v, 24, true, .02f, -.04f, 0);
        Filter(ref right, v, 24, true, false, stickBlocked: false); // Consume the fresh action-neutral sample.
        Sample(v, 24, true, .9f, .9f, 1);
        Filter(ref right, v, 24, false, false);

        Array.Clear(v, 0, v.Length);
        Filter(ref left, v, 0, true, true);    // XR focus loss zeroes both hands.
        Filter(ref right, v, 24, true, true);
        Sample(v, 0, true, .8f, -.8f, 1);
        Sample(v, 24, true, 0, 0, 0);
        Filter(ref left, v, 0, true, false);
        Filter(ref right, v, 24, true, false);
        Sample(v, 24, true, .9f, .9f, 1);
        Filter(ref right, v, 24, false, false); // Each hand re-arms independently.
        Sample(v, 0, true, .8f, -.8f, 1);
        Filter(ref left, v, 0, true, false);
        Sample(v, 0, true, 0, 0, 0);
        Filter(ref left, v, 0, true, false);
        Sample(v, 0, true, .8f, -.8f, 1);
        Filter(ref left, v, 0, false, false);
        // Left-handed input puts the physical left pose in the second block, but Menu stays at 22.
        Sample(v, 0, false, 1, 1, 1);
        Sample(v, 24, true, 1, 1, 1);
        v[22] = 1;
        Filter(ref right, v, 0, true, true, true);
        Check(v[22] == 1, "Physical right loss swallowed left Menu");
        Filter(ref left, v, 24, false, false, true);
        Sample(v, 0, true, 0, 0, 0);
        Filter(ref right, v, 0, true, false, true);
        Filter(ref right, v, 0, false, false, true); // Left Menu cannot block right recovery.
        Sample(v, 24, false, 1, 1, 1);
        Filter(ref left, v, 24, true, true, true);
        Check(v[22] == 0, "Physical left loss leaked Menu");
        Sample(v, 24, true, 0, 0, 0);
        v[22] = 1;
        Filter(ref left, v, 24, true, false, true);
        v[22] = 1;
        Filter(ref left, v, 24, true, false, true); // Held Menu cannot re-arm.
        Filter(ref left, v, 24, true, false, true);
        v[22] = 1;
        Filter(ref left, v, 24, false, false, true);
        CheckStickRecovery(17, .16f); // Persistent drift on X.
        CheckStickRecovery(18, -.16f); // Persistent drift on Y.
        CheckStickRecovery(18, -.9f);  // Stick held through tracking loss.
        // Physical left, swapped to the logical right. Menu is still at 22.
        var swappedGate = new HandInputGate();
        Array.Clear(v, 0, v.Length);
        Sample(v, 24, true, 0, 0, 0);
        Filter(ref swappedGate, v, 24, false, false, true);
        Sample(v, 24, false, 0, 0, 0);
        Filter(ref swappedGate, v, 24, true, true, true);
        Sample(v, 24, true, 0, .35f, 0);
        Filter(ref swappedGate, v, 24, true, false, true);
        Sample(v, 24, true, 0, .35f, 1);
        v[22] = 1;
        Filter(ref swappedGate, v, 24, false, false, true, true);
        Sample(v, 24, true, 0, .19f, 0);
        Filter(ref swappedGate, v, 24, false, false, true, true, .20f);
        Sample(v, 24, true, 0, .55f, 0);
        Filter(ref swappedGate, v, 24, false, false, true, false, .20f);
        Console.WriteLine("Tracking gate tests passed.");
    }
}
