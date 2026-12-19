using EmulatorLauncher.Common;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.FileFormats;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace EmulatorLauncher.Libretro
{
    partial class LibRetroGenerator : Generator
    {
        private static int _playerCount = 1;
        private static int _maxCount = 2;
        private static string _gameRemapName = null;
        private bool _noRemap = false;
        private static List<string> _cfgFilesToRestore = new List<string>();
        private Dictionary<string, string> InputRemap = new Dictionary<string, string>();

        static readonly List<string> systemButtonInvert = new List<string>()
            { "gb", "gb2players", "gba", "gbc", "gbc2players", "sgb", "sgb-msu", "sgb-msu1", "gb-msu", "gb-msu1",
            "snes", "snes-msu", "snes-msu1", "superfamicom", "satellaview", "sufami", "sgb", "sgb-msu1", "sfc" };
        static readonly List<string> systemButtonRotate = new List<string>() { "famicom", "nes", "fds", "mastersystem", "gamegear", "sg1000", "multivision" };
        static readonly List<string> systemMegadrive = new List<string>() { "genesis", "genesis-msu", "megadrive", "megacd", "megadrive-msu", "sega32x", "segacd" };
        static readonly List<string> systemMSX = new List<string>() { "msx1", "msx2", "msx2+", "msxturbor" };
        static readonly List<string> systemNES = new List<string>() { "nes", "fds", "famicom" };
        static readonly List<string> systemN64 = new List<string>() { "n64", "n64dd" };
        static readonly List<string> systemFBneo = new List<string>() { "cave", "cps1", "cps2", "cps3", "fbneo", "neogeo" };
        static readonly List<string> systemGameboy = new List<string>() { "gb", "gb2players", "gbc", "gbc2players", "sgb", "sgb-msu", "sgb-msu1", "gb-msu", "gb-msu1" };
        static readonly List<string> megadrive3ButtonsList = new List<string>() { "2", "257", "1025", "1537", "773" };
        static readonly List<string> coreNoRemap = new List<string>() { "mednafen_snes" };

        /// <summary>
        /// Called from libretro core options: generate input remap for the core.
        /// Specifics for MAME
        /// Specifics for a few systems or based on enabled features.
        /// Specifics per game, per core or per system based on yml file in inputmapping folder.
        /// Some default 
        /// </summary>
        /// <param name="system"></param>
        /// <param name="core"></param>
        /// <param name="inputremap"></param>
        /// <param name="coreSettings"></param>
        /// <param name="mameAuto"></param>
        public static void GenerateCoreInputRemap(string system, string core, Dictionary<string, string> inputremap, ConfigFile coreSettings, bool mameAuto = false)
        {
            if (Program.SystemConfig.isOptSet("disableautocontrollers") && Program.SystemConfig["disableautocontrollers"] == "1")
                return;

            if (_noCoreRemap)
                return;

            _playerCount = Program.Controllers.Count;
            _maxCount = _playerCount + 2;

            if (Program.SystemConfig.getOptBoolean("force1pOnly"))
            {
                if (coreToP2Device.ContainsKey(core))
                {
                    for (int i = 3; i < _maxCount + 1; i++)
                        inputremap["input_libretro_device_p" + i] = "0";
                }
                else
                {
                    for (int i = 2; i < _maxCount + 1; i++)
                        inputremap["input_libretro_device_p" + i] = "0";
                }
            }

            if (_playerCount == 0)
                return;

            string romName = null;
            string rom = Program.SystemConfig["rom"];
            if (!string.IsNullOrEmpty(rom) && File.Exists(rom))
                romName = System.IO.Path.GetFileNameWithoutExtension(rom);
            if (romName == null)
                romName = system;

            MessSystem messSystem = null;

            if (core == "mame")
            {
                bool nooverride = Program.SystemConfig.getOptBoolean("mame_user_cfg");
                
                // default
                string defaultcfgFile = Path.Combine(Program.AppConfig.GetFullPath("saves"), "mame", "cfg", "default.cfg");
                string defaultctrlFile = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "system", "resources", "inputmapping", "lr-mame", "default.cfg");

                // default.cfg carries the UI ports (hotkeys) : always managed by RetroBat, even under mame_user_cfg
                if (!File.Exists(defaultcfgFile) && File.Exists(defaultctrlFile) && !mameAuto)
                {
                    // Minimal file, UI ports of the selected layout are injected below
                    try
                    {
                        new XDocument(
                        new XDeclaration("1.0", "utf-8", null),
                        new XElement("mameconfig",
                        new XAttribute("version", "10"),
                        new XElement("system", new XAttribute("name", "default"))))
                        .Save(defaultcfgFile);
                    }
                    catch { }
                }

                if (File.Exists(defaultcfgFile))
                    DeleteDefaultInputincfgFile(defaultcfgFile, defaultctrlFile);
                else
                    SimpleLogger.Instance.Info("[INFO] No default.cfg to write.");

                messSystem = MessSystem.GetMessSystem(system, Program.SystemConfig["subcore"]);

                // Per system/game
                string cfgName = GetMameCfgName(messSystem, romName);
                string cfgFile = Path.Combine(Program.AppConfig.GetFullPath("saves"), "mame", "cfg", cfgName + ".cfg");
                string ctrlFile = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "system", "resources", "inputmapping", "lr-mame", cfgName + ".cfg");

                if (!File.Exists(ctrlFile))
                {
                    string cfgDir = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "system", "resources", "inputmapping", "lr-mame");

                    // Clone without its own file: use the parent set file
                    string parent = GetMameParentRom(cfgName);
                    string parentFile = string.IsNullOrEmpty(parent) ? null : Path.Combine(cfgDir, parent + ".cfg");

                    ctrlFile = parentFile != null && File.Exists(parentFile) ? parentFile : null;
                }

                SimpleLogger.Instance.Info("[INFO] MAME cfg file : " + cfgFile);
                SimpleLogger.Instance.Info("[INFO] MAME reference ctrl file : " + (ctrlFile ?? "none"));

                // Promote the last session's cfg as the user cfg, once, when the user opted in
                bool hasUserInput = HasInputPorts(cfgFile);

                if (nooverride && !hasUserInput)
                {
                    string promote = Path.Combine(Program.AppConfig.GetFullPath("saves"), "mame", "cfgbackup", Path.GetFileName(cfgFile));
                    if (File.Exists(promote))
                    {
                        SimpleLogger.Instance.Info("[INFO] Promoting last session cfg to user cfg : " + promote);
                        try { File.Copy(promote, cfgFile, true); } catch { }
                    }
                }

                bool hasCtrl = ctrlFile != null && File.Exists(ctrlFile);

                if (!hasUserInput && !hasCtrl)
                    SimpleLogger.Instance.Info("[INFO] Nothing to inject and no user input ports, skipping MAME cfg handling.");
                else if (!File.Exists(cfgFile) && hasCtrl && !mameAuto && !nooverride)
                {
                    // Create a minimal cfg with the correct machine name, then inject through the same path
                    // as an existing file : UI ports must go to default.cfg, not to the game cfg
                    try
                    {
                        new XDocument(
                        new XDeclaration("1.0", "utf-8", null),
                        new XElement("mameconfig",
                        new XAttribute("version", "10"),
                        new XElement("system", new XAttribute("name", cfgName))))
                        .Save(cfgFile);
                    }
                    catch { }

                    DeleteInputincfgFile(cfgFile, ctrlFile, defaultcfgFile);
                }
                else if (File.Exists(cfgFile) && !nooverride && !mameAuto)
                    DeleteInputincfgFile(cfgFile, ctrlFile, defaultcfgFile);
                else if (nooverride && hasCtrl && File.Exists(cfgFile))
                {
                    SimpleLogger.Instance.Info("[INFO] User cfg preserved, injecting UI ports only into default.cfg.");
                    DeleteInputincfgFile(cfgFile, ctrlFile, defaultcfgFile, true);
                }
                else
                    SimpleLogger.Instance.Info("[INFO] MAME cfg left untouched (user cfg or MAME auto profiles).");
            }

            bool remapFromFile = SetupCoreGameRemaps(system, core, romName, inputremap, coreSettings, mameAuto, messSystem);
            if (core == "cap32")
                remapFromFile = SetupAmstradRemaps(system, core, romName, inputremap, coreSettings);
            if (remapFromFile)
                return;

            bool invertButtons = systemButtonInvert.Contains(system) && Program.Features.IsSupported("buttonsInvert") && Program.SystemConfig.getOptBoolean("buttonsInvert");
            bool rotateButtons = systemButtonRotate.Contains(system) && Program.Features.IsSupported("rotate_buttons") && Program.SystemConfig.getOptBoolean("rotate_buttons");

            for (int i = 1; i <= _playerCount; i++)
            {
                if (invertButtons && !coreNoRemap.Contains(core))
                {
                    inputremap["input_player" + i + "_btn_a"] = "0";
                    inputremap["input_player" + i + "_btn_b"] = "8";
                    inputremap["input_player" + i + "_btn_x"] = "1";
                    inputremap["input_player" + i + "_btn_y"] = "9";
                }
                
                #region atari800
                if (core == "atari800")
                {
                    inputremap["input_player" + i + "_btn_a"] = "0";
                    inputremap["input_player" + i + "_btn_b"] = "8";

                    if (system == "atari5200")
                    {
                        inputremap["input_player" + i + "_btn_x"] = "1";
                        inputremap["input_player" + i + "_btn_y"] = "9";
                    }
                }
                #endregion

                #region 3do
                if (system == "3do")
                {
                    inputremap["input_player" + i + "_btn_x"] = "-1";
                    inputremap["input_player" + i + "_analog_dpad_mode"] = "0";

                    // Left stick on the D-pad, except for the flightstick (257) which reads the analog sticks
                    if (Program.SystemConfig["opera_controller" + i] != "257")
                    {
                        inputremap["input_player" + i + "_stk_l_x+"] = "7";
                        inputremap["input_player" + i + "_stk_l_x-"] = "6";
                        inputremap["input_player" + i + "_stk_l_y+"] = "5";
                        inputremap["input_player" + i + "_stk_l_y-"] = "4";
                    }
                }
                #endregion

                #region 3ds
                if (system == "3ds")
                {
                    inputremap["input_player" + i + "_btn_l3"] = "15";
                    inputremap["input_player" + i + "_btn_r3"] = "-1";

                    if (Program.SystemConfig.getOptBoolean("gamepadbuttons"))
                    {
                        inputremap["input_player" + i + "_btn_a"] = "0";
                        inputremap["input_player" + i + "_btn_b"] = "8";
                        inputremap["input_player" + i + "_btn_x"] = "1";
                        inputremap["input_player" + i + "_btn_y"] = "9";
                    }
                }
                #endregion

                #region colecovision, vectrex
                // Cores reading the left stick themselves (keys 9 / 0, analog joystick) : no D-pad on the left stick
                if ((core == "gearcoleco" || core == "vecx") && !Program.SystemConfig.isOptSet("analogToDpad"))
                    inputremap["input_player" + i + "_analog_dpad_mode"] = "0";
                #endregion

                #region dreamcast
                if (system == "dreamcast")
                {
                    if (Program.SystemConfig.getOptBoolean("dreamcast_use_shoulders"))
                    {
                        inputremap["input_player" + i + "_btn_l"] = "12";
                        inputremap["input_player" + i + "_btn_l2"] = "-1";
                        inputremap["input_player" + i + "_btn_r"] = "13";
                        inputremap["input_player" + i + "_btn_r2"] = "-1";
                    }
                }
                #endregion

                #region gameboy
                if (systemGameboy.Contains(system))
                {
                    if (Program.SystemConfig.isOptSet("gb_remap_select") && !string.IsNullOrEmpty(Program.SystemConfig["gb_remap_select"]))
                    {
                        string button = Program.SystemConfig["gb_remap_select"];
                        string buttonKey = "input_player" + i + "_btn_" + button;
                        inputremap[buttonKey] = "2";
                    }
                }
                #endregion

                #region gamecube
                if (system == "gamecube")
                {
                    bool positional = Program.Features.IsSupported("gamecube_buttons") && Program.SystemConfig.isOptSet("gamecube_buttons") && Program.SystemConfig["gamecube_buttons"] == "position";
                    bool revertAB = Program.Features.IsSupported("gamecube_buttons") && Program.SystemConfig.isOptSet("gamecube_buttons") && Program.SystemConfig["gamecube_buttons"] == "reverse_ab";
                    bool xboxPositions = Program.Features.IsSupported("gamecube_buttons") && Program.SystemConfig.isOptSet("gamecube_buttons") && Program.SystemConfig["gamecube_buttons"] == "xbox";
                    bool digitalTriggers = Program.Features.IsSupported("gamepaddigitaltriggers") && Program.SystemConfig.isOptSet("gamepaddigitaltriggers") && Program.SystemConfig.getOptBoolean("gamepaddigitaltriggers");

                    inputremap["input_player" + i + "_btn_l3"] = "-1";
                    inputremap["input_player" + i + "_btn_r3"] = "-1";

                    if (positional)
                    {
                        inputremap["input_player" + i + "_btn_a"] = "9";
                        inputremap["input_player" + i + "_btn_b"] = "8";
                        inputremap["input_player" + i + "_btn_x"] = "1";
                        inputremap["input_player" + i + "_btn_y"] = "0";
                        if (!digitalTriggers)
                        {
                            inputremap["input_player" + i + "_btn_l2"] = "14";
                            inputremap["input_player" + i + "_btn_r2"] = "15";
                        }
                    }

                    else if (xboxPositions)
                    {
                        inputremap["input_player" + i + "_btn_a"] = "0";
                        inputremap["input_player" + i + "_btn_b"] = "8";
                        inputremap["input_player" + i + "_btn_x"] = "1";
                        inputremap["input_player" + i + "_btn_y"] = "9";
                        if (!digitalTriggers)
                        {
                            inputremap["input_player" + i + "_btn_l2"] = "14";
                            inputremap["input_player" + i + "_btn_r2"] = "15";
                        }
                    }

                    else if (revertAB)
                    {
                        inputremap["input_player" + i + "_btn_x"] = "1";
                        inputremap["input_player" + i + "_btn_y"] = "9";
                        if (!digitalTriggers)
                        {
                            inputremap["input_player" + i + "_btn_l2"] = "14";
                            inputremap["input_player" + i + "_btn_r2"] = "15";
                        }
                    }

                    else
                    {
                        if (!digitalTriggers)
                        {
                            inputremap["input_player" + i + "_btn_l2"] = "14";
                            inputremap["input_player" + i + "_btn_r2"] = "15";
                        }
                        inputremap["input_player" + i + "_btn_l3"] = "-1";
                        inputremap["input_player" + i + "_btn_r3"] = "-1";
                    }
                }
                #endregion

                #region gamegear
                if (system == "gamegear")
                {
                    if (core == "fbneo")
                    {
                        inputremap["input_player" + i + "_btn_a"] = "0";
                        inputremap["input_player" + i + "_btn_b"] = "8";
                    }
                }
                #endregion

                #region intellivision
                // FreeIntv: Left action on south and Right action on east, like BizHawk and jzIntv
                if (system == "intellivision" && core == "freeintv")
                {
                    inputremap["input_player" + i + "_btn_a"] = "0";
                    inputremap["input_player" + i + "_btn_b"] = "8";
                }
                #endregion

                #region lynx
                // Align all cores on Handy: A east, B south, Option 1 on L, Option 2 on R
                if (system == "lynx")
                {
                    if (core == "mednafen_lynx")
                    {
                        inputremap["input_player" + i + "_btn_l"] = "11";
                        inputremap["input_player" + i + "_btn_r"] = "10";
                    }
                    else if (core == "holani")
                    {
                        inputremap["input_player" + i + "_btn_a"] = "0";
                        inputremap["input_player" + i + "_btn_b"] = "8";
                    }
                }
                #endregion

                #region mastersystem, gamegear, sg1000, multivision
                if ((system == "mastersystem" || system == "gamegear" || system == "sg1000" || system == "multivision") && rotateButtons)
                {
                    if (core == "fbneo")
                    {
                        inputremap["input_player" + i + "_btn_a"] = "-1";
                        inputremap["input_player" + i + "_btn_b"] = "8";
                        inputremap["input_player" + i + "_btn_y"] = "0";
                    }
                    else
                    {
                        inputremap["input_player" + i + "_btn_a"] = "-1";
                        inputremap["input_player" + i + "_btn_b"] = "8";
                        inputremap["input_player" + i + "_btn_x"] = "-1";
                        inputremap["input_player" + i + "_btn_y"] = "0";
                    }
                }
                #endregion

                #region megadrive
                // 3 button pads keep the default layout (GPGX controller type, PicoDrive 3 button option)
                bool md3Buttons = core == "picodrive" ? Program.SystemConfig.getOptBoolean("md_3buttons") : megadrive3ButtonsList.Contains(Program.SystemConfig["genesis_plus_gx_controller"]);

                if (systemMegadrive.Contains(system) && !md3Buttons)
                {
                    switch (core)
                    {
                        case "genesis_plus_gx":
                        case "genesis_plus_gx_expanded":
                        case "genesis_plus_gx_wide":
                        case "picodrive":
                            if (Program.SystemConfig["megadrive_control_layout"] == "lr_zc")
                            {
                                inputremap["input_player" + i + "_btn_a"] = "0";
                                inputremap["input_player" + i + "_btn_b"] = "1";
                                inputremap["input_player" + i + "_btn_l"] = "11";
                                inputremap["input_player" + i + "_btn_r"] = "8";
                                inputremap["input_player" + i + "_btn_y"] = "10";
                            }
                            else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yz")
                            {
                                inputremap["input_player" + i + "_btn_l"] = "9";
                                inputremap["input_player" + i + "_btn_x"] = "10";
                            }
                            else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yb")
                            {
                                inputremap["input_player" + i + "_btn_b"] = "1";
                                inputremap["input_player" + i + "_btn_l"] = "9";
                                inputremap["input_player" + i + "_btn_r"] = "0";
                                inputremap["input_player" + i + "_btn_x"] = "11";
                                inputremap["input_player" + i + "_btn_y"] = "10";
                            }
                            else if (Program.SystemConfig["megadrive_control_layout"] == "lr_by")
                            {
                                inputremap["input_player" + i + "_btn_b"] = "1";
                                inputremap["input_player" + i + "_btn_l"] = "0";
                                inputremap["input_player" + i + "_btn_r"] = "9";
                                inputremap["input_player" + i + "_btn_x"] = "11";
                                inputremap["input_player" + i + "_btn_y"] = "10";
                            }
                            break;
                        case "fbneo":
                            if (Program.SystemConfig["megadrive_control_layout"] == "lr_zc")
                            {
                                break;
                            }
                            else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yz")
                            {
                                inputremap["input_player" + i + "_btn_a"] = "11";
                                inputremap["input_player" + i + "_btn_b"] = "8";
                                inputremap["input_player" + i + "_btn_l"] = "9";
                                inputremap["input_player" + i + "_btn_r"] = "10";
                                inputremap["input_player" + i + "_btn_x"] = "1";
                                inputremap["input_player" + i + "_btn_y"] = "0";
                            }
                            else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yb")
                            {
                                inputremap["input_player" + i + "_btn_a"] = "11";
                                inputremap["input_player" + i + "_btn_l"] = "9";
                                inputremap["input_player" + i + "_btn_r"] = "8";
                                inputremap["input_player" + i + "_btn_x"] = "10";
                            }
                            else if (Program.SystemConfig["megadrive_control_layout"] == "lr_by")
                            {
                                inputremap["input_player" + i + "_btn_a"] = "11";
                                inputremap["input_player" + i + "_btn_l"] = "8";
                                inputremap["input_player" + i + "_btn_r"] = "9";
                                inputremap["input_player" + i + "_btn_x"] = "10";
                            }
                            else
                            {
                                inputremap["input_player" + i + "_btn_a"] = "11";
                                inputremap["input_player" + i + "_btn_b"] = "8";
                                inputremap["input_player" + i + "_btn_l"] = "1";
                                inputremap["input_player" + i + "_btn_r"] = "10";
                                inputremap["input_player" + i + "_btn_y"] = "0";
                            }
                            break;
                    }
                }
                else if (systemMegadrive.Contains(system))
                {
                    if (core == "fbneo")
                    {
                        inputremap["input_player" + i + "_btn_l"] = "9";
                        inputremap["input_player" + i + "_btn_r"] = "10";
                        inputremap["input_player" + i + "_btn_x"] = "11";
                    }
                }
                #endregion

                #region neogeocd
                if (system == "neogeocd")
                {
                    if (core == "neocd")
                    {
                        inputremap["input_player" + i + "_btn_l"] = "14";
                        inputremap["input_player" + i + "_btn_l2"] = "15";
                        inputremap["input_player" + i + "_btn_l3"] = "-1";
                        inputremap["input_player" + i + "_btn_r"] = "12";
                        inputremap["input_player" + i + "_btn_r3"] = "-1";
                    }
                }
                #endregion

                #region fbneo
                if (systemFBneo.Contains(system))
                {
                    if (core == "fbneo" && Program.SystemConfig.isOptSet("fbneo_controller") && !string.IsNullOrEmpty(Program.SystemConfig["fbneo_controller"]))
                    {
                        string layout = Program.SystemConfig["fbneo_controller"];
                        if (layout.StartsWith("custom_"))
                        {
                            switch (layout)
                            {
                                case "custom_4bmini":
                                    inputremap["input_player" + i + "_btn_a"] = "9";
                                    inputremap["input_player" + i + "_btn_b"] = "8";
                                    inputremap["input_player" + i + "_btn_x"] = "0";
                                    inputremap["input_player" + i + "_btn_y"] = "1";
                                    inputremap["input_player" + i + "_btn_l"] = "10";
                                    inputremap["input_player" + i + "_btn_l2"] = "11";
                                    inputremap["input_player" + i + "_btn_r"] = "12";
                                    inputremap["input_player" + i + "_btn_r2"] = "13";
                                    break;
                                case "custom_6b":
                                    inputremap["input_player" + i + "_btn_a"] = "11";
                                    inputremap["input_player" + i + "_btn_b"] = "8";
                                    inputremap["input_player" + i + "_btn_x"] = "1";
                                    inputremap["input_player" + i + "_btn_y"] = "9";
                                    inputremap["input_player" + i + "_btn_l"] = "13";
                                    inputremap["input_player" + i + "_btn_l2"] = "12";
                                    inputremap["input_player" + i + "_btn_r"] = "0";
                                    inputremap["input_player" + i + "_btn_r2"] = "10";
                                    break;
                                case "custom_8b_top":
                                    inputremap["input_player" + i + "_btn_a"] = "8";
                                    inputremap["input_player" + i + "_btn_b"] = "0";
                                    inputremap["input_player" + i + "_btn_x"] = "1";
                                    inputremap["input_player" + i + "_btn_y"] = "9";
                                    inputremap["input_player" + i + "_btn_l"] = "10";
                                    inputremap["input_player" + i + "_btn_l2"] = "11";
                                    inputremap["input_player" + i + "_btn_r"] = "12";
                                    inputremap["input_player" + i + "_btn_r2"] = "13";
                                    break;
                                case "custom_8b_bottom":
                                    inputremap["input_player" + i + "_btn_a"] = "10";
                                    inputremap["input_player" + i + "_btn_b"] = "11";
                                    inputremap["input_player" + i + "_btn_x"] = "12";
                                    inputremap["input_player" + i + "_btn_y"] = "13";
                                    inputremap["input_player" + i + "_btn_l"] = "8";
                                    inputremap["input_player" + i + "_btn_l2"] = "0";
                                    inputremap["input_player" + i + "_btn_r"] = "1";
                                    inputremap["input_player" + i + "_btn_r2"] = "9";
                                    break;
                                case "custom_8b_mvs2":
                                    inputremap["input_player" + i + "_btn_a"] = "8";
                                    inputremap["input_player" + i + "_btn_b"] = "10";
                                    inputremap["input_player" + i + "_btn_x"] = "1";
                                    inputremap["input_player" + i + "_btn_y"] = "9";
                                    inputremap["input_player" + i + "_btn_l"] = "11";
                                    inputremap["input_player" + i + "_btn_l2"] = "0";
                                    inputremap["input_player" + i + "_btn_r"] = "12";
                                    inputremap["input_player" + i + "_btn_r2"] = "13";
                                    break;
                            }
                        }
                    }
                }
                #endregion

                #region N64
                if (systemN64.Contains(system))
                {
                    if (Program.SystemConfig.isOptSet("lr_n64_buttons") && Program.SystemConfig["lr_n64_buttons"] == "xbox")
                    {
                        inputremap["input_player" + i + "_btn_a"] = "1";
                        inputremap["input_player" + i + "_btn_r2"] = "-1";
                        inputremap["input_player" + i + "_btn_x"] = "-1";
                        inputremap["input_player" + i + "_btn_y"] = "-1";
                    }
                }
                #endregion

                #region NES
                if (systemNES.Contains(system))
                {
                    if (core == "fceumm")
                    {
                        if (Program.SystemConfig.getOptBoolean("xbox_layout"))
                        {
                            if (Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                            {
                                inputremap["input_player" + i + "_btn_y"] = "9";
                                inputremap["input_player" + i + "_btn_x"] = "1";
                            }
                            else
                            {
                                inputremap["input_player" + i + "_btn_y"] = "-1";
                                inputremap["input_player" + i + "_btn_x"] = "-1";
                            }

                            inputremap["input_player" + i + "_btn_a"] = "0";
                            inputremap["input_player" + i + "_btn_b"] = "8";
                        }
                        else if (!rotateButtons)
                        {
                            if (Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                            {
                                inputremap["input_player" + i + "_btn_a"] = "9";
                                inputremap["input_player" + i + "_btn_x"] = "1";
                            }
                            else
                            {
                                inputremap["input_player" + i + "_btn_a"] = "-1";
                                inputremap["input_player" + i + "_btn_x"] = "-1";
                            }

                            inputremap["input_player" + i + "_btn_b"] = "8";
                            inputremap["input_player" + i + "_btn_y"] = "0";
                        }
                        else if (!Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                        {
                            inputremap["input_player" + i + "_btn_x"] = "-1";
                            inputremap["input_player" + i + "_btn_y"] = "-1";
                        }


                    }

                    if (core == "nestopia")
                    {
                        if (!Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                        {
                            if (Program.SystemConfig.getOptBoolean("xbox_layout"))
                            {
                                if (Program.SystemConfig.getOptBoolean("rotate_buttons"))
                                {
                                    inputremap["input_player" + i + "_btn_x"] = "-1";
                                    inputremap["input_player" + i + "_btn_y"] = "-1";
                                    inputremap["input_player" + i + "_btn_a"] = "0";
                                    inputremap["input_player" + i + "_btn_b"] = "8";
                                }
                                else
                                {
                                    inputremap["input_player" + i + "_btn_a"] = "1";
                                    inputremap["input_player" + i + "_btn_x"] = "-1";
                                    inputremap["input_player" + i + "_btn_y"] = "-1";
                                }
                            }
                            else
                            {
                                if (Program.SystemConfig.getOptBoolean("rotate_buttons"))
                                {
                                    inputremap["input_player" + i + "_btn_x"] = "-1";
                                    inputremap["input_player" + i + "_btn_y"] = "-1";
                                }
                                else
                                {
                                    inputremap["input_player" + i + "_btn_x"] = "-1";
                                    inputremap["input_player" + i + "_btn_a"] = "-1";
                                }
                            }
                        }
                        else if (Program.SystemConfig.getOptBoolean("xbox_layout"))
                        {
                            if (Program.SystemConfig.getOptBoolean("rotate_buttons"))
                            {
                                inputremap["input_player" + i + "_btn_x"] = "1";
                                inputremap["input_player" + i + "_btn_y"] = "9";
                                inputremap["input_player" + i + "_btn_a"] = "0";
                                inputremap["input_player" + i + "_btn_b"] = "8";
                            }
                            else
                            {
                                inputremap["input_player" + i + "_btn_a"] = "1";
                                inputremap["input_player" + i + "_btn_y"] = "8";
                            }
                        }
                    }

                    if (core == "mesen")
                    {
                        if (Program.SystemConfig.getOptBoolean("xbox_layout"))
                        {
                            if (Program.SystemConfig.getOptBoolean("rotate_buttons"))
                            {
                                inputremap["input_player" + i + "_btn_a"] = "0";
                                inputremap["input_player" + i + "_btn_b"] = "8";
                                inputremap["input_player" + i + "_btn_x"] = "1";
                                inputremap["input_player" + i + "_btn_y"] = "9";
                            }
                            else
                            {
                                inputremap["input_player" + i + "_btn_a"] = "1";
                                inputremap["input_player" + i + "_btn_y"] = "8";
                            }
                        }
                    }
                }
                #endregion

                #region openbor
                if (core == "anybor" && Program.SystemConfig["anybor_layout"] == "standalone")
                {
                    // Same layout as the OpenBOR standalone: east = attack 2, north = special, L = attack 4, R = attack 3
                    inputremap["input_player" + i + "_btn_a"] = "9";
                    inputremap["input_player" + i + "_btn_x"] = "8";
                    inputremap["input_player" + i + "_btn_l"] = "11";
                    inputremap["input_player" + i + "_btn_r"] = "10";
                }
                #endregion

                #region psx
                if (system == "psx" && Program.SystemConfig.getOptBoolean("psx_triggerswap"))
                {
                    inputremap["input_player" + i + "_btn_l2"] = "22";
                    inputremap["input_player" + i + "_btn_r2"] = "23";
                }
                #endregion

                #region saturn
                if (system == "saturn")
                {
                    bool switchTriggers = Program.SystemConfig.getOptBoolean("saturn_invert_triggers");
                    if (Program.SystemConfig.isOptSet("saturn_padlayout") && !string.IsNullOrEmpty(Program.SystemConfig["saturn_padlayout"]))
                    {
                        if (core == "yabasanshiro")
                        {
                            switch (Program.SystemConfig["saturn_padlayout"])
                            {
                                case "lr_yz":
                                    if (switchTriggers)
                                    {
                                        inputremap["input_player" + i + "_btn_a"] = "10";
                                        inputremap["input_player" + i + "_btn_b"] = "8";
                                        inputremap["input_player" + i + "_btn_l"] = "12";
                                        inputremap["input_player" + i + "_btn_r"] = "13";
                                        inputremap["input_player" + i + "_btn_x"] = "1";
                                        inputremap["input_player" + i + "_btn_y"] = "0";
                                        inputremap["input_player" + i + "_btn_l2"] = "9";
                                        inputremap["input_player" + i + "_btn_r2"] = "11";
                                    }
                                    else
                                    {
                                        inputremap["input_player" + i + "_btn_a"] = "10";
                                        inputremap["input_player" + i + "_btn_b"] = "8";
                                        inputremap["input_player" + i + "_btn_l"] = "9";
                                        inputremap["input_player" + i + "_btn_x"] = "1";
                                        inputremap["input_player" + i + "_btn_y"] = "0";
                                    }
                                    break;
                                case "lr_xz":
                                    if (switchTriggers)
                                    {
                                        inputremap["input_player" + i + "_btn_a"] = "10";
                                        inputremap["input_player" + i + "_btn_b"] = "8";
                                        inputremap["input_player" + i + "_btn_l"] = "12";
                                        inputremap["input_player" + i + "_btn_l2"] = "1";
                                        inputremap["input_player" + i + "_btn_r"] = "13";
                                        inputremap["input_player" + i + "_btn_r2"] = "11";
                                        inputremap["input_player" + i + "_btn_y"] = "0";
                                    }
                                    else
                                    {
                                        inputremap["input_player" + i + "_btn_a"] = "10";
                                        inputremap["input_player" + i + "_btn_b"] = "8";
                                        inputremap["input_player" + i + "_btn_l"] = "1";
                                        inputremap["input_player" + i + "_btn_y"] = "0";
                                    }
                                    break;
                                case "lr_zc":
                                    if (switchTriggers)
                                    {
                                        inputremap["input_player" + i + "_btn_l"] = "12";
                                        inputremap["input_player" + i + "_btn_l2"] = "11";
                                        inputremap["input_player" + i + "_btn_r"] = "13";
                                        inputremap["input_player" + i + "_btn_r2"] = "10";
                                    }
                                    break;
                            }
                        }

                        else
                        {
                            switch (Program.SystemConfig["saturn_padlayout"])
                            {
                                case "lr_yz":
                                    if (switchTriggers)
                                    {
                                        inputremap["input_player" + i + "_btn_a"] = "11";
                                        inputremap["input_player" + i + "_btn_b"] = "8";
                                        inputremap["input_player" + i + "_btn_l"] = "12";
                                        inputremap["input_player" + i + "_btn_r"] = "13";
                                        inputremap["input_player" + i + "_btn_x"] = "1";
                                        inputremap["input_player" + i + "_btn_y"] = "0";
                                        inputremap["input_player" + i + "_btn_l2"] = "9";
                                        inputremap["input_player" + i + "_btn_r2"] = "10";
                                    }
                                    else
                                    {
                                        inputremap["input_player" + i + "_btn_a"] = "11";
                                        inputremap["input_player" + i + "_btn_b"] = "8";
                                        inputremap["input_player" + i + "_btn_l"] = "9";
                                        inputremap["input_player" + i + "_btn_r"] = "10";
                                        inputremap["input_player" + i + "_btn_x"] = "1";
                                        inputremap["input_player" + i + "_btn_y"] = "0";
                                    }
                                    break;
                                case "lr_xz":
                                    if (switchTriggers)
                                    {
                                        inputremap["input_player" + i + "_btn_a"] = "11";
                                        inputremap["input_player" + i + "_btn_b"] = "8";
                                        inputremap["input_player" + i + "_btn_l"] = "12";
                                        inputremap["input_player" + i + "_btn_l2"] = "1";
                                        inputremap["input_player" + i + "_btn_r"] = "13";
                                        inputremap["input_player" + i + "_btn_r2"] = "10";
                                        inputremap["input_player" + i + "_btn_y"] = "0";
                                    }
                                    else
                                    {
                                        inputremap["input_player" + i + "_btn_a"] = "11";
                                        inputremap["input_player" + i + "_btn_b"] = "8";
                                        inputremap["input_player" + i + "_btn_l"] = "1";
                                        inputremap["input_player" + i + "_btn_r"] = "10";
                                        inputremap["input_player" + i + "_btn_y"] = "0";
                                    }
                                    break;
                                case "lr_zc":
                                    if (switchTriggers)
                                    {
                                        inputremap["input_player" + i + "_btn_l"] = "12";
                                        inputremap["input_player" + i + "_btn_l2"] = "10";
                                        inputremap["input_player" + i + "_btn_r"] = "13";
                                        inputremap["input_player" + i + "_btn_r2"] = "11";
                                    }
                                    break;
                            }
                        }
                    }
                    else if (core == "yabasanshiro")
                    {
                        if (switchTriggers)
                        {
                            inputremap["input_player" + i + "_btn_l"] = "12";
                            inputremap["input_player" + i + "_btn_l2"] = "11";
                            inputremap["input_player" + i + "_btn_r"] = "13";
                            inputremap["input_player" + i + "_btn_r2"] = "10";
                        }
                        else
                        {
                            inputremap["input_player" + i + "_btn_l"] = "11";
                            inputremap["input_player" + i + "_btn_r"] = "10";
                        }
                    }
                    // Default layout (L/R as Z/C) on other cores: only swap triggers and shoulders
                    else if (switchTriggers)
                    {
                        inputremap["input_player" + i + "_btn_l"] = "12";
                        inputremap["input_player" + i + "_btn_l2"] = "10";
                        inputremap["input_player" + i + "_btn_r"] = "13";
                        inputremap["input_player" + i + "_btn_r2"] = "11";
                    }
                }
                #endregion

                #region segastv
                // Kronos reads Test / Service on L2 / R2: moved to R3 / L3 like the other ST-V emulators
                if (system == "segastv" && core == "kronos")
                {
                    inputremap["input_player" + i + "_btn_r3"] = "12";
                    inputremap["input_player" + i + "_btn_l3"] = "13";
                    inputremap["input_player" + i + "_btn_l2"] = "-1";
                    inputremap["input_player" + i + "_btn_r2"] = "-1";
                }
                #endregion

                #region pico8
                // retro8 reads O on RetroPad A: put it on south like fake08 and PICO-8
                if (core == "retro8")
                {
                    inputremap["input_player" + i + "_btn_a"] = "0";
                    inputremap["input_player" + i + "_btn_b"] = "8";
                }
                #endregion

                #region supracan
                // V-Bear reads the RetroPad with the Super Nintendo layout, the Super A'Can pad has A south and X west
                if (core == "v_bear")
                {
                    inputremap["input_player" + i + "_btn_a"] = "0";
                    inputremap["input_player" + i + "_btn_b"] = "8";
                    inputremap["input_player" + i + "_btn_x"] = "1";
                    inputremap["input_player" + i + "_btn_y"] = "9";
                }
                #endregion

                #region msx
                // blueMSX reads trigger A on RetroPad A: put it on south like openMSX (not for the keyboard map mode of player 1)
                if (core == "bluemsx" && systemMSX.Contains(system) && !(i == 1 && Program.SystemConfig["bluemsx_controller1"] == "513"))
                {
                    inputremap["input_player" + i + "_btn_a"] = "0";
                    inputremap["input_player" + i + "_btn_b"] = "8";
                }
                #endregion
            }

            return;
        }

        private static bool SetupCoreGameRemaps(string system, string core, string romName, Dictionary<string, string> inputremap, ConfigFile coreSettings, bool mameAuto = false, MessSystem messSystem = null)
        {
            List<string> mameArcade = new List<string> { "mame", "hbmame", "neogeo64", "model1", "model2", "model3", "psxarcade", "cave", "segastv", "system32" };
            if (core == null || system == null || romName == null || mameAuto)
                return false;

            // mame2003_plus shares lr-mame mapping file, only when the core controller types are left on auto (RetroPad)
            bool mame2003plus = core == "mame2003_plus";
            if (mame2003plus && (!string.IsNullOrEmpty(Program.SystemConfig["mame_controller1"]) || !string.IsNullOrEmpty(Program.SystemConfig["mame_controller2"])))
                return false;

            // Mapping files by priority: mame2003_plus own file only holds exceptions, other games are read from lr-mame file
            YmlFile lrMameFile = mame2003plus ? LoadCoreMappingFile("mame", system) : null;

            var ymlFiles = new List<YmlFile>() { LoadCoreMappingFile(core, system) };
            if (lrMameFile != null)
                ymlFiles.Add(lrMameFile);

            string controLayout = GetMameControllerLayout();

            // Loop through yml elements, example for mame sf2 with modern8 layout:
            // 1) sf2_modern8
            // 2) sf2
            // 3) parent set (cloneof in arcaderoms.xml): <parent>_modern8, then <parent>
            // 4) default_modern8
            // 5) default
            YmlFile source;
            YmlContainer game = FindGameMapping(ymlFiles, romName, controLayout, out source);

            // Clone without its own entry: use the parent set entry (arcade cores only)
            if (game == null && (core == "mame" || mame2003plus || mameArcade.Contains(system) || system == "naomi" || system == "naomi2" || system == "atomiswave"))
                game = FindGameMapping(ymlFiles, GetMameParentRom(romName), controLayout, out source);

            // "use: default" entry (mame2003_plus exceptions): no per-game mapping for this game
            if (game != null && game["use"] == "default")
                game = null;

            string orgdefsearch = "default";
            string defsearch = null;

            // search default only for arcade systems, not for all MESS systems
            if (messSystem != null && messSystem.Name != null && !mameArcade.Contains(messSystem.Name))
                orgdefsearch = messSystem.Name;

            if (!string.IsNullOrEmpty(controLayout))
                defsearch = orgdefsearch + "_" + controLayout;

            // Default entries are read from the last file (lr-mame file for mame2003_plus)
            if (game == null)
            {
                source = ymlFiles.Last();

                if (!string.IsNullOrEmpty(defsearch))
                    game = source.Elements.Where(c => c.Name == defsearch).FirstOrDefault() as YmlContainer;

                if (game == null)
                    game = source.Elements.Where(c => c.Name == orgdefsearch).FirstOrDefault() as YmlContainer;
            }

            if (game == null)
                return false;

            // lr-mame reads buttons 7 and 8 on L3/R3 (14, 15), mame2003_plus reads them on L2/R2 (12, 13)
            bool lrMameEntry = mame2003plus && source == lrMameFile;

            var buttonMap = new Dictionary<string, string>();

            foreach (var buttonEntry in game.Elements)
            {
                var button = buttonEntry as YmlElement;
                if (button == null)
                    continue;

                string value = button.Value;

                if (lrMameEntry && button.Name.StartsWith("btn_"))
                {
                    if (value == "14")
                        value = "12";
                    else if (value == "15")
                        value = "13";
                }

                buttonMap.Add(button.Name, value);
            }

            if (buttonMap.Count == 0)
                return false;

            // ST-V (Beetle Saturn) : Test / Service on R3 / L3 follow the common option
            bool noTestService = system == "segastv" && core == "mednafen_saturn" && !ArcadeTestService();

            for (int i = 1; i <= _playerCount; i++)
            {
                foreach (var button in buttonMap)
                    inputremap["input_player" + i + "_" + button.Key] = button.Value;

                if (noTestService)
                {
                    inputremap["input_player" + i + "_btn_l3"] = "-1";
                    inputremap["input_player" + i + "_btn_r3"] = "-1";
                }
            }
            _gameRemapName = romName;
            SimpleLogger.Instance.Info("[CORE REMAP] Generated controller configuration based on inputmapping file.");

            return true;
        }

        // First existing mapping file of a core (user folder, then RetroBat), empty if there is none
        private static YmlFile LoadCoreMappingFile(string core, string system)
        {
            string coreMapping = null;

            foreach (var path in mappingPaths)
            {
                string result = path
                    .Replace("{core}", core)
                    .Replace("{system}", system)
                    .Replace("{systempath}", "system")
                    .Replace("{userpath}", "user");

                coreMapping = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), result);

                if (File.Exists(coreMapping))
                    break;
            }

            return YmlFile.Load(coreMapping);
        }

        // Entry of a game for the selected layout (<name>_<layout>, else <name>), from the first file that knows the game
        private static YmlContainer FindGameMapping(List<YmlFile> ymlFiles, string name, string layout, out YmlFile source)
        {
            source = null;

            if (string.IsNullOrEmpty(name))
                return null;

            foreach (YmlFile ymlFile in ymlFiles)
            {
                var game = ymlFile.Elements.Where(c => c.Name == name).FirstOrDefault() as YmlContainer;
                if (game == null)
                    continue;

                source = ymlFile;

                var gameLayout = ymlFile.Elements.Where(c => c.Name == name + "_" + layout).FirstOrDefault() as YmlContainer;
                return gameLayout ?? game;
            }

            return null;
        }

        private void CreateInputRemap(string cleanSystemName, Action<ConfigFile> createRemap)
        {
            if (string.IsNullOrEmpty(cleanSystemName))
                return;
            
            // Don't delete remap file is controller autoconfig is off
            if (SystemConfig.isOptSet("disableautocontrollers") && SystemConfig.getOptBoolean("disableautocontrollers"))
                return;

            DeleteInputRemap(cleanSystemName);
            if (createRemap == null || _noRemap)
                return;

            string dir = Path.Combine(RetroarchPath, "config", "remaps", cleanSystemName);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string remapFilePath = Path.Combine(dir, cleanSystemName + ".rmp");

            var cfg = ConfigFile.FromFile(remapFilePath, new ConfigFileOptions() { CaseSensitive = true });
            createRemap(cfg);
            cfg.Save(remapFilePath, true);
        }

        private void DeleteInputRemap(string cleanSystemName)
        {
            if (string.IsNullOrEmpty(cleanSystemName))
                return;

            // Don't delete remap file is controller autoconfig is off
            if (SystemConfig.isOptSet("disableautocontrollers") && SystemConfig.getOptBoolean("disableautocontrollers"))
                return;

            string dir = Path.Combine(RetroarchPath, "config", "remaps", cleanSystemName);
            string path = Path.Combine(dir, cleanSystemName + ".rmp");
            
            try
            {
                if (File.Exists(path))
                {
                    try { File.Copy(path, path + ".backup", true); } catch { }
                    AddFileForRestoration(path);
                    File.Delete(path);
                }

                if (Directory.Exists(dir) && Directory.GetFiles(dir).Length == 0)
                    Directory.Delete(dir);
            }
            catch { }
        }

        private static void DeleteInputincfgFile(string cfgFile, string ctrlFile, string defaultcfgFile = null, bool uiPortsOnly = false)
        {
            // Backup cfgfile
            string backup = cfgFile + ".backup";
            if (!uiPortsOnly)
            {
                try
                {
                    File.Copy(cfgFile, backup, true);
                    _cfgFilesToRestore.Add(cfgFile);
                }
                catch { }
            }

            string controLayout = GetMameControllerLayout();
            string searchPattern = "_" + controLayout;

            try
            {
                XDocument doc = XDocument.Load(cfgFile);
                XElement gameSystemElement = doc.Root?.Element("system");

                // Keep only DIPSWITCH ports from the existing input
                XElement inputElement = gameSystemElement?.Element("input");

                if (inputElement != null && !uiPortsOnly)
                {
                    inputElement.Elements()
                        .Where(p => (string)p.Attribute("type") != "DIPSWITCH")
                        .Remove();
                }

                List<XElement> allPorts = new List<XElement>();
                List<XElement> keyboards = new List<XElement>();

                if (ctrlFile != null && File.Exists(ctrlFile))
                {
                    XDocument ctrldoc = XDocument.Load(ctrlFile);

                    XElement ctrlSystemElement = null;

                    if (ctrldoc.Root != null)
                    {
                        var systems = ctrldoc.Root.Elements("system");

                        ctrlSystemElement =
                            systems.FirstOrDefault(s =>
                            {
                                var nameAttr = s.Attribute("name");
                                return nameAttr != null &&
                                       nameAttr.Value.EndsWith(searchPattern);
                            })
                            ?? systems.FirstOrDefault();
                    }

                    XElement ctrlinputElement = null;

                    if (ctrlSystemElement != null)
                        ctrlinputElement = ctrlSystemElement.Element("input");

                    if (ctrlinputElement != null && gameSystemElement != null)
                    {
                        allPorts = ctrlinputElement.Elements("port").ToList();
                        keyboards = ctrlinputElement.Elements("keyboard").ToList();

                        var uiPorts = allPorts.Where(p => (string)p.Attribute("type") != null && ((string)p.Attribute("type")).StartsWith("UI"));
                        var nonUIPorts = allPorts.Where(p => (string)p.Attribute("type") != null && !((string)p.Attribute("type")).StartsWith("UI"));

                        if (nonUIPorts.Any() && !uiPortsOnly)
                        {
                            XElement newInput = inputElement;
                            if (newInput == null)
                            {
                                newInput = new XElement("input");
                                gameSystemElement.Add(newInput);
                            }
                            newInput.Add(nonUIPorts);

                            if (keyboards.Any())
                            {
                                foreach (var keyboard in keyboards)
                                    newInput.Add(keyboard);
                            }
                        }

                        if (uiPorts.Any() && defaultcfgFile != null && File.Exists(defaultcfgFile))
                        {
                            XDocument defaultdoc = XDocument.Load(defaultcfgFile);
                            XElement defaultSystemElement = defaultdoc.Root?.Element("system");

                            if (defaultSystemElement != null)
                            {
                                XElement defaultInput = defaultSystemElement?.Descendants("input").FirstOrDefault();

                                if (defaultInput != null)
                                {
                                    var incomingTypes = uiPorts.Select(p => (string)p.Attribute("type")).ToList();
                                    defaultInput.Elements("port").Where(p => incomingTypes.Contains((string)p.Attribute("type"))).Remove();
                                    defaultInput.Add(uiPorts);
                                }
                                else
                                {
                                    defaultInput = new XElement("input", uiPorts);
                                    defaultSystemElement.Add(defaultInput);
                                }
                            }
                            else
                            {
                                defaultSystemElement = new XElement("system", new XAttribute("name", "default"));
                                XElement defaultInput = new XElement("input", uiPorts);
                                defaultSystemElement.Add(defaultInput);
                                defaultdoc.Root?.Add(defaultSystemElement);
                            }

                            defaultdoc.Save(defaultcfgFile);
                        }
                    }
                }
                if (!uiPortsOnly)
                    doc.Save(cfgFile);
            }
            catch { }
        }

        private static void DeleteDefaultInputincfgFile(string cfgFile, string ctrlFile)
        {
            // Backup cfgfile
            string backupDefault = cfgFile + ".backup";
            try
            {
                File.Copy(cfgFile, backupDefault, true);
                _cfgFilesToRestore.Add(cfgFile);
            }
            catch { }

            // Modify cfgfile
            try
            {
                XDocument doc = XDocument.Load(cfgFile);
                XElement gameSystemElement = doc.Root?.Element("system");
                gameSystemElement?.Element("input")?.Remove();

                List<XElement> allPorts = new List<XElement>();

                if (File.Exists(ctrlFile))
                {
                    XDocument ctrldoc = XDocument.Load(ctrlFile);

                    // Pick the block matching the controller layout (default_modern8...), else the first one
                    XElement ctrlSystemElement = null;
                    string layout = GetMameControllerLayout();
                    if (ctrldoc.Root != null)
                    {
                        if (!string.IsNullOrEmpty(layout))
                            ctrlSystemElement = ctrldoc.Root.Elements("system").FirstOrDefault(s => ((string)s.Attribute("name") ?? "").EndsWith("_" + layout));

                        if (ctrlSystemElement == null)
                            ctrlSystemElement = ctrldoc.Root.Element("system");
                    }

                    XElement ctrlinputElement = ctrlSystemElement?.Element("input");

                    if (ctrlinputElement != null && gameSystemElement != null)
                    {
                        allPorts = ctrlinputElement.Elements("port").ToList();

                        // UI ports (hotkeys) and SERVICE (test on key 0)
                        var uiPorts = allPorts.Where(p => (string)p.Attribute("type") != null && (((string)p.Attribute("type")).StartsWith("UI") || (string)p.Attribute("type") == "SERVICE"));

                        if (uiPorts.Any())
                        {
                            XElement newInput = new XElement("input", uiPorts);
                            gameSystemElement.Add(newInput);
                        }
                    }
                }

                doc.Save(cfgFile);
            }
            catch { }
        }

        private static string GetMameControllerLayout()
        {
            string layout = Program.SystemConfig["controller_layout"];
            if (string.IsNullOrEmpty(layout))
                return "";

            // classic8 shares the 6 buttons mapping
            return layout == "classic8" ? "6alternative" : layout;
        }

        private static string _mameParentFor = null;
        private static string _mameParentRom = null;

        // Parent set from arcaderoms.xml (cloneof), null if none. Cached: the file is scanned once per rom
        private static string GetMameParentRom(string romName)
        {
            if (string.IsNullOrEmpty(romName))
                return null;

            if (_mameParentFor != romName)
            {
                _mameParentFor = romName;
                _mameParentRom = Mame64Generator.MameGameInfo.GetGameInfo(romName)?.CloneOf;
            }

            return _mameParentRom;
        }

        /// <summary>
        /// lr-mame remap of the game in libretro_mame.yml (game or parent set, controller layout) : RetroArch button -> RetroPad id.
        /// Null if the game has no entry (default remap).
        /// </summary>
        public static Dictionary<string, string> GetMameGameRemap(string system, string romName)
        {
            return GetCoreGameRemap("mame", system, romName);
        }

        /// <summary>
        /// Remap of an arcade game in libretro_<core>_<system>.yml / libretro_<core>.yml, same search as SetupCoreGameRemaps :
        /// game or parent set, with the controller layout. RetroArch button -> RetroPad id, null if the game has no entry.
        /// </summary>
        public static Dictionary<string, string> GetCoreGameRemap(string core, string system, string romName)
        {
            var ymlFiles = new List<YmlFile>() { LoadCoreMappingFile(core, system) };
            string layout = GetMameControllerLayout();

            YmlContainer game = FindGameMapping(ymlFiles, romName, layout, out _) ?? FindGameMapping(ymlFiles, GetMameParentRom(romName), layout, out _);
            if (game == null || game["use"] == "default")
                return null;

            var ret = new Dictionary<string, string>();
            foreach (var button in game.Elements.OfType<YmlElement>())
                ret[button.Name] = button.Value;

            return ret;
        }

        /// <summary>
        /// mame2003_plus remap of the game, read as a libretro_mame.yml entry (lr-mame button numbers), same search as SetupCoreGameRemaps.
        /// Entries translated in libretro_mame2003_plus.yml give the actions of their lr-mame entry. Null if the game has no per-game mapping.
        /// </summary>
        public static Dictionary<string, string> GetMame2003PlusGameRemap(string system, string romName)
        {
            var lrMameFile = LoadCoreMappingFile("mame", system);
            var ymlFiles = new List<YmlFile>() { LoadCoreMappingFile("mame2003_plus", system), lrMameFile };
            string layout = GetMameControllerLayout();

            foreach (string name in new string[] { romName, GetMameParentRom(romName) })
            {
                var game = FindGameMapping(ymlFiles, name, layout, out YmlFile source);
                if (game == null)
                    continue;

                if (game["use"] == "default")
                    return null;

                if (source != lrMameFile)
                    game = FindGameMapping(new List<YmlFile>() { lrMameFile }, name, layout, out _);

                if (game == null)
                    return null;

                var ret = new Dictionary<string, string>();
                foreach (var button in game.Elements.OfType<YmlElement>())
                    ret[button.Name] = button.Value;

                return ret;
            }

            return null;
        }

        /// <summary>
        /// Game buttons moved by the lr-mame reference cfg (inputmapping\lr-mame, game or parent set) : MAME button -> joystick buttons.
        /// Empty if the cfg does not move game buttons, null if a game button cannot be read.
        /// </summary>
        public static Dictionary<int, List<int>> GetMameCtrlButtons(string romName)
        {
            var ret = new Dictionary<int, List<int>>();

            string cfgDir = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "system", "resources", "inputmapping", "lr-mame");
            string ctrlFile = Path.Combine(cfgDir, romName + ".cfg");
            if (!File.Exists(ctrlFile))
            {
                string parent = GetMameParentRom(romName);
                ctrlFile = string.IsNullOrEmpty(parent) ? null : Path.Combine(cfgDir, parent + ".cfg");
                if (ctrlFile == null || !File.Exists(ctrlFile))
                    return ret;
            }

            try
            {
                // Same block as the cfg injection : controller layout, else the first one
                var systems = XDocument.Load(ctrlFile).Root?.Elements("system");
                var system = systems?.FirstOrDefault(s => ((string)s.Attribute("name") ?? "").EndsWith("_" + GetMameControllerLayout())) ?? systems?.FirstOrDefault();
                var ports = system?.Element("input")?.Elements("port");
                if (ports == null)
                    return ret;

                foreach (var port in ports)
                {
                    var button = Regex.Match((string)port.Attribute("type") ?? "", @"^P1_BUTTON(\d+)$");
                    if (!button.Success)
                        continue;

                    // "JOYCODE_1_BUTTON4 OR JOYCODE_1_BUTTON1", axis or hat codes are not controller buttons
                    string seq = port.Element("newseq")?.Value ?? "";
                    if (!Regex.IsMatch(seq, @"^\s*(JOYCODE_1_\w+|NONE)(\s+OR\s+JOYCODE_1_\w+)*\s*$"))
                        return null;

                    ret[int.Parse(button.Groups[1].Value)] = Regex.Matches(seq, @"JOYCODE_1_BUTTON(\d+)\b").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).ToList();
                }
            }
            catch
            {
                return null;
            }

            return ret;
        }

        private static bool HasInputPorts(string cfgFile)
        {
            if (!File.Exists(cfgFile))
                return false;

            try
            {
                return XDocument.Load(cfgFile).Root?
                    .Element("system")?.Element("input")?
                    .Elements("port").Any() == true;
            }
            catch { return false; }
        }

        private static string GetMameCfgName(MessSystem messSystem, string romName)
        {
            if (Program.SystemConfig.isOptSet("altmodel") && !string.IsNullOrEmpty(Program.SystemConfig["altmodel"]))
                return Program.SystemConfig["altmodel"];

            if (messSystem == null || string.IsNullOrEmpty(messSystem.MachineName) || messSystem.MachineName == "%romname%")
                return romName;

            return messSystem.MachineName;
        }

        static string[] mappingPaths =
        {            
            // User specific
            "{userpath}\\inputmapping\\libretro_{core}_{system}.yml",
            "{userpath}\\inputmapping\\libretro_{core}.yml",
            "{userpath}\\inputmapping\\libretro.yml",

            // RetroBat Default
            "{systempath}\\resources\\inputmapping\\libretro_{core}_{system}.yml",
            "{systempath}\\resources\\inputmapping\\libretro_{core}.yml",
            "{systempath}\\resources\\inputmapping\\libretro.yml"
        };

        static string[] mappingPathsAmstrad =
        {            
            // User specific
            "{userpath}\\inputmapping\\libretro_cap32.json",

            // RetroBat Default
            "{systempath}\\resources\\inputmapping\\libretro_cap32.json"
        };

        private static bool SetupAmstradRemaps(string system, string core, string romName, Dictionary<string, string> inputremap, ConfigFile coreSettings)
        {
            if (core == null || system == null || romName == null)
                return false;

            string coreMapping = null;

            foreach (var path in mappingPathsAmstrad)
            {
                coreMapping = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), path
                    .Replace("{systempath}", "system")
                    .Replace("{userpath}", "user"));

                if (File.Exists(coreMapping))
                    break;
            }

            if (coreMapping == null)
            {
                SimpleLogger.Instance.Info("[CORE REMAP] File for cap32 remap does not exist.");
                return false;
            }

            string json = File.ReadAllText(coreMapping);
            var root = JsonConvert.DeserializeObject<Root>(json);

            var game = root.Games.FirstOrDefault(g => g.Roms != null &&g.Roms.Any(r => r.Equals(romName, StringComparison.OrdinalIgnoreCase)));
            if (game == null)
            {
                SimpleLogger.Instance.Info("[CORE REMAP] No remap found for game: " + romName + ", trying to normalize name");
                string normalized = Normalize(romName);

                game = root.Games.FirstOrDefault(g => g.Name == normalized);
                if (game == null)
                    SimpleLogger.Instance.Info("[CORE REMAP] No remap found for normalized game: " + normalized);
            }

            if (game == null)
                return false;

            if (game.Input == null)
            {
                SimpleLogger.Instance.Info("[CORE REMAP] Cap32 game found in remap file but there is no remap lines.");
                return false;
            }

            if (game != null && game.Input != null)
            {
                foreach (var button in game.Input)
                {
                    inputremap[button.Key] = button.Value;
                }
            }
            
            _gameRemapName = romName;
            SimpleLogger.Instance.Info("[CORE REMAP] Generated controller configuration based on inputmapping file.");

            return true;
        }

        class Root
        {
            public List<GameEntry> Games { get; set; }
        }

        class GameEntry
        {
            public string Name { get; set; }
            public List<string> Roms { get; set; }
            public Dictionary<string, string> Input { get; set; }
        }

        static string Normalize(string fileName)
        {
            string name = Path.GetFileNameWithoutExtension(fileName);
            name = name.ToLowerInvariant();

            // Remove (...) and [...]
            name = Regex.Replace(name, @"\([^)]*\)", "");
            name = Regex.Replace(name, @"\[[^\]]*\]", "");

            // Remove special characters
            name = Regex.Replace(name, @"[^a-z0-9\s\-]", "");

            // Remove spaces + hyphens
            name = Regex.Replace(name, @"[\s\-]", "");

            return name;
        }
    }
}
