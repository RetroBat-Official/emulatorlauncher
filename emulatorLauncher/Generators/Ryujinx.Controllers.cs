using EmulatorLauncher.Common;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.Joysticks;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using static EmulatorLauncher.PadToKeyboard.SendKey;

namespace EmulatorLauncher
{
    partial class RyujinxGenerator : Generator
    {
        /// <summary>
        /// cf. https://github.com/Ryujinx/Ryujinx/blob/master/src/Ryujinx.SDL2.Common/SDL2Driver.cs#L56
        /// </summary>
        private void UpdateSdlControllersWithHints()
        {
            if (Program.Controllers.Count(c => !c.IsKeyboard) == 0)
                return;

            var hints = new List<string>
            {
                "SDL_JOYSTICK_RAWINPUT = 1",
                "SDL_JOYSTICK_HIDAPI_SWITCH_HOME_LED = 0",
                "SDL_JOYSTICK_HIDAPI_JOY_CONS = 1",
                "SDL_JOYSTICK_HIDAPI_COMBINE_JOY_CONS = 1"
            };

            if (SystemConfig.getOptBoolean("ps_controller_enhanced"))
            {
                hints.Add("SDL_JOYSTICK_HIDAPI_PS4_RUMBLE = 1");
                hints.Add("SDL_JOYSTICK_HIDAPI_PS5_RUMBLE = 1");
            }

            SdlGameController.ReloadWithHints(string.Join(",", hints));
            Program.Controllers.ForEach(c => c.ResetSdlController());
        }

        private void CreateControllerConfiguration(dynamic json)
        {
            if (Program.SystemConfig.isOptSet("disableautocontrollers") && Program.SystemConfig["disableautocontrollers"] == "1")
            {
                SimpleLogger.Instance.Info("[INFO] Auto controller configuration disabled.");
                return;
            }

            try
            {
                Environment.SetEnvironmentVariable("SDL_JOYSTICK_RAWINPUT", "1", EnvironmentVariableTarget.Process);
            }
            catch { }

            SimpleLogger.Instance.Info("[INFO] Creating controller configuration for Ryujinx");

            UpdateSdlControllersWithHints();

            //clear existing input_config section to avoid the same controller mapped to different players because of past mapping
            json.input_config = new Newtonsoft.Json.Linq.JArray();

            //create new input_config section
            List<object> input_configs = new List<object>();
            List<object> player_input_assignments = new List<object>();

            int maxPad = 8;
            if (SystemConfig.isOptSet("ryujinx_maxcontrollers") && !string.IsNullOrEmpty(SystemConfig["ryujinx_maxcontrollers"]))
                maxPad = SystemConfig["ryujinx_maxcontrollers"].ToInteger();

            //loop controllers
            
            foreach (var controller in this.Controllers.OrderBy(i => i.PlayerIndex).Take(maxPad))
                ConfigureInput(json, controller, input_configs, player_input_assignments);

            json.input_config = JArray.FromObject(input_configs);
            json.player_input_assignments = JArray.FromObject(player_input_assignments);


            //json["player_input_assignments"] = new JArray();
            json["allow_duplicate_device_assignment"] = false;
        }

        /// <summary>
        /// Configure Input routing between gamepad and keyboard
        /// </summary>
        /// <param name="json"></param>
        /// <param name="c"></param>
        /// <param name="input_configs"></param>
        private void ConfigureInput(dynamic json, Controller c, List<object> input_configs, List<object> player_input_assignments)
        {
            if (c == null || c.Config == null)
                return;

            if (c.IsKeyboard)
                ConfigureKeyboard(json, c.Config, input_configs);
            else
                ConfigureJoystick(json, c, c.PlayerIndex, input_configs, player_input_assignments);
        }

        /// <summary>
        /// Keyboard
        /// </summary>
        /// <param name="json"></param>
        /// <param name="keyboard"></param>
        /// <param name="input_configs"></param>
        private void ConfigureKeyboard(dynamic json, InputConfig keyboard, List<object> input_configs)
        {
            if (keyboard == null)
                return;

            string playerType = "ProController";

            if (SystemConfig.isOptSet("ryujinx_padtype1") && !string.IsNullOrEmpty(SystemConfig["ryujinx_padtype1"]))
                playerType = SystemConfig["ryujinx_padtype1"];

            bool handheld = playerType == "Handheld";

            var newInputConfig = new Dictionary<string, object>();

            newInputConfig["left_joycon_stick"] = new
            {
                stick_up = WriteKeyboardMapping(keyboard, InputKey.leftanalogup),
                stick_down = WriteKeyboardMapping(keyboard, InputKey.leftanalogdown),
                stick_left = WriteKeyboardMapping(keyboard, InputKey.leftanalogleft),
                stick_right = WriteKeyboardMapping(keyboard, InputKey.leftanalogright),
                stick_button = WriteKeyboardMapping(keyboard, InputKey.r3),
            };

            newInputConfig["right_joycon_stick"] = new
            {
                stick_up = WriteKeyboardMapping(keyboard, InputKey.rightanalogup),
                stick_down = WriteKeyboardMapping(keyboard, InputKey.rightanalogdown),
                stick_left = WriteKeyboardMapping(keyboard, InputKey.rightanalogleft),
                stick_right = WriteKeyboardMapping(keyboard, InputKey.rightanalogright),
                stick_button = WriteKeyboardMapping(keyboard, InputKey.l3),
            };

            if (playerType == "JoyconLeft")
            {
                newInputConfig["left_joycon"] = new
                {
                    button_minus = WriteKeyboardMapping(keyboard, InputKey.select),
                    button_l = "Unbound",
                    button_zl = "Unbound",
                    button_sl = WriteKeyboardMapping(keyboard, InputKey.pageup),
                    button_sr = WriteKeyboardMapping(keyboard, InputKey.pagedown),
                    dpad_up = WriteKeyboardMapping(keyboard, InputKey.up),
                    dpad_down = WriteKeyboardMapping(keyboard, InputKey.down),
                    dpad_left = WriteKeyboardMapping(keyboard, InputKey.left),
                    dpad_right = WriteKeyboardMapping(keyboard, InputKey.right),
                };
            }

            else
            {
                newInputConfig["left_joycon"] = new
                {
                    button_minus = WriteKeyboardMapping(keyboard, InputKey.select),
                    button_l = WriteKeyboardMapping(keyboard, InputKey.pageup),
                    button_zl = WriteKeyboardMapping(keyboard, InputKey.l2),
                    button_sl = "Unbound",
                    button_sr = "Unbound",
                    dpad_up = WriteKeyboardMapping(keyboard, InputKey.up),
                    dpad_down = WriteKeyboardMapping(keyboard, InputKey.down),
                    dpad_left = WriteKeyboardMapping(keyboard, InputKey.left),
                    dpad_right = WriteKeyboardMapping(keyboard, InputKey.right),
                };
            }

            if (playerType == "JoyconRight")
            {
                newInputConfig["right_joycon"] = new
                {
                    button_plus = WriteKeyboardMapping(keyboard, InputKey.start),
                    button_r = "Unbound",
                    button_zr = "Unbound",
                    button_sl = WriteKeyboardMapping(keyboard, InputKey.pageup),
                    button_sr = WriteKeyboardMapping(keyboard, InputKey.pagedown),
                    button_x = WriteKeyboardMapping(keyboard, InputKey.x),
                    button_b = WriteKeyboardMapping(keyboard, InputKey.b),
                    button_y = WriteKeyboardMapping(keyboard, InputKey.y),
                    button_a = WriteKeyboardMapping(keyboard, InputKey.a),
                };
            }

            else
            {
                newInputConfig["right_joycon"] = new
                {
                    button_plus = WriteKeyboardMapping(keyboard, InputKey.start),
                    button_r = WriteKeyboardMapping(keyboard, InputKey.pagedown),
                    button_zr = WriteKeyboardMapping(keyboard, InputKey.r2),
                    button_sl = "Unbound",
                    button_sr = "Unbound",
                    button_x = WriteKeyboardMapping(keyboard, InputKey.x),
                    button_b = WriteKeyboardMapping(keyboard, InputKey.b),
                    button_y = WriteKeyboardMapping(keyboard, InputKey.y),
                    button_a = WriteKeyboardMapping(keyboard, InputKey.a),
                };
            }

            newInputConfig["version"] = 1;
            newInputConfig["backend"] = "WindowKeyboard";
            newInputConfig["id"] = "0";
            newInputConfig["controller_type"] = playerType;
            newInputConfig["player_index"] = handheld ? "Handheld" : "Player1";
            newInputConfig["enable_dynamic_gamepad_swap"] = false;

            input_configs.Add(Newtonsoft.Json.Linq.JObject.FromObject(newInputConfig));
        }

        /// <summary>
        /// Gamepad configuration
        /// </summary>
        /// <param name="json"></param>
        /// <param name="c"></param>
        /// <param name="playerIndex"></param>
        /// <param name="input_configs"></param>
        /// <param name="player_input_assignments"></param>
        private void ConfigureJoystick(dynamic json, Controller c, int playerIndex, List<object> input_configs, List<object> player_input_assignments)
        {
            if (c == null)
                return;

            InputConfig joy = c.Config;
            if (joy == null)
                return;

            string playerType = "ProController";
            string padType = "ryujinx_padtype" + playerIndex.ToString();
            bool invertButtons = Program.SystemConfig.getOptBoolean("ryujinx_gamepadbuttons") || c.VendorID == USB_VENDOR.NINTENDO;

            if (SystemConfig.isOptSet(padType) && !string.IsNullOrEmpty(SystemConfig[padType]))
                playerType = SystemConfig[padType];

            bool handheld = playerType == "Handheld";

            // Define tech (SDL or XInput)
            string tech = c.IsXInputDevice ? "XInput" : "SDL";

            Sdl3GameController sdl3Controller = c.Sdl3Controller;

            bool joyconPair = joy.DeviceName.Contains("Joy-Con") && joy.DeviceName.Contains("L/R");

            // Get controller index (index is equal to 0 and ++ for each repeated guid)
            int index = 0;
            var same_pad = this.Controllers.Where(i => i.Config != null && i.Guid == c.Guid && !i.IsKeyboard).OrderBy(j => j.DeviceIndex).ToList();
            if (same_pad.Count > 1)
                index = same_pad.IndexOf(c);

            //Build input_config section
            var newInputConfig = new Dictionary<string, object>();
            //var newInputAssignment = new Dictionary<string, object>();

            //left joycon section
            newInputConfig["left_joycon_stick"] = new
            {
                joystick = "Left",
                invert_stick_x = false,
                invert_stick_y = false,
                rotate90_cw = false,
                stick_button = "LeftStick",
            };

            //right joycon section
            newInputConfig["right_joycon_stick"] = new
            {
                joystick = "Right",
                invert_stick_x = false,
                invert_stick_y = false,
                rotate90_cw = false,
                stick_button = "RightStick",
            };

            double deadzone = 0.15;

            // Deadzone in % (0-50), older values were saved as a fraction (0-0.5)
            if (SystemConfig.isOptSet("ryujinx_deadzone") && !string.IsNullOrEmpty(SystemConfig["ryujinx_deadzone"]))
            {
                deadzone = SystemConfig["ryujinx_deadzone"].ToDouble();
                if (deadzone > 1)
                    deadzone /= 100;
            }

            newInputConfig["deadzone_left"] = deadzone;
            newInputConfig["deadzone_right"] = deadzone;
            newInputConfig["range_left"] = 1;
            newInputConfig["range_right"] = 1;
            newInputConfig["trigger_threshold"] = 0.5;

            //motion - can be enabled in features
            if (Program.SystemConfig.isOptSet("ryujinx_enable_motion") && Program.SystemConfig["ryujinx_enable_motion"] == "GamepadDriver")
            {
                newInputConfig["motion"] = new
                {
                    motion_backend = "GamepadDriver",
                    sensitivity = 100,
                    gyro_deadzone = 1,
                    enable_motion = true,
                };
            }
            else if (Program.SystemConfig.isOptSet("ryujinx_enable_motion") && Program.SystemConfig["ryujinx_enable_motion"].StartsWith("CemuHook"))
            {
                string dsuServer = "127.0.0.1";
                int dsuPort = 26760;

                if (Program.SystemConfig.isOptSet("ryujinx_dsu") && !string.IsNullOrEmpty(Program.SystemConfig["ryujinx_dsu"]))
                {
                    string[] dsu = Program.SystemConfig["ryujinx_dsu"].Split(':');
                    dsuServer = dsu[0];
                    if (dsu.Length > 1)
                        dsuPort = dsu[1].ToInteger();
                }

                newInputConfig["motion"] = new
                {
                    slot = 0,
                    alt_slot = 0,
                    mirror_input = Program.SystemConfig["ryujinx_enable_motion"].EndsWith("mirror") ? true : false,
                    dsu_server_host = dsuServer,
                    dsu_server_port = dsuPort,
                    motion_backend = "CemuHook",
                    sensitivity = 100,
                    gyro_deadzone = 1,
                    enable_motion = true,
                };
            }
            else
            {
                newInputConfig["motion"] = new
                {
                    motion_backend = "GamepadDriver",
                    sensitivity = 100,
                    gyro_deadzone = 1,
                    enable_motion = false,
                };
            }

            if (Program.SystemConfig.getOptBoolean("ryujinx_enable_rumble"))
            {
                newInputConfig["rumble"] = new
                {
                    strong_rumble = 1,
                    weak_rumble = 1,
                    enable_rumble = true,
                    use_hdrumble = false,
                };
            }
            else
            {
                newInputConfig["rumble"] = new
                {
                    strong_rumble = 1,
                    weak_rumble = 1,
                    enable_rumble = false,
                    use_hdrumble = false,
                };
            }

            //leds
            newInputConfig["led"] = new
            {
                enable_led = false,
                turn_off_led = false,
                use_rainbow = false,
                led_color = 0,
            };

            //left joycon buttons mapping
            if (playerType == "JoyconLeft")
            {
                newInputConfig["left_joycon"] = new
                {
                    button_minus = "Back",
                    button_l = "Unbound",
                    button_zl = "Unbound",
                    button_sl = joyconPair ? "SingleLeftTrigger0" : "LeftShoulder",
                    button_sr = joyconPair ? "SingleRightTrigger0" : "RightShoulder",
                    dpad_up = "DpadUp",
                    dpad_down = "DpadDown",
                    dpad_left = "DpadLeft",
                    dpad_right = "DpadRight",
                };
            }
            else
            {
                newInputConfig["left_joycon"] = new
                {
                    button_minus = "Back",
                    button_l = "LeftShoulder",
                    button_zl = "LeftTrigger",
                    button_sl = joyconPair ? "SingleLeftTrigger0" : "Unbound",
                    button_sr = joyconPair ? "SingleRightTrigger0" : "Unbound",
                    dpad_up = "DpadUp",
                    dpad_down = "DpadDown",
                    dpad_left = "DpadLeft",
                    dpad_right = "DpadRight",
                };
            }

            //right joycon buttons mapping
            Dictionary<string, object> right_joycon = new Dictionary<string, object>();
            right_joycon["button_plus"] = "Start";

            if (playerType == "JoyconRight")
            {
                right_joycon["button_r"] = "Unbound";
                right_joycon["button_zr"] = "Unbound";
                right_joycon["button_sl"] = joyconPair ? "SingleLeftTrigger1" : "LeftShoulder";
                right_joycon["button_sr"] = joyconPair ? "SingleRightTrigger1" : "RightShoulder";
            }
            else
            {
                right_joycon["button_r"] = "RightShoulder";
                right_joycon["button_zr"] = "RightTrigger";
                right_joycon["button_sl"] = joyconPair ? "SingleLeftTrigger1" : "Unbound";
                right_joycon["button_sr"] = joyconPair ? "SingleRightTrigger1" : "Unbound";
            }

            // Invert button positions for XBOX controllers
            if (invertButtons)
            {
                right_joycon["button_x"] = "X";
                right_joycon["button_b"] = "B";
                right_joycon["button_y"] = "Y";
                right_joycon["button_a"] = "A";
            }
            else
            {
                right_joycon["button_x"] = joyconPair ? "A" : "Y";
                right_joycon["button_b"] = joyconPair ? "Y" : "A";
                right_joycon["button_y"] = joyconPair ? "B" : "X";
                right_joycon["button_a"] = joyconPair ? "X" : "B";
            }

            newInputConfig["right_joycon"] = JObject.FromObject(right_joycon);

            string guid = c.Guid.ToString();
            if (SystemConfig.getOptBoolean("ryujinx_sdlguid") && c.SdlController != null && c.SdlController.Guid != null)
                guid = c.SdlController.Guid.ToString();

            if (string.IsNullOrEmpty(guid) || guid.Length != 32)
            {
                SimpleLogger.Instance.Error("[ERROR] Controller " + c.DevicePath + " : invalid SDL GUID (" + (guid ?? "null") + ").");
                return;
            }

            var newGuid = SdlJoystickGuidManager.FromSdlGuidString(guid);

            if (!c.IsXInputDevice && sdl3Controller != null && sdl3Controller.GuidString != null)
            {
                guid = sdl3Controller.GuidString.Remove(4, 4).Insert(4, "0000");
                newGuid = SdlJoystickGuidManager.FromSdlGuidString(guid);
            }

            string ryuGuidString = newGuid.ToString();

            if (_sdl3 && c.IsXInputDevice && sdl3Controller != null && sdl3Controller.GuidString != null)
                ryuGuidString = "0000" + SdlJoystickGuidManager.FromSdlGuidString(sdl3Controller.GuidString).ToString().Substring(4);

            string overrideGuidPath = Path.Combine(AppConfig.GetFullPath("tools"), "controllerinfo.yml");
            string batPath = Path.Combine(AppConfig.GetFullPath("retrobat"));
            string overrideGuid = SdlJoystickGuid.GetGuidFromFile(overrideGuidPath, c.SdlController, c.Guid, "ryujinx", 0, batPath);
            if (overrideGuid != null)
            {
                SimpleLogger.Instance.Info("[INFO] Controller GUID replaced from yml file : " + overrideGuid);
                ryuGuidString = overrideGuid;
            }

            // SDL3: Ryujinx numbers the gamepads sharing the same id in SDL3 enumeration order
            if (_sdl3 && sdl3Controller != null && overrideGuid == null)
            {
                string sdl3Id = GetRyujinxSdl3Guid(sdl3Controller);
                index = Sdl3GameController.GetControllers().Count(s => s.IsGamepad && s.EnumerationIndex < sdl3Controller.EnumerationIndex && GetRyujinxSdl3Guid(s) == sdl3Id);
            }

            string padName = c.Name != null ? c.Name : null;
            if (c.Sdl3Controller != null && c.Sdl3Controller.Name != null)
                padName = c.Sdl3Controller.Name;
            if (padName != null)
                padName = padName + " (" + index + ")";
            string joyName = joyconPair ? "* Nintendo Switch Joy-Con (L/R) (" + index + ")" : padName ?? null;

            // SDL3: a Joy-Con pair is identified by "<left Joy-Con id>_<right Joy-Con id>"
            string joyconPairId = joyconPair && _sdl3 ? GetRyujinxJoyConPairId(c) : null;

            newInputConfig["version"] = 1;
            newInputConfig["backend"] = _sdl3 ? "GamepadSDL3" : "GamepadSDL2";
            newInputConfig["id"] = joyconPair ? (joyconPairId ?? "JoyConPair") : (index + "-" + ryuGuidString).ToString();
            newInputConfig["controller_type"] = playerType;
            newInputConfig["name"] = joyName;
            newInputConfig["player_index"] = handheld ? "Handheld" : "Player" + playerIndex;
            newInputConfig["enable_dynamic_gamepad_swap"] = false;

            /* Player Assignment section
            newInputAssignment["player_index"] = handheld ? "Handheld" : "Player" + playerIndex;
            newInputAssignment["enable_dynamic_input_swap"] = false;
            if (!joyconPair)
            {
                newInputAssignment["devices"] = new[]
                {
                    new
                    {
                        type = "Controller",
                        id = (index + "-" + ryuGuidString).ToString(),
                        profile_name = (string)null
                    }
                };
            }*/

            //add section to file
            input_configs.Add(Newtonsoft.Json.Linq.JObject.FromObject(newInputConfig));
            //player_input_assignments.Add(Newtonsoft.Json.Linq.JObject.FromObject(newInputAssignment));

            SimpleLogger.Instance.Info("[INFO] Assigned controller " + c.DevicePath + " to player : " + c.PlayerIndex.ToString());
        }

        /// <summary>
        /// Ryujinx id of a Joy-Con pair: the n-th pair of RetroBat uses the n-th left and right Joy-Cons in SDL3 order,
        /// as Ryujinx pairs each Joy-Con with the first free opposite one.
        /// </summary>
        private string GetRyujinxJoyConPairId(Controller c)
        {
            var pairs = this.Controllers.Where(i => i.Config != null && !i.IsKeyboard && i.Config.DeviceName.Contains("Joy-Con") && i.Config.DeviceName.Contains("L/R")).OrderBy(i => i.DeviceIndex).ToList();
            int pairIndex = pairs.IndexOf(c);

            var pads = Sdl3GameController.GetControllers().Where(s => s.IsGamepad).OrderBy(s => s.EnumerationIndex).ToList();
            var left = pads.Where(s => s.VendorId == 0x057E && s.ProductId == 0x2006).ToList();
            var right = pads.Where(s => s.VendorId == 0x057E && s.ProductId == 0x2007).ToList();

            if (pairIndex < 0 || pairIndex >= left.Count || pairIndex >= right.Count)
            {
                SimpleLogger.Instance.Warning("[WARNING] Joy-Con pair " + (pairIndex + 1) + " : left and right Joy-Cons not found in SDL3 devices.");
                return null;
            }

            return GetRyujinxSdl3Id(left[pairIndex], pads) + "_" + GetRyujinxSdl3Id(right[pairIndex], pads);
        }

        // Ryujinx id of a SDL3 gamepad: rank among the same GUID + "-" + .NET GUID with the CRC cleared
        private static string GetRyujinxSdl3Id(Sdl3GameController sdl3, List<Sdl3GameController> pads)
        {
            string sdl3Id = GetRyujinxSdl3Guid(sdl3);
            int rank = pads.Count(s => s.EnumerationIndex < sdl3.EnumerationIndex && GetRyujinxSdl3Guid(s) == sdl3Id);
            return rank + "-0000" + SdlJoystickGuidManager.FromSdlGuidString(sdl3.GuidString).ToString().Substring(4);
        }

        // Ryujinx clears the name CRC (bytes 2-3) of the SDL3 GUID
        private static string GetRyujinxSdl3Guid(Sdl3GameController sdl3)
        {
            string guid = (sdl3.GuidString ?? "").ToLowerInvariant();
            return guid.Length == 32 ? guid.Substring(0, 4) + "0000" + guid.Substring(8) : guid;
        }

        private static string GetInputKeyName(Controller c, InputKey key, string tech)
        {
            Int64 pid;

            var input = c.Config[key];
            if (input != null)
            {
                if (input.Type == "button")
                {
                    pid = input.Id;
                    switch (pid)
                    {
                        case 0: return "B";
                        case 1: return "A";
                        case 2: return "X";
                        case 3: return "Y";
                        case 4: return tech == "XInput" ? "LeftShoulder" : "Minus";
                        case 5: return tech == "SDL" ? "Guide" : "RightShoulder";
                        case 6: return tech == "XInput" ? "Minus" : "Plus";
                        case 7: return tech == "XInput" ? "Plus" : "LeftStick";
                        case 8: return tech == "XInput" ? "LeftStick" : "RightStick";
                        case 9: return tech == "XInput" ? "RightStick" : "LeftShoulder";
                        case 10: return tech == "XInput" ? "Guide" : "RightShoulder";
                        case 11: return "DpadUp";
                        case 12: return "DpadDown";
                        case 13: return "DpadLeft";
                        case 14: return "DpadRight";
                    }
                }

                if (input.Type == "hat")
                {
                    pid = input.Value;
                    switch (pid)
                    {
                        case 1: return "DpadUp";
                        case 2: return "DpadRight";
                        case 4: return "DpadDown";
                        case 8: return "DpadLeft";
                    }
                }

                //No need to treat all directions from sticks as Ryujinx only needs "Left" and "Right" values
                if (input.Type == "axis")
                {
                    pid = input.Id;
                    switch (pid)
                    {
                        case 4: return "LeftTrigger";
                        case 5: return "RightTrigger";
                    }
                }
            }
            return "Unbound";
        }

        private static string WriteKeyboardMapping(InputConfig keyboard, InputKey k)
        {
            var a = keyboard[k];
            if (a != null)
            {
                return SdlToKeyCode(a.Id).ToString();
            }
            else
                return "Unbound";
        }

        private static string SdlToKeyCode(long sdlCode)
        {
            
            //The following list of keys has been verified, ryujinx will not allow wrong string so do not add a key until the description has been tested in the emulator first
            switch (sdlCode)
            {
                case 0x0D: return "Enter";
                case 0x08: return "BackSpace";
                case 0x09: return "Tab";
                case 0x20: return "Space";
                case 0x2B: return "Plus";
                case 0x2C: return "Comma";
                case 0x2D: return "Minus";
                case 0x2E: return "Period";
                case 0x2F: return "Slash";
                case 0x30: return "Number0";
                case 0x31: return "Number1";
                case 0x32: return "Number2";
                case 0x33: return "Number3";
                case 0x34: return "Number4";
                case 0x35: return "Number5";
                case 0x36: return "Number6";
                case 0x37: return "Number7";
                case 0x38: return "Number8";
                case 0x39: return "Number9";
                case 0x3B: return "Semicolon";
                case 0x61: return "A";
                case 0x62: return "B";
                case 0x63: return "C";
                case 0x64: return "D";
                case 0x65: return "E";
                case 0x66: return "F";
                case 0x67: return "G";
                case 0x68: return "H";
                case 0x69: return "I";
                case 0x6A: return "J";
                case 0x6B: return "K";
                case 0x6C: return "L";
                case 0x6D: return "M";
                case 0x6E: return "N";
                case 0x6F: return "O";
                case 0x70: return "P";
                case 0x71: return "Q";
                case 0x72: return "R";
                case 0x73: return "S";
                case 0x74: return "T";
                case 0x75: return "U";
                case 0x76: return "V";
                case 0x77: return "W";
                case 0x78: return "X";
                case 0x79: return "Y";
                case 0x7A: return "Z";
                case 0x7F: return "Delete";
                case 0x4000003A: return "F1";
                case 0x4000003B: return "F2";
                case 0x4000003C: return "F3";
                case 0x4000003D: return "F4";
                case 0x4000003E: return "F5";
                case 0x4000003F: return "F6";
                case 0x40000040: return "F7";
                case 0x40000041: return "F8";
                case 0x40000042: return "F9";
                case 0x40000043: return "F10";
                case 0x40000044: return "F11";
                case 0x40000045: return "F12";
                case 0x40000047: return "ScrollLock";
                case 0x40000048: return "Pause";
                case 0x40000049: return "Insert";
                case 0x4000004A: return "Home";
                case 0x4000004B: return "PageUp";
                case 0x4000004D: return "End";
                case 0x4000004E: return "PageDown";
                case 0x4000004F: return "Right";
                case 0x40000050: return "Left";
                case 0x40000051: return "Down";
                case 0x40000052: return "Up";
                case 0x40000053: return "NumLock";
                case 0x40000054: return "KeypadDivide";
                case 0x40000055: return "KeypadMultiply";
                case 0x40000056: return "KeypadSubtract";
                case 0x40000057: return "KeypadAdd";
                case 0x40000058: return "Enter";
                case 0x40000059: return "Keypad1";
                case 0x4000005A: return "Keypad2";
                case 0x4000005B: return "Keypad3";
                case 0x4000005C: return "Keypad4";
                case 0x4000005D: return "Keypad5";
                case 0x4000005E: return "Keypad6";
                case 0x4000005F: return "Keypad7";
                case 0x40000060: return "Keypad8";
                case 0x40000061: return "Keypad9";
                case 0x40000062: return "Keypad0";
                case 0x40000063: return "KeypadDecimal";
                case 0x40000085: return "KeypadDecimal";
                case 0x400000E0: return "ControlLeft";
                case 0x400000E1: return "ShiftLeft";
                case 0x400000E2: return "AltLeft";
                case 0x400000E4: return "ControlRight";
                case 0x400000E5: return "ShiftRight";
            }
            return "Unbound";
        }
    }
}