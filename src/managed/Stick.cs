// Steers the game's camera with the right stick of the gamepad until it looks where the hand or the head points.
// How fast a game turns at which deflection is different everywhere (dead zone, curve, sensitivity), so it is learned while playing and kept per game.
using System;
using System.Globalization;
using UnityEngine;

namespace GUVR
{
    class Stick
    {
        const int N = 20; readonly float[] speed = new float[N + 1]; readonly string key; float flip = 1, oldErr, goal, wrong, right, last, before, rate, saveAt, idle, still; public float sent; public bool dead, slow; float full, aliveAt = -9, flipAt = -99, flipFirst = 1; int flips; bool flipLocked; bool resting, changed; public static bool Judge = true; /* false while the player walks: many cameras swing behind the figure by themselves then */ public bool moved; int stops; public bool steep;   // the camera looks almost straight up or down: only there an end means "wrong way"
        public Stick(string key)
        {
            this.key = key; Fresh(); string[] s = Cfg.List(key); if (s.Length != N + 2) return; float v; for (int i = 0; i <= N + 1; i++) { if (!float.TryParse(s[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { Fresh(); return; } if (i == 0) flip = v < 0 ? -1 : 1; else speed[i - 1] = v; } moved = true;
        }
        void Fresh() { flip = 1; for (int i = 0; i <= N; i++) speed[i] = Mathf.Max(0, (i / (float)N - .2f) / .8f) * 170; }
        public void Forget() { Fresh(); dead = moved = slow = false; still = full = 0; Soft(); Cfg.Set(key, ""); }
        public void Again() { if (dead && !moved) { dead = false; still = 0; } }
        public void Soft() { sent = last = before = rate = goal = 0; oldErr = float.NaN; resting = false; }
        // err: degrees still missing, seen: degrees the camera turned since the last frame. Returns the deflection, -1..1
        public float Step(float err, float seen, float dt)
        {
            dt = Mathf.Clamp(dt, .002f, .1f); float v = seen / dt; rate = Mathf.Lerp(rate, v, .5f); Learn(v, dt); float g = float.IsNaN(oldErr) ? 0 : Mathf.Clamp(Mathf.DeltaAngle(oldErr, err) / dt + v, -400, 400); oldErr = err; goal = Mathf.Lerp(goal, g, 1 - Mathf.Exp(-dt * 12)); /* how fast the hand itself turns: the camera goes along instead of running after it */ if (Mathf.Abs(err) < (resting ? .9f : .35f) && Mathf.Abs(goal) < 4) { resting = true; return Put(0); } resting = false;
            float left = err - rate * .02f, turn = left * 9 + goal * .8f, want = Mathf.Clamp(Mathf.Abs(turn), 2, 2000), o = 1; if (left * err < 0 && Mathf.Abs(goal) < 4) return Put(0); for (int i = 0; i < N; i++) if (speed[i + 1] >= want) { float a = speed[i], b = speed[i + 1]; o = (i + (b > a ? Mathf.Clamp01((want - a) / (b - a)) : 1)) / N; break; } return Put(o * Mathf.Sign(turn) * flip);
        }
        float Put(float o) { float now = Time.unscaledTime; if (Mathf.Abs(o) > .3f) { if (sendSince < 0) sendSince = now; sentAt = now; } else if (now - sentAt > .5f) sendSince = -1; before = last; last = sent; sent = o; return o; }
        // the stick is pushed for three seconds and the camera does not answer at all: a menu over a 3D picture, a loading picture, a film
        float sendSince = -1, sentAt = -9; public bool Ignored { get { float now = Time.unscaledTime; return sendSince >= 0 && now - sendSince > 3 && now - aliveAt > 3; } } public bool Alive { get { return Time.unscaledTime - aliveAt < 3; } }
        // what the camera does now is the answer to the deflection of the frame before
        void Learn(float v, float dt)
        {
            float o = sent; if (Mathf.Abs(o) < .03f || Mathf.Abs(o - last) > .08f || Mathf.Abs(o - before) > .12f) { return; } float a = Mathf.Abs(o), s = v * Mathf.Sign(o) * flip; int i = Mathf.Clamp(Mathf.RoundToInt(a * N), 1, N);
            if (a > .6f) { if (Mathf.Abs(v) < .5f) { still += dt; if (still > 2.5f && !moved) dead = true; /* full deflection and the camera sits at its end (looking straight down or up): an inverted direction never shows a wrong movement there */ if (still > 1f && moved && stops < 2 && steep && right < .5f) { /* elsewhere the game limits the view (a desk, a seat): the direction was right */ stops++; still = 0; flip = -flip; Native.guvr_log(key + ": the camera stands at its end, trying the other direction"); } } else { still = 0; if (s < -3) { if (!Judge || flipLocked) return; wrong += dt; /* a camera that bumps into a wall also moves the wrong way for a moment */ if (wrong > (right > 1 ? 2f : .3f)) { float now = Time.unscaledTime; if (now - flipAt > 6) { flipFirst = flip; flips = 0; } flipAt = now; if (++flips >= 3) { flip = flipFirst; flipLocked = true; wrong = right = 0; Native.guvr_log(key + ": the camera turns by itself, the direction stays as it was"); return; } flip = -flip; wrong = right = 0; changed = true; Native.guvr_log(key + ": this direction is inverted in the game"); } return; } wrong = Mathf.Max(0, wrong - dt); if (s > 5) { moved = true; right += dt; stops = 0; } if (a > .97f && (full += dt) > .9f && speed[N] < 65) slow = true; } } if (s > 5) aliveAt = Time.unscaledTime; if (s < 0 || Mathf.Abs(v) > 900) return;
            /* standing still only counts while the camera answers the stick at all: a loading picture, a film or a lesson hold it, and the curve would sink to nothing. At full deflection it is an end */ if (Mathf.Abs(v) < .5f && (a > .6f || Time.unscaledTime - aliveAt > 1.5f)) return;
            float k = 1 - Mathf.Exp(-dt * 8), old = speed[i]; speed[i] = Mathf.Lerp(old, s, k); if (Mathf.Abs(speed[i] - old) > .02f) changed = true; for (int n = i + 1; n <= N; n++) if (speed[n] < speed[i]) speed[n] = speed[i]; for (int n = i - 1; n >= 0; n--) if (speed[n] > speed[i]) speed[n] = speed[i];
            if (changed && moved && speed[N] > 20 && Time.unscaledTime > saveAt) { saveAt = Time.unscaledTime + 20; changed = false; string t = flip < 0 ? "-1" : "1"; foreach (float x in speed) t += "," + x.ToString("0.#", CultureInfo.InvariantCulture); Cfg.Set(key, t); }
        }
    }
}
