// Touch controllers -> gamepad / keyboard / mouse.
//   Menu: the right controller points at the UI panel and moves the mouse, trigger = click.
//   Aim:  first person; the hand aims, the game camera follows it with mouse movement, the view stays with the head.
//   Pad:  everything else (third person, vehicles, 2.5D): plain gamepad.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GUVR
{
    class Controls
    {
        public enum Mode { Menu, Aim, Pad }
        public Mode mode = Mode.Pad; public bool firstPerson; public float viewYaw; public bool hasView; public Vector2 cursor; public bool cursorOn, rayOn;
        public bool headAim;   // the head aims in the game, the hand only in menus
        public bool steady;    // third person: the hand aims while the eyes stay
        public Vector3 aimPos; public Quaternion aimRot; public bool handValid;      // right hand, tracking space, Unity axes
        readonly TwoHandAim twoHand = new TwoHandAim();
        public float TwoHandWeight { get { return twoHand.Weight; } }
        public Vector3 PlayAimPos { get { return twoHand.Position(aimPos); } }
        public Quaternion PlayAimRot { get { return twoHand.Rotation(aimRot); } }
        public void ResetTwoHand() { twoHand.Reset(); }

        readonly Rig rig; readonly float[] v = new float[48]; int forced; Mode last = Mode.Pad;
        readonly HandInputGate[] handInput = new HandInputGate[2];

        bool rightBlocked;
        public bool CanPoint { get { return handValid && !rightBlocked; } }

        bool FilterHand(int hand, bool swapped)
        {
            bool lost;
            int physicalHand = swapped ? 1 - hand : hand;
            float deadzone = hand == 0 ? Cfg.F("DeadL", .24f) : Cfg.F("DeadR", .12f);
            bool blocked = handInput[physicalHand].Filter(v, hand, physicalHand, deadzone, out lost);
            if (!lost) return blocked;

            // These actions normally emit a pulse on release. Losing tracking cancels them.
            clickAt[hand] = -1;
            pulse[hand] = 0;
            if (physicalHand == 0)
            {
                shiftSince = -1;
                startPulse = 0;
                menuLong = false;
            }
            if (hand == 0)
            {
                lsPulse = 0;
                wasLs = false;
            }
            else
            {
                aClick = pressing = dragged = clickWas = aWas = false;
                pressOn = null;
                heldAt = -1;
                upAt = -1;
                clickTwice = tryAt = pickAt = 0;
                padClick = pickHeld = cursorOn0 = wasNear = false;
                if (menu.open) menu.CancelHandPress();
            }
            hintAt = 0;
            return blocked;
        }
        bool shiftUsed, snapped, wheelHeld; float shiftSince = -1, startPulse; bool menuLong; readonly bool[] was = new bool[8]; float nextWheel, menuSeen = -9; bool wasKeys;
        public readonly Menu menu; public Controls(Rig r) { rig = r; menu = new Menu(r, this); }

        const int A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000, LB = 0x100, RB = 0x200, Back = 0x20, Start = 0x10, LS = 0x40, RS = 0x80, DU = 1, DD = 2, DL = 4, DR = 8;
        float L(int i) { return v[i]; } float R(int i) { return v[24 + i]; }
        bool Edge(int i, bool now) { bool e = now && !was[i]; was[i] = now; return e; }
        static Vector3 Pos(float[] a, int o) { return new Vector3(a[o], a[o + 1], -a[o + 2]); }
        static Quaternion Rot(float[] a, int o) { return new Quaternion(-a[o], -a[o + 1], a[o + 2], a[o + 3]); }

        public void Suspend()
        {
            Release();
            Digits(0);
            Native.guvr_pad(unplugged ? 0 : 1, 0, 0, 0, 0, 0, 0, 0);
            pressing = aClick = cursorOn0 = rayOn = false;
            Aiming = Walking = padBusy = menuLong = false;
            startPulse = lsPulse = 0;
            shiftSince = -1;
            heldAt = -1;
        }

        public void ChangeView()
        {
            Suspend();
            Reset();
            away = steady = false;
            backTill = steadyWait = slip = 0;
            mode = last = Mode.Pad;
            newMode = true;
            if (!Mouse.Desk) Mouse.Restore();
        }

        public void Reset() { ResetTwoHand(); hasView = false; sx.Again(); sy.Again(); deadProof = 0; ResetLoop(); }
        public void UnlearnTurns() { cx.Forget(); cy.Forget(); sx.Forget(); sy.Forget(); }   // measured while the wrong direction was taken for up
        public void RemeasureAim() { cx.Forget(); cy.Forget(); sx.Forget(); sy.Forget(); stickAgain = false; Cfg.Set("StickDead", "0"); }
        bool walkSure; public void RelearnWalk() { walkSure = false; ReleaseKeys(); walk = 0; walkKnown = false; walkTime = walkFail = 0; Cfg.Set("Walk", ""); }

        const float MenuHold = .3f;   // seconds, named in the help texts and on the website too
        // Both stick clicks held that long open the menu, a short vibration says so. A single click waits a moment, so that the first of the two does not reach the game.
        readonly float[] clickAt = { -1, -1 }, pulse = new float[2]; readonly bool[] eaten = new bool[2]; bool chord, mute; float chordAt = -1;
        public void Mute() { mute = true; ResetLoop(); }
        float Hold { get { if (!Cfg.B("Switcher", false)) return MenuHold; string a = Cfg.S("ComboMenu", "none"), b = Cfg.S("ComboMenu2", "none"); return (a == "L3" && b == "R3") || (a == "R3" && b == "L3") ? 0 : MenuHold; } }   // both sticks chosen as the hotkey: no waiting
        void MenuByButtons() { Buzz(0, .5f); Buzz(1, .5f); menu.Toggle(); if (menu.open) { Release(); shiftSince = -1; startPulse = lsPulse = 0; } }
        void Chord()
        {
            float now = Time.unscaledTime; bool both = L(19) > .5f && R(19) > .5f; if (!both) { chord = false; chordAt = -1; } else { if (chordAt < 0) chordAt = now; eaten[0] = eaten[1] = true; }
            if (both && !chord && now - chordAt >= Hold) { chord = true; MenuByButtons(); }
            for (int i = 0; i < 2; i++)
            {
                int n = 19 + i * 24; bool d = v[n] > .5f; if (d && clickAt[i] < 0) clickAt[i] = now; bool late = d && now - clickAt[i] > .15f;
                if (!d) { if (clickAt[i] >= 0 && !eaten[i] && now - clickAt[i] <= .15f) pulse[i] = now + .1f; clickAt[i] = -1; eaten[i] = false; } v[n] = !eaten[i] && (late || now < pulse[i]) ? 1 : 0;
            }
            if (!mute || menu.open) return; bool idle = !eaten[0] && !eaten[1];   // after closing: nothing reaches the game until everything is released
            for (int h = 0; h < 48; h += 24) for (int i = 15; i < 23; i++) { if (Mathf.Abs(v[h + i]) > .3f) idle = false; v[h + i] = 0; } if (idle) mute = false;
        }

        static void Buzz(int hand, float a) { Native.guvr_pulse(hand, a); }

        // ---- the Touch controllers as a list of buttons, before anything is assigned ----
        readonly float[] ph = new float[Bind.PCount];
        void Physical(int dp) { ph[0] = R(20); ph[1] = R(21); ph[2] = L(20); ph[3] = L(21); ph[Bind.PLG] = twoHand.GripReserved ? 0 : L(16); ph[5] = R(16); ph[6] = L(15); ph[7] = R(15); ph[8] = L(19); ph[9] = R(19); ph[10] = startPulse > 0 ? 1 : 0; for (int i = 0; i < 4; i++) ph[Bind.PUp + i] = (dp & (1 << i)) != 0 ? 1 : 0; }
        // what the gamepad gets; pointer: trigger and grip of the right hand are mouse buttons at the moment
        int Assigned(bool pointer, out float lt, out float rt)
        {
            int b = 0; lt = rt = 0; for (int i = 0; i < Bind.PCount; i++)
            {
                float x = ph[i]; if (x <= 0 || (pointer && (i == Bind.PRT || i == Bind.PRG || (aClick && i == Bind.PA)))) continue; string to = Bind.PadFor(i); if (to == "LT") lt = Mathf.Max(lt, x); else if (to == "RT") rt = Mathf.Max(rt, x); else if (x > (i == Bind.PLG || i == Bind.PRG ? .6f : .5f)) b |= Bind.Bit(to);
            }
            b |= comboBits; if (menuLong) b |= Back; lt = Mathf.Max(lt, comboLT); rt = Mathf.Max(rt, comboRT); return b;
        }

        // ---- DPad as in UEVR: the thumb lies on the rest of a controller, or a controller is held beside the head, and a stick gives the direction ----
        bool gesture, restStick; int DPadNow()
        {
            string by = Cfg.S("DPadBy", "rrest"); int k = Cfg.S("DPadStick", "lstick") == "rstick" ? 24 : 0; bool on = false; aimHold = false;
            if (by == "gesture") { on = Beside(k, gesture); if (on && !gesture) Buzz(k / 24, .4f); gesture = on; aimHold = on && k == 24; }
            else if (by == "lrest" || by == "rrest") { float t = v[by == "rrest" ? 47 : 23]; on = t > .5f && t < 1.5f; /* thumb on a button of the same controller: no */ } if (!on) { restStick = false; return 0; }
            float x = v[k + 17], y = v[k + 18]; v[k + 17] = v[k + 18] = 0; int d = 0; float m = restStick ? .4f : .5f; if (y > m) d |= DU; if (y < -m) d |= DD; if (x < -m) d |= DL; if (x > m) d |= DR; restStick = d != 0; return d;
        }
        bool aimHold; bool Beside(int k, bool was)
        {
            if (v[k] < .5f) return false; Vector3 p = Quaternion.Inverse(rig.HeadTurn()) * (Pos(v, k + 8) - rig.Head()); float d = p.magnitude; if (d > (was ? .3f : .25f) || d < .01f) return false;
            return (k == 24 ? p.x : -p.x) > .04f && p.z < d * (was ? .65f : .5f);   // on its own side, not in front of the face
        }

        // ---- important options on a button, or two together ----
        readonly bool[] comboWas = new bool[Bind.Switch.Length]; readonly List<int> comboEat = new List<int>(); string[][] switches;
        bool Held(string s, out int at) { float sign; at = Bind.ComboAt(s, out sign); return at >= 0 && v[at] * sign > (at % 24 > 16 && at % 24 < 19 ? .6f : .55f); }
        // Gamepad buttons by combination, as in the UEVR Custom Combo Mapper: held while both buttons are held
        readonly bool[] padWas = new bool[32]; int comboBits; float comboLT, comboRT;
        void PadCombos()
        {
            for (int pass = 0; pass < 2; pass++) for (int i = 1; i < Bind.Pad.Length; i++)
            {
                string code = Bind.Pad[i].Split('|')[0], a = Cfg.S("ComboPad" + code, "none"), b = Cfg.S("ComboPad" + code + "2", "none"); bool two = a != "none" && b != "none"; if (two != (pass == 0)) continue; if (a == "none") { a = b; b = "none"; } if (a == "none") { padWas[i] = false; continue; }
                int n, m = -1; bool on = Held(a, out n) && (!two || Held(b, out m)); if (on && !padWas[i] && (comboEat.Contains(n) || (two && comboEat.Contains(m)))) on = false; if (on && !padWas[i]) Native.guvr_log("combo: gamepad " + code); padWas[i] = on; if (!on) continue;
                if (!comboEat.Contains(n)) comboEat.Add(n); if (two && !comboEat.Contains(m)) comboEat.Add(m);
                if (code == "LT") comboLT = 1; else if (code == "RT") comboRT = 1; else comboBits |= Bind.Bit(code);
            }
        }
        void Combos()
        {
            comboBits = 0; comboLT = comboRT = 0;
            LetGo();
            if (!Cfg.B("Switcher", false)) { for (int i = 0; i < padWas.Length; i++) padWas[i] = false; foreach (int i in comboEat) v[i] = 0; return; }
            Names();
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < switches.Length && !menu.open; i++) Combo(i, pass);
            if (!menu.open) PadCombos();
            foreach (int i in comboEat) v[i] = 0;
        }
        void LetGo() { for (int i = comboEat.Count - 1; i >= 0; i--) if (Mathf.Abs(v[comboEat[i]]) < .3f) comboEat.RemoveAt(i); }
        // The menu is open: only its own hotkey counts, and it closes it. A button alone must not be one the menu itself is used with.
        void MenuCombo()
        {
            comboBits = 0; comboLT = comboRT = 0; LetGo(); if (Cfg.B("Switcher", false)) { Names(); Combo(0, 0); if (menu.open) Combo(0, 1); }
            foreach (int i in comboEat) v[i] = 0; if (!menu.open) for (int h = 0; h < 48; h += 24) for (int i = 15; i < 23; i++) v[h + i] = 0;   // closed just now: nothing of it reaches the game
        }
        void Names()
        {
            if (switches == null) { switches = new string[Bind.Switch.Length][]; for (int i = 0; i < switches.Length; i++) { string[] p = Bind.Switch[i].Split('|'); switches[i] = new[] { p[0], p[1], p[2], "Combo" + p[0], "Combo" + p[0] + "2" }; } }
        }
        void Combo(int i, int pass)
        {
            string a = Cfg.S(switches[i][3], "none"), b = Cfg.S(switches[i][4], "none"); bool two = a != "none" && b != "none"; if (two != (pass == 0)) return; if (a == "none") { a = b; b = "none"; } if (a == "none") { comboWas[i] = false; return; }
            if (menu.open && !two && a != "X" && a != "Y" && a != "L3" && a != "R3") { comboWas[i] = false; return; }
            int n, m = -1; bool on = Held(a, out n) && (!two || Held(b, out m)); if (on && !comboWas[i] && !comboEat.Contains(n) && !(two && comboEat.Contains(m))) { Switch(switches[i]); comboEat.Add(n); if (two) comboEat.Add(m); } comboWas[i] = on;
        }
        void Switch(string[] o)
        {
            if (o[0] == "Menu") { Native.guvr_log("menu by hotkey"); MenuByButtons(); return; }
            Buzz(0, .5f); Buzz(1, .5f); string[] vals = o[1].Split(','); string now = Cfg.S(o[0], vals[0]); if (now == "true") now = "1"; if (now == "false") now = "0";
            string to = vals[(Array.IndexOf(vals, now) + 1) % vals.Length]; if (Array.IndexOf(vals, now) < 0) to = vals[0]; Cfg.Save(o[0], to); rig.Apply(); Native.guvr_log("switched by buttons: " + o[2] + " = " + to);
        }

        // ---- keyboard and mouse instead of the gamepad ----
        const int Off = 8; readonly bool[] keyWant = new bool[520], keyHave = new bool[520], rowOn = new bool[Bind.PCount + 8]; float wheelAt; bool mapped;
        bool DirX { get { return Bind.KeyFor(Bind.PCount + 6) == Bind.MouseDir || Bind.KeyFor(Bind.PCount + 7) == Bind.MouseDir; } }
        void Mapped(bool pointer, float lx, float ly, float rx, float ry, float dt)
        {
            mapped = true; Array.Clear(keyWant, 0, keyWant.Length); float mx = 0, my = 0, dl = Cfg.F("DeadL", .24f), dr = Cfg.F("DeadR", .12f); bool aim = mode == Mode.Aim;
            for (int i = 0; i < Bind.PCount + 8; i++)
            {
                float x; if (i < Bind.PCount) x = pointer && (i == Bind.PRT || i == Bind.PRG) ? 0 : ph[i]; else { int n = i - Bind.PCount; float s = n == 0 ? ly : n == 1 ? -ly : n == 2 ? -lx : n == 3 ? lx : n == 4 ? ry : n == 5 ? -ry : n == 6 ? -rx : rx, dead = n < 4 ? dl : dr; x = s <= dead ? 0 : (s - dead) / (1 - dead); }
                int c = Bind.KeyFor(i); if (c == 0) { rowOn[i] = false; continue; } if (c == Bind.MouseDir) { if (aim) continue; int n = i - Bind.PCount; if (n == 0 || n == 4) my -= x; else if (n == 1 || n == 5) my += x; else if (n == 2 || n == 6) mx -= x; else mx += x; continue; }
                rowOn[i] = x > (rowOn[i] ? .24f : .38f); if (rowOn[i]) keyWant[c + Off] = true;
            }
            if (mx != 0 || my != 0) Native.guvr_mouse_move((int)(mx * Mathf.Abs(mx) * 280 * Cfg.F("MouseX", 5) * dt), (int)(my * Mathf.Abs(my) * 200 * Cfg.F("MouseY", 5) * dt), 0);
            int w = Bind.KeyFor(Bind.PCount), o = Bind.PCount; bool wasd = w == 'W' && Bind.KeyFor(o + 1) == 'S' && Bind.KeyFor(o + 2) == 'A' && Bind.KeyFor(o + 3) == 'D', arrows = w == 0x26 && Bind.KeyFor(o + 1) == 0x28 && Bind.KeyFor(o + 2) == 0x25 && Bind.KeyFor(o + 3) == 0x27;
            Native.guvr_walk(Fixes.On(Fix.WalkExact) && (wasd || arrows) && (rowOn[o] || rowOn[o + 1] || rowOn[o + 2] || rowOn[o + 3]) ? 1 : 0, lx, ly, arrows ? 1 : 0, Bend(lx, ly)); SendKeys(pointer);
        }
        void SendKeys(bool pointer)
        {
            for (int i = 0; i < keyWant.Length; i++)
            {
                int c = i - Off; bool w = keyWant[i], had = keyHave[i]; if (!w && !had) continue; if (pointer && (c == -1 || c == -2)) { keyHave[i] = false; continue; }
                if (c == Bind.WheelUp || c == Bind.WheelDown) { if (w && (!had || Time.unscaledTime > wheelAt)) { wheelAt = Time.unscaledTime + (had ? .18f : .4f); Native.guvr_mouse_move(0, 0, c == Bind.WheelUp ? 120 : -120); } }
                else if (c < 0 && c > -6) Native.guvr_mouse_button(-c - 1, w ? 1 : 0); else if (c > 0) Native.guvr_key(c, w ? 1 : 0); keyHave[i] = w;
            }
        }
        void Unmap() { if (!mapped) return; mapped = false; Array.Clear(keyWant, 0, keyWant.Length); SendKeys(false); Native.guvr_walk(0, 0, 0, 0, 1); }

        // Many games show key names for the device used last. After a mouse click of ours the gamepad says something harmless: the right stick twitches for two frames, once to each side.
        float hintAt; int hintStep, lastMouse; void KeepHints(int mouse, ref float rx)
        {
            if (mouse != lastMouse) { lastMouse = mouse; if (Fixes.On(Fix.PadPrompts)) { hintAt = Time.unscaledTime + .06f; hintStep = 0; } }
            if (hintAt > 0 && Time.unscaledTime > hintAt) { rx = hintStep < 2 ? .4f : -.4f; if (++hintStep > 3) hintAt = 0; }
        }
        public bool Aiming, Walking;   // for the reticle

        // ---- the real gamepad, keyboard and mouse ----
        // The game gets them as always. But the hands may not work against them: as soon as the player uses them, the controllers let go of the camera, the mouse and all keys, until one of their buttons or sticks is used again.
        public void RestorePhysicalPad()
        {
            if (!blocked) return;
            Native.guvr_pad_block(0);
            blocked = false;
        }
        public bool desk; public readonly float[] pad = new float[7]; public bool padThere; float padChord = -1; bool padChorded, blocked; readonly float[] mouse = new float[2]; int realFrames; float deskUsed, pointAt; Quaternion pointFrom; readonly PadCopy copy = new PadCopy(); bool deskByPad, deskReal; int padSaid; float padSaidAt = -99;
        void RealPad()
        {
            padThere = Native.guvr_real_pad(pad) != 0; float now = Time.unscaledTime;
            if (Fixes.On(Fix.PadCopies))
            {
                copy.Moves(0, L(0) > .5f, v, 1, now); copy.Moves(1, R(0) > .5f, v, 25, now);
                bool hand = false; for (int h = 0; h < 48; h += 24) for (int i = 15; i < 23; i++) if (Mathf.Abs(v[h + i]) > .15f) hand = true;
                if (copy.Step(hand, padThere && (pad[0] != 0 || pad[1] > .15f || pad[2] > .15f || Mathf.Abs(pad[3]) + Mathf.Abs(pad[4]) + Mathf.Abs(pad[5]) + Mathf.Abs(pad[6]) > .25f), pad[0] + pad[1] * 3.1 + pad[2] * 5.3 + pad[3] * 7.7 + pad[4] * 11.9 + pad[5] * 13.7 + pad[6] * 17.3, now)) SaysCopy();
                if (copy.Copy || copy.ThisPress) { Array.Clear(pad, 0, pad.Length); if (copy.Copy) padThere = false; }
            }
            bool both = padThere && ((int)pad[0] & (LS | RS)) == (LS | RS); if (!both) { padChord = -1; padChorded = false; } else if (padChord < 0) padChord = now;
            if (both && !padChorded && now - padChord >= Hold) { padChorded = true; menu.Toggle(); if (menu.open) { Release(); shiftSince = -1; startPulse = lsPulse = 0; menu.ByPad(); } }
            // while the menu is open, and until everything is released after it, the game hears nothing from the gamepad
            bool rest = !padThere || (pad[0] == 0 && pad[1] < .2f && pad[2] < .2f); bool want = menu.open || (blocked && !rest); if (want != blocked) { blocked = want; Native.guvr_pad_block(want ? 1 : 0); }
        }
        void SaysCopy() { Native.guvr_pad_copy(copy.Copy ? 1 : 0); Native.guvr_log(copy.Copy ? "fix PadCopies: the gamepad only repeats the VR controllers (a virtual one, Virtual Desktop for example) or never changes, left out: " + PadSays() : "the gamepad is used without the VR controllers: a real one"); }
        string PadSays() { float[] p = new float[7]; Native.guvr_real_pad(p); string s = "buttons " + ((int)p[0]).ToString("X4"); for (int i = 1; i < 7; i++) s += (i == 1 ? ", triggers " : i == 3 ? ", sticks " : " ") + p[i].ToString("0.00"); return s; }
        void WhoPlays()
        {
            bool touch = false; for (int h = 0; h < 48; h += 24) for (int i = 15; i < 23; i++) if (Mathf.Abs(v[h + i]) > .5f) touch = true; if (touch) { realFrames = 0; if (desk) { desk = false; ResetLoop(); Native.guvr_log("the VR controllers are used again"); if (deskByPad && Fixes.On(Fix.PadCopies) && copy.Back(Time.unscaledTime)) SaysCopy(); deskByPad = false; } return; }
            bool used = padThere && (pad[0] != 0 || pad[1] > .3f || pad[2] > .3f || Mathf.Abs(pad[3]) + Mathf.Abs(pad[4]) + Mathf.Abs(pad[5]) + Mathf.Abs(pad[6]) > .4f), held = Fixes.On(Fix.PadCopies) && copy.InHand(Time.unscaledTime);
            if (used && held) { used = false; if (padSaid < 20 && Time.unscaledTime - padSaidAt > 2) { padSaid++; padSaidAt = Time.unscaledTime; Native.guvr_log("the gamepad reports something while the VR controllers are in the hands, they keep playing: " + PadSays()); } }
            int keys = used ? 0 : Native.guvr_real_keys(); used |= keys != 0; realFrames = used ? realFrames + 1 : 0; float now = Time.unscaledTime; if (used) deskUsed = now;
            if (realFrames > 2) deskReal = true; if (!desk) deskReal = false; else if (held && (!deskReal || deskByPad) && R(0) > .5f) { desk = deskByPad = false; ResetLoop(); Native.guvr_log("the VR controllers are used again (in the hand)"); return; }   // they were only out of sight, or only a gamepad has been used that nobody can hold now
            // a hand that clearly points somewhere while gamepad, mouse and keys rest is a player with controllers: the pointer comes back without a button
            if (desk && R(0) > .5f && now - deskUsed > 1 && Fixes.On(Fix.HandsBack))
            {
                Quaternion q = Rot(v, 28); if (now - pointAt > .8f) { pointAt = now; pointFrom = q; } else if (Vector3.Angle(pointFrom * Vector3.forward, q * Vector3.forward) > 12) { desk = false; realFrames = 0; ResetLoop(); Native.guvr_log("the VR controllers are used again (the hand points)"); return; }
            }
            if (realFrames > 2 && !desk) { desk = true; deskByPad = keys == 0; deskReal = true; Native.guvr_log("played with the real " + (keys == 0 ? "gamepad" : (keys & 1) != 0 ? "keyboard" : "mouse") + ": the VR controllers let go until one of their buttons is pressed" + (deskByPad ? " (" + PadSays() + ")" : "")); }
        }
        // without hands: is a menu open, and where is the mouse in it?
        void Handless(bool haveWorld)
        {
            bool real = !haveWorld || Time.timeScale == 0f || ((Mouse.Visible || cursorGame) && !Mouse.Locked) || UiProbe.menu || rig.GameCursor; Mode want = MenuNow(real, haveWorld) ? Mode.Menu : Mode.Pad; rig.cursorInWorld = false; if (want != mode) { mode = last = want; Mouse.Restore(); ResetLoop(); Native.guvr_log("controls: " + mode + " (real gamepad, keyboard or mouse)"); }
            cursorOn = mode == Mode.Menu && Mouse.Visible && !Mouse.Locked && Native.guvr_mouse_at(mouse) != 0; if (cursorOn) cursor = new Vector2(mouse[0], mouse[1]);
        }

        internal bool TrackedGrip(int hand, out Vector3 position)
        {
            int offset = hand * 24;
            position = Pos(v, offset + 8);
            return v[offset] > 1.5f;
        }

        internal static Mode SelectMode(bool portal, int forced, bool menuOpen, bool aim)
        {
            if (forced == 1) return Mode.Menu;
            if (forced == 2) return Mode.Pad;
            if (menuOpen) return Mode.Menu;
            return aim && !portal ? Mode.Aim : Mode.Pad;
        }

        internal static bool SuspendGameplay(bool portal, Mode mode)
        {
            return portal;
        }

        void PortalPointer()
        {
            // A menu can be forced on while a game is playing. Only emit
            // direct pointer events, never buttons or axes mapped to gameplay.
            Unmap(); ReleaseKeys(); Digits(0); ResetTwoHand();
            Aiming = Walking = padBusy = false;
            Native.guvr_pad(unplugged ? 0 : 1, 0, 0, 0, 0, 0, 0, 0);
            float click = R(15);
            rayOn = CanPoint && R(0) > .5f;
            cursorOn = cursorOn0 = rayOn && rig.PointMouse(aimPos, aimRot, (click > .3f || aClick) && cursorOn0, out cursor);
            if (!cursorOn)
            {
                pressing = aClick = wasNear = false; heldAt = -1; aWas = R(20) > .5f;
                Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0);
                return;
            }
            bool down = Press(click, ref cursor);
            bool near = click > .3f || aClick || R(16) > .3f;
            Mouse.Free(); rig.MoveCursor(cursor, near && !wasNear, 0); wasNear = near;
            Native.guvr_mouse_button(0, Again(down) ? 1 : 0);
            Native.guvr_mouse_button(1, R(16) > .6f ? 1 : 0);
        }

        public void Update(bool haveWorld, Vector3 camPos, Quaternion camRot, float headYaw, float dt)
        {
            Native.guvr_input(v); RealPad();
            bool swapped = Cfg.S("MainHand", "right") == "left";
            bool leftBlocked = FilterHand(0, swapped);
            rightBlocked = FilterHand(1, swapped);
            if (!menu.open) WhoPlays(); bool seen = R(0) > .5f; if (seen) { handSeen = Time.unscaledTime; aimPos = Pos(v, 25); aimRot = Rot(v, 28); } handValid = seen || Time.unscaledTime - handSeen < 1; /* a hand out of sight for a moment is still there */
            bool any = handValid || L(0) > 0.5f; if (!any) desk = true; if (desk && !menu.open) { any = handValid = false; } if (!any) { steady = rayOn = false; Release(); if (!menu.open) Handless(haveWorld); Native.guvr_pad(unplugged ? 0 : 1, 0, 0, 0, 0, 0, 0, 0); /* the gamepad stays plugged in: games that look only once would never see it, others pause when it goes */ if (menu.open) { menu.Update(v, dt); return; } if (!hasView && haveWorld) { viewYaw = Rig.Yaw(camRot); hasView = true; } FollowGame(camRot); return; }

            if (NewInput.Woken) { NewInput.Woken = false; RemeasureAim(); plugState = 0; unplugged = false; if (padDeaf) { padDeaf = false; Cfg.Save("PadMoves", ""); } }
            NeedFocus(); padKnown = PadKnown(dt); rayOn = false; Chord(); if (!menu.open) Combos(); else MenuCombo(); Aiming = L(15) > .3f; Walking = new Vector2(L(17), L(18)).magnitude > .3f; int plug = unplugged ? 0 : 1; if (menu.open) { ResetTwoHand(); cursorOn = false; Native.guvr_pad(plug, 0, 0, 0, 0, 0, 0, 0); menu.Update(v, dt); return; }
            if (!wasKeys && (padBusy || Mathf.Abs(L(17)) + Mathf.Abs(L(18)) > .35f)) UiProbe.padAt = Time.unscaledTime; WalksInMenu(haveWorld, Rig.Untilt * Feet(camPos), dt); if (mode == Mode.Menu) TurnsInMenu(haveWorld, camRot); AutoCursor(haveWorld, camRot, dt);
            string ptr = Cfg.S("Pointer", "auto").ToLower(); bool real = !haveWorld || Time.timeScale == 0f || ((Mouse.Visible || cursorGame) && !Mouse.Locked) || UiProbe.menu || rig.GameCursor; bool menuOpen = ptr == "always" || (ptr != "off" && MenuNow(real, haveWorld));
            string view = Cfg.S("View", "auto").ToLower(); bool fp = view == "first" || (view != "third" && firstPerson);
            headAim = Cfg.S("Aim", "hand").ToLower() == "head"; Body.Ride(L(17) * L(17) + L(18) * L(18) < .02f, dt); bool eyes = rig.InBody && !Body.Riding; if (menuOpen && ptr != "always" && Talk(real, haveWorld, fp || eyes, dt)) menuOpen = false; steady = !rig.InPortal && !fp && !eyes && !menuOpen && forced != 2 && SteadyNow(haveWorld, camRot, dt);
            if (menuOpen && ptr == "auto" && PadPlays(haveWorld, !fp && !eyes)) menuOpen = false;
            mode = SelectMode(rig.InPortal, forced, menuOpen, (fp || eyes || steady) && (handValid || headAim));
            if (mode != last && mode != Mode.Menu && !Mouse.Desk) Mouse.Restore(); /* back in the game: the mouse is locked again if the game wants that, else its own cursor would show while playing */
            if (mode != last) { if (last == Mode.Aim) { leftView = aimView; leftCamYaw = aimCamYaw; leftAt = camBefore; away = true; } if (mode == Mode.Aim) cy.Doubt(); if (mode == Mode.Aim && away) { away = false; backTill = Time.unscaledTime + 1.5f; } }
            if (mode != last) { Native.guvr_log("controls: " + mode + (forced > 0 ? " (forced)" : mode == Mode.Menu ? " (" + (ptr == "always" ? "always" : !haveWorld ? "no 3D camera" : Time.timeScale == 0 ? "paused" : UiProbe.menu ? UiProbe.flat + " + " + UiProbe.world.Count + " buttons" : rig.GameCursor ? "the game's own cursor" : "mouse free" + (Mouse.Visible ? " and visible" : "")) + ")" : steady ? " (third person)" : eyes ? " (eyes of the figure)" : "")); last = mode; Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); ReleaseKeys(); ResetLoop(); Mouse.Restore(); newMode = true; startPulse = 0; if (plugState == 1 || plugState == 2) Plug(0, false, "gamepad is back, next try later"); }

            // In the portal the game reads its own controls. Keep the raw
            // tracked pointer for menus, but release simulated gameplay input.
            if (SuspendGameplay(rig.InPortal, mode))
            {
                if (mode == Mode.Menu) PortalPointer(); else Suspend();
                FollowGame(camRot);
                return;
            }

            // Native input already applies the main-hand swap. Grip positions are in tracking meters.
            bool twoHandReady = mode == Mode.Aim && haveWorld && !headAim && !steady && Time.timeScale > 0 && Cfg.B("TwoHandAim", false);
            if (!twoHandReady) ResetTwoHand();
            else twoHand.Update(!leftBlocked && !rightBlocked && R(0) > 1.5f && L(0) > 1.5f,
                L(16), Pos(v, 32), Pos(v, 8), aimRot, dt);

            // left menu button: short = Start (when let go), held for 0.3 s = Back, for as long as it is held. GUVR's own switches are the Hotkeys (button pairs in the menu).
            bool menuBtn = L(22) > 0.5f, shift = false; startPulse -= dt;
            if (menuBtn && shiftSince < 0) { shiftSince = Time.unscaledTime; menuLong = false; }
            if (menuBtn && Time.unscaledTime - shiftSince >= .3f) menuLong = true;
            if (!menuBtn) { if (shiftSince >= 0 && !menuLong && Time.unscaledTime - shiftSince < .5f) startPulse = .12f; shiftSince = -1; menuLong = false; }
            feetNow = Rig.Untilt * Feet(camPos); yawNow = Rig.Yaw(camRot); bool km = Cfg.B("KeyMap", false); if (!km) Unmap(); if (shift) { if (km) { Array.Clear(ph, 0, ph.Length); Shortcuts(dt); for (int i = 0; i < 4; i++) ph[Bind.PUp + i] = (dpad & (1 << i)) != 0 ? 1 : 0; Mapped(false, 0, 0, 0, 0, dt); Native.guvr_pad(KeepPad ? 1 : 0, 0, 0, 0, 0, 0, 0, 0); return; } if (mode == Mode.Aim) { ReleaseKeys(); Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); } Shortcuts(dt); Digits(mode == Mode.Aim && walk != 2 ? dpad : 0); Native.guvr_pad(plug, dpad, 0, 0, 0, 0, 0, 0); return; }
            for (int i = 0; i < 4; i++) was[i] = false;

            Stick.Judge = L(17) * L(17) + L(18) * L(18) < .04f; Stick.Held = led || ledCarried > 0; /* what a car does to the camera says nothing about the stick */
            float lt, rt; int dp = DPadNow(); Physical(dp); int b = Assigned(false, out lt, out rt), all = b; if (mode == Mode.Aim && (HeadTurnsBody || rig.InBody) && !steady) HoldShot(ref lt, ref rt); b = BackOut(b, newMode); if (newMode) { stale = b; newMode = false; } stale &= b;
            float lx = L(17), ly = L(18), rx = R(17), ry = R(18), click = R(15); bool onPointer = false; string how = Cfg.S("Controls", "auto").ToLower(); bool keys = how == "keyboard" || (how == "auto" && (!padKnown || padDeaf || NewInput.PadPoor || (firstPerson && OneDevice()) || unplugged)), byStick = !keys && mode == Mode.Aim && StickAims(), mixed = !keys && !byStick && how == "auto" && mode == Mode.Aim; if (keys != wasKeys) { wasKeys = keys; Native.guvr_log(keys ? (padDeaf ? "the stick of the gamepad does not move the figure" : !padKnown ? "no gamepad support found" : NewInput.PadPoor ? "the game knows hardly any gamepad button" : unplugged ? "gamepad unplugged" : "keyboard chosen or game accepts only one device at a time") + ", using keyboard and mouse" : "using the gamepad"); ReleaseKeys(); walkSure = false; walkFail = walkTime = 0; walkTries = 0; if (walk == 2) walk = 0; /* what was learned about walking belongs to the other device */ }

            cursorOn = false; yawOf = Rig.Yaw(camRot); PadUsed();
            if (mode == Mode.Menu)
            {
                if (firstPerson && hasView && haveWorld) FollowTurns(camPos, camRot); else Follow(camRot, haveWorld); if (Mathf.Abs(lx) < .35f && Mathf.Abs(ly) < .35f) lx = ly = 0; /* stick drift would throw the game back into its gamepad menu */ else if (!rig.InPortal && haveWorld && (firstPerson || rig.InBody) && Time.timeScale > 0) { Vector2 m = Turned(lx, ly, Mathf.DeltaAngle(Rig.Yaw(camRot), headYaw)); lx = m.x; ly = m.y; } /* some games show their cursor while walking */
                // A cached pose may keep aim mode alive, but must not steer a game menu.
                rayOn = CanPoint;
                if (rightBlocked) { rig.cursorInWorld = false; onPointer = true; } // Keep mapped clicks off while the no-hit path releases both buttons.
                bool hit = rayOn && rig.PointMouse(aimPos, aimRot, (click > .3f || aClick) && cursorOn0, out cursor); cursorOn = hit; cursorOn0 = hit; bool stays = PadStays(hit, cursor, click); bool down = false; if (hit) down = Press(click, ref cursor); else { pressing = aClick = false; heldAt = -1; aWas = R(20) > .5f; } Component over = hit && !rig.cursorInWorld ? UiProbe.At(cursor) : null; bool sure = UiProbe.Reads(over); if (sure && menuPad == 2 && !keys) try { UiProbe.Pick(over); } catch (Exception) { menuPad = -1; } /* this menu marks its choice only for the gamepad */ bool picked = hit && !sure && !keys && !rig.cursorInWorld && PadMenu(down, how);
                if (picked) { onPointer = true; b &= ~(all & ~Assigned(true, out lt, out rt)); if (padClick) b |= A; Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); Focus2(); rx = ry = 0; }
                else if (hit && !keys && how == "auto" && Native.guvr_pad_known() == 1 && !mouseGame && Mathf.Abs(L(17)) < .35f && Mathf.Abs(L(18)) < .35f && ownCursor.Steer(cursor, dt, out lx, out ly, out atCursor)) { onPointer = true; b &= ~(all & ~Assigned(true, out lt, out rt)); if (down && atCursor) b |= A; Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); Focus2(); }
                else if (hit && stays) { Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); wasNear = false; }
                else if (hit) { onPointer = true; if (click > .3f || aClick || (cursor - focusCursor).sqrMagnitude > .0001f) { focusCursor = cursor; Focus(); } Mouse.Free(); bool near = click > .3f || aClick || R(16) > .3f; rig.MoveCursor(cursor, near && !wasNear, (OnlyPad || PadGame) && !near ? b != 0 || Time.unscaledTime < quietTill ? .05f : .012f : 0); if (b != 0 || PadGame && L(17) * L(17) + L(18) * L(18) > .12f) quietTill = Time.unscaledTime + 1.5f; wasNear = near; Native.guvr_mouse_button(0, Again(down) ? 1 : 0); Native.guvr_mouse_button(1, R(16) > .6f || keys && L(15) > .6f ? 1 : 0); /* games for mouse and keys: the left trigger is the right mouse button here too (looking at things, putting them back) */ if (keys || !PadShares(haveWorld, over)) b &= ~(all & ~Assigned(true, out lt, out rt)); if (real && !OnlyPad) { Wheel(ry); ry = 0; /* sideways it may still turn things the game shows, scrolling only needs up and down */ } }
                else { Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); }
            }
            else if (mode == Mode.Aim)
            {
                if (backTill > 0) ViewBack(haveWorld, camPos, camRot); aimView = viewYaw; aimCamYaw = Rig.Yaw(camRot);
                bool raw = !Options.Turns; camBefore = camPos; if (!raw && (!km || DirX)) Turn(rx, dt); if (!km && (!raw || keys)) { if (!byStick) Wheel(ry); rx = ry = 0; } bool idle = lx * lx + ly * ly < .06f; if (rig.InBody) { if (idle) Body.Face(rig.Main, headYaw, dt); }
                Vector2 m = Turned(lx, ly, Mathf.DeltaAngle(Rig.Yaw(camRot), headYaw)); lx = m.x; ly = m.y;   // always where the player looks
                bool push = byStick && (raw ? Mathf.Abs(R(17)) + Mathf.Abs(R(18)) > .2f : Mathf.Abs(R(18)) > .8f); /* exercises like "look up" want the real stick, held */ if (aimHold || push || (rightBlocked && !headAim)) ResetLoop(); else AimLoop(camPos, camRot, dt, byStick, headYaw, lt, rt); if (push) { rx = raw ? R(17) : 0; ry = R(18); } else if (byStick) { rx = stickX; ry = stickY; } else if (how == "auto" && !steady) CheckPlug();
            }
            else
            {
                if (haveWorld && !steady && !menuOpen && view == "auto") InPlace(camPos, camRot, rx, lx * lx + ly * ly < .03f, dt);
                if (!steady) { if (haveWorld) Slip(camRot, lx, ly, rx, headYaw, dt); Follow(camRot, haveWorld); }
                if (haveWorld) Figure(ref lx, ref ly, rx, Rig.Yaw(camRot), headYaw, dt);
                if ((keys || (haveWorld && how == "auto" && Deaf(Rig.Yaw(camRot), rx, dt))) && !km) { Native.guvr_mouse_move((int)(rx * Mathf.Abs(rx) * 1400 * dt), (int)(-ry * Mathf.Abs(ry) * 1000 * dt), 0); }
            }

            if (km) { if (!mapped) ReleaseKeys(); Mapped(onPointer, lx, ly, rx, ry, dt); padBusy = false; Native.guvr_pad(KeepPad ? 1 : 0, 0, 0, 0, 0, 0, 0, 0); return; }
            // The mouse cursor stays visible in the middle of the game and nothing looks like a menu: a game for mouse and keyboard (point and click, 2.5D). It would miss the stick of a gamepad, so walking goes as keys as well.
            bool byMouse = !keys && how == "auto" && mode == Mode.Menu && haveWorld && Time.timeScale > 0 && (Mouse.Visible || cursorGame) && !Mouse.Locked && UiProbe.flat + UiProbe.world.Count <= 1;
            bool padStick = byMouse && Fixes.On(Fix.PadPlays) && !padDeaf && Native.guvr_pad_known() == 1; if (mode != Mode.Menu) mouseGame = false; byMouseFor = byMouse ? byMouseFor + dt : 0; if (byMouse) { if (byMouseFor > 4) mouseGame = true; /* intros and loading screens often show it for a moment */ if (padStick) StickMoves(lx, ly, false, camPos, dt); else Move(lx, ly); if (!saidByMouse) { saidByMouse = true; Native.guvr_log("the game is played with a visible mouse cursor, walking also with keys"); } } else if (wasByMouse) ReleaseKeys(); wasByMouse = byMouse; if (mouseGame && !keys && mode == Mode.Menu) { Native.guvr_key(0x1B, b & Start); b &= ~Start; }
            Digits(keys || (mode == Mode.Aim && walk != 2 && !OnlyPad) ? b & 15 : 0); if (keys) { b &= ~stale; if (mode == Mode.Aim) { FindWalk(lx, ly, Rig.Untilt * Feet(camPos), Rig.Yaw(camRot), dt); if (walk == 2) walk = 0; DeafAgain(); } padBusy = false; /* from the gamepad to the keys in the middle of a step: it stayed held for good, and the camera no longer followed the hand */ Keyboard(b, lt, rt, lx, ly); Native.guvr_pad(KeepPad ? 1 : 0, 0, 0, 0, 0, 0, 0, 0); } else
            {
                // Many games use another look sensitivity as soon as a gamepad stick moves. Hand aim needs the mouse, so walking and shooting go the same way.
                if (mixed)
                {
                    FindWalk(lx, ly, Rig.Untilt * Feet(camPos), Rig.Yaw(camRot), dt); bool stick = walk == 2; float px = lx, py = ly; Move(lx, ly); Native.guvr_key(0x10, b & LS); bool ls = (b & LS) != 0; if (ls && !wasLs) lsPulse = .12f; wasLs = ls; lsPulse -= dt; bool asPad = Cfg.S("TriggerAs", "auto") == "pad"; int mb = asPad ? 0 : (rt > .5f ? 1 : 0) | (lt > .5f ? 2 : 0); Native.guvr_mouse_button(0, mb & 1); Native.guvr_mouse_button(1, mb & 2); if (leftBlocked || rightBlocked) { lastMouse = mb; hintAt = 0; } else KeepHints(mb, ref rx); if (lsPulse <= 0) b &= ~LS; if (!asPad) lt = rt = 0; lx = stick ? px : 0; ly = stick ? py : 0; }
                if (byStick && Cfg.S("TriggerAs", "auto") == "mouse") { Native.guvr_mouse_button(0, rt > .5f ? 1 : 0); Native.guvr_mouse_button(1, lt > .5f ? 1 : 0); lt = rt = 0; }
                if (!mixed && how == "auto" && mode != Mode.Menu && haveWorld) StickMoves(lx, ly, lt > .5f || rt > .5f, camPos, dt); else if (!padStick) StickRest();
                Missing(b); Triggers(ref lt, ref rt);
                padBusy = b != 0 || (mode == Mode.Aim && (lx != 0 || ly != 0 || lt > .1f || rt > .1f)); Native.guvr_pad(1, b, lt, rt, lx, ly, rx, ry);
            }
        }
        // Answers and buttons that stand in the 3D world while the player still looks around: no menu. The hand keeps aiming at them, the trigger or A chooses.
        // As a menu the pointer would move the mouse, the mouse the camera, and the camera the view. Only when the camera no longer follows the hand is it a menu after all.
        bool talkOff, saidTalk; float talkStill; bool Talk(bool real, bool haveWorld, bool aims, float dt)
        {
            bool t = haveWorld && aims && (handValid || headAim) && Time.timeScale > 0 && UiProbe.menu && UiProbe.flat == 0 && UiProbe.world.Count > 0 && Mouse.Locked && (cx.gain != 0 || StickAims()); if (!t) { talkOff = false; talkStill = 0; return false; }
            talkStill = frozen ? talkStill + dt : 0; if (talkStill > 1) talkOff = true; if (!talkOff && !saidTalk) { saidTalk = true; Native.guvr_log("buttons in the world, but the player still looks around: the hand keeps aiming"); } return !talkOff;
        }
        // for HudGate: the stick that walks, and the buttons that usually open a menu
        public float WalkStick { get { return Mathf.Max(desk ? 0 : Mathf.Sqrt(L(17) * L(17) + L(18) * L(18)), padThere ? Mathf.Sqrt(pad[3] * pad[3] + pad[4] * pad[4]) : 0); } }
        public bool Opener { get { return L(22) > .5f || padThere && ((int)pad[0] & (Start | Back)) != 0; } }
        float handSeen = -9, realSince = -1, stickAt; bool cursorOn0, byStick; static Vector3 Feet(Vector3 cam) { return Body.On && Body.Figure ? Body.At : cam; }
        // Games show the mouse for a blink when the player changes between mouse and keys. While walking only a real menu counts at once: a stopped game, or no 3D world.
        // Buttons on the screen, but the stick makes the player walk: that is the HUD, no menu.
        Vector3 hudFrom; float hudRest, hudPush; void WalksInMenu(bool haveWorld, Vector3 at, float dt)
        {
            if (!haveWorld || Time.timeScale == 0 || !Mouse.Locked || !UiProbe.menu) { hudRest = hudPush = 0; return; }
            Vector3 d = at - hudFrom; d.y = 0; float u = Mathf.Max(rig.worldScale, .01f); if (Mathf.Abs(L(17)) + Mathf.Abs(L(18)) < .3f) { hudPush = 0; if (d.magnitude > .03f * u) { hudRest = 0; hudFrom = at; } else hudRest += dt; return; }
            if (hudRest < .3f) return; hudPush += dt; if (hudPush < 2.5f && d.magnitude > .7f * u) { hudRest = 0; UiProbe.Playing("the player walks"); }
        }
        // Buttons on the screen, the cursor hidden, and whichever way the hand turns, the camera turns: no menu either (Dredge at sea: the hand turned the view).
        float hudHand, hudYaw, hudLeft, hudRight, hudWrong, hudMove; int hudFrame;
        void TurnsInMenu(bool haveWorld, Quaternion camRot)
        {
            float yaw = Rig.Yaw(camRot), oy = Mathf.DeltaAngle(hudYaw, yaw), hand = Rig.Yaw(aimRot); bool fresh = Time.frameCount - hudFrame > 1; hudMove = hudMove * Mathf.Exp(-Time.unscaledDeltaTime / .15f) + Mathf.DeltaAngle(hudHand, hand); hudFrame = Time.frameCount; hudYaw = yaw; hudHand = hand;
            bool still = L(17) * L(17) + L(18) * L(18) < .04f && R(17) * R(17) + R(18) * R(18) < .04f;
            if (fresh || !haveWorld || !cursorOn || Mouse.Visible || Time.timeScale == 0 || !UiProbe.menu || UiProbe.Chosen || !still || Mathf.Abs(oy) > 25) { hudLeft = hudRight = hudWrong = hudMove = 0; return; }
            if (Mathf.Abs(oy) < .02f || Mathf.Abs(hudMove) < .4f) return; if (oy * hudMove < 0) hudWrong += Mathf.Abs(oy); else if (oy > 0) hudRight += oy; else hudLeft -= oy;   // both ways, or it could be a camera flight
            if (hudLeft > 2 && hudRight > 2 && hudLeft + hudRight > hudWrong * 3) { hudLeft = hudRight = hudWrong = 0; UiProbe.Turns(); }
        }
        bool MenuNow(bool real, bool haveWorld)
        {
            float now = Time.unscaledTime; if (real) menuSeen = now; if (!real) realSince = -1; else if (realSince < 0) realSince = now; if (mode == Mode.Menu) return real || now - menuSeen < .35f;
            return real && now - realSince > (!haveWorld || Time.timeScale == 0 ? .05f : Walking ? .9f : .2f);
        }
        // Playing with keys: a game that has not asked for a gamepad yet may still do so, once, when its input library starts in a later scene.
        bool KeepPad { get { return oneDevice || (!padKnown && !unplugged && Cfg.S("Controls", "auto").ToLower() == "auto"); } }
        // Gamepads are read by some games only while their window has the focus, and all keys and the mouse need it. Using a controller is a clear wish to play.
        readonly bool[] pressed = new bool[48]; void NeedFocus() { bool go = false; for (int h = 0; h < 48; h += 24) for (int i = 15; i < 23; i++) { bool d = Mathf.Abs(v[h + i]) > .5f; if (d && !pressed[h + i]) go = true; pressed[h + i] = d; } if (go && !desk) Native.guvr_focus(1); }
        void Focus2() { if ((cursor - focusCursor).sqrMagnitude > .0001f) { focusCursor = cursor; Focus(); } }

        // Input device "Gamepad", third person, the game leaves its mouse cursor on the screen while playing, and there is no button to click: that is no menu. From the first step on the whole gamepad belongs to the game,
        // grips and triggers included, and the mouse rests. A real menu, a pause or another scene ends it.
        // Input device "Gamepad": after the stick was used the pointer leaves the mouse alone and A stays A, until the trigger is pulled or the hand points somewhere else. A mix of both makes the game change its button pictures all the time.
        bool padLast; Vector2 padUv; bool PadStays(bool hit, Vector2 at, float trigger)
        {
            if (!OnlyPad || !Fixes.On(Fix.PadStays)) return padLast = false;
            if (hit && padUv.x < 0) padUv = at; if (trigger > .12f || hit && (at - padUv).magnitude > .1f) padLast = false; return padLast;
        }
        void PadUsed() { if (!OnlyPad) { padLast = false; return; } if (L(17) * L(17) + L(18) * L(18) > .2f || R(17) * R(17) + R(18) * R(18) > .2f) { if (!padLast) Fixes.May(Fix.PadStays, "the stick was used, the pointer leaves the mouse alone"); padLast = true; padUv = new Vector2(-1, -1); } }
        // Third person, the game never hides its mouse cursor, and the pointer is on nothing that can be clicked: the trigger and the grip of the pointing hand go to the gamepad as well, not only to the mouse.
        bool PadShares(bool haveWorld, Component over)
        {
            if (over != null || firstPerson || rig.InBody || !haveWorld || Time.timeScale == 0 || UiProbe.menu || UiProbe.flat + UiProbe.world.Count > 0 || rig.cursorInWorld || rig.GameCursor || Native.guvr_pad_known() != 1 || !Fixes.On(Fix.PadShares)) return false;
            if (R(15) > .3f || R(16) > .3f) Fixes.May(Fix.PadShares, "the cursor is visible without a menu, trigger and grip reach the gamepad too"); return true;
        }
        bool padPlay; bool PadPlays(bool haveWorld, bool third)
        {
            if (!OnlyPad || !third || !haveWorld || Time.timeScale == 0 || UiProbe.menu || UiProbe.flat + UiProbe.world.Count > 0 || rig.GameCursor || !Fixes.On(Fix.PadPlays)) { padPlay = false; return false; }
            if (!padPlay && L(17) * L(17) + L(18) * L(18) > .2f) { padPlay = true; Fixes.May(Fix.PadPlays, "the cursor is visible, but the player walks with the gamepad"); } return padPlay;
        }
        // The gamepad has proved that it plays this game. A pointer that only trembles is then kept from it: every moved mouse makes the game show the names of the keys again.
        bool PadGame { get { return !padDeaf && (padSure || padHits >= 2) && Cfg.S("Controls", "auto").ToLower() == "auto" && !Cfg.B("KeyMap", false); } }
        // The player chose the gamepad: then the game hears nothing but the gamepad. One moved mouse or pressed key, and many games show the names of the keyboard and switch to and fro. Only a menu still gets the pointer.
        static bool OnlyPad { get { return Cfg.S("Controls", "auto").ToLower() == "gamepad" && !Cfg.B("KeyMap", false); } }
        // ---- right stick or mouse for aiming ----
        readonly Stick sx = new Stick("AimStickX"), sy = new Stick("AimStickY"); float stickX, stickY; string aimWhy = ""; bool saidStick;
        // Gamepad chosen, but the game has no look with the gamepad at all (Internet Cafe Simulator): the reticle would stay nailed to one spot of the world. "3": proven, the mouse does turn the camera
        bool NoLook { get { return (sx.dead && !sx.moved || Cfg.S("StickDead", "") == "3") && Fixes.On(Fix.PadNoLook); } }
        bool stickAgain; bool StickAims()
        {
            string s = Cfg.S("AimBy", "auto").ToLower(); if (s == "mouse") { aimWhy = ""; return false; } if (s == "stick" || OnlyPad && !NoLook) { aimWhy = ""; return true; } if (OnlyPad) { aimWhy = "Currently with the mouse: the right stick does not turn this game's camera, or too slowly."; return false; }
            if (Cfg.B("KeyMap", false)) { aimWhy = "Currently with the mouse: the keyboard mapping stands in for the gamepad."; return false; }
            if (Native.guvr_pad_known() != 1) { aimWhy = "Currently with the mouse: the game has not asked for a gamepad yet."; return false; } if (sx.dead || sx.slow || Cfg.S("StickDead", "") == "2" || Cfg.S("StickDead", "") == "3") { aimWhy = "Currently with the mouse: the right stick does not turn this game's camera, or too slowly."; return false; } aimWhy = "Currently with the right stick."; return true;
        }
        public string AimNote() { return aimWhy == "" ? null : aimWhy; }

        // ---- third person: hold the aim trigger and the hand aims. The view stays still; when the trigger is released the camera first comes back to where the player looks. ----
        bool SteadyNow(bool haveWorld, Quaternion camRot, float dt)
        {
            bool want = haveWorld && handValid && !headAim && Body.Figure && Fixes.On(Fix.HandAimThird) && L(15) > .5f && Mathf.Abs(Pitch(camRot)) < 70; if (want) { steadyEnd = 0; if (!steady) { if ((steadyWait += dt) < .12f) return false; viewYaw = Rig.Yaw(camRot) - slip; hasView = true; ResetLoop(); } return true; }
            steadyWait = 0; if (!steady) return false; steadyEnd += dt; return steadyEnd < .8f && Mathf.Abs(Mathf.DeltaAngle(Rig.Yaw(camRot), viewYaw)) > 2;
        }
        float steadyEnd, steadyWait;

        // ---- gamepad way through menus: the pointer selects the button, the trigger is A ----
        Component picked, tried; bool padClick, pickHeld; float pickAt, tryAt; int pickCount, tryCount; int menuPad = Cfg.S("MenuPad", "") == "1" ? 2 : Cfg.S("MenuPad", "") == "0" ? -2 : 0;
        float quietTill, byMouseFor; readonly PadCursor ownCursor = new PadCursor(); bool atCursor;
        bool PadMenu(bool down, string how)
        {
            padClick = false; if (menuPad < 0 || Cfg.S("AimBy", "auto") == "mouse" || Native.guvr_pad_known() != 1 || mouseGame || cursorGame || UiProbe.sleeping) return false; float now = Time.unscaledTime;
            // The game has a cursor of its own that we steer: A clicks where that one is. Choosing a button besides would press two at once.
            if (ownCursor.Follows) { tryAt = pickAt = 0; pickHeld = false; if (menuPad > 0) menuPad = 0; return false; }
            // First the mouse: it clicks exactly where the pointer is. A on the pointed button comes second, because some menus keep their own choice and A would confirm that one (a wrong click is worse than a missed one)
            if (menuPad == 0)
            {
                if (down && tryAt == 0) { Component t = UiProbe.ButtonAt(cursor); if (t != null) { tryAt = now; tried = t; tryCount = UiProbe.flat; } }
                if (tryAt > 0 && now > tryAt + .8f) { tryAt = 0; bool same = tried != null && tried.gameObject.activeInHierarchy && UiProbe.flat == tryCount; if (same) { menuPad = 1; Native.guvr_log("the mouse click did nothing in this menu, the trigger now tries A on the pointed button"); } else { menuPad = -1; Native.guvr_log("the mouse clicks in this menu, the pointer is the mouse"); } }
                return false;
            }
            // did A do anything? If the very same buttons are still there, this game's menu wants the mouse
            if (pickAt > 0 && now > pickAt + .8f) { pickAt = 0; bool same = picked != null && picked.gameObject.activeInHierarchy && UiProbe.flat == pickCount; if (!same && menuPad < 2 && ++menuPad == 2) { Cfg.Save("MenuPad", "1"); Native.guvr_log("menus work with the gamepad: pointing selects, the trigger is A"); } else if (same && menuPad == 1) { menuPad = -1; Native.guvr_log("A does not press this button, the pointer is the mouse in menus"); return false; } }
            if (pickAt > 0 || pickHeld) { pickHeld = down; padClick = down && pickAt > 0 && now < pickAt + .6f; return true; }
            Component c = UiProbe.ButtonAt(cursor); if (c == null) return false; try { if (!UiProbe.Pick(c)) return false; } catch (Exception e) { menuPad = -1; Native.guvr_log("menu: " + e.Message); return false; }
            if (down && !pickHeld) { pickHeld = padClick = true; picked = c; pickAt = now; pickCount = UiProbe.flat; } return true;
        }
        void Release() { ResetTwoHand(); Unmap(); if (cursorOn) { cursorOn = false; } Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); ReleaseKeys(); }
        static readonly int[] used = { 'W', 'A', 'S', 'D', 'R', 'E', 'F', 'Q', 0x20, 0x11, 0x10, 0x1B, 0x09, 0x25, 0x26, 0x27, 0x28 }; static void ReleaseKeys() { foreach (int k in used) Native.guvr_key(k, 0); Native.guvr_walk(0, 0, 0, 0, 1); }
        static Vector2 Turned(float x, float y, float deg) { float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector2(x * c + y * s, y * c - x * s); }

        // InControl games with the keyboard as a device of its own listen only to the device used last: hand aim is the mouse, so gamepad buttons would get lost while aiming or walking.
        bool oneDevice; float nextDevice; int deviceTries; FieldInfo devField; PropertyInfo devProp;
        bool OneDevice()
        {
            if (oneDevice || deviceTries > 30 || Time.unscaledTime < nextDevice) return oneDevice; nextDevice = Time.unscaledTime + 2; deviceTries++;
            try
            {
                if (devField == null && devProp == null) { Type t = Rig.FindType("InControl.InputManager"); if (t == null) return false; devField = t.GetField("Devices"); devProp = t.GetProperty("Devices"); if (devField == null && devProp == null) { deviceTries = 99; return false; } }
                System.Collections.IEnumerable l = (devField != null ? devField.GetValue(null) : devProp.GetValue(null, null)) as System.Collections.IEnumerable; if (l == null) return false;
                foreach (object d in l) { PropertyInfo n = Ty.Of(d).GetProperty("Name"); string s = Ty.Of(d).Name + " " + (n != null ? n.GetValue(d, null) : ""); if (s.IndexOf("Keyboard", StringComparison.OrdinalIgnoreCase) >= 0) { oneDevice = true; Native.guvr_log("input device in the game: " + s); break; } }
            }
            catch (Exception e) { deviceTries = 99; Native.guvr_log("InControl: " + e.Message); }
            return oneDevice;
        }

        // Other games ignore the mouse for as long as a gamepad is connected. When nothing at all moves the camera, the virtual gamepad is unplugged for a try. If the mouse
        // works then, it is plugged in once more: only when the mouse goes dead again was the gamepad the reason (and not a cutscene that just ended). The answer is kept per game.
        // The game hides the system cursor but leaves the mouse free, and its camera does not turn even with big mouse movements: the mouse points at things there
        // (point and click, a cursor of its own in the world). Then the pointer is the mouse. Back as soon as the game locks the mouse or its camera follows the mouse after all.
        bool autoCursor, looksByMouse; /* proven: the mouse turns the camera here, so it never points */ float lookYaw, looked; bool lookHave;
        void AutoCursor(bool haveWorld, Quaternion camRot, float dt)
        {
            if (Cfg.S("CursorGame", "") != "") return; float y = Rig.Yaw(camRot), d = lookHave ? Mathf.Abs(Mathf.DeltaAngle(lookYaw, y)) : 0; lookYaw = y; lookHave = true;
            if (!autoCursor)
            {
                if (mode == Mode.Aim && haveWorld && !looksByMouse && !rig.InBody /* the camera is only led along roughly there, its stick is often held at an end */ && (StickAims() ? (sx.dead || sy.dead) && !sx.moved && !sy.moved || sx.Ignored && !sy.Alive || sy.Ignored && !sx.Alive : cx.wraps > 0 && cy.wraps > 0) && !Mouse.Locked && !Mouse.Visible) { autoCursor = cursorGame = true; looked = 0; Native.guvr_log("the camera does not follow the mouse and the game hides its cursor without locking it: the mouse points there, so the pointer is the mouse"); }
                return;
            }
            bool still = L(17) * L(17) + L(18) * L(18) < .02f && Mathf.Abs(R(17)) < .2f; looked = d > .8f && d < 25 && still && mode == Mode.Menu && cursorOn ? looked + dt : Mathf.Max(0, looked - dt * .5f);
            if (Mouse.Locked || Mouse.Visible || !haveWorld || looked > .4f || rig.InBody) { if (looked > .4f) looksByMouse = true; autoCursor = cursorGame = false; cx.Forget(); cy.Forget(); sx.Again(); sy.Again(); Native.guvr_log("the pointer is no longer the mouse: " + (Mouse.Locked ? "the game locks it" : Mouse.Visible ? "the game shows its cursor" : !haveWorld ? "no 3D world" : looked <= .4f ? "first person view" : "the camera follows the mouse")); }
        }
        public bool cursorGame = Cfg.B("CursorGame", false); /* draws its own mouse cursor: the mouse is free, but the system cursor hidden */ bool unplugged = Cfg.B("PadBlocksMouse", false); int plugState = Cfg.S("PadBlocksMouse", "") != "" ? 3 : 0, patience = 1;
        void CheckPlug()
        {
            if (plugState == 3 || oneDevice) return; bool dead = cx.wraps >= (plugState == 0 ? patience : 1) && cx.gain == 0, moved = cx.gain != 0;
            if (plugState == 0) { if (dead && padKnown) Plug(1, true, "the mouse has no effect, trying without gamepad"); }
            else if (plugState == 1) { if (moved) Plug(2, false, "the mouse works now, checking with gamepad"); else if (dead) { patience = Math.Min(patience * 2, 16); Plug(0, false, "no difference, gamepad is back"); if (patience >= 8 && !Mouse.Locked && !cursorGame && Cfg.S("AimGainX", "") == "") { cursorGame = true; Cfg.Save("CursorGame", "1"); Native.guvr_log("the mouse is free and never turns the camera: the game draws its own cursor, the pointer is the mouse now"); } } }
            else if (moved) { Plug(3, false, "gamepad and mouse work together"); Cfg.Save("PadBlocksMouse", "0"); }
            else if (dead) { Plug(3, true, "this game ignores the mouse while a gamepad is connected"); Cfg.Save("PadBlocksMouse", "1"); }
        }
        void Plug(int state, bool un, string why) { Native.guvr_log(why); plugState = state; unplugged = un; if (state != 3 || un) RemeasureAim(); }

        // Inventories and books are often closed only by the key that opened them. B is "back" everywhere: if it alone did not close the menu, the button that opened it is pressed once more.
        int lastB, lastBtn, opener; float lastBtnAt, backAt, pulseEnd;
        int BackOut(int b, bool fresh)
        {
            const int open = X | Y | LB | RB | RS; float now = Time.unscaledTime; int edge = b & ~lastB; lastB = b;
            if (mode != Mode.Menu) { if (pulseEnd > 0 && opener == RB) Native.guvr_key(0x09, 0); opener = 0; backAt = pulseEnd = 0; if ((edge & open) != 0) { lastBtn = edge & open; lastBtnAt = now; } return b; }
            if (fresh) opener = now - lastBtnAt < 1.5f ? lastBtn : 0;
            if (opener == 0) return b; if ((edge & B) != 0) backAt = now + .5f; if (backAt > 0 && now > backAt) { backAt = 0; pulseEnd = now + .15f; Native.guvr_log("B did not close it, pressing the button that opened it"); }
            if (pulseEnd == 0) return b; bool on = now < pulseEnd; if (opener == RB && !OnlyPad) Native.guvr_key(0x09, on ? 1 : 0); else if (on) b |= opener; if (!on) pulseEnd = 0; return b;
        }
        // A gamepad in the axis table is only a promise. If the game never asks for it while being played, it is a game for keyboard and mouse.
        bool padKnown = true; float padWait; bool PadKnown(float dt)
        {
            int k = Native.guvr_pad_known(); if (k != 2) return k == 1; if (mode != Mode.Menu || mouseGame) padWait += Mathf.Min(dt, .1f); if (padWait < 5) return true; if (padWait < 99) { padWait = 99; Native.guvr_log("gamepad buttons are set up, but the game never asks for them"); } return false;
        }
        bool wasByMouse, saidByMouse, mouseGame, padWalks;
        bool newMode; int stale;   // buttons still held from before a mode change: their keys were released, pressing them again would close the menu that Escape just opened
        bool padBusy;
        // Players rebind keys, so nobody knows how a game wants to be walked: try WASD, arrow keys, gamepad stick until the character goes where the stick points.
        static readonly string[] walkNames = { "wasd", "arrows", "pad" }; int walk = Math.Max(0, Array.IndexOf(walkNames, Cfg.S("Walk", "wasd"))); bool walkKnown = Cfg.S("Walk", "") != "", wasLs; float walkTime, walkFail, lsPulse; Vector3 walkFrom; float walkDir;
        // That a game asks for a gamepad says little: many input libraries always do, and some listen to another one, a virtual one of a streaming program for example, that lies still. What counts is whether the figure moves.
        // The stick is held and nothing moves for a while: the same way goes out as keys too. Then the keys pause for a moment: if the figure walks on, it was the gamepad after all, or a film had just ended. Only when it needs the keys twice, they take over for good. A wall or a film stops both.
        bool padDeaf = Cfg.S("PadMoves", "") == "0", padSure = Cfg.S("PadMoves", "") == "1", byKeys, keysWon, keysChecked, deafAgain; int padHits, keyHits, keyTries; float moveT, moveWait, movePace; Vector3 moveFrom, moveBody; float moveDir;
        void StickRest() { moveT = 0; if (byKeys) { byKeys = keysWon = keysChecked = false; ReleaseKeys(); } }
        void StickMoves(float x, float y, bool trigger, Vector3 cam, float dt)
        {
            if (padSure || !Fixes.On(Fix.StickMoves)) return; Vector3 body = Body.Figure ? Body.At : cam; float now = Time.unscaledTime, dir = yawOf + Mathf.Atan2(x, y) * Mathf.Rad2Deg;
            if (x * x + y * y < .36f || Time.timeScale == 0 || Body.Riding || trigger /* a car drives with the triggers */) { StickRest(); return; }
            if (moveT == 0 || Mathf.Abs(Mathf.DeltaAngle(dir, moveDir)) > 50 && !keysWon) { bool k = byKeys; StickRest(); if (k) moveWait = now + .5f; moveT = .0001f; moveFrom = cam; moveBody = body; moveDir = dir; return; }
            moveT += Mathf.Min(dt, .1f); if (byKeys) { if (walk == 2) walk = 0; if (!keysWon || keysChecked || moveT < .4f) Move(x, y); if (keysWon) { CheckKeys(cam, body); return; } } Vector3 d = Untilted(cam - moveFrom), e = Untilted(body - moveBody); d.y = e.y = 0; if (e.magnitude > d.magnitude) d = e; float far = d.magnitude; bool right = far > .25f && Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dir)) < 60;
            if (!byKeys)
            {
                if (right) { keyHits = 0; if (++padHits >= 3) { padSure = true; Cfg.Save("PadMoves", "1"); Native.guvr_log("the stick of the gamepad moves the figure"); } moveT = 0; return; }
                if (far > .12f && moveT > .3f) { moveT = 0; return; } if (moveT < .7f || now < moveWait || padHits >= 2 /* it has walked before: a wall */) return; byKeys = true; keysWon = false; moveT = .0001f; moveFrom = cam; moveBody = body; return;
            }
            if (right) { keysWon = true; keysChecked = false; keyTries = 0; moveT = .0001f; moveFrom = cam; moveBody = body; movePace = 0; return; }
            if (moveT > 1) { StickRest(); moveWait = now + (++keyTries < 3 ? 1 : 8); }
        }
        void CheckKeys(Vector3 cam, Vector3 body)
        {
            if (keysChecked) return; float far = Mathf.Max((cam - moveFrom).magnitude, (body - moveBody).magnitude); if (moveT < .4f) { movePace = far / moveT; return; } if (keyUp || keyDown || keyLeft || keyRight) ReleaseKeys();
            if (moveT < .65f) { moveFrom = cam; moveBody = body; return; } if (moveT < .95f) return; keysChecked = true;   // it needs a moment to come to rest
            if (far > movePace * .3f * .4f) { keyHits = 0; StickRest(); return; }
            if (++keyHits == 1 && NewInput.Force()) { keyHits = -1; /* it needs a moment: two more tries */ return; } if (keyHits >= 2) { padDeaf = true; Cfg.Save("PadMoves", "0"); Native.guvr_log("fix StickMoves: only keys move the figure, keyboard and mouse take over"); } else Native.guvr_log("the figure stood still with the gamepad and moves with keys");
        }
        // the choice was wrong if the keys do not move the figure either
        void DeafAgain() { if (!padDeaf || deafAgain || walkSure || walkTries < 3) return; deafAgain = true; padDeaf = false; padHits = keyHits = 0; Cfg.Save("PadMoves", ""); Native.guvr_log("keys do not move the figure either, back to the gamepad"); }
        float yawOf; static Vector3 Untilted(Vector3 v) { return Rig.Untilt * v; }
        bool arrowsWalk; int walkTries; void FindWalk(float x, float y, Vector3 pos, float camYaw, float dt)
        {
            float dir = camYaw + Mathf.Atan2(x, y) * Mathf.Rad2Deg; if (x * x + y * y < .36f) { walkTime = 0; return; }
            if (walkTime == 0 || Mathf.Abs(Mathf.DeltaAngle(dir, walkDir)) > 50) { walkTime = 0.0001f; walkFrom = pos; walkDir = dir; return; }
            walkTime += dt; if (walkTime < .4f) return; Vector3 d = pos - walkFrom; d.y = 0; bool ok = d.magnitude > .25f && Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dir)) < 60; walkTime = 0;
            if (ok && walk == 2 && !padWalks) { padWalks = true; walk = 0; walkKnown = false; walkFail = 0; return; }   // keys may only have been blocked at that moment (a film, a lesson), and the mouse gets along better with them: one more try
            if (ok && walk == 1 && !arrowsWalk) { arrowsWalk = true; walk = 0; walkKnown = false; walkFail = 0; ReleaseKeys(); return; }   // the same with the arrow keys: when they come right after a film they win by chance, and many games do not know them at all (REVEIL)
            if (ok) { walkFail = 0; walkTries = 0; if (walk != 1) walkSure = true; /* from now on a standstill is a wall, a desk or a film, not the wrong keys */ if (!walkKnown || Cfg.S("Walk", "") != walkNames[walk]) { walkKnown = true; Cfg.Save("Walk", walkNames[walk]); Native.guvr_log("walking works with: " + walkNames[walk]); } return; }
            walkFail += .4f; if (walkSure || walkFail < (walkKnown || walkTries >= 3 ? 4f : .3f)) return;   // known way: probably just a wall. After one round without success the game holds the player (film, lesson): no more key storm, only a slow try now and then
            walkFail = walkKnown || walkTries >= 3 ? 3.2f - (walkTries >= 3 ? 8f : 0) : 0; walkTries++; ReleaseKeys(); walk = (walk + 1) % 3; Native.guvr_log("no movement, trying: " + walkNames[walk]);
        }
        // Directions between two keys (pad.cpp): compares where the player wants to go with where he really goes and shifts the share of the second key until both agree.
        float bend, bendPace, bendTime, bendDir, bendYaw, yawNow; Vector3 bendFrom, feetNow; int bendSaid; float Bend(float x, float y)
        {
            float to = Mathf.Atan2(x, y) * Mathf.Rad2Deg, dir = yawNow + to, now = Time.unscaledTime; if (x * x + y * y < .1f || Native.guvr_walk_exact() != 0 || Time.timeScale == 0) { bendTime = 0; return Mathf.Exp(bend); }
            if (bendTime == 0 || now - bendTime > 1 || Mathf.Abs(Mathf.DeltaAngle(dir, bendDir)) > 8 || Mathf.Abs(Mathf.DeltaAngle(yawNow, bendYaw)) > 8) { bendTime = now; bendDir = dir; bendYaw = yawNow; bendFrom = feetNow; return Mathf.Exp(bend); }
            if (now - bendTime < .2f) return Mathf.Exp(bend); Vector3 d = feetNow - bendFrom; d.y = 0; float pace = d.magnitude / (now - bendTime); bendPace = Mathf.Max(pace, bendPace * .985f); bendTime = now; bendDir = dir; bendYaw = yawNow; bendFrom = feetNow;
            float main = Mathf.Round(to / 90) * 90, off = Mathf.DeltaAngle(main, to), err = Mathf.DeltaAngle(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dir) * Mathf.Sign(off); if (Mathf.Abs(off) < 5 || Mathf.Abs(off) > 42 || d.magnitude < .15f || /* sliding along a wall: slower, or a direction that two keys cannot give */ pace < bendPace * .85f || Mathf.Abs(off) - err < -5 || Mathf.Abs(off) - err > 50) return Mathf.Exp(bend);
            bend = Mathf.Clamp(bend - err * .02f, -2.5f, 2.5f); if (bendSaid < 40 && Cfg.B("Debug", false)) { bendSaid++; Native.guvr_log("walking " + off.Txt("0") + " beside a key, off by " + (-err).Txt("0") + ", now ^" + Mathf.Exp(bend).Txt("0.00")); } return Mathf.Exp(bend);
        }
        // where the player wants to go, in the world (head and stick): the eyes use it to tell a wobbling path from a curve
        public float wantDir = float.NaN; bool keyUp, keyDown, keyLeft, keyRight; void Move(float x, float y)
        {
            wantDir = x * x + y * y > .1f ? yawNow + Mathf.Atan2(x, y) * Mathf.Rad2Deg : float.NaN;
            if (walk == 2 && mode == Mode.Aim) return; bool a = walk == 1;
            // a key that is down stays down a little longer: at the border between two directions a trembling hand would switch back and forth
            keyUp = y > (keyUp ? .32f : .42f); keyDown = y < -(keyDown ? .32f : .42f); keyLeft = x < -(keyLeft ? .32f : .42f); keyRight = x > (keyRight ? .32f : .42f);
            Native.guvr_key(a ? 0x26 : 'W', keyUp ? 1 : 0); Native.guvr_key(a ? 0x28 : 'S', keyDown ? 1 : 0); Native.guvr_key(a ? 0x25 : 'A', keyLeft ? 1 : 0); Native.guvr_key(a ? 0x27 : 'D', keyRight ? 1 : 0);
            Native.guvr_walk(Fixes.On(Fix.WalkExact) && (keyUp || keyDown || keyLeft || keyRight) ? 1 : 0, x, y, a ? 1 : 0, Bend(x, y));
        }
        // Buttons the game does not ask the gamepad for at this moment go out as the usual keys.
        int asKeys; bool saidKeys; void Missing(int b)
        {
            int w = Native.guvr_pad_wants(), m = w == -1 || OnlyPad ? 0 : b & ~w & (A | B | X | Y | LB | RB | RS | Start); int was = asKeys; asKeys = m; if ((m | was) == 0) return; if (m != 0 && !saidKeys) { saidKeys = true; Native.guvr_log("the game does not ask for this gamepad button, sending its key instead"); }
            int c = m ^ was; if ((c & A) != 0) Native.guvr_key(0x20, m & A); if ((c & B) != 0) Native.guvr_key(0x11, m & B); if ((c & X) != 0) Native.guvr_key('E', m & X); if ((c & Y) != 0) Native.guvr_key('R', m & Y); if ((c & LB) != 0) Native.guvr_key('Q', m & LB); if ((c & RB) != 0) Native.guvr_key(0x09, m & RB); if ((c & RS) != 0) Native.guvr_key('F', m & RS); if ((c & Start) != 0) Native.guvr_key(0x1B, m & Start);
        }
        // The same for the triggers: a game that never asks for them gets mouse clicks. Decided once per pull.
        readonly bool[] pulled = new bool[2], asClick = new bool[2], clicked = new bool[2]; bool saidClick; void Triggers(ref float lt, ref float rt)
        {
            int w = Native.guvr_pad_wants(); bool on = w != -1 && mode != Mode.Menu && Cfg.S("TriggerAs", "auto") == "auto" && !OnlyPad;
            for (int i = 0; i < 2; i++)
            {
                bool d = (i == 0 ? lt : rt) > .5f; if (d && !pulled[i]) asClick[i] = on && (w & (0x10000 << i)) == 0; pulled[i] = d; bool c = d && asClick[i] && mode != Mode.Menu;
                if (c != clicked[i]) { clicked[i] = c; Native.guvr_mouse_button(1 - i, c ? 1 : 0); if (c && !saidClick) { saidClick = true; Native.guvr_log("the game does not ask for the triggers, they click like the mouse"); } } if (c) { if (i == 0) lt = 0; else rt = 0; }
            }
        }
        void Keyboard(int b, float lt, float rt, float lx, float ly)
        {
            Move(lx, ly);
            Native.guvr_key(0x20, b & A); Native.guvr_key(0x11, b & B); Native.guvr_key('E', b & X); Native.guvr_key('R', b & Y); Native.guvr_key(0x10, b & LS); Native.guvr_key('F', b & RS); Native.guvr_key('Q', b & LB); Native.guvr_key(0x1B, b & Start);
            if (mode != Mode.Menu) { Native.guvr_mouse_button(0, rt > .5f ? 1 : 0); Native.guvr_mouse_button(1, lt > .5f ? 1 : 0); Native.guvr_key(0x09, b & RB); }
        }
        // Buttons that sleep while a gamepad is in use: the first click only wakes them up. If they are all still there afterwards, the click is repeated.
        // One press, one click. The trigger and A do the same on whatever the pointer is on. While pressing, the hand always moves a little: the pointer stays where it was when the press began, unless it is clearly dragged.
        // Then a look at the button itself: if it did not feel the mouse (another window over the game, a menu that only listens to the gamepad), it is pressed directly.
        bool aClick, pressing, dragged, pressDone, mouseSeen, saidDirect; float heldAt = -1, downAt, upAt; int downFrames; Vector2 pressUv; Component pressOn;
        bool pressHangs; /* a button that hangs in the world */
        Component Under(Vector2 at) { return rig.cursorInWorld ? null : UiProbe.At(at); }
        bool Press(float trigger, ref Vector2 at)
        {
            float now = Time.unscaledTime; bool a = R(20) > .5f; if (!a) aClick = false; else if (!aWas && !padLast && !ownCursor.Follows && (Under(at) != null || rig.OnWorldButton)) aClick = true; aWas = a;
            bool touch = trigger > .12f || aClick; if (!touch) { heldAt = -1; if (!pressing && !dragged && now - upAt < .08f) at = pressUv; /* the game must see the release where the press was: a pointer that jumps back to the hand in the same picture loses the click */ if (!pressing) dragged = false; else if (!dragged) at = pressUv; } else if (heldAt < 0) { heldAt = now; pressUv = at; dragged = false; }
            if (touch && !dragged) { Vector2 d = at - pressUv; d.x *= Screen.width / (float)Mathf.Max(1, Screen.height); if (d.magnitude > .045f) { if (pressing) dragged = true; else pressUv = at; } if (!dragged) at = pressUv; }
            bool down = pressing ? trigger > .3f || aClick : trigger > .45f || aClick; if (down && !pressing) { pressing = true; pressDone = false; downAt = now; downFrames = 0; pressOn = Under(at); pressHangs = pressOn == null && rig.cursorInWorld && rig.OnWorldButton; if (pressHangs) pressOn = UiProbe.On(rig.WorldButton); if (Cfg.B("Debug", false)) Native.guvr_log("press on " + (pressOn == null ? "nothing known" : pressOn.name) + (pressHangs ? " in the world" : "")); }
            if (!down && pressing && (now - downAt > .05f && downFrames > 1)) { pressing = false; upAt = now; if (!dragged) at = pressUv; } if (!pressing) return false; downFrames++; if (pressDone) return false;
            if (pressOn != null && !dragged && UiProbe.Reads(pressOn))
            {
                if (UiProbe.Held(pressOn)) { mouseSeen = true; pressOn = null; }
                else if (now - downAt > .15f && downFrames > 5)
                {
                    bool front = Native.guvr_focus(0) != 0; bool lost = Native.guvr_click_lost() == 1; int lies = pressHangs ? 1 : UiProbe.MouseOver(); if ((!front || lost || lies == 0 || lies < 0 && !mouseSeen) && Fixes.On(Fix.SureClicks)) { pressDone = UiProbe.Submit(pressOn); if (pressDone && !saidDirect) { saidDirect = true; Native.guvr_log("the button " + pressOn.name + " did not feel the mouse" + (lost ? ", another window lies over the game" : front ? "" : ", the game is not in front") + ": pressed directly"); } } pressOn = null;
                }
            }
            return !pressDone;
        }
        bool aWas; bool clickWas; float clickTwice; int clickCount; bool Again(bool d)
        {
            float now = Time.unscaledTime; if (d && !clickWas) { clickTwice = UiProbe.sleeping ? now + 1f : 0; clickCount = UiProbe.flat; } clickWas = d; if (clickTwice == 0) return d;
            if (!d && now > clickTwice - .7f && now < clickTwice && !UiProbe.sleeping) { if (UiProbe.flat == clickCount) { clickTwice = -(now + .12f); Native.guvr_log("the menu woke up for the mouse, clicking again"); } else clickTwice = 0; } if (clickTwice > 0 && now > clickTwice) clickTwice = 0;
            if (clickTwice < 0) { if (now < -clickTwice) return true; clickTwice = 0; } return d;
        }
        bool wasNear; /* trigger about to click: send the position again, the real mouse or another window may have moved it */ float nextFocus; Vector2 focusCursor; void Focus() { if (Time.unscaledTime < nextFocus) return; nextFocus = Time.unscaledTime + 3f; if (Native.guvr_focus(0) == 0 && !saidFocus) { saidFocus = true; Native.guvr_log("the game is not in front: no mouse and keys until a controller button brings it back" + (Cfg.B("KeepFront", false) ? " (the option could not do it, another program keeps the focus)" : "")); } } bool saidFocus;   // mouse events need the game window in front
        void Wheel(float y) { if (Mathf.Abs(y) < .6f) { wheelHeld = false; return; } if (wheelHeld && Time.unscaledTime < nextWheel) return; nextWheel = Time.unscaledTime + (wheelHeld ? .18f : .45f); wheelHeld = true; Native.guvr_mouse_move(0, 0, y > 0 ? 120 : -120); }

        int dpad;
        // Games for keyboard and mouse choose tools and weapons with the digits: clockwise from the top 1, 2, 3, 4.
        static void Digits(int d) { Native.guvr_key('1', d & DU); Native.guvr_key('2', d & DR); Native.guvr_key('3', d & DD); Native.guvr_key('4', d & DL); }
        void Shortcuts(float dt)
        {
            dpad = 0; float lx = L(17), ly = L(18), rx = R(17), ry = R(18);
            if (ly > .5f) dpad |= DU; if (ly < -.5f) dpad |= DD; if (lx < -.5f) dpad |= DL; if (lx > .5f) dpad |= DR; if (L(21) > .5f) dpad |= Back; if (dpad != 0) shiftUsed = true;
            if (Mathf.Abs(ry) > .2f) { rig.uiHeight += ry * dt * .5f; shiftUsed = true; } if (Mathf.Abs(rx) > .4f) { rig.uiScale *= 1 + rx * dt * .5f; shiftUsed = true; }
            if (L(16) > .6f) { rig.userScale *= 1 - dt * .3f; shiftUsed = true; } if (R(16) > .6f) { rig.userScale *= 1 + dt * .3f; shiftUsed = true; } rig.userScale = Mathf.Clamp(rig.userScale, .1f, 10);
            if (Edge(0, R(20) > .5f)) { rig.Recenter(); shiftUsed = true; Native.guvr_log("recenter"); }
            if (Edge(1, R(21) > .5f)) { forced = (forced + 1) % 3; shiftUsed = true; }
            if (Edge(3, R(19) > .5f)) { Cfg.Save("HudVisible", Cfg.B("HudVisible", true) ? "0" : "1"); shiftUsed = true; }
            if (Edge(2, L(20) > .5f)) { rig.lockHorizon = !rig.lockHorizon; shiftUsed = true; }
        }

        // Third person, or first person without hand aim: the stick leads where the player looks, and standing still the figure turns along with the player. Vehicles and ships have no figure and keep their stick as it is.
        float faceRef; bool facing;
        void Figure(ref float lx, ref float ly, float rx, float camYaw, float headYaw, float dt)
        {
            bool idle = lx * lx + ly * ly < .06f; float phys = rig.HeadYaw(); if ((!firstPerson && !Body.Figure) || Body.Riding) { faceRef = phys; return; }
            if (!idle) { float d = Mathf.DeltaAngle(camYaw, headYaw); d = Mathf.Sign(d) * Mathf.Max(0, Mathf.Abs(d) - 4); Vector2 m = Turned(lx, ly, d); lx = m.x; ly = m.y; faceRef = phys; facing = false; return; }
            if (firstPerson) return; if (Mathf.Abs(rx) > .25f || Mathf.Abs(Mathf.DeltaAngle(faceRef, phys)) > 20) facing = true; if (facing && Body.Face(rig.Main, headYaw, dt) && Mathf.Abs(rx) < .25f) { facing = false; faceRef = phys; }
        }

        // First person shows itself when the player turns: the camera stays where it is. Behind a figure it flies around it.
        float spinYaw, spinSum, spinWay; Vector3 spinAt; int spinFrame; void InPlace(Vector3 p, Quaternion q, float rx, bool idle, float dt)
        {
            float y = Rig.Yaw(q), d = Mathf.Abs(Mathf.DeltaAngle(spinYaw, y)), w = (p - spinAt).magnitude; bool fresh = Time.frameCount - spinFrame > 1; spinYaw = y; spinAt = p; spinFrame = Time.frameCount; if (fresh || firstPerson || Body.Riding) { spinSum = spinWay = 0; return; }
            if (!idle || Mathf.Abs(rx) < .4f || Time.timeScale == 0) { if (!idle) spinSum = spinWay = 0; return; } if (d > 25) { spinSum = spinWay = 0; return; } spinSum += d; spinWay += w; if (spinSum < 70) return;
            float radius = spinWay / (spinSum * Mathf.Deg2Rad); spinSum = spinWay = 0; if (radius < .3f && !(Body.Figure && (Body.Marked(Body.Root) || (Body.HeadAt - p).magnitude < 3))) /* a wall can press the camera against the figure: then it turns on the spot as well */ rig.TurnsInPlace(radius);
        }

        // The game knows a gamepad, but its right stick does not turn the view (own settings, other axes): the mouse helps out. Without any turning first person would never be recognised.
        float deafYaw, deafFor; bool mouseHelps, helping, saidDeaf; int deafFrame; bool Deaf(float yaw, float rx, float dt)
        {
            float d = Mathf.Abs(Mathf.DeltaAngle(deafYaw, yaw)); bool fresh = Time.frameCount - deafFrame > 1; deafYaw = yaw; deafFrame = Time.frameCount; if (fresh || Mathf.Abs(rx) < .5f || Time.timeScale == 0 || !Mouse.Locked || Cfg.S("AimBy", "auto") == "stick") { deafFor = 0; helping = false; return false; }
            if (helping) { if (d > .02f) { if (!mouseHelps && !saidDeaf) { saidDeaf = true; Native.guvr_log("the right stick does not turn the view, the mouse does"); } mouseHelps = true; if (!sx.moved) sx.dead = sy.dead = true; } else if ((deafFor += dt) > 3) mouseHelps = false; return true; }
            if (d > .02f) { deafFor = 0; mouseHelps = false; return false; } deafFor += dt; if (deafFor > (mouseHelps ? .08f : .5f)) { helping = true; deafFor = 0; } return helping;
        }

        // ---- view direction ----
        float prevYaw, prevPitch; bool havePrev;
        void Follow(Quaternion camRot, bool world) { if (world) { viewYaw = Rig.Yaw(camRot) - slip; hasView = true; } }
        // Many games swing their camera behind the figure while it walks, glides or rides. The stick leads where the player looks, so with the head turned a little the figure would turn, the camera after it, the
        // view with the camera, the stick with the view: round and round. So what the camera turns by itself towards the player's look does not turn the view. Through the eyes of the figure nothing of it does.
        public float slip; float slipYaw, byHand; int slipFrame; public void NoSlip() { slip = 0; }
        void Slip(Quaternion camRot, float lx, float ly, float rx, float headYaw, float dt)
        {
            float y = Rig.Yaw(camRot), d = Mathf.DeltaAngle(slipYaw, y); bool fresh = Time.frameCount - slipFrame > 1; slipYaw = y; slipFrame = Time.frameCount; byHand = Mathf.Abs(rx) > .15f ? .6f : byHand - dt;
            if (firstPerson || !Body.Figure || Body.Riding || !Fixes.On(Fix.CalmTurns)) { slip = 0; return; } if (fresh) { slip = hasView ? Mathf.DeltaAngle(viewYaw, y) : 0; if (Mathf.Abs(slip) > 60) slip = 0; return; }
            if (Mathf.Abs(d) > 25) { slip = 0; return; } if (byHand > 0 || lx * lx + ly * ly < .06f || d == 0) return; if (rig.InBody) { slip = Mathf.Repeat(slip + d + 180, 360) - 180; return; }
            float want = Mathf.DeltaAngle(y - d, headYaw); if (want * d > 0) slip = Mathf.Clamp(slip + Mathf.Sign(d) * Mathf.Min(Mathf.Abs(d), Mathf.Abs(want)), -60, 60);
        }
        // A menu opened while the hand aims to the side must not swing the view there: only what the game itself turns from now on counts, and a cut to another place.
        Vector3 turnAt; float turnYaw; int turnFrame;
        void FollowTurns(Vector3 p, Quaternion q)
        {
            float y = Rig.Yaw(q), d = Mathf.DeltaAngle(turnYaw, y); if (Time.frameCount - turnFrame > 1) { /* just opened */ if ((p - camBefore).magnitude > 2 * rig.worldScale) viewYaw = y; } else if (Mathf.Abs(d) > 25 || (p - turnAt).magnitude > 2 * rig.worldScale) viewYaw = y; else viewYaw += d;
            turnAt = p; turnYaw = y; turnFrame = Time.frameCount;
        }
        Vector3 camBefore;
        // Back from a menu: games often show their menus through another camera (a map, a room in the background), and the view followed it. The game camera from before
        // still looks where it did, and the loop would swing it round to the menu camera's direction (a quick jerk, then the world faces elsewhere).
        // Is the game camera back at its place, the view is the one from before the menu, plus what the game itself turned the camera meanwhile.
        float aimView, aimCamYaw, leftView, leftCamYaw, backTill; Vector3 leftAt; bool away;
        void ViewBack(bool haveWorld, Vector3 camPos, Quaternion camRot)
        {
            if (Time.unscaledTime > backTill) { backTill = 0; return; } if (!haveWorld || (camPos - leftAt).magnitude > 2 * rig.worldScale) return;
            float was = viewYaw; viewYaw = Mathf.Repeat(leftView + Mathf.DeltaAngle(leftCamYaw, Rig.Yaw(camRot)), 360); hasView = true; slip = 0; backTill = 0; ResetLoop();
            if (Mathf.Abs(Mathf.DeltaAngle(was, viewYaw)) > 2) Native.guvr_log("back from the menu: the view as before (" + Mathf.DeltaAngle(was, viewYaw).Txt("F0") + " degrees)");
        }
        void FollowGame(Quaternion camRot) { slip = 0; viewYaw = Rig.Yaw(camRot); }
        void Turn(float x, float dt)
        {
            if (Cfg.S("Turn", "smooth").ToLower() == "smooth") { if (Mathf.Abs(x) > .2f) rig.TurnView(x * Cfg.F("TurnSpeed", 120) * dt); return; }
            if (Mathf.Abs(x) < .4f) snapped = false; else if (!snapped && Mathf.Abs(x) > .7f) { snapped = true; rig.TurnView(Mathf.Sign(x) * Cfg.F("TurnAngle", 30)); }
        }

        // ---- the game camera is steered by real mouse movement until it looks where the hand points ----
        // Every game turns a different amount per mouse count. One short pulse there and back measures it (the view is decoupled, so nobody sees it); the value is kept per game.
        class Chan
        {
            public float gain, sent, cand; public int wraps; readonly string key; int k = 12, phase, t; float start, d1, pend, rem, bad, wait, quiet, lately; bool hold;
            public Chan(string key) { this.key = key; gain = Cfg.F(key, 0); calmKey = key.Replace("Gain", "Calm"); calm = Mathf.Clamp(Cfg.F(calmKey, 1), .05f, 1); lagKey = key.Replace("Gain", "Lag"); lag = Mathf.Clamp(Cfg.F(lagKey, 0), 0, 1.5f); /* overshooting, and never looked for smoothing: measured by an older version, too small and slowed down for no reason */ if (gain != 0 && calm < .9f && Cfg.S(lagKey, "") == "" && Fixes.On(Fix.SmoothedLook)) { gain = 0; calm = 1; } }
            // A game that smooths the mouse itself shows our movement late: the loop keeps sending, the camera runs past the hand, back again further, until it spins round.
            // Such an overshoot is told from a moving hand by who made the error: the camera running on past the target, not the target running away. Each few of them make the loop calmer, for good in this game.
            public float calm = 1; readonly string calmKey; int sign; float peak, camAcc, camAtPeak, overSince = -99; int overs;
            // How long the game itself smooths the mouse, in seconds, 0: hardly. Measured together with the speed. With it the loop knows that a camera still on its way will arrive: it waits for it instead of pushing on.
            public float lag; readonly string lagKey; readonly List<Vector2> way = new List<Vector2>(); float lagSum;
            // time the way from 10 to 90 percent took: a mere delay has none, smoothing shows here
            float Glide(float all) { float a = -1, b = -1; foreach (Vector2 p in way) { if (a < 0 && Mathf.Abs(p.y) >= .1f * Mathf.Abs(all)) a = p.x; if (b < 0 && Mathf.Abs(p.y) >= .9f * Mathf.Abs(all)) { b = p.x; break; } } return a < 0 || b < 0 ? 0 : (b - a) / 2.2f; }
            bool Coming(float d) { if (!Fixes.On(Fix.SmoothedLook) || Mathf.Abs(d) < 1 || wait > 3) return false; for (int i = way.Count - 1; i >= 0; i--) if (way[i].x <= wait - .1f) return Mathf.Abs(d - way[i].y) > .006f * Mathf.Max(1, Mathf.Abs(d)); return true; }
            void Overshoot(float err, float obs)
            {
                int s = err > 2 ? 1 : err < -2 ? -1 : 0; if (s == 0) return; camAcc += obs;
                if (s == sign) { if (Mathf.Abs(err) > peak) { peak = Mathf.Abs(err); camAtPeak = camAcc; } return; }
                if (sign != 0 && peak > 12 && camAtPeak * sign < -.7f * peak)
                {
                    float now = Time.unscaledTime; if (now - overSince > 6) { overSince = now; overs = 0; }
                    if (++overs >= 3 && calm > (lag > 0 ? .25f : .05f)) { calm = Mathf.Max(.05f, calm * .5f); overs = 0; overSince = -99; if (lag == 0) Soft(); Cfg.Save(calmKey, calm.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)); Native.guvr_log(key + ": the camera follows the mouse late and overshoots, aiming calmer (" + calm.Txt("F2") + ")"); }
                }
                sign = s; peak = Mathf.Abs(err); camAcc = 0; camAtPeak = 0;
            }
            // A menu may have turned "invert mouse" on or off. Then every correction pushes the camera further from the hand until it hangs at its upper or lower end, and no movement of the hand gets it back.
            // So after a menu, when the camera stands still far from the hand, one small push the other way tells: if it brings the camera closer, up and down are the other way round now.
            bool doubt; float good, near, still, test, testAt, testErr; public void Doubt() { doubt = true; good = near = still = test = 0; }
            bool Reversed(float angle, float err, float obs, float dt, out int push)
            {
                push = 0;
                if (test > 0)
                {
                    test += dt; float d = Mathf.DeltaAngle(testAt, angle); if (Mathf.Abs(d) < 1.5f) { if (test > .3f + lag * 2) { test = 0; still = -1; } return true; }
                    doubt = false; test = 0; Soft(); if (d * testErr < 0) return false;
                    gain = -gain; overs = sign = 0; peak = camAcc = camAtPeak = 0; Cfg.Save(key, gain.ToString("F5", System.Globalization.CultureInfo.InvariantCulture)); Native.guvr_log(key + ": the game has turned the direction of the mouse round, going along"); return false;
                }
                float a = Mathf.Abs(err); good = Mathf.Max(0, good + obs * Mathf.Sign(err)); near = a < 1 ? near + dt : 0; if (good > 4 && near > .1f) { doubt = false; return false; }
                if (a > 8 && Mathf.Abs(obs) < .02f) still += dt; else if (still > 0) still = 0; else still = Mathf.Min(0, still + dt); if (still < .3f + lag * 2) return false;
                test = dt; testAt = angle; testErr = err; Soft(); push = Mathf.Clamp(Mathf.RoundToInt(4 / Mathf.Abs(gain)), 1, 150) * (err * gain > 0 ? -1 : 1); return true;
            }
            public void Forget() { lag = 0; gain = 0; cand = 0; k = 12; wraps = 0; Soft(); }
            public bool busy; float away, rest;
            public void Soft() { sent = pend = rem = quiet = lately = 0; phase = 0; bad = 0; hold = false; }
            // rates are tuned for 90 frames per second, n = how many of those this frame stands for
            public int Step(float angle, float err, float obs, float dt, float lead = 0)   // lead: how far the target itself moved since the last frame
            {
                float n = Mathf.Clamp(dt * 90, .05f, 3);
                if (gain == 0) return Measure(angle, dt); Overshoot(err, obs);
                int other; if (doubt && Fixes.On(Fix.MouseReversed) && Reversed(angle, err, obs, dt, out other)) return other;
                // a held gamepad button can switch the game to another look sensitivity: let go of the mouse when that makes it worse
                if (!busy) away = rest = 0; else if (Fixes.On(Fix.BusyAim)) { bad = 0; if (rest > 0) { rest -= dt; sent = pend = rem = 0; return 0; } /* worse is the camera running away from the hand, not the hand turning on: that used to stop the camera for as long as the player walked */ away = Mathf.Max(0, away - obs * Mathf.Sign(err) - dt * 2); if (away > 12) { away = 0; rest = .7f; Fixes.May(Fix.BusyAim, "the camera runs away from the hand while a button is held"); } } else bad = 0;
                // Movement the game has not shown yet. Many games smooth the mouse: the camera comes round over a few hundredths of a second. As long as it is on its way nothing is forgotten, otherwise the rest would be sent
                // once more and the camera would run past the hand. Only when it stands still although something is missing was the movement swallowed. What the camera does beyond that is the game's own doing (kick of a weapon).
                float due = pend + sent * gain, came = lag > 0 ? obs : due * obs > 0 ? Mathf.Min(Mathf.Abs(obs), Mathf.Abs(due)) * Mathf.Sign(due) : 0, few = lag > 0 ? Mathf.Min(.045f, .15f * dt / lag / n) : .045f, boost = lag > 0 ? Mathf.Clamp(lag / .09f, 1, 1.4f) : 1; pend = due - came; quiet = Mathf.Abs(pend) < .05f ? 0 : Mathf.Abs(came) > few * n * Mathf.Abs(pend) ? Mathf.Max(0, quiet - dt * .5f) : Mathf.Min(quiet + dt, Mathf.Max(.15f, lag * 1.5f)); if (lag > 0 && Mathf.Abs(sent * gain) > .05f * Mathf.Abs(pend) + .02f) quiet = 0;
                if (quiet > Mathf.Max(.05f, lag * 1.2f)) pend *= Mathf.Pow(1 - .25f * calm, n); lately = lately * Mathf.Exp(-dt / Mathf.Max(.15f, lag * 4)) + Mathf.Abs(sent * gain); float most = Mathf.Max(Mathf.Abs(err) * boost, lately) * (lag > 0 ? 1.5f : 1); pend = Mathf.Clamp(pend, -most, most);
                float lim = 15 * n * calm * boost / Mathf.Abs(gain), speed = Cfg.F("AimSpeed", .35f), near = 1 - Mathf.Pow(1 - Mathf.Clamp(speed * calm, .01f, .95f), n), m = Mathf.Clamp(((err * boost - pend) * near + lead * boost * (1 - near) * calm * Mathf.Min(1, speed / .35f)) / gain, -lim, lim) + rem;   // the hand's own movement goes to the game at once, only what is still missing is made up bit by bit
                float one = Mathf.Abs(gain); /* closer than half a mouse count is impossible */ if (Mathf.Abs(err) < (hold ? Mathf.Max(.3f, one * .9f) : Mathf.Max(.08f, one * .6f)) && (lag == 0 || Mathf.Abs(pend) < .5f)) { m = 0; hold = true; } else hold = false;
                int r = Mathf.RoundToInt(m); rem = hold ? 0 : m - r; sent = r; if (Mathf.Abs(err) <= 20) bad = 0; else if (Mathf.Abs(obs) > .02f) bad += n; /* a camera that stands still was stopped by the game, the value is not wrong */ if (bad > 120) { Native.guvr_log(key + ": no longer fits, measuring again"); gain = 0; k = 12; Soft(); } return r;
            }
            int Measure(float angle, float dt)
            {
                if (phase == 0) { start = angle; t = 0; wait = 0; phase = 1; way.Clear(); lagSum = 0; return k; } wait += dt; float d = Mathf.DeltaAngle(start, angle); if (way.Count < 1000) way.Add(new Vector2(wait, d)); if (++t < 12 || wait < .2f || Coming(d)) return 0; /* a game that smooths the mouse is still turning now: cut off here the value would be far too small */ lagSum += Glide(d) / 2; way.Clear();
                if (phase == 1) { d1 = d; start = angle; t = 0; wait = 0; phase = 2; return -k; }
                phase = 0; float m = (d1 - d) / 2;
                if (Mathf.Abs(m) >= 2.5f && d1 * d < 0 && Mathf.Abs(d1 / d) > .5f && Mathf.Abs(d1 / d) < 2)
                {
                    // a camera that sways by itself (title scenes, cutscenes) can fake one answer: only two that agree count
                    float g = m / k; if (cand == 0 || g / cand < .7f || g / cand > 1.43f) { cand = g; return 0; }
                    gain = (g + cand) / 2; cand = 0; Soft(); wraps = 0; calm = 1; lag = lagSum > .05f && Fixes.May(Fix.SmoothedLook, "the camera glides after the mouse for " + lagSum.Txt("F2") + " s") ? Mathf.Min(lagSum, 1.5f) : 0; Cfg.Save(calmKey, ""); Cfg.Save(lagKey, lag.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)); Cfg.Save(key, gain.ToString("F5", System.Globalization.CultureInfo.InvariantCulture)); Native.guvr_log(key + " measured: " + gain.Txt("F4") + " degrees per mouse count");
                }
                else if (Mathf.Abs(m) < 2.5f) { k = k * 5 / 2; if (k > 900) { k = 12; wraps++; } } return 0;
            }
        }
        readonly Chan cx = new Chan("AimGainX"), cy = new Chan("AimGainY"); float stuck; bool frozen; float frozenYaw, frozenPitch, handYaw, handPitch, restX, restY, probeAt; int probe;
        float deadProof; void ResetLoop() { havePrev = false; cx.Soft(); cy.Soft(); sx.Soft(); sy.Soft(); stickX = stickY = 0; stuck = 0; frozen = false; }
        public static float Pitch(Quaternion q) { Vector3 d = q * Vector3.forward; if (Rig.Tilted) d = Rig.Untilt * d; return -Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg; }
        // Through the eyes of a figure the game's camera still flies behind it, and much of the game hangs on what that camera sees: it hides everything else. Steered by the hand all the time, half the world
        // would come and go. So it looks where the player looks, roughly and without moving for every glance, and follows the hand only while a trigger is held.
        float handTill, aimLog; bool chase, aimReady;
        // The figure looks where the player looks (TurnBody=head); the hand takes over only while a trigger is held. Shots wait a moment until the game's camera has come round to the hand.
        public bool HandTurns { get { return Time.unscaledTime <= handTill; } } public bool HandAims { get { return HandTurns || rig.InBody && rig.CenterAims; } }
        public bool HeadTurnsBody { get { return firstPerson && !headAim && Cfg.S("TurnBody", "hand") == "head"; } }
        readonly float[] pullAt = new float[2]; readonly bool[] pullOn = new bool[2];
        void HoldShot(ref float lt, ref float rt)
        {
            for (int i = 0; i < 2; i++)
            {
                float v = i == 0 ? lt : rt; if (v <= .3f) { pullOn[i] = false; continue; } if (!pullOn[i]) { pullOn[i] = true; pullAt[i] = Time.unscaledTime; }
                if (!aimReady && Time.unscaledTime - pullAt[i] < .25f + Mathf.Min(.5f, cx.lag * 2)) v = Mathf.Min(v, .45f); if (i == 0) lt = v; else rt = v;
            }
        }
        // After a hitch our own mouse movement arrives some frames late and all at once. That is no cut of the game, the view must not jump with it.
        readonly float[] late = new float[240], lateTime = new float[240]; int lateAt; bool Late(float oy) { float sum = 0, now = Time.unscaledTime, back = Mathf.Min(.6f / cx.calm + cx.lag * 3, 2.5f); /* a game that smooths the mouse shows it later still */ for (int i = 0; i < late.Length; i++) if (now - lateTime[i] < back) sum += late[i]; return sum * oy > 0 && Mathf.Abs(oy) < Mathf.Abs(sum) * 1.3f + 5; }
        // The reticle must sit on the hand like a laser. The game's camera comes round some frames later, and on its way it may run past the hand and back: drawn where the camera looks, the reticle would drag and bounce.
        // So for as long as the hand moves, and a moment longer, it is drawn where the camera is about to be. "reach" is how far the hand has turned lately: no more than that can be mere delay. With the hand at rest it fades,
        // and the reticle shows the true aim of the game: the kick of a weapon, a camera that is held or has reached its end.
        public float leadYaw, leadPitch; float reach, wasYaw, wasPitch; bool haveWas;
        void Lead(float wy, float wp, float ey, float ep, float dt)
        {
            float t = .2f / Mathf.Clamp(cx.calm, .25f, 1) + cx.lag * 2, way = haveWas ? Mathf.Abs(Mathf.DeltaAngle(wasYaw, wy)) + Mathf.Abs(wp - wasPitch) : 0; wasYaw = wy; wasPitch = wp; haveWas = true;
            reach = Mathf.Min(reach * Mathf.Exp(-dt / t) + way, 180); float off = Mathf.Sqrt(ey * ey + ep * ep), k = off < .01f || !Fixes.On(Fix.AimLead) ? 0 : Mathf.Min(1, reach / off); leadYaw = ey * k; leadPitch = ep * k;
        }
        void AimLoop(Vector3 camPos, Quaternion camRot, float dt, bool byStick, float headYaw, float lt, float rt)
        {
            if (lt > .4f || rt > .3f) handTill = Time.unscaledTime + .6f; bool lazy = TwoHandWeight == 0 && (rig.InBody || HeadTurnsBody) && !steady && !HandAims && Fixes.On(Fix.CalmCamera); aimReady = false; leadYaw = leadPitch = 0; if (!havePrev) { haveWas = false; reach = 0; }
            if (cx.gain != 0 && cy.gain != 0) { float q = Mathf.Abs(cx.gain / cy.gain); if (q > 4 || q < .25f) { Native.guvr_log("mouse speeds sideways " + cx.gain.Txt("F4") + " and up/down " + cy.gain.Txt("F4") + " cannot both be right, measuring again"); cx.Forget(); cy.Forget(); Cfg.Save("AimGainX", "0"); Cfg.Save("AimGainY", "0"); } }
            float yaw = Rig.Yaw(camRot), pitch = Pitch(camRot); if (!hasView) { viewYaw = yaw; hasView = true; }
            float oy = havePrev ? Mathf.DeltaAngle(prevYaw, yaw) : 0, op = havePrev ? pitch - prevPitch : 0; prevYaw = yaw; prevPitch = pitch; havePrev = true;
            if (Led(camPos, yaw, Mathf.Abs(pitch) > 80 ? 0 : oy, dt)) return;
            if (Mathf.Abs(pitch) > 80) oy = 0;   // yaw is meaningless when the camera looks straight up or down
            else if (byStick ? !sx.moved && sx.dead : cx.wraps > 0) { if (!rig.InBody || !Walking || Mathf.Abs(oy) > 25) viewYaw += oy; }   // game never reacted to the mouse so far
            else if (Mathf.Abs(oy) > 25 && (byStick ? sx.moved && !steady : Mathf.Abs(cx.sent * cx.gain) < 8 && cx.gain != 0 && !Late(oy))) { viewYaw += oy; oy = 0; }     // teleport, cutscene cut
            bool back = steady && L(15) <= .5f; if (Rig.Tilted) back = false; Vector3 target = back ? camPos + Quaternion.Euler(0, viewYaw, 0) * Vector3.forward * 20 : headAim ? rig.HandTarget(rig.Head(), rig.HeadTurn()) : rig.HandTarget(PlayAimPos, PlayAimRot), d = Rig.Untilt * (target - camPos); float wy = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, wp = -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1, 1)) * Mathf.Rad2Deg;
            if (lazy) frozen = false; if (frozen) { Frozen(yaw, pitch, wy, wp); if (frozen) return; }
            float ey = Mathf.DeltaAngle(yaw, wy), ep = Mathf.Clamp(wp, -70, 70) - pitch; viewYaw = Mathf.Repeat(viewYaw, 360);
            float goX = 0, goY = 0; if (lazy || back) { haveWas = false; reach = 0; } else { if (haveWas && Fixes.On(Fix.AimLead)) { goX = Mathf.DeltaAngle(wasYaw, wy); goY = Mathf.Clamp(wp, -70, 70) - Mathf.Clamp(wasPitch, -70, 70); } Lead(wy, wp, ey, ep, dt); }
            if (!lazy) aimReady = Mathf.Abs(ey) < 2.5f && Mathf.Abs(ep) < 2.5f;
            if (lazy && !(rig.InBody && !Walking)) { ey = Mathf.DeltaAngle(yaw, headYaw); ep = Mathf.Clamp(Pitch(rig.EyeTurn()), -70, 70) - pitch; chase = true; }   // like "Rotation Yaw" of UEVR: the figure turns with the head, all the time
            else if (lazy) { ey = Mathf.DeltaAngle(yaw, headYaw); float hp = Pitch(rig.EyeTurn()), low = Mathf.Clamp(hp, -25, 35); ep = Mathf.Abs(pitch - low) > 25 ? low - pitch : 0; if (Mathf.Abs(ey) > 28 || ep != 0) chase = true; else if (Mathf.Abs(ey) < 5) chase = false; ledErr = ey; if (!chase && (byStick || cx.gain != 0)) { cx.Soft(); cy.Soft(); sx.Soft(); sy.Soft(); stickX = stickY = 0; stuck = 0; return; } }
            ledErr = ey;
            if (byStick)
            {
                sx.steep = false; sy.steep = Mathf.Abs(pitch) > 60; stickX = Mathf.Abs(pitch) > 80 ? 0 : sx.Step(ey, oy, dt); stickY = sy.Step(-ep, -op, dt);
                if (Cfg.B("Debug", false) && Time.unscaledTime > aimLog) { aimLog = Time.unscaledTime + 1; Native.guvr_log("aim by stick: lazy " + lazy + " yaw " + yaw.Txt("F1") + " pitch " + pitch.Txt("F1") + " off " + ey.Txt("F1") + "/" + ep.Txt("F1") + " stick " + stickX.Txt("F2") + "/" + stickY.Txt("F2") + " coast " + sx.Coast.Txt("F3")); } if (!saidStick) { saidStick = true; Native.guvr_log("the right stick aims"); } if ((sx.dead || sx.slow) && Cfg.S("AimBy", "auto") == "auto" && (!OnlyPad || NoLook)) { if (sx.slow) Cfg.Save("StickDead", "2"); /* a title picture does not turn either: for good only when the mouse does turn the camera */ deadProof = 0; Native.guvr_log("the right stick " + (sx.dead ? "does not turn the camera" : "turns the camera too slowly for a hand") + ", aiming with the mouse"); ResetLoop(); } return;
            }
            cx.busy = cy.busy = padBusy; int mx = Mathf.Abs(pitch) > 80 ? 0 : cx.Step(yaw, ey, oy, dt, goX), my = cy.Step(pitch, ep, op, dt, goY);
            if (Cfg.B("Debug", false) && Time.unscaledTime > aimLog) { aimLog = Time.unscaledTime + 1; Native.guvr_log("aim loop: lazy " + lazy + " frozen " + frozen + " yaw " + yaw.Txt("F1") + " pitch " + pitch.Txt("F1") + " off " + ey.Txt("F1") + "/" + ep.Txt("F1") + " mouse " + mx + "/" + my + " busy " + padBusy); }
            if (Native.guvr_mouse_move(mx, my, 0) == 0) { Focus(); mx = my = 0; }
            if (sx.dead && deadProof < .4f && cx.gain != 0 && Mathf.Abs(cx.sent) > 2 && Mathf.Abs(oy) > .2f && (deadProof += dt) >= .4f)
            {
                // A film or a lesson holds the camera against stick and mouse alike, and whoever has the turn when it ends seems to be the one that works. Now the camera is free for certain: the stick gets one more try, and only then it counts for good.
                // "1" was written before that second try existed (In Sound Mind walked with single keys, in zigzags, because of it) and no longer counts.
                deadProof = 0; if (!stickAgain && Fixes.May(Fix.StickAgain, "a second try for the right stick")) { stickAgain = true; sx.Again(); sy.Again(); ResetLoop(); Native.guvr_log("the camera is free now, trying the right stick once more"); return; } string sd = OnlyPad ? "3" : "2"; if (Cfg.S("StickDead", "") != sd && Cfg.S("StickDead", "") != "3") Cfg.Save("StickDead", sd);
            }
            if (!lazy && cx.gain != 0 && Mathf.Abs(ey) > 6 && Mathf.Abs(oy) + Mathf.Abs(op) < .02f && mx != 0) { stuck += dt; if (stuck > .3f) { stuck = 0; frozen = true; frozenYaw = yaw; frozenPitch = pitch; handYaw = wy; handPitch = wp; restX = restY = 0; probe = 0; probeAt = Time.unscaledTime + 1; cx.Soft(); cy.Soft(); if (Time.unscaledTime > frozenTold) { frozenTold = Time.unscaledTime + 20; Native.guvr_log("the game holds the camera, the hand moves the mouse directly"); } return; } } else stuck = 0;
            cx.sent = mx; cy.sent = my;
            lateAt = (lateAt + 1) % late.Length; late[lateAt] = mx * cx.gain; lateTime[lateAt] = Time.unscaledTime;
        }
        // A car ride, a boat, a scene seen through the eyes of the figure: the game moves the player without the stick and turns the camera, whatever the hand asks for. The view stands still while aiming, so it would
        // look out of the side window soon, and the loop would pull at the camera all the time. Known by both together: carried along, and the camera turns away from the hand. Then the view goes with the camera
        // and nothing is steered, until the camera has been quiet for a while or the player walks.
        bool led, saidLed; float ledGo, ledErr, ledWay, ledCarried, ledQuiet, ledRest; Vector3 ledAt; int ledFrame;
        float ledDue, ledDue2; bool Led(Vector3 p, float yaw, float oy, float dt)
        {
            Vector3 way = Rig.Untilt * (p - ledAt); way.y = 0; bool fresh = Time.frameCount - ledFrame > 1; ledAt = p; ledFrame = Time.frameCount; float u = rig.worldScale;
            if (fresh || !firstPerson || steady || Walking && !(led && ledQuiet < .3f) || Time.timeScale == 0 || !Fixes.On(Fix.LedView)) { led = false; ledGo = ledWay = ledCarried = ledErr = 0; return false; }
            if (!led)
            {
                if (way.magnitude < 2 * u) ledGo = Mathf.Lerp(ledGo, way.magnitude / Mathf.Max(dt, .001f), 1 - Mathf.Exp(-dt * 6)); /* in physics steps some pictures stand still */ ledCarried = Mathf.Clamp(ledCarried + (ledGo > .5f * u ? dt : -dt), 0, 1);
                if (Mathf.Abs(oy) > 25) ledWay = 0; else if (Mathf.Abs(ledErr) > 8 && oy * ledErr < 0) ledWay += Mathf.Abs(oy); else ledWay = Mathf.Max(0, ledWay - Mathf.Abs(oy) * 2);
                if (ledWay < 12 || ledCarried < .4f) return false;
                led = true; ledDue = ledDue2 = 0; ledQuiet = 0; ledRest = Mathf.DeltaAngle(viewYaw, yaw) - oy; sx.Soft(); sy.Soft(); cx.Soft(); cy.Soft(); frozen = false; stuck = 0; if (!saidLed) { saidLed = true; Native.guvr_log("the game leads the player and turns the camera: the view goes along"); }
            }
            ledQuiet = Mathf.Abs(oy) < 1.5f * dt ? ledQuiet + dt : 0; float k = Mathf.Clamp(ledRest, -40 * dt, 40 * dt); ledRest -= k; /* games turn their camera in physics steps, 30 a second in Blackwood Crossing: two soft stages make an even turn of it */ float soft = 1 - Mathf.Exp(-dt * 16), one, two; ledDue += oy; one = ledDue * soft; ledDue -= one; ledDue2 += one; two = ledDue2 * soft; ledDue2 -= two; viewYaw = Mathf.Repeat(viewYaw + two + k, 360);
            stickX = stickY = 0; cx.sent = cy.sent = 0; haveWas = false; reach = 0; aimReady = false; if (ledQuiet > 2.5f) { led = false; ledWay = ledCarried = ledErr = 0; } return true;
        }
        // The game holds its camera, often because something is looked at from all sides: now the mouse follows the movement of the hand and nothing else. Once a second a tiny push finds out whether the camera moves again.
        float frozenTold; void Frozen(float yaw, float pitch, float wy, float wp)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(frozenYaw, yaw)) > .7f || Mathf.Abs(pitch - frozenPitch) > .7f) { frozen = false; cx.Soft(); cy.Soft(); return; }
            float gy = cy.gain != 0 ? cy.gain : cx.gain; restX += Mathf.DeltaAngle(handYaw, wy) / cx.gain; restY += (wp - handPitch) / gy; handYaw = wy; handPitch = wp; int mx = Mathf.RoundToInt(restX), my = Mathf.RoundToInt(restY); restX -= mx; restY -= my;
            int k = Mathf.Clamp(Mathf.RoundToInt(1.5f / Mathf.Abs(cx.gain)), 1, 40) * (cx.gain < 0 ? -1 : 1); mx = Mathf.Clamp(mx, -80, 80); my = Mathf.Clamp(my, -80, 80); if (probe == 0 && Time.unscaledTime > probeAt) { probe = 1; mx += k; } else if (probe > 0 && ++probe > 5) { probe = 0; probeAt = Time.unscaledTime + 1; mx -= k; } if (mx != 0 || my != 0) Native.guvr_mouse_move(mx, my, 0);
        }
        public string Debug() { return mode + " gain " + cx.gain.Txt("F3") + "/" + cy.gain.Txt("F3") + " sent " + (byStick ? "stick " + stickX.Txt("F2") + "/" + stickY.Txt("F2") : cx.sent + "/" + cy.sent) + " cam " + prevYaw.Txt("F1") + "/" + prevPitch.Txt("F1") + " view " + viewYaw.Txt("F1"); }
    }
}
