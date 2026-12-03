using EmulatorLauncher.Common;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.PadToKeyboard;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace EmulatorLauncher
{
    class QuiverLauncherGenerator : Generator
    {
        private const string LauncherExe = "QuiverLauncher.exe";
        private const string LauncherProcessName = "QuiverLauncher";
        private string _exename = LauncherProcessName;
        private Generator _delegate;
        private bool _launcherMode = false;
        private bool _batFile = false;
        protected override bool UseGenericScreenPlacement { get { return true; } }


        public override ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            string path = AppConfig.GetFullPath("quiverlauncher");
            string launcherExe = string.IsNullOrEmpty(path) ? null : Path.Combine(path, LauncherExe);
            bool hasQuiver = launcherExe != null && File.Exists(launcherExe);

            bool useLauncher = hasQuiver && SystemConfig.getOptBoolean("quiver_useLauncher");

            if (!useLauncher)
            {
                // Game installed by RecompLauncher
                if (RecompRouter.GetRecompLauncherGameId(rom) != null)
                    return DelegateTo(new RecompLauncherGenerator(), system, emulator, core, rom, playersControllers, resolution);

                // .game, .bat... : same handling as the windows system
                bool isM3u = FileTools.IsExtension(rom, ".m3u");
                if (!FileTools.IsExtension(rom, ".lnk") && !isM3u)
                    return DelegateTo(new ExeLauncherGenerator(), system, emulator, core, rom, playersControllers, resolution);

                string gameExe;
                string arguments;
                var kind = ResolveShortcut(rom, hasQuiver ? path : null, out gameExe, out arguments);

                // Port installed outside Quiver : keep the shortcut as is (target, arguments, working directory), .m3u is replaced by its resolved target
                if (kind == ShortcutKind.External || (kind == ShortcutKind.Unresolved && !hasQuiver))
                    return DelegateTo(new ExeLauncherGenerator(), system, emulator, core, isM3u && gameExe != null ? gameExe : rom, playersControllers, resolution);

                if (kind == ShortcutKind.Unresolved)
                {
                    // Show the launcher so the user can fix the installation instead of failing silently
                    SimpleLogger.Instance.Warning("[QuiverLauncher] Unable to resolve game executable from shortcut, starting launcher instead.");
                }
                else
                {
                    gameExe = ApplyGameSpecificExecutable(gameExe);
                    string gameFolder = Path.GetDirectoryName(gameExe);

                    SetupGame(gameFolder, gameExe);

                    _batFile = FileTools.IsExtension(gameExe, ".bat") || FileTools.IsExtension(gameExe, ".cmd");
                    _exename = _batFile ? "" : Path.GetFileNameWithoutExtension(gameExe);

                    SimpleLogger.Instance.Info("[QuiverLauncher] Running " + gameExe + (arguments != null ? " " + arguments : ""));

                    var psi = new ProcessStartInfo()
                    {
                        FileName = gameExe,
                        WorkingDirectory = gameFolder,
                    };

                    if (arguments != null)
                        psi.Arguments = arguments;

                    if (_batFile)
                        psi.UseShellExecute = true;

                    return psi;
                }
            }

            _launcherMode = true;
            _exename = LauncherProcessName;
            SetupLauncher(Path.Combine(path, "settings.json"));

            // Root QuiverLauncher.exe exits right after starting, use current\QuiverLauncher.exe
            string appExe = Path.Combine(path, "current", LauncherExe);
            if (File.Exists(appExe))
                launcherExe = appExe;

            return new ProcessStartInfo()
            {
                FileName = launcherExe,
                WorkingDirectory = Path.GetDirectoryName(launcherExe)
            };
        }

        private ProcessStartInfo DelegateTo(Generator generator, string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            SimpleLogger.Instance.Info("[QuiverLauncher] Not a Quiver game, using " + generator.GetType().Name + ".");

            _delegate = generator;
            var psi = _delegate.Generate(system, emulator, core, rom, playersControllers, resolution);

            DependsOnDesktopResolution = _delegate.DependsOnDesktopResolution;
            UseEsPadToKey = _delegate.UseEsPadToKey;

            return psi;
        }

        #region configuration
        private static void SetupLauncher(string conf)
        {
            JObject jsonObj = LoadJson(conf);

            jsonObj["StartFullscreen"] = ShouldRunFullscreen();
            jsonObj["EnableGamepadInput"] = true;
            jsonObj["FirstStartup"] = false;

            // Closing the window must end the process, otherwise RetroBat keeps waiting for a launcher hidden in the tray
            jsonObj["CloseToTray"] = false;

            var asked = jsonObj["UsageDataAsked"];
            if (asked == null || asked.Type != JTokenType.Boolean || !(bool)asked)
            {
                jsonObj["UsageDataEnabled"] = false;
                jsonObj["UsageDataAsked"] = true;
            }

            SaveJson(conf, jsonObj);
        }

        private static void SetupGame(string gameFolder, string gameExe)
        {
            string portableFile = Path.Combine(gameFolder, "portable.txt");
            if (!File.Exists(portableFile))
            {
                try { File.WriteAllText(portableFile, ""); }
                catch (Exception ex) { SimpleLogger.Instance.Warning("[QuiverLauncher] Unable to create portable.txt: " + ex.Message); }
            }

            // Only touch graphics.json for recomp runtime games (or if it already exists), missing keys fall back to runtime defaults
            string graphicsConf = Path.Combine(gameFolder, "graphics.json");
            bool isRecomp = Path.GetFileNameWithoutExtension(gameExe).IndexOf("recomp", StringComparison.InvariantCultureIgnoreCase) >= 0;

            if (isRecomp || File.Exists(graphicsConf))
                SetupGraphics(graphicsConf);
        }

        private static void SetupGraphics(string conf)
        {
            JObject jsonObj = LoadJson(conf);

            jsonObj["wm_option"] = ShouldRunFullscreen() ? "Fullscreen" : "Windowed";

            SaveJson(conf, jsonObj);
        }

        private string ApplyGameSpecificExecutable(string gameExe)
        {
            string gameFolder = Path.GetDirectoryName(gameExe);
            string exeName = Path.GetFileName(gameExe);

            // Perfect Dark port ships one executable per region
            if (exeName.StartsWith("pd.", StringComparison.InvariantCultureIgnoreCase) && exeName.EndsWith(".x86_64.exe", StringComparison.InvariantCultureIgnoreCase) && SystemConfig.isOptSet("pdark_region"))
            {
                string regionExe;
                switch (SystemConfig["pdark_region"])
                {
                    case "EUR": regionExe = "pd.pal.x86_64.exe"; break;
                    case "JPN": regionExe = "pd.jpn.x86_64.exe"; break;
                    default: regionExe = "pd.x86_64.exe"; break;
                }

                string regionPath = Path.Combine(gameFolder, regionExe);
                if (File.Exists(regionPath))
                    return regionPath;

                SimpleLogger.Instance.Warning("[QuiverLauncher] Perfect Dark region executable not found: " + regionExe);
            }

            return gameExe;
        }
        #endregion

        #region process
        public override PadToKey SetupCustomPadToKeyMapping(PadToKey mapping)
        {
            if (_delegate != null)
                return _delegate.SetupCustomPadToKeyMapping(mapping);

            if (string.IsNullOrEmpty(_exename))
                return mapping;

            mapping = PadToKey.AddOrUpdateKeyMapping(mapping, _exename, InputKey.hotkey | InputKey.start, "(%{CLOSE})");

            // Launcher mode : games started from Quiver must also close with HOTKEY + START
            if (_launcherMode)
            {
                string launcherPath = AppConfig.GetFullPath("quiverlauncher");
                string appsFolder = GetAppsFolder(launcherPath);

                foreach (var app in LoadApps(launcherPath))
                {
                    string exe = GetAppExecutable(app, appsFolder);
                    if (string.IsNullOrEmpty(exe) || !FileTools.IsExtension(exe, ".exe"))
                        continue;

                    mapping = PadToKey.AddOrUpdateKeyMapping(mapping, Path.GetFileNameWithoutExtension(exe), InputKey.hotkey | InputKey.start, "(%{CLOSE})");
                }
            }

            return mapping;
        }

        public override int RunAndWait(ProcessStartInfo path)
        {
            if (_delegate != null)
            {
                int delegateRet = _delegate.RunAndWait(path);
                ExitCode = _delegate.ExitCode;
                return delegateRet;
            }

            if (_launcherMode)
                KillLauncher();

            int ret = base.RunAndWait(path);

            // Ports or Quiver itself (Velopack update) may restart : wait for any remaining instance
            if (!string.IsNullOrEmpty(_exename))
            {
                Thread.Sleep(500);
                WaitForProcessName(_exename, 0);
            }

            return ret;
        }

        public override void Cleanup()
        {
            if (_delegate != null)
            {
                _delegate.Cleanup();
                return;
            }

            base.Cleanup();

            if (_launcherMode)
                KillLauncher();
        }

        internal static void WaitForProcessName(string name, int appearTimeoutMs)
        {
            int elapsed = 0;
            while (Process.GetProcessesByName(name).Length == 0 && elapsed < appearTimeoutMs)
            {
                Thread.Sleep(200);
                elapsed += 200;
            }

            while (true)
            {
                var processes = Process.GetProcessesByName(name);
                if (processes.Length == 0)
                    break;

                foreach (var px in processes)
                {
                    try { px.WaitForExit(); }
                    catch { }
                    finally { px.Dispose(); }
                }

                Thread.Sleep(500);
            }
        }

        private static void KillLauncher()
        {
            foreach (var px in Process.GetProcessesByName(LauncherProcessName))
            {
                try
                {
                    if (!px.HasExited)
                    {
                        px.Kill();
                        px.WaitForExit(3000);
                    }
                }
                catch (Exception ex) { SimpleLogger.Instance.Warning("[QuiverLauncher] Unable to kill launcher process: " + ex.Message); }
                finally { px.Dispose(); }
            }
        }
        #endregion

        #region library
        private enum ShortcutKind { Unresolved, Managed, External }
        /// <summary>
        /// Resolves the game executable targeted by a .lnk or .m3u file.
        /// Handles direct shortcuts created by Quiver, moved installations and launcher shortcuts ("--run name").
        /// </summary>
        private static ShortcutKind ResolveShortcut(string shortcut, string launcherPath, out string exe, out string arguments)
        {
            exe = null;
            arguments = null;

            string shortcutArgs;
            string target = RecompRouter.ResolveTarget(shortcut, out shortcutArgs);
            if (string.IsNullOrEmpty(target))
                return ShortcutKind.Unresolved;

            // Shortcut to Quiver itself : resolve game by name
            if (Path.GetFileName(target).Equals(LauncherExe, StringComparison.InvariantCultureIgnoreCase))
            {
                if (string.IsNullOrEmpty(launcherPath))
                    return ShortcutKind.Unresolved;

                string gameName = GetRunArgument(shortcutArgs);
                if (string.IsNullOrEmpty(gameName))
                    return ShortcutKind.Unresolved;

                var app = LoadApps(launcherPath).FirstOrDefault(a => a.Matches(gameName));
                if (app == null)
                {
                    SimpleLogger.Instance.Warning("[QuiverLauncher] Game not found in Quiver library: " + gameName);
                    return ShortcutKind.Unresolved;
                }

                exe = GetAppExecutable(app, GetAppsFolder(launcherPath));
                return exe != null ? ShortcutKind.Managed : ShortcutKind.Unresolved;
            }

            arguments = shortcutArgs;

            if (!string.IsNullOrEmpty(launcherPath))
            {
                string appsFolder = GetAppsFolder(launcherPath);

                if (File.Exists(target))
                {
                    exe = target;
                    return IsManagedPath(target, launcherPath, appsFolder) ? ShortcutKind.Managed : ShortcutKind.External;
                }

                // RetroBat folder moved : rebase the stored absolute path on the current apps folder
                string rebased = RebaseOnFolder(target, appsFolder);
                if (rebased != null)
                {
                    SimpleLogger.Instance.Info("[QuiverLauncher] Shortcut target not found, using " + rebased);
                    exe = rebased;
                    return ShortcutKind.Managed;
                }
            }

            if (File.Exists(target))
            {
                exe = target;
                return ShortcutKind.External;
            }

            return ShortcutKind.Unresolved;
        }

        /// <summary>
        /// True if the file is inside the Quiver apps folder or inside the custom install folder of a Quiver app.
        /// </summary>
        private static bool IsManagedPath(string file, string launcherPath, string appsFolder)
        {
            var folders = new List<string>() { appsFolder };
            folders.AddRange(LoadApps(launcherPath).Select(a => a.GetInstallFolder(appsFolder)).Where(f => !string.IsNullOrEmpty(f)));

            string fullPath;
            try { fullPath = Path.GetFullPath(file); }
            catch { return false; }

            foreach (var folder in folders)
            {
                try
                {
                    string root = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
                    if (fullPath.StartsWith(root, StringComparison.InvariantCultureIgnoreCase))
                        return true;
                }
                catch { }
            }

            return false;
        }

        private static string GetRunArgument(string args)
        {
            if (string.IsNullOrEmpty(args))
                return null;

            args = args.Trim();
            foreach (var prefix in new string[] { "--run ", "-r " })
            {
                if (args.StartsWith(prefix, StringComparison.InvariantCultureIgnoreCase))
                    return args.Substring(prefix.Length).Trim().Trim('"', '\'');
            }

            return null;
        }

        /// <summary>
        /// Finds the longest trailing part of an absolute path that exists under the given folder.
        /// </summary>
        private static string RebaseOnFolder(string file, string folder)
        {
            if (string.IsNullOrEmpty(file) || string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                return null;

            string[] parts = file.Split(new char[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);

            // Keep at least "<appfolder>\<file>"
            for (int i = 1; i <= parts.Length - 2; i++)
            {
                string candidate = Path.Combine(folder, string.Join("\\", parts, i, parts.Length - i));
                if (File.Exists(candidate))
                    return candidate;
            }

            return null;
        }

        private static string GetAppsFolder(string launcherPath)
        {
            try
            {
                JObject settings = LoadJson(Path.Combine(launcherPath, "settings.json"));
                string appsPath = (string)settings.GetValue("AppsPath", StringComparison.OrdinalIgnoreCase);

                if (!string.IsNullOrWhiteSpace(appsPath))
                {
                    if (!Path.IsPathRooted(appsPath))
                        appsPath = Path.Combine(launcherPath, appsPath);

                    if (Directory.Exists(appsPath))
                        return appsPath;
                }
            }
            catch { }

            return Path.Combine(launcherPath, "Apps");
        }

        private static List<QuiverApp> LoadApps(string launcherPath)
        {
            var ret = new List<QuiverApp>();

            string appsJson = Path.Combine(launcherPath, "apps.json");
            if (!File.Exists(appsJson))
            {
                SimpleLogger.Instance.Warning("[QuiverLauncher] apps.json not found.");
                return ret;
            }

            try
            {
                JObject root = JObject.Parse(File.ReadAllText(appsJson));

                // "apps" is the current format, "standard/experimental/custom" the legacy one (still accepted by Quiver)
                foreach (var key in new string[] { "apps", "standard", "experimental", "custom" })
                {
                    var array = root[key] as JArray;
                    if (array == null)
                        continue;

                    foreach (var item in array.OfType<JObject>())
                    {
                        var app = new QuiverApp()
                        {
                            Name = (string)item["name"],
                            CustomDisplayName = (string)item["customDisplayName"],
                            FolderName = (string)item["folderName"],
                            InstallPath = (string)item["installPath"]
                        };

                        if (!string.IsNullOrEmpty(app.Name) && (!string.IsNullOrEmpty(app.FolderName) || !string.IsNullOrEmpty(app.InstallPath)))
                            ret.Add(app);
                    }
                }
            }
            catch (Exception ex) { SimpleLogger.Instance.Error("[QuiverLauncher] Unable to read apps.json: " + ex.Message); }

            return ret;
        }

        private static string GetAppExecutable(QuiverApp app, string appsFolder)
        {
            string gamePath = app.GetInstallFolder(appsFolder);
            if (string.IsNullOrEmpty(gamePath) || !Directory.Exists(gamePath))
                return null;

            if (File.Exists(Path.Combine(gamePath, "install-incomplete.txt")))
            {
                SimpleLogger.Instance.Warning("[QuiverLauncher] Incomplete installation: " + app.Name);
                return null;
            }

            // Windows installer apps : executable stored in the receipt
            string receipt = Path.Combine(gamePath, "windows-installer.json");
            if (File.Exists(receipt))
            {
                try
                {
                    string exe = (string)JObject.Parse(File.ReadAllText(receipt)).GetValue("ExecutablePath", StringComparison.OrdinalIgnoreCase);
                    if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                        return exe;
                }
                catch { }

                return null;
            }

            // Executable chosen by the user in Quiver (absolute path)
            string selectedFile = Path.Combine(gamePath, "selected_executable.txt");
            if (File.Exists(selectedFile))
            {
                try
                {
                    string selected = File.ReadAllText(selectedFile).Trim();
                    if (File.Exists(selected))
                        return selected;

                    string rebased = RebaseOnFolder(selected, appsFolder);
                    if (rebased != null)
                        return rebased;
                }
                catch { }
            }

            // Same detection as Quiver : top directory first, then subfolders, only if there is no ambiguity
            var candidates = FindExecutableCandidates(gamePath, SearchOption.TopDirectoryOnly);
            if (candidates.Count == 0)
                candidates = FindExecutableCandidates(gamePath, SearchOption.AllDirectories);

            if (candidates.Count == 1)
                return candidates[0];

            if (candidates.Count > 1)
                SimpleLogger.Instance.Warning("[QuiverLauncher] Several executables found for " + app.Name + ", select one in Quiver Launcher first.");

            return null;
        }

        private static List<string> FindExecutableCandidates(string path, SearchOption option)
        {
            try
            {
                return new string[] { "*.exe", "*.bat", "*.cmd" }
                    .SelectMany(p => Directory.GetFiles(path, p, option))
                    .Distinct(StringComparer.InvariantCultureIgnoreCase)
                    .ToList();
            }
            catch
            {
                return new List<string>();
            }
        }

        public static void UpdateQuiverGames()
        {
            try
            {
                string launcherPath = Program.AppConfig.GetFullPath("quiverlauncher");
                if (string.IsNullOrEmpty(launcherPath) || !Directory.Exists(launcherPath))
                {
                    SimpleLogger.Instance.Error("[QuiverLauncher] Invalid path.");
                    return;
                }

                var apps = LoadApps(launcherPath);
                if (apps.Count == 0)
                {
                    SimpleLogger.Instance.Error("[QuiverLauncher] No game in library.");
                    return;
                }

                string appsFolder = GetAppsFolder(launcherPath);

                string romPath = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "roms", "recomp");
                if (!Directory.Exists(romPath))
                    try { Directory.CreateDirectory(romPath); } catch { return; }

                foreach (var app in apps)
                {
                    string exe = GetAppExecutable(app, appsFolder);
                    if (string.IsNullOrEmpty(exe))
                        continue;

                    SimpleLogger.Instance.Info("[QuiverLauncher] Found: " + app.DisplayName);
                    CreateShortcut(app, exe, romPath);
                }
            }
            catch (Exception ex) { SimpleLogger.Instance.Error("[QuiverLauncher] Library scan failed: " + ex.Message); }
        }

        private static void CreateShortcut(QuiverApp app, string exe, string romPath)
        {
            string name = FileTools.CleanupName(app.DisplayName);
            string shortcutPath = Path.Combine(romPath, name + ".lnk");

            // New games : relative .m3u, the RetroBat folder can be moved
            if (!File.Exists(shortcutPath))
            {
                RecompRouter.WriteM3u(Path.Combine(romPath, name + ".m3u"), exe);
                return;
            }

            // Shortcut from an older scan : keep it if valid, otherwise repair it
            string existingTarget = null;
            try { existingTarget = FileTools.GetShortcutTargetwsh(shortcutPath); }
            catch { }

            if (!string.IsNullOrEmpty(existingTarget) && File.Exists(existingTarget))
                return;

            dynamic shell = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = exe;
                shortcut.Arguments = "";
                shortcut.WorkingDirectory = Path.GetDirectoryName(exe);
                shortcut.Save();

                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shortcut);
            }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[QuiverLauncher] Unable to create shortcut for " + app.DisplayName + ": " + ex.Message); }
            finally
            {
                if (shell != null)
                    System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
            }
        }

        private class QuiverApp
        {
            public string Name { get; set; }
            public string CustomDisplayName { get; set; }
            public string FolderName { get; set; }
            public string InstallPath { get; set; }

            public string DisplayName { get { return string.IsNullOrWhiteSpace(CustomDisplayName) ? Name : CustomDisplayName.Trim(); } }

            public string GetInstallFolder(string appsFolder)
            {
                if (!string.IsNullOrWhiteSpace(InstallPath))
                    return InstallPath;

                return string.IsNullOrWhiteSpace(FolderName) ? null : Path.Combine(appsFolder, FolderName);
            }

            public bool Matches(string name)
            {
                return string.Equals(Name, name, StringComparison.InvariantCultureIgnoreCase) ||
                       string.Equals(CustomDisplayName, name, StringComparison.InvariantCultureIgnoreCase) ||
                       string.Equals(FolderName, name, StringComparison.InvariantCultureIgnoreCase);
            }
        }
        #endregion

        #region json
        private static JObject LoadJson(string file)
        {
            if (File.Exists(file))
            {
                try { return JObject.Parse(File.ReadAllText(file)); }
                catch (Exception ex) { SimpleLogger.Instance.Warning("[QuiverLauncher] Invalid json file " + file + ": " + ex.Message); }
            }

            return new JObject();
        }

        private static void SaveJson(string file, JObject jsonObj)
        {
            try { File.WriteAllText(file, jsonObj.ToString(Formatting.Indented)); }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[QuiverLauncher] Unable to write " + file + ": " + ex.Message); }
        }
        #endregion
    }
}
