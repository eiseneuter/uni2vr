// All options of the menu in one list: the menu in the game and the GUVR window build their pages from it, so both always offer the same.
namespace GUVR
{
    delegate bool Cond();
    abstract class Options
    {
        // two values 0 and 1, the first one means off: drawn as a switch
        protected static bool IsSwitch(string v0, string v1) { return (v0 == "0" && v1 == "1") || (v0 == "1" && v1 == "0"); }
        public static bool IsSwitchValue(string v0, string v1) { return IsSwitch(v0, v1); }
        // set before an option: only shown while this is true. Full(): the last one takes the whole width. foot: in the game these sit in the footer of the menu.
        // col: the column of the next options, read like a newspaper: the left column top to bottom, then the right one. -1: the group is split in half by itself.
        protected Cond cond; protected bool foot; protected int col = -1;
        public const string Version = "1.32";
        public const string Codename = "Rudolf", Named = Codename + " (" + Version + ")";   // every public release has a name: 1.16 was Mingo, everything up to the next one is Rudolf
        // the release a version belongs to, with its name. Mingo did not note its version yet. A newer one than this is only known by its number.
        public static string NameOf(string v)
        {
            int n = Number(v); return n <= 116 ? "Mingo (1.16)" : n <= Number(Version) ? Codename + " (" + v + ")" : v;
        }
        public static bool Newer(string v) { return Number(v) > Number(Version); }
        static int Number(string v) { int a, b; string[] p = (v ?? "").Split('.'); return p.Length == 2 && p[0].Length < 3 && p[1].Length < 3 && int.TryParse(p[0], out a) && int.TryParse(p[1], out b) && a >= 0 && b >= 0 ? a * 100 + b : 0; }
        protected abstract void Add(string tab); protected abstract void Note(string s); protected abstract void Full(); protected abstract void Button(string label, string help);
        protected abstract void Choice(string label, string key, string def, string help, params string[] o);   // value|name
        protected abstract void Slider(string label, string key, float def, float min, float max, float step, float mul, string unit, string help);
        protected abstract void Pair(string label, string k1, string d1, string k2, string d2, string help, string[] o1, string[] o2);
        protected abstract void Effect(string label, string key, string help);
        protected abstract void Defaults(string label, string help, int set);   // a coloured button at the end of a mapping: all its rows back to the defaults
        protected abstract void Section(string title);   // a heading with a line inside a tab
        protected abstract void Stats();   // resolution per eye and frame rate, where there is a running game to measure
        protected void Toggle(string label, string key, string def, string help) { Choice(label, key, def, help, "0|Off", "1|On"); }
        void Tab(string t) { col = -1; Add(t); } void Group(string t) { col = -1; Section(t); } void Left() { col = 0; } void Right() { col = 1; }
        // Places the shown options: c = column (0 left, 1 right, -1 either, 2 whole width), h = height in rows. Between two whole-width rows the left column is filled
        // top to bottom first, then the right one, like a newspaper. Options without a column are split in half. Returns the rows in all.
        public static int Arrange(int[] c, int[] h, int[] colOut, int[] rowOut)
        {
            int row = 0, i = 0, n = c.Length;
            while (i < n)
            {
                if (c[i] == 2) { colOut[i] = 2; rowOut[i] = row; row += h[i]; i++; continue; }
                int j = i, any = 0; while (j < n && c[j] != 2) { if (c[j] < 0) any += h[j]; j++; }
                int lr = row, rr = row, half = (any + 1) / 2, used = 0;
                for (int k = i; k < j; k++) { bool left = c[k] == 0 || (c[k] < 0 && used < half); if (c[k] < 0 && left) used += h[k]; colOut[k] = left ? 0 : 1; rowOut[k] = left ? lr : rr; if (left) lr += h[k]; else rr += h[k]; }
                row = System.Math.Max(lr, rr); i = j;
            }
            return row;
        }
        // Long scales (metres in steps of centimetres) are fine around zero and coarse at the ends. At: place of a value on the slider, 0 to 1. ValueAt: the way back. Move: one press on an arrow.
        static bool Long(float min, float max, float step) { return (max - min) / step > 350; }
        static double Bend(double d, double e) { return d < 0 ? -System.Math.Pow(-d, e) : System.Math.Pow(d, e); }
        // Scales that reach from a tenth to ten times go by factors: 100 % sits in the middle. Stair: their step, fine at the lower end.
        static bool Wide(float min, float max) { return min > 0 && max / min > 50; }
        static double Stair(double v) { return v < .4999 ? .01 : v < 2.9995 ? .05 : .25; }
        static float OnStair(double v, double at) { double s = Stair(at); return (float)(System.Math.Round(v / s) * s); }
        public static float At(float v, float min, float max, float step)
        {
            v = System.Math.Max(min, System.Math.Min(max, v)); if (Wide(min, max)) return (float)(System.Math.Log(v / min) / System.Math.Log(max / min)); if (!Long(min, max, step)) return (v - min) / (max - min);
            double o = System.Math.Max(min, System.Math.Min(max, 0)), a = Bend(min - o, .4), b = Bend(max - o, .4); return (float)((Bend(v - o, .4) - a) / (b - a));
        }
        public static float ValueAt(float f, float min, float max, float step)
        {
            f = System.Math.Max(0, System.Math.Min(1, f)); if (Wide(min, max)) { double w = min * System.Math.Pow(max / min, f); return OnStair(w, w); } if (!Long(min, max, step)) return min + (max - min) * f;
            double o = System.Math.Max(min, System.Math.Min(max, 0)), a = Bend(min - o, .4), b = Bend(max - o, .4); return (float)(o + Bend(a + (b - a) * f, 2.5));
        }
        // these sliders have a button of their own that sets them back to 0
        public static bool HasZero(string key) { return key == "CamX" || key == "CamY" || key == "CamZ"; }
        // the value as text; from 5 m on in metres, centimetres would not fit there
        public static string Says(float v, float mul, string unit) { return unit == "cm" && System.Math.Abs(v) > 4.999f ? v.ToString(System.Math.Abs(v) > 99.9f ? "0" : "0.0") + " m" : System.Math.Round(v * mul).ToString("0") + (unit == "" ? "" : " " + unit); }
        public static float Move(float v, int dir, float min, float max, float step)
        {
            if (Wide(min, max)) { double to = v + dir * .001; return OnStair(v + dir * Stair(to), to); }
            if (!Long(min, max, step)) return v + dir * step; float o = System.Math.Max(min, System.Math.Min(max, 0)), far = System.Math.Abs(v + dir * step * .5f - o) / step;   // seen from the side it goes to, so that both ways take the same steps
            float s = step * (far < 100 ? 1 : far < 500 ? 5 : far < 2000 ? 20 : 100); return far < 100 ? v + dir * step : (float)System.Math.Round((v + dir * s) / s) * s;
        }
        // the stick of the main hand turns the player, or else it belongs to the game. A keyboard mapping has its own entries for the sticks.
        public static bool Turns { get { return Cfg.B("KeyMap", false) || Cfg.S("RightStick", "turn") != "game"; } }
        // a manual value turns its automatic off
        public static string Unset(string k) { return k == "WorldSize" ? "WorldScaleAuto" : k == "HandScale" ? "HandScaleAuto" : null; }
        // Always on and no longer offered: what VR needs in every game. Read through Cfg, so an old value in a profile changes nothing.
        public static string Fixed(string k)
        {
            switch (k)
            {
                case "Pointer": case "TriggerAs": case "AimBy": return "auto";
                case "ShadowQuality": return "0";   // the game's own shadows
            }
            return null;
        }
        // the figure turns along with whatever aims
        public static string Alias(string k) { return k == "TurnBody" ? "Aim" : k; }
        protected void Build()
        {
            Tab("Display / View");
            Group("Display");
            Left(); Slider("Resolution Scale", "ResolutionScale", 1, .5f, 2, .05f, 100, "%", "Above 100 %: renders larger and downsamples. High GPU load.\nGPU: lower it. CPU: no help.");
            Choice("Anti-Aliasing", "AntiAliasing", "smaa", "SMAA: sharp and fast. SMAA Temporal: Uni2VR blends the last frames on top of SMAA, removes shimmering on stairs, fences and foliage, slightly softer. Not the game's own TAA (see Effects). SMAA Temporal Sharp: blends fewer frames and sharpens more.\nGPU: Off or FXAA helps a little. CPU: no help.", "none|Off", "fxaa|FXAA", "smaa|SMAA", "calmsharp|SMAA Temporal Sharp", "calm|SMAA Temporal");
            Slider("Sharpness", "Sharpness", .5f, 0, 1, .05f, 100, "%", "Sharpening filter for edges, textures, HUD and menus.\nHardly changes the frame rate.");
            Slider("Contrast", "Contrast", 1, .5f, 1.5f, .05f, 100, "%", "Higher: dark areas become darker, black really black. Lower: dark areas become brighter. White stays white.\nHardly changes the frame rate.");
            Toggle("Submit Depth", "SubmitDepth", "0", "Send world depth on compatible OpenXR games using Direct3D 11 or 12. Requires a restart. Use 100% resolution, non-temporal anti-aliasing, no crosshair or aim beam.");
            cond = delegate { return Cfg.B("SubmitDepth", false); };
            Toggle("SpaceWarp (Experimental)", "ExperimentalSpaceWarp", "0", "Send estimated motion to OpenXR runtimes with XR_FB_space_warp. Requires depth and a restart. Fast objects and reflections can show artifacts. Adds GPU work.");
            cond = null;
            Toggle("Dynamic Resolution", "ResolutionAuto", "0", "Lowers the resolution while the GPU cannot hold the headset refresh rate, raises it again afterwards.\nGPU: helps. CPU: no help.");
            Right(); Toggle("Show FPS", "ShowFps", "0", "Small display at the top left of the view: frames per second, and how busy CPU and GPU are. Orange: this one is the limit.\nThe help text of the other options says which of the two they relieve.");
            Toggle("Skip Unseen Edge", "SkipEdge", "0", "Leaves out the part of the picture the headset never shows. Up to a third fewer pixels, no loss of sharpness. Turn it off if light, fog or shadows differ between the eyes.\nGPU: helps. CPU: no help.");
            Toggle("Foveated Rendering", "Foveated", "0", "Keeps the center sharp while shading the edges at lower detail. Requires NVIDIA VRS on Direct3D 11 or Unity 6.1+ scene VRS on Direct3D 12.");
            cond = delegate { return Cfg.B("Foveated", false); };
            Toggle("Eye-Tracked Foveation", "GazeFoveation", "0", "Uses OpenXR eye tracking to keep the area you look at sharp. Falls back to the fixed center if tracking is unavailable. Enabling may require a restart.");
            Toggle("Visibility Mask", "VisibilityMask", "0", "Uses the headset's hidden areas for coarser shading. Leaves the desktop mirror eye unmasked. Enabling may require a restart.");
            cond = null;
            Toggle("Occlusion Culling", "OcclusionCulling", "0", "Does not draw what is hidden behind walls, if the game is made for it. Helps most indoors. Turn it off if objects pop in.\nCPU: helps. GPU: helps a little.");
            Choice("Shadows", "Shadows", "game", "Reduced: half the distance and coarser. Relieves CPU and GPU. No effect in some newer games (HDRP).\nCPU: helps. GPU: helps.", "game|Game", "less|Reduced", "off|Off");
            Stats();
            Group("View");
            Left(); Toggle("First Person View", "BodyView", "0", "Third-person games in first person: the camera sits in the character's head, the head is hidden.");
            Toggle("Hide Player Body", "HideBody", "0", "Makes the player's character invisible, with everything it wears and carries. Weapons in your hand stay.");
            cond = delegate { return Cfg.B("BodyView", false); }; Slider("Eyes: Y Height", "BodyUp", .08f, -.5f, .5f, .01f, 100, "cm", "First Person View only.");
            Slider("Eyes: Z Distance", "BodyForward", .05f, -.5f, .6f, .01f, 100, "cm", "Move forward if neck or collar get in the way."); cond = null;
            Slider("Camera: Y Height", "CamY", 0, -150, 150, .01f, 100, "cm", "Moves the view up or down from where the game puts its camera.");
            Slider("Camera: X Lateral", "CamX", 0, -150, 150, .01f, 100, "cm", "Moves the view sideways from where the game puts its camera.");
            Slider("Camera: Z Distance", "CamZ", 0, -150, 150, .01f, 100, "cm", "Moves the view forward or back from where the game puts its camera.");
            Choice("D3D Compatibility", "Dx9", "1", "Forces Direct3D 11 in games made before Unity 2018. Try it if the picture stays black. Some games then draw fog, water or colors wrong. Applies at the next start.", "1|Off", "0|On");
            Toggle("Direct3D 12 (experimental)", "Dx12", "0", "Requests native Direct3D 12 at the next launch of newer games. Requires Unity graphics fences and external texture support.");
            Toggle("Aim Beam and Dot", "AimShow", "1", "Off: neither beam nor dot while the controller points at the game's menus. Clicking still works. The in-game menu of Uni2VR keeps both.");
            cond = delegate { return Cfg.B("AimShow", true); }; Toggle("Aim Beam", "AimBeam", "1", "Blue beam from the controller while it points at menus."); cond = null;
            Right(); Toggle("Stereo Portal", "StereoPortal", "0", "Play through a fixed 1.8 m window two metres ahead. Lean to look around, use the game's controls to aim. Press End to place it again. The HUD stays on the window.");
            Slider("World Scale", "WorldSize", 1, .1f, 10, .01f, 100, "%", "Higher: the world appears smaller and the 3D effect stronger. Changing it turns Auto World Scale off.");
            Toggle("Auto World Scale", "WorldScaleAuto", "1", "First person: measures the in-game eye height and corrects worlds that are too large or too small.");
            Toggle("Physical Roomscale", "Roomscale", "0", "Single-player only. Adds room movement to the game's own Move call on supported 64-bit Mono games. Requires a single Player-tagged CharacterController with the first-person camera under it. Other games keep normal leaning.");
            Toggle("Lock Horizon", "LockHorizon", "1", "The game can no longer roll or pitch the view.");
            Toggle("Wide Field of View", "WideFov", "0", "Try it if things vanish at the edges of the view. In some games it shifts markers, zoom or aiming.");
            Toggle("Fix Clipping Objects", "KeepObjects", "0", "Try it if objects pop in and out when you look around: the game can no longer hide what its flat camera does not see. Takes full effect after the next loading. Costs performance.\nCPU or GPU: turn it off.");
            Slider("View Distance", "ViewDistance", 1, 1, 4, .25f, 100, "%", "Above 100 %: draws farther than the game does. High load. What the game has not loaded stays invisible.\nCPU or GPU: back to 100 %.");
            Choice("Head Bobbing", "NoHeadBob", "1", "First person: the camera bobbing while walking. Off is recommended for VR.", "1|Off", "0|On");
            Group("HUD");
            Left(); Toggle("Show HUD", "HudVisible", "1", "Menus always stay visible.");
            Choice("HUD Follows View", "HudMode", "follow", "On: the HUD moves with your head without lag. Off: it stays in the room. Game Position: as large and where the game draws it, so markers sit exactly on things in the world.", "follow|On", "room|Off", "world|Game Position");
            Slider("Curvature", "UiCurve", 0, 0, 1, .05f, 100, "%", "Bends the HUD panel around you. At 70 % every point is equally far away.");
            Right(); Slider("Size", "UiScale", 1, .4f, 2, .05f, 100, "%", "Size of the HUD panel.");
            Slider("Y Height", "UiHeight", 0, -1, 1.5f, .05f, 100, "cm", "Center of the HUD panel above eye level.");
            Slider("Z Distance", "UiDistance", 2.5f, 1, 6, .1f, 100, "cm", "Distance of the HUD panel.");
            Group("Effects");
            string[] fx = { "motionblur|Motion Blur", "dof|Depth of Field", "blur|Menu Blur", "grain|Film Grain", "chromatic|Chromatic Aberration", "vignette|Vignette", "distortion|Lens Distortion", "temporal|Game TAA", "ssr|Screen Space Reflections", "lensdirt|Lens Dirt" };
            foreach (string s in fx) { string[] p = s.Split('|'); Effect(p[1], p[0], "Off is recommended for VR. On: the game's own setting applies."); }
            Effect("Camera Shake", "camerashake", "Off: strong camera shakes (crashes, explosions, earthquakes) are smoothed. In VR they cause double images.");
            Choice("Screen Overlays", "HideVeil", "1", "Darkening, masks and frames a game lays over the whole screen, in the HUD or as a camera effect.", "1|Off", "0|Game");
            Tab("Weapon");
            Group("Weapon");
            Left(); Toggle("Weapon in Main Hand", "WeaponInHand", "1", "On: the weapon follows the main hand. Off: it stays where the game shows it.");
            Toggle("Two-Hand Aim", "TwoHandAim", "0", "In hand-aim gameplay, hold the support grip with the controllers apart to steady the aim. Release the grip to return to one hand.");
            Toggle("Auto Size", "HandScaleAuto", "1", "Corrects weapons and arms the game places tiny or huge in front of the camera.");
            Toggle("Hide Right Arm", "HideRightArm", "1", "The right hand too. A model with both arms in one only disappears when both are on.");
            Toggle("Hide Left Arm", "HideLeftArm", "1", "The game's arms keep their own pose on the weapon. Hidden, the controller holds the weapon alone.");
            Right(); Slider("Size", "HandScale", 1, .4f, 4, .05f, 100, "%", "Size of weapon and arms in the hand. Changing it turns Auto Size off.");
            Slider("Y Height", "HandY", -.16f, -.5f, .5f, .01f, 100, "cm", "Moves the weapon in the hand.");
            Slider("X Lateral", "HandX", .14f, -.5f, .5f, .01f, 100, "cm", "Moves the weapon in the hand.");
            Slider("Z Distance", "HandZ", .4f, -.3f, 1.2f, .01f, 100, "cm", "Moves the weapon in the hand.");
            Group("Crosshair");
            Left(); Choice("Show", "ReticleShow", "always", "The crosshair sits in the world where the shot lands.", "always|Always", "never|Never", "aim|While Aiming (LT)", "walk|While Walking", "stand|While Standing");
            Choice("Shape", "ReticleShape", "dot", "Shape of the crosshair in the world.", "ring|Ring + Dot", "circle|Ring", "dot|Dot", "cross|Cross");
            Choice("In-Game Crosshair", "HideCrosshair", "1", "The game's flat crosshair is in the wrong place in VR.", "1|Off", "0|On");
            Slider("Pointer Speed", "AimSpeed", .35f, .05f, .95f, .05f, 100, "%", "How fast the crosshair follows the hand. Lower: calmer. If it overshoots or trembles, lower it.");
            Right(); Slider("Size", "ReticleSize", .005f, .002f, .05f, .001f, 1000, "", "Size of the crosshair in the world.");
            Choice("Color", "ReticleColor", "white", "Color of the crosshair in the world. A dark edge keeps it visible on bright ground.", "white|White", "green|Green", "red|Red", "cyan|Cyan", "yellow|Yellow", "magenta|Magenta");
            Tab("Controls");
            Left(); Choice("Main Hand", "MainHand", "right", "Swaps both controllers: aiming, weapon, triggers, A/B and X/Y, walking and turning stick. The Menu button stays on the left controller.", "right|Right", "left|Left");
            Toggle("Hand Contact Haptics", "HandContactHaptics", "0", "A light controller pulse when your hand reaches a nearby solid surface with visible geometry.");
            Choice("Aim", "Aim", "hand", "Hand: the main hand aims in game and menus. Head: you aim with your view in game, menus still use the hand.", "hand|Hand", "head|Head");
            cond = delegate { return Cfg.S("MainHand", "right") != "left" && !Cfg.B("KeyMap", false); }; Choice("Right Stick", "RightStick", "turn", "Turn: the stick turns you. Game: it goes straight to the game, for games that use it for something else, and you turn with your body. In third person games it always belongs to the game.", "turn|Turn", "game|Game");
            cond = delegate { return Cfg.S("MainHand", "right") == "left" && !Cfg.B("KeyMap", false); }; Choice("Left Stick", "RightStick", "turn", "Turn: the stick turns you. Game: it goes straight to the game, for games that use it for something else, and you turn with your body. In third person games it always belongs to the game.", "turn|Turn", "game|Game");
            cond = delegate { return Turns; }; Choice("Turning", "Turn", "smooth", "How the stick turns you: in steps or smoothly.", "snap|Snap", "smooth|Smooth");
            cond = delegate { return Turns && Cfg.S("Turn", "smooth") != "smooth"; }; Choice("Snap Angle", "TurnAngle", "30", "Angle per snap turn.", "15|15°", "30|30°", "45|45°", "60|60°", "90|90°");
            cond = delegate { return Turns && Cfg.S("Turn", "smooth") == "smooth"; }; Slider("Turn Speed", "TurnSpeed", 120, 40, 300, 10, 1, "°/s", "Speed of smooth turning."); cond = null;
            Right(); Choice("Input Device", "Controls", "auto", "What the game receives from the controller buttons.", "auto|Auto", "gamepad|Gamepad", "keyboard|Keyboard + Mouse");
            Choice("Game Type", "View", "auto", "Only change if Uni2VR detects the game wrongly. First person: the right stick turns you. Third person: it orbits the camera around the character.", "auto|Auto", "first|First Person", "third|Third Person");
            cond = delegate { return !Cfg.B("Remap", false) && !Cfg.B("KeyMap", false); }; Toggle("Swap X/B", "SwapXB", "1", "Like UEVR: B on the controller is X on the Xbox pad, X on the controller is B."); cond = null;
            Pair("D-Pad", "DPadBy", "rrest", "DPadStick", "lstick", "Both together give the D-Pad. Thumbrest: rest your thumb on it. Gesture: hold the controller of the chosen stick beside your head, about ear height.", new[] { "off|Off", "lrest|Left Thumbrest", "rrest|Right Thumbrest", "gesture|Gesture" }, new[] { "rstick|Right Stick", "lstick|Left Stick" });
            Toggle("Button Mapping", "Remap", "0", "Any Touch controller button can be any gamepad button.");
            Toggle("Keyboard Mapping", "KeyMap", "0", "The controllers press keys and move the mouse. The gamepad is off for the game. Only for games without gamepad support.");
            Toggle("Hotkeys", "Switcher", "0", "Button combinations that open this menu or switch important options at once.");
            col = -1; cond = delegate { return Cfg.B("Remap", false) && !Cfg.B("KeyMap", false); }; Note("Left: Touch controller button. Right: what the game receives (Xbox names).");
            for (int n = 0; n < Bind.PCount; n++) { Choice(Bind.Shown[n], "Map" + Bind.Ids[n], "", "Gamepad button the game receives.", Bind.Pad); } Defaults("Default Mapping", "Sets everything in this list back to the defaults.", 0);
            cond = delegate { return Cfg.B("KeyMap", false); }; Note("All names are the physical Touch controller buttons. Button Mapping has no effect here.");
            for (int n = 0; n < Bind.PCount + Bind.Sticks.Length; n++) Choice(n < Bind.PCount ? Bind.Shown[n] : Bind.SticksShown[n - Bind.PCount], Bind.KeyName(n), Bind.KeyDefault(n), n < Bind.PCount ? "Key or mouse button the game receives." : "Move Mouse on the right stick turns. When aiming with the hand it turns the view as usual.", n < Bind.PCount ? Bind.Keys : Bind.KeysAxis); Defaults("Default Mapping", "Sets everything in this list back to the defaults.", 1);
            Note(""); Slider("Mouse Speed X", "MouseX", 5, 1, 20, 1, 1, "", "For Move Mouse."); Slider("Mouse Speed Y", "MouseY", 5, 1, 20, 1, 1, "", "For Move Mouse."); Slider("Left Stick Deadzone", "DeadL", .24f, 0, .75f, .01f, 100, "%", "How far the stick must move before anything happens."); Slider("Right Stick Deadzone", "DeadR", .12f, 0, .75f, .01f, 100, "%", "How far the stick must move before anything happens."); cond = null;
            cond = delegate { return Cfg.B("Switcher", false); }; Note("Press both buttons together. If one is set to –, the other one is enough. Names: Touch controller.");
            foreach (string o in Bind.Switch) { string[] p = o.Split('|'); Pair(p[2], "Combo" + p[0], "none", "Combo" + p[0] + "2", "none", p[0] == "Menu" ? "Opens and closes this menu at once. Both sticks held for 0.3 seconds keep working too." : "The controller vibrates briefly after switching. The game does not receive these buttons.", Bind.Combo, Bind.Combo); Full(); }
            Note("Gamepad buttons: the game receives the button as long as the combination is held.");
            for (int n = 1; n < Bind.Pad.Length; n++) { string[] p = Bind.Pad[n].Split('|'); Pair(p[1], "ComboPad" + p[0], "none", "ComboPad" + p[0] + "2", "none", "Held together, the game receives this gamepad button instead of the two buttons.", Bind.Combo, Bind.Combo); Full(); } cond = null;
            // the title bar of the menu in the game
            Button("Recalibrate", "Finds the character again, relearns walking and remeasures aiming. After changing key bindings or the mouse sensitivity, or when First Person View sits on the wrong character.");
            Button("Diagnosis", "How well does this game run, and what does not work? The same list as in the Uni2VR window.");
            Button("Quit Game", "Unsaved progress is lost.");
            foot = true; Section("System");
            Toggle("Keep Game in Foreground", "KeepFront", "0", "Brings the game window back to the front when another window takes the focus. For games that only take input while in front.");
            Toggle("Freeze Game", "PauseInMenu", "0", "Pauses the game while this menu is open. Turn off for online games.");
            Button("Reset to Defaults", "Discards all menu settings for this game."); foot = false;
        }
    }
}
