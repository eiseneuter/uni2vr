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
        readonly Rig rig; readonly float[] v = new float[48]; int forced; Mode last = Mode.Pad;
        bool shiftUsed, snapped, wheelHeld; float shiftSince = -1, startPulse; readonly bool[] was = new bool[8]; float nextWheel, menuSeen = -9; bool wasKeys;
        public readonly Menu menu; public Controls(Rig r) { rig = r; menu = new Menu(r, this); }

        const int A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000, LB = 0x100, RB = 0x200, Back = 0x20, Start = 0x10, LS = 0x40, RS = 0x80, DU = 1, DD = 2, DL = 4, DR = 8;
        float L(int i) { return v[i]; } float R(int i) { return v[24 + i]; }
        bool Edge(int i, bool now) { bool e = now && !was[i]; was[i] = now; return e; }
        static Vector3 Pos(float[] a, int o) { return new Vector3(a[o], a[o + 1], -a[o + 2]); }
        static Quaternion Rot(float[] a, int o) { return new Quaternion(-a[o], -a[o + 1], a[o + 2], a[o + 3]); }

        public void Reset() { hasView = false; sx.Again(); sy.Again(); deadProof = 0; ResetLoop(); }
        public void RemeasureAim() { cx.Forget(); cy.Forget(); sx.Forget(); sy.Forget(); Cfg.Set("StickDead", "0"); }
        bool walkSure; public void RelearnWalk() { walkSure = false; ReleaseKeys(); walk = 0; walkKnown = false; walkTime = walkFail = 0; Cfg.Set("Walk", ""); }

        // Both stick clicks held for a second open the menu, a short vibration says so. A single click waits a moment, so that the first of the two does not reach the game.
        readonly float[] clickAt = { -1, -1 }, pulse = new float[2]; readonly bool[] eaten = new bool[2]; bool chord, mute; float chordAt = -1;
        public void Mute() { mute = true; ResetLoop(); }
        void Chord()
        {
            float now = Time.unscaledTime; bool both = L(19) > .5f && R(19) > .5f; if (!both) { chord = false; chordAt = -1; } else { if (chordAt < 0) chordAt = now; eaten[0] = eaten[1] = true; }
            if (both && !chord && now - chordAt >= .5f) { chord = true; Buzz(0, .5f); Buzz(1, .5f); menu.Toggle(); if (menu.open) { Release(); shiftSince = -1; startPulse = lsPulse = 0; } }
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
        void Physical(int dp) { ph[0] = R(20); ph[1] = R(21); ph[2] = L(20); ph[3] = L(21); ph[4] = L(16); ph[5] = R(16); ph[6] = L(15); ph[7] = R(15); ph[8] = L(19); ph[9] = R(19); ph[10] = startPulse > 0 ? 1 : 0; for (int i = 0; i < 4; i++) ph[Bind.PUp + i] = (dp & (1 << i)) != 0 ? 1 : 0; }
        // what the gamepad gets; pointer: trigger and grip of the right hand are mouse buttons at the moment
        int Assigned(bool pointer, out float lt, out float rt)
        {
            int b = 0; lt = rt = 0; for (int i = 0; i < Bind.PCount; i++)
            {
                float x = ph[i]; if (x <= 0 || (pointer && (i == Bind.PRT || i == Bind.PRG))) continue; string to = Bind.PadFor(i); if (to == "LT") lt = Mathf.Max(lt, x); else if (to == "RT") rt = Mathf.Max(rt, x); else if (x > (i == Bind.PLG || i == Bind.PRG ? .6f : .5f)) b |= Bind.Bit(to);
            }
            b |= comboBits; lt = Mathf.Max(lt, comboLT); rt = Mathf.Max(rt, comboRT); return b;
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
            for (int i = comboEat.Count - 1; i >= 0; i--) if (Mathf.Abs(v[comboEat[i]]) < .3f) comboEat.RemoveAt(i);
            if (!Cfg.B("Switcher", false)) { for (int i = 0; i < padWas.Length; i++) padWas[i] = false; foreach (int i in comboEat) v[i] = 0; return; }
            if (switches == null) { switches = new string[Bind.Switch.Length][]; for (int i = 0; i < switches.Length; i++) { string[] p = Bind.Switch[i].Split('|'); switches[i] = new[] { p[0], p[1], p[2], "Combo" + p[0], "Combo" + p[0] + "2" }; } }
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < switches.Length; i++)
            {
                string a = Cfg.S(switches[i][3], "none"), b = Cfg.S(switches[i][4], "none"); bool two = a != "none" && b != "none"; if (two != (pass == 0)) continue; if (a == "none") { a = b; b = "none"; } if (a == "none") { comboWas[i] = false; continue; }
                int n, m = -1; bool on = Held(a, out n) && (!two || Held(b, out m)); if (on && !comboWas[i] && !comboEat.Contains(n) && !(two && comboEat.Contains(m))) { Switch(switches[i]); comboEat.Add(n); if (two) comboEat.Add(m); } comboWas[i] = on;
            }
            PadCombos();
            foreach (int i in comboEat) v[i] = 0;
        }
        void Switch(string[] o)
        {
            Buzz(0, .5f); Buzz(1, .5f); if (o[1] == "") { rig.Recenter(); Native.guvr_log("switched by buttons: " + o[2]); return; } string[] vals = o[1].Split(','); string now = Cfg.S(o[0], vals[0]); if (now == "true") now = "1"; if (now == "false") now = "0";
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
            Native.guvr_walk(Cfg.B("WalkExact", true) && (wasd || arrows) && (rowOn[o] || rowOn[o + 1] || rowOn[o + 2] || rowOn[o + 3]) ? 1 : 0, lx, ly, arrows ? 1 : 0, Bend(lx, ly)); SendKeys(pointer);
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
            if (mouse != lastMouse) { lastMouse = mouse; if (Cfg.B("PadPrompts", true)) { hintAt = Time.unscaledTime + .06f; hintStep = 0; } }
            if (hintAt > 0 && Time.unscaledTime > hintAt) { rx = hintStep < 2 ? .4f : -.4f; if (++hintStep > 3) hintAt = 0; }
        }
        public bool Aiming, Walking;   // for the reticle

        public void Update(bool haveWorld, Vector3 camPos, Quaternion camRot, float headYaw, float dt)
        {
            Native.guvr_input(v); bool seen = R(0) > .5f; if (seen) { handSeen = Time.unscaledTime; aimPos = Pos(v, 25); aimRot = Rot(v, 28); } handValid = seen || Time.unscaledTime - handSeen < 1; /* a hand out of sight for a moment is still there */
            bool any = handValid || L(0) > 0.5f; if (!any) { steady = rayOn = false; Release(); Native.guvr_pad(unplugged ? 0 : 1, 0, 0, 0, 0, 0, 0, 0); /* the gamepad stays plugged in: games that look only once would never see it, others pause when it goes */ if (menu.open) { menu.Update(v, dt); return; } if (!hasView && haveWorld) { viewYaw = Rig.Yaw(camRot); hasView = true; } FollowGame(camRot); return; }

            NeedFocus(); padKnown = PadKnown(dt); rayOn = false; Chord(); if (!menu.open) Combos(); else { comboBits = 0; comboLT = comboRT = 0; } Aiming = L(15) > .3f; Walking = new Vector2(L(17), L(18)).magnitude > .3f; int plug = unplugged ? 0 : 1; if (menu.open) { cursorOn = false; Native.guvr_pad(plug, 0, 0, 0, 0, 0, 0, 0); menu.Update(v, dt); return; }
            AutoCursor(haveWorld, camRot, dt);
            string ptr = Cfg.S("Pointer", "auto").ToLower(); bool real = !haveWorld || Time.timeScale == 0f || ((Mouse.Visible || cursorGame) && !Mouse.Locked) || UiProbe.menu || rig.GameCursor; bool menuOpen = ptr == "always" || (ptr != "off" && MenuNow(real, haveWorld));
            string view = Cfg.S("View", "auto").ToLower(); bool fp = view == "first" || (view != "third" && firstPerson);
            headAim = Cfg.S("Aim", "hand").ToLower() == "head"; Body.Ride(L(17) * L(17) + L(18) * L(18) < .02f, dt); bool eyes = rig.InBody && !Body.Riding; if (menuOpen && ptr != "always" && Talk(real, haveWorld, fp || eyes, dt)) menuOpen = false; steady = !fp && !eyes && !menuOpen && forced != 2 && SteadyNow(haveWorld, camRot, dt);
            mode = forced == 1 ? Mode.Menu : forced == 2 ? Mode.Pad : menuOpen ? Mode.Menu : (fp || eyes || steady) && (handValid || headAim) ? Mode.Aim : Mode.Pad;
            if (mode != last && mode != Mode.Menu && !Mouse.Desk) Mouse.Restore(); /* back in the game: the mouse is locked again if the game wants that, else its own cursor would show while playing */
            if (mode != last) { if (last == Mode.Aim) { leftView = aimView; leftCamYaw = aimCamYaw; leftAt = camBefore; away = true; } if (mode == Mode.Aim && away) { away = false; backTill = Time.unscaledTime + 1.5f; } }
            if (mode != last) { Native.guvr_log("controls: " + mode + (forced > 0 ? " (forced)" : mode == Mode.Menu ? " (" + (ptr == "always" ? "always" : !haveWorld ? "no 3D camera" : Time.timeScale == 0 ? "paused" : UiProbe.menu ? UiProbe.flat + " + " + UiProbe.world.Count + " buttons" : rig.GameCursor ? "the game's own cursor" : "mouse free" + (Mouse.Visible ? " and visible" : "")) + ")" : steady ? " (third person)" : eyes ? " (eyes of the figure)" : "")); last = mode; Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); ReleaseKeys(); ResetLoop(); Mouse.Restore(); newMode = true; startPulse = 0; if (plugState == 1 || plugState == 2) Plug(0, false, "gamepad is back, next try later"); }

            // left menu button = Start. GUVR's own switches are the Hotkeys (button pairs in the menu).
            bool menuBtn = L(22) > 0.5f, shift = false; startPulse -= dt;
            if (menuBtn && shiftSince < 0) { shiftSince = Time.unscaledTime; startPulse = 0.12f; }
            if (!menuBtn) shiftSince = -1;
            feetNow = Feet(camPos); yawNow = Rig.Yaw(camRot); bool km = Cfg.B("KeyMap", false); if (!km) Unmap(); if (shift) { if (km) { Array.Clear(ph, 0, ph.Length); Shortcuts(dt); for (int i = 0; i < 4; i++) ph[Bind.PUp + i] = (dpad & (1 << i)) != 0 ? 1 : 0; Mapped(false, 0, 0, 0, 0, dt); Native.guvr_pad(KeepPad ? 1 : 0, 0, 0, 0, 0, 0, 0, 0); return; } if (mode == Mode.Aim) { ReleaseKeys(); Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); } Shortcuts(dt); Digits(mode == Mode.Aim && walk != 2 ? dpad : 0); Native.guvr_pad(plug, dpad, 0, 0, 0, 0, 0, 0); return; }
            for (int i = 0; i < 4; i++) was[i] = false;

            Stick.Judge = L(17) * L(17) + L(18) * L(18) < .04f;
            float lt, rt; int dp = DPadNow(); Physical(dp); int b = Assigned(false, out lt, out rt), all = b; if (mode == Mode.Aim && (HeadTurnsBody || rig.InBody) && !steady) HoldShot(ref lt, ref rt); b = BackOut(b, newMode); if (newMode) { stale = b; newMode = false; } stale &= b;
            float lx = L(17), ly = L(18), rx = R(17), ry = R(18), click = R(15); bool onPointer = false; string how = Cfg.S("Controls", "auto").ToLower(); bool keys = how == "keyboard" || (how == "auto" && (!padKnown || (firstPerson && OneDevice()) || unplugged)), byStick = !keys && mode == Mode.Aim && StickAims(), mixed = !keys && !byStick && how == "auto" && mode == Mode.Aim; if (keys != wasKeys) { wasKeys = keys; Native.guvr_log(keys ? (!padKnown ? "no gamepad support found" : unplugged ? "gamepad unplugged" : "keyboard chosen or game accepts only one device at a time") + ", using keyboard and mouse" : "using the gamepad"); ReleaseKeys(); }

            cursorOn = false;
            if (mode == Mode.Menu)
            {
                if (firstPerson && hasView && haveWorld) FollowTurns(camPos, camRot); else Follow(camRot, haveWorld); if (Mathf.Abs(lx) < .35f && Mathf.Abs(ly) < .35f) lx = ly = 0; /* stick drift would throw the game back into its gamepad menu */ else if (haveWorld && (firstPerson || rig.InBody) && Time.timeScale > 0) { Vector2 m = Turned(lx, ly, Mathf.DeltaAngle(Rig.Yaw(camRot), headYaw)); lx = m.x; ly = m.y; } /* some games show their cursor while walking */
                rayOn = handValid; bool hit = handValid && rig.PointMouse(aimPos, aimRot, click > .3f && cursorOn0, out cursor); cursorOn = hit; cursorOn0 = hit; bool picked = hit && !keys && !rig.cursorInWorld && PadMenu(click > .55f, how);
                if (picked) { onPointer = true; b &= ~(all & ~Assigned(true, out lt, out rt)); if (padClick) b |= A; Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); Focus2(); rx = ry = 0; }
                else if (hit && !keys && how == "auto" && Native.guvr_pad_known() == 1 && !mouseGame && Mathf.Abs(L(17)) < .35f && Mathf.Abs(L(18)) < .35f && ownCursor.Steer(cursor, dt, out lx, out ly, out atCursor)) { onPointer = true; b &= ~(all & ~Assigned(true, out lt, out rt)); if (click > .55f && atCursor) b |= A; Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); Focus2(); }
                else if (hit) { onPointer = true; if (click > .3f || (cursor - focusCursor).sqrMagnitude > .0001f) { focusCursor = cursor; Focus(); } Mouse.Free(); bool near = click > .3f || R(16) > .3f; rig.MoveCursor(cursor, near && !wasNear); wasNear = near; Native.guvr_mouse_button(0, Again(click > .55f) ? 1 : 0); Native.guvr_mouse_button(1, R(16) > .6f || keys && L(15) > .6f ? 1 : 0); /* games for mouse and keys: the left trigger is the right mouse button here too (looking at things, putting them back) */ b &= ~(all & ~Assigned(true, out lt, out rt)); if (real) { Wheel(ry); ry = 0; /* sideways it may still turn things the game shows, scrolling only needs up and down */ } }
                else { Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); }
            }
            else if (mode == Mode.Aim)
            {
                if (backTill > 0) ViewBack(haveWorld, camPos, camRot); aimView = viewYaw; aimCamYaw = Rig.Yaw(camRot);
                camBefore = camPos; if (!km || DirX) Turn(rx, dt); if (!km) { if (!byStick) Wheel(ry); rx = ry = 0; } bool idle = lx * lx + ly * ly < .06f; if (rig.InBody) { if (idle) Body.Face(rig.Main, headYaw, dt); }
                Vector2 m = Turned(lx, ly, Mathf.DeltaAngle(Rig.Yaw(camRot), headYaw)); lx = m.x; ly = m.y;   // always where the player looks
                bool push = byStick && Mathf.Abs(R(18)) > .8f; /* exercises like "look up" want the real stick, held */ if (aimHold || push) ResetLoop(); else AimLoop(camPos, camRot, dt, byStick, headYaw, lt, rt); if (push) { rx = 0; ry = R(18); } else if (byStick) { rx = stickX; ry = stickY; } else if (how == "auto" && !steady) CheckPlug();
            }
            else { if (haveWorld && !steady && !menuOpen && view == "auto") InPlace(camPos, camRot, rx, lx * lx + ly * ly < .03f, dt); if (!steady) { if (haveWorld) Slip(camRot, lx, ly, rx, headYaw, dt); Follow(camRot, haveWorld); } if (haveWorld) Figure(ref lx, ref ly, rx, Rig.Yaw(camRot), headYaw, dt); if ((keys || (haveWorld && how == "auto" && Deaf(Rig.Yaw(camRot), rx, dt))) && !km) { Native.guvr_mouse_move((int)(rx * Mathf.Abs(rx) * 1400 * dt), (int)(-ry * Mathf.Abs(ry) * 1000 * dt), 0); } }

            if (km) { if (!mapped) ReleaseKeys(); Mapped(onPointer, lx, ly, rx, ry, dt); padBusy = false; Native.guvr_pad(KeepPad ? 1 : 0, 0, 0, 0, 0, 0, 0, 0); return; }
            // The mouse cursor stays visible in the middle of the game and nothing looks like a menu: a game for mouse and keyboard (point and click, 2.5D). It would miss the stick of a gamepad, so walking goes as keys as well.
            bool byMouse = !keys && how == "auto" && mode == Mode.Menu && haveWorld && Time.timeScale > 0 && (Mouse.Visible || cursorGame) && !Mouse.Locked && UiProbe.flat + UiProbe.world.Count <= 1;
            if (mode != Mode.Menu) mouseGame = false; byMouseFor = byMouse ? byMouseFor + dt : 0; if (byMouse) { if (byMouseFor > 4) mouseGame = true; /* intros and loading screens often show it for a moment */ Move(lx, ly); if (!saidByMouse) { saidByMouse = true; Native.guvr_log("the game is played with a visible mouse cursor, walking also with keys"); } } else if (wasByMouse) ReleaseKeys(); wasByMouse = byMouse; if (mouseGame && !keys && mode == Mode.Menu) { Native.guvr_key(0x1B, b & Start); b &= ~Start; }
            Digits(keys || (mode == Mode.Aim && walk != 2) ? b & 15 : 0); if (keys) { b &= ~stale; if (mode == Mode.Aim) { FindWalk(lx, ly, Feet(camPos), Rig.Yaw(camRot), dt); if (walk == 2) walk = 0; } Keyboard(b, lt, rt, lx, ly); Native.guvr_pad(KeepPad ? 1 : 0, 0, 0, 0, 0, 0, 0, 0); } else
            {
                // Many games use another look sensitivity as soon as a gamepad stick moves. Hand aim needs the mouse, so walking and shooting go the same way.
                if (mixed)
                {
                    FindWalk(lx, ly, Feet(camPos), Rig.Yaw(camRot), dt); bool stick = walk == 2; float px = lx, py = ly; Move(lx, ly); Native.guvr_key(0x10, b & LS); bool ls = (b & LS) != 0; if (ls && !wasLs) lsPulse = .12f; wasLs = ls; lsPulse -= dt; bool asPad = Cfg.S("TriggerAs", "auto") == "pad"; int mb = asPad ? 0 : (rt > .5f ? 1 : 0) | (lt > .5f ? 2 : 0); Native.guvr_mouse_button(0, mb & 1); Native.guvr_mouse_button(1, mb & 2); KeepHints(mb, ref rx); if (lsPulse <= 0) b &= ~LS; if (!asPad) lt = rt = 0; lx = stick ? px : 0; ly = stick ? py : 0; }
                if (byStick && Cfg.S("TriggerAs", "auto") == "mouse") { Native.guvr_mouse_button(0, rt > .5f ? 1 : 0); Native.guvr_mouse_button(1, lt > .5f ? 1 : 0); lt = rt = 0; }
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
        float handSeen = -9, realSince = -1, stickAt; bool cursorOn0, byStick; static Vector3 Feet(Vector3 cam) { return Body.On && Body.Figure ? Body.At : cam; }
        // Games show the mouse for a blink when the player changes between mouse and keys. While walking only a real menu counts at once: a stopped game, or no 3D world.
        bool MenuNow(bool real, bool haveWorld)
        {
            float now = Time.unscaledTime; if (real) menuSeen = now; if (!real) realSince = -1; else if (realSince < 0) realSince = now; if (mode == Mode.Menu) return real || now - menuSeen < .35f;
            return real && now - realSince > (!haveWorld || Time.timeScale == 0 ? .05f : Walking ? .9f : .2f);
        }
        // Playing with keys: a game that has not asked for a gamepad yet may still do so, once, when its input library starts in a later scene.
        bool KeepPad { get { return oneDevice || (!padKnown && !unplugged && Cfg.S("Controls", "auto").ToLower() == "auto"); } }
        // Gamepads are read by some games only while their window has the focus, and all keys and the mouse need it. Using a controller is a clear wish to play.
        readonly bool[] pressed = new bool[48]; void NeedFocus() { bool go = false; for (int h = 0; h < 48; h += 24) for (int i = 15; i < 23; i++) { bool d = Mathf.Abs(v[h + i]) > .5f; if (d && !pressed[h + i]) go = true; pressed[h + i] = d; } if (go) Focus(); }
        void Focus2() { if ((cursor - focusCursor).sqrMagnitude > .0001f) { focusCursor = cursor; Focus(); } }

        // ---- right stick or mouse for aiming ----
        readonly Stick sx = new Stick("AimStickX"), sy = new Stick("AimStickY"); float stickX, stickY; string aimWhy = ""; bool saidStick;
        bool StickAims()
        {
            string s = Cfg.S("AimBy", "auto").ToLower(); if (s == "mouse") { aimWhy = ""; return false; } if (s == "stick") return true;
            if (Cfg.B("KeyMap", false)) { aimWhy = "Currently with the mouse: the keyboard mapping stands in for the gamepad."; return false; }
            if (Native.guvr_pad_known() != 1) { aimWhy = "Currently with the mouse: the game has not asked for a gamepad yet."; return false; } if (sx.dead || sx.slow || Cfg.B("StickDead", false)) { aimWhy = "Currently with the mouse: the right stick does not turn this game's camera, or too slowly."; return false; } aimWhy = "Currently with the right stick."; return true;
        }
        public string AimNote() { return aimWhy == "" ? null : aimWhy; }

        // ---- third person: hold the aim trigger and the hand aims. The view stays still; when the trigger is released the camera first comes back to where the player looks. ----
        bool SteadyNow(bool haveWorld, Quaternion camRot, float dt)
        {
            bool want = haveWorld && handValid && !headAim && Body.Figure && Cfg.B("HandAimThird", true) && L(15) > .5f && Mathf.Abs(Pitch(camRot)) < 70; if (want) { steadyEnd = 0; if (!steady) { if ((steadyWait += dt) < .12f) return false; viewYaw = Rig.Yaw(camRot) - slip; hasView = true; ResetLoop(); } return true; }
            steadyWait = 0; if (!steady) return false; steadyEnd += dt; return steadyEnd < .8f && Mathf.Abs(Mathf.DeltaAngle(Rig.Yaw(camRot), viewYaw)) > 2;
        }
        float steadyEnd, steadyWait;

        // ---- gamepad way through menus: the pointer selects the button, the trigger is A ----
        Component picked, tried; bool padClick, pickHeld; float pickAt, tryAt; int pickCount, tryCount; int menuPad = Cfg.S("MenuPad", "") == "1" ? 2 : Cfg.S("MenuPad", "") == "0" ? -2 : 0;
        float byMouseFor; readonly PadCursor ownCursor = new PadCursor(); bool atCursor;
        bool PadMenu(bool down, string how)
        {
            padClick = false; if (menuPad < 0 || Cfg.S("AimBy", "auto") == "mouse" || Native.guvr_pad_known() != 1 || mouseGame || cursorGame || UiProbe.sleeping) return false; float now = Time.unscaledTime;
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
        void Release() { Unmap(); if (cursorOn) { cursorOn = false; } Native.guvr_mouse_button(0, 0); Native.guvr_mouse_button(1, 0); ReleaseKeys(); }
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
        bool autoCursor; float lookYaw, looked; bool lookHave;
        void AutoCursor(bool haveWorld, Quaternion camRot, float dt)
        {
            if (Cfg.S("CursorGame", "") != "") return; float y = Rig.Yaw(camRot), d = lookHave ? Mathf.Abs(Mathf.DeltaAngle(lookYaw, y)) : 0; lookYaw = y; lookHave = true;
            if (!autoCursor)
            {
                if (mode == Mode.Aim && haveWorld && (StickAims() ? (sx.dead || sy.dead) && !sx.moved && !sy.moved || sx.Ignored && !sy.Alive || sy.Ignored && !sx.Alive : cx.wraps > 0 && cy.wraps > 0) && !Mouse.Locked && !Mouse.Visible) { autoCursor = cursorGame = true; looked = 0; Native.guvr_log("the camera does not follow the mouse and the game hides its cursor without locking it: the mouse points there, so the pointer is the mouse"); }
                return;
            }
            bool still = L(17) * L(17) + L(18) * L(18) < .02f && Mathf.Abs(R(17)) < .2f; looked = d > .8f && d < 25 && still && mode == Mode.Menu && cursorOn ? looked + dt : Mathf.Max(0, looked - dt * .5f);
            if (Mouse.Locked || Mouse.Visible || !haveWorld || looked > .4f) { autoCursor = cursorGame = false; cx.Forget(); cy.Forget(); sx.Again(); sy.Again(); Native.guvr_log("the pointer is no longer the mouse: " + (Mouse.Locked ? "the game locks it" : Mouse.Visible ? "the game shows its cursor" : !haveWorld ? "no 3D world" : "the camera follows the mouse")); }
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
            if (pulseEnd == 0) return b; bool on = now < pulseEnd; if (opener == RB) Native.guvr_key(0x09, on ? 1 : 0); else if (on) b |= opener; if (!on) pulseEnd = 0; return b;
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
        int walkTries; void FindWalk(float x, float y, Vector3 pos, float camYaw, float dt)
        {
            float dir = camYaw + Mathf.Atan2(x, y) * Mathf.Rad2Deg; if (x * x + y * y < .36f) { walkTime = 0; return; }
            if (walkTime == 0 || Mathf.Abs(Mathf.DeltaAngle(dir, walkDir)) > 50) { walkTime = 0.0001f; walkFrom = pos; walkDir = dir; return; }
            walkTime += dt; if (walkTime < .4f) return; Vector3 d = pos - walkFrom; d.y = 0; bool ok = d.magnitude > .25f && Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dir)) < 60; walkTime = 0;
            if (ok && walk == 2 && !padWalks) { padWalks = true; walk = 0; walkKnown = false; walkFail = 0; return; }   // keys may only have been blocked at that moment (a film, a lesson), and the mouse gets along better with them: one more try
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
            bend = Mathf.Clamp(bend - err * .02f, -2.5f, 2.5f); if (bendSaid < 40 && Cfg.B("Debug", false)) { bendSaid++; Native.guvr_log("walking " + off.ToString("0") + " beside a key, off by " + (-err).ToString("0") + ", now ^" + Mathf.Exp(bend).ToString("0.00")); } return Mathf.Exp(bend);
        }
        // where the player wants to go, in the world (head and stick): the eyes use it to tell a wobbling path from a curve
        public float wantDir = float.NaN; bool keyUp, keyDown, keyLeft, keyRight; void Move(float x, float y)
        {
            wantDir = x * x + y * y > .1f ? yawNow + Mathf.Atan2(x, y) * Mathf.Rad2Deg : float.NaN;
            if (walk == 2 && mode == Mode.Aim) return; bool a = walk == 1;
            // a key that is down stays down a little longer: at the border between two directions a trembling hand would switch back and forth
            keyUp = y > (keyUp ? .32f : .42f); keyDown = y < -(keyDown ? .32f : .42f); keyLeft = x < -(keyLeft ? .32f : .42f); keyRight = x > (keyRight ? .32f : .42f);
            Native.guvr_key(a ? 0x26 : 'W', keyUp ? 1 : 0); Native.guvr_key(a ? 0x28 : 'S', keyDown ? 1 : 0); Native.guvr_key(a ? 0x25 : 'A', keyLeft ? 1 : 0); Native.guvr_key(a ? 0x27 : 'D', keyRight ? 1 : 0);
            Native.guvr_walk(Cfg.B("WalkExact", true) && (keyUp || keyDown || keyLeft || keyRight) ? 1 : 0, x, y, a ? 1 : 0, Bend(x, y));
        }
        // Buttons the game does not ask the gamepad for at this moment go out as the usual keys.
        int asKeys; bool saidKeys; void Missing(int b)
        {
            int w = Native.guvr_pad_wants(), m = w == -1 ? 0 : b & ~w & (A | B | X | Y | LB | RB | RS | Start); int was = asKeys; asKeys = m; if ((m | was) == 0) return; if (m != 0 && !saidKeys) { saidKeys = true; Native.guvr_log("the game does not ask for this gamepad button, sending its key instead"); }
            int c = m ^ was; if ((c & A) != 0) Native.guvr_key(0x20, m & A); if ((c & B) != 0) Native.guvr_key(0x11, m & B); if ((c & X) != 0) Native.guvr_key('E', m & X); if ((c & Y) != 0) Native.guvr_key('R', m & Y); if ((c & LB) != 0) Native.guvr_key('Q', m & LB); if ((c & RB) != 0) Native.guvr_key(0x09, m & RB); if ((c & RS) != 0) Native.guvr_key('F', m & RS); if ((c & Start) != 0) Native.guvr_key(0x1B, m & Start);
        }
        // The same for the triggers: a game that never asks for them gets mouse clicks. Decided once per pull.
        readonly bool[] pulled = new bool[2], asClick = new bool[2], clicked = new bool[2]; bool saidClick; void Triggers(ref float lt, ref float rt)
        {
            int w = Native.guvr_pad_wants(); bool on = w != -1 && mode != Mode.Menu && Cfg.S("TriggerAs", "auto") == "auto";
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
        bool clickWas; float clickTwice; int clickCount; bool Again(bool d)
        {
            float now = Time.unscaledTime; if (d && !clickWas) { clickTwice = UiProbe.sleeping ? now + 1f : 0; clickCount = UiProbe.flat; } clickWas = d; if (clickTwice == 0) return d;
            if (!d && now > clickTwice - .7f && now < clickTwice && !UiProbe.sleeping) { if (UiProbe.flat == clickCount) { clickTwice = -(now + .12f); Native.guvr_log("the menu woke up for the mouse, clicking again"); } else clickTwice = 0; } if (clickTwice > 0 && now > clickTwice) clickTwice = 0;
            if (clickTwice < 0) { if (now < -clickTwice) return true; clickTwice = 0; } return d;
        }
        bool wasNear; /* trigger about to click: send the position again, the real mouse or another window may have moved it */ float nextFocus; Vector2 focusCursor; void Focus() { if (Time.unscaledTime < nextFocus) return; nextFocus = Time.unscaledTime + 3f; if (Native.guvr_focus() == 0 && !saidFocus) { saidFocus = true; Native.guvr_log(Cfg.B("KeepFront", false) ? "the game window cannot take the focus, another program keeps it: no mouse and keys until the game is in front" : "the game is not in front and may not be brought there (option): no mouse and keys until it is"); } } bool saidFocus;   // mouse events need the game window in front
        void Wheel(float y) { if (Mathf.Abs(y) < .6f) { wheelHeld = false; return; } if (wheelHeld && Time.unscaledTime < nextWheel) return; nextWheel = Time.unscaledTime + (wheelHeld ? .18f : .45f); wheelHeld = true; Native.guvr_mouse_move(0, 0, y > 0 ? 120 : -120); }

        int dpad;
        // Games for keyboard and mouse choose tools and weapons with the digits: clockwise from the top 1, 2, 3, 4.
        static void Digits(int d) { Native.guvr_key('1', d & DU); Native.guvr_key('2', d & DR); Native.guvr_key('3', d & DD); Native.guvr_key('4', d & DL); }
        void Shortcuts(float dt)
        {
            dpad = 0; float lx = L(17), ly = L(18), rx = R(17), ry = R(18);
            if (ly > .5f) dpad |= DU; if (ly < -.5f) dpad |= DD; if (lx < -.5f) dpad |= DL; if (lx > .5f) dpad |= DR; if (L(21) > .5f) dpad |= Back; if (dpad != 0) shiftUsed = true;
            if (Mathf.Abs(ry) > .2f) { rig.uiHeight += ry * dt * .5f; shiftUsed = true; } if (Mathf.Abs(rx) > .4f) { rig.uiScale *= 1 + rx * dt * .5f; shiftUsed = true; }
            if (L(16) > .6f) { rig.userScale *= 1 - dt * .3f; shiftUsed = true; } if (R(16) > .6f) { rig.userScale *= 1 + dt * .3f; shiftUsed = true; }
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
            if (firstPerson || !Body.Figure || Body.Riding || !Cfg.B("CalmTurns", true)) { slip = 0; return; } if (fresh) { slip = hasView ? Mathf.DeltaAngle(viewYaw, y) : 0; if (Mathf.Abs(slip) > 60) slip = 0; return; }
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
            if (Mathf.Abs(Mathf.DeltaAngle(was, viewYaw)) > 2) Native.guvr_log("back from the menu: the view as before (" + Mathf.DeltaAngle(was, viewYaw).ToString("F0") + " degrees)");
        }
        void FollowGame(Quaternion camRot) { slip = 0; viewYaw = Rig.Yaw(camRot); }
        void Turn(float x, float dt)
        {
            if (Cfg.S("Turn", "snap").ToLower() == "smooth") { if (Mathf.Abs(x) > .2f) rig.TurnView(x * Cfg.F("TurnSpeed", 120) * dt); return; }
            if (Mathf.Abs(x) < .4f) snapped = false; else if (!snapped && Mathf.Abs(x) > .7f) { snapped = true; rig.TurnView(Mathf.Sign(x) * Cfg.F("TurnAngle", 30)); }
        }

        // ---- the game camera is steered by real mouse movement until it looks where the hand points ----
        // Every game turns a different amount per mouse count. One short pulse there and back measures it (the view is decoupled, so nobody sees it); the value is kept per game.
        class Chan
        {
            public float gain, sent, cand; public int wraps; readonly string key; int k = 12, phase, t; float start, d1, pend, rem, bad, wait; bool hold;
            public Chan(string key) { this.key = key; gain = Cfg.F(key, 0); calmKey = key.Replace("Gain", "Calm"); calm = Mathf.Clamp(Cfg.F(calmKey, 1), .05f, 1); }
            // A game that smooths the mouse itself shows our movement late: the loop keeps sending, the camera runs past the hand, back again further, until it spins round.
            // Such an overshoot is told from a moving hand by who made the error: the camera running on past the target, not the target running away. Each few of them make the loop calmer, for good in this game.
            public float calm = 1; readonly string calmKey; int sign; float peak, camAcc, camAtPeak, overSince = -99; int overs;
            void Overshoot(float err, float obs)
            {
                int s = err > 2 ? 1 : err < -2 ? -1 : 0; if (s == 0) return; camAcc += obs;
                if (s == sign) { if (Mathf.Abs(err) > peak) { peak = Mathf.Abs(err); camAtPeak = camAcc; } return; }
                if (sign != 0 && peak > 12 && camAtPeak * sign < -.7f * peak)
                {
                    float now = Time.unscaledTime; if (now - overSince > 6) { overSince = now; overs = 0; }
                    if (++overs >= 3 && calm > .05f) { calm = Mathf.Max(.05f, calm * .5f); overs = 0; overSince = -99; Soft(); Cfg.Save(calmKey, calm.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)); Native.guvr_log(key + ": the camera follows the mouse late and overshoots, aiming calmer (" + calm.ToString("F2") + ")"); }
                }
                sign = s; peak = Mathf.Abs(err); camAcc = 0; camAtPeak = 0;
            }
            public void Forget() { gain = 0; cand = 0; k = 12; wraps = 0; Soft(); }
            public bool busy; float busyErr = -1;
            public void Soft() { sent = pend = rem = 0; phase = 0; bad = 0; hold = false; }
            // rates are tuned for 90 frames per second, n = how many of those this frame stands for
            public int Step(float angle, float err, float obs, float dt)
            {
                float n = Mathf.Clamp(dt * 90, .05f, 3);
                if (gain == 0) return Measure(angle, dt); Overshoot(err, obs);
                // a held gamepad button can switch the game to another look sensitivity: let go of the mouse when that makes it worse
                if (!busy) busyErr = -1; else { bad = 0; float e = Mathf.Abs(err); if (busyErr < 0 || e < busyErr) busyErr = e; if (e > busyErr + 12) { sent = pend = rem = 0; return 0; } }
                pend = Mathf.Clamp(pend * Mathf.Pow(1 - .15f * calm, n) + sent * gain - obs, -Mathf.Abs(err), Mathf.Abs(err));   // movement the game has not shown yet
                float lim = 15 * n * calm / Mathf.Abs(gain), m = Mathf.Clamp((err - pend) * (1 - Mathf.Pow(1 - Mathf.Clamp(Cfg.F("AimSpeed", .35f) * calm, .01f, .95f), n)) / gain, -lim, lim) + rem;
                float one = Mathf.Abs(gain); /* closer than half a mouse count is impossible */ if (Mathf.Abs(err) < (hold ? Mathf.Max(.3f, one * .9f) : Mathf.Max(.08f, one * .6f))) { m = 0; hold = true; } else hold = false;
                int r = Mathf.RoundToInt(m); rem = hold ? 0 : m - r; sent = r; if (Mathf.Abs(err) <= 20) bad = 0; else if (Mathf.Abs(obs) > .02f) bad += n; /* a camera that stands still was stopped by the game, the value is not wrong */ if (bad > 120) { Native.guvr_log(key + ": no longer fits, measuring again"); gain = 0; k = 12; Soft(); } return r;
            }
            int Measure(float angle, float dt)
            {
                if (phase == 0) { start = angle; t = 0; wait = 0; phase = 1; return k; } wait += dt; if (++t < 12 || wait < .2f) return 0; float d = Mathf.DeltaAngle(start, angle);
                if (phase == 1) { d1 = d; start = angle; t = 0; wait = 0; phase = 2; return -k; }
                phase = 0; float m = (d1 - d) / 2;
                if (Mathf.Abs(m) >= 2.5f && d1 * d < 0 && Mathf.Abs(d1 / d) > .5f && Mathf.Abs(d1 / d) < 2)
                {
                    // a camera that sways by itself (title scenes, cutscenes) can fake one answer: only two that agree count
                    float g = m / k; if (cand == 0 || g / cand < .7f || g / cand > 1.43f) { cand = g; return 0; }
                    gain = (g + cand) / 2; cand = 0; Soft(); wraps = 0; Cfg.Save(key, gain.ToString("F5", System.Globalization.CultureInfo.InvariantCulture)); Native.guvr_log(key + " measured: " + gain.ToString("F4") + " degrees per mouse count");
                }
                else if (Mathf.Abs(m) < 2.5f) { k = k * 5 / 2; if (k > 900) { k = 12; wraps++; } } return 0;
            }
        }
        readonly Chan cx = new Chan("AimGainX"), cy = new Chan("AimGainY"); float stuck; bool frozen; float frozenYaw, frozenPitch, handYaw, handPitch, restX, restY, probeAt; int probe;
        float deadProof; void ResetLoop() { havePrev = false; cx.Soft(); cy.Soft(); sx.Soft(); sy.Soft(); stickX = stickY = 0; stuck = 0; frozen = false; }
        static float Pitch(Quaternion q) { Vector3 d = q * Vector3.forward; return -Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg; }
        // Through the eyes of a figure the game's camera still flies behind it, and much of the game hangs on what that camera sees: it hides everything else. Steered by the hand all the time, half the world
        // would come and go. So it looks where the player looks, roughly and without moving for every glance, and follows the hand only while a trigger is held.
        float handTill, aimLog; bool chase, aimReady;
        // The figure looks where the player looks (TurnBody=head); the hand takes over only while a trigger is held. Shots wait a moment until the game's camera has come round to the hand.
        public bool HandTurns { get { return Time.unscaledTime <= handTill; } }
        public bool HeadTurnsBody { get { return firstPerson && !headAim && Cfg.S("TurnBody", "hand") == "head"; } }
        readonly float[] pullAt = new float[2]; readonly bool[] pullOn = new bool[2];
        void HoldShot(ref float lt, ref float rt)
        {
            for (int i = 0; i < 2; i++)
            {
                float v = i == 0 ? lt : rt; if (v <= .3f) { pullOn[i] = false; continue; } if (!pullOn[i]) { pullOn[i] = true; pullAt[i] = Time.unscaledTime; }
                if (!aimReady && Time.unscaledTime - pullAt[i] < .25f) v = Mathf.Min(v, .45f); if (i == 0) lt = v; else rt = v;
            }
        }
        // After a hitch our own mouse movement arrives some frames late and all at once. That is no cut of the game, the view must not jump with it.
        readonly float[] late = new float[240], lateTime = new float[240]; int lateAt; bool Late(float oy) { float sum = 0, now = Time.unscaledTime, back = Mathf.Min(.6f / cx.calm, 2.5f); /* a game that smooths the mouse shows it later still */ for (int i = 0; i < late.Length; i++) if (now - lateTime[i] < back) sum += late[i]; return sum * oy > 0 && Mathf.Abs(oy) < Mathf.Abs(sum) * 1.3f + 5; }
        void AimLoop(Vector3 camPos, Quaternion camRot, float dt, bool byStick, float headYaw, float lt, float rt)
        {
            if (lt > .4f || rt > .3f) handTill = Time.unscaledTime + .6f; bool lazy = (rig.InBody || HeadTurnsBody) && !steady && Time.unscaledTime > handTill && Cfg.B("CalmCamera", true); aimReady = false;
            if (cx.gain != 0 && cy.gain != 0) { float q = Mathf.Abs(cx.gain / cy.gain); if (q > 4 || q < .25f) { Native.guvr_log("mouse speeds sideways " + cx.gain.ToString("F4") + " and up/down " + cy.gain.ToString("F4") + " cannot both be right, measuring again"); cx.Forget(); cy.Forget(); Cfg.Save("AimGainX", "0"); Cfg.Save("AimGainY", "0"); } }
            float yaw = Rig.Yaw(camRot), pitch = Pitch(camRot); if (!hasView) { viewYaw = yaw; hasView = true; }
            float oy = havePrev ? Mathf.DeltaAngle(prevYaw, yaw) : 0, op = havePrev ? pitch - prevPitch : 0; prevYaw = yaw; prevPitch = pitch; havePrev = true;
            if (Mathf.Abs(pitch) > 80) oy = 0;   // yaw is meaningless when the camera looks straight up or down
            else if (byStick ? !sx.moved && sx.dead : cx.wraps > 0) { if (!rig.InBody || !Walking || Mathf.Abs(oy) > 25) viewYaw += oy; }   // game never reacted to the mouse so far
            else if (Mathf.Abs(oy) > 25 && (byStick ? sx.moved && !steady : Mathf.Abs(cx.sent * cx.gain) < 8 && cx.gain != 0 && !Late(oy))) { viewYaw += oy; oy = 0; }     // teleport, cutscene cut
            bool back = steady && L(15) <= .5f; Vector3 target = back ? camPos + Quaternion.Euler(0, viewYaw, 0) * Vector3.forward * 20 : headAim ? rig.HandTarget(rig.Head(), rig.HeadTurn()) : rig.HandTarget(aimPos, aimRot), d = target - camPos; float wy = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, wp = -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1, 1)) * Mathf.Rad2Deg;
            if (lazy) frozen = false; if (frozen) { Frozen(yaw, pitch, wy, wp); if (frozen) return; }
            float ey = Mathf.DeltaAngle(yaw, wy), ep = Mathf.Clamp(wp, -70, 70) - pitch; viewYaw = Mathf.Repeat(viewYaw, 360);
            if (!lazy) aimReady = Mathf.Abs(ey) < 2.5f && Mathf.Abs(ep) < 2.5f;
            if (lazy && !(rig.InBody && !Walking)) { ey = Mathf.DeltaAngle(yaw, headYaw); ep = Mathf.Clamp(Pitch(rig.EyeTurn()), -70, 70) - pitch; chase = true; }   // like "Rotation Yaw" of UEVR: the figure turns with the head, all the time
            else if (lazy) { ey = Mathf.DeltaAngle(yaw, headYaw); float hp = Pitch(rig.EyeTurn()), low = Mathf.Clamp(hp, -25, 35); ep = Mathf.Abs(pitch - low) > 25 ? low - pitch : 0; if (Mathf.Abs(ey) > 28 || ep != 0) chase = true; else if (Mathf.Abs(ey) < 5) chase = false; if (!chase && (byStick || cx.gain != 0)) { cx.Soft(); cy.Soft(); sx.Soft(); sy.Soft(); stickX = stickY = 0; stuck = 0; return; } }
            if (byStick)
            {
                sx.steep = false; sy.steep = Mathf.Abs(pitch) > 60; stickX = Mathf.Abs(pitch) > 80 ? 0 : sx.Step(ey, oy, dt); stickY = sy.Step(-ep, -op, dt);
                if (Cfg.B("Debug", false) && Time.unscaledTime > aimLog) { aimLog = Time.unscaledTime + 1; Native.guvr_log("aim by stick: lazy " + lazy + " yaw " + yaw.ToString("F1") + " pitch " + pitch.ToString("F1") + " off " + ey.ToString("F1") + "/" + ep.ToString("F1") + " stick " + stickX.ToString("F2") + "/" + stickY.ToString("F2")); } if (!saidStick) { saidStick = true; Native.guvr_log("the right stick aims"); } if ((sx.dead || sx.slow) && Cfg.S("AimBy", "auto") == "auto") { if (sx.slow) Cfg.Save("StickDead", "1"); /* a title picture does not turn either: for good only when the mouse does turn the camera */ deadProof = 0; Native.guvr_log("the right stick " + (sx.dead ? "does not turn the camera" : "turns the camera too slowly for a hand") + ", aiming with the mouse"); ResetLoop(); } return;
            }
            cx.busy = cy.busy = padBusy; int mx = Mathf.Abs(pitch) > 80 ? 0 : cx.Step(yaw, ey, oy, dt), my = cy.Step(pitch, ep, op, dt);
            if (Cfg.B("Debug", false) && Time.unscaledTime > aimLog) { aimLog = Time.unscaledTime + 1; Native.guvr_log("aim loop: lazy " + lazy + " frozen " + frozen + " yaw " + yaw.ToString("F1") + " pitch " + pitch.ToString("F1") + " off " + ey.ToString("F1") + "/" + ep.ToString("F1") + " mouse " + mx + "/" + my + " busy " + padBusy); }
            if (Native.guvr_mouse_move(mx, my, 0) == 0) { Focus(); mx = my = 0; }
            if (sx.dead && deadProof < .4f && cx.gain != 0 && Mathf.Abs(cx.sent) > 2 && Mathf.Abs(oy) > .2f && (deadProof += dt) >= .4f) Cfg.Save("StickDead", "1");
            if (!lazy && cx.gain != 0 && Mathf.Abs(ey) > 6 && Mathf.Abs(oy) + Mathf.Abs(op) < .02f && mx != 0) { stuck += dt; if (stuck > .3f) { stuck = 0; frozen = true; frozenYaw = yaw; frozenPitch = pitch; handYaw = wy; handPitch = wp; restX = restY = 0; probe = 0; probeAt = Time.unscaledTime + 1; cx.Soft(); cy.Soft(); if (Time.unscaledTime > frozenTold) { frozenTold = Time.unscaledTime + 20; Native.guvr_log("the game holds the camera, the hand moves the mouse directly"); } return; } } else stuck = 0;
            cx.sent = mx; cy.sent = my;
            lateAt = (lateAt + 1) % late.Length; late[lateAt] = mx * cx.gain; lateTime[lateAt] = Time.unscaledTime;
        }
        // The game holds its camera, often because something is looked at from all sides: now the mouse follows the movement of the hand and nothing else. Once a second a tiny push finds out whether the camera moves again.
        float frozenTold; void Frozen(float yaw, float pitch, float wy, float wp)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(frozenYaw, yaw)) > .7f || Mathf.Abs(pitch - frozenPitch) > .7f) { frozen = false; cx.Soft(); cy.Soft(); return; }
            float gy = cy.gain != 0 ? cy.gain : cx.gain; restX += Mathf.DeltaAngle(handYaw, wy) / cx.gain; restY += (wp - handPitch) / gy; handYaw = wy; handPitch = wp; int mx = Mathf.RoundToInt(restX), my = Mathf.RoundToInt(restY); restX -= mx; restY -= my;
            int k = Mathf.Clamp(Mathf.RoundToInt(1.5f / Mathf.Abs(cx.gain)), 1, 40) * (cx.gain < 0 ? -1 : 1); mx = Mathf.Clamp(mx, -80, 80); my = Mathf.Clamp(my, -80, 80); if (probe == 0 && Time.unscaledTime > probeAt) { probe = 1; mx += k; } else if (probe > 0 && ++probe > 5) { probe = 0; probeAt = Time.unscaledTime + 1; mx -= k; } if (mx != 0 || my != 0) Native.guvr_mouse_move(mx, my, 0);
        }
        public string Debug() { return mode + " gain " + cx.gain.ToString("F3") + "/" + cy.gain.ToString("F3") + " sent " + (byStick ? "stick " + stickX.ToString("F2") + "/" + stickY.ToString("F2") : cx.sent + "/" + cy.sent) + " cam " + prevYaw.ToString("F1") + "/" + prevPitch.ToString("F1") + " view " + viewYaw.ToString("F1"); }
    }
}
