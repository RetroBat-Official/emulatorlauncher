using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using EmulatorLauncher.Common;

namespace EmulatorLauncher
{
    partial class BezelFiles
    {
        #region public methods
        /// <summary>
        /// Get the tattoo file to be applied to the bezel / control center.
        /// </summary>
        /// <returns> Path to the tattoo file. </returns>
        /// <summary>
        /// Get the tattoo file to be applied to the bezel / control center.
        /// </summary>
        /// <returns> Path to the tattoo file. </returns>
        public static string GetDefaultTatoo()
        {
            return FindTattooFile(out _);
        }

        /// <summary>
        /// Tattoo file by priority : user game, user system, RetroBat game, generated from the game controls, RetroBat system.
        /// No generated tattoo when RetroBat does not configure the controllers.
        /// </summary>
        /// <param name="userFile"> True if the file comes from the user folder. </param>
        /// <returns> Path to the tattoo file, null if there is none. </returns>
        private static string FindTattooFile(out bool userFile)
        {
            string system = Program.SystemConfig["system"];
            string emulator = Program.SystemConfig["emulator"];
            string core = Program.SystemConfig["core"];
            string rom = Program.SystemConfig["rom"];
            string gameTattoo = GetGameTattooName(system, rom != null ? Path.GetFileNameWithoutExtension(rom) : "system");
            string systemTattoo = GetTattooName(system, core, emulator);

            string userPath = Path.Combine(Program.AppConfig.GetFullPath("user"), "tattoos");
            string retrobatPath = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "system", "tattoos");

            userFile = true;
            foreach (string file in new string[] {
                Path.Combine(userPath, "games", system, gameTattoo),
                Path.Combine(userPath, "games", gameTattoo),
                Path.Combine(userPath, "default", systemTattoo),
                Path.Combine(userPath, "default", system + ".png") })
            {
                if (File.Exists(file))
                    return file;
            }

            userFile = false;

            // Generated tattoo describes the RetroBat mapping : not when controllers are not configured by RetroBat
            bool autoControllers = Program.SystemConfig["disableautocontrollers"] != "1";

            foreach (string file in new string[] {
                Path.Combine(retrobatPath, "games", system, gameTattoo),
                Path.Combine(retrobatPath, "games", gameTattoo),
                autoControllers ? GetGeneratedTattoo() : null,
                Path.Combine(retrobatPath, "default", systemTattoo) })
            {
                if (File.Exists(file))
                    return file;
            }

            return null;
        }

        /// <summary>
        /// Generate image of bezel with tattoo applied.
        /// </summary>
        /// <param name="inputPng"></param>
        /// <param name="outputPng"></param>
        /// <param name="emulator"></param>
        /// <returns> Path to the generated image. </returns>
        public static string GetTattooImage(string inputPng, string outputPng, string emulator)
        {
            SimpleLogger.Instance.Info("[GENERATOR] Tattoo enabled, fetching right tattoo file.");

            Image tattoo;
            string tattooFile = FindTattooFile(out bool userFile);

            if (tattooFile == null)
            {
                SimpleLogger.Instance.Info("[GENERATOR] Tattoo file not found.");
                return inputPng;
            }

            if (!userFile && Program.SystemConfig["disableautocontrollers"] == "1")
            {
                SimpleLogger.Instance.Info("[GENERATOR] Tattoo file not displayed, use 'user' folder to display tattoo when autoconfigure is off");
                return inputPng;
            }

            try
            {
                // Loaded from a copy : the file stays free (generated tattoo, game center)
                using (var file = Image.FromFile(tattooFile))
                    tattoo = new Bitmap(file);
            }
            catch
            {
                SimpleLogger.Instance.Info("[GENERATOR] Error loading tattoo file: " + tattooFile);
                return inputPng;
            }

            Image back = LoadImageAtPhysicalSize(inputPng);

            int w = back.Width;
            int h = back.Height;
            int tw = tattoo.Width;
            int th = tattoo.Height;

            // Resize tattoo to correct proportional size based on background dimensions
            if (Program.SystemConfig.isOptSet("resize_tattoo") && Program.SystemConfig.getOptBoolean("resize_tattoo"))
            {
                if (tw > w || th > h)
                {
                    float pcent = (float)w / tw;
                    th = (int)(th * pcent);
                    tattoo = ResizeImage(tattoo, w, th);
                    tw = w;
                }
            }
            else
            {
                int twtemp = (int)((225.0 / 1920) * w);
                float pcent = (float)twtemp / tw;
                th = (int)(th * pcent);
                tattoo = ResizeImage(tattoo, twtemp, th);
                tw = twtemp;
            }

            int margin = (int)((20.0 / 1080) * h);
            string corner = Program.SystemConfig.isOptSet("tattoo_corner") ? Program.SystemConfig["tattoo_corner"] : "NW";

            // Create final image at exact physical pixel size, with DPI locked to 96
            Bitmap finalImage = new Bitmap(w, h);
            finalImage.SetResolution(96, 96);

            using (Graphics g = Graphics.FromImage(finalImage))
            {
                // KEY FIX: set unit to Pixel so GDI+ doesn't scale coordinates
                // based on the Graphics object's DPI vs the image's DPI
                g.PageUnit = System.Drawing.GraphicsUnit.Pixel;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

                g.Clear(Color.Transparent);

                // Draw background at exact pixel coordinates
                g.DrawImage(back, new Rectangle(0, 0, w, h));

                // Draw tattoo at correct corner position
                int x, y;
                switch (corner)
                {
                    case "NE":
                        x = w - tw;
                        y = margin;
                        break;
                    case "SE":
                        x = w - tw;
                        y = h - th - margin;
                        break;
                    case "SW":
                        x = 0;
                        y = h - th - margin;
                        break;
                    default: // NW
                        x = 0;
                        y = margin;
                        break;
                }

                g.DrawImage(tattoo, new Rectangle(x, y, tw, th));
            }

            finalImage.Save(outputPng, ImageFormat.Png);

            SimpleLogger.Instance.Info("[GENERATOR] Tattoo file: " + tattooFile + (userFile ? " (user)" : ""));
            return outputPng;
        }
        #endregion

        #region private methods
        static List<string> arcadeSystems = new List<string>() { "mame", "fbneo", "atomiswave", "model1", "model2", "model3", "naomi", "naomi2", "segastv", "system32" };
        static List<string> gbSystems = new List<string>() { "gb", "gbc", "gb2players", "gbc2players", "gameboy", "gameboycolor" };
        static List<string> psxSystems = new List<string>() { "psx", "ps1", "playstation" };
        static List<string> msggSystems = new List<string>() { "gamegear", "gg", "mastersystem", "ms", "sg1000" };
        static List<string> ngpSystems = new List<string>() { "ngp", "ngpc", "neogeopocket" };
        static List<string> jaguarSystems = new List<string>() { "jaguar", "jaguarcd", "atarijaguar", "atarijaguarcd" };
        static List<string> megadriveSystems = new List<string>() { "genesis", "genesis-msu", "megacd", "mega-cd", "megadrive", "megadrive-msu", "sega32x", "segacd", "sega-cd" };
        static List<string> n64Systems = new List<string>() { "n64", "n64dd", "nintendo64" };
        static List<string> nesSystems = new List<string>() { "fds", "nes", "famicom" };
        static List<string> pceSystems = new List<string>() { "pcengine", "pcenginecd", "turbografx", "turbografxcd" };
        static List<string> snesSystems = new List<string>() { "satellaview", "snes", "snes-msu1", "sgb", "sgb-msu1", "sufami", "sfc", "superfamicom", "supernintendo" };
        static List<string> amigaSystems = new List<string>() { "amiga500", "amiga1200", "amiga4000", "amigacdtv" };
        static List<string> md3buttonsLibretro = new List<string>() { "257", "1025", "1537", "773", "2" };
        static List<string> sgbGameboyCores = new List<string>() { "mgba", "sameboy", "gearboy", "Gambatte" };

        /// <summary>
        /// Logic to determine the tattoo name to be used for the default tattoo file, based on system, core, emulator and various configuration options.
        /// </summary>
        /// <param name="system"></param>
        /// <param name="core"></param>
        /// <param name="emulator"></param>
        /// <returns> Name of the tatoo file. </returns>
        private static string GetTattooName(string system, string core, string emulator)
        {
            // Super Game Boy run by a Game Boy emulator (no SNES pad) : Game Boy tattoo
            if (system == "sgb" && (sgbGameboyCores.Contains(core) || emulator == "mgba"))
                system = "gb";

            if (megadriveSystems.Contains(system))
                system = "megadrive";
            else if (nesSystems.Contains(system))
                system = "nes";
            else if (snesSystems.Contains(system))
                system = "snes";
            else if (n64Systems.Contains(system))
                system = "n64";
            else if (gbSystems.Contains(system))
                system = "gb";
            else if (msggSystems.Contains(system))
                system = "mastersystem";
            else if (pceSystems.Contains(system))
                system = "pcengine";
            else if (jaguarSystems.Contains(system))
                system = "jaguar";
            else if (ngpSystems.Contains(system))
                system = "ngp";
            else if (psxSystems.Contains(system))
                system = "psx";
            else if (arcadeSystems.Contains(system))
                system = "arcade";
            else if (amigaSystems.Contains(system))
                system = "amiga";
            else if (system == "gba2players")
                system = "gba";
            else if (system == "ndsmultiplayer")
                system = "nds";
            else if (system == "wswanc")
                system = "wswan";

            string ret = system;
            bool invertButtons = Program.SystemConfig.getOptBoolean("buttonsInvert");

            if (system == "3do")
            {
                // Phoenix keeps the directions on the left stick unless the D-pad option is set
                if (emulator == "phoenix" && !Program.SystemConfig.getOptBoolean("phoenix_dpad"))
                    ret = "3do_phoenix";
            }
            else if (system == "3ds")
            {
                bool revert = Program.SystemConfig.getOptBoolean("gamepadbuttons");
                switch (emulator)
                {
                    case "libretro":
                        {
                            switch (core)
                            {
                                case "citra":
                                    {
                                        if (Program.SystemConfig["citra_analog_function"] == "C-Stick and Touchscreen Pointer" || !Program.SystemConfig.isOptSet("citra_analog_function"))
                                            ret = revert ? "3ds_stylus_cstick_revert" : "3ds_stylus_cstick";
                                        else if (Program.SystemConfig["citra_analog_function"] == "Touchscreen Pointer")
                                            ret = revert ? "3ds_stylus_revert" : "3ds_stylus";
                                        else if (Program.SystemConfig["citra_analog_function"] == "C-Stick")
                                            ret = revert ? "3ds_revert" : "3ds";
                                        break;
                                    }
                                case "azahar":
                                    {
                                        if (Program.SystemConfig["azaharlr_analog_function"] == "c_stick_and_touchscreen" || !Program.SystemConfig.isOptSet("azaharlr_analog_function"))
                                            ret = revert ? "3ds_stylus_cstick_revert" : "3ds_stylus_cstick";
                                        else if (Program.SystemConfig["azaharlr_analog_function"] == "touchscreen_pointer")
                                            ret = revert ? "3ds_stylus_revert" : "3ds_stylus";
                                        else if (Program.SystemConfig["azaharlr_analog_function"] == "c_stick")
                                            ret = revert ? "3ds_revert" : "3ds";
                                        break;
                                    }
                            }
                        }
                        break;
                    case "citra":
                    case "citra-canary":
                    case "lime3ds":
                    case "mandarine":
                    case "azahar":
                    case "azahar-plus":
                        ret = revert ? "3ds_revert" : "3ds";
                        break;
                    case "bizhawk":
                        // Without the option, BizHawk keeps the C-Stick on the right stick and the touchscreen on the mouse
                        if (!Program.SystemConfig.isOptSet("bizhawk3ds_analog_function"))
                            ret = revert ? "3ds_revert" : "3ds";
                        else if (Program.SystemConfig["bizhawk3ds_analog_function"] == "C-Stick and Touchscreen Pointer")
                            ret = revert ? "3ds_stylus_cstick_revert" : "3ds_stylus_cstick";
                        else if (Program.SystemConfig["bizhawk3ds_analog_function"] == "Touchscreen Pointer")
                            ret = revert ? "3ds_stylus_revert" : "3ds_stylus";
                        else if (Program.SystemConfig["bizhawk3ds_analog_function"] == "C-Stick")
                            ret = revert ? "3ds_revert" : "3ds";
                        break;
                }
            }
            else if (system == "amiga" || system == "amigacd32")
            {
                bool cd32 = system == "amigacd32";

                // Amiga Forever applies its own controller settings
                if (emulator == "amigaforever")
                    ret = "unknown";
                else if (emulator == "amiberry" || emulator == "winuae")
                {
                    // CD32 pad on CD32, joystick elsewhere, unless forced ; no tattoo for the other modes or when the pad is not on the joystick port
                    string modeOption = emulator + "_padmode";
                    string mode = string.IsNullOrEmpty(Program.SystemConfig[modeOption]) ? (cd32 ? "cd32joy" : "djoy") : Program.SystemConfig[modeOption];
                    string port2 = Program.SystemConfig["amiberry_port2"];

                    if (emulator == "amiberry" && (port2 == "mouse" || port2 == "keyboard"))
                        ret = "unknown";
                    else if (mode == "cd32joy")
                        ret = "amigacd32_" + emulator;
                    else if (mode == "djoy")
                        ret = "amiga_" + emulator;
                    else
                        ret = "unknown";
                }
                else if (core == "amiberry")
                {
                    // Joystick (769) or CD32 pad (513), the RetroPad (1) follows the system
                    string device = string.IsNullOrEmpty(Program.SystemConfig["amiberry_controller1"]) ? (cd32 ? "513" : "769") : Program.SystemConfig["amiberry_controller1"];

                    if (device == "513" || (cd32 && device == "1"))
                        ret = "amigacd32_lr_amiberry";
                    else if (device == "769" || device == "1")
                        ret = "amiga_winuae"; // same layout as WinUAE : fire 1 south, fire 2 east, left stick
                    else
                        ret = "unknown";
                }
            }
            else if (system == "arcade")
            {
                if (!string.IsNullOrEmpty(Program.SystemConfig["controller_layout"]))
                {
                    string layout = Program.SystemConfig["controller_layout"];
                    ret = system + "_" + layout;
                }
            }
            else if (system == "atari2600")
            {
                switch (emulator)
                {
                    case "libretro":
                        if (core == "stella2014")
                            ret = "atari2600_stella2014";
                        break;
                    case "stella":
                        ret = "atari2600_stella";
                        break;
                    case "bizhawk":
                        ret = "atari2600_bizhawk";
                        break;
                }
            }
            else if (system == "atari5200")
            {
                if (emulator == "libretro" && core == "a5200")
                {
                    if (Program.SystemConfig["a5200_controller1"] == "257")
                        ret += "_keypad";
                    if (Program.SystemConfig["a5200_input_hack"] == "dual_stick")
                        ret += "_dualstick";
                }
                else if (emulator == "libretro" && core == "atari800")
                {
                    // Only the 5200 joystick (default) has a known layout
                    if (!Program.SystemConfig.isOptSet("a800_controller1") || Program.SystemConfig["a800_controller1"] == "769")
                        ret = Program.SystemConfig["a800_control_hacks"] == "enabled" ? "atari5200_atari800_dualstick" : "atari5200_atari800";
                    else
                        ret = "unknown";
                }
            }
            else if (system == "atari7800")
            {
                if (emulator == "bizhawk")
                    ret = "atari7800_bizhawk";
            }
            else if (system == "cdi")
            {
                // zcdi : gamepad only (mouse and light gun types have no pad layout)
                if (emulator == "libretro" && core == "zcdi")
                {
                    string type = Program.SystemConfig["zcdi_controller1"];
                    ret = string.IsNullOrEmpty(type) || type == "1" ? "cdi_zcdi" : "unknown";
                }
                // lr-mame and MAME : layout not checked yet
                else if (emulator == "mame64" || core == "mame")
                    ret = "unknown";
            }
            else if (system == "channelf")
            {
                if (emulator == "bizhawk")
                    ret = "channelf_bizhawk";
            }
            else if (system == "colecovision")
            {
                switch (emulator)
                {
                    case "libretro":
                        if (core == "jollycv" || core == "bluemsx" || core == "fbneo")
                            ret = "colecovision_" + core;
                        break;
                    case "openmsx":
                        ret = "colecovision_openmsx";
                        break;
                    // Same layout for the three standalone emulators
                    case "ares":
                    case "bizhawk":
                    case "mesen":
                        ret = "colecovision_ares";
                        break;
                }
            }
            else if (system == "dreamcast")
            {
                bool shoulders = Program.SystemConfig.getOptBoolean("dreamcast_use_shoulders");

                // Flycast standalone : Z / C on the other shoulder pair, second D-pad on the right stick
                if (emulator == "flycast")
                    ret = shoulders ? "dreamcast_flycast_lr" : "dreamcast_flycast";
                else if (shoulders)
                    ret = "dreamcast_lr";
            }
            else if (system == "gamecom")
            {
                // MAME standalone reads its xml mapping (default layout only), lr-mame keeps the core mapping
                if (emulator == "mame64")
                {
                    string layout = Program.SystemConfig["controller_layout"];
                    ret = string.IsNullOrEmpty(layout) || layout == "default" ? "gamecom_mame" : "unknown";
                }
            }
            else if (system == "gamecube" || system == "gc")
            {
                if (emulator == "dolphin" && Program.SystemConfig.isOptSet("gamecubepad0") && (Program.SystemConfig["gamecubepad0"] == "13" || Program.SystemConfig["gamecubepad0"] == "12"))
                    ret = "unknown";
                else if (Program.SystemConfig.isOptSet("gamecube_buttons"))
                {
                    switch (Program.SystemConfig["gamecube_buttons"])
                    {
                        case "position":
                            ret = "gamecube_position";
                            break;
                        case "xbox":
                            ret = "gamecube_xbox";
                            break;
                        case "reverse_ab":
                            ret = "gamecube_xy";
                            break;
                    }
                }
            }
            else if (system == "gb")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "gambatte":
                                ret = invertButtons ? "gb_gambatte_invert" : "gb_gambatte";
                                break;
                            case "mgba":
                                ret = invertButtons ? "gb_turbo_invert" : "gb_turbo";
                                break;
                            default:
                                ret = invertButtons ? "gb_invert" : "gb";
                                break;
                        }
                        break;
                    case "mesen":
                    case "mednafen":
                        ret = invertButtons ? "gb_turbo_invert" : "gb_turbo";
                        break;
                    default:
                        ret = invertButtons ? "gb_invert" : "gb";
                        break;
                }
            }
            else if (system == "gba")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "mgba":
                            case "mgba_splitscreen":
                                ret = invertButtons ? "gba_turbo_invert" : "gba_turbo";
                                break;
                            case "mednafen_gba":
                                ret = invertButtons ? "gba_solar_invert" : "gba_solar";
                                break;
                            case "gpsp":
                                ret = invertButtons ? "gba_gpsp_invert" : "gba_gpsp";
                                break;
                        }
                        break;
                    case "mesen":
                        ret = invertButtons ? "gba_turbo_invert" : "gba_turbo";
                        break;
                    case "mednafen":
                        ret = invertButtons ? "gba_turboface_invert" : "gba_turboface";
                        break;
                    case "bizhawk":
                        if (Program.SystemConfig.getOptBoolean("bizhawk_gba_turbo"))
                            ret = invertButtons ? "gba_turbo_invert" : "gba_turbo";
                        else
                            ret = invertButtons ? "gba_invert" : "gba";
                        break;
                    case "mgba":
                        ret = invertButtons ? "gba_invert" : "gba";
                        break;
                    case "nosgba":
                        ret = "unknown";
                        break;
                    default:
                        ret = invertButtons ? "gba_invert" : "gba";
                        break;
                }
            }
            else if (system == "intellivision")
            {
                switch (emulator)
                {
                    case "bizhawk":
                        ret = "intellivision_bizhawk";
                        break;
                    case "jzintv":
                        ret = "intellivision_jzintv";
                        break;
                }
            }
            else if (system == "jaguar")
            {
                switch (emulator)
                {
                    case "libretro":
                        if (Program.SystemConfig.getOptBoolean("virtualjaguar_procontroller"))
                            ret = "jaguarpro";
                        else
                            ret = "jaguar";
                        break;
                    case "bizhawk":
                    case "phoenix":
                        ret = "jaguar";
                        break;
                    case "bigpemu":
                        ret = Program.SystemConfig.getOptBoolean("bigpemu_analogstick") ? "jaguar_bigpemu_ls" : "jaguar_bigpemu";
                        break;
                }
            }
            else if (system == "laseractive")
            {
                // Mega LD : Mega Drive pad, LD-ROM² : PC Engine pad
                if (emulator == "ares" && core == "MegaLD")
                    ret = "megadrive";
                else if (emulator == "libretro" && core == "geargrafx")
                    ret = Program.SystemConfig["geargrafx_controller"] == "769" ? "pcengine_geargrafx_6buttons" : "pcengine_geargrafx";
                else
                    ret = "pcengine_simple";
            }
            else if (system == "lynx")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "handy":
                            case "mednafen_lynx":
                                ret = "lynx_lr_handy";
                                break;
                        }
                        break;
                    case "mednafen":
                        ret = "lynx_mednafen";
                        break;
                }
            }
            else if (system == "mastersystem")
            {
                bool rotate = Program.SystemConfig.getOptBoolean("rotate_buttons");

                // Mednafen adds rapid fire buttons on the free face buttons
                if (emulator == "mednafen")
                    ret = rotate ? "mastersystem_rotate_turbo" : "mastersystem_turbo";
                else if (rotate)
                    ret = "mastersystem_rotate";
            }
            else if (system == "megadrive")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "genesis_plus_gx":
                            case "genesis_plus_gx_expanded":
                            case "genesis_plus_gx_wide":
                                {
                                    bool buttons3 = md3buttonsLibretro.Contains(Program.SystemConfig["genesis_plus_gx_controller"]);
                                    if (buttons3)
                                        ret = "megadrive_3buttons";
                                    else if (!buttons3 && Program.SystemConfig.isOptSet("megadrive_control_layout"))
                                    {
                                        if (Program.SystemConfig["megadrive_control_layout"] == "lr_zc")
                                            ret = "megadrive_lr_zc";
                                        else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yz")
                                            ret = "megadrive_lr_yz";
                                        else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yb")
                                            ret = "megadrive_lr_yb";
                                        else if (Program.SystemConfig["megadrive_control_layout"] == "lr_by")
                                            ret = "megadrive_lr_by";
                                    }
                                }
                                break;
                            case "picodrive":
                                {
                                    bool buttons3 = Program.SystemConfig.getOptBoolean("md_3buttons");
                                    if (buttons3)
                                        ret = "megadrive_3buttons";
                                    else if (!buttons3 && Program.SystemConfig.isOptSet("megadrive_control_layout"))
                                    {
                                        if (Program.SystemConfig["megadrive_control_layout"] == "lr_zc")
                                            ret = "megadrive_lr_zc";
                                        else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yz")
                                            ret = "megadrive_lr_yz";
                                        else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yb")
                                            ret = "megadrive_lr_yb";
                                        else if (Program.SystemConfig["megadrive_control_layout"] == "lr_by")
                                            ret = "megadrive_lr_by";
                                    }
                                }
                                break;
                            case "fbneo":
                                {
                                    if (Program.SystemConfig.isOptSet("megadrive_control_layout"))
                                    {
                                        if (Program.SystemConfig["megadrive_control_layout"] == "lr_zc")
                                            ret = "megadrive_lr_zc";
                                        else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yz")
                                            ret = "megadrive_lr_yz";
                                        else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yb")
                                            ret = "megadrive_lr_yb";
                                        else if (Program.SystemConfig["megadrive_control_layout"] == "lr_by")
                                            ret = "megadrive_lr_by";
                                    }
                                }
                                break;
                        }
                        break;
                    case "mednafen":
                        {
                            bool buttons3 = Program.SystemConfig["mednafen_controller_type"] == "gamepad" || Program.SystemConfig["mednafen_controller_type"] == "gamepad2";
                            if (buttons3)
                                ret = "megadrive_3buttons";
                            else if (!buttons3 && Program.SystemConfig.isOptSet("megadrive_control_layout"))
                            {
                                if (Program.SystemConfig["megadrive_control_layout"] == "lr_zc")
                                    ret = "megadrive_lr_zc";
                                else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yz")
                                    ret = "megadrive_lr_yz";
                                else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yb")
                                    ret = "megadrive_lr_yb";
                                else if (Program.SystemConfig["megadrive_control_layout"] == "lr_by")
                                    ret = "megadrive_lr_by";
                            }
                        }
                        break;
                    case "kega-fusion":
                        {
                            if (Program.SystemConfig.isOptSet("megadrive_control_layout"))
                            {
                                if (Program.SystemConfig["megadrive_control_layout"] == "lr_zc")
                                    ret = "megadrive_lr_zc";
                                else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yz")
                                    ret = "megadrive_lr_yz";
                                else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yb")
                                    ret = "megadrive_lr_yb";
                                else if (Program.SystemConfig["megadrive_control_layout"] == "lr_by")
                                    ret = "megadrive_lr_by";
                            }
                        }
                        break;
                    case "ares":
                    case "blastem":
                    case "bizhawk":
                    case "jgenesis":
                        {
                            bool buttons3 = Program.SystemConfig.getOptBoolean("md_3buttons") && core != "MegaCD32X";
                            if (buttons3)
                                ret = "megadrive_3buttons";
                            else if (!buttons3 && Program.SystemConfig.isOptSet("megadrive_control_layout"))
                            {
                                if (Program.SystemConfig["megadrive_control_layout"] == "lr_zc")
                                    ret = "megadrive_lr_zc";
                                else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yz")
                                    ret = "megadrive_lr_yz";
                                else if (Program.SystemConfig["megadrive_control_layout"] == "lr_yb")
                                    ret = "megadrive_lr_yb";
                                else if (Program.SystemConfig["megadrive_control_layout"] == "lr_by")
                                    ret = "megadrive_lr_by";
                            }
                        }
                        break;
                }
            }
            else if (system == "megaduck")
            {
                // SameDuck and MAME use the Game Boy layout (B South, A East)
                ret = "gb";
            }
            else if (system == "n64")
            {
                switch (emulator)
                {
                    case "libretro":
                        if (Program.SystemConfig.isOptSet("lr_n64_buttons") && Program.SystemConfig["lr_n64_buttons"] == "xbox")
                            ret = "n64_xbox";
                        else
                            ret = "n64";
                        break;
                    case "ares":
                    case "bizhawk":
                        if (Program.SystemConfig.isOptSet("ares64_inputprofile") && Program.SystemConfig["ares64_inputprofile"] == "zr")
                            ret = "n64-standalone_zr";
                        else if (Program.SystemConfig.isOptSet("ares64_inputprofile") && Program.SystemConfig["ares64_inputprofile"] == "xbox")
                            ret = "n64_xbox";
                        else
                            ret = "n64-standalone";
                        break;
                    case "project64":
                    case "mupen64":
                    case "simple64":
                    case "gopher64":
                        if (Program.SystemConfig.isOptSet("mupen64_inputprofile1") && !string.IsNullOrEmpty(Program.SystemConfig["mupen64_inputprofile1"]))
                        {
                            string profile = Program.SystemConfig["mupen64_inputprofile1"];
                            if (profile == "c_face_zl")
                                ret = "n64-standalone_face_zl";
                            else if (profile == "c_stick")
                                ret = "n64-standalone_zr";
                            else if (profile == "c_face")
                                ret = "n64-standalone_face_zr";
                            else if (profile == "xbox")
                                ret = "n64_xbox";
                            else
                                ret = "n64-standalone";
                            break;
                        }
                        else
                            ret = "n64-standalone";
                        break;
                }
            }
            else if (system == "nds")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "melondsds":
                            case "melondsds_splitscreen":
                                ret = "nds_melondsds";
                                break;
                            case "desmume":
                            case "desmume2015":
                                ret = "nds";
                                break;
                            case "melonds":
                                ret = "nds_melonds";
                                break;
                            case "noods":
                                ret = "nds_noods";
                                break;
                        }
                        break;
                    case "melonds":
                        if (Program.SystemConfig.getOptBoolean("melonds_leftstick"))
                        {
                            if (Program.SystemConfig.getOptBoolean("xbox_layout"))
                                ret = "nds_melonds_standalone_ls_invert";
                            else
                                ret = "nds_melonds_standalone_ls";
                        }
                        else
                        {
                            if (Program.SystemConfig.getOptBoolean("xbox_layout"))
                                ret = "nds_melonds_standalone_invert";
                            else
                                ret = "nds_melonds_standalone";
                        }
                        break;
                    case "bizhawk":
                        if (Program.SystemConfig.getOptBoolean("bizhawk_nds_mouse"))
                            ret = "nds_bizhawk_mouse";
                        else
                            ret = "nds_bizhawk";
                        break;
                    case "desmume":
                        if (Program.SystemConfig.getOptBoolean("desmume_analog"))
                            ret = Program.SystemConfig.getOptBoolean("desmume_gamepadButtons") ? "nds_desmume_ls_invert" : "nds_desmume_ls";
                        else
                            ret = Program.SystemConfig.getOptBoolean("desmume_gamepadButtons") ? "nds_desmume_invert" : "nds_desmume";
                        break;
                }
            }
            else if (system == "neogeo")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "fbneo":
                                {
                                    if (Program.SystemConfig.isOptSet("fbneo_controller"))
                                    {
                                        string layout = Program.SystemConfig["fbneo_controller"];
                                        if (layout == "5")
                                            ret = "neogeo_classic";
                                        else if (layout == "517")
                                            ret = "neogeo_modern";
                                        else if (layout == "261")
                                            ret = "neogeo_6buttonpad";
                                        else if (layout.StartsWith("custom_"))
                                            ret = "neogeo_" + layout;
                                    }
                                    else
                                        ret = "neogeo_classic";
                                    break;
                                }
                            case "fbalpha":
                                {
                                    if (Program.SystemConfig.isOptSet("fba_controller"))
                                    {
                                        string layout = Program.SystemConfig["fba_controller"];
                                        if (layout == "5")
                                            ret = "neogeo_fbalpha";
                                        else if (layout == "517")
                                            ret = "neogeo_fbalpha_modern";
                                    }
                                    else
                                        ret = "neogeo_fbalpha";
                                    break;
                                }
                            case "fbalpha2012_neogeo":
                                ret = "fbalpha2012_neogeo";
                                break;
                            case "geolith":
                                ret = "neogeo_geolith";
                                break;
                        }
                        break;
                    case "raine":
                    case "mame64":
                        ret = "unknown";
                        break;
                }
            }
            else if (system == "neogeocd")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "fbneo":
                                {
                                    if (Program.SystemConfig.isOptSet("fbneo_controller"))
                                    {
                                        string layout = Program.SystemConfig["fbneo_controller"];
                                        if (layout == "5")
                                            ret = "neogeocd";
                                        else if (layout == "517")
                                            ret = "neogeocd_modern";
                                        else if (layout == "261")
                                            ret = "neogeocd_6buttonpad";
                                    }
                                    else
                                        ret = "neogeocd";
                                    break;
                                }
                            case "neocd":
                                ret = "neogeocd";
                                break;
                        }
                        break;
                    case "raine":
                        ret = "unknown";
                        break;
                }
            }
            else if (system == "nes")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "fceumm":
                            case "nestopia":
                                if (Program.SystemConfig.getOptBoolean("xbox_layout") && Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                                    ret = "nes_xbox_turbo";
                                else if (Program.SystemConfig.getOptBoolean("xbox_layout") && !Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                                    ret = "nes_xbox";
                                else if (Program.SystemConfig.getOptBoolean("rotate_buttons") && Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                                    ret = "nes_rotate_turbo";
                                else if (Program.SystemConfig.getOptBoolean("rotate_buttons") && !Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                                    ret = "nes_rotate";
                                else if (!Program.SystemConfig.getOptBoolean("rotate_buttons") && Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                                    ret = "nes_turbo";
                                break;
                            case "mesen":
                                bool turbo = Program.SystemConfig.isOptSet("mesen_nes_turbo") && Program.SystemConfig["mesen_nes_turbo"] != "Disabled";
                                if (Program.SystemConfig.getOptBoolean("xbox_layout") && turbo)
                                    ret = "nes_xbox_turbo";
                                else if (Program.SystemConfig.getOptBoolean("xbox_layout") && !turbo)
                                    ret = "nes_xbox";
                                else if (Program.SystemConfig.getOptBoolean("rotate_buttons") && turbo)
                                    ret = "nes_rotate_turbo";
                                else if (Program.SystemConfig.getOptBoolean("rotate_buttons") && !turbo)
                                    ret = "nes_rotate";
                                else if (!Program.SystemConfig.getOptBoolean("rotate_buttons") && turbo)
                                    ret = "nes_turbo";
                                break;
                        }
                        break;
                    case "mednafen":
                    case "mesen":
                        if (Program.SystemConfig.getOptBoolean("rotate_buttons") && Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                            ret = "nes_rotate_turbo";
                        else if (Program.SystemConfig.getOptBoolean("rotate_buttons") && !Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                            ret = "nes_rotate";
                        else if (!Program.SystemConfig.getOptBoolean("rotate_buttons") && Program.SystemConfig.getOptBoolean("nes_turbo_enable"))
                            ret = "nes_turbo";
                        break;
                    case "ares":
                    case "bizhawk":
                    case "jgenesis":
                        if (Program.SystemConfig.getOptBoolean("rotate_buttons"))
                            ret = "nes_rotate";
                        break;
                }
            }
            else if (system == "ngp")
            {
                switch (emulator)
                {
                    case "mednafen":
                        ret = "ngp_turbo";
                        break;
                }
            }
            else if (system == "odyssey2")
            {
                // MAME uses the keyboard for the keypad
                if (emulator == "mame64" || core == "mame")
                    ret = "unknown";
                else if (emulator == "bizhawk")
                    ret = "odyssey2_bizhawk";
            }
            else if (system == "pcengine")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "mednafen_pce":
                            case "mednafen_pce_fast":
                                if (Program.SystemConfig.getOptBoolean("pce_6button"))
                                    ret = "pcengine_6buttons";
                                else
                                    ret = "pcengine";
                                break;
                            case "fbneo":
                                ret = "pcengine_simple";
                                break;
                            case "geargrafx":
                                // Turbo toggles on the triggers
                                ret = Program.SystemConfig["geargrafx_controller"] == "769" ? "pcengine_geargrafx_6buttons" : "pcengine_geargrafx";
                                break;
                        }
                        break;
                    case "mednafen":
                        ret = "pcengine_6buttons";
                        break;
                    case "mesen":
                        if (Program.SystemConfig["mesen_controllertype1"] == "PceAvenuePad6")
                            ret = "pcengine_simple_6buttons";
                        else
                            ret = "pcengine_simple";
                        break;
                    case "ares":
                        ret = Program.SystemConfig.getOptBoolean("pce_6button") ? "pcengine_simple_6buttons" : "pcengine_simple";
                        break;
                    case "bizhawk":
                        ret = "pcengine_bizhawk";
                        break;
                    case "magicengine":
                        ret = "pcengine_simple_6buttons";
                        break;
                }
            }
            else if (system == "pcfx")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "mednafen_pcfx":
                                ret = "pcfx";
                                break;
                        }
                        break;
                    case "mednafen":
                        ret = "pcfx";
                        break;
                    case "bizhawk":
                        ret = "pcfx_bizhawk";
                        break;
                }
            }
            else if (system == "playdia")
            {
                if (Program.SystemConfig.getOptBoolean("playdiaemu_swap_ab"))
                    ret = "playdia_swap";
            }
            else if (system == "psx" && emulator != "bizhawk")
            {
                // DuckStation : left / right stick, other emulators : switch (right stick), not available in BizHawk
                if (Program.SystemConfig["psx_triggerswap"] == "left")
                    ret = "psx_triggers_lstick";
                else if (Program.SystemConfig["psx_triggerswap"] == "right" || Program.SystemConfig.getOptBoolean("psx_triggerswap"))
                    ret = "psx_triggers_rstick";
            }
            else if (system == "ps2")
            {
                if (Program.SystemConfig.isOptSet("pcsx2_triggersdriving") && !string.IsNullOrEmpty(Program.SystemConfig["pcsx2_triggersdriving"]))
                {
                    string triggersDriving = Program.SystemConfig["pcsx2_triggersdriving"];
                    switch (triggersDriving)
                    {
                        case "square_cross":
                            ret = "psx_triggers_square_cross";
                            break;
                        case "righty":
                            ret = "psx_triggers_rstick";
                            break;
                        case "lefty":
                            ret = "psx_triggers_lstick";
                            break;
                    }
                }
                else
                    ret = "psx";
            }
            else if (system == "ps3")
            {
                ret = "psx";
            }
            else if (system == "saturn")
            {
                // No layout chosen : L/R as Z/C
                bool switchTriggers = Program.SystemConfig.getOptBoolean("saturn_invert_triggers");
                switch (Program.SystemConfig["saturn_padlayout"])
                {
                    case "lr_yz":
                        ret = switchTriggers ? "saturn_lr_yz_invert_triggers" : "saturn_lr_yz";
                        break;
                    case "lr_xz":
                        ret = switchTriggers ? "saturn_lr_xz_invert_triggers" : "saturn_lr_xz";
                        break;
                    default:
                        if (switchTriggers)
                            ret = "saturn_invert_triggers";
                        break;
                }
            }
            else if (system == "snes")
            {
                if (invertButtons)
                    ret = "snes_invert";
            }
            else if (system == "supergrafx")
            {
                switch (emulator)
                {
                    case "libretro":
                        switch (core)
                        {
                            case "mednafen_supergrafx":
                                if (Program.SystemConfig.getOptBoolean("sgx_6button"))
                                    ret = "pcengine_6buttons";
                                else
                                    ret = "pcengine";
                                break;
                            case "fbneo":
                                ret = "pcengine_simple";
                                break;
                            case "geargrafx":
                                // Turbo toggles on the triggers, as on PC Engine
                                ret = Program.SystemConfig["geargrafx_controller"] == "769" ? "pcengine_geargrafx_6buttons" : "pcengine_geargrafx";
                                break;
                        }
                        break;
                    case "mednafen":
                        ret = "pcengine_6buttons";
                        break;
                    case "mesen":
                        if (Program.SystemConfig["mesen_controllertype1"] == "PceAvenuePad6")
                            ret = "pcengine_simple_6buttons";
                        else
                            ret = "pcengine_simple";
                        break;
                    case "ares":
                        ret = Program.SystemConfig.getOptBoolean("sgx_6button") ? "pcengine_simple_6buttons" : "pcengine_simple";
                        break;
                    case "bizhawk":
                        ret = "pcengine_bizhawk";
                        break;
                    case "magicengine":
                        ret = "pcengine_simple_6buttons";
                        break;
                }
            }
            else if (system == "vectrex")
            {
                if (emulator == "bizhawk")
                    ret = "vectrex_bizhawk";
            }
            else if (system == "virtualboy")
            {
                if (emulator == "bizhawk")
                    ret = "virtualboy_bizhawk";
            }
            else if (system == "wii")
                ret = GetWiiTattooName(emulator, core);
            else if (system == "wswan")
            {
                switch (emulator)
                {
                    case "libretro":
                        {
                            // Select rotates the screen only in manual mode (default), controls follow the orientation
                            string display = Program.SystemConfig["mednafen_wswan_rotate"];
                            bool manual = string.IsNullOrEmpty(display) || display == "manual";
                            bool portrait = Program.SystemConfig.isOptSet("mednafen_wswan_rotatekeymap") ? Program.SystemConfig["mednafen_wswan_rotatekeymap"] == "enabled" : display == "portrait";
                            ret = (portrait ? "wswan_portrait" : "wswan") + (manual ? "_rotate" : "");
                        }
                        break;
                    case "mednafen":
                        ret = Program.SystemConfig["mednafen_controller_type"] == "gamepadraa" ? "wswan_mednafen_vertical" : "wswan_mednafen";
                        break;
                }
            }
            else if (system == "zeldaclassic")
            {
                if (emulator == "zquestclassic")
                    ret = Program.SystemConfig.getOptBoolean("zc_swap_buttons") ? "zeldaclassic_standalone_swap" : "zeldaclassic_standalone";
                else if (Program.SystemConfig.getOptBoolean("zc_swap_buttons"))
                    ret = "zeldaclassic_swap";
            }
            
            return ret + ".png";
        }

        static readonly string[] wiiStickModes = { "is", "it", "in", "si", "ti", "ni", "st", "ts", "sn", "ns", "tn", "nt" };
        static readonly string[] wiiAccessories = { "udraw", "tatacon", "guitar", "drumsrb", "drumsgh", "drawsome", "turntable", "ds", "tt" };

        /// <summary>
        /// Wii : emulated Wiimote modes of Dolphin and of the libretro core (same rules as the controller generators).
        /// Real Wiimotes, guns and accessories have no tattoo.
        /// </summary>
        private static string GetWiiTattooName(string emulator, string core)
        {
            if (Program.SystemConfig.getOptBoolean("use_guns"))
                return "unknown";

            if (emulator == "libretro" && core == "dolphin")
            {
                // Pointer on the mouse : no pad layout for the right stick
                if (Program.SystemConfig["dolphin_ir_mode"] == "2")
                    return "unknown";

                string device = Program.SystemConfig["dolphin_p1_controller"];
                if (string.IsNullOrEmpty(device) || device == "1")
                    return "wii_lr";
                if (device == "513")
                    return "wii_lr_side";
                if (device == "769")
                    return "wii_lr_nunchuk";
                if (device == "1025")
                    return "wii_lr_cc";
                if (device == "1281")
                    return "wii_lr_ccp";
                return "unknown";
            }

            if (emulator != "dolphin" || !Program.SystemConfig.isOptSet("emulatedwiimotes") || !Program.SystemConfig.getOptBoolean("emulatedwiimotes"))
                return "unknown";

            // Mode from the option, or from a tag in the rom name (.cc., .side., .ni. ...)
            string mode = Program.SystemConfig["controller_mode"];
            if (string.IsNullOrEmpty(mode))
            {
                string romName = Path.GetFileName(Program.SystemConfig["rom"] ?? "");
                string[] tags = { "cc", "ccp", "side" };
                foreach (var tag in tags)
                    if (romName.Contains("." + tag + "."))
                        mode = tag;
                foreach (var tag in wiiStickModes)
                    if (romName.Contains("." + tag + "."))
                        mode = tag;
                foreach (var tag in wiiAccessories)
                    if (romName.Contains("." + tag + "."))
                        mode = tag;
            }

            if (string.IsNullOrEmpty(mode))
                return "wii_dolphin";
            if (mode == "cc" || mode == "ccp")
                return Program.SystemConfig["wii_cc_buttons"] == "xbox" ? "wii_dolphin_cc_xbox" : "wii_dolphin_cc";
            if (mode == "side")
                return "wii_dolphin_side";
            if (Array.IndexOf(wiiStickModes, mode) >= 0)
                return "wii_dolphin_" + mode + (mode.Contains("n") && Program.SystemConfig.getOptBoolean("nunchuk_swing") ? "_swing" : "");

            return "unknown";
        }

        private static string GetGameTattooName(string system, string gameName)
        {
            string ret = gameName;

            if (system == "arcade")
            {
                if (!string.IsNullOrEmpty(Program.SystemConfig["controller_layout"]))
                {
                    string layout = Program.SystemConfig["controller_layout"];
                    ret = gameName + "_" + layout;
                }
            }

            return ret + ".png";
        }

        private static Image ConvertToRgba(Image image)
        {
            Bitmap bmp = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.DrawImage(image, 0, 0);
            }
            return bmp;
        }

        private static Image ResizeImage(Image image, int width, int height)
        {
            Bitmap resized = new Bitmap(width, height);
            using (Graphics g = Graphics.FromImage(resized))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(image, 0, 0, width, height);
            }
            return resized;
        }

        private static Tuple<int, int> FastImageSize(string filePath)
        {
            using (Image img = Image.FromFile(filePath))
            {
                return Tuple.Create(img.Width, img.Height);
            }
        }

        /// <summary>
        /// Helper method to set image DPI without resizing it
        /// </summary>
        /// <param name="image"></param>
        /// <param name="targetDpiX"></param>
        /// <param name="targetDpiY"></param>
        /// <returns> Bitmap image. </returns>
        private static Bitmap SetImageToStandardDpi(Image image, float targetDpiX, float targetDpiY)
        {
            Bitmap result = new Bitmap(image.Width, image.Height);
            result.SetResolution(targetDpiX, targetDpiY);

            using (Graphics g = Graphics.FromImage(result))
            {
                g.DrawImage(image, 0, 0, image.Width, image.Height);
            }

            return result;
        }

        /// <summary>
        /// Loads an image and redraws it into a new bitmap at its true physical pixel
        /// dimensions, with resolution forced to 96 DPI. This prevents GDI+ from
        /// applying any DPI-based scaling when drawing or compositing the image.
        /// </summary>
        private static Bitmap LoadImageAtPhysicalSize(string filePath)
        {
            using (Image src = Image.FromFile(filePath))
            {
                // src.Width/Height are already in physical pixels for PNG files,
                // but the embedded DPI metadata can cause GDI+ to scale when drawing.
                // Redrawing into a 96 DPI bitmap with PageUnit.Pixel eliminates this.
                Bitmap bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
                bmp.SetResolution(96, 96);

                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.PageUnit = System.Drawing.GraphicsUnit.Pixel;
                    g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height));
                }

                return bmp;
            }
        }
        #endregion
    }
}
