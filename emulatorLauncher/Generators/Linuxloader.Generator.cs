using EmulatorLauncher.Common;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.PadToKeyboard;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using EmulatorLauncher.Common.Lightguns;

namespace EmulatorLauncher
{
    partial class LinuxloaderGenerator : Generator
    {
        public LinuxloaderGenerator()
        {
            DependsOnDesktopResolution = true;
        }

        private BezelFiles _bezelFileInfo;
        private ScreenResolution _resolution;
        private string _path;
        private string _romName;

        public override System.Diagnostics.ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            SimpleLogger.Instance.Info("[Generator] Getting " + emulator + " path and executable name.");

            string path = AppConfig.GetFullPath("linuxloader");
            _path = path;

            string exe = Path.Combine(path, "linuxloader.exe");
            if (!File.Exists(exe))
                return null;

            SetSdl3EmulatorVersion(exe);

            _romName = Path.GetFileNameWithoutExtension(rom);

            // Check existence of config file, if not create it
            string controlsFile = Path.Combine(path, "controls.ini");
            if (!File.Exists(controlsFile))
            {
                try
                {
                    var linuxloaderCreateControls = new ProcessStartInfo()
                    {
                        FileName = exe,
                        WorkingDirectory = path,
                        Arguments = "--create controls",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };

                    using (var process = new Process())
                    {
                        process.StartInfo = linuxloaderCreateControls;
                        process.Start();
                        process.WaitForExit(8000);
                    }

                    if (!File.Exists(controlsFile))
                        SimpleLogger.Instance.Warning("[WARNING] controls.ini was not generated in time, only the keys RetroBat writes explicitly will be present.");
                }
                catch { SimpleLogger.Instance.Error("[ERROR] Unable to create controls.ini file."); }
            }

            // check existence of config file, if not create it
            string configFile = Path.Combine(path, "linuxloader.ini");
            if (!File.Exists(configFile))
            {
                try
                {
                    var linuxloaderCreateConfig = new ProcessStartInfo()
                    {
                        FileName = exe,
                        WorkingDirectory = path,
                        Arguments = "--create config",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };

                    using (var process = new Process())
                    {
                        process.StartInfo = linuxloaderCreateConfig;
                        process.Start();
                        process.WaitForExit(8000);
                    }

                    if (!File.Exists(configFile))
                        SimpleLogger.Instance.Warning("[WARNING] linuxloader.ini was not generated in time, only the keys RetroBat writes explicitly will be present.");
                }
                catch { SimpleLogger.Instance.Error("[ERROR] Unable to create linuxloader.ini file."); }
            }

            string gamePath = GetGamePath(rom);

            if (string.IsNullOrEmpty(gamePath))
            {
                throw new Exception("Unable to find game path for " + rom);
            }

            List<string> commandArray = new List<string>();

            bool fullscreen = ShouldRunFullscreen();

            // Bezels : Lindbergh games are mostly 16:9
            // AUTO ==> no decoration.
            string llBezel = SystemConfig.isOptSet("bezel") ? SystemConfig["bezel"] : null;
            bool bezelSelected = !string.IsNullOrEmpty(llBezel)
                && !llBezel.Equals("auto", StringComparison.InvariantCultureIgnoreCase)
                && !llBezel.Equals("none", StringComparison.InvariantCultureIgnoreCase);

            if (!bezelSelected)
            {
                // "forceNoBezel" rather than bezel="none" : linuxloader has its own Sinden border
                SystemConfig["forceNoBezel"] = "1";

                if (SystemConfig.getOptBoolean("use_guns")
                    && !SystemConfig.isOptSet("ll_sindenborder")
                    && RawLightgun.IsSindenLightGunConnected())
                {
                    SystemConfig["ll_sindenborder"] = "true";
                    SimpleLogger.Instance.Info("[GUNS] Sinden detected : enabling linuxloader native white border.");
                }

                SimpleLogger.Instance.Info("[GENERATOR] No decoration selected : bezels disabled for linuxloader.");
            }

            if (fullscreen)
            {
                if (!ReshadeManager.Setup(ReshadeBezelType.opengl, ReshadePlatform.x86, system, rom, path, resolution, emulator))
                    _bezelFileInfo = BezelFiles.GetBezelFiles(system, rom, resolution, emulator);
            }

            _resolution = resolution;

            SetupConfiguration(configFile, commandArray, gamePath, fullscreen);
            CreateControllerConfiguration(controlsFile, gamePath);

            if (File.Exists(configFile))
            {
                commandArray.Add("-c");
                commandArray.Add("\"" + configFile + "\"");
            }

            string customControls = SystemConfig.isOptSet("ll_controlconfig") ? SystemConfig["ll_controlconfig"] : null;

            if (!string.IsNullOrEmpty(customControls) && File.Exists(customControls))
            {
                commandArray.Add("-o");
                commandArray.Add("\"" + customControls + "\"");
            }
            else if (File.Exists(controlsFile) && !Program.SystemConfig.getOptBoolean("disableautocontrollers"))
            {

                commandArray.Add("-o");
                commandArray.Add("\"" + controlsFile + "\"");
            }

            string controllerDBFile = Path.Combine(path, "gamecontrollerdb.txt");
            if (File.Exists(controllerDBFile))
            {
                commandArray.Add("-d");
                commandArray.Add("\"" + controllerDBFile + "\"");
            }

            commandArray.Add("-g");
            commandArray.Add("\"" + gamePath + "\"");

            if (SystemConfig.getOptBoolean("ll_testmode"))
                commandArray.Add("-t");

            string args = string.Join(" ", commandArray);

            // U-Shoot starts linuxloader itself
            var ushoot = PrepareUShoot(exe, args, gamePath, system);
            if (ushoot != null)
                return ushoot;

            return new ProcessStartInfo()
            {
                FileName = exe,
                Arguments = args,
                WorkingDirectory = path,
            };
        }

        private string GetGamePath(string rom)
        {
            if (File.Exists(rom))
                return Path.GetDirectoryName(rom);

            if (!Directory.Exists(rom))
                return string.Empty;

            string launcherPath = null;
            string gamesConfig = Path.Combine(AppConfig.GetFullPath("retrobat"), "system", "tools", "linuxloaderconfig.yml");
            if (File.Exists(gamesConfig))
            {
                try
                {
                    var knownGames = ParseLauncherPaths(gamesConfig);
                    knownGames.TryGetValue(Path.GetFileNameWithoutExtension(rom), out launcherPath);
                }
                catch { SimpleLogger.Instance.Error("[ERROR] Unable to parse linuxloaderconfig.yml file."); }
            }

            // Standard dump (disk0\<launcher path>) first, then game files directly in the .game folder
            var candidates = new List<string>();
            string disk0 = Path.Combine(rom, "disk0");

            if (!string.IsNullOrEmpty(launcherPath))
            {
                candidates.Add(Path.Combine(disk0, launcherPath));
                candidates.Add(Path.Combine(rom, launcherPath));
            }

            candidates.Add(disk0);
            candidates.Add(rom);

            string gamePath = candidates.First(Directory.Exists);
            SimpleLogger.Instance.Info("[Generator] Game path: " + gamePath);

            return gamePath;
        }

        private void SetupConfiguration(string conf, List<string> commandArray, string gamePath, bool fullscreen)
        {
            try
            {
                string gameConfigFile = Path.Combine(gamePath, "linuxloader.ini");
                if (File.Exists(gameConfigFile))
                {
                    AddFileForRestoration(gameConfigFile);
                    try { File.Delete(gameConfigFile); }
                    catch { }
                }

                using (IniFile ini = new IniFile(conf, IniOptions.UseSpaces | IniOptions.KeepEmptyLines))
                {
                    ini.WriteValue("Display", "FULLSCREEN", fullscreen ? "true" : "false");

                    // Screen : SDL display index (primary first), loader default when MonitorIndex is not set
                    int displayIndex = Program.IsMonitorIndexSet ? Displays.IndexOf(Program.TargetScreen, MonitorOrder.SdlLike) : 0;
                    ini.WriteValue("Display", "DISPLAY_INDEX", Math.Max(displayIndex, 0).ToString());

                    BindBoolIniFeatureOn(ini, "Display", "KEEP_ASPECT_RATIO", "ll_keepratio", "true", "false");
                    ini.WriteValue("Display", "SCALING_FILTER", SystemConfig.isOptSet("smooth") && !SystemConfig.getOptBoolean("smooth") ? "NEAREST" : "LINEAR");
                    BindBoolIniFeatureOn(ini, "Display", "HIDE_CURSOR", "ll_hide_cursor", "true", "false");
                    BindBoolIniFeatureOn(ini, "Display", "FPS_LIMITER_ENABLED", "ll_fpsLimiter", "true", "false");
                    BindIniFeature(ini, "Display", "FPS_TARGET", "ll_fpstarget", "60.0");
                    BindBoolIniFeatureOn(ini, "Display", "BOOST_RENDER_RES", "ll_boostrender", "true", "false");
                    BindBoolIniFeature(ini, "Display", "FPS_OVERLAY_ENABLED", "ll_showfps", "true", "false");
                    
                    if (SystemConfig.isOptSet("ll_cpufreq") && !string.IsNullOrEmpty(SystemConfig["ll_cpufreq"]))
                        ini.WriteValue("GameSpecific", "CPU_FREQ_GHZ", SystemConfig["ll_cpufreq"]);
                    else
                        ini.WriteValue("GameSpecific", "CPU_FREQ_GHZ", "0.0");

                    if (SystemConfig.getOptBoolean("ll_sindenborder"))
                    {
                        ini.WriteValue("Display", "BORDER_ENABLED", "true");
                        ini.WriteValue("Display", "WHITE_BORDER_PERCENTAGE", "2");
                        ini.WriteValue("Display", "BLACK_BORDER_PERCENTAGE", "0");
                    }
                    else
                    {
                        ini.WriteValue("Display", "BORDER_ENABLED", "false");
                    }

                    ini.WriteValue("Input", "INPUT_MODE", "1");

                    BindIniFeature(ini, "Emulation", "REGION", "ll_region", "EX");
                    BindBoolIniFeature(ini, "Emulation", "FREEPLAY", "ll_freeplay", "true", "none");

                    if (SystemConfig.getOptBoolean("ll_crosshair"))
                    {
                        ini.WriteValue("CrossHairs", "ENABLE_CROSSHAIRS", "true");
                        ini.WriteValue("CrossHairs", "GSEVO_CROSSHAIR_ALWAYS_ON", "true");
                        ini.WriteValue("CrossHairs", "GSEVO_CROSSHAIR_ALWAYS_OFF", "false");
                    }
                    else
                    {
                        ini.WriteValue("CrossHairs", "ENABLE_CROSSHAIRS", "false");
                        ini.WriteValue("CrossHairs", "GSEVO_CROSSHAIR_ALWAYS_ON", "false");
                        ini.WriteValue("CrossHairs", "GSEVO_CROSSHAIR_ALWAYS_OFF", "true");
                    }
                    // P2 crosshair : no default template is assumed for P2 (unlike cross1.png for P1),
                    // only written when the user explicitly provides one via ll_crosshair2
                    if (SystemConfig.getOptBoolean("ll_crosshair") && SystemConfig.isOptSet("ll_crosshair2") && !string.IsNullOrEmpty(SystemConfig["ll_crosshair2"]) && File.Exists(SystemConfig["ll_crosshair2"]))
                        ini.WriteValue("CrossHairs", "P2_CROSSHAIR_PATH", "\"" + SystemConfig["ll_crosshair2"] + "\"");
                    else
                        ini.WriteValue("CrossHairs", "P2_CROSSHAIR_PATH", "\"\"");

                    // crosshairs
                    string cross1Path = Path.Combine(_path, "cross", "cross1.png");
                    if (!File.Exists(cross1Path))
                    {
                        string templateCross1 = Path.Combine(AppConfig.GetFullPath("retrobat"), "system", "templates", "crosshairs", "cross1.png");
                        if (File.Exists(templateCross1))
                        {
                            try
                            {
                                Directory.CreateDirectory(Path.GetDirectoryName(cross1Path));
                                File.Copy(templateCross1, cross1Path);
                            }
                            catch { SimpleLogger.Instance.Warning("[GUNS] Unable to provision default crosshair."); }
                        }
                    }

                    if (SystemConfig.isOptSet("ll_crosshair1") && !string.IsNullOrEmpty(SystemConfig["ll_crosshair1"]) && File.Exists(SystemConfig["ll_crosshair1"]))
                        cross1Path = SystemConfig["ll_crosshair1"];

                    if (SystemConfig.getOptBoolean("ll_crosshair") && File.Exists(cross1Path))
                        ini.WriteValue("CrossHairs", "P1_CROSSHAIR_PATH", "\"" + cross1Path + "\"");
                    else
                        ini.WriteValue("CrossHairs", "P1_CROSSHAIR_PATH", "\"\"");

                    // Game fixes
                    BindBoolIniFeature(ini, "Graphics", "HUMMER_FLICKER_FIX", "ll_hummer_flicker_fix", "true", "false");
                    BindIniFeature(ini, "GameSpecific", "PRIMEVAL_HUNT_SCREEN_MODE", "ll_primeval_hunt_screen_mode", "2");
                    BindBoolIniFeature(ini, "GameSpecific", "SKIP_OUTRUN_CABINET_CHECK", "ll_skip_outrun_cabinet_check", "true", "false");
                    BindBoolIniFeature(ini, "GameSpecific", "RAMBO_GUNS_SWITCH", "ll_rambo_guns_switch", "true", "false");
                }
            }
            catch { SimpleLogger.Instance.Error("[ERROR] Unable to save config ini file."); }
        }

        public override PadToKey SetupCustomPadToKeyMapping(PadToKey mapping)
        {
            PadToKey.AddOrUpdateKeyMapping(mapping, "linuxloader", InputKey.hotkey | InputKey.start, "(%{CLOSE})");

            return mapping;
        }

        public override int RunAndWait(ProcessStartInfo path)
        {
            FakeBezelFrm bezel = null;

            if (_bezelFileInfo != null)
                bezel = _bezelFileInfo.ShowFakeBezel(_resolution);

            Process process = Process.Start(path);
            Job.Current.AddProcess(process);
            
            process.WaitForExit();

            try
            {
                bezel?.Dispose();
                ReshadeManager.UninstallReshader(ReshadeBezelType.opengl, _path);
            }
            catch { }

            return 0;
        }

        public override void Cleanup()
        {
            base.Cleanup();

            if (_demulshooter)
                Demulshooter.KillDemulShooter();
        }

        public static Dictionary<string, string> ParseLauncherPaths(string ymlPath)
        {
            var yml = YmlFile.Load(ymlPath);
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var element in yml.Elements)
            {
                var container = element as YmlContainer;
                if (container == null)
                    continue;

                string launcherPath = container["launcher_path"]?.Trim('"') ?? "";

                if (string.IsNullOrEmpty(container.Name))
                    continue;

                result[container.Name] = launcherPath;
            }

            return result;
        }
    }
}
