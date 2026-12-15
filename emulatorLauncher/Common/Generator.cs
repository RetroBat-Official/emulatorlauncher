using EmulatorLauncher.Common;
using EmulatorLauncher.Common.Compression;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.PadToKeyboard;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.TextBox;

namespace EmulatorLauncher
{
    abstract class Generator
    {
        public Generator()
        {
            UseEsPadToKey = true;
            DependsOnDesktopResolution = false;
            ExitCode = ExitCodes.EmulatorNotInstalled;
        }

        protected EsFeatures Features { get { return Program.Features; } }
        protected ConfigFile AppConfig { get { return Program.AppConfig; } }
        protected ConfigFile SystemConfig { get { return Program.SystemConfig; } }
        protected System.Windows.Forms.Screen TargetScreen { get { return Program.TargetScreen; } }
        protected List<Controller> Controllers { get { return Program.Controllers; } }
        
        #region unzip

        private static string GetUnCompressedFolderPath()
        {
            string romPath = Program.AppConfig.GetFullPath("roms");
            if (!string.IsNullOrEmpty(romPath))
                return Path.Combine(romPath, ".uncompressed");

            return null;
        }

        private IsoFile _mountedIso;
        private MountFile _mountFile;
        private GameUnzip _unzip;
        private string _customPathValue = null;

        protected string TryUnZipGameIfNeeded(string system, string fileName, bool silent = false, bool tryMount = true)
        {
            if (Path.GetExtension(fileName).ToLowerInvariant() == ".iso")
            {
                _mountedIso = IsoFile.MountIso(fileName);
                if (_mountedIso != null)
                    return _mountedIso.Drive.Name;
            }

            bool isSquash = Path.GetExtension(fileName).ToLowerInvariant().Contains("squashfs");

            if (SystemConfig.getOptBoolean("nevermount"))
                tryMount = false;

            // Try mount file as a drive letter
            if (Zip.IsCompressedFile(fileName) && tryMount)
            {
                string extractionPath = GetUnCompressedFolderPath();

                if (SystemConfig.isOptSet("decompressedpath") && !string.IsNullOrEmpty(SystemConfig["decompressedpath"]))
                {
                    extractionPath = SystemConfig["decompressedpath"].Replace('/', '\\');
                    extractionPath = Path.Combine(extractionPath, ".uncompressed");

                    if (!Directory.Exists(extractionPath))
                        try { Directory.CreateDirectory(extractionPath); }
                        catch { }
                    if (Directory.Exists(extractionPath))
                        _customPathValue = extractionPath;
                }

                else if (Program.SystemConfig["decompressedfolders"] != "keep")
                {
                    // Decompression for mounting is generally faster in temp path as it's generally a SSD Drive...
                    extractionPath = Path.Combine(Path.GetTempPath(), ".uncompressed", Path.GetFileName(fileName));
                }
                else
                    extractionPath = Path.Combine(extractionPath, Path.GetFileName(fileName));

                if (string.IsNullOrEmpty(extractionPath))
                    return fileName;

                string overlayPath = ".";
                string savesPath = Program.AppConfig.GetFullPath("saves");
                if (!string.IsNullOrEmpty(savesPath))
                    overlayPath = Path.Combine(savesPath, system, Path.GetFileName(fileName));

                _mountFile = MountFile.Mount(fileName, extractionPath, overlayPath, isSquash);
                if (_mountFile != null)
                    return _mountFile.DriveLetter;
            }

            // Try simple decompression
            if (Zip.IsCompressedFile(fileName))
            {
                string extractionPath = GetUnCompressedFolderPath();

                if (SystemConfig.isOptSet("decompressedpath") && !string.IsNullOrEmpty(SystemConfig["decompressedpath"]))
                {
                    extractionPath = SystemConfig["decompressedpath"].Replace('/', '\\');
                    extractionPath = Path.Combine(extractionPath, ".uncompressed");
                    _customPathValue = extractionPath;
                }

                if (string.IsNullOrEmpty(extractionPath))
                    return fileName;

                if (!Directory.Exists(extractionPath))
                {
                    Directory.CreateDirectory(extractionPath);
                    FileTools.CompressDirectory(extractionPath);
                }

                // Simple decompression
                _unzip = GameUnzip.UnZipGame(system, fileName, silent);
                if (_unzip != null)
                    return _unzip.UncompressedPath;
            }

            return fileName;
        }

        public void ValidateUncompressedGame()
        {
            if (_unzip != null)
                _unzip.SilentDelete = false;
        }

        private class GameUnzip
        {
            public static GameUnzip UnZipGame(string system, string filename, bool silent = false)
            {
                if (!Zip.IsCompressedFile(filename))
                    return null;

                string path = Path.GetDirectoryName(filename);
                string extractionPath = GetUnCompressedFolderPath();

                if (Program.SystemConfig.isOptSet("decompressedpath") && !string.IsNullOrEmpty(Program.SystemConfig["decompressedpath"]))
                {
                    extractionPath = Program.SystemConfig["decompressedpath"].Replace('/', '\\');
                    extractionPath = Path.Combine(extractionPath, ".uncompressed");
                }

                if (!Zip.IsFreeDiskSpaceAvailableForExtraction(filename, extractionPath))
                    throw new Exception("Not enough free space on drive to decompress");

                if (!Directory.Exists(extractionPath))
                {
                    Directory.CreateDirectory(extractionPath);
                    FileTools.CompressDirectory(extractionPath);
                }

                extractionPath = Path.Combine(extractionPath, system);
                string dest = Path.Combine(extractionPath, Path.GetFileName(filename));

                if (Directory.Exists(dest) && Directory.GetFiles(dest, "*.*", SearchOption.AllDirectories).Any())
                {
                    try { Directory.SetLastWriteTime(dest, DateTime.Now); }
                    catch { }

                    var ret = new GameUnzip();
                    ret.ZipFile = filename;
                    ret.ExtractionPath = extractionPath;
                    ret.UncompressedPath = dest;
                    return ret;
                }

                if (Zip.IsCompressedFile(filename))
                {
                    if (silent)
                        Zip.Extract(filename, dest);
                    else
                    {
                        using (var frm = new InstallerFrm())
                        {
                            if (!frm.UnCompressFile(filename, dest))
                                throw new Exception("Unable to decompress file");
                        }
                    }

                    if (Directory.Exists(dest))
                    {
                        Zip.CleanupUncompressedWSquashFS(filename, extractionPath);

                        try { Directory.SetLastWriteTime(dest, DateTime.Now); }
                        catch { }

                        var ret = new GameUnzip();
                        ret.ZipFile = filename;
                        ret.ExtractionPath = extractionPath;
                        ret.UncompressedPath = dest;
                        return ret;
                    }
                }

                return null;
            }

            private GameUnzip() { SilentDelete = true; }

            public string ZipFile { get; set; }
            public string UncompressedPath { get; set; }
            public string ExtractionPath { get; set; }
            public bool SilentDelete { get; set; }

        }

        public string GetUnzippedRomForSystem(string rom, string core, string system)
        {
            string[] pceCDExtensions = new string[] { ".m3u", ".cue", ".chd", ".pce", ".ccd", ".iso", ".img", ".bin" };
            string[] psxExtensions = new string[] { ".m3u", ".cue", ".img", ".mdf", ".pbp", ".toc", ".cbn", ".ccd", ".chd", ".iso", ".cso" };
            string[] ps2Extensions = new string[] { ".m3u", ".chd", ".iso", ".ciso", ".cso", ".bin", ".mdf", ".img", ".gz" };
            string[] saturnExtensions = new string[] { ".m3u", ".chd", ".cue", ".iso", ".ccd", ".mds", ".toc" };
            string[] scummVMExtensions = new string[] { ".scummvm" };
            string[] snesMSUExtensions = new string[] { ".sfc", ".smc" };
            string[] sgbMSUExtensions = new string[] { ".gb", ".gbc" };
            string[] zc255Extensions = new string[] { ".qst" };
            string[] jaguarCDExtensions = new string[] { ".cue", ".cdi" };
            string[] easyRpgExtensions = new string[] { ".ldb" };
            string[] lutroExtensions = new string[] { ".lua", ".luac" };
            string[] extensions = new string[] { };
            bool tryMount = false;
            bool silent = false;

            if (system == "psx")
            {
                extensions = psxExtensions;
                silent = false;
            }
            else if (system == "ps2")
            {
                extensions = ps2Extensions;
                silent = false;
            }
            else if (system == "saturn")
            {
                extensions = saturnExtensions;
                silent = false;
            }
            else if (system == "pcenginecd" || system == "turbografxcd" || system == "pcecd")
            {
                extensions = pceCDExtensions;
                tryMount = true;
            }
            else if (core == "scummvm")
            {
                extensions = scummVMExtensions;
                tryMount = true;
            }
            else if (system == "snes-msu1")
            {
                extensions = snesMSUExtensions;
                tryMount = true;
            }
            else if (system == "sgb-msu1")
            {
                extensions = sgbMSUExtensions;
                tryMount = true;
            }
            else if (core == "zc255")
            {
                extensions = zc255Extensions;
            }
            else if (system == "jaguarcd")
            {
                extensions = jaguarCDExtensions;
                tryMount = true;
            }
            else if (core == "easyrpg")
            {
                // The core loads the folder of RPG_RT.ldb
                extensions = easyRpgExtensions;
                tryMount = true;
            }
            else if (core == "lutro")
            {
                // The core loads main.lua from the folder of the file it gets
                extensions = lutroExtensions;
            }


            else
                return null;

            string uncompressedRomPath = this.TryUnZipGameIfNeeded(system, rom, silent, tryMount);
            if (Directory.Exists(uncompressedRomPath))
            {
                string[] romFiles = Directory.GetFiles(uncompressedRomPath, "*.*", SearchOption.AllDirectories).OrderBy(file => Array.IndexOf(extensions, Path.GetExtension(file).ToLowerInvariant())).ToArray();
                rom = romFiles.FirstOrDefault(file => extensions.Any(ext => Path.GetExtension(file).Equals(ext, StringComparison.OrdinalIgnoreCase)));
                ValidateUncompressedGame();
                return rom;
            }

            return null;
        }
        #endregion

        #region disk working copy
        /// <summary>
        /// Shared 'disk_write' policy for systems whose games save onto the disk image itself.
        ///   "0"     - read only (default)
        ///   "1"     - writable, through a working copy in 'saves\&lt;system&gt;\&lt;emulator&gt;'
        ///   "reset" - same, after moving the previous working copy aside as '.bak'
        /// </summary>
        protected string GetDiskWriteMode()
        {
            return SystemConfig.GetValueOrDefault("disk_write", "0");
        }

        /// <summary>
        /// Lists the disk images a game is made of : the rom itself, or every entry of a .m3u.
        /// </summary>
        protected static List<string> GetGameDiskFiles(string rom)
        {
            var disks = new List<string>();

            if (string.IsNullOrEmpty(rom))
                return disks;

            if (Path.GetExtension(rom).ToLowerInvariant() == ".m3u")
            {
                string m3uPath = Path.GetDirectoryName(rom);

                foreach (var line in File.ReadAllLines(rom))
                {
                    string entry = line.Trim();
                    if (entry.Length == 0 || entry.StartsWith("#"))
                        continue;

                    disks.Add(Path.IsPathRooted(entry) ? entry : Path.Combine(m3uPath, entry));
                }
            }
            else
                disks.Add(rom);

            return disks;
        }

        /// <summary>
        /// Returns the disk image to mount. The original image in the roms folder is never written
        /// to : when writing is allowed the game runs off a working copy in the saves folder, created
        /// from the original on first launch and reused afterwards.
        ///
        /// If the copy cannot be made, the original is returned and writeEnabled comes back false :
        /// a failure must never end up writing to the romset.
        /// </summary>
        /// <param name="alwaysCopy">
        /// True for emulators whose only write protection is the file's read-only attribute
        /// (AppleWin : Disk.cpp m_bWriteProtected = dwAttributes &amp; FILE_ATTRIBUTE_READONLY,
        /// POM2 : MediaNotch.h opens the file read-write to probe it). They get a copy even in
        /// read-only mode, so the attribute is set on the copy and never on the user's own file.
        /// </param>
        protected string ResolveDiskWorkingCopy(string system, string emulator, string rom, out bool writeEnabled, bool alwaysCopy = false)
        {
            writeEnabled = false;

            if (string.IsNullOrEmpty(rom) || !File.Exists(rom))
                return rom;

            string mode = GetDiskWriteMode();
            bool wantWrite = (mode == "1" || mode == "reset");

            string savesDir = Path.Combine(AppConfig.GetFullPath("saves"), system, emulator);
            string copy = Path.Combine(savesDir, Path.GetFileName(rom));

            if (!wantWrite && !alwaysCopy)
                return File.Exists(copy) ? copy : rom;

            try
            {
                if (!Directory.Exists(savesDir))
                    Directory.CreateDirectory(savesDir);

                if (mode == "reset" && File.Exists(copy))
                    MoveDiskFileAside(copy);

                if (!File.Exists(copy))
                {
                    File.Copy(rom, copy);
                    SimpleLogger.Instance.Info("[Generator] Created disk working copy : " + copy);
                }

                var attributes = File.GetAttributes(copy);
                if (wantWrite)
                    File.SetAttributes(copy, attributes & ~FileAttributes.ReadOnly);
                else
                    File.SetAttributes(copy, attributes | FileAttributes.ReadOnly);

                writeEnabled = wantWrite;
                return copy;
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Generator] Cannot create disk working copy : " + ex.Message + " - mounting the original read-only.");
                writeEnabled = false;
                return rom;
            }
        }

        /// <summary>
        /// 'YES AND RESET THE DISK' for the emulators that keep the game's disk changes in their own
        /// save files instead of a copy of the image. Each suffix is a search pattern appended to the
        /// disk's base name ("*.SaveRAM", "*.afd.gz"...). Passing no suffix looks for a copy of the
        /// disk file itself, which is what the AppleWin libretro core writes.
        ///
        /// Files are moved aside as '.bak' rather than deleted : what is being dropped is the user's
        /// game progress, so a mis-set option must stay recoverable.
        /// </summary>
        protected void ResetDiskSaveFiles(string folder, string rom, params string[] suffixes)
        {
            if (GetDiskWriteMode() != "reset")
                return;

            try
            {
                if (!Directory.Exists(folder))
                    return;

                foreach (string disk in GetGameDiskFiles(rom))
                {
                    var patterns = new List<string>();

                    if (suffixes == null || suffixes.Length == 0)
                        patterns.Add(Path.GetFileName(disk));
                    else
                        foreach (string suffix in suffixes)
                            patterns.Add(Path.GetFileNameWithoutExtension(disk) + suffix);

                    foreach (string pattern in patterns)
                        foreach (string file in Directory.GetFiles(folder, pattern))
                            MoveDiskFileAside(file);
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Generator] Cannot reset disk save files : " + ex.Message);
            }
        }

        private static void MoveDiskFileAside(string file)
        {
            string backup = file + ".bak";

            if (File.Exists(backup))
            {
                File.SetAttributes(backup, FileAttributes.Normal);
                File.Delete(backup);
            }

            File.SetAttributes(file, FileAttributes.Normal);
            File.Move(file, backup);

            SimpleLogger.Instance.Info("[Generator] Disk reset : " + Path.GetFileName(file) + " kept as " + Path.GetFileName(backup));
        }
        #endregion

        #region cleanup
        public virtual void Cleanup()
        {
            SimpleLogger.Instance.Info("[Generator] Cleanup.");

            // Close the Sinden software if it was started for this game (and "sindenKill" option is set)
            Guns.KillSindenSoftware();

            if (_mountFile != null)
            {
                // Delete overlay path if it's empty
                try { Directory.Delete(_mountFile.OverlayPath); }
                catch { }

                string extractionPath = _mountFile.ExtractionPath;

                _mountFile.Dispose();
                _mountFile = null;

                string uncompressedFolderPath = GetUnCompressedFolderPath();

                if (SystemConfig.isOptSet("decompressedpath") && !string.IsNullOrEmpty(SystemConfig["decompressedpath"]))
                {
                    extractionPath = SystemConfig["decompressedpath"].Replace('/', '\\');
                    extractionPath = Path.Combine(extractionPath, ".uncompressed");
                }

                else if (Program.SystemConfig["decompressedfolders"] != "keep")
                    uncompressedFolderPath = Path.Combine(Path.GetTempPath(), ".uncompressed");

                bool deleteExtractedFiles = Program.SystemConfig["decompressedfolders"] != "keep"; // Program.SystemConfig["decompressedfolders"] == "delete";
                /*
                if (Program.SystemConfig["decompressedfolders"] != "keep" && Program.SystemConfig["decompressedfolders"] != "delete")
                {
                    using (var frm = new InstallerFrm())
                    {
                        frm.SetLabel(Properties.Resources.KeepUncompressedFile);
                        if (frm.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                            deleteExtractedFiles = true;
                    }
                }
                */
                // Delete Extraction path if required
                if (deleteExtractedFiles)
                {
                    SimpleLogger.Instance.Info("[Generator] Directory.Delete(" + extractionPath + ", true)");

                    try { Directory.Delete(extractionPath, true); }
                    catch(Exception ex) { SimpleLogger.Instance.Error("Can't delete " + extractionPath + " : " + ex.Message); }
                    
                    try 
                    {
                        string parent = Path.GetDirectoryName(extractionPath);
                        if (Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any())
                        {
                            SimpleLogger.Instance.Info("[Generator] Directory.Delete(" + parent + ", false)");
                            Directory.Delete(parent);
                        }
                    }
                    catch (Exception ex) 
                    { 
                        SimpleLogger.Instance.Error("Can't delete " + extractionPath + " : " + ex.Message); 
                    }

                    try
                    {
                        if (Directory.Exists(uncompressedFolderPath) && !Directory.EnumerateFileSystemEntries(uncompressedFolderPath).Any())
                        {
                            SimpleLogger.Instance.Info("[Generator] Directory.Delete(" + uncompressedFolderPath + ", false)");
                            Directory.Delete(uncompressedFolderPath);
                        }
                    }
                    catch { }                
                }
            }

            if (_mountedIso != null)
            {

                _mountedIso.Dispose();
                _mountedIso = null;
            }

            if (_unzip != null)
            {
                if (!_unzip.SilentDelete && Program.SystemConfig["decompressedfolders"] == "keep")
                    return;

                if (_unzip.SilentDelete || Program.SystemConfig["decompressedfolders"] == "delete")
                {
                    try { Directory.Delete(_unzip.UncompressedPath, true); }
                    catch { }

                    try { Directory.Delete(_unzip.ExtractionPath); }
                    catch { }
                }
                else
                {
                    using (var frm = new InstallerFrm())
                    {
                        frm.SetLabel(EmulatorLauncher.Properties.Resources.KeepUncompressedFile);
                        if (frm.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                        {
                            try { Directory.Delete(_unzip.UncompressedPath, true); }
                            catch { }

                            try { Directory.Delete(_unzip.ExtractionPath); }
                            catch { }
                        }
                    }
                }

                try { Directory.Delete(GetUnCompressedFolderPath()); }
                catch { }

                _unzip = null;
            }

            if (File.Exists(Path.Combine(Path.GetTempPath(), "padToKey.xml")))
            {
                try { File.Delete(Path.Combine(Path.GetTempPath(), "padToKey.xml")); }
                catch { }
            }
        }
        #endregion

        #region Error
        protected void SetCustomError(string message)
        {
            try
            {
                ExitCode = ExitCodes.CustomError;
                Program.WriteCustomErrorFile(message);
            }
            catch 
            { 
                
            }
        }

        public ExitCodes ExitCode { get; protected set; }
        public int RawExitCode { get; protected set; }

        /// <summary>
        /// Records the real exit code and turns a known Windows failure status into a user message.
        /// Returns the exit code unchanged, so the caller keeps deciding what to do with it.
        /// </summary>
        protected int ReportExitCode(Process process, ProcessStartInfo path)
        {
            try { RawExitCode = process.ExitCode; }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[Generator] Unable to read exit code : " + ex.Message); }

            SimpleLogger.Instance.Info("[Generator] Process exited with code " + RawExitCode + " (0x" + RawExitCode.ToString("X8") + ")");

            string diagnostic = LaunchDiagnostics.FromExitCode(RawExitCode, path);
            if (diagnostic != null)
                SetCustomError(diagnostic);

            return RawExitCode;
        }
        #endregion

        #region run
        public abstract ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution);

        public static bool GetEmulatorPathAndExe(string emulator, out string path, out string exe, params string[] exeNames)
        {
            path = null;
            exe = null;

            if (string.IsNullOrEmpty(emulator) || exeNames == null || exeNames.Length == 0)
                return false;

            SimpleLogger.Instance.Info("[Generator] Getting " + emulator + " path and executable name.");

            path = Program.AppConfig.GetFullPath(emulator);

            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            {
                SimpleLogger.Instance.Error("[Generator] Problem with " + emulator + " path.");
                path = null;
                return false;
            }

            foreach (string exeName in exeNames)
            {
                if (string.IsNullOrEmpty(exeName))
                    continue;

                string candidate = Path.Combine(path, exeName);

                if (File.Exists(candidate))
                {
                    exe = candidate;
                    return true;
                }
            }

            SimpleLogger.Instance.Error("[Generator] Executable not found for " + emulator +" in " + path + ". Tried: " + string.Join(", ", exeNames));

            path = null;
            return false;
        }

        public virtual int RunAndWait(ProcessStartInfo path)
        {
            var process = StartEmulator(path);
            if (process == null)
                return ExitCode == ExitCodes.CustomError ? -1 : 0;

            var runTime = Stopwatch.StartNew();

            try
            {
                bool isBatch = !string.IsNullOrEmpty(path?.FileName) && (path.FileName.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) || path.FileName.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase));
                bool isLnkorUrl = !string.IsNullOrEmpty(path?.FileName) && (path.FileName.EndsWith(".url", StringComparison.OrdinalIgnoreCase) || path.FileName.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase));

                if (!isBatch && !isLnkorUrl)
                {
                    Job.Current.AddProcess(process);
                    ApplyScreenPlacement(process);
                }

                process.WaitForExit();
                runTime.Stop();

                return HandleExitCode(ReportExitCode(process, path), runTime.Elapsed, path);
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[Generator] Error while waiting for the emulator : " + ex.Message, ex);
            }

            return -1;
        }

        /// <summary>
        /// Shared end of RunAndWait, also used by generators with their own process loop :
        /// reports a crash right after the start, ignores the usual crashes on exit, and gives the code of any other error.
        /// Returns the code to return from RunAndWait (0 when the exit is not an error).
        /// </summary>
        protected int HandleExitCode(int exitCode, TimeSpan runTime, ProcessStartInfo path)
        {
            // A crash right after the start is a launch failure (missing file, bad bios, driver...)
            if (LaunchDiagnostics.IsCrash(exitCode) && runTime < LaunchDiagnostics.StartupCrashDelay)
            {
                SimpleLogger.Instance.Error("[Generator] Emulator crashed after " + (int)runTime.TotalSeconds + "s.");
                SetCustomError(LaunchDiagnostics.FromStartupCrash(exitCode, path));
                return exitCode;
            }

            if (exitCode == unchecked((int)0xc0000005)) // Null pointer - happen sometimes with Yuzu
            {
                SimpleLogger.Instance.Warning("[Generator] Emulator crashed on exit (access violation) - ignored.");
                return 0;
            }

            if (exitCode == unchecked((int)0xc0000374)) // Heap corruption - happen sometimes with scummvm
            {
                SimpleLogger.Instance.Warning("[Generator] Emulator crashed on exit (heap corruption) - ignored.");
                return 0;
            }

            if (exitCode == unchecked((int)0xc000041d)) // Fatal exception in a window callback - happens with snes9x when quitting
            {
                SimpleLogger.Instance.Warning("[Generator] Emulator crashed on exit (callback exception) - ignored.");
                return 0;
            }


            if (exitCode == -1 || exitCode == 1) // Happens with some emulators (WinUAE)
                return 0;

            if (exitCode == unchecked((int)0xC000013A)) // Console closed by the user
                return 0;

            // Unknown error : at least give the code to the user
            if (exitCode != 0 && ExitCode != ExitCodes.CustomError)
                SetCustomError(LaunchDiagnostics.FromUnknownExitCode(exitCode, path));

            return exitCode;
        }

        /// <summary>
        /// Starts the emulator process and reports a launch failure the same way RunAndWait does.
        /// Generators that need their own process loop must use this instead of Process.Start, so they
        /// also benefit from the launch diagnostics. Returns null when the process could not be started.
        /// </summary>
        protected Process StartEmulator(ProcessStartInfo path)
        {
            try
            {
                var process = Process.Start(path);
                if (process == null)
                    SimpleLogger.Instance.Warning("[Generator] Process.Start returned null, nothing to wait for.");

                return process;
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[Generator] Unable to start process : " + ex.Message, ex);
                SetCustomError(LaunchDiagnostics.FromException(ex, path));
                return null;
            }
        }

        public bool DependsOnDesktopResolution { get; protected set; }
        #endregion

        #region padtokey
        public bool UseEsPadToKey { get; protected set; }

        public virtual PadToKey SetupCustomPadToKeyMapping(PadToKeyboard.PadToKey mapping)
        {
            return mapping;
        }
        #endregion

        #region file restoration
        private Dictionary<string, byte[]> _filesToRestore;

        protected void AddFileForRestoration(string file)
        {
            if (_filesToRestore == null)
                _filesToRestore = new Dictionary<string, byte[]>();

            if (File.Exists(file))
            {
                try { _filesToRestore[file] = File.ReadAllBytes(file); }
                catch { }
            }
            else
                _filesToRestore[file] = null;
        }

        public void RestoreFiles()
        {
            if (_filesToRestore == null)
                return;

            SimpleLogger.Instance.Info("[Generator] Restoring " + _filesToRestore.Count + " files.");

            foreach (var file in _filesToRestore)
            {
                string filePath = file.Key ?? "na";

                SimpleLogger.Instance.Info("[Generator] Restoring " + filePath);

                try
                {
                    if (file.Value == null)
                    {
                        if (File.Exists(filePath))
                            File.Delete(filePath);
                    }
                    else
                        File.WriteAllBytes(file.Key, file.Value);
                }
                catch (Exception ex)
                {
                    SimpleLogger.Instance.Warning("[Generator] Unable to restore " + filePath + " : " + ex.Message);
                }
            }
        }
        #endregion

        #region screen placement
        static Process GetParentProcess(Process process)
        {
            if (process == null)
                return null;

            try
            {
                using (var query = new System.Management.ManagementObjectSearcher("SELECT ParentProcessId FROM Win32_Process WHERE ProcessId=" + process.Id))
                {
                    return query.Get()
                      .OfType<System.Management.ManagementObject>()
                      .Select(p => Process.GetProcessById((int)(uint)p["ParentProcessId"]))
                      .FirstOrDefault();
                }
            }
            catch
            {

            }

            return null;
        }

        public static bool IsEmulationStationWindowed()
        {
            Rectangle bounds;
            return IsEmulationStationWindowed(out bounds);
        }

        public static bool IsEmulationStationWindowed(out Rectangle bounds, bool updateSize = false)
        {
            bool isWindowed = false;

            bounds = new Rectangle();

            var process = GetParentProcess(Process.GetCurrentProcess());
            if (process == null)
                return false;

            var px = process.GetProcessCommandline();
            if (string.IsNullOrEmpty(px))
                return false;

            if (px.IndexOf("emulationstation", StringComparison.InvariantCultureIgnoreCase) < 0)
                return false;

            // Check parent process is EmulationStation. Get its commandline, see if it's using "--windowed --resolution X Y", import settings
            var args = px.SplitCommandLine().Skip(1).ToArray();
            for (int i = 0; i < args.Length; i++)
            {
                var arg = args[i];

                if (arg == "--windowed")
                    isWindowed = true;
                else if (arg == "--resolution" && i + 2 < args.Length)
                    bounds = new Rectangle(0, 0, args[i + 1].ToInteger(), args[i + 2].ToInteger());
            }

            if (isWindowed && bounds.Width > 0 && bounds.Height > 0)
            {
                try
                {
                    var hWnd = process.MainWindowHandle;
                    if (hWnd != IntPtr.Zero && User32.IsWindowVisible(hWnd))
                    {
                        var rect = User32.GetWindowRect(hWnd);
                        if (rect.left != rect.right && rect.top != rect.bottom)
                        {
                            bounds.X = rect.left;
                            bounds.Y = rect.top;

                            if (updateSize)
                            {
                                bounds.Width = rect.right - rect.left;
                                bounds.Height = rect.bottom - rect.top;
                            }
                        }
                        
                    }
                }
                catch { }
            }

            return isWindowed && bounds.Width > 0 && bounds.Height > 0;
        }

        public static bool ShouldRunFullscreen()
        {
            if (Program.SystemConfig.getOptBoolean("forcefullscreen"))
                return true;

            if (Program.SystemConfig.isOptSet("forcefullscreen") && !Program.SystemConfig.getOptBoolean("forcefullscreen"))
                return false;

            if (IsEmulationStationWindowed())
                return false;

            return true;
        }

        /// <summary>
        /// Enable moving the emulator window to the target screen after launch (only when MonitorIndex is set, fullscreen only).
        /// </summary>
        protected virtual bool UseGenericScreenPlacement { get { return false; } }

        /// <summary>
        /// Selects the emulator render window among the visible windows of the process.
        /// </summary>
        protected virtual bool IsScreenPlacementWindow(IntPtr hWnd)
        {
            var rect = User32.GetWindowRect(hWnd);
            return (rect.right - rect.left) > 100 && (rect.bottom - rect.top) > 100;
        }

        protected virtual void ApplyScreenPlacement(Process process)
        {
            if (!UseGenericScreenPlacement || process == null)
                return;

            if (!Program.IsMonitorIndexSet)
                return;

            // Windowed mode : keep the emulator's own placement and size
            if (!ShouldRunFullscreen())
                return;

            try
            {
                // Wait for the fullscreen window, so the emulator cannot re-apply fullscreen on its initial screen afterwards
                IntPtr hWnd = ScreenTools.WaitForReadyWindow(process, IsScreenPlacementWindow, true);
                if (hWnd == IntPtr.Zero)
                    return;

                ScreenTools.HoldWindowOnScreen(process, hWnd, Program.TargetScreen);
                User32.SetForegroundWindow(hWnd);
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[SCREENMOVER] Screen placement failed : " + ex.Message);
            }
        }

        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("gdi32.dll")]
        static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        const int LOGPIXELSX = 88;
        const int LOGPIXELSY = 90;

        public static float GetDpiScaleFactor()
        {
            IntPtr hdc = GetDC(IntPtr.Zero);
            int dpiX = GetDeviceCaps(hdc, LOGPIXELSX);
            return dpiX / 96.0f; // 96 is the default (100%) DPI
        }

        /// <summary>
        /// Current display mode of the screen where the game is displayed (Program.TargetScreen).
        /// Falls back to the primary screen.
        /// </summary>
        public static ScreenResolution GetTargetScreenResolution()
        {
            var screen = Program.TargetScreen;
            var res = screen != null ? ScreenResolution.GetCurrentResolution(screen.DeviceName) : null;
            return res ?? ScreenResolution.CurrentResolution;
        }

        /// <summary>
        /// Refresh rate of the target screen for a display mode (current mode when null).
        /// Exact rate (e.g. 59.94) when the mode is the current one, else the integer rate of the mode.
        /// </summary>
        public static double GetTargetRefreshRate(ScreenResolution mode = null)
        {
            var current = GetTargetScreenResolution();
            if (mode == null)
                mode = current;

            double rate = mode.DisplayFrequency;

            bool isCurrentMode = mode.Width == current.Width && mode.Height == current.Height &&
                mode.DisplayFrequency == current.DisplayFrequency && mode.Interlaced == current.Interlaced;

            if (isCurrentMode)
            {
                // EnumDisplaySettings only returns an integer (59 for 59.94 Hz)
                double exact = Displays.GetRefreshRate(current.DeviceName);
                if (Math.Abs(exact - rate) < 1)
                    rate = exact;
            }

            SimpleLogger.Instance.Info("[Generator] Refresh rate : " + rate.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) + " Hz");
            return rate;
        }
        #endregion

        #region language
        protected static string GetCurrentLanguage()
        {
            if (!Program.SystemConfig.isOptSet("Language") || string.IsNullOrEmpty(Program.SystemConfig["Language"]))
                return string.Empty;

            string s = Program.SystemConfig["Language"].ToLowerInvariant();

            int cut = s.IndexOf("_");
            if (cut >= 0)
                return s.Substring(0, cut);

            return s;
        }
        #endregion

        #region special controllers
        /// <summary>
        /// Returns the special controllers json path, user\inputmapping first.
        /// </summary>
        public static string GetSpecialControllersJson(string fileName)
        {
            string retrobatPath = Program.AppConfig.GetFullPath("retrobat");

            string userFile = Path.Combine(retrobatPath, "user", "inputmapping", fileName);
            if (File.Exists(userFile))
                return userFile;

            return Path.Combine(retrobatPath, "system", "resources", "inputmapping", fileName);
        }
        #endregion

        #region arcade test / service
        /// <summary>
        /// Test on R3, Service on L3 for arcade games : common option, on by default.
        /// The former emulator option is still read while the common one is not set.
        /// </summary>
        protected static bool ArcadeTestService(string legacyOption = null)
        {
            if (Program.SystemConfig.isOptSet("arcade_test_service"))
                return Program.SystemConfig.getOptBoolean("arcade_test_service");

            if (!string.IsNullOrEmpty(legacyOption) && Program.SystemConfig.isOptSet(legacyOption))
                return Program.SystemConfig.getOptBoolean(legacyOption);

            return true;
        }
        #endregion

        #region arcade start in test mode
        /// <summary>
        /// Start the arcade game in its test menu : common option, off by default.
        /// The former emulator option is still read while the common one is not set.
        /// </summary>
        protected static bool ArcadeStartInTest(string legacyOption = null)
        {
            if (Program.SystemConfig.isOptSet("arcade_start_test"))
                return Program.SystemConfig.getOptBoolean("arcade_start_test");

            return !string.IsNullOrEmpty(legacyOption) && Program.SystemConfig.getOptBoolean(legacyOption);
        }
        #endregion

        #region sdl3
        /// <summary>
        /// Mirror the SDL3 generation linked by the emulator when RetroBat enumerates SDL3 controllers
        /// (SDL 3.2 / 3.4 / 3.5 drivers give different GUIDs and paths for some devices).
        /// Must be called before any Controller.Sdl3Controller access.
        /// </summary>
        protected static void SetSdl3EmulatorVersion(string exe)
        {
            // The SDL3 version is only read from the executable if SDL3 controllers get enumerated
            EmulatorLauncher.Common.Joysticks.Sdl3GameController.SetEmulatorExecutable(exe);
        }
        #endregion

        #region bindfeatures
        // xml bindfeatures
        protected void BindFeature(System.Xml.Linq.XElement cfg, string settingName, string featureName, string defaultValue, bool force = false)
        {
           if (force || Features.IsSupported(featureName))
                cfg.SetElementValue(settingName, SystemConfig.GetValueOrDefault(featureName, defaultValue));
        }

        protected void BindBoolFeature(System.Xml.Linq.XElement cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            { 
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    cfg.SetElementValue(settingName, trueValue);
                else
                    cfg.SetElementValue(settingName, falseValue);
            }
        }

        protected void BindBoolFeatureOn(System.Xml.Linq.XElement cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    cfg.SetElementValue(settingName, falseValue);
                else
                    cfg.SetElementValue(settingName, trueValue);
            }
        }

        protected void BindFeatureSlider(System.Xml.Linq.XElement cfg, string settingName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        cfg.SetElementValue(settingName, SystemConfig.GetValueOrDefault(featureName, value.Substring(0, value.Length - toRemove)));
                    else
                        cfg.SetElementValue(settingName, SystemConfig.GetValueOrDefault(featureName, value));
                }
                else
                    cfg.SetElementValue(settingName, defaultValue);
            }
        }

        // yml and bml bindfeatures
        protected void BindFeature(YmlContainer cfg, string settingName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
                cfg[settingName] = SystemConfig.GetValueOrDefault(featureName, defaultValue);
        }

        protected void BindFeature(BmlContainer cfg, string settingName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
                cfg[settingName] = SystemConfig.GetValueOrDefault(featureName, defaultValue);
        }

        protected void BindFeatureSlider(BmlContainer cfg, string settingName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        cfg[settingName] = value.Substring(0, value.Length - toRemove);
                    else
                        cfg[settingName] = value;
                }
                else
                    cfg[settingName] = SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue);
            }
        }

        protected void BindBoolFeature(YmlContainer cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = trueValue;
                else
                    cfg[settingName] = falseValue;
            }   
        }

        protected void BindBoolFeatureOn(YmlContainer cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = falseValue;
                else
                    cfg[settingName] = trueValue;
            }
        }

        protected void BindFeatureSlider(YmlContainer cfg, string settingName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        cfg[settingName] = value.Substring(0, value.Length - toRemove);
                    else
                        cfg[settingName] = value;
                }
                else
                    cfg[settingName] = SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue);
            }
        }

        protected void BindBoolFeature(BmlContainer cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = trueValue;
                else
                    cfg[settingName] = falseValue;
            }
        }

        protected void BindBoolFeatureOn(BmlContainer cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = falseValue;
                else
                    cfg[settingName] = trueValue;
            }
        }

        protected void BindFeature(IniSection cfg, string settingName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
                cfg[settingName] = SystemConfig.GetValueOrDefault(featureName, defaultValue);
        }

        // Qtini bindfeatures
        protected void BindQtIniFeature(IniFile ini, string section, string settingName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                bool isCustomValue = SystemConfig.isOptSet(featureName) && !string.IsNullOrEmpty(SystemConfig[featureName]);
                string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);

                ini.WriteValue(section, settingName + "\\default", isCustomValue ? "false" : "true");                
                ini.WriteValue(section, settingName, value);                
            }
        }

        protected void BindQtBoolIniFeature(IniFile ini, string section, string settingName, string featureName, string trueValue, string falseValue, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                bool isCustomValue = SystemConfig.isOptSet(featureName) && !string.IsNullOrEmpty(SystemConfig[featureName]);
                string value = defaultValue;

                if (SystemConfig.isOptSet(featureName))
                {
                    if (SystemConfig.getOptBoolean(featureName))
                        value = trueValue;
                    else if (!SystemConfig.getOptBoolean(featureName))
                        value = falseValue;
                }

                ini.WriteValue(section, settingName + "\\default", isCustomValue ? "false" : "true");
                ini.WriteValue(section, settingName, value);
            }
        }

        // Dynamic json bindfeatures
        protected void BindFeature(DynamicJson cfg, string settingName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
                cfg[settingName] = SystemConfig.GetValueOrDefault(featureName, defaultValue);
        }

        protected void BindBoolFeature(DynamicJson cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = trueValue;
                else
                    cfg[settingName] = falseValue;
            } 
        }

        protected void BindBoolFeatureOn(DynamicJson cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = falseValue;
                else
                    cfg[settingName] = trueValue;
            }
        }

        protected void BindBoolFeatureAuto(DynamicJson cfg, string settingName, string featureName, string trueValue, string falseValue, string autoValue, bool force = false) // use when there is an "auto" value !
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = trueValue;
                else if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = falseValue;
                else
                    cfg[settingName] = autoValue;
            }
        }

        protected void BindFeatureSlider(DynamicJson cfg, string settingName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        cfg[settingName] = value.Substring(0, value.Length - toRemove);
                    else
                        cfg[settingName] = value;
                }
                else
                    cfg[settingName] = SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue);
            }
        }

        // NewtonsoftJson bind features
        protected void BindFeature(JObject json, string settingsName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
                json[settingsName] = SystemConfig.GetValueOrDefault(featureName, defaultValue);
        }

        protected void BindFeatureInt(JObject json, string settingsName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
                json[settingsName] = SystemConfig.GetValueOrDefault(featureName, defaultValue).ToInteger();
        }

        protected void BindBoolFeature(JObject json, string settingsName, string featureName, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = true;
                else
                    json[settingsName] = false;
            }
        }

        protected void BindBoolFeatureInt(JObject json, string settingsName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = trueValue.ToInteger();
                else
                    json[settingsName] = falseValue.ToInteger();
            }
        }

        protected void BindBoolFeatureOn(JObject json, string settingsName, string featureName, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = false;
                else
                    json[settingsName] = true;
            }
        }

        protected void BindBoolFeature(JObject json, string settingsName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = trueValue;
                else
                    json[settingsName] = falseValue;
            }
        }

        protected void BindBoolFeatureOnInt(JObject json, string settingsName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = falseValue.ToInteger();
                else
                    json[settingsName] = trueValue.ToInteger();
            }
        }

        protected void BindBoolFeatureAuto(JObject json, string settingsName, string featureName, string trueValue, string falseValue, string autoValue, bool force = false) // use when there is an "auto" value !
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = trueValue;
                else if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = falseValue;
                else
                    json[settingsName] = autoValue;
            }
        }

        protected void BindFeatureSlider(JObject json, string settingsName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        json[settingsName] = value.Substring(0, value.Length - toRemove);
                    else
                        json[settingsName] = value;
                }
                else
                    json[settingsName] = SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue);
            }
        }

        protected void BindFeatureSliderDouble(JObject json, string settingsName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        json[settingsName] = value.Substring(0, value.Length - toRemove).ToDouble();
                    else
                        json[settingsName] = value.ToDouble();
                }
                else
                    json[settingsName] = SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue).ToDouble();
            }
        }

        protected void BindFeatureSliderInt(JObject json, string settingsName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        json[settingsName] = value.Substring(0, value.Length - toRemove).ToInteger();
                    else
                        json[settingsName] = value.ToInteger();
                }
                else
                    json[settingsName] = SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue).ToInteger();
            }
        }

        // Dynamic Json
        protected void BindFeature(dynamic json, string settingsName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
                json[settingsName] = SystemConfig.GetValueOrDefault(featureName, defaultValue);
        }

        protected void BindFeatureInt(dynamic json, string settingsName, string featureName, int defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                string value = SystemConfig.GetValueOrDefault(featureName, defaultValue.ToString());
                if (int.TryParse(value, out int ret))
                    json[settingsName] = ret;
                else
                    json[settingsName] = defaultValue;
            }
        }

        protected void BindBoolFeatureDefaultFalse(dynamic json, string settingsName, string featureName,bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = true;
                else
                    json[settingsName] = false;
            }
        }

        protected void BindBoolFeatureAuto(dynamic json, string settingsName, string featureName, string trueValue, string falseValue, string autoValue, bool force = false) // use when there is an "auto" value !
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = trueValue;
                else if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = falseValue;
                else
                    json[settingsName] = autoValue;
            }
        }

        protected void BindBoolFeatureDefaultTrue(dynamic json, string settingsName, string featureName, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    json[settingsName] = false;
                else
                    json[settingsName] = true;
            }
        }

        // cfg bindfeatures
        protected void BindBoolFeature(ConfigFile cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = trueValue;
                else
                    cfg[settingName] = falseValue;
            }
        }

        protected void BindBoolFeatureOn(ConfigFile cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = falseValue;
                else
                    cfg[settingName] = trueValue;
            }
        }

        protected void BindBoolFeatureAuto(ConfigFile cfg, string settingName, string featureName, string trueValue, string falseValue, string autoValue, bool force = false) // use when there is an "auto" value !
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = trueValue;
                else if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = falseValue;
                else
                    cfg[settingName] = autoValue;
            }
        }

        protected void BindFeature(ConfigFile cfg, string settingName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
                cfg[settingName] = SystemConfig.GetValueOrDefault(featureName, defaultValue);
        }

        protected void BindFeatureSlider(ConfigFile cfg, string settingName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        cfg[settingName] = value.Substring(0, value.Length - toRemove);
                    else
                        cfg[settingName] = value;
                }
                else
                    cfg[settingName] = SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue);
            }
        }

        // ini bindfeatures
        protected void BindIniFeature(IniFile ini, string section, string settingName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (force || Features.IsSupported(featureName))
                    ini.WriteValue(section, settingName, SystemConfig.GetValueOrDefault(featureName, defaultValue));
            }
        }

        protected void BindIniFeature(IniTomlFile ini, string section, string settingName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (force || Features.IsSupported(featureName))
                    ini.WriteValue(section, settingName, SystemConfig.GetValueOrDefault(featureName, defaultValue));
            }
        }

        protected void BindBoolIniFeature(IniFile ini, string section, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    ini.WriteValue(section, settingName, trueValue);
                else
                    ini.WriteValue(section, settingName, falseValue);
            }
        }

        protected void BindBoolIniFeature(IniTomlFile ini, string section, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    ini.WriteValue(section, settingName, trueValue);
                else
                    ini.WriteValue(section, settingName, falseValue);
            }
        }

        protected void BindBoolIniFeatureOn(IniFile ini, string section, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    ini.WriteValue(section, settingName, falseValue);
                else
                    ini.WriteValue(section, settingName, trueValue);
            }
        }

        protected void BindBoolIniFeatureOn(IniTomlFile ini, string section, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    ini.WriteValue(section, settingName, falseValue);
                else
                    ini.WriteValue(section, settingName, trueValue);
            }
        }

        protected void BindIniFeatureSlider(IniFile ini, string section, string settingName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        ini.WriteValue(section, settingName, value.Substring(0, value.Length - toRemove));
                    else
                        ini.WriteValue(section, settingName, value);
                }
                else
                    ini.WriteValue(section, settingName, SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue));
            }
        }

        protected void BindBoolIniFeatureAuto(IniFile ini, string section, string settingName, string featureName, string trueValue, string falseValue, string autoValue, bool force = false) // use when there is an "auto" value !
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    ini.WriteValue(section, settingName, trueValue);
                else if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    ini.WriteValue(section, settingName, falseValue);
                else
                    ini.WriteValue(section, settingName, autoValue);
            }
        }

        protected void SetIniPath(IniFile ini, string section, string settingName, string pathName)
        {
            if (!Directory.Exists(pathName))
                try { Directory.CreateDirectory(pathName); }
                catch { }

            if (!string.IsNullOrEmpty(pathName))
                ini.WriteValue(section, settingName, pathName);
        }

        // toml bindfeatures
        protected void BindIniFeatureSlider(IniTomlFile ini, string section, string settingName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        ini.WriteValue(section, settingName, value.Substring(0, value.Length - toRemove));
                    else
                        ini.WriteValue(section, settingName, value);
                }
                else
                    ini.WriteValue(section, settingName, SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue));
            }
        }

        protected void BindBoolIniFeatureAuto(IniTomlFile ini, string section, string settingName, string featureName, string trueValue, string falseValue, string autoValue, bool force = false) // use when there is an "auto" value !
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    ini.WriteValue(section, settingName, trueValue);
                else if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    ini.WriteValue(section, settingName, falseValue);
                else
                    ini.WriteValue(section, settingName, autoValue);
            }
        }

        // Blastem config file
        protected void BindFeature(BlastemConfigNode cfg, string settingName, string featureName, string defaultValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
                cfg[settingName] = SystemConfig.GetValueOrDefault(featureName, defaultValue);
        }

        protected void BindBoolFeature(BlastemConfigNode cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = trueValue;
                else
                    cfg[settingName] = falseValue;
            }
        }

        protected void BindBoolFeatureOn(BlastemConfigNode cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = falseValue;
                else
                    cfg[settingName] = trueValue;
            }
        }

        // JGenesis
        protected void BindBoolIniFeature(IniFileJGenesis ini, string section, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    ini.WriteValue(section, settingName, trueValue);
                else
                    ini.WriteValue(section, settingName, falseValue);
            }
        }
        protected void BindBoolIniFeatureOn(IniFileJGenesis ini, string section, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    ini.WriteValue(section, settingName, falseValue);
                else
                    ini.WriteValue(section, settingName, trueValue);
            }
        }

        protected void BindIniFeatureSlider(IniFileJGenesis ini, string section, string settingName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        ini.WriteValue(section, settingName, value.Substring(0, value.Length - toRemove));
                    else
                        ini.WriteValue(section, settingName, value);
                }
                else
                    ini.WriteValue(section, settingName, SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue));
            }
        }

        // Fbneo config file
        protected void BindBoolFeature(FbneoConfigFile cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = trueValue;
                else
                    cfg[settingName] = falseValue;
            }
        }

        protected void BindBoolFeatureOn(FbneoConfigFile cfg, string settingName, string featureName, string trueValue, string falseValue, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (SystemConfig.isOptSet(featureName) && !SystemConfig.getOptBoolean(featureName))
                    cfg[settingName] = falseValue;
                else
                    cfg[settingName] = trueValue;
            }
        }

        protected void BindFeatureSlider(FbneoConfigFile cfg, string settingName, string featureName, string defaultValue, int decimalPlaces = 0, bool force = false)
        {
            if (force || Features.IsSupported(featureName))
            {
                if (decimalPlaces > 0 && decimalPlaces < 7)
                {
                    int toRemove = 6 - decimalPlaces;
                    string value = SystemConfig.GetValueOrDefault(featureName, defaultValue);
                    if (value != defaultValue)
                        cfg[settingName] = value.Substring(0, value.Length - toRemove);
                    else
                        cfg[settingName] = value;
                }
                else
                    cfg[settingName] = SystemConfig.GetValueOrDefaultSlider(featureName, defaultValue);
            }
        }
        #endregion
    }

    enum ExitCodes : int
    {
        OK = 0,
        EmulatorExitedUnexpectedly = 200,
        BadCommandLine = 201,
        InvalidConfiguration = 202,
        UnknownEmulator = 203,
        EmulatorNotInstalled = 204,
        MissingCore = 205,

        CustomError = 299
    }
}
