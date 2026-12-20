// Names of everything that can be assigned in the menu: the buttons of the Touch controllers themselves, the gamepad buttons the game gets, keys and mouse.
using System;
using System.Collections.Generic;

namespace GUVR
{
    static class Bind
    {
        // physical buttons, always in this order
        public const int PA = 0, PB = 1, PX = 2, PY = 3, PLG = 4, PRG = 5, PLT = 6, PRT = 7, PL3 = 8, PR3 = 9, PMenu = 10, PUp = 11, PCount = 15;
        public static readonly string[] Ids = { "A", "B", "X", "Y", "LGrip", "RGrip", "LT", "RT", "L3", "R3", "Menu", "DUp", "DDown", "DLeft", "DRight" };
        public static readonly string[] Shown = { "A", "B", "X", "Y", "Left Grip", "Right Grip", "Left Trigger (LT)", "Right Trigger (RT)", "Left Stick (L3)", "Right Stick (R3)", "Menu Button (short)", "D-Pad Up", "D-Pad Down", "D-Pad Left", "D-Pad Right" };
        public static readonly string[] Pad = { "none|None", "A|A", "B|B", "X|X", "Y|Y", "LB|LB", "RB|RB", "LT|LT", "RT|RT", "L3|L3", "R3|R3", "Start|Start", "Back|Back", "DUp|D-Pad Up", "DDown|D-Pad Down", "DLeft|D-Pad Left", "DRight|D-Pad Right" };
        static readonly string[] padDef = { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "L3", "R3", "Start", "DUp", "DDown", "DLeft", "DRight" };
        static readonly string[] mapKeys = Prefix("Map", Ids);
        static string[] Prefix(string p, string[] l) { string[] r = new string[l.Length]; for (int i = 0; i < r.Length; i++) r[i] = p + l[i]; return r; }
        // as in UEVR: the right controller gets A and X, the left one B and Y
        public static string PadDefault(int i) { if (i == PB || i == PX) { bool swap = Cfg.B("SwapXB", true); return (i == PB) == swap ? "X" : "B"; } return padDef[i]; }
        public static string PadFor(int i) { string d = PadDefault(i); return Cfg.B("Remap", false) ? Cfg.S(mapKeys[i], d) : d; }
        public static int Bit(string s)
        {
            switch (s) { case "A": return 0x1000; case "B": return 0x2000; case "X": return 0x4000; case "Y": return 0x8000; case "LB": return 0x100; case "RB": return 0x200; case "L3": return 0x40; case "R3": return 0x80; case "Start": return 0x10; case "Back": return 0x20; case "DUp": return 1; case "DDown": return 2; case "DLeft": return 4; case "DRight": return 8; }
            return 0;
        }

        // ---- keyboard and mouse ----
        public const int MouseDir = -8, WheelUp = -6, WheelDown = -7;   // -1..-5 mouse buttons, above 0 virtual keys
        public static readonly string[] Sticks = { "LSUp", "LSDown", "LSLeft", "LSRight", "RSUp", "RSDown", "RSLeft", "RSRight" };
        public static readonly string[] SticksShown = { "Left Stick Up", "Left Stick Down", "Left Stick Left", "Left Stick Right", "Right Stick Up", "Right Stick Down", "Right Stick Left", "Right Stick Right" };
        static readonly string[] keyDef = { "Space", "Tab", "R", "F", "LShift", "E", "MouseR", "MouseL", "LCtrl", "Q", "Esc", "1", "2", "WheelUp", "WheelDown" }, stickDef = { "W", "S", "A", "D", "MouseDir", "MouseDir", "MouseDir", "MouseDir" };
        static readonly string[] btnKeys = Prefix("Key", Ids), stickKeys = Prefix("Key", Sticks);
        public static string KeyDefault(int i) { return i < PCount ? keyDef[i] : stickDef[i - PCount]; }
        public static string KeyName(int i) { return i < PCount ? btnKeys[i] : stickKeys[i - PCount]; }
        public static int KeyFor(int i) { int c; return codes.TryGetValue(Cfg.S(KeyName(i), KeyDefault(i)), out c) ? c : 0; }
        static readonly Dictionary<string, int> codes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public static readonly string[] Keys = MakeKeys(false), KeysAxis = MakeKeys(true);
        static void Put(List<string> l, string ids, string names, params int[] vk) { string[] a = ids.Split(' '), b = names.Split('_'); for (int i = 0; i < a.Length; i++) { l.Add(a[i] + "|" + b[i]); codes[a[i]] = vk[i]; } }
        static string[] MakeKeys(bool axis)
        {
            List<string> l = new List<string>(); Put(l, "none", "None", 0); if (axis) Put(l, "MouseDir", "Move Mouse", MouseDir);
            Put(l, "MouseL MouseR MouseM MouseBack MouseFwd WheelUp WheelDown", "Left Mouse_Right Mouse_Middle Mouse_Mouse Back_Mouse Forward_Wheel Up_Wheel Down", -1, -2, -3, -4, -5, WheelUp, WheelDown);
            Put(l, "Space Enter Esc Tab Backspace LShift RShift LCtrl RCtrl LAlt RAlt Caps", "Space_Enter_Esc_Tab_Backspace_Left Shift_Right Shift_Left Ctrl_Right Ctrl_Left Alt_Right Alt_Caps Lock", 32, 13, 27, 9, 8, 160, 161, 162, 163, 164, 165, 20);
            for (int c = 'A'; c <= 'Z'; c++) Put(l, ((char)c).ToString(), ((char)c).ToString(), c); for (int c = '0'; c <= '9'; c++) Put(l, ((char)c).ToString(), ((char)c).ToString(), c);
            Put(l, "Minus Plus Caret Semicolon Quote Grave Comma Period Slash", "-_+_^_;_'_`_,_._/", 189, 187, 220, 186, 222, 192, 188, 190, 191);
            Put(l, "Insert Delete Home End PgUp PgDn Up Down Left Right", "Insert_Delete_Home_End_Page Up_Page Down_Up Arrow_Down Arrow_Left Arrow_Right Arrow", 45, 46, 36, 35, 33, 34, 38, 40, 37, 39); for (int i = 1; i < 13; i++) Put(l, "F" + i, "F" + i, 111 + i);
            Put(l, "Print Scroll Pause", "Print Screen_Scroll Lock_Pause", 44, 145, 19); for (int i = 0; i < 10; i++) Put(l, "Num" + i, "Num " + i, 96 + i); Put(l, "NumDot NumDiv NumMul NumSub NumAdd NumEnter", "Num ,_Num /_Num *_Num -_Num +_Num Enter", 110, 111, 106, 109, 107, 269);
            return l.ToArray();
        }

        // ---- options switched by a button or two buttons together ----
        public static readonly string[] Combo = { "none|–", "LGrip|Left Grip", "RGrip|Right Grip", "LT|LT", "RT|RT", "A|A", "B|B", "X|X", "Y|Y", "L3|L3", "R3|R3", "RSUp|Right Stick Up", "RSDown|Right Stick Down", "RSLeft|Right Stick Left", "RSRight|Right Stick Right", "LSUp|Left Stick Up", "LSDown|Left Stick Down", "LSLeft|Left Stick Left", "LSRight|Left Stick Right" };
        // place in the controller values, sign for sticks
        public static int ComboAt(string s, out float sign)
        {
            sign = 1; switch (s)
            {
                case "LGrip": return 16; case "RGrip": return 40; case "LT": return 15; case "RT": return 39; case "A": return 44; case "B": return 45; case "X": return 20; case "Y": return 21; case "L3": return 19; case "R3": return 43;
                case "LSUp": return 18; case "LSDown": sign = -1; return 18; case "LSRight": return 17; case "LSLeft": sign = -1; return 17; case "RSUp": return 42; case "RSDown": sign = -1; return 42; case "RSRight": return 41; case "RSLeft": sign = -1; return 41;
            }
            return -1;
        }
        // settings key, values it goes through, name; no values: an action
        public static readonly string[] Switch = { "BodyView|0,1|First Person View", "HudVisible|1,0|Show HUD", "ReticleShow|always,never|Crosshair", "ShowFps|0,1|Show FPS", "Recenter||Re-Center", "LockHorizon|1,0|Lock Horizon" };
    }
}
