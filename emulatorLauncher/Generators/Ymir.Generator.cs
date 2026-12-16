using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using EmulatorLauncher.Common;
using EmulatorLauncher.Common.FileFormats;

namespace EmulatorLauncher
{
    partial class YmirGenerator : Generator
    {
        public YmirGenerator()
        {
            DependsOnDesktopResolution = true;
        }
        protected override bool UseGenericScreenPlacement { get { return true; } }
        private BezelFiles _bezelFileInfo;
        private ScreenResolution _resolution;

        public override System.Diagnostics.ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            SimpleLogger.Instance.Info("[Generator] Getting " + emulator + " path and executable name.");

            string path = AppConfig.GetFullPath("ymir");

            string exe = Path.Combine(path, "ymir-sdl3.exe");

            if (!File.Exists(exe))
                return null;

            SetSdl3EmulatorVersion(exe);

            bool fullscreen = ShouldRunFullscreen();
            bool startBios = SystemConfig.getOptBoolean("saturn_startbios");

            if (fullscreen)
                _bezelFileInfo = BezelFiles.GetBezelFiles(system, rom, resolution, emulator);

            _resolution = resolution;

            // Archives are not read by the emulator: extract them first
            string[] extensions = new string[] { ".m3u", ".chd", ".cue", ".ccd", ".mds", ".iso", ".toc" };
            string romExt = Path.GetExtension(rom).ToLowerInvariant();
            if (romExt == ".zip" || romExt == ".7z" || romExt == ".squashfs")
            {
                string uncompressedRomPath = this.TryUnZipGameIfNeeded(system, rom, false, false);
                if (Directory.Exists(uncompressedRomPath))
                {
                    string[] romFiles = Directory.GetFiles(uncompressedRomPath, "*.*", SearchOption.AllDirectories).OrderBy(file => Array.IndexOf(extensions, Path.GetExtension(file).ToLowerInvariant())).ToArray();
                    rom = romFiles.FirstOrDefault(file => extensions.Any(ext => Path.GetExtension(file).Equals(ext, StringComparison.OrdinalIgnoreCase)));
                    ValidateUncompressedGame();
                }
            }

            // Manage .m3u files
            if (Path.GetExtension(rom).ToLower() == ".m3u")
            {
                var fromm3u = MultiDiskImageFile.FromFile(rom);

                if (fromm3u.Files.Length == 0)
                    throw new ApplicationException("m3u file does not contain any game file.");

                else if (fromm3u.Files.Length == 1)
                    rom = fromm3u.Files[0];

                else
                {
                    if (SystemConfig.isOptSet("saturn_discnumber") && !string.IsNullOrEmpty(SystemConfig["saturn_discnumber"]))
                    {
                        int discNumber = SystemConfig["saturn_discnumber"].ToInteger();
                        if (discNumber >= 0 && discNumber < fromm3u.Files.Length)
                            rom = fromm3u.Files[discNumber];
                        else
                            rom = fromm3u.Files[0];
                    }
                    else
                        rom = fromm3u.Files[0];
                }

                if (!File.Exists(rom))
                    throw new ApplicationException("File '" + rom + "' does not exist");
            }

            SetupConfig(path, system, exe, rom, resolution, fullscreen);

            var commandArray = new List<string>();

            if (fullscreen)
                commandArray.Add("-f");

            if (!startBios)
            {
                commandArray.Add("-d");
                commandArray.Add("\"" + rom + "\"");
            }

            string args = string.Join(" ", commandArray);

            return new ProcessStartInfo()
            {
                FileName = exe,
                Arguments = args,
                WorkingDirectory = path,
            };
        }

        private void SetupConfig(string path, string system, string exe, string rom, ScreenResolution resolution, bool fullscreen = true)
        {
            string iniFile = Path.Combine(path, "Ymir.toml");

            try
            {
                using (var ini = new IniFile(iniFile))
                {
                    string backupRamPath = Path.Combine(AppConfig.GetFullPath("saves"), "saturn", "ymir", "state", "bup-int.bin");
                    ini.WriteValue("System", "InternalBackupRAMImagePath", "'" + backupRamPath + "'");
                    
                    BindBoolIniFeature(ini, "System", "EmulateSH2Cache", "ymir_sh2cache", "true", "false");
                    BindIniFeatureSlider(ini, "System", "SH2ClockFactor", "ymir_sh2clock", "100");
                    BindBoolIniFeatureOn(ini, "System", "AutoDetectRegion", "ymir_autoregion", "true", "false");
                    if (SystemConfig.isOptSet("ymir_region") && !string.IsNullOrEmpty(SystemConfig["ymir_region"]))
                    {
                        // Preferred order: selected region first, then the others in default order
                        var regions = new List<string> { "NorthAmerica", "Japan", "EuropePAL", "AsiaNTSC" };
                        regions.Remove(SystemConfig["ymir_region"]);
                        regions.Insert(0, SystemConfig["ymir_region"]);
                        ini.WriteValue("System", "PreferredRegionOrder", "[ '" + string.Join("', '", regions) + "' ]");
                    }

                    // Forced BIOS is used as is, otherwise Ymir picks a known BIOS from the bios folder matching the game region
                    string saturnBiosPath = null;
                    if (SystemConfig.isOptSet("ymir_force_bios") && !string.IsNullOrEmpty(SystemConfig["ymir_force_bios"]))
                        saturnBiosPath = Path.Combine(AppConfig.GetFullPath("bios"), SystemConfig["ymir_force_bios"]);

                    bool overrideIpl = saturnBiosPath != null && File.Exists(saturnBiosPath);
                    ini.WriteValue("System.IPL", "Override", overrideIpl ? "true" : "false");
                    if (overrideIpl)
                        ini.WriteValue("System.IPL", "Path", "'" + saturnBiosPath + "'");

                    BindTomlString(ini, "System.IPL", "Variant", "ymir_ipl_variant", "Saturn");

                    BindBoolIniFeatureOn(ini, "System", "InternalBackupRAMPerGame", "saturn_pergame_backup", "true", "false");

                    // Paths override
                    string ymirSavesPath = Path.Combine(AppConfig.GetFullPath("saves"), "saturn", "ymir");
                    if (!Directory.Exists(ymirSavesPath))
                        try { Directory.CreateDirectory(ymirSavesPath); } catch { }
                    string statePath = Path.Combine(ymirSavesPath, "state");
                    if (!Directory.Exists(statePath))
                        try { Directory.CreateDirectory(statePath); } catch { }
                    string savestatesPath = Path.Combine(ymirSavesPath, "savestates");
                    if (!Directory.Exists(savestatesPath))
                        try { Directory.CreateDirectory(savestatesPath); } catch { }
                    string backupPath = Path.Combine(ymirSavesPath, "backup");
                    if (!Directory.Exists(backupPath))
                        try { Directory.CreateDirectory(backupPath); } catch { }
                    string iplPath = AppConfig.GetFullPath("bios");

                    string screenshotPath = Path.Combine(AppConfig.GetFullPath("screenshots"), "ymir");
                    if (!Directory.Exists(screenshotPath))
                        try { Directory.CreateDirectory(screenshotPath); } catch { }

                    ini.WriteValue("General.PathOverrides", "BackupMemory", "'" + backupPath + "'");
                    ini.WriteValue("General.PathOverrides", "IPLROMImages", "'" + iplPath + "'");

                    // KOF95/Ultraman ROM carts are auto-inserted from the bios folder, CD block ROM (LLE) from bios\cdb like the libretro core
                    string cdbPath = Path.Combine(iplPath, "cdb");
                    FileTools.TryCreateDirectory(cdbPath);
                    ini.WriteValue("General.PathOverrides", "ROMCartImages", "'" + iplPath + "'");
                    ini.WriteValue("General.PathOverrides", "CDBlockROMImages", "'" + cdbPath + "'");

                    ini.WriteValue("General.PathOverrides", "PersistentState", "'" + statePath + "'");
                    ini.WriteValue("General.PathOverrides", "SaveStates", "'" + savestatesPath + "'");
                    ini.WriteValue("General.PathOverrides", "Screenshots", "'" + screenshotPath + "'");

                    ini.WriteValue("General", "CheckForUpdates", "false");
                    ini.WriteValue("General", "RememberLastLoadedDisc", "false");
                    BindBoolIniFeature(ini, "General", "PreloadDiscImagesToRAM", "ymir_preload_disc", "true", "false");
                    BindBoolIniFeature(ini, "General", "EnableRewindBuffer", "ymir_rewind", "true", "false");
                    BindIniFeatureSlider(ini, "General", "RewindCompressionLevel", "ymir_rewind_compression", "12");

                    // Create onboarded file
                    string updatesPath = Path.Combine(statePath, "updates");
                    if (!Directory.Exists(updatesPath))
                        try { Directory.CreateDirectory(updatesPath); } catch { }
                    string onboardedFile = Path.Combine(updatesPath, ".onboarded");
                    if (!File.Exists(onboardedFile))
                        File.WriteAllText(Path.Combine(updatesPath, ".onboarded"), "");

                    CreateControllerConfiguration(ini);

                    // Video
                    if (SystemConfig.isOptSet("ymir_ratio") && !string.IsNullOrEmpty(SystemConfig["ymir_ratio"]))
                    {
                        string ratio = SystemConfig["ymir_ratio"];

                        switch (ratio)
                        {
                            case "default":
                                ini.WriteValue("Video", "ForceAspectRatio", "false");
                                ini.WriteValue("Video", "ForcedAspect", "'4:3'");
                                break;
                            case "43":
                                ini.WriteValue("Video", "ForceAspectRatio", "true");
                                ini.WriteValue("Video", "ForcedAspect", "'4:3'");
                                break;
                            case "169":
                                ini.WriteValue("Video", "ForceAspectRatio", "true");
                                ini.WriteValue("Video", "ForcedAspect", "'16:9'");
                                break;
                        }
                    }
                    else
                    {
                        ini.WriteValue("Video", "ForceAspectRatio", "false");
                        ini.WriteValue("Video", "ForcedAspect", "'4:3'");
                    }

                    BindBoolIniFeature(ini, "Video", "ForceIntegerScaling", "integerscale", "true", "false");
                    BindBoolIniFeature(ini, "Video.Enhancements", "Deinterlace", "saturn_deinterlace", "true", "false");
                    BindBoolIniFeature(ini, "Video.Enhancements", "TransparentMeshes", "saturn_meshmode", "true", "false");
                    BindTomlString(ini, "Video", "Rotation", "ymir_rotation", "Normal");
                    BindBoolIniFeatureOn(ini, "Video", "ReduceLatency", "ymir_reduce_latency", "true", "false");
                    BindBoolIniFeatureOn(ini, "Video.SoftwareRenderer", "ThreadedVDP1", "ymir_threaded_vdp1", "true", "false");
                    BindBoolIniFeatureOn(ini, "Video.SoftwareRenderer", "ThreadedVDP2", "ymir_threaded_vdp2", "true", "false");
                    BindBoolIniFeatureOn(ini, "Video.SoftwareRenderer", "ThreadedDeinterlacer", "ymir_threaded_deint", "true", "false");

                    // Graphics backend: Ymir reverts to the SDL renderer by itself if it fails
                    string backend = SystemConfig.GetValueOrDefault("ymir_gfxbackend", "Direct3D12");
                    ini.WriteValue("Video", "GraphicsBackend", "'" + backend + "'");

                    // Hardware VDP1/VDP2 rendering (experimental), Direct3D 12 only
                    bool hwRendering = backend == "Direct3D12" && SystemConfig.getOptBoolean("ymir_hwrendering");
                    ini.WriteValue("Video", "UseHardwareAcceleration", hwRendering ? "true" : "false");

                    // Audio
                    BindTomlString(ini, "Audio", "InterpolationMode", "ymir_interpolation", "Linear");
                    BindBoolIniFeature(ini, "Audio", "ThreadedSCSP", "ymir_threaded_scsp", "true", "false");

                    // Resolution
                    ini.WriteValue("Video.FullScreenMode", "Borderless", "true");

                    ini.WriteValue("Video.FullScreenMode", "Height", "0");
                    ini.WriteValue("Video.FullScreenMode", "Width", "0");
                    ini.WriteValue("Video.FullScreenMode", "RefreshRate", "0.0");

                    if (SystemConfig.isOptSet("ymir_videoformat") && !string.IsNullOrEmpty(SystemConfig["ymir_videoformat"]))
                        ini.WriteValue("System", "VideoStandard", "'" + SystemConfig["ymir_videoformat"] + "'");
                    else
                        ini.WriteValue("System", "VideoStandard", "'NTSC'");

                    // --- CD Block ---
                    BindIniFeatureSlider(ini, "CDBlock", "ReadSpeed", "ymir_cd_readspeed", "2");
                    BindBoolIniFeature(ini, "CDBlock", "UseLLE", "ymir_cd_lle", "true", "false");

                    // Cartridges
                    if (Features.IsSupported("ymir_cartridge"))
                    {
                        string cartType = "None";
                        string cartSection = null;
                        string cartCapacity = null;

                        switch (SystemConfig["ymir_cartridge"])
                        {
                            case "dram_8": cartType = "DRAM"; cartSection = "Cartridge.DRAM"; cartCapacity = "8Mbit"; break;
                            case "dram_32": cartType = "DRAM"; cartSection = "Cartridge.DRAM"; cartCapacity = "32Mbit"; break;
                            case "dram_48": cartType = "DRAM"; cartSection = "Cartridge.DRAM"; cartCapacity = "48Mbit"; break;
                            case "bram_4": cartType = "BackupRAM"; cartSection = "Cartridge.BackupRAM"; cartCapacity = "4Mbit"; break;
                            case "bram_8": cartType = "BackupRAM"; cartSection = "Cartridge.BackupRAM"; cartCapacity = "8Mbit"; break;
                            case "bram_16": cartType = "BackupRAM"; cartSection = "Cartridge.BackupRAM"; cartCapacity = "16Mbit"; break;
                            case "bram_32": cartType = "BackupRAM"; cartSection = "Cartridge.BackupRAM"; cartCapacity = "32Mbit"; break;
                        }
                        
                        ini.WriteValue("Cartridge", "Type", "'" + cartType + "'");

                        if (cartSection != null)
                            ini.WriteValue(cartSection, "Capacity", "'" + cartCapacity + "'");
                    }
                    
                    // OSD
                    BindBoolIniFeature(ini, "GUI", "ShowFrameRateOSD", "ymir_fps_osd", "true", "false");
                    BindTomlString(ini, "GUI", "FrameRateOSDPosition", "ymir_fps_osd_position", "TopRight");

                    ini.Save();
                }
            }
            catch { }
        }

        public override int RunAndWait(ProcessStartInfo path)
        {
            FakeBezelFrm bezel = null;

            if (_bezelFileInfo != null)
                bezel = _bezelFileInfo.ShowFakeBezel(_resolution);

            int ret = base.RunAndWait(path);

            bezel?.Dispose();

            if (ret == 1)
                return 0;

            return ret;
        }

        private void BindTomlString(IniFile ini, string section, string key, string feature, string defaultValue)
        {
            if (!Features.IsSupported(feature))
                return;

            string value = defaultValue;
            if (SystemConfig.isOptSet(feature) && !string.IsNullOrEmpty(SystemConfig[feature]))
                value = SystemConfig[feature];

            ini.WriteValue(section, key, "'" + value + "'");
        }
    }
}
