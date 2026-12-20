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
        public const string Version = "1.16";
        protected abstract void Add(string tab); protected abstract void Note(string s); protected abstract void Full(); protected abstract void Button(string label, string help);
        protected abstract void Choice(string label, string key, string def, string help, params string[] o);   // value|name
        protected abstract void Slider(string label, string key, float def, float min, float max, float step, float mul, string unit, string help);
        protected abstract void Pair(string label, string k1, string d1, string k2, string d2, string help, string[] o1, string[] o2);
        protected abstract void Effect(string label, string key, string help);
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
        // a manual value turns its automatic off
        public static string Unset(string k) { return k == "WorldSize" ? "WorldScaleAuto" : k == "HandScale" ? "HandScaleAuto" : null; }
        // Always on and no longer offered: what VR needs in every game. Read through Cfg, so an old value in a profile changes nothing.
        public static string Fixed(string k)
        {
            switch (k)
            {
                case "FaceSprites": case "HeadEars": case "WallPush": case "WeaponSteady": case "LiftTopView": case "HudCenter": case "WalkExact": case "PadPrompts": return "1";
                case "Pointer": case "TriggerAs": case "AimBy": return "auto";
                case "AimSpeed": return "0.35";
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
            Left(); Slider("Resolution Scale", "ResolutionScale", 1, .5f, 2, .05f, 100, "%", "Above 100 %: renders larger and downsamples. High GPU load.");
            Toggle("Dynamic Resolution", "ResolutionAuto", "0", "Lowers the resolution while the GPU cannot hold the headset refresh rate, raises it again afterwards.");
            Toggle("Show FPS", "ShowFps", "0", "Small green frame counter at the top left of the view.");
            Right(); Choice("Anti-Aliasing", "AntiAliasing", "smaa", "SMAA: sharp and fast. SMAA Temporal: Uni2VR blends the last frames on top of SMAA, removes shimmering on stairs, fences and foliage, slightly softer. Not the game's own TAA (see Effects). SMAA Temporal Sharp: blends fewer frames and sharpens more. Supersampling: clean and sharp, more than twice the GPU load.", "none|Off", "fxaa|FXAA", "smaa|SMAA", "calmsharp|SMAA Temporal Sharp", "calm|SMAA Temporal", "ssaa|Supersampling");
            Slider("Sharpness", "Sharpness", .5f, 0, 1, .05f, 100, "%", "Sharpening filter for edges and textures.");
            Stats();
            Group("View");
            Left(); Toggle("First Person View", "BodyView", "0", "Third-person games in first person: the camera sits in the character's head, the head is hidden.");
            cond = delegate { return Cfg.B("BodyView", false); }; Slider("Eye Height Offset", "BodyUp", .08f, -.5f, .5f, .01f, 100, "cm", "First Person View only.");
            Slider("Eye Depth Offset", "BodyForward", .05f, -.5f, .6f, .01f, 100, "cm", "Move forward if neck or collar get in the way."); cond = null;
            Slider("Camera Lateral Offset", "CamX", 0, -1.5f, 1.5f, .01f, 100, "cm", "Moves the view sideways from where the game puts its camera.");
            Slider("Camera Height Offset", "CamY", 0, -1.5f, 1.5f, .01f, 100, "cm", "Moves the view up or down from where the game puts its camera.");
            Slider("Camera Depth Offset", "CamZ", 0, -1.5f, 1.5f, .01f, 100, "cm", "Moves the view forward or back from where the game puts its camera.");
            Right(); Toggle("Aim Beam", "AimBeam", "1", "Blue beam from the controller while it points at menus.");
            Slider("World Scale", "WorldSize", 1, .3f, 3, .05f, 100, "%", "Higher: the world appears smaller and the 3D effect stronger. Changing it turns Auto World Scale off.");
            Toggle("Auto World Scale", "WorldScaleAuto", "1", "First person: measures the in-game eye height and corrects worlds that are too large or too small.");
            Toggle("Lock Horizon", "LockHorizon", "1", "The game can no longer roll or pitch the view.");
            Choice("Head Bobbing", "NoHeadBob", "1", "First person: the camera bobbing while walking. Off is recommended for VR.", "1|Off", "0|On");
            Group("HUD");
            Left(); Toggle("Show HUD", "HudVisible", "1", "Menus always stay visible.");
            Choice("HUD Follows View", "HudMode", "follow", "On: the HUD moves with your head without lag. Off: it stays in the room. Game Position: as large and where the game draws it, so markers sit exactly on things in the world.", "follow|On", "room|Off", "world|Game Position");
            Slider("Curvature", "UiCurve", 0, 0, 1, .05f, 100, "%", "Bends the HUD panel around you. At 70 % every point is equally far away.");
            Right(); Slider("Size", "UiScale", 1, .4f, 2, .05f, 100, "%", "Size of the HUD panel.");
            Slider("Height", "UiHeight", .1f, -1, 1.5f, .05f, 100, "cm", "Center of the HUD panel above eye level.");
            Slider("Distance", "UiDistance", 2.5f, 1, 6, .1f, 100, "cm", "Distance of the HUD panel.");
            Group("Effects");
            string[] fx = { "motionblur|Motion Blur", "dof|Depth of Field", "blur|Menu Blur", "grain|Film Grain", "chromatic|Chromatic Aberration", "vignette|Vignette", "distortion|Lens Distortion", "temporal|Game TAA", "ssr|Screen Space Reflections", "lensdirt|Lens Dirt" };
            foreach (string s in fx) { string[] p = s.Split('|'); Effect(p[1], p[0], "Off is recommended for VR. On: the game's own setting applies."); }
            Effect("Camera Shake", "camerashake", "Off: strong camera shakes (crashes, explosions, earthquakes) are smoothed. In VR they cause double images.");
            Choice("Screen Overlays", "HideVeil", "1", "Darkening, masks and frames a game lays over the whole screen, in the HUD or as a camera effect.", "1|Off", "0|Game Default");
            Tab("Weapon");
            Group("Weapon");
            Left(); Toggle("Weapon in Main Hand", "WeaponInHand", "1", "On: the weapon follows the main hand. Off: it stays where the game shows it.");
            Toggle("Auto Size", "HandScaleAuto", "1", "Corrects weapons and arms the game places tiny or huge in front of the camera.");
            Toggle("Hide Right Arm", "HideRightArm", "1", "The right hand too. A model with both arms in one only disappears when both are on.");
            Toggle("Hide Left Arm", "HideLeftArm", "1", "The game's arms keep their own pose on the weapon. Hidden, the controller holds the weapon alone.");
            Right(); Slider("Size", "HandScale", 1, .4f, 4, .05f, 100, "%", "Size of weapon and arms in the hand. Changing it turns Auto Size off.");
            Slider("Height Offset", "HandY", -.16f, -.5f, .5f, .01f, 100, "cm", "Moves the weapon in the hand.");
            Slider("Lateral Offset", "HandX", .14f, -.5f, .5f, .01f, 100, "cm", "Moves the weapon in the hand.");
            Slider("Depth Offset", "HandZ", .4f, -.3f, 1.2f, .01f, 100, "cm", "Moves the weapon in the hand.");
            Group("Crosshair");
            Left(); Choice("Show", "ReticleShow", "always", "The crosshair sits in the world where the shot lands.", "always|Always", "never|Never", "aim|While Aiming (LT)", "walk|While Walking", "stand|While Standing");
            Choice("Shape", "ReticleShape", "dot", "Shape of the crosshair in the world.", "ring|Ring + Dot", "circle|Ring", "dot|Dot", "cross|Cross");
            Choice("In-Game Crosshair", "HideCrosshair", "1", "The game's flat crosshair is in the wrong place in VR.", "1|Off", "0|On");
            Right(); Slider("Size", "ReticleSize", .005f, .002f, .05f, .001f, 1000, "", "Size of the crosshair in the world.");
            Choice("Color", "ReticleColor", "white", "Color of the crosshair in the world. A dark edge keeps it visible on bright ground.", "white|White", "green|Green", "red|Red", "cyan|Cyan", "yellow|Yellow", "magenta|Magenta");
            Tab("Controls");
            Left(); Choice("Main Hand", "MainHand", "right", "Swaps both controllers: aiming, weapon, triggers, A/B and X/Y, walking and turning stick. The Menu button stays on the left controller.", "right|Right", "left|Left");
            Choice("Aim", "Aim", "hand", "Hand: the main hand aims in game and menus. Head: you aim with your view in game, menus still use the hand.", "hand|Hand", "head|Head");
            Choice("Turning", "Turn", "snap", "Turning with the right stick.", "snap|Snap", "smooth|Smooth");
            cond = delegate { return Cfg.S("Turn", "snap") != "smooth"; }; Choice("Snap Angle", "TurnAngle", "30", "Angle per snap turn.", "15|15°", "30|30°", "45|45°", "60|60°", "90|90°");
            cond = delegate { return Cfg.S("Turn", "snap") == "smooth"; }; Slider("Turn Speed", "TurnSpeed", 120, 40, 300, 10, 1, "°/s", "Speed of smooth turning."); cond = null;
            Choice("Input Device", "Controls", "auto", "What the game receives from the controller buttons.", "auto|Auto", "gamepad|Gamepad", "keyboard|Keyboard + Mouse");
            Choice("Game Type", "View", "auto", "Only change if Uni2VR detects the game wrongly. First person: the right stick turns you. Third person: it orbits the camera around the character.", "auto|Auto", "first|First Person", "third|Third Person");
            Right(); cond = delegate { return !Cfg.B("Remap", false) && !Cfg.B("KeyMap", false); }; Toggle("Swap X/B", "SwapXB", "1", "Like UEVR: B on the controller is X on the Xbox pad, X on the controller is B."); cond = null;
            Pair("D-Pad", "DPadBy", "rrest", "DPadStick", "lstick", "Both together give the D-Pad. Thumbrest: rest your thumb on it. Gesture: hold the controller of the chosen stick beside your head, about ear height.", new[] { "off|Off", "lrest|Left Thumbrest", "rrest|Right Thumbrest", "gesture|Gesture" }, new[] { "rstick|Right Stick", "lstick|Left Stick" });
            Toggle("Button Mapping", "Remap", "0", "Any Touch controller button can be any gamepad button.");
            Toggle("Keyboard Mapping", "KeyMap", "0", "The controllers press keys and move the mouse. The gamepad is off for the game. Only for games without gamepad support.");
            Toggle("Hotkeys", "Switcher", "0", "Toggles important options in game without opening this menu.");
            col = -1; cond = delegate { return Cfg.B("Remap", false) && !Cfg.B("KeyMap", false); }; Note("Left: Touch controller button. Right: what the game receives (Xbox names).");
            for (int n = 0; n < Bind.PCount; n++) { Choice(Bind.Shown[n], "Map" + Bind.Ids[n], "", "Gamepad button the game receives.", Bind.Pad); }
            cond = delegate { return Cfg.B("KeyMap", false); }; Note("All names are the physical Touch controller buttons. Button Mapping has no effect here.");
            for (int n = 0; n < Bind.PCount + Bind.Sticks.Length; n++) Choice(n < Bind.PCount ? Bind.Shown[n] : Bind.SticksShown[n - Bind.PCount], Bind.KeyName(n), Bind.KeyDefault(n), n < Bind.PCount ? "Key or mouse button the game receives." : "Move Mouse on the right stick turns. When aiming with the hand it turns the view as usual.", n < Bind.PCount ? Bind.Keys : Bind.KeysAxis);
            Note(""); Slider("Mouse Speed X", "MouseX", 5, 1, 20, 1, 1, "", "For Move Mouse."); Slider("Mouse Speed Y", "MouseY", 5, 1, 20, 1, 1, "", "For Move Mouse."); Slider("Left Stick Deadzone", "DeadL", .24f, 0, .75f, .01f, 100, "%", "How far the stick must move before anything happens."); Slider("Right Stick Deadzone", "DeadR", .12f, 0, .75f, .01f, 100, "%", "How far the stick must move before anything happens."); cond = null;
            cond = delegate { return Cfg.B("Switcher", false); }; Note("Press both buttons together. If one is set to –, the other one is enough. Names: Touch controller.");
            foreach (string o in Bind.Switch) { string[] p = o.Split('|'); Pair(p[2], "Combo" + p[0], "none", "Combo" + p[0] + "2", "none", "The controller vibrates briefly after switching. The game does not receive these buttons.", Bind.Combo, Bind.Combo); Full(); }
            Note("Gamepad buttons: the game receives the button as long as the combination is held.");
            for (int n = 1; n < Bind.Pad.Length; n++) { string[] p = Bind.Pad[n].Split('|'); Pair(p[1], "ComboPad" + p[0], "none", "ComboPad" + p[0] + "2", "none", "Held together, the game receives this gamepad button instead of the two buttons.", Bind.Combo, Bind.Combo); Full(); } cond = null;
            // the title bar of the menu in the game
            Button("Re-Center", "Resets view direction and position.");
            Button("Recalibrate", "Finds the character again, relearns walking and remeasures aiming. After changing key bindings or the mouse sensitivity, or when First Person View sits on the wrong character.");
            Button("Quit Game", "Unsaved progress is lost.");
            foot = true; Section("System");
            Toggle("Keep Game in Foreground", "KeepFront", "0", "Brings the game window back to the front when another window takes the focus. For games that only take input while in front.");
            Toggle("Freeze Game", "PauseInMenu", "1", "Pauses the game while this menu is open. Turn off for online games.");
            Button("Reset to Defaults", "Discards all menu settings for this game."); foot = false;
        }
    }
}
