using EmulatorLauncher.Common;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.Common.Joysticks;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Security.AccessControl;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Windows.Shell;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace EmulatorLauncher
{
    class DolphinGenerator : Generator
    {
        public DolphinGenerator()
        {
            DependsOnDesktopResolution = true;
        }

        private SaveStatesWatcher _saveStatesWatcher;
        private static bool? _dolphinBarPresent;

        public override void Cleanup()
        {
            if (_saveStatesWatcher != null)
            {
                _saveStatesWatcher.Dispose();
                _saveStatesWatcher = null;
            }

            base.Cleanup();
        }

        private BezelFiles _bezelFileInfo;
        private ScreenResolution _resolution;
        private bool _triforce = false;
        private Rectangle _windowRect = Rectangle.Empty;
        private bool _runWiiMenu = false;
        private bool _crediar = false;
        private bool _fullscreen = false;

        public override System.Diagnostics.ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            SimpleLogger.Instance.Info("[Generator] Getting " + emulator + " path and executable name.");

            _triforce = system == "triforce" || emulator.Contains("triforce");

            string path = AppConfig.GetFullPath("dolphin-emu");
            if (emulator == "dolphin-triforce" || emulator == "triforce")
            {
                path = AppConfig.GetFullPath("dolphin-triforce");
                _crediar = true;
            }

            if (string.IsNullOrEmpty(path))
                path = AppConfig.GetFullPath("dolphin");

            if (string.IsNullOrEmpty(path))
                return null;

            // Ensure user folder exists
            string userFolder = Path.Combine(path, "User");
            if (!Directory.Exists(userFolder)) try { Directory.CreateDirectory(userFolder); }
                catch { }

            string exe = Path.Combine(path, "Dolphin.exe");

            if (!File.Exists(exe))
                return null;

            string portableFile = Path.Combine(path, "portable.txt");
            if (!File.Exists(portableFile))
                File.WriteAllText(portableFile, "");

            if ((system == "gamecube" && SystemConfig["ratio"] == "") || SystemConfig["ratio"] == "4/3")
                _bezelFileInfo = BezelFiles.GetBezelFiles(system, rom, resolution, emulator);
            
            if (SystemConfig.getOptBoolean("dolphin_gui") && _bezelFileInfo != null)
            {
                SimpleLogger.Instance.Info("[BEZEL] Decorations disabled : dolphin_gui is enabled.");
                _bezelFileInfo = null;
            }

            _resolution = resolution;

            if (system == "wii")
            {
                string sysconf = Path.Combine(AppConfig.GetFullPath("saves"), "wii", "dolphin-emu", "User", "Wii", "shared2", "sys", "SYSCONF");
                if (File.Exists(sysconf))
                    WriteWiiSysconfFile(sysconf);
                else
                    SimpleLogger.Instance.Info("[WARNING] Wii Nand file not found in : " + sysconf);
            }

            _runWiiMenu = SystemConfig.getOptBoolean("dolphin_wiimenu");

            SetupGeneralConfig(path, system, emulator, core, rom);
            SetupGfxConfig(path);
            SetupStateSlotConfig(path);
            SetupCheevos(path, system);

            if (Path.GetExtension(rom).ToLowerInvariant() == ".m3u")
                rom = rom.Replace("\\", "/");

            string[] extensions = new string[] { ".m3u", ".gcz", ".iso", ".gcm", ".tgc", ".ciso", ".wbfs", ".wad", ".rvz", ".wia" };
            if (Path.GetExtension(rom).ToLowerInvariant() == ".zip" || Path.GetExtension(rom).ToLowerInvariant() == ".7z" || Path.GetExtension(rom).ToLowerInvariant() == ".squashfs")
            {
                string uncompressedRomPath = this.TryUnZipGameIfNeeded(system, rom, false, false);
                if (Directory.Exists(uncompressedRomPath))
                {
                    string[] romFiles = Directory.GetFiles(uncompressedRomPath, "*.*", SearchOption.AllDirectories).OrderBy(file => Array.IndexOf(extensions, Path.GetExtension(file).ToLowerInvariant())).ToArray();
                    rom = romFiles.FirstOrDefault(file => extensions.Any(ext => Path.GetExtension(file).Equals(ext, StringComparison.OrdinalIgnoreCase)));
                    ValidateUncompressedGame();
                }
            }

            string saveState = "";
            string runBatch = "-b ";
            if (SystemConfig.getOptBoolean("dolphin_gui"))
                runBatch = "";

            if (File.Exists(SystemConfig["state_file"]))
                saveState = " --save_state=\"" + Path.GetFullPath(SystemConfig["state_file"]) + "\"";

            if (_runWiiMenu)
                return new ProcessStartInfo()
                {
                    FileName = exe,
                    Arguments = runBatch + "-n 0000000100000002",
                    WorkingDirectory = path,
                };

            return new ProcessStartInfo()
            {
                FileName = exe,
                Arguments = runBatch + "-e \"" + rom + "\"" + saveState,
                WorkingDirectory = path,
                WindowStyle = (_bezelFileInfo == null ? ProcessWindowStyle.Normal : ProcessWindowStyle.Maximized)
            };
        }

        /// <summary>
        /// Works since to this PR : https://github.com/dolphin-emu/dolphin/pull/12201
        /// </summary>
        /// <param name="path"></param>
        private void SetupStateSlotConfig(string path)
        {
            if (_saveStatesWatcher == null)
                return;

            var slot = _saveStatesWatcher.Slot;

            int id = Math.Max(1, ((slot - 1) % 10) + 1);

            string iniFile = Path.Combine(path, "User", "Config", "QT.ini");
            using (var ini = new IniFile(iniFile, IniOptions.UseSpaces))
                ini.WriteValue("Emulation", "StateSlot", id.ToString());
        }

        private void SetupGfxConfig(string path)
        {
            string iniFile = Path.Combine(path, "User", "Config", "GFX.ini");

            try
            {
                using (var ini = new IniFile(iniFile, IniOptions.UseSpaces))
                {
                    // Draw FPS
                    if (SystemConfig.isOptSet("dolphin_showfps") && SystemConfig["dolphin_showfps"] == "full")
                    {
                        ini.WriteValue("Settings", "ShowFTimes", "True");
                        ini.WriteValue("Settings", "ShowFPS", "True");
                        ini.WriteValue("Settings", "ShowGraphs", "True");
                        ini.WriteValue("Settings", "ShowSpeed", "True");
                    }
                    else if (SystemConfig.isOptSet("dolphin_showfps") && SystemConfig["dolphin_showfps"] == "fps_only")
                    {
                        ini.WriteValue("Settings", "ShowFTimes", "False");
                        ini.WriteValue("Settings", "ShowFPS", "True");
                        ini.WriteValue("Settings", "ShowGraphs", "False");
                        ini.WriteValue("Settings", "ShowSpeed", "False");
                    }
                    else
                    {
                        ini.WriteValue("Settings", "ShowFTimes", "False");
                        ini.WriteValue("Settings", "ShowFPS", "False");
                        ini.WriteValue("Settings", "ShowGraphs", "False");
                        ini.WriteValue("Settings", "ShowSpeed", "False");
                    }

                    // Fullscreen
                    if (_bezelFileInfo != null)
                        ini.WriteValue("Settings", "BorderlessFullscreen", "True");
                    else if (SystemConfig.getOptBoolean("exclusivefs"))
                        ini.WriteValue("Settings", "BorderlessFullscreen", "False");
                    else
                        ini.WriteValue("Settings", "BorderlessFullscreen", "True");

                    // Ratio
                    if (SystemConfig.isOptSet("ratio"))
                    {
                        if (SystemConfig["ratio"] == "4/3")
                        {
                            ini.WriteValue("Settings", "AspectRatio", "2");
                        }
                        else if (SystemConfig["ratio"] == "16/9")
                            ini.WriteValue("Settings", "AspectRatio", "1");
                        else if (SystemConfig["ratio"] == "Stretched")
                            ini.WriteValue("Settings", "AspectRatio", "3");
                    }
                    else
                        ini.WriteValue("Settings", "AspectRatio", "0");

                    // widescreen hack but only if enable cheats is not enabled - Default Off
                    if (SystemConfig.isOptSet("widescreen_hack") && SystemConfig.getOptBoolean("widescreen_hack"))
                    {
                        ini.WriteValue("Settings", "wideScreenHack", "True");

                        // Set Stretched only if ratio is not forced to 16/9 
                        if (!SystemConfig.isOptSet("ratio") || SystemConfig["ratio"] != "16/9")
                        {
                            _bezelFileInfo = null;
                            ini.WriteValue("Settings", "AspectRatio", "3");
                        }
                    }
                    else
                        ini.Remove("Settings", "wideScreenHack");

                    // Anti-aliasing
                    if (SystemConfig.isOptSet("antialiasing"))
                        ini.WriteValue("Settings", "MSAA", SystemConfig["antialiasing"]);
                    else
                    {
                        ini.WriteValue("Settings", "MSAA", "0x00000001");
                        ini.WriteValue("Settings", "SSAA", "False");
                    }

                    // various performance hacks - Default Off
                    // Not enabled (AUTO included): back to Dolphin defaults, GFX.ini is persistent
                    if (SystemConfig.getOptBoolean("perf_hacks"))
                    {
                        ini.WriteValue("Hacks", "BBoxEnable", "False");
                        ini.WriteValue("Hacks", "SkipDuplicateXFBs", "True");
                        ini.WriteValue("Hacks", "XFBToTextureEnable", "True");
                        ini.WriteValue("Enhancements", "ArbitraryMipmapDetection", "True");
                        ini.WriteValue("Enhancements", "DisableCopyFilter", "True");
                        ini.WriteValue("Enhancements", "ForceTrueColor", "True");
                    }
                    else
                    {
                        ini.Remove("Hacks", "BBoxEnable");
                        ini.Remove("Hacks", "SkipDuplicateXFBs");
                        ini.Remove("Hacks", "XFBToTextureEnable");
                        ini.Remove("Enhancements", "ArbitraryMipmapDetection");
                        ini.Remove("Enhancements", "DisableCopyFilter");
                        ini.Remove("Enhancements", "ForceTrueColor");
                    }

                    BindBoolIniFeatureOn(ini, "Hacks", "XFBToTextureEnable", "dolphin_xfbtotexture", "True", "False");
                    BindBoolIniFeature(ini, "Hacks", "ImmediateXFBEnable", "dolphin_immediatexfb", "True", "False");

                    // Store EFB Copies
                    if (Features.IsSupported("EFBCopies"))
                    {
                        if (SystemConfig["EFBCopies"] == "efb_to_texture_defer")
                        {
                            ini.WriteValue("Hacks", "EFBToTextureEnable", "True");
                            ini.WriteValue("Hacks", "DeferEFBCopies", "True");
                        }
                        else if (SystemConfig["EFBCopies"] == "efb_to_ram_defer")
                        {
                            ini.WriteValue("Hacks", "EFBToTextureEnable", "False");
                            ini.WriteValue("Hacks", "DeferEFBCopies", "True");
                        }
                        else if (SystemConfig["EFBCopies"] == "efb_to_ram")
                        {
                            ini.WriteValue("Hacks", "EFBToTextureEnable", "False");
                            ini.WriteValue("Hacks", "DeferEFBCopies", "False");
                        }
                        else
                        {
                            ini.Remove("Hacks", "EFBToTextureEnable");
                            ini.Remove("Hacks", "DeferEFBCopies");
                        }
                    }

                    // HiResTextures
                    BindBoolIniFeature(ini, "Settings", "HiresTextures", "hires_textures", "True", "False");
                    BindBoolIniFeature(ini, "Settings", "CacheHiresTextures", "CacheHiresTextures", "True", "False");
                    BindBoolIniFeature(ini, "Settings", "EnableMods", "dolphin_graphicsmods", "True", "False");

                    // Other settings
                    BindBoolIniFeatureOn(ini, "Hardware", "VSync", "dolphin_vsync", "True", "False");
                    BindIniFeature(ini, "Settings", "InternalResolution", "internal_resolution", "0");
                    BindIniFeature(ini, "Enhancements", "ForceTextureFiltering", "ForceFiltering", "0");
                    BindIniFeature(ini, "Enhancements", "PostProcessingShader", "dolphin_shaders", "(off)");
                    BindBoolIniFeature(ini, "Hacks", "VertexRounding", "VertexRounding", "True", "False");
                    BindBoolIniFeature(ini, "Hacks", "VISkip", "VISkip", "True", "False");
                    BindBoolIniFeature(ini, "Hacks", "FastTextureSampling", "manual_texture_sampling", "False", "True");
                    BindBoolIniFeature(ini, "Settings", "WaitForShadersBeforeStarting", "WaitForShadersBeforeStarting", "True", "False");
                    BindIniFeature(ini, "Settings", "ShaderCompilationMode", "ShaderCompilationMode", "2");
                    BindBoolIniFeatureOn(ini, "Hacks", "EFBAccessEnable", "EFBAccessEnable", "False", "True");
                    BindBoolIniFeatureOn(ini, "Hacks", "EFBScaledCopy", "EFBScaledCopy", "True", "False");
                    BindBoolIniFeature(ini, "Hacks", "EFBEmulateFormatChanges", "EFBEmulateFormatChanges", "False", "True");
                    BindIniFeature(ini, "Enhancements", "MaxAnisotropy", "anisotropic_filtering", "-1");
                    BindBoolIniFeature(ini, "Settings", "SSAA", "ssaa", "True", "False");
                    BindBoolIniFeature(ini, "Settings", "Crop", "dolphin_crop", "True", "False");
                    BindBoolIniFeature(ini, "Enhancements", "HDROutput", "enable_hdr", "True", "False");
                    BindBoolIniFeature(ini, "Settings", "EnableGPUTextureDecoding", "EnableGPUTextureDecoding", "True", "False");
                    BindIniFeature(ini, "Settings", "SafeTextureCacheColorSamples", "SafeTextureCacheColorSamples", "128");

                    if (SystemConfig["dolphin_shaders"] == "AutoHDR" || SystemConfig["dolphin_shaders"] == "PerceptualHDR")
                        ini.WriteValue("Enhancements", "HDROutput", "True");

                    BindIniFeature(ini, "Enhancements", "OutputResampling", "OutputResampling", "0");
                }
            }
            catch { }
        }

        private void SetupCheevos(string path, string system)
        {
            string iniFile = Path.Combine(path, "User", "Config", "RetroAchievements.ini");
            List<string> cheevosSystems = new List<string>() { "gc", "gamecube", "wii" };

            try
            {
                using (var ini = new IniFile(iniFile, IniOptions.UseSpaces))
                {
                    // Enable cheevos is needed
                    if (Features.IsSupported("cheevos") && SystemConfig.getOptBoolean("retroachievements") && cheevosSystems.Contains(system))
                    {
                        ini.WriteValue("Achievements", "Enabled", "True");
                        ini.WriteValue("Achievements", "EncoreEnabled", SystemConfig.getOptBoolean("retroachievements.encore") ? "True" : "False");
                        ini.WriteValue("Achievements", "HardcoreEnabled", SystemConfig.getOptBoolean("retroachievements.hardcore") ? "True" : "False");
                        ini.WriteValue("Achievements", "DiscordPresenceEnabled", SystemConfig.getOptBoolean("retroachievements.richpresence") ? "True" : "False");
                        ini.WriteValue("Achievements", "ProgressEnabled", SystemConfig.getOptBoolean("retroachievements.challenge_indicators") ? "True" : "False");
                        ini.WriteValue("Achievements", "UnofficialEnabled", SystemConfig.getOptBoolean("retroachievements.unofficial") ? "True" : "False");
                        ini.WriteValue("Achievements", "LeaderboardTrackerEnabled", SystemConfig.getOptBoolean("retroachievements.leaderboards") ? "True" : "False");

                        // Inject credentials
                        if (SystemConfig.isOptSet("retroachievements.username") && SystemConfig.isOptSet("retroachievements.token"))
                        {
                            ini.WriteValue("Achievements", "Username", SystemConfig["retroachievements.username"]);
                            ini.WriteValue("Achievements", "ApiToken", SystemConfig["retroachievements.token"]);
                        }
                    }
                    else
                    {
                        ini.WriteValue("Achievements", "Enabled", "False");
                        ini.WriteValue("Achievements", "DiscordPresenceEnabled", "False");
                        ini.WriteValue("Achievements", "EncoreEnabled", "False");
                        ini.WriteValue("Achievements", "HardcoreEnabled", "False");
                        ini.WriteValue("Achievements", "ProgressEnabled", "False");
                        //ini.WriteValue("Achievements", "UnofficialEnabled", "False");
                        ini.WriteValue("Achievements", "SpectatorEnabled", "False");
                    }
                }
            }
            catch { }
        }

        private string GetGameCubeLangFromEnvironment()
        {
            var availableLanguages = new Dictionary<string, string>()
            {
                {"en", "0" }, { "de", "1" }, { "fr", "2" }, { "es", "3" }, { "it", "4" }, { "nl", "5" }
            };

            var lang = GetCurrentLanguage();
            if (!string.IsNullOrEmpty(lang))
            {
                if (availableLanguages.TryGetValue(lang, out string ret))
                    return ret;
            }

            return "0";
        }

        private int GetWiiLangFromEnvironment()
        {
            var availableLanguages = new Dictionary<string, int>()
            {
                {"jp", 0 }, {"en", 1 }, { "de", 2 }, { "fr", 3 }, { "es", 4 }, { "it", 5 }, { "nl", 6 }
            };

            var lang = GetCurrentLanguage();
            if (!string.IsNullOrEmpty(lang))
            {
                if (availableLanguages.TryGetValue(lang, out int ret))
                    return ret;
            }

            return 1;
        }

        private void WriteWiiSysconfFile(string path)
        {
            if (!File.Exists(path))
                return;

            SimpleLogger.Instance.Info("[INFO] Writing to wii system nand in : " + path);

            int langId;
            int barPos = 0;
            int ratio = 1;
            int progScan = 0;
            int irSensitivity = 3;
            int pal60 = 0;

            if (SystemConfig.isOptSet("wii_language") && !string.IsNullOrEmpty(SystemConfig["wii_language"]))
                langId = SystemConfig["wii_language"].ToInteger();
            else
                langId = GetWiiLangFromEnvironment();

            if (SystemConfig.isOptSet("sensorbar_position") && !string.IsNullOrEmpty(SystemConfig["sensorbar_position"]))
                barPos = SystemConfig["sensorbar_position"].ToInteger();

            if (SystemConfig.isOptSet("wii_tvmode") && !string.IsNullOrEmpty(SystemConfig["wii_tvmode"]))
                ratio = SystemConfig["wii_tvmode"].ToInteger();

            if (SystemConfig.isOptSet("wii_irsensitivity") && !string.IsNullOrEmpty(SystemConfig["wii_irsensitivity"]))
                irSensitivity = SystemConfig["wii_irsensitivity"].ToIntegerString().ToInteger();

            if (SystemConfig.isOptSet("wii_progscan") && SystemConfig.getOptBoolean("wii_progscan"))
                progScan = 1;

            if (SystemConfig.isOptSet("dolphin_pal60") && SystemConfig.getOptBoolean("dolphin_pal60"))
                pal60 = 1;

            // Read SYSCONF file
            byte[] bytes = File.ReadAllBytes(path);

            // Search IPL.LNG pattern and replace with target language
            byte[] langPattern = new byte[] { 0x49, 0x50, 0x4C, 0x2E, 0x4C, 0x4E, 0x47 };
            int index = bytes.IndexOf(langPattern);
            if (index >= 0 && index + langPattern.Length + 1 < bytes.Length)
            {
                var toSet = new byte[] { 0x49, 0x50, 0x4C, 0x2E, 0x4C, 0x4E, 0x47, (byte)langId };
                for (int i = 0; i < toSet.Length; i++)
                    bytes[index + i] = toSet[i];
            }
            SimpleLogger.Instance.Info("[INFO] Writing language " + langId.ToString() + " to wii system nand");

            // Search BT.BAR pattern and replace with target position
            byte[] barPositionPattern = new byte[] { 0x42, 0x54, 0x2E, 0x42, 0x41, 0x52 };
            int index2 = bytes.IndexOf(barPositionPattern);
            if (index2 >= 0 && index2 + barPositionPattern.Length + 1 < bytes.Length)
            {
                var toSet = new byte[] { 0x42, 0x54, 0x2E, 0x42, 0x41, 0x52, (byte)barPos };
                for (int i = 0; i < toSet.Length; i++)
                    bytes[index2 + i] = toSet[i];
            }
            SimpleLogger.Instance.Info("[INFO] Writing sensor bar position " + barPos.ToString() + " to wii system nand");

            // Search IPL.AR pattern and replace with target position
            byte[] ratioPositionPattern = new byte[] { 0x49, 0x50, 0x4C, 0x2E, 0x41, 0x52 };
            int index3 = bytes.IndexOf(ratioPositionPattern);
            if (index3 >= 0 && index3 + ratioPositionPattern.Length + 1 < bytes.Length)
            {
                var toSet = new byte[] { 0x49, 0x50, 0x4C, 0x2E, 0x41, 0x52, (byte)ratio };
                for (int i = 0; i < toSet.Length; i++)
                    bytes[index3 + i] = toSet[i];
            }
            SimpleLogger.Instance.Info("[INFO] Writing wii screen ratio " + ratio.ToString() + " to wii system nand");

            // Search IPL.PGS pattern and replace with target position
            byte[] pgsPositionPattern = new byte[] { 0x49, 0x50, 0x4C, 0x2E, 0x50, 0x47, 0x53 };
            int index4 = bytes.IndexOf(pgsPositionPattern);
            if (index4 >= 0 && index4 + pgsPositionPattern.Length + 1 < bytes.Length)
            {
                var toSet = new byte[] { 0x49, 0x50, 0x4C, 0x2E, 0x50, 0x47, 0x53, (byte)progScan };
                for (int i = 0; i < toSet.Length; i++)
                    bytes[index4 + i] = toSet[i];
            }
            SimpleLogger.Instance.Info("[INFO] Writing wii Progressive Scan " + progScan.ToString() + " to wii system nand");

            // Search BT.SENS pattern and replace with target sensitivity
            byte[] irSensitivityPattern = new byte[] { 0x42, 0x54, 0x2E, 0x53, 0x45, 0x4E, 0x53 };
            int index5 = bytes.IndexOf(irSensitivityPattern);
            if (index5 >= 0 && index5 + irSensitivityPattern.Length + 1 < bytes.Length)
            {
                var toSet = new byte[] { 0x42, 0x54, 0x2E, 0x53, 0x45, 0x4E, 0x53, 0x00, 0x00, 0x00, (byte)irSensitivity };
                for (int i = 0; i < toSet.Length; i++)
                    bytes[index5 + i] = toSet[i];
            }
            SimpleLogger.Instance.Info("[INFO] Writing wii IR sensitivity " + irSensitivity.ToString() + " to wii system nand");

            // Search IPL.E60 pattern and replace with target value
            byte[] iple60 = new byte[] { 0x49, 0x50, 0x4C, 0x2E, 0x45, 0x36, 0x30 };
            int index6 = bytes.IndexOf(iple60);
            if (index6 >= 0 && index6 + iple60.Length + 1 < bytes.Length)
            {
                var toSet = new byte[] { 0x49, 0x50, 0x4C, 0x2E, 0x45, 0x36, 0x30, (byte)pal60 };
                for (int i = 0; i < toSet.Length; i++)
                    bytes[index6 + i] = toSet[i];
            }
            SimpleLogger.Instance.Info("[INFO] Writing PAL60 " + pal60.ToString() + " to wii system nand");

            File.WriteAllBytes(path, bytes);
        }

        private void SetupGeneralConfig(string path, string system, string emulator, string core, string rom)
        {
            string iniFile = Path.Combine(path, "User", "Config", "Dolphin.ini");

            try
            {
                using (var ini = new IniFile(iniFile, IniOptions.UseSpaces | IniOptions.KeepEmptyValues))
                {
                    if (IsEmulationStationWindowed(out Rectangle emulationStationBounds, true) && !SystemConfig.getOptBoolean("forcefullscreen"))
                    {
                        _windowRect = emulationStationBounds;
                        _bezelFileInfo = null;
                        _fullscreen = false;
                        ini.WriteValue("Display", "Fullscreen", "False");
                    }
                    else if (ShouldRunFullscreen())
                    {
                        ini.WriteValue("Display", "Fullscreen", "True");
                        _fullscreen = true;
                    }
                    else
                    {
                        ini.WriteValue("Display", "Fullscreen", "False");
                        _fullscreen = false;
                    }

                    // Get game ID, name and region from the file (DolphinTool as fallback) and log them
                    var gameInfo = GameInfo.FromFile(rom, system) ?? GameInfo.FromDolphinTool(rom, Path.Combine(path, "DolphinTool.exe"), GetDolphinToolPath());
                    string gameID = gameInfo != null ? gameInfo.TitleId : null;
                    string region = gameInfo != null ? gameInfo.Region : null;

                    if (gameInfo != null)
                        SimpleLogger.Instance.Info("[INFO] Game: " + gameInfo);
                    else
                        SimpleLogger.Instance.Info("[WARNING] Unable to get GameID for current game");

                    var triforceGame = TriforceGame.GetByGameId(gameID, _triforce);

                    string gameSettingsPath = "";
                    bool hasGameSettings = CheckGameSettings(path, gameID, system, out gameSettingsPath);

                    // Discord
                    BindBoolIniFeature(ini, "General", "UseDiscordPresence", "discord", "True", "False");

                    // Skip BIOS
                    BindBoolIniFeatureOn(ini, "Core", "SkipIPL", "skip_bios", "True", "False");
                    if (_triforce)
                        ini.WriteValue("Core", "SkipIPL", "True");

                    // Interface
                    BindBoolIniFeatureOn(ini, "Interface", "OnScreenDisplayMessages", "OnScreenDisplayMessages", "True", "False");
                    ini.WriteValue("Interface", "ConfirmStop", "False");
                    ini.WriteValue("Interface", "UsePanicHandlers", "False");
                    ini.WriteValue("Interface", "PauseOnFocusLost", SystemConfig.getOptBoolean("nopauseonlostfocus") ? "False" : "True");
                    BindIniFeature(ini, "Interface", "CursorVisibility", "dolphin_mouse_cursor", "2");

                    // don't ask about statistics
                    ini.WriteValue("Analytics", "PermissionAsked", "True");
                    ini.WriteValue("Analytics", "Enabled", "False");

                    ini.WriteValue("Display", "KeepWindowOnTop", "False");
                    // Inputs while the render window is unfocused, only when emulation is not paused on lost focus
                    ini.WriteValue("Input", "BackgroundInput", SystemConfig.getOptBoolean("nopauseonlostfocus") ? "True" : "False");

                    // language (for gamecube at least)
                    if (Features.IsSupported("gamecube_language") && SystemConfig.isOptSet("gamecube_language"))
                        ini.WriteValue("Core", "SelectedLanguage", SystemConfig["gamecube_language"]);
                    else
                        ini.WriteValue("Core", "SelectedLanguage", GetGameCubeLangFromEnvironment());

                    // Audio
                    if (SystemConfig.isOptSet("enable_dpl2") && SystemConfig.getOptBoolean("enable_dpl2"))
                    {
                        ini.WriteValue("Core", "DSPHLE", "False");
                        ini.WriteValue("Core", "DPL2Decoder", "True");
                        ini.WriteValue("DSP", "EnableJIT", "True");
                    }
                    else
                    {
                        ini.WriteValue("Core", "DSPHLE", "True");
                        ini.WriteValue("Core", "DPL2Decoder", "False");
                        ini.WriteValue("DSP", "EnableJIT", "False");
                    }

                    BindIniFeature(ini, "DSP", "Backend", "dolphin_audiobackend", "Cubeb");

                    // Video backend - Default
                    BindIniFeature(ini, "Core", "GFXBackend", "dolphin_gfxbackend", "D3D");

                    // Cheats - default false
                    if (!_crediar)
                        BindBoolIniFeature(ini, "Core", "EnableCheats", "enable_cheats", "True", "False");

                    // Fast Disc Speed - Default Off
                    BindBoolIniFeature(ini, "Core", "FastDiscSpeed", "enable_fastdisc", "True", "False");
                    ini.WriteValue("Core", "AutoDiscChange", "True");

                    // Enable MMU - Default On
                    BindBoolIniFeature(ini, "Core", "MMU", "enable_mmu", "True", "False");

                    // CPU Thread (Dual Core)
                    BindBoolIniFeature(ini, "Core", "CPUThread", "dolphin_cputhread", "True", "False");

                    // gamecube pads forced as standard pad
                    bool emulatedWiiMote = (system == "wii" && Program.SystemConfig.isOptSet("emulatedwiimotes") && Program.SystemConfig.getOptBoolean("emulatedwiimotes"));
                    bool realWiimoteAsEmulated = (system == "wii" && Program.SystemConfig.isOptSet("emulatedwiimotes") && Program.SystemConfig["emulatedwiimotes"] != "0" && Program.SystemConfig["emulatedwiimotes"] != "1");

                    // wiimote scanning
                    if (SystemConfig.isOptSet("dolphin_nowiimotescan") && !SystemConfig.getOptBoolean("dolphin_nowiimotescan"))
                        ini.WriteValue("Core", "WiimoteContinuousScanning", "True");
                    else if (emulatedWiiMote || system == "gamecube" || _triforce || SystemConfig.getOptBoolean("dolphin_nowiimotescan") || IsDolphinBarPresent())
                        ini.WriteValue("Core", "WiimoteContinuousScanning", "False");
                    else
                        ini.WriteValue("Core", "WiimoteContinuousScanning", "True");

                    // Real wiimote as emulated
                    if (realWiimoteAsEmulated)
                        ini.WriteValue("Core", "WiimoteControllerInterface", "True");
                    else
                        ini.WriteValue("Core", "WiimoteControllerInterface", "False");

                    // Write texture paths
                    if (!_triforce)
                    {
                        string savesPath = Path.Combine(AppConfig.GetFullPath("saves"), system);
                        string dolphinLoadPath = Path.Combine(savesPath, "dolphin-emu", "User", "Load");
                        if (!Directory.Exists(dolphinLoadPath)) try { Directory.CreateDirectory(dolphinLoadPath); }
                            catch { }
                        string dolphinResourcesPath = Path.Combine(savesPath, "dolphin-emu", "User", "ResourcePacks");
                        if (!Directory.Exists(dolphinResourcesPath)) try { Directory.CreateDirectory(dolphinResourcesPath); }
                            catch { }

                        ini.WriteValue("General", "LoadPath", dolphinLoadPath);
                        ini.WriteValue("General", "ResourcePackPath", dolphinResourcesPath);

                        if (Program.HasEsSaveStates && Program.EsSaveStates.IsEmulatorSupported(emulator))
                        {
                            string localPath = Program.EsSaveStates.GetSavePath(system, emulator, core);

                            _saveStatesWatcher = new DolphinSaveStatesMonitor(rom, Path.Combine(path, "User", "StateSaves"), localPath);
                            _saveStatesWatcher.PrepareEmulatorRepository();
                        }
                        // DumpPath
                        string dumpPath = Path.Combine(savesPath, "dolphin-emu", "User", "Dump");
                        if (!Directory.Exists(dumpPath)) try { Directory.CreateDirectory(dumpPath); }
                            catch { }
                        ini.WriteValue("General", "DumpPath", dumpPath);

                        // WFSPath
                        string wfsPath = Path.Combine(savesPath, "dolphin-emu", "User", "WFS");
                        if (!Directory.Exists(wfsPath)) try { Directory.CreateDirectory(wfsPath); }
                            catch { }
                        ini.WriteValue("General", "WFSPath", wfsPath);

                        // Wii NAND path
                        if (system == "wii")
                        {
                            ini.WriteValue("General", "WiiSDCardSyncFolder", Path.Combine(savesPath, "dolphin-emu", "User", "Load", "WiiSDSync") + "/");

                            string wiiNandPath = Path.Combine(savesPath, "dolphin-emu", "User", "Wii");
                            if (!Directory.Exists(wiiNandPath)) try { Directory.CreateDirectory(wiiNandPath); }
                                catch { }
                            ini.WriteValue("General", "NANDRootPath", wiiNandPath);

                            if (SystemConfig.isOptSet("wii_sdPath") && !string.IsNullOrEmpty(SystemConfig["wii_sdPath"]))
                            {
                                ini.WriteValue("General", "WiiSDCardPath", SystemConfig["wii_sdPath"]);
                                ini.WriteValue("Core", "WiiSDCard", "True");
                                ini.WriteValue("Core", "WiiSDCardAllowWrites", "True");
                            }
                            else
                            {
                                ini.WriteValue("General", "WiiSDCardPath", Path.Combine(savesPath, "dolphin-emu", "User", "Load", "WiiSD.raw"));
                            }
                        }

                        // Gamecube saves
                        else
                        {
                            string gc_region = "EUR";

                            if (!string.IsNullOrEmpty(region))
                                gc_region = region;

                            if (SystemConfig.isOptSet("dolphin_gcregion") && !string.IsNullOrEmpty(SystemConfig["dolphin_gcregion"]))
                            {
                                gc_region = SystemConfig["dolphin_gcregion"];
                                SimpleLogger.Instance.Info("[INFO] Game region override: " + gc_region);
                            }

                            ini.WriteValue("Core", "SlotA", SystemConfig["dolphin_slotA"] == "1" ? "1" : "8");

                            string gcSavesPathNoRegion = Path.Combine(savesPath, "dolphin-emu", "User", "GC");
                            SyncGCSaves(gcSavesPathNoRegion);

                            string gcSavePath = Path.Combine(savesPath, "dolphin-emu", "User", "GC", gc_region);
                            if (!Directory.Exists(gcSavePath)) try { Directory.CreateDirectory(gcSavePath); }
                                catch { }

                            string sramFile = Path.Combine(savesPath, "dolphin-emu", "User", "GC", "SRAM." + gc_region + ".raw");

                            ini.WriteValue("Core", "GCIFolderAPath", gcSavePath);
                            ini.WriteValue("Core", "MemcardAPath", sramFile);
                        }
                    }

                    // Microphone in slot B - remove it when it was set by a previous session, keep any other user choice
                    if (!_triforce && SystemConfig.getOptBoolean("dolphin_microphone"))
                        ini.WriteValue("Core", "SlotB", "4");
                    else if (ini.GetValue("Core", "SlotB") == "4")
                        ini.WriteValue("Core", "SlotB", "255");

                    // Add rom path to isopath
                    AddPathToIsoPath(Path.GetFullPath(Path.GetDirectoryName(rom)), ini);

                    // Disable auto updates (empty track = no update check)
                    ini.WriteValue("AutoUpdate", "UpdateTrack", "");

                    // Set defaultISO when running the Wii Menu
                    if (SystemConfig.isOptSet("dolphin_defaultISO") && !string.IsNullOrEmpty(SystemConfig["dolphin_defaultISO"]))
                    {
                        string defaultISOPath = SystemConfig["dolphin_defaultISO"];
                        if (File.Exists(defaultISOPath))
                            ini.WriteValue("Core", "DefaultISO", defaultISOPath);
                    }
                    else if (_runWiiMenu)
                        ini.WriteValue("Core", "DefaultISO", rom);
                    else
                        ini.WriteValue("Core", "DefaultISO", "\"\"");

                    // GBA settings
                    string gbaBiosPath = Path.Combine(AppConfig.GetFullPath("bios"), "gba_bios.bin");
                    ini.WriteValue("GBA", "BIOS", gbaBiosPath);

                    string gbaSavesPath = Path.Combine(AppConfig.GetFullPath("saves"), "gba");
                    ini.WriteValue("GBA", "SavesPath", gbaSavesPath);
                    ini.WriteValue("GBA", "SavesInRomPath", "False");

                    if (SystemConfig.isOptSet("dolphin_gba_rom") && !string.IsNullOrEmpty(SystemConfig["dolphin_gba_rom"]))
                    {
                        string gbaRomPath = SystemConfig["dolphin_gba_rom"];
                        string romPort = "2";
                        if (SystemConfig.isOptSet("dolphin_gba_romport") && !string.IsNullOrEmpty(SystemConfig["dolphin_gba_romport"]))
                            romPort = SystemConfig["dolphin_gba_romport"];

                        string romPortString = "Rom" + romPort;

                        if (File.Exists(gbaRomPath))
                            ini.WriteValue("GBA", romPortString, gbaRomPath);
                    }
                    else
                    {
                        for (int i = 1; i <= 4; i++)
                        {
                            string romPortString = "Rom" + i;
                            ini.Remove("GBA", romPortString);

                        }
                    }

                    // Triforce specifics (AM-baseboard in SID devices, panic handlers)
                    if (_triforce)
                    {
                        ini.WriteValue("Core", "SerialPort1", "6");                     // AM Baseboard
                        ini.WriteValue("Core", "SIDevice0", "11");                      // AM Baseboard player 1
                        ini.WriteValue("Core", "SIDevice1", "11");                      // AM Baseboard player 2
                        ini.WriteValue("Core", "SIDevice2", "0");
                        ini.WriteValue("Core", "SIDevice3", "0");
                        ini.WriteValue("Core", "EnableCheats", "True");                 // Cheats must be enabled

                        if (!_crediar)
                            CopySegaBoot(path);
                    }
                    else
                    {
                        // Remove Triforce hardware left by a previous Triforce game (Dolphin defaults)
                        if (ini.GetValue("Core", "SerialPort1") == "6")
                            ini.WriteValue("Core", "SerialPort1", "255");

                        for (int i = 0; i < 4; i++)
                        {
                            if (ini.GetValue("Core", "SIDevice" + i) == "11")
                                ini.WriteValue("Core", "SIDevice" + i, i == 0 ? "6" : "0");
                        }
                    }

                    // Bluetooth passthrough
                    BindBoolIniFeature(ini, "BluetoothPassthrough", "Enabled", "dolphin_bt_pass", "True", "False");

                    // Shaders configuration
                    BindIniFeatureSlider(ini, "AutoHDR-options", "AUTO_HDR_SHOULDER_POW", "hdr_shoulder_pow", "2.50", 2);
                    BindIniFeatureSlider(ini, "AutoHDR-options", "AUTO_HDR_SHOULDER_START_ALPHA", "hdr_start_alpha", "0.00", 2);
                    BindIniFeatureSlider(ini, "AutoHDR-options", "HDR_DISPLAY_MAX_NITS", "hdr_max_nits", "400");
                    BindIniFeatureSlider(ini, "PerceptualHDR-options", "AMPLIFICATION", "hdr_amplification", "2.50", 2);

                    // SDL hints
                    BindBoolIniFeature(ini, "SDL_Hints", "SDL_JOYSTICK_DIRECTINPUT", "input_sdldinput", "1", "0");

                    DolphinControllers.WriteControllersConfig(path, ini, system, emulator, rom, _triforce, _crediar, triforceGame, region);

                    ini.Save();
                }
            }
            catch { }
        }

        private static bool GetGameInformation(string rom, string path, out string gameID, out string gameName, out string region)
        {
            gameID = null;
            gameName = null;
            region = null;
            bool found = false;

            try
            {
                string dolphinTool = Path.Combine(path, "DolphinTool.exe");

                if (!File.Exists(dolphinTool))
                    dolphinTool = Path.Combine(Program.AppConfig.GetFullPath("dolphin-emu"), "DolphinTool.exe");
                if (!File.Exists(dolphinTool))
                    return false;

                var output = ProcessExtensions.RunWithOutput(dolphinTool, "header -i " + "\"" + rom + "\"");

                foreach (string line in output.Split('\n'))
                {
                    if (line.StartsWith("Internal Name:", StringComparison.OrdinalIgnoreCase))
                    {
                        gameName = line.Split(':')[1].Trim();
                    }

                    if (line.StartsWith("Game ID:", StringComparison.OrdinalIgnoreCase))
                    {
                        gameID = line.Split(':')[1].Trim();

                        if (!string.IsNullOrEmpty(gameID) && gameID.Length > 3)
                        {
                            char regionCode = gameID[3];

                            switch (regionCode)
                            {
                                case 'E':
                                    region = "USA";
                                    break;
                                case 'P':
                                case 'D':
                                case 'F':
                                case 'I':
                                case 'S':
                                case 'R':
                                    region = "EUR";
                                    break;
                                case 'J':
                                case 'K':
                                case 'T':
                                case 'A':
                                    region = "JAP";
                                    break;
                            }
                            ;
                        }

                        found = true;
                    }
                }
            }

            catch { return false; }

            return found;
        }

        private static void AddPathToIsoPath(string romPath, IniFile ini)
        {
            int isoPathsCount = (ini.GetValue("General", "ISOPaths") ?? "0").ToInteger();
            for (int i = 0; i < isoPathsCount; i++)
            {
                var isoPath = ini.GetValue("General", "ISOPath" + i);
                if (isoPath != null && Path.GetFullPath(isoPath).Equals(romPath, StringComparison.InvariantCultureIgnoreCase))
                    return;
            }

            ini.WriteValue("General", "ISOPaths", (isoPathsCount + 1).ToString());
            ini.WriteValue("General", "ISOPath" + isoPathsCount, romPath);
        }


        public static void SyncGCSaves(string path)
        {
            if (!Program.SystemConfig.isOptSet("dolphin_sync_saves") || !Program.SystemConfig.getOptBoolean("dolphin_sync_saves"))
            {
                SimpleLogger.Instance.Info("[INFO] GameCube saves sync is disabled.");
                return;
            }

            try
            {
                string[] gcRegions = { "EUR", "USA", "JAP" };

                foreach (string region in gcRegions)
                {
                    string mainPath = Path.Combine(path, region);
                    string cardAPath = Path.Combine(mainPath, "Card A");

                    if (!Directory.Exists(cardAPath))
                        try { Directory.CreateDirectory(cardAPath); } catch { }

                    Dictionary<string, string> standaloneCgiFiles = new Dictionary<string, string>();
                    Dictionary<string, string> cardACgiFiles = new Dictionary<string, string>();

                    // Get all .cgi files under main path (including subdirs)
                    if (Directory.Exists(mainPath))
                    {
                        foreach (string filePath in Directory.GetFiles(mainPath, "*.gci"))
                            standaloneCgiFiles[Path.GetFileName(filePath)] = filePath;
                    }

                    // Get all .cgi files under Card A path (including subdirs)
                    if (Directory.Exists(cardAPath))
                    {
                        foreach (string filePath in Directory.GetFiles(cardAPath, "*.gci"))
                        {
                            cardACgiFiles[Path.GetFileName(filePath)] = filePath;
                        }
                    }

                    // Sync files between folders
                    HashSet<string> allKeys = new HashSet<string>(standaloneCgiFiles.Keys);
                    allKeys.UnionWith(cardACgiFiles.Keys);

                    foreach (string relativePath in allKeys)
                    {
                        bool inStandalone = standaloneCgiFiles.ContainsKey(relativePath);
                        bool inCardA = cardACgiFiles.ContainsKey(relativePath);

                        string sourcePath, targetPath;

                        if (!inStandalone && inCardA)
                        {
                            // Copy from Card A to main
                            sourcePath = cardACgiFiles[relativePath];
                            targetPath = Path.Combine(mainPath, relativePath);
                            try { File.Copy(sourcePath, targetPath); } catch { }
                        }
                        else if (inStandalone && !inCardA)
                        {
                            // Copy from main to Card A
                            sourcePath = standaloneCgiFiles[relativePath];
                            targetPath = Path.Combine(cardAPath, relativePath);
                            try { File.Copy(sourcePath, targetPath); } catch { }
                        }
                        else if (inStandalone && inCardA)
                        {
                            // Compare timestamps
                            DateTime mainTime = File.GetLastWriteTimeUtc(standaloneCgiFiles[relativePath]);
                            DateTime cardATime = File.GetLastWriteTimeUtc(cardACgiFiles[relativePath]);

                            if (mainTime > cardATime)
                            {
                                string oldPath = cardACgiFiles[relativePath] + ".old";
                                if (File.Exists(oldPath))
                                    try { File.Delete(oldPath); } catch { }
                                try { File.Move(cardACgiFiles[relativePath], oldPath); } catch { }
                                try { File.Copy(standaloneCgiFiles[relativePath], cardACgiFiles[relativePath]); } catch { }
                            }
                            else if (cardATime > mainTime)
                            {
                                string oldPath = standaloneCgiFiles[relativePath] + ".old";
                                if (File.Exists(oldPath))
                                    try { File.Delete(oldPath); } catch { }
                                try { File.Move(standaloneCgiFiles[relativePath], oldPath); } catch { }
                                try { File.Copy(cardACgiFiles[relativePath], standaloneCgiFiles[relativePath]); } catch { }
                            }
                        }
                    }
                }

                SimpleLogger.Instance.Info("[INFO] GameCube saves have been synced.");
            }
            catch
            {
                SimpleLogger.Instance.Warning("[WARNING] Failed to sync GameCube saves.");
            }
        }

        private bool CheckGameSettings(string path, string gameID, string system, out string GameSettingsPath)
        {
            GameSettingsPath = null;

            if (string.IsNullOrEmpty(gameID))
                return false;

            GameSettingsPath = Path.Combine(path, "User", "GameSettings", gameID + ".ini");

            // Crediar build names its game settings after the boot.id code (GNLE82 => SBNL)
            if (_crediar && gameID.Length == 6)
                GameSettingsPath = Path.Combine(path, "User", "GameSettings", "SB" + gameID.Substring(1, 2).ToUpperInvariant() + ".ini");

            bool ret = File.Exists(GameSettingsPath);

            using (var ini = new IniFile(GameSettingsPath, IniOptions.UseSpaces | IniOptions.AllowRawLines))
            {
                if (ret && !_triforce)
                {
                    SimpleLogger.Instance.Warning("[WARNING] Game " + gameID + " has a dedicated Game Settings file : " + GameSettingsPath + ", RetroBat settings might be ignored.");

                    foreach (var c in ini.EnumerateValues("Controls"))
                    {
                        if (system == "wii" && c.Key.StartsWith("wiimote", StringComparison.OrdinalIgnoreCase))
                        {
                            SimpleLogger.Instance.Info("[INFO] Game " + gameID + " : specific Wiimote profile applied : " + c.Key + " - " + c.Value);
                            break;
                        }
                        else if (system == "gamecube" && c.Key.StartsWith("pad", StringComparison.OrdinalIgnoreCase))
                        {
                            SimpleLogger.Instance.Info("[INFO] Game " + gameID + " : specific Pad profile applied : " + c.Key + " - " + c.Value);
                            break;
                        }
                    }
                }

                // Triforce game patches
                if (_triforce)
                    ApplyTriforcePatches(ini, gameID, _crediar);
            }

            return ret;
        }

        // Upstream Dolphin needs SegaBoot (User/Triforce/segaboot.gcm) for the Triforce test menu.
        // The file cannot be shipped: copy it from the RetroBat bios folder when the user provides it.
        private void CopySegaBoot(string path)
        {
            string target = Path.Combine(path, "User", "Triforce", "segaboot.gcm");

            string[] candidates = new string[]
            {
                Path.Combine(AppConfig.GetFullPath("bios"), "triforce", "segaboot.gcm"),
                Path.Combine(AppConfig.GetFullPath("bios"), "segaboot.gcm")
            };

            string source = candidates.FirstOrDefault(f => File.Exists(f));
            if (source == null)
            {
                if (!File.Exists(target))
                    SimpleLogger.Instance.Warning("[WARNING] Triforce: segaboot.gcm not found in bios\\triforce, test menu will not be available.");
                return;
            }

            try
            {
                var src = new FileInfo(source);
                var dst = new FileInfo(target);

                // Skip if already up to date (File.Copy keeps the source timestamp)
                if (dst.Exists && dst.Length == src.Length && dst.LastWriteTimeUtc >= src.LastWriteTimeUtc)
                    return;

                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(source, target, true);
                SimpleLogger.Instance.Info("[INFO] Triforce: copied " + source + " to " + target);
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[ERROR] Triforce: unable to copy segaboot.gcm: " + ex.Message);
            }
        }

        // Apply the Triforce game patches listed in system\tools\triforce_patches.json (shared with the libretro core)
        public static void ApplyTriforcePatches(IniFile ini, string gameID, bool crediar)
        {
            if (string.IsNullOrEmpty(gameID))
                return;

            string patchFile = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "system", "tools", "triforce_patches.json");

            if (!File.Exists(patchFile))
                return;

            try
            {
                List<GamePatches> games = JsonConvert.DeserializeObject<List<GamePatches>>(File.ReadAllText(patchFile));
                if (games == null)
                    return;

                var game = games.FirstOrDefault(g => HasGameId(g.GameId, gameID));
                if (game == null)
                    game = games.FirstOrDefault(g => HasGameId(g.GameIdCrediar, gameID));

                if (game == null || game.Patches == null)
                    return;

                // Patch addresses depend on the game region: 4th character of the game ID
                string region = gameID.Length == 6 ? gameID.Substring(3, 1) : null;

                foreach (var patch in game.Patches)
                {
                    if (string.IsNullOrEmpty(patch.PatchName) || string.IsNullOrEmpty(patch.PatchFeature) || patch.Lines == null || patch.Lines.Count == 0)
                        continue;

                    string patchSection = patch.isGecko ? "Gecko" : "OnFrame";
                    string enableSection = patch.isGecko ? "Gecko_Enabled" : "OnFrame_Enabled";

                    // Former names of the patch must not stay enabled
                    if (patch.Aliases != null)
                    {
                        foreach (string alias in patch.Aliases)
                            ini.Remove(enableSection, alias);
                    }

                    bool applies = (crediar || !patch.CrediarOnly)
                        && (string.IsNullOrEmpty(patch.Region) || patch.Region.Equals(region, StringComparison.OrdinalIgnoreCase));

                    // AUTO: RetroBat default for the emulator, else user choice
                    bool enable;
                    if (!Program.SystemConfig.isOptSet(patch.PatchFeature))
                        enable = patch.Default == "all" || (crediar && patch.Default == "crediar");
                    else if (!string.IsNullOrEmpty(patch.FeatureValue))
                        enable = Program.SystemConfig[patch.PatchFeature] == patch.FeatureValue;
                    else
                        enable = Program.SystemConfig.getOptBoolean(patch.PatchFeature);

                    enable = enable && applies;

                    // Add patch to file if it does not exist
                    if (enable && !ini.EnumerateKeys(patchSection).Contains(patch.PatchName, StringComparer.InvariantCultureIgnoreCase))
                    {
                        ini.AppendRawLine(patchSection, patch.PatchName);
                        foreach (var line in patch.Lines)
                            ini.AppendRawLine(patchSection, line);
                    }

                    bool enabled = ini.EnumerateKeys(enableSection).Contains(patch.PatchName, StringComparer.InvariantCultureIgnoreCase);

                    if (enable && !enabled)
                    {
                        ini.AppendRawLine(enableSection, patch.PatchName);
                        SimpleLogger.Instance.Info("[INFO] Patch " + patch.PatchName + " has been enabled for game " + gameID);
                    }
                    else if (!enable && enabled)
                    {
                        ini.Remove(enableSection, patch.PatchName);
                        SimpleLogger.Instance.Info("[INFO] Patch " + patch.PatchName + " has been disabled for game " + gameID);
                    }
                }
            }
            catch (Exception ex) { SimpleLogger.Instance.Error("[ERROR] Failed to apply Triforce patches for " + gameID + ": " + ex.Message); }
        }

        private static bool HasGameId(string idList, string gameID)
        {
            return !string.IsNullOrEmpty(idList) && idList.Split(',').Any(id => id.Trim().Equals(gameID, StringComparison.OrdinalIgnoreCase));
        }

        private Screen GetTargetScreen()
        {
            // Pas de MonitorIndex defini : on ne gere pas le placement d'ecran.
            if (!Program.IsMonitorIndexSet)
                return null;

            return Program.TargetScreen;
        }

        public override int RunAndWait(ProcessStartInfo path)
        {
            FakeBezelFrm bezel = null;
            int ret = 0;

            Screen targetScreen = GetTargetScreen();
            bool guiMode = SystemConfig.getOptBoolean("dolphin_gui");

            bool manageScreen = targetScreen != null && !guiMode;
            bool needWindow = manageScreen || (_bezelFileInfo != null && !guiMode);

            var process = StartEmulator(path);
            if (process == null)
                return (int)ExitCodes.CustomError;

            var runTime = Stopwatch.StartNew();
            Job.Current.AddProcess(process);

            if (process != null)
            {
                IntPtr hWnd = IntPtr.Zero;

                if (needWindow)
                    hWnd = ScreenTools.WaitForReadyWindow(process, IsDolphinRenderWindow, _fullscreen);
                else
                    process.WaitForInputIdle(5000);

                if (manageScreen && hWnd != IntPtr.Zero)
                    ScreenTools.HoldWindowOnScreen(process, hWnd, targetScreen);

                ScreenTools.LogProcessWindows(process);

                if (_bezelFileInfo != null)
                {
                    Screen bezelScreen = ScreenTools.GetScreen(hWnd, manageScreen ? targetScreen : Program.TargetScreen);
                    SimpleLogger.Instance.Info($"[BEZEL] Decorations will be shown on {bezelScreen.DeviceName}");
                    bezel = _bezelFileInfo.ShowFakeBezel(_resolution, false, bezelScreen);
                }

                if (hWnd == IntPtr.Zero)
                    hWnd = process.MainWindowHandle;

                if (hWnd != IntPtr.Zero)
                    User32.SetForegroundWindow(hWnd);

                process.WaitForExit();
                ret = HandleExitCode(ReportExitCode(process, path), runTime.Elapsed, path);
            }

            bezel?.Dispose();
            return ret;
        }

        private static bool IsDolphinRenderWindow(IntPtr hWnd)
        {
            // All Qt top-level windows share the same Win32 class (Qt651QWindowIcon),
            // so the class name cannot tell them apart. Filter on geometry instead.
            var rect = User32.GetWindowRect(hWnd);
            int w = rect.right - rect.left;
            int h = rect.bottom - rect.top;

            return w > 100 && h > 100;
        }

        #region rvzCheevos

        // Hash written by ES when rcheevos can't read the image
        private const string EmptyCheevosHash = "00000000000000000000000000000000";

        public static void RvzCheevosIndexer()
        {
            var consoleIds = new Dictionary<string, int>
    {
        { "gamecube", 16 },
        { "wii", 19 }
    };

            // emulatorLauncher is a WinExe: attach to the calling console to display progress
            Kernel32.AttachConsole(-1);

            try
            {
                SimpleLogger.Instance.Info("[RVZINDEXER] Starting RvzCheevosIndexer.");
                WriteRvzConsole("RetroAchievements indexer for GameCube / Wii .rvz files");
                WriteRvzConsole("");

                if (!Program.SystemConfig.getOptBoolean("retroachievements"))
                {
                    SimpleLogger.Instance.Info("[RVZINDEXER] Retroachievements disabled.");
                    WriteRvzConsole("ERROR: RetroAchievements is disabled in RetroBat.");
                    return;
                }

                // ES keeps gamelists in memory and rewrites modified entries: never run while it is open
                if (Process.GetProcessesByName("emulationstation").Length > 0)
                {
                    SimpleLogger.Instance.Info("[RVZINDEXER] EmulationStation is running, aborting.");
                    WriteRvzConsole("ERROR: EmulationStation is running. Close it and run the indexer again.");
                    return;
                }

                string dolphinTool = GetDolphinToolPath();
                if (dolphinTool == null)
                {
                    SimpleLogger.Instance.Info("[RVZINDEXER] DolphinTool.exe not found.");
                    WriteRvzConsole("ERROR: DolphinTool.exe not found.");
                    return;
                }

                bool anyMatch = false;

                foreach (var system in consoleIds)
                {
                    try
                    {
                        var result = IndexRvzSystem(system.Key, system.Value, dolphinTool);
                        if (result == null)
                            continue;

                        WriteRvzConsole("[" + system.Key + "] " + result.Total + " file(s): "
                            + result.Matched + " found, "
                            + result.NoMatch + " without match, "
                            + result.Failed + " failed, "
                            + result.AlreadyIndexed + " already indexed");

                        anyMatch |= result.Matched > 0;
                    }
                    catch (Exception ex)
                    {
                        SimpleLogger.Instance.Error("[RVZINDEXER] Error indexing " + system.Key + " : " + ex.Message, ex);
                        WriteRvzConsole("[" + system.Key + "] ERROR: " + ex.Message);
                    }
                }

                if (anyMatch)
                {
                    WriteRvzConsole("");
                    WriteRvzConsole("Start EmulationStation to see the achievement icons.");
                }

                WriteRvzConsole("Details: emulationstation\\emulatorLauncher.log ([RVZINDEXER] lines)");
            }
            finally
            {
                WaitForRvzKeyPress();
            }
        }

        private static RvzIndexResult IndexRvzSystem(string systemName, int consoleId, string dolphinTool)
        {
            string romPath = Path.Combine(Program.AppConfig.GetFullPath("roms"), systemName);
            string[] rvzFiles = Directory.Exists(romPath) ? Directory.GetFiles(romPath, "*.rvz", SearchOption.AllDirectories) : new string[0];

            if (rvzFiles.Length < 1)
            {
                WriteRvzConsole("[" + systemName + "] No .rvz file found.");
                return null;
            }

            var hashLib = LoadHashLibrary(consoleId);
            if (hashLib.Count == 0)
            {
                SimpleLogger.Instance.Info("[RVZINDEXER] Hash library unavailable for " + systemName);
                WriteRvzConsole("[" + systemName + "] ERROR: unable to download the RetroAchievements hash library.");
                return null;
            }

            var result = new RvzIndexResult { Total = rvzFiles.Length };

            string gameListFile = Path.Combine(romPath, "gamelist.xml");
            XDocument doc = File.Exists(gameListFile)
                ? XDocument.Load(gameListFile)
                : new XDocument(new XDeclaration("1.0", null, null), new XElement("gameList"));

            if (doc.Root == null)
                doc.Add(new XElement("gameList"));

            // Index existing entries by relative path (handles subfolders)
            var games = new Dictionary<string, XElement>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in doc.Root.Elements("game"))
            {
                string p = NormalizeGamePath(g.Element("path")?.Value, romPath);
                if (p != null && !games.ContainsKey(p))
                    games[p] = g;
            }

            Func<string, string> relPathOf = f => f.Substring(romPath.Length + 1).Replace('\\', '/');

            // Progress weight: Wii images are fully read by DolphinTool (size), GameCube ones are not (count)
            bool weightBySize = consoleId == 19;
            long totalWeight = 0;
            int hashCount = 0;

            foreach (var rvz in rvzFiles)
            {
                XElement g;
                games.TryGetValue(relPathOf(rvz), out g);

                if (NeedsDolphinHash(g))
                {
                    totalWeight += GetHashWeight(rvz, weightBySize);
                    hashCount++;
                }
            }

            string userPath = Path.Combine(Program.AppConfig.GetFullPath("saves"), systemName, "dolphin-emu", "User");
            bool modified = false;
            long doneWeight = 0;
            int hashIndex = 0;

            foreach (var rvz in rvzFiles)
            {
                string relPath = relPathOf(rvz);

                XElement game;
                games.TryGetValue(relPath, out game);

                if (!string.IsNullOrEmpty(game?.Element("cheevosId")?.Value))
                {
                    result.AlreadyIndexed++;
                    continue;
                }

                // Reuse stored hash to avoid running DolphinTool again (except the empty one from ES)
                string hash = game?.Element("cheevosHash")?.Value;
                if (NeedsDolphinHash(game))
                {
                    ShowRvzProgress(systemName, ++hashIndex, hashCount, doneWeight, totalWeight, Path.GetFileNameWithoutExtension(rvz));

                    SimpleLogger.Instance.Info("[RVZINDEXER] Hashing : " + rvz);
                    hash = GetRvzHash(dolphinTool, rvz, userPath);
                    doneWeight += GetHashWeight(rvz, weightBySize);

                    if (hash == null)
                    {
                        SimpleLogger.Instance.Info("[RVZINDEXER] Failed to hash file : " + rvz);
                        result.Failed++;
                        continue;
                    }
                }

                if (game == null)
                {
                    game = new XElement("game", new XElement("path", "./" + relPath));
                    doc.Root.Add(game);
                    games[relPath] = game;
                }

                modified |= SetOrCreateElement(game, "cheevosHash", hash);

                int gameId;
                if (hashLib.TryGetValue(hash, out gameId))
                {
                    SimpleLogger.Instance.Info("[RVZINDEXER] Match found : " + relPath + " -> ID=" + gameId);
                    modified |= SetOrCreateElement(game, "cheevosId", gameId.ToString());
                    result.Matched++;
                }
                else
                {
                    SimpleLogger.Instance.Info("[RVZINDEXER] No cheevos match for : " + relPath + " (" + hash + ")");
                    result.NoMatch++;
                }
            }

            if (hashCount > 0)
            {
                ShowRvzProgress(systemName, hashCount, hashCount, totalWeight, totalWeight, "done");
                try { Console.WriteLine(); } catch { }
            }

            if (modified)
                doc.Save(gameListFile);

            return result;
        }

        private class RvzIndexResult
        {
            public int Total;
            public int AlreadyIndexed;
            public int Matched;
            public int NoMatch;
            public int Failed;
        }

        private static void WriteRvzConsole(string text)
        {
            try { Console.WriteLine(text); } catch { }
        }

        // Keep the console open until a key is pressed (no-op without console)
        private static void WaitForRvzKeyPress()
        {
            try
            {
                // Ignore keys pressed during indexing
                while (Console.KeyAvailable)
                    Console.ReadKey(true);

                Console.WriteLine();
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey(true);
            }
            catch { }
        }

        private static bool NeedsDolphinHash(XElement game)
        {
            if (game == null)
                return true;

            if (!string.IsNullOrEmpty(game.Element("cheevosId")?.Value))
                return false;

            string hash = game.Element("cheevosHash")?.Value;
            return string.IsNullOrEmpty(hash) || hash == EmptyCheevosHash;
        }

        private static long GetHashWeight(string file, bool bySize)
        {
            if (!bySize)
                return 1;

            try { return Math.Max(1, new FileInfo(file).Length); }
            catch { return 1; }
        }

        // Single updated line in the calling console (silently ignored when there is no console)
        private static void ShowRvzProgress(string systemName, int index, int count, long done, long total, string name)
        {
            try
            {
                const int barSize = 30;
                int percent = total > 0 ? (int)(done * 100 / total) : 100;
                int filled = percent * barSize / 100;

                string line = "[" + systemName + "] [" + new string('#', filled) + new string('-', barSize - filled) + "] "
                    + percent.ToString().PadLeft(3) + "% " + index + "/" + count + " " + name;

                int width = Console.WindowWidth - 1;
                if (line.Length > width)
                    line = line.Substring(0, width);

                Console.Write("\r" + line.PadRight(width));
            }
            catch { }
        }

        private static string NormalizeGamePath(string path, string romPath)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            if (Path.IsPathRooted(path))
            {
                string full = Path.GetFullPath(path);
                if (!full.StartsWith(romPath + "\\", StringComparison.OrdinalIgnoreCase))
                    return null;

                path = full.Substring(romPath.Length + 1);
            }

            path = path.Replace('\\', '/');
            if (path.StartsWith("./"))
                path = path.Substring(2);

            return path;
        }

        private static bool SetOrCreateElement(XElement game, string name, string value)
        {
            var el = game.Element(name);
            if (el == null)
            {
                game.Add(new XElement(name, value));
                return true;
            }

            if (el.Value == value)
                return false;

            el.Value = value;
            return true;
        }

        private static string GetDolphinToolPath()
        {
            string path = Path.Combine(Program.AppConfig.GetFullPath("bios"), "dolphin-emu", "DolphinTool.exe");
            if (File.Exists(path))
                return path;

            path = Path.Combine(Program.AppConfig.GetFullPath("dolphin-emu"), "DolphinTool.exe");
            return File.Exists(path) ? path : null;
        }

        private static string GetRvzHash(string dolphinTool, string rvzPath, string userPath)
        {
            try
            {
                if (!Directory.Exists(userPath))
                    Directory.CreateDirectory(userPath);

                var psi = new ProcessStartInfo
                {
                    FileName = dolphinTool,
                    Arguments = "verify -u \"" + userPath + "\" -i \"" + rvzPath + "\" -a rchash",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                var output = new StringBuilder();

                using (var p = new Process { StartInfo = psi })
                {
                    // Async reads on both streams to avoid pipe deadlock
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
                    p.ErrorDataReceived += (s, e) => { };

                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();

                    if (!p.WaitForExit(60000))
                    {
                        try { p.Kill(); } catch { }
                        SimpleLogger.Instance.Info("[RVZINDEXER] DolphinTool timeout : " + rvzPath);
                        return null;
                    }

                    p.WaitForExit(); // flush async output
                }

                var m = Regex.Match(output.ToString(), @"\b[0-9a-fA-F]{32}\b");
                return m.Success ? m.Value.ToUpperInvariant() : null;
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[RVZINDEXER] DolphinTool error : " + ex.Message, ex);
                return null;
            }
        }

        private static Dictionary<string, int> LoadHashLibrary(int consoleId)
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                // WebClient without user agent: RA rejects WebTools browser user agent (403)
                using (var client = new WebClient())
                {
                    string json = client.DownloadString("https://retroachievements.org/dorequest.php?r=hashlibrary&c=" + consoleId);
                    if (string.IsNullOrEmpty(json))
                        return result;

                    foreach (Match m in Regex.Matches(json, @"""([0-9a-fA-F]{32})""\s*:\s*(\d+)"))
                    {
                        int id;
                        if (int.TryParse(m.Groups[2].Value, out id))
                            result[m.Groups[1].Value.ToUpperInvariant()] = id;
                    }
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[RVZINDEXER] Failed to load hash library for console " + consoleId + " : " + ex.Message, ex);
            }

            return result;
        }
        #endregion

        private static bool IsDolphinBarPresent()
        {
            if (_dolphinBarPresent.HasValue)
                return _dolphinBarPresent.Value;

            _dolphinBarPresent = false;

            try
            {
                // Mayflash confirmed every DolphinBar revision advertises this
                // descriptor with a VID:PID of 057e:0306 (see Dolphin IOWin.cpp).
                const string mayflashDesc = "Mayflash Wiimote PC Adapter";

                using (var searcher = new ManagementObjectSearcher(@"root\CIMV2",
                    @"SELECT PNPDeviceID FROM Win32_PnPEntity WHERE Present = True " +
                    @"AND PNPClass = 'HIDClass' AND PNPDeviceID LIKE '%VID_057E&PID_0306%'"))
                {
                    foreach (ManagementObject device in searcher.Get())
                    {
                        string pnpId = device["PNPDeviceID"] as string;
                        if (string.IsNullOrEmpty(pnpId))
                            continue;

                        string desc = DeviceHelper.GetParentBusReportedDeviceDesc(pnpId);
                        SimpleLogger.Instance.Info("[DolphinBar] " + pnpId + " -> desc=" + desc);

                        if (mayflashDesc.Equals(desc, StringComparison.InvariantCultureIgnoreCase))
                        {
                            SimpleLogger.Instance.Info("[INFO] Mayflash DolphinBar detected, disabling wiimote continuous scanning.");
                            _dolphinBarPresent = true;
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[WARNING] DolphinBar detection failed: " + ex.Message);
            }

            return _dolphinBarPresent.Value;
        }
    }

    public class TriforceGame
    {
        public string Game { get; set; }
        public InputKeyMapping InputProfile { get; set; }
        public List<string> GameIDs { get; private set; }
        public List<string> GameIDsCrediar { get; private set; }
        public List<string> Codes { get; private set; }

        public static TriforceGame[] TriforceGames = new TriforceGame[]
        {
                new TriforceGame() { Game = "Mario_Kart_GP", InputProfile = DolphinControllers.mkMapping, GameIDs = new List<string> { "GKPJ6E" }, GameIDsCrediar = new List<string> { "SBKP" }, Codes = new List<string> { "KP", "KZ" } },
                new TriforceGame() { Game = "Mario_Kart_GP2", InputProfile = DolphinControllers.mkMapping, GameIDs = new List<string> { "GNLJ82", "GNLE82" }, GameIDsCrediar = new List<string> { "SBNL" }, Codes = new List<string> { "NJ", "NL" } },
                new TriforceGame() { Game = "F-ZeroAX", InputProfile = DolphinControllers.fzeroMapping, GameIDs = new List<string> { "GGGE6E" }, GameIDsCrediar = new List<string> { "SBGG" }, Codes = new List<string> { "GG" } },
                new TriforceGame() { Game = "F-ZeroAX_Monster_Ride", InputProfile = DolphinControllers.fzeroMapping, GameIDs = new List<string> { "GHAE6E" }, GameIDsCrediar = new List<string> { "SBHA" }, Codes = new List<string> { "HA" } },
                new TriforceGame() { Game = "Gekitou_Pro_Yakyuu", InputProfile = DolphinControllers.vs2002Mapping, GameIDs = new List<string> { "GGXJ6E" }, GameIDsCrediar = new List<string> { "SBGX" }, Codes = new List<string> { "GX" } },
                new TriforceGame() { Game = "VS3 2002", InputProfile = DolphinControllers.vs2002Mapping, GameIDs = new List<string> { "GEYP6E", "GEYJ6E" }, GameIDsCrediar = new List<string> { "SBEY" }, Codes = new List<string> { "EY", "EJ", "EL", "SB", "12" } },
                new TriforceGame() { Game = "VS4", InputProfile = DolphinControllers.vsMapping, GameIDs = new List<string> { "GJAP6E", "GHZW6E" }, GameIDsCrediar = new List<string> { "SBJA", "SBHN", "SBHZ" }, Codes = new List<string> { "JA", "JJ", "HJ", "HN", "HZ" } },
                new TriforceGame() { Game = "VS4_2006_JAP", InputProfile = DolphinControllers.vsMapping, GameIDs = new List<string> { "GLKJ6E" }, GameIDsCrediar = new List<string> { "SBLK" }, Codes = new List<string> { "LK", "LJ" } },
                new TriforceGame() { Game = "VS4_2006", InputProfile = DolphinControllers.vsMapping, GameIDs = new List<string> { "GLLP6E" }, GameIDsCrediar = new List<string> { "SBLL" }, Codes = new List<string> { "LL" } },
                new TriforceGame() { Game = "Standard", InputProfile = DolphinControllers.triforceMapping, GameIDs = new List<string>(), GameIDsCrediar = new List<string>(), Codes = new List<string>() }
        };

        public static TriforceGame GetByGameId(string gameId, bool isTriforce)
        {
            if (!isTriforce)
                return null;

            if (string.IsNullOrEmpty(gameId))
                return TriforceGames.First(g => g.Game == "Standard");

            var game = TriforceGames.FirstOrDefault(g =>
                (g.GameIDs != null && g.GameIDs.Contains(gameId, StringComparer.OrdinalIgnoreCase)) ||
                (g.GameIDsCrediar != null && g.GameIDsCrediar.Contains(gameId, StringComparer.OrdinalIgnoreCase)));

            // Fallback on the Triforce game code, like Dolphin does (AMMediaboard.cpp), to cover other revisions/regions
            if (game == null)
            {
                string code = GetTriforceCode(gameId);
                if (code != null)
                    game = TriforceGames.FirstOrDefault(g => g.Codes != null && g.Codes.Contains(code, StringComparer.OrdinalIgnoreCase));
            }

            return game ?? TriforceGames.First(g => g.Game == "Standard");
        }

        // Triforce game code: characters 2-3 of the 6-char game ID, or the last 2 characters of the 4-char "SBxx" Crediar IDs
        private static string GetTriforceCode(string gameId)
        {
            if (gameId.Length == 6)
                return gameId.Substring(1, 2);

            if (gameId.Length == 4 && gameId.StartsWith("SB", StringComparison.OrdinalIgnoreCase))
                return gameId.Substring(2, 2);

            return null;
        }
    }

    public class Patch
    {
        public string PatchFeature { get; set; }
        public string FeatureValue { get; set; }            // Feature value enabling the patch, empty = boolean feature
        public string PatchName { get; set; }
        public bool isGecko { get; set; } = false;
        public string Region { get; set; }                  // 4th character of the game ID (E, J, P, W), empty = all regions
        public bool CrediarOnly { get; set; } = false;      // Only needed by the dolphin-triforce (Crediar) build
        public string Default { get; set; }                 // State on AUTO: "all", "crediar", empty = disabled
        public List<string> Aliases { get; set; } = new List<string>();   // Former patch names, always disabled
        public List<string> Lines { get; set; } = new List<string>();
    }

    public class GamePatches
    {
        public string GameName { get; set; }
        public string GameId { get; set; }
        public string GameIdCrediar { get; set; }
        public List<Patch> Patches { get; set; } = new List<Patch>();
    }
}
