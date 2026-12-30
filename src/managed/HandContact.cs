using UnityEngine;

namespace GUVR
{
    public partial class Rig
    {
        static readonly Vector3[] ContactDirections =
        {
            Vector3.right, -Vector3.right, Vector3.up, -Vector3.up, Vector3.forward, -Vector3.forward
        };
        readonly ContactEdge[] handContact = { new ContactEdge(), new ContactEdge() };
        float nextContactSample;

        void ResetHandContact()
        {
            foreach (ContactEdge contact in handContact) contact.Reset();
            nextContactSample = 0;
        }

        void UpdateHandContact(int shot)
        {
            if (shot < 0 || !Cfg.B("HandContactHaptics", false) || ctl.desk || ctl.menu.open ||
                ctl.mode == Controls.Mode.Menu || UiProbe.menu || GameCursor || Time.timeScale <= 0)
            {
                ResetHandContact();
                return;
            }

            float now = Time.unscaledTime;
            bool sample = now >= nextContactSample;
            if (sample) nextContactSample = now + 1f / 30f;
            for (int hand = 0; hand < handContact.Length; hand++)
            {
                Vector3 grip;
                if (!ctl.TrackedGrip(hand, out grip)) handContact[hand].Reset();
                else if (sample && handContact[hand].Sample(NearContact(ToWorld(grip), world[shot].cam), now))
                    Native.guvr_pulse(hand, .18f); // The input and pulse APIs both use logical hands.
            }
        }

        bool NearContact(Vector3 grip, Camera cam)
        {
            float reach = .055f * worldScale;
            int mask = cam.cullingMask & ~(UiLayerMask | (1 << 2));
            foreach (Vector3 direction in ContactDirections)
                foreach (RaycastHit hit in Physics.RaycastAll(grip, direction, reach, mask))
                    if (ContactSurface(hit, cam.transform)) return true;
            return false;
        }

        bool ContactSurface(RaycastHit hit, Transform cameraTransform)
        {
            Collider c = hit.collider;
            if (c == null || c.isTrigger || c is CharacterController) return false;

            Transform t = c.transform;
            if (t.IsChildOf(cameraTransform) || (bodyRoot != null && t.IsChildOf(bodyRoot)) ||
                (Body.Root != null && t.IsChildOf(Body.Root))) return false;
            foreach (Transform held in extra)
                if (held != null && t.IsChildOf(held)) return false;
            foreach (Transform held in places)
                if (held != null && t.IsChildOf(held)) return false;
            for (Transform p = t; p != null; p = p.parent)
                if (p.GetComponent<Canvas>() != null) return false;

            // Require geometry on the same object. An unrelated renderer nearby is not evidence.
            if (c is TerrainCollider)
            {
                Terrain terrain = c.GetComponent<Terrain>();
                return terrain != null && terrain.enabled && terrain.terrainData != null;
            }

            MeshRenderer mesh = c.GetComponent<MeshRenderer>();
            if (mesh == null || !mesh.enabled || !mesh.isVisible || !Plain.Holds(mesh.bounds, hit.point)) return false;
            MeshFilter filter = c.GetComponent<MeshFilter>();
            return filter != null && filter.sharedMesh != null;
        }
    }
}
