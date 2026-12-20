// Unity's new Input System only knows gamepads that Windows reports. Ours exists in the hooks alone, so it is announced here and its state is sent as events.
// Without that such a game sees nothing but keyboard and mouse. Nothing is done when the game has no gamepad controls or when Unity reads XInput by itself.
using System;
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

        public static void Frame()
        {
            if (off) return; try { if (id != 0) Send(); else if (Time.unscaledTime > next) { next = Time.unscaledTime + 1; Look(); } } catch (Exception e) { off = true; Native.guvr_log("new input system: " + (e.InnerException ?? e).Message); }
        }
        static void Look()
        {
            if (sys == null && (sys = Rig.FindType("UnityEngine.InputSystem.InputSystem")) == null) { if (++tries > 10) off = true; return; }
            if (Native.guvr_pad_known() == 1 && !looked) { off = true; return; }   // the game has its own way to the gamepad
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
        static int Code(string s) { return s[0] << 24 | s[1] << 16 | s[2] << 8 | s[3]; }
    }
}
