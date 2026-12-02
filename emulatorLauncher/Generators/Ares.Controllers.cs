using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmulatorLauncher.Common;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.Joysticks;

namespace EmulatorLauncher
{
    partial class AresGenerator : Generator
    {
        private void CreateControllerConfiguration(BmlFile bml)
        {
            if (Program.SystemConfig.isOptSet("disableautocontrollers") && Program.SystemConfig["disableautocontrollers"] == "1")
            {
                SimpleLogger.Instance.Info("[INFO] Auto controller configuration disabled.");
                return;
            }

            try
            {
                Environment.SetEnvironmentVariable("SDL_JOYSTICK_RAWINPUT", "1", EnvironmentVariableTarget.User);
                Environment.SetEnvironmentVariable("SDL_JOYSTICK_RAWINPUT", "1", EnvironmentVariableTarget.Process);
            }
            catch { }

            SimpleLogger.Instance.Info("[INFO] Creating controller configuration for Ares");

            // clear existing pad sections of file
            for (int i = 1; i < 6; i++)
            {
                var vpad = bml.GetOrCreateContainer("VirtualPad" + i);

                foreach (string button in virtualPadButtons)
                {
                    vpad[button] = ";;";
                }

                var vmouse = bml.GetOrCreateContainer("VirtualMouse" + i);

                foreach (string button in mouseButtons)
                {
                    vmouse[button] = ";;";
                }
            }

            // Per-core and per-game mappings take precedence over the VirtualPad
            foreach (var aresCore in bml.Elements.OfType<BmlContainer>().Where(e => e["Visible"] != null))
            {
                aresCore.Remove("Input");
                aresCore.Remove("GameInputs");
            }

            // Inject controllers
            foreach (var controller in this.Controllers.OrderBy(i => i.PlayerIndex).Take(5))
                ConfigureInput(bml, controller); // ini has one section for each pad (from Pad1 to Pad5)
        }

        private void ConfigureInput(BmlFile bml, Controller controller)
        {
            if (controller == null || controller.Config == null)
                return;

            if (controller.IsKeyboard)
                ConfigureKeyboard(bml, controller.Config, controller.PlayerIndex);
            else
                ConfigureJoystick(bml, controller, controller.PlayerIndex);
        }

        private void ConfigureKeyboard(BmlFile bml, InputConfig keyboard, int playerindex)
        {
            if (keyboard == null)
                return;

            var vpad = bml.GetOrCreateContainer("VirtualPad" + playerindex);

            vpad["Pad.Up"] = GetKeyName(InputKey.up, keyboard);
            vpad["Pad.Down"] = GetKeyName(InputKey.down, keyboard);
            vpad["Pad.Left"] = GetKeyName(InputKey.left, keyboard);
            vpad["Pad.Right"] = GetKeyName(InputKey.right, keyboard);
            vpad["Select"] = GetKeyName(InputKey.select, keyboard);
            vpad["Start"] = GetKeyName(InputKey.start, keyboard);
            vpad["A..South"] = GetKeyName(InputKey.a, keyboard);
            vpad["B..East"] = GetKeyName(InputKey.b, keyboard);
            vpad["X..West"] = GetKeyName(InputKey.y, keyboard);
            vpad["Y..North"] = GetKeyName(InputKey.x, keyboard);
            vpad["L-Bumper"] = GetKeyName(InputKey.pageup, keyboard);
            vpad["R-Bumper"] = GetKeyName(InputKey.pagedown, keyboard);
            vpad["L-Trigger"] = GetKeyName(InputKey.l2, keyboard);
            vpad["R-Trigger"] = GetKeyName(InputKey.r2, keyboard);
            vpad["L-Stick..Click"] = GetKeyName(InputKey.l3, keyboard);
            vpad["R-Stick..Click"] = GetKeyName(InputKey.r3, keyboard);
            vpad["L-Up"] = GetKeyName(InputKey.leftanalogup, keyboard);
            vpad["L-Down"] = GetKeyName(InputKey.leftanalogdown, keyboard);
            vpad["L-Left"] = GetKeyName(InputKey.leftanalogleft, keyboard);
            vpad["L-Right"] = GetKeyName(InputKey.leftanalogright, keyboard);
            vpad["R-Up"] = GetKeyName(InputKey.rightanalogup, keyboard);
            vpad["R-Down"] = GetKeyName(InputKey.rightanalogdown, keyboard);
            vpad["R-Left"] = GetKeyName(InputKey.rightanalogleft, keyboard);
            vpad["R-Right"] = GetKeyName(InputKey.rightanalogright, keyboard);
        }

        private void ConfigureJoystick(BmlFile bml, Controller ctrl, int playerindex)
        {
            if (ctrl == null)
                return;

            InputConfig joy = ctrl.Config;
            if (joy == null)
                return;

            bool switchTriggers = (_system == "n64" || _system == "n64dd") && (!SystemConfig.isOptSet("ares64_inputprofile") || SystemConfig["ares64_inputprofile"] == "zl" || SystemConfig["ares64_inputprofile"] == "xbox");
            bool xboxLayout = (_system == "n64" || _system == "n64dd") && (SystemConfig.isOptSet("ares64_inputprofile") && SystemConfig["ares64_inputprofile"] == "xbox");

            string guid = ctrl.Guid.ToLowerInvariant();

            var vpad = bml.GetOrCreateContainer("VirtualPad" + playerindex);

            // ares identifies joypads by SDL3 GUID and rank among identical devices
            string padId = GetAresPadId(ctrl);
            if (padId == null)
            {
                SimpleLogger.Instance.Warning("[WARNING] No SDL3 device found for " + ctrl.DevicePath + ", player " + playerindex + " not configured.");
                return;
            }

            #region specialControllers
            // Special treatment for N64 controllers
            string n64json = Generator.GetSpecialControllersJson("n64Controllers.json");
            bool needn64ActivationSwitch = false;
            bool n64_pad = Program.SystemConfig.getOptBoolean("n64_pad");

            if (File.Exists(n64json) && _n64Systems.Contains(_system))
            {
                try
                {
                    var n64Controllers = N64Controller.LoadControllersFromJson(n64json);

                    if (n64Controllers != null)
                    {
                        N64Controller n64Gamepad = N64Controller.GetN64Controller("ares", guid, n64Controllers);
                        if (n64Gamepad != null)
                        {
                            if (n64Gamepad.ControllerInfo != null)
                            {
                                if (n64Gamepad.ControllerInfo.ContainsKey("needActivationSwitch"))
                                    needn64ActivationSwitch = n64Gamepad.ControllerInfo["needActivationSwitch"] == "true";

                                if (needn64ActivationSwitch && !n64_pad)
                                {
                                    SimpleLogger.Instance.Info("[Controller] Specific n64 mapping needs to be activated for this controller.");
                                    goto Bypassn64Controllers;
                                }
                            }

                            SimpleLogger.Instance.Info("[Controller] Performing specific mapping for " + n64Gamepad.Name);

                            if (n64Gamepad.ControllerInfo.ContainsKey("switch_trigger") && !string.IsNullOrEmpty(n64Gamepad.ControllerInfo["switch_trigger"]))
                            {
                                if (Program.SystemConfig.getOptBoolean("n64_special_trigger"))
                                {
                                    n64Gamepad.Mapping["R-Trigger"] = n64Gamepad.ControllerInfo["switch_trigger"];
                                }
                            }

                            foreach (var button in n64Gamepad.Mapping)
                            {
                                if (!string.IsNullOrEmpty(button.Value))
                                    vpad[button.Key] = padId + button.Value + ";;";
                                else
                                    vpad[button.Key] = ";;";
                            }

                            SimpleLogger.Instance.Info("[INFO] Assigned controller " + ctrl.DevicePath + " to player : " + ctrl.PlayerIndex.ToString());

                            return;
                        }
                        else
                            SimpleLogger.Instance.Info("[Controller] No specific mapping found for N64 controller.");
                    }
                    else
                        SimpleLogger.Instance.Info("[Controller] Error loading JSON file.");
                }
                catch { }
            }

            Bypassn64Controllers:

            string mdjson = Generator.GetSpecialControllersJson("mdControllers.json");
            bool needMDActivationSwitch = false;
            bool md_pad = Program.SystemConfig.getOptBoolean("md_pad");
            
            if (_mdSystems.Contains(_system) && File.Exists(mdjson))
            {
                try
                {
                    var mdControllers = MegadriveController.LoadControllersFromJson(mdjson);

                    if (mdControllers != null)
                    {
                        MegadriveController mdGamepad = MegadriveController.GetMDController("ares", guid, mdControllers);

                        if (mdGamepad != null)
                        {
                            if (mdGamepad.ControllerInfo != null)
                            {
                                if (mdGamepad.ControllerInfo.ContainsKey("needActivationSwitch") && mdGamepad.ControllerInfo["needActivationSwitch"] == "true")
                                    needMDActivationSwitch = mdGamepad.ControllerInfo["needActivationSwitch"] == "true";

                                if (needMDActivationSwitch && !md_pad)
                                {
                                    SimpleLogger.Instance.Info("[Controller] Specific megadrive mapping needs to be activated for this controller.");
                                    goto BypassMDControllers;
                                }
                            }
                            SimpleLogger.Instance.Info("[Controller] Performing specific mapping for " + mdGamepad.Name);

                            if (mdGamepad.Mapping != null)
                            {
                                foreach (var button in mdGamepad.Mapping)
                                {
                                    if (button.Value.Contains("_"))
                                    {
                                        var buttons = button.Value.Split('_');
                                        string button1 = buttons[0];
                                        string button2 = buttons[1];
                                        vpad[button.Key] = padId + button1 + ";" + padId + button2 + ";";
                                    }
                                    else
                                        vpad[button.Key] = padId + button.Value + ";;";
                                }

                                SimpleLogger.Instance.Info("[INFO] Assigned controller " + ctrl.DevicePath + " to player : " + ctrl.PlayerIndex.ToString());
                            }

                            return;
                        }
                        else
                            SimpleLogger.Instance.Info("[Controller] No specific mapping found for megadrive controller.");
                    }
                    else
                        SimpleLogger.Instance.Info("[Controller] Error loading JSON file.");
                }
                catch { }
            }

        BypassMDControllers:
            #endregion

            vpad["Pad.Up"] = GetInputKeyName(ctrl, InputKey.up, padId);
            vpad["Pad.Down"] = GetInputKeyName(ctrl, InputKey.down, padId);
            vpad["Pad.Left"] = GetInputKeyName(ctrl, InputKey.left, padId);
            vpad["Pad.Right"] = GetInputKeyName(ctrl, InputKey.right, padId);

            if (SystemConfig.isOptSet("gb_remap_select") && !string.IsNullOrEmpty(SystemConfig["gb_remap_select"]))
            {
                string button = SystemConfig["gb_remap_select"];
                InputKey targetKey = InputKey.select;
                switch (button)
                {
                    case "l":
                        targetKey = InputKey.pageup;
                        break;
                    case "r":
                        targetKey = InputKey.pagedown;
                        break;
                    case "l2":
                        targetKey = InputKey.l2;
                        break;
                    case "r2":
                        targetKey = InputKey.r2;
                        break;
                    case "l3":
                        targetKey = InputKey.l3;
                        break;
                    case "r3":
                        targetKey = InputKey.r3;
                        break;
                }
                vpad["Select"] = GetInputKeyName(ctrl, targetKey, padId);
            }
            else
                vpad["Select"] = GetInputKeyName(ctrl, InputKey.select, padId);
            
            vpad["Start"] = GetInputKeyName(ctrl, InputKey.start, padId);
            if ((_system == "mastersystem" || _system == "gamegear") && SystemConfig.getOptBoolean("rotate_buttons"))
            {
                vpad["A..South"] = GetInputKeyName(ctrl, InputKey.y, padId);
                vpad["B..East"] = GetInputKeyName(ctrl, InputKey.a, padId);
                vpad["X..West"] = GetInputKeyName(ctrl, InputKey.x, padId);
                vpad["Y..North"] = GetInputKeyName(ctrl, InputKey.b, padId);
            }
            else if (SystemConfig.getOptBoolean("rotate_buttons"))
            {
                vpad["A..South"] = GetInputKeyName(ctrl, InputKey.b, padId);
                vpad["B..East"] = GetInputKeyName(ctrl, InputKey.x, padId);
                vpad["X..West"] = GetInputKeyName(ctrl, InputKey.a, padId);
                vpad["Y..North"] = GetInputKeyName(ctrl, InputKey.y, padId);
            }
            else if (SystemConfig.getOptBoolean("buttonsInvert"))
            {
                vpad["A..South"] = GetInputKeyName(ctrl, InputKey.b, padId);
                vpad["B..East"] = GetInputKeyName(ctrl, InputKey.a, padId);
                vpad["X..West"] = GetInputKeyName(ctrl, InputKey.x, padId);
                vpad["Y..North"] = GetInputKeyName(ctrl, InputKey.y, padId);
            }
            else if (xboxLayout)
            {
                vpad["A..South"] = GetInputKeyName(ctrl, InputKey.a, padId);
                vpad["B..East"] = GetInputKeyName(ctrl, InputKey.y, padId);
                vpad["X..West"] = GetInputKeyName(ctrl, InputKey.b, padId);
                vpad["Y..North"] = GetInputKeyName(ctrl, InputKey.x, padId);
            }
            else
            {
                vpad["A..South"] = GetInputKeyName(ctrl, InputKey.a, padId);
                vpad["B..East"] = GetInputKeyName(ctrl, InputKey.b, padId);
                vpad["X..West"] = GetInputKeyName(ctrl, InputKey.y, padId);
                vpad["Y..North"] = GetInputKeyName(ctrl, InputKey.x, padId);
            }
            vpad["L-Bumper"] = GetInputKeyName(ctrl, InputKey.pageup, padId);
            vpad["R-Bumper"] = GetInputKeyName(ctrl, InputKey.pagedown, padId);

            if (switchTriggers)
            {
                vpad["L-Trigger"] = GetInputKeyName(ctrl, InputKey.r2, padId);
                vpad["R-Trigger"] = GetInputKeyName(ctrl, InputKey.l2, padId);
            }
            else
            {
                vpad["L-Trigger"] = GetInputKeyName(ctrl, InputKey.l2, padId);
                vpad["R-Trigger"] = GetInputKeyName(ctrl, InputKey.r2, padId);
            }

            vpad["L-Stick..Click"] = GetInputKeyName(ctrl, InputKey.l3, padId);
            vpad["R-Stick..Click"] = GetInputKeyName(ctrl, InputKey.r3, padId);
            vpad["L-Up"] = GetInputKeyName(ctrl, InputKey.leftanalogup, padId);
            vpad["L-Down"] = GetInputKeyName(ctrl, InputKey.leftanalogdown, padId);
            vpad["L-Left"] = GetInputKeyName(ctrl, InputKey.leftanalogleft, padId);
            vpad["L-Right"] = GetInputKeyName(ctrl, InputKey.leftanalogright, padId);
            vpad["R-Up"] = GetInputKeyName(ctrl, InputKey.rightanalogup, padId);
            vpad["R-Down"] = GetInputKeyName(ctrl, InputKey.rightanalogdown, padId);
            vpad["R-Left"] = GetInputKeyName(ctrl, InputKey.rightanalogleft, padId);
            vpad["R-Right"] = GetInputKeyName(ctrl, InputKey.rightanalogright, padId);

            // Button layouts matching the RetroBat tattoos
            if (_mdSystems.Contains(_system) && !SystemConfig.getOptBoolean("md_3buttons") && SystemConfig.isOptSet("megadrive_control_layout") && mdLayouts.TryGetValue(SystemConfig["megadrive_control_layout"], out var mdLayout))
            {
                foreach (var button in mdLayout)
                    vpad[button.Key] = GetInputKeyName(ctrl, button.Value, padId);
            }
            else if ((_system == "pcengine" || _system == "pcenginecd" || _system == "supergrafx") && SystemConfig.getOptBoolean(_system == "supergrafx" ? "sgx_6button" : "pce_6button"))
            {
                // Avenue Pad 6 : IV on North, V on L-Bumper
                vpad["L-Bumper"] = GetInputKeyName(ctrl, InputKey.x, padId);
                vpad["Y..North"] = GetInputKeyName(ctrl, InputKey.pageup, padId);
            }
            else if (_system == "wswan" || _system == "wswanc")
            {
                // Y pad like the other emulators : Y1 on RT, Y2 on RB, Y3 on LT, Y4 on LB (ares reads Y1-Y4 from LB, LT, RB, RT)
                vpad["L-Bumper"] = GetInputKeyName(ctrl, InputKey.r2, padId);
                vpad["L-Trigger"] = GetInputKeyName(ctrl, InputKey.pagedown, padId);
                vpad["R-Bumper"] = GetInputKeyName(ctrl, InputKey.l2, padId);
                vpad["R-Trigger"] = GetInputKeyName(ctrl, InputKey.pageup, padId);
            }

            SimpleLogger.Instance.Info("[INFO] Assigned controller " + ctrl.DevicePath + " to player : " + ctrl.PlayerIndex.ToString());
        }

        private static string GetInputKeyName(Controller c, InputKey key, string padId, bool isXinput = false)
        {
            // SDL3 mapping gives the raw numbering read by ares (positional, no Nintendo swap)
            string position;
            if (c.Sdl3Controller != null && sdl3Positions.TryGetValue(key, out position))
            {
                var raw = c.Sdl3Controller.GetRawInput(position);
                if (raw != null)
                    return GetAresBinding(raw, padId);
            }

            Int64 pid;

            // If controller is nintendo, A/B and X/Y are reversed
            bool revertbuttons = (c.VendorID == USB_VENDOR.NINTENDO);

            key = key.GetRevertedAxis(out bool revertAxis);

            var input = c.Config[key];
            if (input != null)
            {
                if (input.Type == "button")
                {
                    pid = input.Id;
                    if (revertbuttons)
                    {
                        switch (pid)
                        {
                            case 0: pid = 1; break;
                            case 1: pid = 0; break;
                            case 2: pid = 3; break;
                            case 3: pid = 2; break;
                        }
                    }

                    if (key == InputKey.down || key == InputKey.up || key == InputKey.left || key == InputKey.right)
                    {
                        switch (pid)
                        {
                            case 11: return padId + "1/1/Lo;;";
                            case 12: return padId + "1/1/Hi;;";
                            case 13: return padId + "1/0/Lo;;";
                            case 14: return padId + "1/0/Hi;;";
                        }
                    }

                    return padId + "3/" + pid + ";;";
                }

                if (input.Type == "axis")
                {
                    if (key == InputKey.down || key == InputKey.up || key == InputKey.left || key == InputKey.right)
                    {
                        key = key.GetRevertedDpadAxis(out revertAxis);
                    }
                    
                    if (input.Id < 4)
                    {
                        pid = input.Id;
                        if (isXinput)
                        {
                            if (pid == 2) pid = 3;
                            else if (pid == 3) pid = 4;
                        }
                        string pval = revertAxis ? "Hi" : "Lo";
                        return padId + "0/" + pid + "/" + pval + ";;";
                    }
                    else if (input.Id == 4)
                    {
                        if (isXinput)
                            return padId + "0/2/Hi;;";
                        else if (key == InputKey.down || key == InputKey.up || key == InputKey.left || key == InputKey.right)
                        {
                            string pval = revertAxis ? "Hi" : "Lo";
                            return padId + "0/4/" + pval + ";;";
                        }
                        else
                            return padId + "0/4/Hi;;";
                    }
                    else if (input.Id == 5)
                    {
                        if (isXinput)
                            return padId + "0/5/Hi;;";
                        else if (key == InputKey.down || key == InputKey.up || key == InputKey.left || key == InputKey.right)
                        {
                            string pval = revertAxis ? "Hi" : "Lo";
                            return padId + "0/4/" + pval + ";;";
                        }
                        else
                            return padId + "0/5/Hi;;";
                    }
                }

                if (input.Type == "hat")
                {
                    pid = input.Value;
                    switch (pid)
                    {
                        case 1: return padId + "1/1/Lo;;";
                        case 2: return padId + "1/0/Hi;;";
                        case 4: return padId + "1/1/Hi;;";
                        case 8: return padId + "1/0/Lo;;";
                    }
                }
            }
            return ";;";
        }

        private static string GetKeyName(InputKey key, InputConfig keyboard)
        {
            var k = keyboard[key];
            if (k != null)
            {
                return "0x1/0/" + SdlToKeyCode(k.Id) + ";;";
            }
            return ";;";
        }

        private static string SdlToKeyCode(long sdlCode)
        {
            switch (sdlCode)
            {
                case 0x1B: return "0";          // Escape
                case 0x4000003A: return "1";    // F1
                case 0x4000003B: return "2";
                case 0x4000003C: return "3";
                case 0x4000003D: return "4";
                case 0x4000003E: return "5";
                case 0x4000003F: return "6";
                case 0x40000040: return "7";
                case 0x40000041: return "8";
                case 0x40000042: return "9";
                case 0x40000043: return "10";
                case 0x40000044: return "11";
                case 0x40000045: return "12";   // F12
                case 0x40000046: return "13";   // Printscreen
                case 0x40000047: return "14";   // Scrolllock
                case 0x31: return "16";          // 1
                case 0x32: return "17";
                case 0x33: return "18";
                case 0x34: return "19";
                case 0x35: return "20";
                case 0x36: return "21";
                case 0x37: return "22";
                case 0x38: return "23";
                case 0x39: return "24";
                case 0x30: return "25";         // 0
                case 0x2D: return "26";         // -
                case 0x3D: return "27";         // =
                case 0x08: return "28";         // Backspace
                case 0x40000049: return "29";   // Insert
                case 0x7F: return "30";         // Delete
                case 0x4000004A: return "31";   // Home
                case 0x4000004D: return "32";   // End
                case 0x4000004B: return "33";   // PageUp
                case 0x4000004E: return "34";   // PageDown
                case 0x61: return "35";         // A
                case 0x62: return "36";
                case 0x63: return "37";
                case 0x64: return "38";
                case 0x65: return "39";
                case 0x66: return "40";
                case 0x67: return "41";
                case 0x68: return "42";
                case 0x69: return "43";
                case 0x6A: return "44";
                case 0x6B: return "45";
                case 0x6C: return "46";
                case 0x6D: return "47";
                case 0x6E: return "48";
                case 0x6F: return "49";
                case 0x70: return "50";
                case 0x71: return "51";
                case 0x72: return "52";
                case 0x73: return "53";
                case 0x74: return "54";
                case 0x75: return "55";
                case 0x76: return "56";
                case 0x77: return "57";
                case 0x78: return "58";
                case 0x79: return "59";
                case 0x7A: return "60";         // Z
                case 0x5B: return "61";         // Left Bracket
                case 0x5D: return "62";         // Right Bracket
                case 0x5C: return "63";         // BackSlash
                case 0x3B: return "64";         // Semicolon
                case 0x27: return "65";         // Apostrophe
                case 0x2C: return "66";         // Comma
                case 0x2E: return "67";         // Period
                case 0x2F: return "68";         // Slash
                case 0x40000059: return "69";   // Keypad 1
                case 0x4000005A: return "70";
                case 0x4000005B: return "71";
                case 0x4000005C: return "72";
                case 0x4000005D: return "73";
                case 0x4000005E: return "74";
                case 0x4000005F: return "75";
                case 0x40000060: return "76";
                case 0x40000061: return "77";
                case 0x40000062: return "78";   // Keypad 0
                case 0x40000063: return "79";   // Point
                case 0x40000058: return "80";   // Enter
                case 0x40000057: return "81";   // Plus
                case 0x40000056: return "82";   // Minus
                case 0x40000055: return "83";   // Multiply
                case 0x40000054: return "84";   // Divide
                case 0x40000039: return "85";   // Capslock
                case 0x40000052: return "86";   // Up
                case 0x40000051: return "87";   // Down
                case 0x40000050: return "88";   // Left
                case 0x4000004F: return "89";   // Right
                case 0x09: return "90";         // Tab
                case 0x0D: return "91";         // Return
                case 0x20: return "92";         // Space
                case 0x400000E1: return "93";   // Left Shift
                case 0x400000E5: return "94";   // Right Shift
                case 0x400000E0: return "95";   // Left Control
                case 0x400000E4: return "96";   // Right Control
                case 0x400000E2: return "97";   // Left ALT
                case 0x400000E6: return "98";   // Right ALT
            }
            return ";;";
        }

        /// <summary>
        /// ares joypad identifier "<SDL3 GUID>/<slot>/", slot = rank among the devices sharing the same identity (ruby/input/joypad/sdl.cpp).
        /// </summary>
        private static string GetAresPadId(Controller ctrl)
        {
            var sdl3 = ctrl.Sdl3Controller;
            if (sdl3 == null)
                return null;

            string identity = GetAresIdentity(sdl3);
            int slot = Sdl3GameController.GetControllers().Count(c => c.EnumerationIndex < sdl3.EnumerationIndex && GetAresIdentity(c) == identity);

            return identity + "/" + slot + "/";
        }

        // ares falls back to vendor/product when SDL3 returns an empty GUID
        private static string GetAresIdentity(Sdl3GameController c)
        {
            string guid = c.GuidString;
            if (!string.IsNullOrEmpty(guid) && guid.Trim('0').Length > 0)
                return guid;

            return "VID:" + c.VendorId + "|PID:" + c.ProductId;
        }

        // ares groups : 0 axis, 1 hat (2n = X, 2n+1 = Y), 3 button
        private static string GetAresBinding(Input input, string padId)
        {
            switch (input.Type)
            {
                case "button":
                    return padId + "3/" + input.Id + ";;";

                case "hat":
                    long hat = input.Id * 2;
                    switch (input.Value)
                    {
                        case 1: return padId + "1/" + (hat + 1) + "/Lo;;";
                        case 2: return padId + "1/" + hat + "/Hi;;";
                        case 4: return padId + "1/" + (hat + 1) + "/Hi;;";
                        case 8: return padId + "1/" + hat + "/Lo;;";
                    }
                    break;

                case "axis":
                    return padId + "0/" + input.Id + (input.Value > 0 ? "/Hi;;" : "/Lo;;");
            }

            return ";;";
        }

        // EmulationStation inputs to the positions of the SDL3 mapping
        static readonly Dictionary<InputKey, string> sdl3Positions = new Dictionary<InputKey, string>()
        {
            { InputKey.a, "south" }, { InputKey.b, "east" }, { InputKey.y, "west" }, { InputKey.x, "north" },
            { InputKey.pageup, "l1" }, { InputKey.pagedown, "r1" }, { InputKey.l2, "l2" }, { InputKey.r2, "r2" },
            { InputKey.l3, "l3" }, { InputKey.r3, "r3" }, { InputKey.select, "select" }, { InputKey.start, "start" },
            { InputKey.up, "up" }, { InputKey.down, "down" }, { InputKey.left, "left" }, { InputKey.right, "right" },
            { InputKey.leftanalogup, "lefty-up" }, { InputKey.leftanalogdown, "lefty-down" }, { InputKey.leftanalogleft, "leftx-left" }, { InputKey.leftanalogright, "leftx-right" },
            { InputKey.rightanalogup, "righty-up" }, { InputKey.rightanalogdown, "righty-down" }, { InputKey.rightanalogleft, "rightx-left" }, { InputKey.rightanalogright, "rightx-right" }
        };

        // Mega Drive layouts : VirtualPad slot of each Fighting Pad button (A = West, B = South, C = East, X = L-Bumper, Y = North, Z = R-Bumper)
        static readonly Dictionary<string, Dictionary<string, InputKey>> mdLayouts = new Dictionary<string, Dictionary<string, InputKey>>()
        {
            { "lr_zc", new Dictionary<string, InputKey>() { { "X..West", InputKey.a }, { "A..South", InputKey.b }, { "B..East", InputKey.pagedown }, { "L-Bumper", InputKey.y }, { "Y..North", InputKey.x }, { "R-Bumper", InputKey.pageup } } },
            { "lr_yz", new Dictionary<string, InputKey>() { { "X..West", InputKey.y }, { "A..South", InputKey.a }, { "B..East", InputKey.b }, { "L-Bumper", InputKey.x }, { "Y..North", InputKey.pageup }, { "R-Bumper", InputKey.pagedown } } },
            { "lr_yb", new Dictionary<string, InputKey>() { { "X..West", InputKey.a }, { "A..South", InputKey.pagedown }, { "B..East", InputKey.b }, { "L-Bumper", InputKey.y }, { "Y..North", InputKey.pageup }, { "R-Bumper", InputKey.x } } },
            { "lr_by", new Dictionary<string, InputKey>() { { "X..West", InputKey.a }, { "A..South", InputKey.pageup }, { "B..East", InputKey.b }, { "L-Bumper", InputKey.y }, { "Y..North", InputKey.pagedown }, { "R-Bumper", InputKey.x } } }
        };

        static readonly List<string> virtualPadButtons = new List<string>()
        {
            "Pad.Up", "Pad.Down", "Pad.Left", "Pad.Right",
            "Select", "Start", "A..South", "B..East", "X..West", "Y..North",
            "L-Bumper", "R-Bumper", "L-Trigger", "R-Trigger", "L-Stick..Click", "R-Stick..Click",
            "L-Up", "L-Down", "L-Left", "L-Right", "R-Up", "R-Down", "R-Left", "R-Right"
        };

        static readonly List<string> mouseButtons = new List<string>()
        {
            "X", "Y", "Left", "Middle", "Right", "Extra"
        };
    }
}
