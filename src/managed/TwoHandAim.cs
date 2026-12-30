using UnityEngine;

namespace GUVR
{
    sealed class TwoHandAim
    {
        const float GripEnter = .65f, GripExit = .45f;
        const float NearEnter = .18f, FarEnter = .75f, NearExit = .14f, FarExit = .85f;
        const float HoldTime = .08f, BlendIn = .12f, BlendOut = .10f, SmoothTime = .055f;
        bool engaged;
        float held;
        Vector3 pivot;
        Quaternion rotation;

        public float Weight { get; private set; }
        public bool GripReserved { get; private set; }
        void ClearPose() { engaged = false; held = Weight = 0; }
        public void Reset() { GripReserved = false; ClearPose(); }

        public Vector3 Position(Vector3 raw) { return Weight > 0 ? Vector3.Lerp(raw, pivot, Weight) : raw; }
        public Quaternion Rotation(Quaternion raw) { return Weight > 0 ? Quaternion.Slerp(raw, rotation, Weight) : raw; }

        public void Update(bool fresh, float grip, Vector3 dominant, Vector3 support, Quaternion raw, float dt)
        {
            // A held support grip must not become a game button if the dominant pose drops out.
            if (grip <= .1f) GripReserved = false;
            if (!fresh || !(dt >= 0 && dt <= .2f)) { ClearPose(); return; }

            Vector3 line = support - dominant;
            float distance = line.sqrMagnitude;
            float rotationLength = raw.x * raw.x + raw.y * raw.y + raw.z * raw.z + raw.w * raw.w;
            if (float.IsNaN(distance) || float.IsInfinity(distance) || !(rotationLength > .99f && rotationLength < 1.01f)) { ClearPose(); return; }
            float near = engaged ? NearExit : NearEnter, far = engaged ? FarExit : FarEnter;
            bool plausible = distance >= near * near && distance <= far * far;
            // Key bindings and LB trigger below GripEnter, before the deliberate hold completes.
            if (plausible && grip > .1f) GripReserved = true;
            held = plausible && grip >= (engaged ? GripExit : GripEnter) ? Mathf.Min(HoldTime, held + dt) : 0;
            engaged = held >= HoldTime;
            pivot = dominant;
            if (!engaged)
            {
                Weight = Mathf.Max(0, Weight - dt / BlendOut);
                return;
            }

            Vector3 forward = line.normalized;
            Vector3 up = raw * Vector3.up;
            if (Vector3.Cross(up, forward).sqrMagnitude < .01f)
                up = Vector3.Cross(forward, raw * Vector3.right);
            Quaternion target = Quaternion.LookRotation(forward, up);
            rotation = Weight == 0 ? target : Quaternion.Slerp(rotation, target, 1 - Mathf.Exp(-dt / SmoothTime));
            Weight = Mathf.Min(1, Weight + dt / BlendIn);
        }
    }
}
