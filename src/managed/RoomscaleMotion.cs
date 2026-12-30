using UnityEngine;

namespace GUVR
{
    // End of frame N supplies one request for the game's first matching Move in N+1.
    sealed class RoomscaleMotion
    {
        internal struct Support
        {
            public int id;
            public Vector3 position;
            public Quaternion rotation;

            public bool Same(Support other)
            {
                if (id != other.id) return false;
                if (id == 0) return true;
                Quaternion q = Quaternion.Inverse(rotation) * other.rotation;
                return position == other.position && q.x * q.x + q.y * q.y + q.z * q.z < 1e-10f;
            }
        }

        internal struct Sample
        {
            public int frame, camera, motor;
            public float scale, dt, levelTime;
            public Vector3 head, body;
            public Quaternion room;
            public Support parent, floor;

            public bool Follows(Sample before)
            {
                return frame == before.frame + 1 && dt > 0 && dt <= .1f && motor == before.motor && camera == before.camera &&
                    scale == before.scale && levelTime >= before.levelTime && levelTime < float.PositiveInfinity &&
                    parent.Same(before.parent) && floor.Same(before.floor) &&
                    (body - before.body).magnitude <= scale * Mathf.Min(.5f, .12f + dt * 12);
            }
        }

        Sample last;
        bool have, pending, moving;
        Vector3 request, start, game;
        public bool Active { get; private set; }

        public void Reset() { have = pending = moving = Active = false; }

        static bool Finite(Vector3 v) { return v.sqrMagnitude < float.PositiveInfinity; }

        public bool Begin(Sample now)
        {
            if (have && now.frame == last.frame) return false;
            if (!(now.scale > 0 && now.scale < float.PositiveInfinity && now.dt > 0 && now.dt <= .1f &&
                now.levelTime >= 0 && now.levelTime < float.PositiveInfinity) || !Finite(now.head) || !Finite(now.body))
            {
                Reset();
                return false;
            }

            Sample before = last;
            bool continuous = have && !pending && !moving && now.Follows(before);
            last = now;
            have = true;
            pending = moving = false;
            Vector3 delta = now.head - before.head;
            if (!continuous || delta.magnitude > Mathf.Min(.25f, .02f + now.dt * 5))
            {
                Active = false;
                return false;
            }

            delta.y = 0;
            if (delta.sqrMagnitude < 1e-10f) return false;
            request = now.room * delta * now.scale;
            request.y = 0;
            if (!Finite(request) || request.sqrMagnitude == 0 || request.magnitude > .25001f * now.scale) { Reset(); return false; }
            pending = true;
            return true;
        }

        // Only called for the same live object, after checking ownership again. The camera
        // and support can change between sampling and the game's Update or FixedUpdate.
        public bool Add(Sample live, ref Vector3 motion)
        {
            if (!pending || live.motor != last.motor || live.frame == last.frame) return false;
            if (!live.Follows(last) || !Finite(motion) || !Finite(motion + request))
            {
                Reset();
                return false;
            }
            pending = false;
            moving = true;
            start = live.body;
            game = motion;
            motion += request;
            return true;
        }

        public Vector3 Finish(Vector3 after, bool sides, out Vector3 moved)
        {
            moved = Vector3.zero;
            if (!moving) return Vector3.zero;
            moving = false;
            Vector3 taken = after - start;
            last.body = after;
            if (!Finite(taken) || Mathf.Abs(taken.y) > .6f * last.scale)
            {
                Reset();
                return Vector3.zero;
            }

            Active = true;
            taken.y = game.y = 0;
            // With horizontal game input a collision can redirect either contribution.
            // Credit only an unobstructed combined step. Never pay for a blocked step
            // with the game's motion, even when the two requests oppose one another.
            if (game.sqrMagnitude > 0)
            {
                if (taken.magnitude > game.magnitude + request.magnitude + .005f * last.scale) { Reset(); return Vector3.zero; }
                if (sides || taken.sqrMagnitude == 0) return Vector3.zero;
                taken -= game;
                if ((taken - request).magnitude > Mathf.Min(.001f * last.scale, .05f * request.magnitude))
                    return Vector3.zero;
                // Keep even small sideways errors in the game's movement.
                taken = request * Mathf.Clamp01(Vector3.Dot(taken, request) / request.sqrMagnitude);
            }
            // A stationary player can slide along a wall or step up. Ignore vertical
            // motion and reject teleports, pushback and excess displacement.
            float length = request.magnitude;
            if (taken.magnitude > length + .005f * last.scale) { Reset(); return Vector3.zero; }
            if (Vector3.Dot(taken, request) <= 0) return Vector3.zero;
            moved = taken.magnitude > length ? taken * (length / taken.magnitude) : taken;
            return Quaternion.Inverse(last.room) * moved / last.scale;
        }
    }
}
