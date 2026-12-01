using EmulatorLauncher.Common;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.Common.Joysticks;
using EmulatorLauncher.PadToKeyboard;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace EmulatorLauncher
{
    partial class KeishoGenerator
    {
        // Controller positions (yml keys) to SDL_GamepadButton values read by Keisho.
        // Triggers are "100 + SDL_GamepadAxis": the trigger pulled past half travel (LeftTrigger axis 4, RightTrigger axis 5).
        private static readonly Dictionary<string, int> _sdlPadButtons = new Dictionary<string, int>(StringComparer.InvariantCultureIgnoreCase)
        {
            { "south", 0 }, { "east", 1 }, { "west", 2 }, { "north", 3 }, { "select", 4 }, { "start", 6 },
            { "l3", 7 }, { "r3", 8 }, { "l1", 9 }, { "r1", 10 },
            { "up", 11 }, { "down", 12 }, { "left", 13 }, { "right", 14 },
            { "l2", 104 }, { "r2", 105 }
        };

        // yml values to Keisho pad roles (config.cpp, kPadRoleNames), in the emulator order
        private static readonly Dictionary<string, string> _keishoPadRoles = new Dictionary<string, string>(StringComparer.InvariantCultureIgnoreCase)
        {
            { "Button1", "button1" }, { "Button2", "button2" }, { "Button3", "button3" }, { "Button4", "button4" },
            { "Up", "up" }, { "Down", "down" }, { "Left", "left" }, { "Right", "right" },
            { "Start", "start" }, { "Coin", "coin" }, { "GearUp", "gear_up" }, { "GearDown", "gear_down" }
        };

        // Analog roles (config.cpp, kPadAxisNames): -1 keeps the Keisho default (aim/steering on the left stick,
        // accelerator on the right trigger, brake on the left trigger, Virtual On right lever on the right stick)
        private static readonly string[] _keishoAxisRoles = new string[] { "aim_x", "aim_y", "accel", "brake", "lever_x", "lever_y" };

        static readonly string[] mappingPaths =
        {
            "{userpath}\\inputmapping\\keisho.yml",
            "{systempath}\\resources\\inputmapping\\keisho.yml"
        };

        /// <summary>
        /// Keisho reads the gamepads through SDL3 by position (south/east/west/north...), the player 1 pad is the first one enumerated by SDL3.
        /// The same layout is written for both players in [gamepad], from keisho.yml (see GetButtonMapping).
        /// </summary>
        private void CreateControllerConfiguration(IniFile ini)
        {
            if (SystemConfig.isOptSet("disableautocontrollers") && SystemConfig["disableautocontrollers"] == "1")
            {
                SimpleLogger.Instance.Info("[INFO] Auto controller configuration disabled.");
                return;
            }

            SimpleLogger.Instance.Info("[INFO] Creating controller configuration for Keisho");

            string[] iniSections = { "video", "audio", "paths", "wheel", "lightgun", "network", "system", "gamepad", "ROOT" };

            // Per-game layouts saved from the Keisho menu ([<family>] sections) would replace the RetroBat mapping
            foreach (string section in ini.EnumerateSections())
            {
                if (string.IsNullOrEmpty(section) || iniSections.Contains(section))
                    continue;

                ini.ClearSection(section);
            }

            var roles = GetButtonMapping();

            // Assign pad to players
            var pad1 = Controllers.FirstOrDefault(c => c.PlayerIndex == 1);
            var pad2 = Controllers.FirstOrDefault(c => c.PlayerIndex == 2);
            UpdatePadIni(pad1, "pad1_device", ini);
            UpdatePadIni(pad2, "pad2_device", ini);

            for (int player = 1; player <= 2; player++)
            {
                string prefix = "pad" + player + "_";

                foreach (string role in _keishoPadRoles.Values)
                {
                    int button;
                    ini.WriteValue("gamepad", prefix + "button_" + role, roles.TryGetValue(role, out button) ? button.ToString() : "-1");
                }

                foreach (string axis in _keishoAxisRoles)
                {
                    ini.WriteValue("gamepad", prefix + "axis_" + axis, "-1");

                    bool isPedal = axis == "accel" || axis == "brake";
                    if (isPedal || axis == "aim_x" || axis == "aim_y")
                        ini.WriteValue("gamepad", prefix + "axis_" + axis + "_invert", "false");
                    if (isPedal)
                        ini.WriteValue("gamepad", prefix + "axis_" + axis + "_button", "-1");
                }
            }

            BindIniFeatureSlider(ini, "gamepad", "pad_stick_deadzone", "keisho_stickdeadzone", "5");
            BindBoolIniFeatureOn(ini, "gamepad", "pad_rumble", "keisho_pad_rumble", "true", "false");
            BindIniFeatureSlider(ini, "gamepad", "pad_rumble_strength", "keisho_pad_rumble_strength", "60");
            BindBoolIniFeature(ini, "wheel", "wheel_rumble", "keisho_wheel_rumble", "true", "false");
        }

        /// <summary>
        /// Returns the SDL button of each Keisho role.
        /// Directions, Start (start), Coin (select) and the gears (L1 down / R1 up) are always mapped, the yml can change them.
        /// Containers of keisho.yml are searched in this order (the first one found is used) :
        ///   with a CONTROLLER LAYOUT option : <set>_<layout>, <family>_<layout>, default_<layout>
        ///   then : <set>, <family>, default
        /// Without yml file, the RetroBat default (same as the m2emulator fighting games) is used.
        /// </summary>
        private static Dictionary<string, int> GetButtonMapping()
        {
            var roles = new Dictionary<string, int>()
            {
                { "up", 11 }, { "down", 12 }, { "left", 13 }, { "right", 14 },
                { "start", 6 }, { "coin", 4 }, { "gear_up", 10 }, { "gear_down", 9 }
            };

            var physical = LoadYmlButtonMapping();
            if (physical == null)
            {
                physical = new Dictionary<string, List<string>>()
                {
                    { "west", new List<string> { "Button1" } },
                    { "north", new List<string> { "Button2" } },
                    { "south", new List<string> { "Button3" } },
                    { "east", new List<string> { "Button4" } },
                };
            }

            // A role is driven by one button only: the first one listed in the container wins
            var setByYml = new HashSet<string>();

            foreach (var entry in physical)
            {
                int button;
                if (!_sdlPadButtons.TryGetValue(entry.Key, out button))
                    continue;

                foreach (string value in entry.Value)
                {
                    string role;
                    if (!_keishoPadRoles.TryGetValue(value, out role))
                    {
                        SimpleLogger.Instance.Warning("[Keisho] Unknown control '" + value + "' in keisho.yml");
                        continue;
                    }

                    if (setByYml.Contains(role))
                    {
                        SimpleLogger.Instance.Warning("[Keisho] '" + value + "' is mapped twice in keisho.yml, '" + entry.Key + "' is ignored for this control");
                        continue;
                    }

                    roles[role] = button;
                    setByYml.Add(role);
                }
            }

            return roles;
        }

        private static Dictionary<string, List<string>> LoadYmlButtonMapping()
        {
            string ymlFile = Controller.GetSystemYmlMappingFile("keisho", "", "model2", mappingPaths);
            if (string.IsNullOrEmpty(ymlFile))
                return null;

            YmlFile yml;
            try { yml = YmlFile.Load(ymlFile); }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Keisho] Unable to read " + ymlFile + " : " + ex.Message);
                return null;
            }

            if (yml == null)
                return null;

            string controllerLayout = Program.SystemConfig["controller_layout"];
            if (controllerLayout == "classic8")
                controllerLayout = "6alternative";

            var bases = new List<string>();
            if (!string.IsNullOrEmpty(_romSet))
                bases.Add(_romSet);
            if (!string.IsNullOrEmpty(_family))
                bases.Add(_family);
            bases.Add("default");
            bases = bases.Distinct(StringComparer.InvariantCultureIgnoreCase).ToList();

            // An arcade panel layout chosen by the user has priority over the gamepad layout of the game
            var searchNames = new List<string>();
            if (!string.IsNullOrEmpty(controllerLayout))
                searchNames.AddRange(bases.Select(b => b + "_" + controllerLayout));
            searchNames.AddRange(bases);

            foreach (string name in searchNames)
            {
                var container = yml.Elements.FirstOrDefault(e => e.Name == name) as YmlContainer;
                if (container == null)
                    continue;

                var ret = new Dictionary<string, List<string>>(StringComparer.InvariantCultureIgnoreCase);
                foreach (var element in container.Elements.OfType<YmlElement>())
                {
                    if (string.IsNullOrEmpty(element.Name) || string.IsNullOrEmpty(element.Value) || !_sdlPadButtons.ContainsKey(element.Name))
                        continue;

                    // A controller button can drive several controls : "Button1, Coin"
                    ret[element.Name] = element.Value.Split(',').Select(v => v.Trim()).Where(v => v.Length > 0).ToList();
                }

                SimpleLogger.Instance.Info("[Keisho] Button mapping '" + name + "' loaded from " + ymlFile);
                return ret;
            }

            return null;
        }

        /// <summary>
        /// Game family and controller button (SDL) of each Keisho pad role for the running game, used by the generated tattoo.
        /// Null if the game is not launched with Keisho.
        /// </summary>
        public static Dictionary<string, int> GetGameButtons(out string family)
        {
            family = _family;
            return string.IsNullOrEmpty(_family) ? null : GetButtonMapping();
        }

        void UpdatePadIni(Controller pad, string iniKey, IniFile ini)
        {
            string path = GetPadPath(pad);

            if (path != null)
                ini.WriteValue("gamepad", iniKey, path);
            else
                ini.Remove("gamepad", iniKey);
        }

        string GetPadPath(Controller pad)
        {
            if (pad == null)
                return null;

            if (!pad.IsKeyboard)
            {
                string sdlPath = pad.Sdl3Controller?.Path ?? pad.SdlController?.Path.Replace("hid", "HID")
                                                                                .Replace("vid", "VID")
                                                                                .Replace("pid", "PID");
                if (!string.IsNullOrEmpty(sdlPath))
                    return sdlPath;
            }

            // Fallback on DevicePath (with formatting VID/PID/HID)
            return pad.DevicePath?.Replace("hid", "HID")
                                 .Replace("vid", "VID")
                                 .Replace("pid", "PID");
        }

        #region Hotkeys
        private void WriteKeyboardHotkeys(IniFile ini)
        {
            // Escape quits (key_quit): no second exit key
            ini.WriteValue("system", "key_exit", "");

            // RetroBat defaults, the keys sent by the controller hotkeys of es_padtokey.cfg.
            // F1..F5 shift gears on the keyboard in some driving games: the Keisho keys are kept there.
            ini.WriteValue("system", "key_quit", "Escape");
            ini.WriteValue("system", "key_overlay", _keyboardGears ? "F10" : "F1");
            ini.WriteValue("system", "key_fullscreen", "F");
            ini.WriteValue("system", "key_screenshot", "F8");
            ini.WriteValue("system", "key_fps", "");
            ini.WriteValue("system", "key_pause", "P");
            ini.WriteValue("system", "key_quick_save", _keyboardGears ? "F6" : "F2");
            ini.WriteValue("system", "key_quick_load", _keyboardGears ? "F7" : "F4");
            ini.WriteValue("system", "key_fast_forward", "L");
            ini.WriteValue("system", "key_rewind", "Backspace");

            // User keyboard hotkeys from keisho_kb_hotkeys.yml / kb_hotkeys.yml, the controller hotkeys follow them (padToKey.xml)
            if (Hotkeys.GetHotKeysFromFile("keisho", "", out Dictionary<string, HotkeyResult> custoHotkeys) && custoHotkeys.Count > 0)
            {
                foreach (var hotkey in custoHotkeys)
                    ini.WriteValue("system", hotkey.Value.EmulatorKey, hotkey.Value.EmulatorValue);

                _pad2Keyoverride = true;
            }
        }
        #endregion
    }
}