using EmulatorLauncher.Common;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.Libretro;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace EmulatorLauncher
{
    partial class BezelFiles
    {
        #region game controls
        /// <summary>
        /// Action of one physical button of the controller.
        /// </summary>
        class GameControl
        {
            public string Pad { get; set; }        // A, B, X, Y, LB, RB, LT, RT, or Up, Down, Left, Right (d-pad)
            public int Number { get; set; }        // MAME button number, used for the legend order
            public string Label { get; set; }
        }

        // Physical button name of the mapping files -> controller button
        static readonly Dictionary<string, string> physicalToPad = new Dictionary<string, string>()
        {
            { "south", "A" }, { "east", "B" }, { "west", "X" }, { "north", "Y" },
            { "l1", "LB" }, { "r1", "RB" }, { "l2", "LT" }, { "l2trigger", "LT" }, { "r2", "RT" }, { "r2trigger", "RT" }
        };

        // D-pad directions used as buttons (views...)
        static readonly string[] dpadPads = new string[] { "Up", "Down", "Left", "Right" };

        static readonly string[] mameStandalone = new string[] { "mame64", "groovymame" };

        /// <summary>
        /// Controls of the game for MAME standalone, from the game mapping file (inputmapping\mame).
        /// Returns null when RetroBat does not apply a game mapping.
        /// </summary>
        private static List<GameControl> GetMameGameControls(string romName, string layout)
        {
            string mappingFile = Mame64Generator.GetGameMappingFile(romName);
            if (mappingFile == null)
                return null;

            var gameMapping = GameMapping.LoadGameFromXml(mappingFile);
            var gameLayout = gameMapping?.Layouts.FirstOrDefault(l => l.Type == layout) ?? gameMapping?.Layouts.FirstOrDefault(l => l.Type == "default");
            if (gameLayout == null)
                return null;

            var ret = new List<GameControl>();

            foreach (var button in gameLayout.Buttons)
            {
                var m = Regex.Match(button.Type ?? "", @"^P1_BUTTON(\d+)$");
                if (!m.Success || (button.Player != null && button.Player != "1"))
                    continue;

                // First physical button of the mapping ("JOY_west OR JOY_x" -> west)
                string mapping = button.ButtonMappings.Where(b => b.Type == "standard").Select(b => b.Mapping).FirstOrDefault();
                var phys = Regex.Match(mapping ?? "", @"^JOY_([a-z0-9]+)");
                if (!phys.Success || !physicalToPad.TryGetValue(phys.Groups[1].Value, out string pad))
                    continue;

                int number = int.Parse(m.Groups[1].Value);
                string label = string.IsNullOrEmpty(button.Function) || button.Function == button.Type ? "Button " + number : button.Function;

                // Two game buttons on the same controller button (pressed together)
                var existing = ret.FirstOrDefault(c => c.Pad == pad);
                if (existing != null)
                {
                    if (existing.Label != label)
                        existing.Label += " + " + label;
                    continue;
                }

                ret.Add(new GameControl() { Pad = pad, Number = number, Label = label });
            }

            return ret.Count > 0 ? ret.OrderBy(c => c.Number).ToList() : null;
        }

        // lr-mame : RetroArch button of libretro_mame.yml -> controller button, and default remap (RetroPad id)
        static readonly string[][] retroarchButtons = new string[][]
        {
            new[] { "btn_b", "A", "0" }, new[] { "btn_a", "B", "8" }, new[] { "btn_y", "X", "1" }, new[] { "btn_x", "Y", "9" },
            new[] { "btn_l", "LB", "10" }, new[] { "btn_r", "RB", "11" }, new[] { "btn_l2", "LT", "12" }, new[] { "btn_r2", "RT", "13" }
        };

        // lr-mame : RetroPad id -> MAME joystick button
        static readonly Dictionary<string, int> retropadToJoystick = new Dictionary<string, int>()
        {
            { "0", 1 }, { "8", 2 }, { "1", 3 }, { "9", 4 }, { "10", 5 }, { "11", 6 }, { "14", 7 }, { "15", 8 }
        };

        /// <summary>
        /// Controls of the game for lr-mame : libretro_mame.yml remap, lr-mame reference cfg, names from the MAME game mapping file.
        /// Returns null when RetroBat does not apply a game remap.
        /// </summary>
        private static List<GameControl> GetLrMameGameControls(string system, string romName)
        {
            // MAME own profiles, user cfg or other machine : RetroBat remap not applied as is
            if (Program.SystemConfig.getOptBoolean("mame_buttons_profiles") || Program.SystemConfig.getOptBoolean("mame_user_cfg") || !string.IsNullOrEmpty(Program.SystemConfig["altmodel"]))
                return null;

            var remap = LibRetroGenerator.GetMameGameRemap(system, romName);
            var ctrlButtons = LibRetroGenerator.GetMameCtrlButtons(romName);
            var labels = GetMameButtonLabels(romName);
            if (remap == null || ctrlButtons == null || labels == null)
                return null;

            var ret = new List<GameControl>();

            foreach (var button in retroarchButtons)
            {
                if (!remap.TryGetValue(button[0], out string id))
                    id = button[2];

                if (!retropadToJoystick.TryGetValue(id, out int joy))
                    continue;

                // MAME buttons on this joystick button : moved by the cfg, else the button with the same number
                var numbers = ctrlButtons.Where(b => b.Value.Contains(joy)).Select(b => b.Key).ToList();
                if (!ctrlButtons.ContainsKey(joy))
                    numbers.Add(joy);

                numbers = numbers.Where(n => labels.ContainsKey(n)).OrderBy(n => n).ToList();
                if (numbers.Count == 0)
                    continue;

                string label = string.Join(" + ", numbers.Select(n => labels[n]).Distinct());
                ret.Add(new GameControl() { Pad = button[1], Number = numbers[0], Label = label });
            }

            return ret.Count > 0 ? ret.OrderBy(c => c.Number).ToList() : null;
        }

        // mame2003_plus with the RetroPad type : RetroPad id -> MAME button (src/mame2003/mame2003.c), lr-mame ids 14 / 15 are read on 12 / 13
        static readonly Dictionary<string, int> mame2003PlusButtons = new Dictionary<string, int>()
        {
            { "0", 1 }, { "8", 2 }, { "1", 3 }, { "9", 4 }, { "10", 5 }, { "11", 6 }, { "12", 7 }, { "13", 8 }, { "14", 7 }, { "15", 8 }
        };

        /// <summary>
        /// Controls of the game for mame2003_plus : libretro_mame.yml remap (the lr-mame cfg is not applied by this core), names from the MAME game mapping file.
        /// Returns null when the controller types are set or the game has no per-game mapping.
        /// </summary>
        private static List<GameControl> GetMame2003PlusGameControls(string system, string romName)
        {
            if (!string.IsNullOrEmpty(Program.SystemConfig["mame_controller1"]) || !string.IsNullOrEmpty(Program.SystemConfig["mame_controller2"]))
                return null;

            var remap = LibRetroGenerator.GetMame2003PlusGameRemap(system, romName);
            var labels = GetMameButtonLabels(romName);
            if (remap == null || labels == null)
                return null;

            var ret = new List<GameControl>();

            foreach (var button in retroarchButtons)
            {
                if (!remap.TryGetValue(button[0], out string id))
                    id = button[2];

                if (mame2003PlusButtons.TryGetValue(id, out int number) && labels.TryGetValue(number, out string label))
                    AddControl(ret, button[1], number, label);
            }

            return ret.Count > 0 ? ret.OrderBy(c => c.Number).ToList() : null;
        }

        /// <summary>
        /// Buttons of the game from the MAME game mapping file : number -> action name ("Button n" if none).
        /// </summary>
        private static Dictionary<int, string> GetMameButtonLabels(string romName)
        {
            string mappingFile = Mame64Generator.GetGameMappingFile(romName);
            if (mappingFile == null)
                return null;

            var ret = new Dictionary<int, string>();

            var gameMapping = GameMapping.LoadGameFromXml(mappingFile);
            foreach (var button in gameMapping?.Layouts.SelectMany(l => l.Buttons) ?? Enumerable.Empty<Button>())
            {
                var m = Regex.Match(button.Type ?? "", @"^P1_BUTTON(\d+)$");
                if (!m.Success || (button.Player != null && button.Player != "1"))
                    continue;

                int number = int.Parse(m.Groups[1].Value);
                bool named = !string.IsNullOrEmpty(button.Function) && button.Function != button.Type;

                if (!ret.ContainsKey(number) || (named && ret[number] == "Button " + number))
                    ret[number] = named ? button.Function : "Button " + number;
            }

            return ret.Count > 0 ? ret : null;
        }

        // libretro Beetle Saturn on ST-V : RetroPad id -> ST-V buttons (Saturn pad A, B, C, X, Y, Z = buttons 1 to 6, mednafen/ss/stvio.c)
        static readonly Dictionary<string, int[]> lrStvButtons = new Dictionary<string, int[]>()
        {
            { "0", new[] { 1 } }, { "8", new[] { 2 } }, { "11", new[] { 3 } }, { "1", new[] { 4 } }, { "9", new[] { 5 } }, { "10", new[] { 6 } }
        };

        // Radiant Silvergun : Saturn Z, Y, X and R press button combinations
        static readonly Dictionary<string, int[]> lrStvRsgButtons = new Dictionary<string, int[]>()
        {
            { "0", new[] { 1 } }, { "8", new[] { 2 } }, { "11", new[] { 3 } }, { "10", new[] { 1, 2 } }, { "9", new[] { 1, 3 } }, { "1", new[] { 2, 3 } }, { "13", new[] { 1, 2, 3 } }
        };

        /// <summary>
        /// Controls of the game for libretro Beetle Saturn on ST-V : libretro_mednafen_saturn_segastv.yml remap, names from the MAME game mapping file.
        /// Returns null when the game has no entry of its own.
        /// </summary>
        private static List<GameControl> GetLrStvGameControls(string romName)
        {
            var remap = LibRetroGenerator.GetCoreGameRemap("mednafen_saturn", "segastv", romName);
            var labels = GetMameButtonLabels(romName);
            if (remap == null || labels == null)
                return null;

            var buttons = romName == "rsgun" ? lrStvRsgButtons : lrStvButtons;
            var ret = new List<GameControl>();

            foreach (var button in retroarchButtons)
            {
                if (!remap.TryGetValue(button[0], out string id))
                    id = button[2];

                if (!buttons.TryGetValue(id, out int[] numbers) || !numbers.All(n => labels.ContainsKey(n)))
                    continue;

                // Combinations after the single buttons
                AddControl(ret, button[1], numbers.Sum() + 10 * (numbers.Length - 1), string.Join(" + ", numbers.Select(n => labels[n])));
            }

            return ret.Count > 0 ? ret.OrderBy(c => c.Number).ToList() : null;
        }

        // fbneo.yml : controller button -> tattoo button
        static readonly Dictionary<string, string> fbneoToPad = new Dictionary<string, string>()
        {
            { "a", "A" }, { "b", "B" }, { "x", "X" }, { "y", "Y" },
            { "leftshoulder", "LB" }, { "rightshoulder", "RB" }, { "lefttrigger", "LT" }, { "righttrigger", "RT" }
        };

        // FBNeo standalone also runs consoles : arcade systems only
        static readonly string[] fbneoArcadeSystems = new string[] { "fbneo", "neogeo", "cps1", "cps2", "cps3", "cave", "mame" };

        static readonly Regex fbneoNotAButton = new Regex(@"^(players|noplayer|coin|start|service|test|up|down|left|right|diagnostic|reset|tilt|dip.*|volume.*)( ?\d)?$", RegexOptions.IgnoreCase);

        /// <summary>
        /// Controls of the game for FBNeo standalone, from the fbneo.yml entry of the game (FBNeo input names).
        /// Returns null when the game has no entry of its own.
        /// </summary>
        private static List<GameControl> GetFbneoGameControls(string romName)
        {
            var mapping = FbneoGenerator.GetGameMapping(romName);
            if (mapping == null)
                return null;

            var ret = new List<GameControl>();

            for (int i = 0; i < mapping.Count; i++)
            {
                // Player 1 buttons only, "P1 " prefix removed
                string key = mapping[i].Key;
                if (Regex.IsMatch(key, @"^P[2-9] ") || key.Contains("(Cocktail)"))
                    continue;

                string label = Regex.Replace(key, @"^P1 ", "");
                if (fbneoNotAButton.IsMatch(label))
                    continue;

                string value = mapping[i].Value.StartsWith("noplayer_") ? mapping[i].Value.Substring(9) : mapping[i].Value;
                if (!fbneoToPad.TryGetValue(value, out string pad))
                    continue;

                // Two game buttons on the same controller button (pressed together)
                var existing = ret.FirstOrDefault(c => c.Pad == pad);
                if (existing != null)
                {
                    if (existing.Label != label)
                        existing.Label += " + " + label;
                    continue;
                }

                ret.Add(new GameControl() { Pad = pad, Number = i, Label = label });
            }

            // Same names as the MAME tattoos for the Capcom 6 buttons games
            string[][] capcom = { new[] { "Weak Punch", "Light Punch" }, new[] { "Medium Punch", "Medium Punch" }, new[] { "Strong Punch", "Heavy Punch" },
                                  new[] { "Weak Kick", "Light Kick" }, new[] { "Medium Kick", "Medium Kick" }, new[] { "Strong Kick", "Heavy Kick" } };
            if (capcom.All(c => ret.Any(r => string.Equals(r.Label, c[0], StringComparison.OrdinalIgnoreCase))))
            {
                foreach (var control in ret)
                    control.Label = capcom.Where(c => string.Equals(control.Label, c[0], StringComparison.OrdinalIgnoreCase)).Select(c => c[1]).FirstOrDefault() ?? control.Label;
            }

            return ret.Count > 0 ? ret.OrderBy(c => c.Number).ToList() : null;
        }

        /// <summary>
        /// Controls of the game for Model 2 emulator, from the model2.yml entry of the game (fighting and standard games).
        /// Actions come in the game button order, button names are SDL names like fbneo.yml.
        /// </summary>
        private static List<GameControl> GetModel2GameControls(string romName)
        {
            if (Program.SystemConfig["m2_joystick_autoconfig"] == "template")
                return null;

            var mapping = Model2Generator.GetGameMapping(romName);
            if (mapping == null)
                return null;

            var ret = new List<GameControl>();

            for (int i = 0; i < mapping.Count; i++)
            {
                if (string.IsNullOrEmpty(mapping[i].Value) || !fbneoToPad.TryGetValue(mapping[i].Value.ToLowerInvariant(), out string pad))
                    continue;

                var existing = ret.FirstOrDefault(c => c.Pad == pad);
                if (existing != null)
                {
                    existing.Label += " + " + mapping[i].Key;
                    continue;
                }

                ret.Add(new GameControl() { Pad = pad, Number = i, Label = mapping[i].Key });
            }

            return ret.Count > 0 ? ret : null;
        }

        // Two actions on the same controller button : one legend line "A + B"
        private static void AddControl(List<GameControl> controls, string pad, int number, string label)
        {
            var existing = controls.FirstOrDefault(c => c.Pad == pad);
            if (existing != null)
            {
                if (existing.Label != label)
                    existing.Label += " + " + label;
                return;
            }

            controls.Add(new GameControl() { Pad = pad, Number = number, Label = label });
        }

        // Keisho pad buttons (SDL_GamepadButton, triggers 100 + axis) -> controller button
        static readonly Dictionary<int, string> keishoToPad = new Dictionary<int, string>()
        {
            { 0, "A" }, { 1, "B" }, { 2, "X" }, { 3, "Y" }, { 9, "LB" }, { 10, "RB" }, { 104, "LT" }, { 105, "RT" }
        };

        // keisho_names.yml keys in the legend order : Keisho pad roles, then the pedals (right / left trigger)
        static readonly string[] keishoRoles = new string[] { "button1", "button2", "button3", "button4", "gear_up", "gear_down", "rt", "lt" };

        /// <summary>
        /// Controls of the game for Keisho : buttons of keisho.yml (game family, controller layout), names of keisho_names.yml.
        /// </summary>
        private static List<GameControl> GetKeishoGameControls()
        {
            var buttons = KeishoGenerator.GetGameButtons(out string family);
            var names = GetControlNames("keisho_names.yml", family);
            if (buttons == null || names == null)
                return null;

            var ret = new List<GameControl>();

            for (int i = 0; i < keishoRoles.Length; i++)
            {
                string role = keishoRoles[i];
                if (!names.TryGetValue(role, out string label))
                    continue;

                // Pedals stay on the Keisho default axes (triggers)
                string pad = role == "rt" ? "RT" : role == "lt" ? "LT" : null;
                if (pad == null && (!buttons.TryGetValue(role, out int button) || !keishoToPad.TryGetValue(button, out pad)))
                    continue;

                AddControl(ret, pad, i, label);
            }

            return ret.Count > 0 ? ret : null;
        }

        // libretro SM2 : fixed controls of the core per parent set (src/libretro/input.cpp), in the game button order.
        // RetroPad B / A / Y / X / L / R / L2 / R2 are drawn as A / B / X / Y / LB / RB / LT / RT, d-pad actions last.
        static readonly Dictionary<string, string> lrSm2Controls = new Dictionary<string, string>()
        {
            { "vf2", "B:Punch|A:Kick|X:Guard" },
            { "fvipers", "B:Punch|A:Kick|X:Guard" },
            { "lastbrnx", "B:Punch|A:Kick|X:Guard" },
            { "doa", "X:Hold|B:Punch|A:Kick" },
            { "schamp", "B:Punch|A:Kick|X:Barrier" },
            { "dynamcop", "B:Punch|A:Kick|X:Jump" },
            { "pltkids", "A:Shot|B:Bomb" },
            { "zerogun", "A:Shot|B:Bomb" },
            { "zeroguna", "A:Shot|B:Bomb" },
            { "hpyagu98", "A:Swing|B:Bunt|X:Run" },
            { "dynabb", "A:Swing|B:Bunt" },
            { "dynabb97", "A:Swing|B:Bunt" },
            { "vstriker", "B:Long Pass|X:Shoot|A:Short Pass" },
            { "von", "LT:Left Shot Trigger|LB:Left Dash (Turbo)|RT:Right Shot Trigger|RB:Right Dash (Turbo)" },
            { "daytona", "RT:Accelerator|LT:Brake|RB:Shift Up|LB:Shift Down|X:Neutral|Down:VR1 (Red)|Left:VR2 (Blue)|Right:VR3 (Yellow)|Up:VR4 (Green)" },
            { "srallyc", "RT:Accelerator|LT:Brake|RB:Shift Up|LB:Shift Down|X:Neutral|A:Handbrake|Down:VR1|Up:VR1" },
            { "indy500", "RT:Accelerator|LT:Brake|RB:Shift Up|LB:Shift Down|Up:View 1|Down:View 2" },
            { "overrev", "RT:Accelerator|LT:Brake|RB:Shift Up|LB:Shift Down|Up:View 1|Down:View 2" },
            { "stcc", "RT:Accelerator|LT:Brake|RB:Shift Up|LB:Shift Down|Up:View 1|Down:View 2" },
            { "sgt24h", "RT:Accelerator|LT:Brake|RB:Shift Up|LB:Shift Down|Up:View 1|Down:View 2" },
            { "manxtt", "RT:Accelerator|LT:Brake|RB:Shift Up|LB:Shift Down|Up:Start / VR|Down:Start / VR" },
            { "motoraid", "RT:Accelerator|LT:Brake|B:Punch|RB:Punch|A:Kick|LB:Kick|Up:Start / VR" },
            { "skytargt", "A:Machine Gun|RB:Machine Gun|B:Missile|LB:Missile|Up:View Change" },
            { "desert", "A:Machine Gun|RB:Machine Gun|B:Cannon|LB:Cannon|X:Shift|RT:Accelerator|Down:VR1 (Blue)|Left:VR2 (Green)|Up:VR3 (Red)" },
            { "segawski", "A:Set|LB:Pitch Left|X:Pitch Left|RB:Pitch Right|B:Pitch Right|Up:Select Up|Down:Select Down" },
            { "skisuprg", "X:Select 1|A:Select 2|B:Select 3|LB:Foot Sensor Left|RB:Foot Sensor Right|LT:Inclining Left|RT:Inclining Right|Up:Zoom In|Down:Zoom Out" },
            { "topskatr", "A:Jump Tail|B:Jump Front|LT:Slide Left|RT:Slide Right|Left:Select Left|Right:Select Right" },
            { "waverunr", "RT:Throttle|Up:View" },
            { "vcop", "A:Shot|RB:Shot" },
            { "vcop2", "A:Shot|RB:Shot" },
            { "hotd", "A:Shot|RB:Shot" },
            { "gunblade", "A:Shot|RB:Shot" },
            { "rchase2", "A:Shot|RB:Shot" },
            { "bel", "A:Shot|RB:Shot|B:Missile|LB:Missile" },
        };

        /// <summary>
        /// Controls of the game for the libretro SM2 core : the core places the buttons itself, RetroBat does not remap them.
        /// </summary>
        private static List<GameControl> GetLrSm2GameControls(string romName)
        {
            string controls;
            if (!lrSm2Controls.TryGetValue(romName, out controls) && !lrSm2Controls.TryGetValue(GetSm2Parent(romName) ?? "", out controls))
                return null;

            // Same action on several buttons : one legend line (drawing)
            var ret = new List<GameControl>();
            foreach (string control in controls.Split('|'))
            {
                string[] parts = control.Split(new[] { ':' }, 2);
                ret.Add(new GameControl() { Pad = parts[0], Number = ret.Count, Label = parts[1] });
            }

            return ret;
        }

        /// <summary>
        /// Parent set of a game in the SM2 core database (bios\sm2-emu\games.xml), null if the game has no parent.
        /// </summary>
        private static string GetSm2Parent(string romName)
        {
            string file = Path.Combine(Program.AppConfig.GetFullPath("bios"), "sm2-emu", "games.xml");
            if (!File.Exists(file))
                return null;

            var game = Regex.Match(File.ReadAllText(file), "<game\\s[^>]*\\bname=\"" + Regex.Escape(romName) + "\"[^>]*>");
            var parent = game.Success ? Regex.Match(game.Value, "\\bparent=\"([^\"]+)\"") : Match.Empty;
            return parent.Success ? parent.Groups[1].Value : null;
        }

        // supermodel.yml : controller button of the JOY_ values
        static readonly Dictionary<string, string> supermodelToPad = new Dictionary<string, string>()
        {
            { "JOY_south", "A" }, { "JOY_east", "B" }, { "JOY_west", "X" }, { "JOY_north", "Y" },
            { "JOY_leftshoulder", "LB" }, { "JOY_rightshoulder", "RB" }, { "JOY_lefttrigger", "LT" }, { "JOY_righttrigger", "RT" },
            { "JOY_dpup", "Up" }, { "JOY_dpdown", "Down" }, { "JOY_dpleft", "Left" }, { "JOY_dpright", "Right" }
        };

        static readonly Regex supermodelNotAButton = new Regex(@"^Input(Start|Coin|Service|Test|Joy)", RegexOptions.IgnoreCase);

        // Model 1 / 2 / System 32 games : the fighting inputs of Supermodel are the game buttons 1 to 4
        static readonly string[] supermodelGameButtons = new string[] { "InputPunch", "InputKick", "InputGuard", "InputEscape" };

        /// <summary>
        /// Controls of the game for Supermodel, from the supermodel.yml entry of the game (input names).
        /// Model 1 / 2 games use the game button names of keisho_names.yml, System 32 games those of the MAME mapping file.
        /// </summary>
        private static List<GameControl> GetSupermodelGameControls(string system, string romName)
        {
            var mapping = SupermodelGenerator.GetGameMapping(romName, out string entry);
            if (mapping == null)
                return null;

            bool system32 = system == "system32";

            Dictionary<string, string> names = null;
            if (system32)
                names = GetMameButtonNames(romName);
            else if (system != "model3")
                names = GetControlNames("keisho_names.yml", entry);

            var ret = new List<GameControl>();

            for (int i = 0; i < mapping.Count; i++)
            {
                string key = mapping[i].Key;
                if (supermodelNotAButton.IsMatch(key))
                    continue;

                string label = GetSupermodelLabel(key);

                int gameButton = Array.IndexOf(supermodelGameButtons, key);
                if (gameButton >= 0 && system32)
                {
                    // Unnamed button : its number, not the Supermodel input name
                    if (names == null || !names.TryGetValue("button" + (gameButton + 1), out label))
                        label = "Button " + (gameButton + 1);
                }
                else if (gameButton >= 0 && names != null)
                {
                    if (!names.TryGetValue("button" + (gameButton + 1), out label))
                        continue;
                }

                foreach (string value in mapping[i].Value.Split(','))
                {
                    if (supermodelToPad.TryGetValue(value.Trim(), out string pad))
                        AddControl(ret, pad, i, label);
                }
            }

            return ret.Count > 0 ? ret : null;
        }

        /// <summary>
        /// Player 1 game button names of the MAME mapping file (default layout), keyed button1 to buttonN.
        /// Null when the game has no mapping file or no named button.
        /// </summary>
        private static Dictionary<string, string> GetMameButtonNames(string romName)
        {
            string mappingFile = Mame64Generator.GetGameMappingFile(romName);
            if (mappingFile == null)
                return null;

            var layout = GameMapping.LoadGameFromXml(mappingFile)?.Layouts.FirstOrDefault(l => l.Type == "default");
            if (layout == null)
                return null;

            var ret = new Dictionary<string, string>();
            foreach (var button in layout.Buttons)
            {
                var m = Regex.Match(button.Type ?? "", @"^P1_BUTTON(\d+)$");
                if (m.Success && (button.Player == null || button.Player == "1") && !string.IsNullOrEmpty(button.Function) && button.Function != button.Type)
                    ret["button" + m.Groups[1].Value] = button.Function;
            }

            return ret.Count > 0 ? ret : null;
        }

        /// <summary>
        /// Controls of the game for the libretro Supermodel core : action of each RetroPad id in the control profile of the game
        /// (core Games.xml inputs), moved by the libretro_supermodel.yml remap of the game.
        /// </summary>
        private static List<GameControl> GetLrSupermodelGameControls(string system, string romName)
        {
            var actions = GetLrSupermodelActions(LibRetroGenerator.GetSupermodelGameInputs(romName));
            if (actions == null)
                return null;

            var remap = LibRetroGenerator.GetCoreGameRemap("supermodel", system, romName);
            var ret = new List<GameControl>();

            foreach (var button in retroarchButtons.Concat(retroarchDpad))
            {
                string id = remap != null && remap.TryGetValue(button[0], out string value) ? value : button[2];
                if (actions.TryGetValue(id, out string label))
                    AddControl(ret, button[1], actions.Keys.ToList().IndexOf(id), label);
            }

            return ret.Count > 0 ? ret.OrderBy(c => c.Number).ToList() : null;
        }

        // RetroArch d-pad of the remap files -> tattoo d-pad, and default RetroPad id
        static readonly string[][] retroarchDpad = new string[][]
        {
            new[] { "btn_up", "Up", "4" }, new[] { "btn_down", "Down", "5" }, new[] { "btn_left", "Left", "6" }, new[] { "btn_right", "Right", "7" }
        };

        /// <summary>
        /// libretro Supermodel : RetroPad id -> action, in the game button order (Src/OSD/libretro : LibretroInputProfiles.h, set_input_descriptors).
        /// Null for gun games and unknown control signatures (generic "Button n").
        /// </summary>
        private static Dictionary<string, string> GetLrSupermodelActions(HashSet<string> inputs)
        {
            if (inputs == null)
                return null;

            inputs.Remove("common");
            Func<string[], bool> isProfile = types => inputs.SetEquals(types);

            if (isProfile(new[] { "joystick1", "joystick2", "fighting" }))
                return new Dictionary<string, string>() { { "0", "Punch" }, { "8", "Kick" }, { "1", "Guard" }, { "9", "Escape" } };
            if (isProfile(new[] { "joystick1", "joystick2", "soccer" }))
                return new Dictionary<string, string>() { { "0", "Short Pass" }, { "8", "Long Pass" }, { "1", "Shoot" } };
            if (isProfile(new[] { "joystick1", "spikeout" }))
                return new Dictionary<string, string>() { { "0", "Shift" }, { "8", "Beat" }, { "1", "Charge" }, { "9", "Jump" } };
            if (isProfile(new[] { "analog_joystick" }))
                return new Dictionary<string, string>() { { "0", "Trigger 1" }, { "8", "Event 1" }, { "1", "Trigger 2" }, { "9", "Event 2" } };
            if (isProfile(new[] { "fishing" }))
                return new Dictionary<string, string>() { { "0", "Cast" }, { "8", "Select" }, { "13", "Reel" }, { "12", "Tension" } };
            if (isProfile(new[] { "magtruck" }))
                return new Dictionary<string, string>() { { "0", "Foot Pedal" } };
            if (isProfile(new[] { "ski" }))
                return new Dictionary<string, string>() { { "1", "Select 1" }, { "0", "Select 2" }, { "8", "Select 3" }, { "10", "Pole Left" }, { "11", "Pole Right" } };
            if (isProfile(new[] { "twin_joysticks" }))
                return new Dictionary<string, string>() { { "12", "Left Shot Trigger" }, { "10", "Left Turbo" }, { "13", "Right Shot Trigger" }, { "11", "Right Turbo" } };

            // Driving profiles of the core
            string[][] driving =
            {
                new[] { "vehicle", "shift4", "handbrake", "viewchange" }, new[] { "vehicle", "shift4", "vr4" },
                new[] { "vehicle", "shiftupdown", "harley", "viewchange" }, new[] { "vehicle", "shiftupdown", "viewchange" },
                new[] { "vehicle", "shiftupdown", "vr4" }
            };

            if (!driving.Any(isProfile))
                return null;

            var ret = new Dictionary<string, string>() { { "13", "Accelerator" }, { "12", "Brake" }, { "11", "Shift Up" }, { "10", "Shift Down" } };
            if (inputs.Contains("shift4"))
                ret["1"] = "Neutral";
            if (inputs.Contains("handbrake"))
                ret["0"] = "Handbrake";
            if (inputs.Contains("harley"))
            {
                ret["0"] = "Rear Brake";
                ret["8"] = "Music Select";
            }

            // View buttons on the d-pad
            if (inputs.Contains("vr4"))
            {
                ret["4"] = "VR1 (Red)";
                ret["5"] = "VR2 (Blue)";
                ret["6"] = "VR3 (Yellow)";
                ret["7"] = "VR4 (Green)";
            }
            else if (inputs.Contains("viewchange"))
                ret["4"] = "VR1";

            return ret;
        }

        // odin.yml controller positions -> controller button
        static readonly Dictionary<string, string> odinToPad = new Dictionary<string, string>()
        {
            { "south", "A" }, { "east", "B" }, { "west", "X" }, { "north", "Y" },
            { "l1", "LB" }, { "r1", "RB" }, { "l2", "LT" }, { "r2", "RT" },
            { "up", "Up" }, { "down", "Down" }, { "left", "Left" }, { "right", "Right" }
        };

        static readonly Regex odinNotAButton = new Regex(@"^(coin|service|test|start|volume_up|volume_down)$");

        // Cabinet names the control id does not give (Odin src/odin/host/ui/cabinet_view.cpp), key "<odin.ini section>.<control>"
        static readonly Dictionary<string, string> odinLabels = new Dictionary<string, string>()
        {
            { "pharrier.vr_l", "VR L" }, { "pharrier.vr_r", "VR R" },
            { "von4.pib", "P.I.B." },
            { "gfootbal.button1", "Button A" }, { "gfootbal.button2", "Button B" }, { "gfootbal.button3", "Button C" },
            { "footbpow14.button1", "Dribbling" }, { "footbpow14.button2", "Defense" },
            { "radikalb.view", "View Change" }, { "speedup.view", "View Change" }, { "rollext.view", "View Change" }
        };

        /// <summary>
        /// Controls of the game for Odin, from the odin.yml entry of the game (Odin control ids, player 1).
        /// </summary>
        private static List<GameControl> GetOdinGameControls(string romName)
        {
            var mapping = OdinGenerator.GetGameMapping(romName, out string section);
            if (mapping == null)
                return null;

            var ret = new List<GameControl>();
            int number = 0;

            foreach (var position in mapping)
            {
                if (!odinToPad.TryGetValue(position.Key.ToLowerInvariant(), out string pad))
                    continue;

                foreach (string control in position.Value)
                {
                    // Player 1 controls are written 1p_... for the games with two players
                    string id = control.StartsWith("1p_") ? control.Substring(3) : control;
                    if (odinNotAButton.IsMatch(id))
                        continue;

                    // D-pad direction that only moves the lever
                    if (dpadPads.Contains(pad) && id == pad.ToLowerInvariant())
                        continue;

                    if (!odinLabels.TryGetValue(section + "." + id, out string label))
                        label = string.Join(" ", id.Split('_').Where(w => w.Length > 0).Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)));

                    AddControl(ret, pad, number++, label);
                }
            }

            return ret.Count > 0 ? ret : null;
        }

        // "InputGearShiftUp" -> "Shift Up", "InputShortPass" -> "Short Pass"
        private static string GetSupermodelLabel(string key)
        {
            string name = key.StartsWith("Input") ? key.Substring(5) : key;

            if (name == "GearShiftUp")
                return "Shift Up";
            if (name == "GearShiftDown")
                return "Shift Down";
            if (name == "GearShiftN")
                return "Neutral";
            if (name.StartsWith("GearShift"))
                return "Gear " + name.Substring(9);
            if (name == "HandBrake")
                return "Handbrake";

            // View buttons of the Model 3 driving cabinets
            string[] vrColors = { "Red", "Blue", "Yellow", "Green" };
            var vr = Regex.Match(name, @"^VR([1-4])$");
            if (vr.Success)
                return name + " (" + vrColors[int.Parse(vr.Groups[1].Value) - 1] + ")";

            return Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
        }

        // Flycast button code -> arcade button number (Flycast core/hw/maple : Naomi and Atomiswave tables)
        static readonly Dictionary<string, int> flycastNaomiButtons = new Dictionary<string, int>()
        {
            { "btn_a", 1 }, { "btn_b", 2 }, { "btn_c", 3 }, { "btn_x", 4 }, { "btn_y", 5 }, { "btn_z", 6 }, { "btn_dpad2_left", 7 }, { "btn_dpad2_right", 8 }
        };

        static readonly Dictionary<string, int> flycastAtomiswaveButtons = new Dictionary<string, int>()
        {
            { "btn_a", 1 }, { "btn_b", 2 }, { "btn_c", 3 }, { "btn_x", 4 }, { "btn_y", 5 }, { "btn_z", 5 }
        };

        // Flycast codes named by flycast_names.yml when the game uses them as buttons
        static readonly Dictionary<string, string> flycastOtherInputs = new Dictionary<string, string>()
        {
            { "btn_dpad1_up", "up" }, { "btn_dpad1_down", "down" }, { "btn_dpad1_left", "left" }, { "btn_dpad1_right", "right" },
            { "btn_trigger_right", "rt" }, { "btn_trigger_left", "lt" }
        };

        // flycast_Arcade.yml controller button -> tattoo button, and Flycast arcade mapping without yml entry (Flycast.Controllers)
        static readonly string[][] flycastButtons = new string[][]
        {
            new[] { "south", "A", "btn_a" }, new[] { "east", "B", "btn_b" }, new[] { "west", "X", "btn_c" }, new[] { "north", "Y", "btn_x" },
            new[] { "l1", "LB", "btn_z" }, new[] { "r1", "RB", "btn_y" }, new[] { "l2", "LT", null }, new[] { "r2", "RT", null }
        };

        static readonly string[] flycastArcadeSystems = new string[] { "naomi", "naomi2", "atomiswave" };

        /// <summary>
        /// Controls of the game for Flycast standalone : flycast_Arcade.yml (or Flycast default mapping), names from flycast_names.yml.
        /// Returns null when the game has neither its own mapping nor button names.
        /// </summary>
        private static List<GameControl> GetFlycastGameControls(string system, string romName)
        {
            var names = GetFlycastButtonNames(romName);
            var game = FlycastGenerator.FindArcadeMapping(system, romName);
            bool ownMapping = game != null && !game.Name.StartsWith("default");
            if (!ownMapping && names == null)
                return null;

            var mapping = new Dictionary<string, string>();
            if (game != null)
            {
                foreach (var button in game.Elements.OfType<YmlElement>())
                    mapping[button.Name] = button.Value;
            }
            else
            {
                foreach (var button in flycastButtons.Where(b => b[2] != null))
                    mapping[button[0]] = button[2];
            }

            var arcadeButtons = system == "atomiswave" ? flycastAtomiswaveButtons : flycastNaomiButtons;
            var ret = new List<GameControl>();

            foreach (var button in flycastButtons)
            {
                if (!mapping.TryGetValue(button[0], out string code))
                    continue;

                // Arcade button, or lever direction / analog trigger used as a button (gear shift, accelerator...)
                if (arcadeButtons.TryGetValue(code, out int number))
                    AddFlycastControl(ret, button[1], number.ToString(), names);
                else if (flycastOtherInputs.TryGetValue(code, out string key))
                    AddFlycastControl(ret, button[1], key, names);
            }

            return ret.Count > 0 ? ret.OrderBy(c => c.Number).ToList() : null;
        }

        static readonly List<string> flycastOtherKeys = new List<string>() { "up", "down", "left", "right", "rt", "lt" };

        /// <summary>
        /// Adds a Flycast input : with the game names, only the inputs the game names ; without, arcade buttons as "Button n".
        /// </summary>
        private static void AddFlycastControl(List<GameControl> controls, string pad, string key, Dictionary<string, string> names)
        {
            bool isButton = int.TryParse(key, out int number);

            string label;
            if (names != null)
            {
                if (!names.TryGetValue(key, out label))
                    return;
            }
            else if (isButton)
                label = "Button " + number;
            else
                return;

            controls.Add(new GameControl() { Pad = pad, Number = isButton ? number : 10 + flycastOtherKeys.IndexOf(key), Label = label });
        }

        // libretro Flycast : RetroPad id -> arcade button or lever direction (shell/libretro/libretro.cpp, nao_joymap / aw_joymap)
        static readonly Dictionary<string, string> lrFlycastNaomiInputs = new Dictionary<string, string>()
        {
            { "0", "1" }, { "8", "2" }, { "1", "3" }, { "9", "4" }, { "11", "5" }, { "10", "6" }, { "13", "7" }, { "12", "8" },
            { "4", "up" }, { "5", "down" }, { "6", "left" }, { "7", "right" }
        };

        static readonly Dictionary<string, string> lrFlycastAtomiswaveInputs = new Dictionary<string, string>()
        {
            { "0", "1" }, { "8", "2" }, { "1", "3" }, { "9", "4" }, { "11", "5" },
            { "4", "up" }, { "5", "down" }, { "6", "left" }, { "7", "right" }
        };

        /// <summary>
        /// Controls of the game for libretro Flycast : libretro_flycast_<system>.yml remap (or RetroPad default), names from flycast_names.yml.
        /// Returns null when the game has neither its own remap nor button names.
        /// </summary>
        private static List<GameControl> GetLrFlycastGameControls(string system, string romName)
        {
            var names = GetFlycastButtonNames(romName);
            var remap = LibRetroGenerator.GetCoreGameRemap("flycast", system, romName);
            if (remap == null && names == null)
                return null;

            var inputs = system == "atomiswave" ? lrFlycastAtomiswaveInputs : lrFlycastNaomiInputs;
            var ret = new List<GameControl>();

            foreach (var button in retroarchButtons)
            {
                string id = remap != null && remap.TryGetValue(button[0], out string value) ? value : button[2];

                // R2 / L2 drive the analog triggers when the game has some (accelerator, brake...)
                if (id == "13" && names != null && names.ContainsKey("rt"))
                    AddFlycastControl(ret, button[1], "rt", names);
                else if (id == "12" && names != null && names.ContainsKey("lt"))
                    AddFlycastControl(ret, button[1], "lt", names);
                else if (inputs.TryGetValue(id, out string key))
                    AddFlycastControl(ret, button[1], key, names);
            }

            return ret.Count > 0 ? ret.OrderBy(c => c.Number).ToList() : null;
        }

        /// <summary>
        /// Arcade button names of a Naomi / Atomiswave game (flycast_names.yml, user folder first) : number -> name. Null if none.
        /// </summary>
        private static Dictionary<string, string> GetFlycastButtonNames(string romName)
        {
            return GetControlNames("flycast_names.yml", romName);
        }

        /// <summary>
        /// Control names of a game in a names file of inputmapping (user folder first) : key -> name. Null if none.
        /// </summary>
        private static Dictionary<string, string> GetControlNames(string fileName, string game)
        {
            if (string.IsNullOrEmpty(game))
                return null;

            foreach (string folder in new string[] { "user", Path.Combine("system", "resources") })
            {
                string file = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), folder, "inputmapping", fileName);
                if (!File.Exists(file))
                    continue;

                var entry = YmlFile.Load(file).Elements.FirstOrDefault(e => e.Name == game) as YmlContainer;
                return entry?.Elements.OfType<YmlElement>().ToDictionary(e => e.Name, e => e.Value);
            }

            return null;
        }

        static readonly string[] lcdSystems = new string[] { "gw", "gameandwatch", "lcdgames" };

        static string _generatedTattoo;

        /// <summary>
        /// Tattoo drawn from the game controls (MAME, lr-mame, mame2003_plus, FBNeo, libretro Beetle Saturn ST-V, Flycast, Model 2, Keisho, libretro SM2, Supermodel, their libretro cores and Odin).
        /// Generated once per launch in the temp folder.
        /// </summary>
        /// <returns> Path to the generated tattoo, null if the game has no known controls. </returns>
        private static string GetGeneratedTattoo()
        {
            if (_generatedTattoo != null)
                return _generatedTattoo == "" ? null : _generatedTattoo;

            _generatedTattoo = "";

            try
            {
                string system = Program.SystemConfig["system"];
                string emulator = Program.SystemConfig["emulator"];
                string core = Program.SystemConfig["core"];
                string rom = Program.SystemConfig["rom"];
                bool lrMame = emulator == "libretro" && core == "mame";
                bool lrMame2003Plus = emulator == "libretro" && core == "mame2003_plus";
                bool lrStv = emulator == "libretro" && core == "mednafen_saturn" && system == "segastv";
                bool fbneo = emulator == "fbneo" && fbneoArcadeSystems.Contains(system);
                bool flycast = emulator == "flycast" && flycastArcadeSystems.Contains(system);
                bool lrFlycast = emulator == "libretro" && core == "flycast" && flycastArcadeSystems.Contains(system);
                bool model2 = emulator == "m2emulator" || emulator == "model2";
                bool keisho = emulator == "keisho";
                bool lrSm2 = emulator == "libretro" && core == "sm2";
                bool supermodel = emulator == "supermodel";
                bool lrSupermodel = emulator == "libretro" && core == "supermodel";
                bool odin = emulator == "odin";
                bool mame = lrMame || mameStandalone.Contains(emulator);
                bool otherArcade = fbneo || flycast || lrFlycast || model2 || keisho || lrSm2 || supermodel || lrSupermodel || odin || lrMame2003Plus || lrStv;
                if (string.IsNullOrEmpty(rom) || (!mame && !otherArcade))
                    return null;

                // Arcade games only (machine named after the rom, except LCD games) : MESS systems keep their system tattoo
                var messSystem = otherArcade ? null : MessSystem.GetMessSystem(system, lrMame ? Program.SystemConfig["subcore"] : core);
                if (messSystem != null && (messSystem.MachineName != "%romname%" || lcdSystems.Contains(messSystem.Name)))
                    return null;

                // Light gun games and wheels use their own mapping
                if (Program.SystemConfig.getOptBoolean("use_guns") && Environment.GetCommandLineArgs().Any(a => a == "-lightgun"))
                    return null;

                if (Program.SystemConfig.getOptBoolean("use_wheel"))
                    return null;

                // No layout chosen : controller view, otherwise arcade stick view of the layout (the SM2 core has no layout)
                string layout = Program.SystemConfig["controller_layout"];
                bool stick = !string.IsNullOrEmpty(layout) && layout != "default" && !lrSm2;

                string romName = Path.GetFileNameWithoutExtension(rom);
                List<GameControl> controls;
                if (fbneo)
                    controls = GetFbneoGameControls(romName);
                else if (flycast)
                    controls = GetFlycastGameControls(system, romName);
                else if (lrFlycast)
                    controls = GetLrFlycastGameControls(system, romName);
                else if (model2)
                    controls = GetModel2GameControls(romName);
                else if (keisho)
                    controls = GetKeishoGameControls();
                else if (lrSm2)
                    controls = GetLrSm2GameControls(romName);
                else if (supermodel)
                    controls = GetSupermodelGameControls(system, romName);
                else if (lrSupermodel)
                    controls = GetLrSupermodelGameControls(system, romName);
                else if (odin)
                    controls = GetOdinGameControls(romName);
                else if (lrMame)
                    controls = GetLrMameGameControls(system, romName);
                else if (lrMame2003Plus)
                    controls = GetMame2003PlusGameControls(system, romName);
                else if (lrStv)
                    controls = GetLrStvGameControls(romName);
                else
                    controls = GetMameGameControls(romName, Mame64Generator.GetControllerLayout());
                // Arcade stick : the lever is the d-pad, its actions are not drawn
                if (controls != null && stick)
                    controls = controls.Where(c => !dpadPads.Contains(c.Pad)).ToList();

                if (controls == null || controls.Count == 0)
                    return null;

                string file = Path.Combine(Path.GetTempPath(), "emulatorlauncher_tattoo.png");
                using (var image = DrawControlsTattoo(controls, stick ? layout : null))
                    image.Save(file, ImageFormat.Png);

                SimpleLogger.Instance.Info("[GENERATOR] Tattoo generated from game controls (" + (stick ? "arcade stick" : "controller") + ").");
                _generatedTattoo = file;
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[GENERATOR] Unable to generate game tattoo: " + ex.Message);
            }

            return _generatedTattoo == "" ? null : _generatedTattoo;
        }
        #endregion

        #region drawing
        // Same size and look as the tattoos of system\tattoos\default
        const int TattooWidth = 450;
        const int TattooHeight = 540;
        static readonly Color tattooFill = Color.FromArgb(255, 218, 185);
        static readonly Color tattooInk = Color.Black;
        static readonly Color tattooUnused = Color.FromArgb(150, 150, 150);

        /// <summary>
        /// Draws a 450x540 tattoo : controller or arcade stick picture, then one legend line per used button.
        /// Buttons are numbered (legend order) : the position matches every controller, whatever its button names.
        /// </summary>
        private static Bitmap DrawControlsTattoo(List<GameControl> controls, string stickLayout)
        {
            var bmp = new Bitmap(TattooWidth, TattooHeight, PixelFormat.Format32bppArgb);
            bmp.SetResolution(192, 192);

            using (var g = Graphics.FromImage(bmp))
            {
                g.PageUnit = GraphicsUnit.Pixel;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                // Same action on several buttons : same number, one legend line
                var legend = new List<string>();
                var numbers = new Dictionary<string, string>();
                foreach (var control in controls)
                {
                    if (!legend.Contains(control.Label))
                        legend.Add(control.Label);

                    numbers[control.Pad] = (legend.IndexOf(control.Label) + 1).ToString();
                }

                int top = stickLayout != null ? DrawStick(g, numbers, stickLayout) : DrawPad(g, numbers);

                DrawLegend(g, legend, top + 20);
            }

            return bmp;
        }

        // Arcade stick panels of the RetroBat layouts (top row, bottom row)
        static readonly Dictionary<string, string[][]> stickPanels = new Dictionary<string, string[][]>()
        {
            { "modern8", new[] { new[] { "X", "Y", "RB", "LB" }, new[] { "A", "B", "RT", "LT" } } },
            { "8alternative", new[] { new[] { "X", "Y", "LB", "LT" }, new[] { "A", "B", "RB", "RT" } } },
            { "6alternative", new[] { new[] { "X", "Y", "LB" }, new[] { "A", "B", "RB" } } }
        };

        // Arcade stick : 2 rows of buttons, in the order of the selected layout
        private static int DrawStick(Graphics g, Dictionary<string, string> numbers, string layout)
        {
            using (var pen = new Pen(tattooInk, 4))
            using (var fill = new SolidBrush(tattooFill))
            using (var ball = new SolidBrush(Color.FromArgb(200, 40, 40)))
            {
                g.FillEllipse(fill, 15, 60, 100, 100);
                g.DrawEllipse(pen, 15, 60, 100, 100);
                g.FillEllipse(ball, 45, 90, 40, 40);
                g.DrawEllipse(pen, 45, 90, 40, 40);
            }

            if (layout == "classic8")
                layout = "6alternative";

            if (!stickPanels.TryGetValue(layout, out string[][] panel))
                panel = stickPanels["modern8"];

            // Buttons used outside of the panel (6 buttons layout) : added on the right
            var rows = panel.Select(r => r.ToList()).ToArray();
            foreach (var pad in numbers.Keys.Where(k => !panel.Any(r => r.Contains(k))).ToList())
                rows[rows[0].Count > rows[1].Count ? 1 : 0].Add(pad);

            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < rows[r].Count; c++)
                    DrawButton(g, new Rectangle(137 + c * 76, 34 + r * 82, 62, 62), GetNumber(numbers, rows[r][c]), false);

            return 65 + 82 + 31;
        }

        // Controller : shoulder buttons on top, d-pad and face buttons as on an Xbox controller
        private static int DrawPad(Graphics g, Dictionary<string, string> numbers)
        {
            DrawButton(g, new Rectangle(34, 8, 52, 44), GetNumber(numbers, "LT"), true);
            DrawButton(g, new Rectangle(91, 12, 68, 36), GetNumber(numbers, "LB"), true);
            DrawButton(g, new Rectangle(291, 12, 68, 36), GetNumber(numbers, "RB"), true);
            DrawButton(g, new Rectangle(364, 8, 52, 44), GetNumber(numbers, "RT"), true);

            // D-pad
            using (var pen = new Pen(tattooInk, 4))
            using (var fill = new SolidBrush(tattooFill))
            using (var path = new GraphicsPath())
            {
                int cx = 95, cy = 140, a = 18, l = 52;
                path.AddPolygon(new Point[]
                {
                    new Point(cx - a, cy - l), new Point(cx + a, cy - l), new Point(cx + a, cy - a), new Point(cx + l, cy - a),
                    new Point(cx + l, cy + a), new Point(cx + a, cy + a), new Point(cx + a, cy + l), new Point(cx - a, cy + l),
                    new Point(cx - a, cy + a), new Point(cx - l, cy + a), new Point(cx - l, cy - a), new Point(cx - a, cy - a)
                });
                g.FillPath(fill, path);
                g.DrawPath(pen, path);

                // Number on each d-pad direction used as a button
                var arms = new Dictionary<string, Rectangle>()
                {
                    { "Up", new Rectangle(cx - a, cy - l, 2 * a, l - a) }, { "Down", new Rectangle(cx - a, cy + a, 2 * a, l - a) },
                    { "Left", new Rectangle(cx - l, cy - a, l - a, 2 * a) }, { "Right", new Rectangle(cx + a, cy - a, l - a, 2 * a) }
                };

                foreach (var arm in arms)
                {
                    string number = GetNumber(numbers, arm.Key);
                    if (number != null)
                        DrawText(g, number, arm.Value, 26, false);
                }
            }

            DrawButton(g, new Rectangle(314, 64, 52, 52), GetNumber(numbers, "Y"), false);
            DrawButton(g, new Rectangle(259, 114, 52, 52), GetNumber(numbers, "X"), false);
            DrawButton(g, new Rectangle(369, 114, 52, 52), GetNumber(numbers, "B"), false);
            DrawButton(g, new Rectangle(314, 164, 52, 52), GetNumber(numbers, "A"), false);

            return 190 + 26;
        }

        private static string GetNumber(Dictionary<string, string> numbers, string pad)
        {
            return numbers.TryGetValue(pad, out string number) ? number : null;
        }

        // Round button, or rounded rectangle for shoulder buttons. Unused buttons are grey outlines.
        private static void DrawButton(Graphics g, Rectangle rect, string number, bool shoulder)
        {
            using (var path = shoulder ? RoundedRectangle(rect, 10) : new GraphicsPath())
            {
                if (!shoulder)
                    path.AddEllipse(rect);

                if (number == null)
                {
                    using (var pen = new Pen(tattooUnused, 3))
                        g.DrawPath(pen, path);
                    return;
                }

                using (var pen = new Pen(tattooInk, 4))
                using (var fill = new SolidBrush(tattooFill))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }
            }

            DrawText(g, number, rect, 30, false);
        }

        // One line per action : number in a round badge, then the action
        private static void DrawLegend(Graphics g, List<string> legend, int top)
        {
            // More than 9 actions : two columns
            int columns = legend.Count > 9 ? 2 : 1;
            int rows = (legend.Count + columns - 1) / columns;
            int columnWidth = (TattooWidth - 22) / columns;
            int lineHeight = Math.Min(46, (TattooHeight - top - 5) / Math.Max(1, rows));
            int badge = lineHeight - 6;

            using (var pen = new Pen(tattooInk, 3))
            using (var fill = new SolidBrush(tattooFill))
            {
                for (int i = 0; i < legend.Count; i++)
                {
                    int x = 22 + (i / rows) * columnWidth;
                    int y = top + (i % rows) * lineHeight;

                    var rect = new Rectangle(x, y + 3, badge, badge);
                    g.FillEllipse(fill, rect);
                    g.DrawEllipse(pen, rect);

                    DrawText(g, (i + 1).ToString(), rect, Math.Min(26, lineHeight - 16), false);
                    DrawText(g, legend[i], new Rectangle(x + 12 + badge, y, columnWidth - (columns > 1 ? 27 : 17) - badge, lineHeight), Math.Min(30, lineHeight - 12), true);
                }
            }
        }

        /// <summary>
        /// Bold text, black on the buttons or white with a black outline in the legend.
        /// The font size is reduced until the text fits, then the text is shortened.
        /// </summary>
        private static void DrawText(Graphics g, string text, Rectangle rect, int size, bool legend)
        {
            const int minSize = 18;

            using (var family = GetTattooFont())
            using (var format = new StringFormat() { Alignment = legend ? StringAlignment.Near : StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.None, FormatFlags = StringFormatFlags.NoWrap })
            {
                while (size > minSize && TextWidth(g, family, text, size) > rect.Width)
                    size--;

                while (text.Length > 4 && TextWidth(g, family, text, size) > rect.Width)
                    text = text.Substring(0, text.Length - 2).TrimEnd() + "…";

                using (var path = new GraphicsPath())
                {
                    path.AddString(text, family, (int)FontStyle.Bold, size, rect, format);

                    if (legend)
                    {
                        using (var outline = new Pen(tattooInk, 5) { LineJoin = LineJoin.Round })
                            g.DrawPath(outline, path);
                        g.FillPath(Brushes.White, path);
                    }
                    else
                        g.FillPath(Brushes.Black, path);
                }
            }
        }

        private static float TextWidth(Graphics g, FontFamily family, string text, int size)
        {
            using (var path = new GraphicsPath())
            {
                path.AddString(text, family, (int)FontStyle.Bold, size, Point.Empty, StringFormat.GenericTypographic);
                return path.GetBounds().Width;
            }
        }

        private static FontFamily GetTattooFont()
        {
            try { return new FontFamily("Arial"); }
            catch { return new FontFamily(GenericFontFamilies.SansSerif); }
        }

        private static GraphicsPath RoundedRectangle(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
        #endregion
    }
}