using System;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace GUVR
{
    public partial class Rig
    {
        readonly RoomscaleMotion roomscale = new RoomscaleMotion();
#if IL2CPP || UNITY4
        void WalkRoom(int ms, int slot) { }
        void ResetRoom() { roomscale.Reset(); }
#else
        bool roomscaleFailed, roomPaused, roomUnfocused;

        void OnApplicationPause(bool paused) { roomPaused = paused; if (paused) ResetRoom(); }
        void OnApplicationFocus(bool focus) { roomUnfocused = !focus; if (!focus) ResetRoom(); }

        CharacterController queuedMotor;
        IntPtr moveMethod, moveCallback;

        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)]
        static extern int guvr_room_arm(int slot, IntPtr method, IntPtr callback);
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)]
        static extern void guvr_room_stop();

        void ResetRoom()
        {
            roomscale.Reset();
            if (ReferenceEquals(queuedMotor, null)) return;
            queuedMotor = null;
            guvr_room_stop();
        }

        void RoomFailure(string reason)
        {
            ResetRoom();
            roomscaleFailed = true;
            Log("Physical roomscale unavailable, keeping normal leaning: " + reason);
        }

        // A spectator camera can follow a network player. There is no general ownership API for these motors.
        Type[] networkTypes;
        int networkAssemblies;
        bool NetworkedCamera()
        {
            int count = AppDomain.CurrentDomain.GetAssemblies().Length;
            if (networkTypes == null || count != networkAssemblies) networkTypes = new Type[] {
                Ty.Find("UnityEngine.Networking.NetworkIdentity"), Ty.Find("Mirror.NetworkIdentity"),
                Ty.Find("Unity.Netcode.NetworkObject"), Ty.Find("FishNet.Object.NetworkObject"),
                Ty.Find("Photon.Pun.PhotonView"), Ty.Find("PhotonView"), Ty.Find("Fusion.NetworkObject")
            };
            networkAssemblies = count;
            // Spectator rigs may put ownership on a sibling or a child. Without
            // a local-authority API, even an inactive network layer is ambiguous.
            foreach (Type type in networkTypes)
                if (type != null) return true;
            return false;
        }

        // Person() may also recognize a nearby figure, a seated body or a third-person camera.
        // For movement require agreement with the live hierarchy and one unambiguous player.
        CharacterController LocalMotor()
        {
            if (main == null || main != Camera.main || !main.enabled || main.orthographic ||
                !main.gameObject.activeInHierarchy || !ctl.firstPerson || bodyOn || Tilted || Cabin.On) return null;
            CharacterController[] motors = main.GetComponentsInParent<CharacterController>();
            if (motors.Length != 1) return null;
            CharacterController motor = motors[0];
            if (motor == null || motor != who || !motor.enabled || !motor.gameObject.activeInHierarchy ||
                motor.transform != bodyRoot || main.transform == bodyRoot || !Near(motor.bounds, main.transform.position) ||
                !motor.detectCollisions || motor.isTrigger) return null;
            GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
            return players.Length == 1 && players[0] == motor.gameObject && !NetworkedCamera() ? motor : null;
        }

        static RoomscaleMotion.Support Support(Transform t)
        {
            if (t == null) return new RoomscaleMotion.Support();
            return new RoomscaleMotion.Support { id = t.GetInstanceID(), position = t.position, rotation = t.rotation };
        }

        // Track the floor as well as the parent. Lifts can carry an unparented player.
        static Transform Floor(CharacterController motor, float scale)
        {
            Bounds b = motor.bounds;
            float distance = b.extents.y + .15f * scale;
            Transform floor = null;
            foreach (RaycastHit hit in Physics.RaycastAll(b.center, Vector3.down, distance, -5))
            {
                Collider c = hit.collider;
                if (c == null || c.isTrigger || c.transform.IsChildOf(motor.transform) || hit.distance >= distance) continue;
                distance = hit.distance;
                floor = c.transform;
            }
            return floor;
        }

        bool CanWalk()
        {
            return !roomscaleFailed && !roomPaused && !roomUnfocused && I == this && ready && enabled &&
                !rendering && Cfg.B("Roomscale", false) &&
                !Cfg.B("StereoPortal", false) && haveCenter && centerAt <= 0 && !ctl.menu.open &&
                ctl.menu.frame != Time.frameCount && ctl.mode != Controls.Mode.Menu && !UiProbe.menu &&
                Time.timeScale > 0 && ctl.hasView && (lockHorizon || ctl.mode == Controls.Mode.Aim);
        }

        bool Snapshot(CharacterController motor, out RoomscaleMotion.Sample sample)
        {
            sample = new RoomscaleMotion.Sample();
            if (motor == null || !ReferenceEquals(motor, LocalMotor())) return false;
            Transform floor = Floor(motor, worldScale);
            if (floor == null) return false;
            Transform body = motor.transform;
            sample = new RoomscaleMotion.Sample {
                frame = Time.frameCount, camera = main.GetInstanceID(), motor = motor.GetInstanceID(),
                dt = Time.unscaledDeltaTime, scale = worldScale, levelTime = Time.timeSinceLevelLoad,
                body = body.position, parent = Support(body.parent), floor = Support(floor)
            };
            return true;
        }

        void WalkRoom(int ms, int slot)
        {
            if (roomscaleFailed || !Cfg.B("Roomscale", false)) { ResetRoom(); return; }
            try { QueueRoom(ms, slot); }
            catch (Exception e) { RoomFailure(e.Message); }
        }

        void QueueRoom(int ms, int slot)
        {
            // A missed game call expires here. Never carry it into a later frame.
            if (!ReferenceEquals(queuedMotor, null)) ResetRoom();
            RoomscaleMotion.Sample sample;
            if (ms < 0 || !CanWalk() || Native.guvr_room_tracking(slot) == 0 || !Snapshot(who, out sample))
            {
                ResetRoom();
                return;
            }
            if (moveMethod == IntPtr.Zero)
            {
                MethodInfo method = RoomscaleBinding.Find(typeof(CharacterController), typeof(CollisionFlags));
                if (IntPtr.Size != 8 || method == null) { RoomFailure("no supported Mono Move binding"); return; }
                moveMethod = method.MethodHandle.Value;
                moveCallback = typeof(Rig).GetMethod("RoomMove", BindingFlags.NonPublic | BindingFlags.Static).MethodHandle.Value;
            }
            sample.head = Head();
            sample.room = Quaternion.Euler(0, Yaw(Anchor(world[ms])) - centerYaw, 0);
            if (!roomscale.Begin(sample)) return;
            if (guvr_room_arm(slot, moveMethod, moveCallback) == 0) { RoomFailure("Mono Move adapter unavailable"); return; }
            queuedMotor = who;
        }

        // Called by Mono on the game thread. phase 0 offers a copy of the argument.
        // Set 1 only after all checks. Phase 2 reports the game's original return flags.
        static void RoomMove(CharacterController motor, ref Vector3 motion, ref int phase, int flags)
        {
            Rig rig = I;
            if (rig == null || !ReferenceEquals(rig.queuedMotor, motor)) return;
            try
            {
                if (!rig.CanWalk() || phase < 0) { rig.ResetRoom(); return; }
                if (phase == 0)
                {
                    RoomscaleMotion.Sample live;
                    if (!rig.Snapshot(motor, out live)) { rig.ResetRoom(); return; }
                    if (rig.roomscale.Add(live, ref motion)) phase = 1;
                    return;
                }
                rig.queuedMotor = null;
                if (motor == null || !ReferenceEquals(motor, rig.LocalMotor())) { rig.ResetRoom(); return; }
                Vector3 moved;
                Vector3 accepted = rig.roomscale.Finish(motor.transform.position, (flags & (int)CollisionFlags.Sides) != 0, out moved);
                // Collect will sample the new camera positions. Only compensate for
                // the physical part in the room origin and game camera filters.
                rig.center += accepted;
                rig.paceA += moved; rig.paceB += moved; rig.paceLast += moved;
                rig.shRaw += moved; rig.shPos += moved;
                rig.bobAt += moved; rig.swayAt += moved;
            }
            catch (Exception e) { rig.RoomFailure(e.Message); }
        }
#endif
    }
}
