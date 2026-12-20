// Rewired looks for real devices. Games that switched its XInput part off never see our gamepad, which exists in the XInput hooks alone. Its own public settings switch that part on.
// Changing them resets Rewired: everything a game has remembered of it (its players) is dead afterwards, mouse and keys included. So first only a new device is announced, and the settings are touched only where XInput is really off.
using System;
using System.Reflection;
using UnityEngine;

namespace GUVR
{
    static class Rewired
    {
        static Type input; static int tries, step; static bool off, reset; static float next = 3, since;
        static object Get(object o, string n) { PropertyInfo p = o == null ? null : Ty.Of(o).GetProperty(n); return p == null ? null : p.GetValue(o, null); }
        static object Static(string n) { PropertyInfo p = input.GetProperty(n, BindingFlags.Static | BindingFlags.Public); return p == null ? null : p.GetValue(null, null); }

        public static void Frame()
        {
            if (off || Time.unscaledTime < next) return; next = Time.unscaledTime + 1; try { Look(); } catch (Exception e) { off = true; Native.guvr_log("Rewired: " + (e.InnerException ?? e).Message); }
        }
        static void Look()
        {
            if (input == null && (input = Rig.FindType("Rewired.ReInput")) == null) { if (++tries > 10) off = true; return; }
            if (Native.guvr_pad_known() == 1) { off = true; if (step > 0) Native.guvr_log("Rewired: gamepad found"); return; }
            object ready = Static("isReady"); if (ready == null || !(bool)ready) return; if (since == 0) since = Time.unscaledTime; if (Time.unscaledTime - since < (step == 0 ? 2 : 4)) return; since = Time.unscaledTime;
            object c = Static("configuration"), n = Get(Static("controllers"), "joystickCount"), x = Get(c, "useXInput"), src = Get(c, "windowsStandalonePrimaryInputSource"); if (c == null || x == null) { off = true; return; }
            Native.guvr_log("Rewired: no gamepad seen, joysticks " + n + ", XInput " + x + ", source " + src + ", native input " + (Equals(Get(c, "disableNativeInput"), true) ? "off" : "on") + ", Unity input " + Static("usingUnityInput"));
            if (n is int && (int)n > 0) { off = true; return; }   // a real one is there
            PropertyInfo use = Ty.Of(c).GetProperty("useXInput"), from = Ty.Of(c).GetProperty("windowsStandalonePrimaryInputSource"); step++;
            if (step == 1) Native.guvr_log("Rewired: new device announced to " + Native.guvr_pad_arrive() + " windows");
            else if (step == 2 && !(bool)x) { use.SetValue(c, true, null); reset = true; Native.guvr_log("Rewired: XInput switched on"); }
            else if (step == 3 && reset && from != null && src != null && src.ToString() != "XInput") { from.SetValue(c, Ty.Parse(from.PropertyType, "XInput"), null); Native.guvr_log("Rewired: XInput is the source now"); }
            else off = true;
        }
    }
}
