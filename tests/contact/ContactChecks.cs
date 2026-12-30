using System;
using GUVR;

static class ContactChecks
{
    static void Expect(bool expected, bool actual, string scenario)
    {
        if (expected != actual) throw new Exception(scenario);
    }

    static void Main()
    {
        var left = new ContactEdge();
        var right = new ContactEdge();
        Expect(false, left.Sample(true, 0f), "Enabling while touching stays quiet");
        Expect(false, left.Sample(false, .01f), "Clear space starts rearming");
        Expect(false, left.Sample(false, .12f), "A clear hand stays quiet");
        Expect(true, left.Sample(true, .13f), "The first touch pulses");
        Expect(false, left.Sample(true, .14f), "Sustained touch stays quiet");
        Expect(false, left.Sample(false, .15f), "One missed sample stays quiet");
        Expect(false, left.Sample(true, .16f), "A brief miss does not rearm");

        right.Sample(false, .14f);
        right.Sample(false, .25f);
        Expect(true, right.Sample(true, .26f), "Hands have independent cooldowns");
        left.Sample(false, .17f);
        left.Sample(false, .28f);
        Expect(false, left.Sample(true, .29f), "Re-entry during cooldown is suppressed");
        Expect(false, left.Sample(true, .45f), "A suppressed touch is never queued");
        left.Sample(false, .46f);
        left.Sample(false, .57f);
        Expect(true, left.Sample(true, .58f), "A fresh touch after cooldown pulses");

        left.Reset();
        Expect(false, left.Sample(true, .60f), "Tracking or menu reset suppresses reacquisition on a surface");
        left.Sample(false, .61f);
        left.Sample(false, .72f);
        Expect(false, left.Sample(true, .73f), "Reset preserves the cooldown");
        left.Sample(false, .90f);
        left.Sample(false, 1.01f);
        Expect(true, left.Sample(true, 1.02f), "A clear hand can rearm after reset");
        Console.WriteLine("Contact edge checks passed.");
    }
}
