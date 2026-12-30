using System;

namespace GUVR
{
    internal struct HandInputGate
    {
        enum State { NeverTracked, Tracking, Interrupted }
        State state;
        bool stickInterrupted;

        // Invalid samples cannot re-arm either gate, even when XR focus loss zeroes the sample.
        public bool Filter(float[] sample, int hand, int physicalHand, float deadzone, out bool lost)
        {
            // guvr_input swaps poses and actions for left-handed play, except the Menu slots.
            int offset = hand * 24, menu = physicalHand * 24 + 22;
            bool valid = sample[offset] > .5f;
            lost = !valid && state == State.Tracking;
            if (lost) state = State.Interrupted;
            if (!valid && state == State.Interrupted) stickInterrupted = true;

            bool blocked = state == State.Interrupted;
            if (blocked)
            {
                if (valid && ActionsNeutral(sample, offset, menu)) state = State.Tracking;
                Array.Clear(sample, offset + 15, 2);
                Array.Clear(sample, offset + 19, 3);
                sample[menu] = sample[offset + 23] = 0;
            }
            else if (valid) state = State.Tracking;

            if (stickInterrupted)
            {
                // Keep the two axes together. Consume their first valid centered sample.
                deadzone = Math.Min(.75f, Math.Max(.1f, deadzone));
                if (valid && Math.Abs(sample[offset + 17]) <= deadzone &&
                             Math.Abs(sample[offset + 18]) <= deadzone)
                    stickInterrupted = false;
                sample[offset + 17] = sample[offset + 18] = 0;
            }
            return blocked;
        }

        static bool ActionsNeutral(float[] sample, int hand, int menu)
        {
            for (int i = 15; i < 17; i++)
                if (!(Math.Abs(sample[hand + i]) <= .1f)) return false;
            for (int i = 19; i < 22; i++)
                if (!(Math.Abs(sample[hand + i]) < .5f)) return false;
            return Math.Abs(sample[menu]) < .5f; // Touch is passive and need not be released.
        }
    }
}
