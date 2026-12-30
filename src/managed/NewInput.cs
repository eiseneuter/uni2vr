// Unity's new Input System only knows gamepads that Windows reports. Ours exists in the hooks alone, so it is announced here and its state is sent as events.
// Without that such a game sees nothing but keyboard and mouse. Nothing is done when the game has no gamepad controls or when Unity reads XInput by itself.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace GUVR
{
    static class NewInput
    {
        delegate void Queue(IntPtr e); delegate double Now(); delegate int NewId();
        static Queue queue; static Now now; static NewId newId; static Type sys; static int id, tries; static bool off, looked; static float next = 4; static IntPtr mem; static readonly byte[] state = new byte[12], sent = new byte[12]; static float sentAt;
        const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // The game was seen asking for a gamepad, but its stick moves nothing: it reads another device, a virtual one of a streaming program for example. Then ours is announced after all. False: there is no such input system, or ours is already there.
        static bool forced; public static bool Force() { if (forced || id != 0 || Cfg.S("NewPad", "") == "0" || Rig.FindType("UnityEngine.InputSystem.InputSystem") == null) return false; forced = true; off = false; next = 0; Native.guvr_log("new input system: the gamepad moves nothing, ours is announced as well"); return true; }
        public static void Frame()
        {
            if (id == 0) Silent(); if (off) return; try { if (id != 0) Send(); else if (Time.unscaledTime > next) { next = Time.unscaledTime + 1; Look(); } } catch (Exception e) { off = true; Native.guvr_log("new input system: " + (e.InnerException ?? e).Message); }
        }
        static void Look()
        {
            if (sys == null && (sys = Rig.FindType("UnityEngine.InputSystem.InputSystem")) == null) { if (++tries > 10) off = true; return; }
            if (Native.guvr_pad_known() == 1 && !looked && !forced) { off = true; return; }   // the game has its own way to the gamepad
            string known = Cfg.S("NewPad", ""); if (known == "0") { off = true; return; }
            if (known != "1")
            {
                // are there any gamepad controls in this game? Its files say so
                if (!looked) { looked = true; Native.guvr_find("<Gamepad>/"); return; } int f = Native.guvr_found(); if (f == 0) return; Cfg.Save("NewPad", f == 1 ? "1" : "0"); if (f != 1) { off = true; Native.guvr_log("new input system without gamepad controls"); return; }
            }
            looked = true; if (!Connect()) { off = true; return; } Announce();
        }
        static bool Connect()
        {
#if IL2CPP
            if (IntPtr.Size == 4) return false; // No direct x86 icalls.
            const string n = "UnityEngineInternal.Input.NativeInputSystem::"; IntPtr q = Il.il2cpp_resolve_icall(n + "QueueInputEvent"), t = Il.il2cpp_resolve_icall(n + "get_currentTime"), a = Il.il2cpp_resolve_icall(n + "AllocateDeviceId"); if (q == IntPtr.Zero || t == IntPtr.Zero || a == IntPtr.Zero) { Native.guvr_log("new input system: entry points not found"); return false; }
            queue = (Queue)Marshal.GetDelegateForFunctionPointer(q, typeof(Queue)); now = (Now)Marshal.GetDelegateForFunctionPointer(t, typeof(Now)); newId = (NewId)Marshal.GetDelegateForFunctionPointer(a, typeof(NewId));
#else
            Type t = Rig.FindType("UnityEngineInternal.Input.NativeInputSystem"); MethodInfo q = t == null ? null : t.GetMethod("QueueInputEvent", All, null, new[] { typeof(IntPtr) }, null), a = t == null ? null : t.GetMethod("AllocateDeviceId", All); PropertyInfo c = t == null ? null : t.GetProperty("currentTime", All); if (q == null || a == null || c == null) { Native.guvr_log("new input system: entry points not found"); return false; }
            queue = (Queue)Delegate.CreateDelegate(typeof(Queue), q); now = (Now)Delegate.CreateDelegate(typeof(Now), c.GetGetMethod(true)); newId = (NewId)Delegate.CreateDelegate(typeof(NewId), a);
#endif
            return true;
        }
        static void Announce()
        {
            // the same way Unity announces a real one
            FieldInfo mf = sys.GetField("s_Manager", All); object man = mf == null ? null : mf.GetValue(null); MethodInfo found = man == null ? null : Ty.Of(man).GetMethod("OnNativeDeviceDiscovered", All); int n = newId();
            if (found != null) { found.Invoke(man, new object[] { n, "{\"interface\":\"XInput\",\"type\":\"\",\"product\":\"Controller (XBOX 360 For Windows)\",\"serial\":\"\",\"version\":\"\",\"manufacturer\":\"\",\"capabilities\":\"{\\\"userIndex\\\":0,\\\"type\\\":1,\\\"subType\\\":1,\\\"flags\\\":0}\"}" }); id = n; }
            else { MethodInfo add = sys.GetMethod("AddDevice", All, null, new[] { typeof(string), typeof(string), typeof(string) }, null); object d = add == null ? null : add.Invoke(null, new object[] { "XInputControllerWindows", null, null }); if (d == null) { off = true; Native.guvr_log("new input system: no way to add a gamepad"); return; } id = (int)Ty.Of(d).GetProperty("deviceId").GetValue(d, null); }
            mem = Marshal.AllocHGlobal(64); Native.guvr_pad_claim(); Native.guvr_log("new input system: gamepad announced, device " + id + (found != null ? "" : " (added)"));
        }
        static void Send()
        {
            Native.guvr_pad_state(state); bool same = Time.unscaledTime - sentAt < .5f; for (int i = 0; same && i < 12; i++) same = state[i] == sent[i]; if (same) return; Array.Copy(state, sent, 12); sentAt = Time.unscaledTime;
            // InputEvent (type, size, device, time, number) + format + state, as Unity lays them out
            for (int i = 0; i < 40; i += 4) Marshal.WriteInt32(mem, i, 0); Marshal.WriteInt32(mem, 0, Code("STAT")); Marshal.WriteInt16(mem, 4, 36); Marshal.WriteInt16(mem, 6, (short)id); Marshal.WriteInt64(mem, 8, BitConverter.DoubleToInt64Bits(now())); Marshal.WriteInt32(mem, 20, Code("XINP")); Marshal.Copy(state, 0, new IntPtr(mem.ToInt64() + 24), 12); queue(mem);
        }
        // Which input the game itself thinks is in use (PlayerInput of the new input system): its button hints and often its controls follow that.
        static Type player; static bool noPlayer; static UnityEngine.Object who; static float nextWho; public static string Scheme = "";
        // Some games take the sticks of a gamepad, but know next to none of its buttons: everything else is read from the keyboard (Sunkenland). There "auto" means keyboard and mouse.
        public static bool PadPoor; static int padButtons = -1;
        static void Buttons()
        {
            try
            {
                object a = Part(Ty.Of(who), who, "m_Actions"); System.Collections.IEnumerable maps = a == null ? null : Part(Ty.Of(a), a, "m_ActionMaps") as System.Collections.IEnumerable; if (maps == null) return; List<string> l = new List<string>(); int n = 0;
                foreach (object m in maps)
                {
                    if (m == null || (Part(Ty.Of(m), m, "m_Name") as string ?? "").ToUpper().Contains("UI")) continue; System.Collections.IEnumerable b = Part(Ty.Of(m), m, "m_Bindings") as System.Collections.IEnumerable; if (b == null) return;
                    foreach (object x in b) { n++; string p = Part(Ty.Of(x), x, "m_Path") as string; if (p != null && p.StartsWith("<Gamepad>/") && p.IndexOf("Stick") < 0 && !l.Contains(p)) l.Add(p); }
                }
                if (n > 0) { padButtons = l.Count; Native.guvr_log("the game's controls: " + n + " entries, " + l.Count + " buttons of a gamepad"); }
            }
            catch (Exception e) { Native.guvr_log("the game's controls are not readable: " + (e.InnerException ?? e).Message); }
        }
        public static void Watch()
        {
            if (noPlayer || Time.unscaledTime < nextWho) return; nextWho = Time.unscaledTime + (who == null ? 3 : .5f);
            try
            {
                if (player == null && (player = Rig.FindType("UnityEngine.InputSystem.PlayerInput")) == null) { noPlayer = Time.unscaledTime > 30; return; }
                if (who == null) { UnityEngine.Object[] l = UnityEngine.Object.FindObjectsOfType(player); if (l.Length == 0) return; who = l[0]; Buttons(); } if (padButtons >= 0 && padButtons < 4 && !PadPoor && Native.guvr_keys_asked() > 15 && Fixes.On(Fix.KeyGame)) { PadPoor = true; Fixes.May(Fix.KeyGame, padButtons + " gamepad buttons in the game, it reads " + Native.guvr_keys_asked() + " keys"); }
                string s = player.GetProperty("currentControlScheme").GetValue(who, null) as string ?? "-"; if (s != Scheme) { Scheme = s; Native.guvr_log("the game's controls now: " + s); }
            }
            catch (Exception e) { noPlayer = true; Native.guvr_log("controls of the game: " + (e.InnerException ?? e).Message); }
        }
        // Debug: what the new input system has: its devices, and what the stick of the gamepad says there
        static object Part(Type t, object o, string n)
        {
            for (; t != null; t = t.BaseType) { FieldInfo f = t.GetField(n, All); if (f == null) f = t.GetField("<" + n + ">k__BackingField", All); if (f != null) return f.GetValue(o); PropertyInfo p = t.GetProperty(n, All); if (p != null) return p.GetValue(o, null); } return null;
        }
        // The game has a gamepad in its new input system, and Unity reads ours for it all the time, yet nothing ever arrives there (Schedule I): it stayed with keyboard and mouse and nobody could walk.
        // So when something is pressed and that device keeps silent for half a second, the state goes to it directly.
        static float silentFor, padSeen = -1, silentLook; static object silentPad; static bool heard, silentOff; public static bool Woken; /* what was learned about the sticks before was learned from a deaf gamepad */ static int heardTimes;
        static void Silent()
        {
            if (heard || silentOff || !Fixes.On(Fix.SilentPad)) return; Native.guvr_pad_state(state); bool used = false; for (int i = 0; i < 12; i++) if (state[i] != 0) used = true; if (!used) { silentFor = 0; return; }
            silentFor += Mathf.Min(Time.unscaledDeltaTime, .1f); if (Time.unscaledTime < silentLook) return; silentLook = Time.unscaledTime + .1f; try
            {
                if (sys == null && (sys = Rig.FindType("UnityEngine.InputSystem.InputSystem")) == null) { silentOff = Time.unscaledTime > 60; return; } Type gp = Rig.FindType("UnityEngine.InputSystem.Gamepad"); object g = gp == null ? null : Part(gp, null, "current"); if (g == null) { silentFor = 0; return; }
                object at = Part(Ty.Of(g), g, "m_LastUpdateTimeInternal"); if (at == null || Ty.Of(g).Name.IndexOf("XInput") < 0) { silentOff = true; return; } float t = Convert.ToSingle(at); if (silentPad != null && t != padSeen) { padSeen = t; silentFor = 0; if (++heardTimes > 2) heard = true; return; } silentPad = g; padSeen = t; if (silentFor < .5f) return;
                silentOff = true; Woken = true; if (!Fixes.May(Fix.SilentPad, Ty.Of(g).Name) || !Connect()) return; id = Convert.ToInt32(Part(Ty.Of(g), g, "m_DeviceId")); mem = Marshal.AllocHGlobal(64); off = false; Native.guvr_log("new input system: gamepad " + id + " of the game stays silent, it gets our state directly");
            }
            catch (Exception e) { silentOff = true; Native.guvr_log("silent gamepad: " + (e.InnerException ?? e).Message); }
        }
        static float nextList; static string listed = "";
        public static void List()
        {
            if (Cfg.S("Debug", "0") == "0" || Time.unscaledTime < nextList) return; nextList = Time.unscaledTime + 1; try
            {
                if (sys == null && (sys = Rig.FindType("UnityEngine.InputSystem.InputSystem")) == null) return; Type gp = Rig.FindType("UnityEngine.InputSystem.Gamepad"); string s = "";
                object man = Part(sys, null, "s_Manager"); System.Collections.IEnumerable e2 = Part(man == null ? null : Ty.Of(man), man, "m_Devices") as System.Collections.IEnumerable; if (e2 != null) foreach (object d in e2) { if (d != null) s += " " + Ty.Of(d).Name + "#" + Part(Ty.Of(d), d, "m_DeviceId"); } else s = " (not readable, manager " + (man == null ? "missing" : "there") + ")";
                object g = gp == null ? null : Part(gp, null, "current"); string v = "no gamepad"; if (g != null) { object st = Part(Ty.Of(g), g, "leftStick"); MethodInfo rd = st == null ? null : Ty.Of(st).GetMethod("ReadValueAsObject", All); v = Ty.Of(g).Name + "#" + Part(Ty.Of(g), g, "m_DeviceId") + " flags " + Part(Ty.Of(g), g, "m_DeviceFlags") + " left stick " + (st == null ? "?" : rd == null ? "unreadable" : rd.Invoke(st, null)) + " updated " + Part(Ty.Of(g), g, "m_LastUpdateTimeInternal"); }
                if (s != listed) { listed = s; Native.guvr_log("input devices:" + s); } Native.guvr_log("gamepad there: " + v + ", ours " + BitConverter.ToString(state) + ", read " + Native.guvr_pad_reads() + " times");
            }
            catch (Exception e) { nextList = float.MaxValue; Native.guvr_log("input devices: " + (e.InnerException ?? e)); }
        }
        static int Code(string s) { return s[0] << 24 | s[1] << 16 | s[2] << 8 | s[3]; }
    }
}
