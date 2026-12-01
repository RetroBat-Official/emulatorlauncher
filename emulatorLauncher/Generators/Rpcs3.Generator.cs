using EmulatorLauncher.Common;
using EmulatorLauncher.Common.FileFormats;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static EmulatorLauncher.Common.KeyboardInterceptor;

namespace EmulatorLauncher
{
    partial class Rpcs3Generator : Generator
    {
        public Rpcs3Generator()
        {
            DependsOnDesktopResolution = true;
        }

        private string _squashfsDev_hdd0Path = null;
        private bool _noGameOverride = true;
        private string _path;

        public override System.Diagnostics.ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            SimpleLogger.Instance.Info("[Generator] Getting " + emulator + " path and executable name.");

            string path = AppConfig.GetFullPath(emulator);

            if (string.IsNullOrEmpty(path) && emulator != "rpcs3")
                path = AppConfig.GetFullPath("rpcs3");

            _path = path;

            string exe = Path.Combine(path, "rpcs3.exe");
            if (!File.Exists(exe))
                return null;

            bool romIsSquashfs = Path.GetExtension(rom).ToLowerInvariant().Contains("squashfs");

            if (Path.GetExtension(rom).ToLower() != ".iso")
                rom = this.TryUnZipGameIfNeeded(system, rom);

            // PSN squashfs: mounted drive exposes dev_hdd0/game/<GAMEID>/USRDIR/EBOOT.BIN
            if (romIsSquashfs && Directory.Exists(rom))
            {
                string dev_hdd0 = Path.Combine(rom, "dev_hdd0");
                if (Directory.Exists(Path.Combine(dev_hdd0, "game")))
                {
                    _squashfsDev_hdd0Path = dev_hdd0;
                    SimpleLogger.Instance.Info("[Generator] PSN squashfs detected, dev_hdd0 at: " + dev_hdd0);
                }
            }
            
            string savesPath = Path.Combine(AppConfig.GetFullPath("saves"), "ps3", "rpcs3");
            if (!Directory.Exists(savesPath))
                savesPath = path;

            try
            {
                if (Directory.Exists(rom))
                {
                    string gameFolder = rom;

                    // Update, DLC and PSN packages (.pkg) of the folder, installed before launch
                    LoadFolderPackages(gameFolder);

                    rom = Directory.GetFiles(gameFolder, "EBOOT.BIN", SearchOption.AllDirectories).FirstOrDefault();

                    // Disc image with its packages
                    if (rom == null)
                        rom = Directory.GetFiles(gameFolder, "*.iso").FirstOrDefault();

                    // PSN game: launched with the title id of its game package
                    if (rom == null)
                    {
                        var game = _ps3Packages.FirstOrDefault(p => p.Kind == Ps3PackageKind.Game);
                        if (game != null)
                            rom = "%RPCS3_GAMEID%:" + game.TitleId;
                    }

                    if (rom == null)
                        throw new ApplicationException("Unable to find any game in the provided folder");
                }

                else if (Path.GetExtension(rom).Equals(".m3u", StringComparison.OrdinalIgnoreCase))
                {
                    string romPath = Path.GetDirectoryName(rom);
                    string line = FileTools.ReadFirstValidLine(rom)?.Trim();

                    if (string.IsNullOrEmpty(line))
                        throw new ApplicationException("Unable to find any path in the m3u.");

                    if (FileTools.IsPathFullyQualified(line))
                        rom = line;
                    else if (line.StartsWith("EMULATORPATH", StringComparison.OrdinalIgnoreCase))
                        rom = Path.Combine(path, line.Substring(13));
                    else if (line.StartsWith("SAVESPATH", StringComparison.OrdinalIgnoreCase))
                        rom = Path.Combine(savesPath, line.Substring(10));
                    else if (line.StartsWith("ROMPATH", StringComparison.OrdinalIgnoreCase))
                        rom = Path.Combine(romPath, line.Substring(8));
                    else if (line.StartsWith("GAMEID", StringComparison.OrdinalIgnoreCase))
                    {
                        int colonIndex = line.IndexOf(':');
                        if (colonIndex != -1)
                        {
                            string gameID = line.Substring(colonIndex + 1).Trim();
                            rom = "%RPCS3_GAMEID%:" + gameID;
                        }
                        else
                        {
                            string gameID = line.Substring(6).Trim();
                            rom = "%RPCS3_GAMEID%:" + gameID;
                        }
                    }

                    else
                    {
                        string tempPath;
                        if (line.StartsWith(".\\") || line.StartsWith("./"))
                            tempPath = line.Substring(2);
                        else if (line.StartsWith("\\") || line.StartsWith("/"))
                            tempPath = line.Substring(1);
                        else
                            tempPath = line;

                        rom = Path.Combine(romPath, tempPath);
                        if (!File.Exists(rom))
                            rom = Path.Combine(savesPath, tempPath);
                        if (!File.Exists(rom))
                            rom = Path.Combine(path, tempPath);
                    }
                }

                else if (Path.GetExtension(rom).Equals(".psn", StringComparison.OrdinalIgnoreCase))
                {
                    string gameID = FileTools.ReadFirstValidLine(rom)?.Trim();

                    if (string.IsNullOrEmpty(gameID))
                        throw new ApplicationException("Unable to find any path in the m3u.");

                    rom = "%RPCS3_GAMEID%:" + gameID;
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[Generator] Error processing ROM path: " + ex.Message);
                throw new ApplicationException("Error parsing m3u file: " + ex.Message);
            }

            // Fullscreen
            bool fullscreen = ShouldRunFullscreen();

            List<string> commandArray = new List<string>
            {
                StringExtensions.QuoteString(rom),
            };

            if (!SystemConfig.getOptBoolean("rpcs3_gui"))
            {
                commandArray.Add("--no-gui");

                if (fullscreen)
                    commandArray.Add("--fullscreen");
            }

            // config file management
            string configFilePath = Path.Combine(path, "config", "config.yml");

            if (SystemConfig.isOptSet("rpcs3_custom_config") && !string.IsNullOrEmpty(SystemConfig["rpcs3_custom_config"]))
            {
                _noGameOverride = SystemConfig["rpcs3_custom_config"] == "strict" || SystemConfig["rpcs3_custom_config"] == "default";
                bool overrideConfig = SystemConfig["rpcs3_custom_config"] == "strict";

                if (overrideConfig)
                {
                    commandArray.Add("--config");
                    commandArray.Add(StringExtensions.QuoteString(configFilePath));
                }
            }

            if (_noGameOverride)
            {
                string gameConfigPath = Path.Combine(path, "config", "custom_configs");
                string targetConfigPath = Path.Combine(path, "config", "custom_configs_backup");

                // Keep a backup left by a session that did not end properly: Cleanup restores it
                if (Directory.Exists(gameConfigPath) && Directory.Exists(targetConfigPath))
                    MergeIntoBackup(gameConfigPath, targetConfigPath);

                if (!Directory.Exists(targetConfigPath))
                {
                    try { Directory.Move(gameConfigPath, targetConfigPath); }
                    catch { }
                }
            }

            string args = string.Join(" ", commandArray);

            // If game was uncompressed, say we are going to launch, so the deletion will not be silent
            ValidateUncompressedGame();
            
            // Configuration
            SetupGuiConfiguration(path);
            SetupConfiguration(path, fullscreen);
            SetupVFSConfiguration(path, savesPath);
            CreateControllerConfiguration(path);

            // Check if firmware is installed in emulator, if not and if firmware is available in \bios path then install it instead of running the game
            string firmware = Path.Combine(path, "dev_flash", "vsh", "etc", "version.txt");
            string biosPath = AppConfig.GetFullPath("bios");
            string biosPs3 = Path.Combine(biosPath, "PS3UPDAT.PUP");

            if (!File.Exists(firmware) && !File.Exists(biosPs3))
                throw new ApplicationException("PS3 firmware is not installed in rpcs3 emulator, either place it in \\bios folder, or launch the emulator and install the firmware.");

            else if (!File.Exists(firmware) && File.Exists(biosPs3))
            {
                SimpleLogger.Instance.Info("[INFO] Firmware not installed, launching RPCS3 with 'installfirmware' command.");
                List<string> commandArrayfirmware = new List<string>
                {
                    "--installfw",
                    StringExtensions.QuoteString(biosPs3)
                };
                    
                string argsfirmware = string.Join(" ", commandArrayfirmware);

                return new ProcessStartInfo()
                {
                    FileName = exe,
                    WorkingDirectory = path,
                    Arguments = argsfirmware,
                };
            }

            // Install the packages of the game folder not yet installed
            if (_squashfsDev_hdd0Path == null)
                InstallFolderPackages(exe, path, Path.Combine(savesPath, "dev_hdd0"), rom);

            if (FileTools.IsExtension(rom, ".lnk"))
            {
                return new ProcessStartInfo()
                {
                    FileName = rom,
                    WorkingDirectory = path,
                };
            }

            return new ProcessStartInfo()
            {
                FileName = exe,
                WorkingDirectory = path,
                Arguments = args,
            };
        }

        public override int RunAndWait(System.Diagnostics.ProcessStartInfo path)
        {
            foreach (Process px in Process.GetProcessesByName("rpcs3"))
            {
                try { px.Kill(); }
                catch (Exception ex) { SimpleLogger.Instance.Warning("[RunAndWait] Unable to kill existing rpcs3 process: " + ex.Message); }
            }

            var process = StartEmulator(path);
            if (process == null)
                return ExitCode == ExitCodes.CustomError ? (int)ExitCodes.CustomError : 0;

            var runTime = Stopwatch.StartNew();
            Job.Current.AddProcess(process);

            using (var escHook = new KeyboardInterceptor(process, new KeyTrigger(Keys.Escape)))
            {
                process.WaitForExit();

                int exitCode = ReportExitCode(process, path);

                // In some cases, the process seems to be launched again by the main one : its first exit code means nothing
                var relaunched = Process.GetProcessesByName("rpcs3").FirstOrDefault();
                if (relaunched != null)
                {
                    relaunched.WaitForExit();
                    return ExitCode == ExitCodes.CustomError ? (int)ExitCodes.CustomError : 0;
                }

                return HandleExitCode(exitCode, runTime.Elapsed, path) != 0 ? (int)ExitCodes.CustomError : 0;
            }
        }

        /// <summary>
        /// Set options in rpcs3 GUI settings to disable prompts (updates, exit, launching game...)
        /// </summary>
        /// <param name="path"></param>
        private void SetupGuiConfiguration(string path)
        {
            try
            {
                SimpleLogger.Instance.Info("[GENERATOR] Writing to GuiConfigs\\CurrentSettings.ini file.");

                string guiSettings = Path.Combine(path, "GuiConfigs", "CurrentSettings.ini");
                using (IniFile ini = new IniFile(guiSettings))
                {
                    ini.WriteValue("main_window", "confirmationBoxExitGame", "false");
                    ini.WriteValue("main_window", "infoBoxEnabledInstallPUP", "false");
                    ini.WriteValue("main_window", "infoBoxEnabledWelcome", "false");
                    ini.WriteValue("main_window", "confirmationBoxBootGame", "false");
                    ini.WriteValue("main_window", "infoBoxEnabledInstallPKG", "false");
                    ini.WriteValue("Meta", "checkUpdateStart", "false");

                    if (SystemConfig.isOptSet("discord") && SystemConfig.getOptBoolean("discord"))
                        ini.WriteValue("Meta", "useRichPresence", "true");
                    else
                        ini.WriteValue("Meta", "useRichPresence", "false");

                    if (SystemConfig.isOptSet("rpcs3_guns") && SystemConfig["rpcs3_guns"] != "none")
                        ini.WriteValue("GSFrame", "lockMouseInFullscreen", "false");
                    else
                        ini.WriteValue("GSFrame", "lockMouseInFullscreen", "true");

                    ini.WriteValue("GSFrame", "disableMouse", "true");

                    if (Program.IsMonitorIndexSet)
                    {
                        // gs_frame.cpp : index 0-based in QGuiApplication::screens(),
                        // Qt order = primary first, same as SDL order.
                        int index = Displays.IndexOf(Program.TargetScreen, MonitorOrder.SdlLike);
                        if (index >= 0)
                        {
                            // RPCS3 saves its window geometry on every close (gs_frame::hide_on_close) and reuses it
                            // when "screen" matches the last used screen (gui_application.cpp). A restored geometry can
                            // land on the wrong monitor, so always drop it and let RPCS3 center the window on the target screen.
                            ini.Remove("GSFrame", "geometry");
                            ini.WriteValue("GSFrame", "screen", index.ToString());
                        }
                    }

                    ini.WriteValue("Shortcuts", "game_window_pause_play", "P");
                    ini.WriteValue("Shortcuts", "game_window_savestate", "F2");
                    ini.WriteValue("Shortcuts", "game_window_screenshot", "F8");
                    ini.WriteValue("Shortcuts", "game_window_toggle_fullscreen", "F");
                    ini.WriteValue("Shortcuts", "gw_home_menu", "F1");
                    ini.WriteValue("Shortcuts", "gw_mute_unmute", "M");
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[GENERATOR] Error writing to GuiConfigs\\CurrentSettings.ini file: " + ex.Message);
            }
        }

        private void SetupVFSConfiguration(string path, string savesPath)
        {
            try
            {
                SimpleLogger.Instance.Info("[GENERATOR] Writing to vfs.yml file.");

                string configDir = Path.Combine(path, "config");
                FileTools.EnsureDirectoryExists(configDir);

                YmlFile yml = YmlFile.Load(Path.Combine(path, "config", "vfs.yml"));

                string hdd0Path;
                if (_squashfsDev_hdd0Path != null)
                {
                    hdd0Path = _squashfsDev_hdd0Path;
                    SimpleLogger.Instance.Info("[Generator] Setting '" + hdd0Path + "' as dev_hdd0 path for PSN squashfs game.");
                }
                else
                {
                    hdd0Path = Path.Combine(savesPath, "dev_hdd0");
                    if (!Directory.Exists(hdd0Path))
                        try { Directory.CreateDirectory(hdd0Path); }
                        catch { }
                    SimpleLogger.Instance.Info("[Generator] Setting '" + hdd0Path + "' as content path for the emulator");
                }

                yml["/dev_hdd0/"] = hdd0Path.Replace("\\", "/");

                // Save to yml file
                yml.Save();
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[GENERATOR] Error writing to vfs.yml file: " + ex.Message);
            }
        }

        /// <summary>
        /// Setup config.yml file
        /// </summary>
        /// <param name="path"></param>
        private void SetupConfiguration(string path, bool fullscreen)
        {
            try
            {
                SimpleLogger.Instance.Info("[GENERATOR] Writing to config.yml file.");

                string configDir = Path.Combine(path, "config");
                FileTools.EnsureDirectoryExists(configDir);

                YmlFile yml = YmlFile.Load(Path.Combine(path, "config", "config.yml"));
                // Initialize IO settings
                YmlContainer io = yml.GetOrCreateContainer("Input/Output");
                BindFeature(io, "Keyboard", "rpcs3_keyboard", "\"Null\"");
                BindFeature(io, "Mouse", "rpcs3_mouse", "\"Null\"");
                BindFeature(io, "Move", "rpcs3_move", "\"Null\"");
                BindFeature(io, "Camera", "rpcs3_camera", "\"Null\"");

                if (SystemConfig.isOptSet("rpcs3_cameraType") && !string.IsNullOrEmpty(SystemConfig["rpcs3_cameraType"]))
                {
                    io["Camera type"] = SystemConfig["rpcs3_cameraType"];
                    if (!SystemConfig.isOptSet("rpcs3_camera"))
                        io["Camera"] = "Fake";

                    string camera = io["Camera ID"];

                    if (string.IsNullOrEmpty(camera) || camera == "\"\"")
                        io["Camera ID"] = "Default";
                }

                BindFeature(io, "Buzz emulated controller", "rpcs3_buzz", "Null");
                BindFeature(io, "Turntable emulated controller", "rpcs3_turntable", "Null");
                BindFeature(io, "GHLtar emulated controller", "rpcs3_ghltar", "Null");

                // Handle Core part of yml file
                YmlContainer core = yml.GetOrCreateContainer("Core");
                BindFeature(core, "PPU Decoder", "ppudecoder", "Recompiler (LLVM)");
                BindBoolFeatureOn(core, "LLVM Precompilation", "lvmprecomp", "true", "false");
                BindFeature(core, "SPU Decoder", "spudecoder", "Recompiler (LLVM)");
                BindFeatureSlider(core, "Preferred SPU Threads", "sputhreads", "0");
                BindBoolFeature(core, "SPU loop detection", "spuloopdetect", "true", "false");
                BindFeature(core, "SPU Block Size", "spublocksize", "Safe");
                BindBoolFeature(core, "Accurate RSX reservation access", "accuratersx", "true", "false");
                BindFeature(core, "RSX FIFO Fetch Accuracy", "rpcs3_rsxfifoaccuracy", "Atomic");
                BindBoolFeature(core, "PPU Accurate Vector NaN Values", "vectornan", "true", "false");
                BindFeature(core, "SPU XFloat Accuracy", "rpcs3_xfloat", "Approximate");
                BindFeature(core, "Sleep Timers Accuracy", "rpcs3_sleeptimersaccuracy", "Usleep Only");
                BindFeature(core, "Thread Scheduler Mode", "rpcs3_threadscheduler", "Operating System");

                // Handle Video part of yml file
                YmlContainer video = yml.GetOrCreateContainer("Video");
                BindFeature(video, "Renderer", "gfxbackend", "Vulkan");
                video["Resolution"] = "1280x720";
                BindFeature(video, "Resolution Scale", "rpcs3_internal_resolution", "100");
                BindFeature(video, "Aspect ratio", "rpcs3_ratio", "16:9");
                BindFeature(video, "Frame limit", "framelimit", "Auto");
                BindBoolFeatureOn(video, "MSAA", "msaa", "Auto", "Disabled");
                BindFeature(video, "Shader Mode", "shadermode", "Async Recompiler with Shader Interpreter");
                BindBoolFeature(video, "Write Color Buffers", "writecolorbuffers", "true", "false");
                BindBoolFeature(video, "Write Depth Buffer", "writedepthbuffers", "true", "false");
                BindBoolFeature(video, "Read Color Buffers", "readcolorbuffers", "true", "false");
                BindBoolFeature(video, "Read Depth Buffer", "readdepthbuffers", "true", "false");
                BindFeature(video, "VSync Mode", "rpcs3_vsync", "Adaptive");
                BindBoolFeature(video, "Stretch To Display Area", "stretchtodisplay", "true", "false");
                BindBoolFeature(video, "Strict Rendering Mode", "strict_rendering", "true", "false");
                BindBoolFeature(video, "Disable Vertex Cache", "disablevertex", "true", "false");
                BindBoolFeature(video, "Multithreaded RSX", "multithreadedrsx", "true", "false");
                BindFeature(video, "Output Scaling Mode", "rpcs3_scaling_filter", "Bilinear");
                BindFeature(video, "3D Display Mode", "enable3d", "Disabled");
                if (SystemConfig.isOptSet("enable3d") && (SystemConfig["enable3d"] != "Disabled"))
                    video["3D Display Enabled"] = "true";
                else
                    video["3D Display Enabled"] = "false";

                BindFeature(video, "Anisotropic Filter Override", "anisotropicfilter", "0");
                BindFeature(video, "Shader Precision", "shader_quality", "Auto");
                BindFeatureSlider(video, "Driver Wake-Up Delay", "driver_wake", "0");
                BindBoolFeature(video, "Force CPU Blit", "cpu_blit", "true", "false");
                BindBoolFeature(video, "Disable ZCull Occlusion Queries", "disable_zcull_queries", "true", "false");
                BindFeatureSlider(video, "Minimum Scalable Dimension", "rpcs3_resolution_scale", "16");

                if (SystemConfig.isOptSet("rpcs3_vblank_frequency") && !string.IsNullOrEmpty(SystemConfig["rpcs3_vblank_frequency"]))
                {
                    if (SystemConfig["rpcs3_vblank_frequency"] != "keep")
                        video["Vblank Rate"] = SystemConfig["rpcs3_vblank_frequency"];
                }
                else
                    video["Vblank Rate"] = "60";

                BindFeatureSlider(video, "FidelityFX CAS Sharpening Intensity", "rpcs3_fsr_sharpening", "50");
                BindBoolFeature(video, "Handle RSX Memory Tiling", "rpcs3_tiled_memory", "true", "false");
                BindBoolFeature(video, "Emulate Special Depth Comparison", "rpcs3_depth_compare", "true", "false");
                BindFeature(video, "Framebuffer Aliasing Heuristic Bias", "rpcs3_fb_aliasing", "Auto");
                BindBoolFeature(video, "Vblank NTSC Fixup", "rpcs3_vblank_ntsc", "true", "false");

                // ZCULL Accuracy
                if (SystemConfig.isOptSet("zcull_accuracy") && (SystemConfig["zcull_accuracy"] == "Approximate"))
                {
                    video["Relaxed ZCULL Sync"] = "false";
                    video["Accurate ZCULL stats"] = "false";
                }
                else if (SystemConfig.isOptSet("zcull_accuracy") && (SystemConfig["zcull_accuracy"] == "Relaxed"))
                {
                    video["Relaxed ZCULL Sync"] = "true";
                    video["Accurate ZCULL stats"] = "false";
                }
                else if (Features.IsSupported("zcull_accuracy"))
                {
                    video["Relaxed ZCULL Sync"] = "false";
                    video["Accurate ZCULL stats"] = "true";
                }

                // Handle Vulkan part of yml file
                YmlContainer vulkan = video.GetOrCreateContainer("Vulkan");
                BindBoolFeature(vulkan, "Asynchronous Texture Streaming", "asynctexturestream", "true", "false");

                if (SystemConfig.getOptBoolean("exclusivefs"))
                    vulkan["Exclusive Fullscreen Mode"] = "Enable";

                BindFeature(vulkan, "Exclusive Fullscreen Mode", "rpcs3_fullscreen_mode", "Automatic");
                BindFeature(vulkan, "Asynchronous Queue Scheduler", "rpcs3_vk_scheduler", "Safe");
                BindBoolFeatureOn(vulkan, "Use Re-BAR for GPU uploads", "rpcs3_rebar", "true", "false");

                // Handle Performance Overlay part of yml file
                YmlContainer performance = video.GetOrCreateContainer("Performance Overlay");
                if (SystemConfig.isOptSet("performance_overlay") && (SystemConfig["performance_overlay"] == "detailed"))
                {
                    performance["Enabled"] = "true";
                    performance["Enable Framerate Graph"] = "true";
                    performance["Enable Frametime Graph"] = "true";
                }
                else if (SystemConfig.isOptSet("performance_overlay") && (SystemConfig["performance_overlay"] == "simple"))
                {
                    performance["Enabled"] = "true";
                    performance["Enable Framerate Graph"] = "false";
                    performance["Enable Frametime Graph"] = "false";
                }
                else if (Features.IsSupported("performance_overlay"))
                {
                    performance["Enabled"] = "false";
                    performance["Enable Framerate Graph"] = "false";
                    performance["Enable Frametime Graph"] = "false";
                }

                // Handle Audio part of yml file
                YmlContainer audio = yml.GetOrCreateContainer("Audio");
                BindFeature(audio, "Renderer", "audiobackend", "Cubeb");
                BindFeature(audio, "Audio Format", "audiochannels", "Stereo");
                BindBoolFeatureOn(audio, "Enable Buffering", "audio_buffering", "true", "false");
                if (SystemConfig.isOptSet("time_stretching") && (SystemConfig["time_stretching"] == "low"))
                {
                    audio["Enable Time Stretching"] = "true";
                    audio["Time Stretching Threshold"] = "25";
                }
                else if (SystemConfig.isOptSet("time_stretching") && (SystemConfig["time_stretching"] == "medium"))
                {
                    audio["Enable Time Stretching"] = "true";
                    audio["Time Stretching Threshold"] = "50";
                }
                else if (SystemConfig.isOptSet("time_stretching") && (SystemConfig["time_stretching"] == "high"))
                {
                    audio["Enable Time Stretching"] = "true";
                    audio["Time Stretching Threshold"] = "75";
                }
                else if (Features.IsSupported("time_stretching"))
                {
                    audio["Enable Time Stretching"] = "false";
                    audio["Time Stretching Threshold"] = "75";
                }

                BindFeature(audio, "Audio Channel Layout", "rpcs3_audio_layout", "Automatic");

                // Handle System part of yml file
                YmlContainer system_region = yml.GetOrCreateContainer("System");
                BindFeature(system_region, "License Area", "ps3_region", "SCEE");
                BindFeature(system_region, "Language", "ps3_language", GetDefaultPS3Language());
                BindFeature(system_region, "Enter button assignment", "rpcs3_enterbutton", GetDefaultEnterButton());

                // Handle Miscellaneous part of yml file
                YmlContainer misc = yml.GetOrCreateContainer("Miscellaneous");
                misc["Start games in fullscreen mode"] = fullscreen ? "true" : "false";
                BindBoolFeatureOn(misc, "Show trophy popups", "show_trophy", "true", "false");
                misc["Automatically start games after boot"] = "true";
                misc["Exit RPCS3 when process finishes"] = "true";
                misc["Prevent display sleep while running games"] = "true";
                misc["Pause emulation on RPCS3 focus loss"] = SystemConfig.getOptBoolean("nopauseonlostfocus") ? "false" : "true";                
                BindBoolFeature(misc, "Show shader compilation hint", "rpcs3_hidehints", "false", "true");
                BindBoolFeature(misc, "Show PPU compilation hint", "rpcs3_hidehints", "false", "true");

                // Libraries
                var libs = core.GetOrCreateContainer("Libraries Control");

                // Remove "[]" if empty
                libs.Elements.RemoveAll(e => (e as YmlElement)?.Value?.Trim() == "[]");

                if (SystemConfig.getOptBoolean("rpcs3_libvdec"))
                {
                    if (!libs.Elements.OfType<YmlElement>().Any(e => e.Value == "- libvdec.sprx:lle"))
                        libs.Elements.Add(new YmlElement() { Value = "- libvdec.sprx:lle" });
                }
                else
                    libs.Elements.RemoveAll(e => (e as YmlElement)?.Value?.Contains("libvdec.sprx") == true);

                SetupGuns(path, yml, vulkan);

                // Save to yml file
                yml.Save();
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[GENERATOR] Error writing to config.yml file: " + ex.Message);
            }
        }

        private string GetDefaultPS3Language()
        {
            Dictionary<string, string> availableLanguages = new Dictionary<string, string>()
            {
                { "en", "English (US)" },
                { "fr", "French" },
                { "de", "German" },
                { "zh", "Chinese (Simplified)" },
                { "nl", "Dutch" },
                { "es", "Spanish" },
                { "fi", "Finnish" },
                { "it", "Italian" },
                { "jp", "Japanese" },
                { "ja", "Japanese" },
                { "ko", "Korean" },
                { "pl", "Polish" },
                { "pt", "Portuguese (Portugal)" },
                { "ru", "Russian" },
                { "sv", "Swedish" },
                { "tr", "Turkish" },
                { "nn", "Norwegian" },
                { "nb", "Norwegian" }
            };

            // Special case for some variances
            if (SystemConfig["Language"] == "zh_TW")
                return "Chinese (Traditional)";
            else if (SystemConfig["Language"] == "pt_BR")
                return "Portuguese (Brazil)";
            else if (SystemConfig["Language"] == "en_GB")
                return "English (UK)";

            string lang = GetCurrentLanguage();
            if (!string.IsNullOrEmpty(lang))
            {
                if (availableLanguages.TryGetValue(lang, out string ret))
                    return ret;
            }
            return "English (US)";
        }

        public override void Cleanup()
        {
            base.Cleanup();

            if (_noGameOverride)
            {
                string gameConfigPath = Path.Combine(_path, "config", "custom_configs");
                string targetConfigPath = Path.Combine(_path, "config", "custom_configs_backup");

                // Configs created during the session are kept, unless the backup has one for the same game
                if (Directory.Exists(gameConfigPath) && Directory.Exists(targetConfigPath))
                    MergeIntoBackup(gameConfigPath, targetConfigPath);

                if (!Directory.Exists(gameConfigPath) && Directory.Exists(targetConfigPath))
                {
                    try { Directory.Move(targetConfigPath, gameConfigPath); }
                    catch { }
                }
            }
        }

        // Moves the custom_configs files into the backup (backup files win), then removes custom_configs
        private static void MergeIntoBackup(string gameConfigPath, string targetConfigPath)
        {
            foreach (var file in Directory.GetFiles(gameConfigPath))
            {
                string target = Path.Combine(targetConfigPath, Path.GetFileName(file));
                if (!File.Exists(target))
                    try { File.Move(file, target); } catch { }
            }

            try { Directory.Delete(gameConfigPath, true); }
            catch (Exception ex) { SimpleLogger.Instance.Error("[GENERATOR] Error deleting custom_configs: " + ex.Message); }
        }

        private string GetDefaultEnterButton()
        {
            if (SystemConfig.isOptSet("ps3_region") && !string.IsNullOrEmpty(SystemConfig["ps3_region"]))
            {
                string region = SystemConfig["ps3_region"];
                if (region == "SCEJ" || region == "SCEK" || region == "SCH" || region == "SCEH")
                    return "Enter with circle";
            }
            return "Enter with cross";
        }
    }
}
