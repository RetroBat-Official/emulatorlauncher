using EmulatorLauncher.Common;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.Common.Joysticks;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace EmulatorLauncher
{
    partial class EdenGenerator : Generator
    {
        private readonly Dictionary<string, int> _samePad = new Dictionary<string, int>();
        private static bool _norawinput = false;
        private int _joyconIndex = 0;
        private bool _invertIndexes = false;
        private static bool _sdl3 = false;

        /// <summary>
        /// Cf. TBD
        /// </summary>
        /// <param name="ini"></param>
        private static void UpdateSdlControllersWithHints(IniFile ini)
        {
            var hints = new List<string>();

            if (_norawinput)
                hints.Add("SDL_JOYSTICK_RAWINPUT = 0");

            if (ini.GetValue("Controls", "enable_joycon_driver\\default") == "true" || ini.GetValue("Controls", "enable_joycon_driver") != "false")
                hints.Add("SDL_JOYSTICK_HIDAPI_JOY_CONS = 0");
            else 
                hints.Add("SDL_JOYSTICK_HIDAPI_JOY_CONS = 1");

            if (Program.SystemConfig.getOptBoolean("ps_controller_enhanced"))
            {
                hints.Add("SDL_JOYSTICK_HIDAPI_PS4_RUMBLE = 1");
                hints.Add("SDL_JOYSTICK_HIDAPI_PS5_RUMBLE = 1");
            }

            hints.Add("SDL_JOYSTICK_HIDAPI_SWITCH = 1");
            hints.Add("SDL_JOYSTICK_HIDAPI_XBOX = 0");

            SdlGameController.ReloadWithHints(string.Join(",", hints));
            Program.Controllers.ForEach(c => c.ResetSdlController());
        }

        /// <summary>
        /// Builds after v0.2.1 are linked to SDL3: pads are then identified by their SDL3 GUID and raw inputs.
        /// Must be called before any SDL3 controller is resolved.
        /// </summary>
        private void SetupSdl3(string exe)
        {
            _sdl3 = SdlJoystickGuidManager.GetEmulatorSdl3Version(exe) != null;
            if (!_sdl3)
                return;

            // Same SDL3 view as Eden: raw input follows enable_raw_input
            Sdl3GameController.SetEnumerationHints(SystemConfig.getOptBoolean("eden_norawinput") ? Sdl3GameController.Sdl3HintProfile.Sdl3Default : Sdl3GameController.Sdl3HintProfile.RetroBat);
            SetSdl3EmulatorVersion(exe);
        }

        private void CreateControllerConfiguration(IniFile ini)
        {
            if (Program.SystemConfig.isOptSet("disableautocontrollers") && Program.SystemConfig["disableautocontrollers"] == "1")
            {
                SimpleLogger.Instance.Info("[INFO] Auto controller configuration disabled.");
                return;
            }

            if (SystemConfig.getOptBoolean("eden_norawinput"))
                _norawinput = true;

            SimpleLogger.Instance.Info("[INFO] Creating controller configuration for Eden");

            UpdateSdlControllersWithHints(ini);

            if (_norawinput)
            {
                ini.WriteValue("Controls", "enable_raw_input\\default", "true");
                ini.WriteValue("Controls", "enable_raw_input", "false");
            }
            else
            {
                ini.WriteValue("Controls", "enable_raw_input\\default", "false");
                ini.WriteValue("Controls", "enable_raw_input", "true");

                try
                {
                    Environment.SetEnvironmentVariable("SDL_JOYSTICK_RAWINPUT", "1", EnvironmentVariableTarget.User);
                    Environment.SetEnvironmentVariable("SDL_JOYSTICK_RAWINPUT", "1", EnvironmentVariableTarget.Process);
                }
                catch { }
            }

            // Cleanup control part first
            for (int i=0; i<10; i++)
            {
                var controlLines = ini.EnumerateKeys("Controls").Where(k => k.StartsWith("player_" + i)).ToList();

                if (controlLines.Count >0 && controlLines != null)
                {
                    foreach (var line in controlLines)
                        ini.Remove("Controls", line);
                }
            }

            // Hotkeys
            WriteShortcuts(ini);

            if (SystemConfig.getOptBoolean("revertXIndex") && Controllers.Where(c => !c.IsKeyboard).Count() > 1)
                _invertIndexes = true;

            foreach (var controller in this.Controllers.OrderBy(i => i.PlayerIndex))
                ConfigureInput(controller, ini);
        }

        private void ConfigureInput(Controller controller, IniFile ini)
        {
            if (controller == null || controller.Config == null)
                return;

            if (controller.IsKeyboard)
                ConfigureKeyboard(controller, ini);
            else
                ConfigureJoystick(controller, ini);
        }

        private static void ConfigureKeyboard(Controller controller, IniFile ini)
        {
            if (controller == null)
                return;

            InputConfig keyboard = controller.Config;
            if (keyboard == null)
                return;

            // player_0_type=1 Pro controller
            // player_0_type=1 Dual joycon
            // player_0_type=2 Left joycon
            // player_0_type=3 Right joycon
            // player_0_type=4 Handheld
            // player_0_type=5 Gamecube controller

            int playerTypeId = 0;

            string player = "player_" + (controller.PlayerIndex - 1) + "_";

            string playerType = "eden_" + player + "type";
            if (Program.Features.IsSupported(playerType) && Program.SystemConfig.isOptSet(playerType))
            {
                string id = Program.SystemConfig[playerType];
                if (!string.IsNullOrEmpty(id))
                    playerTypeId = id.ToInteger();
            }

            ini.WriteValue("Controls", player + "type" + "\\default", playerTypeId == 0 ? "true" : "false");
            ini.WriteValue("Controls", player + "type", playerTypeId.ToString());
            ini.WriteValue("Controls", player + "connected" + "\\default", "true");
            ini.WriteValue("Controls", player + "connected", "true");
            ini.WriteValue("Controls", player + "vibration_enabled" + "\\default", "true");
            ini.WriteValue("Controls", player + "vibration_enabled", "true");
            ini.WriteValue("Controls", "enable_accurate_vibrations" + "\\default", "true");
            ini.WriteValue("Controls", "enable_accurate_vibrations", "false");
            ini.WriteValue("Controls", player + "vibration_strength" + "\\default", "true");
            ini.WriteValue("Controls", player + "vibration_strength", "100");
            ini.WriteValue("Controls", player + "button_a\\default", "true");
            ini.WriteValue("Controls", player + "button_a", "\"" + "engine:keyboard,code:67,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_b\\default", "true");
            ini.WriteValue("Controls", player + "button_b", "\"" + "engine:keyboard,code:88,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_x\\default", "true");
            ini.WriteValue("Controls", player + "button_x", "\"" + "engine:keyboard,code:86,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_y\\default", "true");
            ini.WriteValue("Controls", player + "button_y", "\"" + "engine:keyboard,code:90,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_lstick\\default", "true");
            ini.WriteValue("Controls", player + "button_lstick", "\"" + "engine:keyboard,code:70,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_rstick\\default", "true");
            ini.WriteValue("Controls", player + "button_rstick", "\"" + "engine:keyboard,code:71,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_l\\default", "true");
            ini.WriteValue("Controls", player + "button_l", "\"" + "engine:keyboard,code:81,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_r\\default", "true");
            ini.WriteValue("Controls", player + "button_r", "\"" + "engine:keyboard,code:69,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_zl\\default", "true");
            ini.WriteValue("Controls", player + "button_zl", "\"" + "engine:keyboard,code:82,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_zr\\default", "true");
            ini.WriteValue("Controls", player + "button_zr", "\"" + "engine:keyboard,code:84,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_plus\\default", "true");
            ini.WriteValue("Controls", player + "button_plus", "\"" + "engine:keyboard,code:77,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_minus\\default", "true");
            ini.WriteValue("Controls", player + "button_minus", "\"" + "engine:keyboard,code:78,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_dleft\\default", "true");
            ini.WriteValue("Controls", player + "button_dleft", "\"" + "engine:keyboard,code:16777234,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_dup\\default", "true");
            ini.WriteValue("Controls", player + "button_dup", "\"" + "engine:keyboard,code:16777235,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_dright\\default", "true");
            ini.WriteValue("Controls", player + "button_dright", "\"" + "engine:keyboard,code:16777236,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_ddown\\default", "true");
            ini.WriteValue("Controls", player + "button_ddown", "\"" + "engine:keyboard,code:16777237,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_sl\\default", "true");
            ini.WriteValue("Controls", player + "button_sl", "\"" + "engine:keyboard,code:81,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_sr\\default", "true");
            ini.WriteValue("Controls", player + "button_sr", "\"" + "engine:keyboard,code:69,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_slleft\\default", "true");
            ini.WriteValue("Controls", player + "button_slleft", "\"" + "engine:keyboard,code:81,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_srleft\\default", "true");
            ini.WriteValue("Controls", player + "button_srleft", "\"" + "engine:keyboard,code:69,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_slright\\default", "true");
            ini.WriteValue("Controls", player + "button_slright", "\"" + "engine:keyboard,code:81,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_srright\\default", "true");
            ini.WriteValue("Controls", player + "button_srright", "\"" + "engine:keyboard,code:69,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_home\\default", "true");
            ini.WriteValue("Controls", player + "button_home", "\"" + "engine:keyboard,code:0,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "button_screenshot\\default", "true");
            ini.WriteValue("Controls", player + "button_screenshot", "\"" + "engine:keyboard,code:0,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "lstick\\default", "false");
            ini.WriteValue("Controls", player + "lstick", "\"" + "engine:analog_from_button,up:engine$0keyboard$1code$087$1toggle$00,left:engine$0keyboard$1code$065$1toggle$00,modifier:engine$0keyboard$1code$016777248$1toggle$00,down:engine$0keyboard$1code$083$1toggle$00,right:engine$0keyboard$1code$068$1toggle$00" + "\"");
            ini.WriteValue("Controls", player + "rstick\\default", "false");
            ini.WriteValue("Controls", player + "rstick", "\"" + "engine:mouse,axis_x:0,axis_y:1,threshold:0.500000,range:1.000000,deadzone:0.000000" + "\"");
            ini.WriteValue("Controls", player + "motionleft\\default", "true");
            ini.WriteValue("Controls", player + "motionleft", "\"" + "engine:keyboard,code:55,toggle:0" + "\"");
            ini.WriteValue("Controls", player + "motionright\\default", "true");
            ini.WriteValue("Controls", player + "motionright", "\"" + "engine:keyboard,code:56,toggle:0" + "\"");
        }

        private void ConfigureJoystick(Controller controller, IniFile ini)
        {
            if (controller == null)
                return;

            var cfg = controller.Config;
            if (cfg == null)
                return;

            var guid = controller.GetSdlGuid(SdlVersion.SDL2_0_X, true);
            var edenGuid = guid.ToString().ToLowerInvariant();
            bool joyconPair = controller.Name.Contains("Joy-Con") && controller.Name.Contains("L/R");

            // SDL3 builds: SDL3 device of the pad (Joy-Con pairs use Eden's own joycon driver)
            var sdl3 = _sdl3 && !joyconPair ? controller.Sdl3Controller : null;
            if (_sdl3 && !joyconPair && sdl3 == null)
                SimpleLogger.Instance.Warning("[WARNING] No SDL3 device found for " + controller.DevicePath + ", SDL2 identifiers used.");

            string deadzone = "0.15";
            if (SystemConfig.isOptSet("eden_deadzone") && !string.IsNullOrEmpty(SystemConfig["eden_deadzone"]))
                deadzone = (SystemConfig["eden_deadzone"].ToDouble() / 100).ToString(CultureInfo.InvariantCulture);

            string range = "1.000000";
            if (SystemConfig.isOptSet("eden_range") && !string.IsNullOrEmpty(SystemConfig["eden_range"]))
                range = (SystemConfig["eden_range"].ToDouble() / 100).ToString("F6", CultureInfo.InvariantCulture);

            // Eden deactivates RAWINPUT with SDL_SetHint(SDL_HINT_JOYSTICK_RAWINPUT, 0) when enable_raw_input is set to false (default value) 
            // Convert Guid to XInput
            if (sdl3 != null)
                edenGuid = GetEdenSdl3Guid(sdl3);
            else if (_norawinput)
            {
                if (controller.SdlWrappedTechID == SdlWrappedTechId.RawInput && controller.XInput != null)
                    guid = guid.ToXInputGuid(controller.XInput.SubType);

                edenGuid = guid.ToString().ToLowerInvariant();

                string newGuidPath = Path.Combine(AppConfig.GetFullPath("tools"), "controllerinfo.yml");
                string batPath = Path.Combine(AppConfig.GetFullPath("retrobat"));
                string newGuid = SdlJoystickGuid.GetGuidFromFile(newGuidPath, controller.SdlController, controller.Guid, "eden", 0, batPath);
                if (newGuid != null)
                    edenGuid = newGuid;
            }

            int index = 0;
            if (sdl3 != null)
            {
                // Eden port = rank among the SDL3 devices sharing the same GUID
                index = Sdl3GameController.GetControllers().Count(c => c.EnumerationIndex < sdl3.EnumerationIndex && GetEdenSdl3Guid(c) == edenGuid);
            }
            else
            {
                if (!_samePad.ContainsKey(edenGuid))
                    _samePad.Add(edenGuid, 0);
                else
                    _samePad[edenGuid] += 1;

                index = _samePad[edenGuid];
            }

            // option to invert indexes, useful if exactly the same xinput pad is used
            if (_invertIndexes && _samePad.ContainsKey(edenGuid))
            {
                if (index == 0) index = 1;
                else if (index == 1) index = 0;
            }

            string player = "player_" + (controller.PlayerIndex - 1) + "_";

            // player_0_type=0 Pro controller
            // player_0_type=1 Dual joycon
            // player_0_type=2 Left joycon
            // player_0_type=3 Right joycon
            // player_0_type=4 Handheld
            // player_0_type=5 Gamecube controller
            
            int playerTypeId = 0;

            string playerType = "eden_" + player + "type";
            if (Features.IsSupported(playerType) && SystemConfig.isOptSet(playerType))
            {
                string id = SystemConfig[playerType];
                if (!string.IsNullOrEmpty(id))
                    playerTypeId = id.ToInteger();
            }

            if (playerTypeId == 4)
            {
                player = "player_8_";
            }

            ini.WriteValue("Controls", player + "type" + "\\default",  playerTypeId == 0 ? "true" : "false");
            ini.WriteValue("Controls", player + "type", playerTypeId.ToString());
            if (controller.PlayerIndex == 1)
            {
                ini.WriteValue("Controls", player + "connected" + "\\default", playerTypeId == 4 ? "false" : "true");
                ini.WriteValue("Controls", player + "connected", "true");
            }
            else
            {
                ini.WriteValue("Controls", player + "connected" + "\\default", "false");
                ini.WriteValue("Controls", player + "connected", "true");
            }

            //Vibration settings
            ini.WriteValue("Controls", player + "vibration_enabled" + "\\default", "true");
            ini.WriteValue("Controls", player + "vibration_enabled", "true");
            ini.WriteValue("Controls", "enable_accurate_vibrations" + "\\default", "false");
            ini.WriteValue("Controls", "enable_accurate_vibrations", "true");
            ini.WriteValue("Controls", player + "left_vibration_device" + "\\default", "true");
            ini.WriteValue("Controls", player + "right_vibration_device" + "\\default", "true");

            //vibration strength for XInput = 70
            if (controller.IsXInputDevice)
            {
                ini.WriteValue("Controls", player + "vibration_strength" + "\\default", "false");
                ini.WriteValue("Controls", player + "vibration_strength", "70");
            }
            else
            {
                ini.WriteValue("Controls", player + "vibration_strength" + "\\default", "true");
                ini.WriteValue("Controls", player + "vibration_strength", "100");
            }

            //Manage motion
            if (Program.SystemConfig.isOptSet("switch_enable_motion") && Program.SystemConfig.getOptBoolean("switch_enable_motion"))
            {
                ini.WriteValue("Controls", "motion_device" + "\\default", "true");
                ini.WriteValue("Controls", "motion_device", "\"" + "engine:motion_emu,update_period:100,sensitivity:0.01" + "\"");
                ini.WriteValue("Controls", "motion_enabled" + "\\default", "true");
                ini.WriteValue("Controls", "motion_enabled", "true");
            }
            else
            {
                ini.WriteValue("Controls", "motion_device" + "\\default", "true");
                ini.WriteValue("Controls", "motion_device", "[empty]");
                ini.WriteValue("Controls", "motion_enabled" + "\\default", "false");
                ini.WriteValue("Controls", "motion_enabled", "false");
            }

            // XInput controllers do not have motion - disable for XInput players, else use default sdl motion engine from the controller
            if (joyconPair)
            {
                ini.WriteValue("Controls", player + "motionleft" + "\\default", "false");
                ini.WriteValue("Controls", player + "motionleft", "\"" + "engine:joycon,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,motion:0" + "\"");
                ini.WriteValue("Controls", player + "motionright" + "\\default", "false");
                ini.WriteValue("Controls", player + "motionright", "\"" + "engine:joycon,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,motion:1" + "\"");
            }
            else if (!controller.IsXInputDevice)
            {
                ini.WriteValue("Controls", player + "motionleft" + "\\default", "false");
                ini.WriteValue("Controls", player + "motionleft", "\"" + "engine:sdl,motion:0,port:" + index + ",guid:" + edenGuid + "\"");
                ini.WriteValue("Controls", player + "motionright" + "\\default", "false");
                ini.WriteValue("Controls", player + "motionright", "\"" + "engine:sdl,motion:0,port:" + index + ",guid:" + edenGuid + "\"");
            }
            else
            {
                ini.WriteValue("Controls", player + "motionleft" + "\\default", "true");
                ini.WriteValue("Controls", player + "motionleft", "[empty]");
                ini.WriteValue("Controls", player + "motionright" + "\\default", "true");
                ini.WriteValue("Controls", player + "motionright", "[empty]");

                // If motion is set for XInput devices, and controller type is left/right joycon, inject with R3/L3
                if (SystemConfig.isOptSet("switch_enable_motion") && SystemConfig.getOptBoolean("switch_enable_motion") && (playerTypeId == 2 || playerTypeId == 3))
                {
                    // 2 = Left joycon, 3 = Right joycon -> use R3 or L3
                    var input = FromInput(controller, GetInput(controller, playerTypeId == 3 ? InputKey.l3 : InputKey.r3, sdl3), edenGuid, index, sdl3 != null);
                    if (input != null)
                    {
                        ini.WriteValue("Controls", player + "motionleft" + "\\default", "false");
                        ini.WriteValue("Controls", player + "motionright" + "\\default", "false");

                        if (playerTypeId == 2)
                        {
                            ini.WriteValue("Controls", player + "motionleft", "\"" + input + "\"");
                            ini.WriteValue("Controls", player + "motionright", "[empty]");
                        }
                        else
                        {
                            ini.WriteValue("Controls", player + "motionright", "\"" + input + "\"");
                            ini.WriteValue("Controls", player + "motionleft", "[empty]");
                        }
                    }
                }
            }

            if (joyconPair)
            {
                ini.WriteValue("Controls", player + "button_minus" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_minus", "\"" + "engine:joycon,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,button:65536\"");
                ini.WriteValue("Controls", player + "button_plus" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_plus", "\"" + "engine:joycon,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,button:131072\"");
                ini.WriteValue("Controls", player + "button_b" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_b", "\"" + "engine:joycon,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,button:1024\"");
                ini.WriteValue("Controls", player + "button_a" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_a", "\"" + "engine:joycon,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,button:2048\"");
                ini.WriteValue("Controls", player + "button_x" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_x", "\"" + "engine:joycon,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,button:512\"");
                ini.WriteValue("Controls", player + "button_y" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_y", "\"" + "engine:joycon,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,button:256\"");
                ini.WriteValue("Controls", player + "button_dup" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_dup", "\"" + "engine:joycon,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,button:2\"");
                ini.WriteValue("Controls", player + "button_ddown" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_ddown", "\"" + "engine:joycon,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,button:1\"");
                ini.WriteValue("Controls", player + "button_dleft" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_dleft", "\"" + "engine:joycon,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,button:8\"");
                ini.WriteValue("Controls", player + "button_dright" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_dright", "\"" + "engine:joycon,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,button:4\"");
                ini.WriteValue("Controls", player + "button_l" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_l", "\"" + "engine:joycon,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,button:64\"");
                ini.WriteValue("Controls", player + "button_r" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_r", "\"" + "engine:joycon,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,button:16384\"");
                ini.WriteValue("Controls", player + "button_zl" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_zl", "\"" + "engine:joycon,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,button:128\"");
                ini.WriteValue("Controls", player + "button_zr" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_zr", "\"" + "engine:joycon,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,button:32768\"");
                ini.WriteValue("Controls", player + "button_lstick" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_lstick", "\"" + "engine:joycon,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,button:524288\"");
                ini.WriteValue("Controls", player + "button_rstick" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_rstick", "\"" + "engine:joycon,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,button:262144\"");
                ini.WriteValue("Controls", player + "button_slleft" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_slleft", "[empty]");
                ini.WriteValue("Controls", player + "button_srleft" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_srleft", "[empty]");
                ini.WriteValue("Controls", player + "button_slright" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_slright", "[empty]");
                ini.WriteValue("Controls", player + "button_srright" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_srright", "[empty]");
                ini.WriteValue("Controls", player + "button_home" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_home", "\"" + "engine:joycon,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,button:1048576\"");
                ini.WriteValue("Controls", player + "button_screenshot" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_screenshot", "\"" + "engine:joycon,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,button:2097152\"");
                ini.WriteValue("Controls", player + "lstick" + "\\default", "false");
                ini.WriteValue("Controls", player + "lstick", "\"" + "engine:joycon,axis_x:0,guid:00000000000000000000000000000001,port:" + _joyconIndex + ",pad:1,axis_y:1,deadzone:" + deadzone + ",range:" + range + "\"");
                ini.WriteValue("Controls", player + "rstick" + "\\default", "false");
                ini.WriteValue("Controls", player + "rstick", "\"" + "engine:joycon,axis_x:2,guid:00000000000000000000000000000002,port:" + _joyconIndex + ",pad:2,axis_y:3,deadzone:" + deadzone + ",range:" + range + "\"");
                _joyconIndex++;
            }

            else
            {
                bool revertButtons = Features.IsSupported("switch_gamepadbuttons") && SystemConfig.isOptSet("switch_gamepadbuttons") && SystemConfig.getOptBoolean("switch_gamepadbuttons");

                // SDL3 mappings are positional: no Nintendo swap
                bool sdl3Mapped = sdl3 != null && !string.IsNullOrEmpty(sdl3.Mapping);
                if (controller.VendorID == USB_VENDOR.NINTENDO && !sdl3Mapped)
                {
                    if (revertButtons)
                        revertButtons = false;
                    else
                        revertButtons = true;
                }

                foreach (var map in Mapping)
                {
                    string name = player + map.Value;

                    if (revertButtons && reversedButtons.ContainsKey(map.Key))
                        name = player + reversedButtons[map.Key];

                    string cvalue = FromInput(controller, GetInput(controller, map.Key, sdl3), edenGuid, index, sdl3 != null);

                    if (string.IsNullOrEmpty(cvalue))
                    {
                        ini.WriteValue("Controls", name + "\\default", "false");
                        ini.WriteValue("Controls", name, "[empty]");
                    }
                    else
                    {
                        ini.WriteValue("Controls", name + "\\default", "false");
                        ini.WriteValue("Controls", name, "\"" + cvalue + "\"");
                    }
                }

                ini.WriteValue("Controls", player + "button_sl" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_sl", "[empty]");
                ini.WriteValue("Controls", player + "button_sr" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_sr", "[empty]");
                ini.WriteValue("Controls", player + "button_slleft" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_slleft", "[empty]");
                ini.WriteValue("Controls", player + "button_srleft" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_srleft", "[empty]");
                ini.WriteValue("Controls", player + "button_slright" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_slright", "[empty]");
                ini.WriteValue("Controls", player + "button_srright" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_srright", "[empty]");
                ini.WriteValue("Controls", player + "button_home" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_home", "[empty]");
                ini.WriteValue("Controls", player + "button_screenshot" + "\\default", "false");
                ini.WriteValue("Controls", player + "button_screenshot", "[empty]");

                ProcessStick(controller, player, "lstick", ini, edenGuid, index, deadzone, range, sdl3);
                ProcessStick(controller, player, "rstick", ini, edenGuid, index, deadzone, range, sdl3);
            }

            SimpleLogger.Instance.Info("[INFO] Assigned controller " + controller.DevicePath + " to player : " + controller.PlayerIndex.ToString());
        }

        private static void WriteShortcuts(IniFile ini)
        {
            var hkList = ini.EnumerateKeys("UI").Where(k => k.StartsWith("Shortcuts\\Main%20Window") && k.EndsWith("KeySeq")).ToList();

            foreach (var hk in hkList)
            {
                if (ini.GetValue("UI", hk) == "F8" && !hk.Contains("Capture%20Screenshot"))
                    ini.WriteValue("UI", hk, "");
                else if (ini.GetValue("UI", hk) == "P" && !hk.Contains("Pause%20Emulation"))
                    ini.WriteValue("UI", hk, "");
                else if (ini.GetValue("UI", hk) == "Esc" && !hk.Contains("Exit%20Eden"))
                    ini.WriteValue("UI", hk, "");
                else if (ini.GetValue("UI", hk) == "F" && !hk.Contains("\\Fullscreen\\"))
                    ini.WriteValue("UI", hk, "");
            }

            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Capture%20Screenshot\\KeySeq\\default", "false");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Capture%20Screenshot\\KeySeq", "F8");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Capture%20Screenshot\\Controller_KeySeq\\default", "false");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Capture%20Screenshot\\Controller_KeySeq", "Right_Stick+Minus");

            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Continue\\Pause%20Emulation\\KeySeq\\default", "false");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Continue\\Pause%20Emulation\\KeySeq", "P");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Continue\\Pause%20Emulation\\Controller_KeySeq\\default", "false");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Continue\\Pause%20Emulation\\Controller_KeySeq", "B+Minus");

            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Exit%20Eden\\KeySeq\\default", "false");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Exit%20Eden\\KeySeq", "Esc");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Exit%20Eden\\Controller_KeySeq\\default", "false");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Exit%20Eden\\Controller_KeySeq", "Minus+Plus");

            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Fullscreen\\KeySeq\\default", "false");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Fullscreen\\KeySeq", "F");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Fullscreen\\Controller_KeySeq\\default", "false");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Fullscreen\\Controller_KeySeq", "Left_Stick+Minus");

            // Cheat overlay (newer builds): default L3 + R3 can trigger in game
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Toggle%20Cheat%20Overlay\\Controller_KeySeq\\default", "false");
            ini.WriteValue("UI", "Shortcuts\\Main%20Window\\Toggle%20Cheat%20Overlay\\Controller_KeySeq", "");
        }

        /// <summary>
        /// Input of a pad position: raw input of the SDL3 driver when known, else es_input.cfg.
        /// </summary>
        private static Input GetInput(Controller controller, InputKey key, Sdl3GameController sdl3)
        {
            if (sdl3 != null && sdl3Positions.TryGetValue(key, out string position))
            {
                var raw = sdl3.GetRawInput(position);
                if (raw != null)
                    return raw;
            }

            return controller.Config[key];
        }

        // Eden clears the name CRC (bytes 2-3) of the SDL GUID
        private static string GetEdenSdl3Guid(Sdl3GameController sdl3)
        {
            string guid = sdl3.GuidString.ToLowerInvariant();
            if (guid.Length != 32)
                return guid;

            return guid.Substring(0, 4) + "0000" + guid.Substring(8);
        }

        private string FromInput(Controller controller, Input input, string guid, int index, bool sdl3 = false)
        {
            if (input == null)
                return null;

            string value = "engine:sdl,port:" + index + ",guid:" + guid;

            if (input.Type == "button")
                value += ",button:" + input.Id;
            else if (input.Type == "hat")
                value += ",hat:" + input.Id + ",direction:" + (sdl3 ? GetHatDirection(input.Value) : input.Name.ToString());
            else if (input.Type == "axis")
            {
                // SDL3: the pressed side of the axis gives the direction
                if (sdl3)
                    value = "engine:sdl,port:" + index + ",guid:" + guid + ",axis:" + input.Id + ",threshold:0.500000" + ",invert:" + (input.Value < 0 ? "-" : "+");
                //Eden sdl implementation uses "2" as axis value for left trigger for XInput
                else if (controller.IsXInputDevice && _norawinput)
                {
                    long newID = input.Id;
                    if (input.Id == 4)
                        newID = 2;
                    value = "engine:sdl,port:" + index + ",guid:" + guid + ",axis:" + newID + ",threshold:0.500000" + ",invert:+";
                }
                else
                    value = "engine:sdl,port:" + index + ",axis:" + input.Id + ",guid:" + guid + ",threshold:0.500000" + ",invert:+";
            }

            return value;
        }

        // SDL hat mask to Eden direction name
        private static string GetHatDirection(long mask)
        {
            switch (mask)
            {
                case 1: return "up";
                case 2: return "right";
                case 4: return "down";
                case 8: return "left";
            }
            return "";
        }

        private void ProcessStick(Controller controller, string player, string stickName, IniFile ini, string guid, int index, string deadzone = "0.15", string range = "1.000000", Sdl3GameController sdl3 = null)
        {
            var cfg = controller.Config;

            string name = player + stickName;

            // SDL3: raw axes of the stick, an inverted axis gives a positive side
            var xAxis = sdl3?.GetRawInput(stickName == "lstick" ? "leftx" : "rightx");
            var yAxis = sdl3?.GetRawInput(stickName == "lstick" ? "lefty" : "righty");
            if (xAxis != null && yAxis != null && xAxis.Type == "axis" && yAxis.Type == "axis")
            {
                string value = "engine:sdl," + "axis_x:" + xAxis.Id + ",port:" + index + ",guid:" + guid + ",axis_y:" + yAxis.Id + ",deadzone:" + deadzone + ",range:" + range;
                if (xAxis.Value > 0)
                    value += ",invert_x:-";
                if (yAxis.Value > 0)
                    value += ",invert_y:-";

                ini.WriteValue("Controls", name + "\\default", "false");
                ini.WriteValue("Controls", name, "\"" + value + "\"");
                return;
            }

            var leftVal = cfg[stickName == "lstick" ? InputKey.joystick1left : InputKey.joystick2left];
            var topVal = cfg[stickName == "lstick" ? InputKey.joystick1up : InputKey.joystick2up];

            if (leftVal != null && topVal != null && leftVal.Type == topVal.Type && leftVal.Type == "axis")
            {
                long edenleftval = leftVal.Id;
                long edentopval = topVal.Id;

                //Eden sdl implementation uses 3 and 4 for right stick axis values with XInput
                if (controller.IsXInputDevice && stickName == "rstick" && _norawinput)
                {
                    edenleftval = 3;
                    edentopval = 4;
                }

                string value = "engine:sdl," + "axis_x:" + edenleftval + ",port:" + index + ",guid:" + guid + ",axis_y:" + edentopval + ",deadzone:" + deadzone + ",range:" + range;

                ini.WriteValue("Controls", name + "\\default", "false");
                ini.WriteValue("Controls", name, "\"" + value + "\"");
            }

            else
            {
                ini.WriteValue("Controls", name + "\\default", "false");
                ini.WriteValue("Controls", name, "[empty]");
            }
        }

        #region dictionaries
        static readonly InputKeyMapping Mapping = new InputKeyMapping()
        {
            { InputKey.select,          "button_minus" },
            { InputKey.start,           "button_plus" },

            { InputKey.b,               "button_a" },
            { InputKey.a,               "button_b" },

            { InputKey.y,               "button_y" },
            { InputKey.x,               "button_x" },

            { InputKey.up,              "button_dup" },
            { InputKey.down,            "button_ddown" },
            { InputKey.left,            "button_dleft" },
            { InputKey.right,           "button_dright" },

            { InputKey.pageup,          "button_l" },
            { InputKey.pagedown,        "button_r" },

            { InputKey.l2,              "button_zl" },
            { InputKey.r2,              "button_zr"},

            { InputKey.l3,              "button_lstick"},
            { InputKey.r3,              "button_rstick"},
        };

        // EmulationStation inputs to the positions of the SDL3 mapping
        static readonly Dictionary<InputKey, string> sdl3Positions = new Dictionary<InputKey, string>()
        {
            { InputKey.a, "south" }, { InputKey.b, "east" }, { InputKey.y, "west" }, { InputKey.x, "north" },
            { InputKey.pageup, "l1" }, { InputKey.pagedown, "r1" }, { InputKey.l2, "l2" }, { InputKey.r2, "r2" },
            { InputKey.l3, "l3" }, { InputKey.r3, "r3" }, { InputKey.select, "select" }, { InputKey.start, "start" },
            { InputKey.up, "up" }, { InputKey.down, "down" }, { InputKey.left, "left" }, { InputKey.right, "right" }
        };

        static readonly InputKeyMapping reversedButtons = new InputKeyMapping()
        {
            { InputKey.b,               "button_b" },
            { InputKey.a,               "button_a" },
            { InputKey.y,               "button_x" },
            { InputKey.x,               "button_y" },
        };

        /*static readonly Dictionary<string, string> DefKeys = new Dictionary<string, string>()
        {
            { "button_a", "engine:keyboard,code:67,toggle:0" },
            { "button_b","engine:keyboard,code:88,toggle:0" },
            { "button_x","engine:keyboard,code:86,toggle:0" },
            { "button_y","engine:keyboard,code:90,toggle:0" },
            { "button_lstick","engine:keyboard,code:70,toggle:0" },
            { "button_rstick","engine:keyboard,code:71,toggle:0" },
            { "button_l","engine:keyboard,code:81,toggle:0" },
            { "button_r","engine:keyboard,code:69,toggle:0" },
            { "button_zl","engine:keyboard,code:82,toggle:0" },
            { "button_zr","engine:keyboard,code:84,toggle:0" },
            { "button_plus","engine:keyboard,code:77,toggle:0" },
            { "button_minus","engine:keyboard,code:78,toggle:0" },
            { "button_dleft","engine:keyboard,code:16777234,toggle:0" },
            { "button_dup","engine:keyboard,code:16777235,toggle:0" },
            { "button_dright","engine:keyboard,code:16777236,toggle:0" },
            { "button_ddown","engine:keyboard,code:16777237,toggle:0" },
            { "button_sl","engine:keyboard,code:81,toggle:0" },
            { "button_sr","engine:keyboard,code:69,toggle:0" },
            { "button_home","engine:keyboard,code:0,toggle:0" },
            { "button_screenshot","engine:keyboard,code:0,toggle:0" },
            { "lstick","engine:analog_from_button,up:engine$0keyboard$1code$087$1toggle$00,left:engine$0keyboard$1code$065$1toggle$00,modifier:engine$0keyboard$1code$016777248$1toggle$00,down:engine$0keyboard$1code$083$1toggle$00,right:engine$0keyboard$1code$068$1toggle$00,modifier_scale:0.500000" },
            { "rstick","engine:analog_from_button,up:engine$0keyboard$1code$073$1toggle$00,left:engine$0keyboard$1code$074$1toggle$00,modifier:engine$0keyboard$1code$00$1toggle$00,down:engine$0keyboard$1code$075$1toggle$00,right:engine$0keyboard$1code$076$1toggle$00,modifier_scale:0.500000" }
        };*/
        #endregion
    }
}
