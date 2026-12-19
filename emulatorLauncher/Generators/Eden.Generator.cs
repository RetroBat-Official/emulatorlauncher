using EmulatorLauncher.Common;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.FileFormats;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace EmulatorLauncher
{
    partial class EdenGenerator : Generator
    {
        public EdenGenerator()
        {
            DependsOnDesktopResolution = true;
        }
        protected override bool UseGenericScreenPlacement { get { return true; } }

        private string _gamedirsIniPath;
        private string _gamedirsSize;

        // Per-game configs (user\config\custom\*.ini) disabled for the session, restored at exit
        private readonly List<string> _customConfigFiles = new List<string>();

        public override System.Diagnostics.ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            SimpleLogger.Instance.Info("[Generator] Getting " + emulator + " path and executable name.");

            string path = AppConfig.GetFullPath(emulator);

            string exe = Path.Combine(path, "eden.exe");
            if (!File.Exists(exe))
                return null;

            // Ensure user folder exists
            string userFolder = Path.Combine(path, "user");
            if (!Directory.Exists(userFolder)) try { Directory.CreateDirectory(userFolder); }
                catch { }

            bool fullscreen = ShouldRunFullscreen();

            SetupSdl3(exe);
            SetupConfigurationEden(path, rom, fullscreen);
            SetupCustomConfigs(path, rom);

            var commandArray = new List<string>();

            if (fullscreen)
                commandArray.Add("-f");

            commandArray.Add("-g");
            commandArray.Add("\"" + rom + "\"");

            string args = string.Join(" ", commandArray);

            return new ProcessStartInfo()
            {
                FileName = exe,
                WorkingDirectory = path,
                Arguments = args,
            };
        }

        private void SetupConfigurationEden(string path, string rom, bool fullscreen)
        {
            string conf = Path.Combine(path, "user", "config", "qt-config.ini");

            using (var ini = new IniFile(conf, IniOptions.KeepEmptyValues))
            {
                ini.WriteValue("UI", "check_for_updates\\default", "false");
                ini.WriteValue("UI", "check_for_updates", "false");

                // Set up paths
                bool mutualize = SystemConfig.getOptBoolean("yuzu_mutualize");
                if (mutualize)
                {
                    var sharedSavesPath = Path.Combine(AppConfig.GetFullPath("saves"), "switch");
                    FileTools.TryCreateDirectory(sharedSavesPath);

                    ini.WriteValue("Data%20Storage", "save_directory\\default", "false");
                    ini.WriteValue("Data%20Storage", "save_directory", sharedSavesPath.Replace("\\", "/") + "/");
                }
                else
                {
                    ini.WriteValue("Data%20Storage", "save_directory\\default", "true");
                    ini.WriteValue("Data%20Storage", "save_directory", "");
                }                

                ini.WriteValue("System", "language_index\\default", "false");
                if (SystemConfig.isOptSet("eden_language") && !string.IsNullOrEmpty(SystemConfig["eden_language"]))
                    ini.WriteValue("System", "language_index", SystemConfig["eden_language"]);
                else
                    ini.WriteValue("System", "language_index", GetDefaultswitchLanguage());

                if (SystemConfig.isOptSet("eden_region_value") && !string.IsNullOrEmpty(SystemConfig["eden_region_value"]) && SystemConfig["eden_region_value"] != "1")
                {
                    ini.WriteValue("System", "region_index\\default", "false");
                    ini.WriteValue("System", "region_index", SystemConfig["eden_region_value"]);
                }
                else if (Features.IsSupported("eden_region_value"))
                {
                    ini.WriteValue("System", "region_index\\default", "true");
                    ini.WriteValue("System", "region_index", "1");
                }

                if (SystemConfig.isOptSet("discord") && SystemConfig.getOptBoolean("discord"))
                {
                    ini.WriteValue("UI", "enable_discord_presence\\default", "false");
                    ini.WriteValue("UI", "enable_discord_presence", "true");
                }
                else
                {
                    ini.WriteValue("UI", "enable_discord_presence\\default", "true");
                    ini.WriteValue("UI", "enable_discord_presence", "false");
                }

                ini.WriteValue("UI", "fullscreen\\default", fullscreen ? "false" : "true");
                ini.WriteValue("UI", "fullscreen", fullscreen ? "true" : "false");
                ini.WriteValue("Renderer", "fullscreen_mode\\default", SystemConfig.getOptBoolean("exclusivefs") ? "false" : "true");
                ini.WriteValue("Renderer", "fullscreen_mode", SystemConfig.getOptBoolean("exclusivefs") ? "1" : "0");

                ini.WriteValue("UI", "hideInactiveMouse\\default", "true");
                ini.WriteValue("UI", "hideInactiveMouse", "true");

                ini.WriteValue("UI", "pauseWhenInBackground\\default", SystemConfig.getOptBoolean("nopauseonlostfocus") ? "true" : "false");
                ini.WriteValue("UI", "pauseWhenInBackground", SystemConfig.getOptBoolean("nopauseonlostfocus") ? "false" : "true");

                // Controller applet: v0.2.1 reads disableControllerApplet, newer builds controller_applet_mode (2 = disabled)
                if (SystemConfig.isOptSet("eden_controller_applet") && !SystemConfig.getOptBoolean("eden_controller_applet"))
                {
                    ini.WriteValue("UI", "disableControllerApplet\\default", "true");
                    ini.WriteValue("UI", "disableControllerApplet", "false");

                    // Keep "Real Hardware" (1), otherwise back to Eden default (0)
                    if (ini.GetValue("LibraryApplet", "controller_applet_mode") != "1")
                    {
                        ini.WriteValue("LibraryApplet", "controller_applet_mode\\default", "true");
                        ini.WriteValue("LibraryApplet", "controller_applet_mode", "0");
                    }
                }
                else if (Features.IsSupported("eden_controller_applet"))
                {
                    ini.WriteValue("UI", "disableControllerApplet\\default", "false");
                    ini.WriteValue("UI", "disableControllerApplet", "true");
                    ini.WriteValue("LibraryApplet", "controller_applet_mode\\default", "false");
                    ini.WriteValue("LibraryApplet", "controller_applet_mode", "2");
                }

                if (SystemConfig.isOptSet("eden_undock") && SystemConfig.getOptBoolean("eden_undock"))
                {
                    ini.WriteValue("System", "use_docked_mode\\default", "false");
                    ini.WriteValue("System", "use_docked_mode", "0");
                }
                else if (Features.IsSupported("eden_undock"))
                {
                    ini.WriteValue("System", "use_docked_mode\\default", "true");
                    ini.WriteValue("System", "use_docked_mode", "1");
                }

                ini.WriteValue("System", "hide_nca_verification_popup\\default", "false");
                ini.WriteValue("System", "hide_nca_verification_popup", "true");

                ini.WriteValue("UI", "confirmStop\\default", "false");
                ini.WriteValue("UI", "confirmStop", "2");

                string romPath = Path.GetDirectoryName(rom);
                ini.WriteValue("UI", "Paths\\gamedirs\\4\\path", romPath.Replace("\\", "/"));

                // Set gamedirs count to 4
                var gameDirsSize = ini.GetValue("UI", "Paths\\gamedirs\\size");
                if (gameDirsSize.ToInteger() != 4)
                {
                    _gamedirsIniPath = conf;
                    _gamedirsSize = gameDirsSize;
                    ini.WriteValue("UI", "Paths\\gamedirs\\size", "4");
                }

                // Set path for updates and dlc
                string extraContentPath = Path.Combine(AppConfig.GetFullPath("roms"), "switchupdates").TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!Directory.Exists(extraContentPath)) try { Directory.CreateDirectory(extraContentPath); }
                    catch { }
                var extraContentDirSize = ini.GetValue("UI", "Paths\\external_content_dirs\\size");
                if (!string.IsNullOrEmpty(extraContentDirSize) && extraContentDirSize.ToInteger() > 0)
                {
                    bool pathDefined = false;
                    try
                    {
                        for (int i = 0; i < extraContentDirSize.ToInteger(); i++)
                        {
                            int p = i + 1;
                            string extraPath = ini.GetValue("UI", "Paths\\external_content_dirs\\" + p + "\\path");

                            if (string.IsNullOrEmpty(extraPath))
                                continue;

                            string normalizedPath = Path.GetFullPath(extraPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                            if (normalizedPath == extraContentPath)
                                pathDefined = true;
                        }

                        if (!pathDefined)
                        {
                            int newIndex = extraContentDirSize.ToInteger() + 1;
                            ini.WriteValue("UI", "Paths\\external_content_dirs\\" + newIndex + "\\path", extraContentPath.Replace("\\", "/"));
                            ini.WriteValue("UI", "Paths\\external_content_dirs\\size", newIndex.ToString());
                        }
                    }
                    catch { }
                }
                else
                {
                    ini.WriteValue("UI", "Paths\\external_content_dirs\\" + 1 + "\\path", extraContentPath.Replace("\\", "/"));
                    ini.WriteValue("UI", "Paths\\external_content_dirs\\size", "1");
                }

                string screenshotpath = AppConfig.GetFullPath("screenshots").Replace("\\", "/") + "/eden";
                if (!Directory.Exists(screenshotpath)) try { Directory.CreateDirectory(screenshotpath); }
                    catch { }
                if (!string.IsNullOrEmpty(AppConfig["screenshots"]) && Directory.Exists(AppConfig.GetFullPath("screenshots")))
                {
                    ini.WriteValue("UI", "Screenshots\\enable_screenshot_save_as\\default", "false");
                    ini.WriteValue("UI", "Screenshots\\enable_screenshot_save_as", "false");
                    ini.WriteValue("UI", "Screenshots\\screenshot_path", screenshotpath);
                }

                BindQtIniFeature(ini, "Audio", "output_engine", "eden_audio_backend", "0");
                BindQtIniFeature(ini, "System", "sound_index", "eden_sound_index", "1");            
                BindQtIniFeature(ini, "Renderer", "backend", "eden_backend", "1");
                BindQtIniFeature(ini, "Renderer", "resolution_setup", "eden_resolution_setup", "3");
                BindQtIniFeature(ini, "Renderer", "aspect_ratio", "eden_ratio", "0");
                
                // Values removed after v0.2.1 (anisotropy 32x/64x/none, extreme GPU accuracy) fall back to the closest one
                if (SystemConfig["eden_anisotropy"] == "6" || SystemConfig["eden_anisotropy"] == "7")
                    SystemConfig["eden_anisotropy"] = "5";
                else if (SystemConfig["eden_anisotropy"] == "8")
                    SystemConfig["eden_anisotropy"] = "1";

                if (SystemConfig["eden_gpu_accuracy"] == "2")
                    SystemConfig["eden_gpu_accuracy"] = "1";

                BindQtIniFeature(ini, "Renderer", "max_anisotropy", "eden_anisotropy", "0");
                BindQtIniFeature(ini, "Renderer", "use_vsync", "eden_use_vsync", "2");
                BindQtIniFeature(ini, "Renderer", "anti_aliasing", "eden_anti_aliasing", "0");
                BindQtIniFeature(ini, "Renderer", "scaling_filter", "eden_scaling_filter", "1");
                BindQtIniFeature(ini, "Renderer", "gpu_accuracy", "eden_gpu_accuracy", "1");
                
                if (SystemConfig.isOptSet("eden_use_asynchronous_shaders") && !SystemConfig.getOptBoolean("eden_use_asynchronous_shaders"))
                {
                    ini.WriteValue("Renderer", "use_asynchronous_shaders\\default", "true");
                    ini.WriteValue("Renderer", "use_asynchronous_shaders", "false");
                }
                else
                {
                    ini.WriteValue("Renderer", "use_asynchronous_shaders\\default", "false");
                    ini.WriteValue("Renderer", "use_asynchronous_shaders", "true");
                }

                BindQtIniFeature(ini, "Renderer", "astc_recompression", "eden_astc_recompression", "0");
                BindQtBoolIniFeature(ini, "Core", "use_multi_core", "eden_multicore", "true", "false", "true");
                BindQtIniFeature(ini, "Core", "memory_layout_mode", "eden_memory", "0");
                BindQtIniFeature(ini, "Cpu", "cpu_accuracy", "eden_cpu_accuracy", "0");

                if (SystemConfig.isOptSet("eden_speedlimit") && !string.IsNullOrEmpty(SystemConfig["eden_speedlimit"]) && SystemConfig["eden_speedlimit"] != "none")
                {
                    bool defaultspeed = SystemConfig["eden_speedlimit"] == "100";
                    ini.WriteValue("Core", "use_speed_limit\\default", "true");
                    ini.WriteValue("Core", "use_speed_limit", "true");
                    ini.WriteValue("Core", "speed_limit\\default", defaultspeed ? "true" : "false");
                    ini.WriteValue("Core", "speed_limit", SystemConfig["eden_speedlimit"]);
                }
                else if (SystemConfig["eden_speedlimit"] == "none")
                {
                    ini.WriteValue("Core", "use_speed_limit\\default", "false");
                    ini.WriteValue("Core", "use_speed_limit", "false");
                    ini.WriteValue("Core", "speed_limit\\default", "true");
                    ini.WriteValue("Core", "speed_limit", "100");
                }
                else
                {
                    ini.WriteValue("Core", "use_speed_limit\\default", "true");
                    ini.WriteValue("Core", "use_speed_limit", "true");
                    ini.WriteValue("Core", "speed_limit\\default", "true");
                    ini.WriteValue("Core", "speed_limit", "100");
                }

                CreateControllerConfiguration(ini);
            }
        }

        private string GetDefaultswitchLanguage()
        {
            Dictionary<string, string> availableLanguages = new Dictionary<string, string>()
            {
                { "jp", "0" },
                { "ja", "0" },
                { "en", "1" },
                { "fr", "2" },
                { "de", "3" },
                { "it", "4" },
                { "es", "5" },
                { "zh", "6" },
                { "ko", "7" },
                { "nl", "8" },
                { "pt", "9" },
                { "ru", "10" },
                { "tw", "11" }
            };

            // Special cases
            if (SystemConfig["Language"] == "zh_TW")
                return "11";
            if (SystemConfig["Language"] == "pt_BR")
                return "17";
            if (SystemConfig["Language"] == "en_GB")
                return "12";
            if (SystemConfig["Language"] == "es_MX")
                return "14";

            string lang = GetCurrentLanguage();
            if (!string.IsNullOrEmpty(lang))
            {
                if (availableLanguages.TryGetValue(lang, out string ret))
                    return ret;
            }

            return "1";
        }

        public override int RunAndWait(ProcessStartInfo path)
        {
            Process.Start(path);

            Process eden = null;
            var timeout = DateTime.UtcNow.AddSeconds(10);

            while (DateTime.UtcNow < timeout)
            {
                eden = Process.GetProcessesByName("eden")
                              .FirstOrDefault(p => !p.HasExited);
                if (eden != null)
                    break;
                Thread.Sleep(500);
            }

            if (eden != null)
            {
                var hwndTimeout = DateTime.UtcNow.AddSeconds(10);
                IntPtr hwnd = IntPtr.Zero;
                while (DateTime.UtcNow < hwndTimeout)
                {
                    hwnd = User32.FindHwnds(eden.Id).FirstOrDefault();
                    if (hwnd != IntPtr.Zero)
                        break;
                    Thread.Sleep(200);
                }

                if (hwnd != IntPtr.Zero)
                    User32.ForceForegroundWindow(hwnd);

                ApplyScreenPlacement(eden);

                eden.WaitForExit();

                KillProcesses("eden-cli");

                int exitCode = 0;
                try { exitCode = eden.ExitCode; }
                catch { exitCode = 0; }
                
                if (exitCode == unchecked((int)0xc0000005))
                    return 0;
                return exitCode;
            }

            return 0;
        }

        /// <summary>
        /// Eden per-game config (user\config\custom\[title id].ini) overrides the RetroBat settings, controllers included (input profiles).
        /// Eden creates an empty one at each launch, so only files with real overrides are disabled for the session, unless 'eden_custom_config' is enabled.
        /// Only the launched game when its title ID is known, else all games.
        /// </summary>
        private void SetupCustomConfigs(string path, string rom)
        {
            string customPath = Path.Combine(path, "user", "config", "custom");
            if (!Directory.Exists(customPath))
                return;

            // Backups left by a crash are restored first
            foreach (string backup in Directory.GetFiles(customPath, "*.retrobat"))
                RestoreCustomConfig(backup.Substring(0, backup.Length - ".retrobat".Length));

            if (SystemConfig.getOptBoolean("eden_custom_config"))
                return;

            // Eden names the file with the title ID of the game
            var gameInfo = GameInfo.FromFile(rom, "switch");
            if (gameInfo != null)
                SimpleLogger.Instance.Info("[Generator] Game: " + gameInfo);

            var files = gameInfo != null
                ? new[] { Path.Combine(customPath, gameInfo.TitleId + ".ini") }.Where(File.Exists)
                : Directory.GetFiles(customPath, "*.ini").Where(f => f.EndsWith(".ini", StringComparison.OrdinalIgnoreCase));

            foreach (string file in files)
            {
                if (!HasCustomSettings(file))
                    continue;

                try
                {
                    File.Copy(file, file + ".retrobat", true);
                    File.Delete(file);
                    _customConfigFiles.Add(file);
                    SimpleLogger.Instance.Info("[Generator] Eden per-game config disabled for this session: " + file);
                }
                catch (Exception ex)
                {
                    SimpleLogger.Instance.Warning("[WARNING] Unable to disable Eden per-game config '" + file + "': " + ex.Message);
                }
            }
        }

        // A setting not using the global value, or an input profile for a player
        private static bool HasCustomSettings(string file)
        {
            try
            {
                return File.ReadLines(file).Any(l => l.Contains("use_global=false") || (l.Contains("_profile_name=") && !l.Trim().EndsWith("=")));
            }
            catch { return false; }
        }

        // The config recreated by Eden during the session is replaced by the user's one
        private static void RestoreCustomConfig(string file)
        {
            string backup = file + ".retrobat";

            try
            {
                if (File.Exists(backup))
                {
                    File.Copy(backup, file, true);
                    File.Delete(backup);
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[WARNING] Unable to restore Eden per-game config '" + file + "': " + ex.Message);
            }
        }

        public override void Cleanup()
        {
            base.Cleanup();

            // Per-game configs disabled for this launch
            foreach (string file in _customConfigFiles)
                RestoreCustomConfig(file);

            _customConfigFiles.Clear();

            // Restore value for Paths\\gamedirs\\size
            // As it's faster to launch a Eden game when there's no folder set            

            if (!_norawinput)
            {
                try { Environment.SetEnvironmentVariable("SDL_JOYSTICK_RAWINPUT", null, EnvironmentVariableTarget.User); } catch { }
            }

            KillProcesses("eden-cli");

            if (string.IsNullOrEmpty(_gamedirsIniPath) || string.IsNullOrEmpty(_gamedirsSize))
                return;

            using (var ini = new IniFile(_gamedirsIniPath))
                ini.WriteValue("UI", "Paths\\gamedirs\\size", _gamedirsSize);
        }

        private static void KillProcesses(string processName, int timeoutMs = 3000)
        {
            var processes = Process.GetProcessesByName(processName);
            if (processes.Length == 0)
                return;

            foreach (var p in processes)
            {
                try
                {
                    if (!p.HasExited)
                        p.Kill();
                }
                catch { }
            }

            // Wait for all of them to fully exit
            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            foreach (var p in processes)
            {
                try
                {
                    int remaining = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                    if (remaining > 0)
                        p.WaitForExit(remaining);
                }
                catch { }
                finally { p.Dispose(); }
            }
        }
    }
}
