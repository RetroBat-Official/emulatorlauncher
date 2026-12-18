using EmulatorLauncher.Common;
using EmulatorLauncher.Common.Compression;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.PadToKeyboard;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace EmulatorLauncher
{
    partial class EmusyneGenerator : Generator
    {
        private string _path;
        private string _exe;
        private bool _pad2Keyoverride = false;

        // Emusyne's catalog id of the Xbox (settings sections are named after it)
        private const string XboxCoreKey = "xbox.lle";

        public override ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            if (!GetEmulatorPathAndExe(emulator, out _path, out _exe, "emusyne-gui.exe"))
                return null;

            SetSdl3EmulatorVersion(_exe);

            bool fullscreen = ShouldRunFullscreen();

            LogHypervisorState();

            string hddPath = SetupHardDisk(system);
            SetupConfiguration(system, hddPath, fullscreen);

            // Console interface: leaving the game closes Emusyne
            var commandArray = new List<string>();
            commandArray.Add("--console");

            if (!fullscreen)
                commandArray.Add("--windowed");

            commandArray.Add("--load");
            commandArray.Add("\"xbox:" + rom + "\"");

            return new ProcessStartInfo()
            {
                FileName = _exe,
                WorkingDirectory = _path,
                Arguments = string.Join(" ", commandArray),
            };
        }

        #region Hypervisor
        // The Xbox runs in the Windows hypervisor (WHP): logged only, Emusyne shows its own error when it is missing
        [DllImport("WinHvPlatform.dll")]
        private static extern int WHvGetCapability(int capabilityCode, out int capabilityBuffer, uint capabilityBufferSizeInBytes, out uint writtenSizeInBytes);

        private const int WHvCapabilityCodeHypervisorPresent = 0;

        private static void LogHypervisorState()
        {
            try
            {
                if (WHvGetCapability(WHvCapabilityCodeHypervisorPresent, out int present, 4, out uint written) == 0 && present != 0)
                    SimpleLogger.Instance.Info("[Generator] Emusyne: Windows hypervisor available.");
                else
                    SimpleLogger.Instance.Warning("[Generator] Emusyne: Windows hypervisor not running, the Xbox will not start (enable VT-x/AMD-V and Windows Hypervisor Platform).");
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Generator] Emusyne: Windows hypervisor platform unavailable (" + ex.GetType().Name + ").");
            }
        }
        #endregion

        #region Hard disk
        /// <summary>
        /// Emusyne's own hard disk in saves\xbox\emusyne, copied from the xemu template (Emusyne reads xemu disks
        /// and the eeprom.bin beside them on their first start). Without a disk, Emusyne asks for one through a file dialog.
        /// </summary>
        private static string SetupHardDisk(string system)
        {
            string savePath = Path.Combine(Program.AppConfig.GetFullPath("saves"), system, "emusyne");
            string hddPath = Path.Combine(savePath, "xbox_hdd.qcow2");

            try
            {
                if (!Directory.Exists(savePath))
                    Directory.CreateDirectory(savePath);

                if (!File.Exists(Path.Combine(savePath, "eeprom.bin")))
                {
                    SimpleLogger.Instance.Info("[Generator] eeprom.bin not found, copying from template.");
                    File.WriteAllBytes(Path.Combine(savePath, "eeprom.bin"), Properties.Resources.eeprom);
                }

                if (!File.Exists(hddPath))
                {
                    SimpleLogger.Instance.Info("[Generator] xbox_hdd.qcow2 not found, copying from template.");
                    string zipFile = Path.Combine(savePath, "xbox_hdd.qcow2.zip");
                    File.WriteAllBytes(zipFile, Properties.Resources.xbox_hdd_qcow2);
                    Zip.Extract(zipFile, savePath);
                    File.Delete(zipFile);
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[Generator] Emusyne hard disk setup failed: " + ex.Message);
            }

            return hddPath;
        }
        #endregion

        #region Configuration
        /// <summary>
        /// emusyne-emu.ini beside the exe makes Emusyne portable (no first run window, nothing in AppData).
        /// Option values are the integers of Emusyne's choices.
        /// </summary>
        private void SetupConfiguration(string system, string hddPath, bool fullscreen)
        {
            string iniPath = Path.Combine(_path, "emusyne-emu.ini");

            using (var ini = new IniFile(iniPath, IniOptions.UseSpaces))
            {
                WriteBaseSettings(ini, system, hddPath);

                ini.WriteValue("console", "windowed", fullscreen ? "0" : "1");

                // Emulation
                ini.WriteValue("core_opts." + XboxCoreKey, "xbox_language", GetXboxLanguage().ToString());
                BindCoreOption(ini, "render_scale", "emusyne_render_scale", "0");
                BindCoreOption(ini, "xbox_timing", "emusyne_timing", "2");
                BindCoreOption(ini, "xbox_region", "emusyne_region", "4");
                BindCoreOption(ini, "chd_mode", "emusyne_disc", "5");

                // Video
                BindCoreOption(ini, "xbox_video_mode", "emusyne_videomode", "4");
                BindCoreOption(ini, "xbox_hd_modes", "emusyne_hdmodes", "1");
                BindCoreOption(ini, "xbox_av_pack", "emusyne_avpack", "0");
                BindCoreOption(ini, "xbox_pal60", "emusyne_pal60", "0");

                // Rendering
                BindCoreOption(ini, "scaling", "emusyne_scaling", "0");
                BindCoreOption(ini, "ssaa", "emusyne_ssaa", "1");
                BindCoreOption(ini, "rendering", "emusyne_rendering", "0");

                // Audio
                BindCoreOption(ini, "xbox_dsp_emulation", "emusyne_dsp", "1");
                BindCoreOption(ini, "surround_51", "emusyne_surround", "1");

                ConfigureHotkeys(ini);
                ConfigureControllers(ini);
            }
        }

        /// <summary>
        /// Keyboard shortcuts on the RetroBat keys (es_padtokey sends them for the Select hotkey combos).
        /// No controller shortcut: Guide is not used in RetroBat.
        /// </summary>
        private void ConfigureHotkeys(IniFile ini)
        {
            var keys = new Dictionary<string, string>()
            {
                { "console_menu", "F1" },
                { "fullscreen", "F" },
                { "fast_forward", "L" },
                { "pause", "P" },
                { "screenshot", "F8" },
            };

            // User keyboard hotkeys from emusyne_kb_hotkeys.yml / kb_hotkeys.yml, the controller hotkeys follow them (padToKey.xml)
            if (Hotkeys.GetHotKeysFromFile("emusyne", "", out Dictionary<string, HotkeyResult> custoHotkeys) && custoHotkeys.Count > 0)
            {
                foreach (var hotkey in custoHotkeys.Values)
                {
                    if (!string.IsNullOrEmpty(hotkey.EmulatorValue) && keys.ContainsKey(hotkey.EmulatorKey))
                        keys[hotkey.EmulatorKey] = hotkey.EmulatorValue;
                }

                _pad2Keyoverride = true;
            }

            foreach (var key in keys)
                ini.WriteValue("hotkeys", key.Key, "key:" + key.Value);

            // No save states on the Xbox: free F5 to F8
            foreach (string key in new string[] { "save_state", "load_state", "prev_slot", "next_slot" })
                ini.WriteValue("hotkeys", key, "none");
        }

        public override PadToKey SetupCustomPadToKeyMapping(PadToKey mapping)
        {
            if (_pad2Keyoverride && File.Exists(Path.Combine(Path.GetTempPath(), "padToKey.xml")))
            {
                mapping = PadToKey.Load(Path.Combine(Path.GetTempPath(), "padToKey.xml"));
                PadToKey.AddOrUpdateKeyMapping(mapping, "emusyne-gui", InputKey.hotkey | InputKey.start, "(%{CLOSE})");
            }

            return mapping;
        }

        /// <summary>
        /// Paths and first run settings, shared by the game launch and the RetroBat menu (RetrobatLauncherGenerator).
        /// </summary>
        private static void WriteBaseSettings(IniFile ini, string system, string hddPath)
        {
            string savePath = Path.GetDirectoryName(hddPath);
            string biosPath = Program.AppConfig.GetFullPath("bios");

            ini.WriteValue("settings", "saves_dir", savePath);
            ini.WriteValue("settings", "notify_updates", "0");
            ini.WriteValue("settings", "notify_updates_asked", "1");
            ini.WriteValue("systems", "xbox", "1");

            ini.WriteValue("console", "interface", "console");
            ini.WriteValue("console", "folder.xbox", Path.Combine(Program.AppConfig.GetFullPath("roms"), system));

            // BIOS: named files, the folder search would hash the whole bios folder
            ini.WriteValue("bios.xbox", "dir", savePath);
            foreach (string bios in new string[] { "Complex_4627.bin", "mcpx_1.0.bin" })
            {
                string biosFile = Path.Combine(biosPath, bios);
                if (File.Exists(biosFile))
                    ini.WriteValue("bios_files.xbox", bios.ToLowerInvariant(), biosFile);
                else
                {
                    ini.Remove("bios_files.xbox", bios.ToLowerInvariant());
                    SimpleLogger.Instance.Warning("[Generator] Emusyne: missing bios file " + biosFile);
                }
            }

            ini.WriteValue("xbox_hard_disk", "path", hddPath);
        }

        /// <summary>
        /// Launch from the RetroBat menu: portable ini, hard disk and paths, without the game options.
        /// </summary>
        internal static void SetupLauncher(string emulatorPath)
        {
            string hddPath = SetupHardDisk("xbox");

            try
            {
                using (var ini = new IniFile(Path.Combine(emulatorPath, "emusyne-emu.ini"), IniOptions.UseSpaces))
                    WriteBaseSettings(ini, "xbox", hddPath);
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[RetrobatLauncher] Emusyne setup failed: " + ex.Message);
            }
        }

        private void BindCoreOption(IniFile ini, string option, string featureName, string defaultValue)
        {
            ini.WriteValue("core_opts." + XboxCoreKey, option, SystemConfig.GetValueOrDefault(featureName, defaultValue));
        }

        private int GetXboxLanguage()
        {
            if (SystemConfig.isOptSet("xbox_language") && !string.IsNullOrEmpty(SystemConfig["xbox_language"]))
                return SystemConfig["xbox_language"].ToInteger();

            var availableLanguages = new Dictionary<string, int>()
            {
                { "en", 1 }, { "jp", 2 }, { "ja", 2 }, { "de", 3 }, { "fr", 4 },
                { "es", 5 }, { "it", 6 }, { "ko", 7 }, { "zh", 8 }, { "pt", 9 }
            };

            string lang = GetCurrentLanguage();
            if (!string.IsNullOrEmpty(lang) && availableLanguages.TryGetValue(lang, out int ret))
                return ret;

            return 1;
        }
        #endregion
    }
}