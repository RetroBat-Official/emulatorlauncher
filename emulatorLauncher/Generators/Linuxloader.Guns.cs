using EmulatorLauncher.Common;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.Common.Lightguns;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace EmulatorLauncher
{
    partial class LinuxloaderGenerator
    {
        private bool _demulshooter = false;
        private string _ushootTemplate;
        private UShootInputs _ushootInputs;
        private RawLightgun[] _ushootGuns;

        private void ConfigureLindberghGuns(IniFile ini, string system, bool autoconfOff = false)
        {
            bool configGuns = SystemConfig.getOptBoolean("use_guns");
            bool gunindexrevert = SystemConfig.getOptBoolean("gun_index_revert");

            var guns = RawLightgun.GetRawLightguns();

            if (configGuns)
                ConfigureGunButtons(ini, guns, autoconfOff);

            if (guns.Length < 1)
                return;
            else
                SimpleLogger.Instance.Info("[GUNS] Found " + guns.Length + " usable guns.");

            if (guns.Any(g => g.Type == RawLighGunType.SindenLightgun))
            {
                Guns.StartSindenSoftware();
            }

            var gun1 = guns.Length > 0 ? guns[0] : null;
            var gun2 = guns.Length > 1 ? guns[1] : null;
            var gun3 = guns.Length > 2 ? guns[2] : null;
            var gun4 = guns.Length > 3 ? guns[3] : null;

            if (gunindexrevert)
            {
                if (guns.Length > 1)
                {
                    if (guns.Length >= 3)
                    {
                        gun1 = guns[1];
                        gun2 = guns[2];
                        gun3 = guns[0];
                        gun4 = guns.Length > 3 ? guns[3] : null;
                    }
                    else
                    {
                        gun1 = guns[1];
                        gun2 = guns[0];
                    }
                }
            }

            // U-Shoot : started instead of linuxloader (see PrepareUShoot), DemulShooter as fallback
            if (UShoot.IsSelected())
            {
                if (UShoot.IsAvailable())
                    _ushootTemplate = UShoot.FindTemplate("Lindbergh", _romName);

                if (_ushootTemplate != null)
                {
                    _ushootGuns = new[] { gun1, gun2, gun3, gun4 };
                    _ushootInputs = GetUShootInputs(_ushootGuns);
                    return;
                }

                SimpleLogger.Instance.Info("[GUNS] U-Shoot not available for this game, falling back to DemulShooter.");
            }

            // If DemulShooter is enabled, configure it
            if (SystemConfig.getOptBoolean("use_demulshooter") || UShoot.IsSelected())
            {
                _demulshooter = true;
                SimpleLogger.Instance.Info("[INFO] Configuring DemulShooter");
                Demulshooter.StartDemulshooter("linuxloader", system, _romName, gun1, gun2, gun3, gun4);
            }
        }

        #region U-Shoot

        // Game binaries known by linuxloader (games[] in mainShared.c)
        private static readonly string[] _knownElfs = { "a.elf", "abc", "apacheM.elf", "chopperM.elf", "drive.elf", "dsr", "gsevo", "hod4M.elf", "hodexRI.elf",
            "hummer_Master.elf", "id4.elf", "id5.elf", "Jennifer", "lgj_final", "lgjsp_app", "main.exe", "mj4", "q2satl_lind", "ramboM.elf", "vf5", "vsg", "vt3", "vt3_Lindbergh" };

        // Keyboard scancodes (U-Shoot ButtonId)
        private const int ScanUp = 0xE048;
        private const int ScanDown = 0xE050;
        private const int ScanLeft = 0xE04B;
        private const int ScanRight = 0xE04D;

        /// <summary>
        /// Writes U-Shoot settings : U-Shoot starts linuxloader with the RetroBat arguments.
        /// Returns null if U-Shoot can't be used, DemulShooter is then started instead.
        /// </summary>
        private ProcessStartInfo PrepareUShoot(string exe, string args, string gamePath, string system)
        {
            if (_ushootTemplate == null)
                return null;

            var options = new Dictionary<string, string>();

            // U-Shoot passes the ELF first : with a full path, linuxloader uses it instead of -g
            string elfOption = UShoot.GetOptionName(_ushootTemplate, "Game ELF");
            string elf = FindGameElf(gamePath, UShoot.GetBracketHint(elfOption));
            if (elfOption != null && elf != null)
                options[elfOption] = elf;

            string llOptions = UShoot.GetOptionName(_ushootTemplate, "LinuxLoader options");
            if (llOptions != null)
                options[llOptions] = args;

            string testMenu = UShoot.GetOptionName(_ushootTemplate, "TEST Menu");
            if (testMenu != null)
                options[testMenu] = ArcadeStartInTest("ll_testmode") ? "True" : "False";

            string hideConsole = UShoot.GetOptionName(_ushootTemplate, "Hide Console");
            if (hideConsole != null)
                options[hideConsole] = "True";

            var ret = elf != null ? UShoot.Prepare(_ushootTemplate, exe, options, _ushootInputs) : null;
            if (ret != null)
                return ret;

            // DemulShooter as fallback
            SimpleLogger.Instance.Warning("[GUNS] Unable to use U-Shoot (game ELF : " + (elf ?? "not found") + "), falling back to DemulShooter.");
            _ushootTemplate = null;
            _demulshooter = true;
            Demulshooter.StartDemulshooter("linuxloader", system, _romName, _ushootGuns[0], _ushootGuns[1], _ushootGuns[2], _ushootGuns[3]);
            return null;
        }

        private static string FindGameElf(string gamePath, string hint)
        {
            var names = new List<string>();
            if (!string.IsNullOrEmpty(hint))
                names.Add(hint);

            names.AddRange(_knownElfs);

            foreach (var name in names)
            {
                string file = Path.Combine(gamePath, name);
                if (File.Exists(file))
                    return file;
            }

            if (!string.IsNullOrEmpty(hint))
            {
                try { return Directory.GetFiles(gamePath, hint, SearchOption.AllDirectories).FirstOrDefault(); }
                catch { }
            }

            return null;
        }

        /// <summary>
        /// U-Shoot inputs : guns, RetroBat arcade keys (credit 5-8, start 1-4, test 0, service 9) and game buttons from the gun mapping options.
        /// Game inputs not used by a game are ignored by U-Shoot.
        /// </summary>
        private UShootInputs GetUShootInputs(RawLightgun[] guns)
        {
            var inputs = new UShootInputs();

            inputs.AddKey(0, "SERVICE", UShootInputs.Key9);
            inputs.AddKey(0, "TEST", UShootInputs.Key0);
            inputs.AddKey(0, "COIN MECH. 1", UShootInputs.Key5);
            inputs.AddKey(0, "COIN MECH. 2", UShootInputs.Key5 + 1);

            // Shared start button (HOTD4 Special)
            inputs.AddKey(0, "START", UShootInputs.Key1);
            inputs.AddKey(0, "START", UShootInputs.Key1 + 1);

            bool invert = SystemConfig.getOptBoolean("gun_invert");
            string reload = GetGunMapping("ll_gun_reload", "MOUSE_RIGHT_BUTTON");
            string gunButton = GetGunMapping("ll_gun_button", "MOUSE_MIDDLE_BUTTON");
            string action = GetGunMapping("ll_gun_action", "KEY_1");

            for (int i = 0; i < guns.Length; i++)
            {
                int player = i + 1;

                inputs.AddKey(player, "START", UShootInputs.Key1 + i);
                inputs.AddKey(player, "COIN", UShootInputs.Key5 + i);

                var gun = guns[i];
                if (gun == null)
                    continue;

                inputs.AddGunAxes(player, gun);
                AddUShootButton(inputs, player, "TRIGGER", gun, i, "MOUSE_LEFT_BUTTON", invert);
                AddUShootButton(inputs, player, "RELOAD", gun, i, reload, invert);

                foreach (var input in new[] { "GRENADE", "CHANGE WEAPON", "RAGE", "PEDAL", "GUN BUTTON" })
                    AddUShootButton(inputs, player, input, gun, i, gunButton, invert);

                AddUShootButton(inputs, player, "ACTION", gun, i, action, invert);

                // Shared action button (HOTD4 Special)
                AddUShootButton(inputs, 0, "ACTION", gun, i, action, invert);
            }

            // Pedals (2 Spicy), same keys as linuxloader
            inputs.AddKey(1, "PEDAL LEFT", ScanLeft);
            inputs.AddKey(1, "PEDAL RIGHT", ScanRight);

            return inputs;
        }

        private string GetGunMapping(string option, string defaultValue)
        {
            return SystemConfig.isOptSet(option) && !string.IsNullOrEmpty(SystemConfig[option]) ? SystemConfig[option] : defaultValue;
        }

        /// <summary>
        /// Converts a linuxloader gun mapping option value (MOUSE_xxx_BUTTON, KEY_xxx) to a U-Shoot input.
        /// KEY_1 is the start key of the gun player, arrows are for player 1 only (as in linuxloader).
        /// </summary>
        private static void AddUShootButton(UShootInputs inputs, int player, string input, RawLightgun gun, int gunIndex, string mapping, bool invert)
        {
            switch (mapping)
            {
                case "MOUSE_LEFT_BUTTON":
                    inputs.AddGunButton(player, input, gun, invert ? UShootInputs.MouseRight : UShootInputs.MouseLeft);
                    break;
                case "MOUSE_RIGHT_BUTTON":
                    inputs.AddGunButton(player, input, gun, invert ? UShootInputs.MouseLeft : UShootInputs.MouseRight);
                    break;
                case "MOUSE_MIDDLE_BUTTON":
                    inputs.AddGunButton(player, input, gun, UShootInputs.MouseMiddle);
                    break;
                case "KEY_1":
                    inputs.AddKey(player, input, UShootInputs.Key1 + gunIndex);
                    break;
                case "KEY_Up":
                    if (gunIndex == 0)
                        inputs.AddKey(player, input, ScanUp);
                    break;
                case "KEY_Down":
                    if (gunIndex == 0)
                        inputs.AddKey(player, input, ScanDown);
                    break;
            }
        }

        #endregion

        private static readonly List<string> buttonsToMap = new List<string> { "ll_gun_reload", "ll_gun_button", "ll_gun_action" };

        private void ConfigureGunButtons(IniFile ini, RawLightgun[] guns, bool autoconfOff = false)
        {
            // Common section
            if (autoconfOff)
            {
                ini.WriteValue("Common", "ExitGame", "KEY_Escape");
                ini.WriteValue("Common", "P1_Coin", "KEY_5");
                ini.WriteValue("Common", "P2_Coin", "KEY_6");
                ini.WriteValue("Common", "P1_Start", "KEY_1");
                ini.WriteValue("Common", "P2_Start", "KEY_2");
            }

            string triggerButton = "MOUSE_LEFT_BUTTON";
            string reloadButton = "MOUSE_RIGHT_BUTTON";
            string gunButton = "MOUSE_MIDDLE_BUTTON";
            string actionButton = "KEY_1";
            string pedalLeft = "KEY_Left";
            string pedalRight = "KEY_Right";

            foreach (string button in buttonsToMap)
            {
                if (SystemConfig.isOptSet(button) && !string.IsNullOrEmpty(SystemConfig[button]))
                {
                    string mappedButton = SystemConfig[button];
                    switch (button)
                    {
                        case "ll_gun_reload":
                            reloadButton = mappedButton;
                            break;
                        case "ll_gun_button":
                            gunButton = mappedButton;
                            break;
                        case "ll_gun_action":
                            actionButton = mappedButton;
                            break;
                    }
                }
            }

            // Swap left and right clicks (e.g. Wiimote with Nunchuk or WiiZapper on a DolphinBar)
            if (SystemConfig.getOptBoolean("gun_invert"))
            {
                triggerButton = "MOUSE_RIGHT_BUTTON";
                reloadButton = SwapMouseButtons(reloadButton);
                gunButton = SwapMouseButtons(gunButton);
                actionButton = SwapMouseButtons(actionButton);
            }

            // DolphinBar Wiimotes (mode 1 or 2) send keyboard keys. Linuxloader reads all keyboards as one,
            // so player 2 uses other directions. Pedals are moved away from Left/Right (used by start/coin).
            int wiimotes = guns.Count(g => g.Type == RawLighGunType.MayFlashWiimote);
            if (wiimotes > 0)
            {
                bool wiimoteNormal = SystemConfig["WiimoteMode"] == "normal";
                string extraKey = wiimoteNormal ? "KEY_PageUp" : "KEY_Return";
                bool gunButtonDefault = !SystemConfig.isOptSet("ll_gun_button") || string.IsNullOrEmpty(SystemConfig["ll_gun_button"]);

                AppendInput(ini, "Common", "P1_Start", "KEY_Right");
                AppendInput(ini, "Common", "P1_Coin", "KEY_Left");

                // Action button follows start when it is mapped on start key
                if (actionButton == "KEY_1")
                    actionButton = "KEY_1, KEY_Right";

                if (wiimotes == 1)
                {
                    if (gunButtonDefault)
                        gunButton = "KEY_Down";

                    pedalLeft = "KEY_Up";
                    pedalRight = extraKey;
                }
                else
                {
                    AppendInput(ini, "Common", "P2_Start", "KEY_Up");
                    AppendInput(ini, "Common", "P2_Coin", "KEY_Down");

                    if (gunButtonDefault)
                        gunButton = extraKey;

                    pedalLeft = wiimoteNormal ? "KEY_PageDown" : "";
                    pedalRight = "";
                }
            }

            WriteGunAxes(ini);

            ini.WriteValue("Shooting", "P1_Trigger", triggerButton);
            ini.WriteValue("Shooting", "P1_Reload", reloadButton);
            ini.WriteValue("Shooting", "P1_GunButton", gunButton);
            ini.WriteValue("Shooting", "P1_ActionButton", actionButton);
            ini.WriteValue("Shooting", "P1_PedalLeft", pedalLeft);
            ini.WriteValue("Shooting", "P1_PedalRight", pedalRight);
        }

        private static string SwapMouseButtons(string input)
        {
            if (input == "MOUSE_LEFT_BUTTON")
                return "MOUSE_RIGHT_BUTTON";
            if (input == "MOUSE_RIGHT_BUTTON")
                return "MOUSE_LEFT_BUTTON";
            return input;
        }

        /// <summary>
        /// Adds an input to a comma separated binding list (controls.ini), without duplicates.
        /// </summary>
        private static void AppendInput(IniFile ini, string section, string key, string input)
        {
            string value = ini.GetValue(section, key);
            if (string.IsNullOrEmpty(value))
            {
                ini.WriteValue(section, key, input);
                return;
            }

            var inputs = value.Split(',').Select(v => v.Trim()).Where(v => v.Length > 0).ToList();
            if (!inputs.Contains(input))
                inputs.Add(input);

            ini.WriteValue(section, key, string.Join(", ", inputs));
        }
    }
}
