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
        private string _quiver4AppId;
        private string _quiver4DataFolder;
        private List<string> _gameExeNames = new List<string>();
        protected override bool UseGenericScreenPlacement { get { return true; } }
        public bool ForceLauncher { get; set; }


        public override ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            string path = AppConfig.GetFullPath("quiverlauncher");
            string launcherExe = string.IsNullOrEmpty(path) ? null : Path.Combine(path, LauncherExe);
            bool hasQuiver = launcherExe != null && File.Exists(launcherExe);
            bool isQuiver4 = hasQuiver && IsQuiver4(path);

            bool runLauncher = ForceLauncher || SystemConfig.getOptBoolean("quiver_useLauncher");

            // RUN LAUNCHER on a RecompLauncher game (AUTO) : open RecompLauncher, not Quiver
            if (runLauncher && !ForceLauncher && RecompRouter.GetRecompLauncherGameId(rom) != null)
                return DelegateTo(new RecompLauncherGenerator() { ForceLauncher = true }, system, emulator, core, rom, playersControllers, resolution);

            bool useLauncher = hasQuiver && runLauncher;

            if (!useLauncher)
            {
                if (RecompRouter.GetRecompLauncherGameId(rom) != null)
                    return DelegateTo(new RecompLauncherGenerator(), system, emulator, core, rom, playersControllers, resolution);

                // .game, .bat... : same handling as the windows system
                bool isM3u = FileTools.IsExtension(rom, ".m3u");
                if (!FileTools.IsExtension(rom, ".lnk") && !isM3u)
                    return DelegateTo(new ExeLauncherGenerator(), system, emulator, core, rom, playersControllers, resolution);

                if (isQuiver4)
                {
                    var launchPsi = GenerateQuiver4Game(rom, path, launcherExe);
                    if (launchPsi != null)
                        return launchPsi;
                }

                string gameExe;
                string arguments;
                var kind = ResolveShortcut(rom, hasQuiver ? path : null, out gameExe, out arguments);

                // Port installed outside Quiver : keep the shortcut as is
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
                    SetupGame(Path.GetDirectoryName(gameExe), gameExe);
                    return StartGame(gameExe, arguments);
                }
            }

            _launcherMode = true;
            _exename = LauncherProcessName;

            if (isQuiver4)
            {
                // Quiver 4 has no current\ folder : a current\ folder left by Quiver 3 is ignored
                bool fullscreen = ShouldRunFullscreen();
                SetupQuiver4Launcher(path, fullscreen, null);

                return new ProcessStartInfo()
                {
                    FileName = launcherExe,
                    WorkingDirectory = path,
                    Arguments = fullscreen ? "--fullscreen" : ""
                };
            }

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

        private ProcessStartInfo StartGame(string gameExe, string arguments)
        {
            _batFile = FileTools.IsExtension(gameExe, ".bat") || FileTools.IsExtension(gameExe, ".cmd");
            _exename = _batFile ? "" : Path.GetFileNameWithoutExtension(gameExe);

            SimpleLogger.Instance.Info("[QuiverLauncher] Running " + gameExe + (arguments != null ? " " + arguments : ""));

            var psi = new ProcessStartInfo()
            {
                FileName = gameExe,
                WorkingDirectory = Path.GetDirectoryName(gameExe),
            };

            if (arguments != null)
                psi.Arguments = arguments;

            if (_batFile)
                psi.UseShellExecute = true;

            return psi;
        }

        /// <summary>
        /// Quiver Launcher 4 : "QuiverLauncher.exe --launch <app id>" prepares the game (own copy, port config, saves), starts it and waits for it.
        /// </summary>
        private ProcessStartInfo GenerateQuiver4Game(string rom, string launcherPath, string launcherExe)
        {
            string shortcutArgs;
            string target = RecompRouter.ResolveTarget(rom, out shortcutArgs);
            if (string.IsNullOrEmpty(target) || !Path.GetFileName(target).Equals(LauncherExe, StringComparison.InvariantCultureIgnoreCase))
                return null;

            string appId = GetLaunchArgument(shortcutArgs);
            if (string.IsNullOrEmpty(appId))
                return null;

            var library = Quiver4Library.Load(launcherPath);
            var gameExes = library.GetExecutables(appId);

            string gameExe = gameExes.FirstOrDefault();
            if (gameExe != null)
            {
                SetupGame(Path.GetDirectoryName(gameExe), gameExe);

                // Perfect Dark region executable is started directly, Quiver would start its own choice
                string regionExe = ApplyGameSpecificExecutable(gameExe);
                if (!regionExe.Equals(gameExe, StringComparison.InvariantCultureIgnoreCase))
                    return StartGame(regionExe, null);
            }
            else
                SimpleLogger.Instance.Warning("[QuiverLauncher] Game executable not found for " + appId + ", HOTKEY + START will not close the game.");

            SetupQuiver4Launcher(launcherPath, false, library.GetConsoles(appId));

            // Wait for the game, not for Quiver : it may stay hidden a while to send the saves
            _quiver4AppId = appId;
            _quiver4DataFolder = library.DataFolder;
            _gameExeNames = gameExes.Where(e => FileTools.IsExtension(e, ".exe")).Select(e => Path.GetFileNameWithoutExtension(e)).Distinct(StringComparer.InvariantCultureIgnoreCase).ToList();
            _exename = gameExe != null && FileTools.IsExtension(gameExe, ".exe") ? Path.GetFileNameWithoutExtension(gameExe) : "";

            SimpleLogger.Instance.Info("[QuiverLauncher] Running " + launcherExe + " " + LaunchArgument + " " + appId);

            return new ProcessStartInfo()
            {
                FileName = launcherExe,
                WorkingDirectory = launcherPath,
                Arguments = LaunchArgument + " \"" + appId + "\""
            };
        }

        #region configuration
        private static void SetupLauncher(string conf)
        {
            JObject jsonObj = LoadJson(conf);

            jsonObj["StartFullscreen"] = ShouldRunFullscreen();
            jsonObj["EnableGamepadInput"] = true;
            jsonObj["FirstStartup"] = false;

            // Closing the window must end the process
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

            // Only touch graphics.json for recomp runtime games (or if it already exists)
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

            if (!string.IsNullOrEmpty(_exename))
                mapping = PadToKey.AddOrUpdateKeyMapping(mapping, _exename, InputKey.hotkey | InputKey.start, "(%{CLOSE})");

            // Quiver 4 game : executables found for the game when its choice is not known
            foreach (var name in _gameExeNames)
                mapping = PadToKey.AddOrUpdateKeyMapping(mapping, name, InputKey.hotkey | InputKey.start, "(%{CLOSE})");

            // Launcher mode : games started from Quiver must also close with HOTKEY + START
            if (_launcherMode)
            {
                string launcherPath = AppConfig.GetFullPath("quiverlauncher");
                var exes = new List<string>();

                if (IsQuiver4(launcherPath))
                {
                    var library = Quiver4Library.Load(launcherPath);
                    foreach (var id in library.InstalledIds)
                        exes.AddRange(library.GetExecutables(id));
                }
                else
                {
                    string appsFolder = GetAppsFolder(launcherPath);
                    foreach (var app in LoadApps(launcherPath))
                        exes.Add(GetAppExecutable(app, appsFolder));
                }

                foreach (var exe in exes.Where(e => !string.IsNullOrEmpty(e) && FileTools.IsExtension(e, ".exe")))
                    mapping = PadToKey.AddOrUpdateKeyMapping(mapping, Path.GetFileNameWithoutExtension(exe), InputKey.hotkey | InputKey.start, "(%{CLOSE})");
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

            // Quiver 4 refused or failed to start the game : show its reason
            if (ret != 0 && _quiver4AppId != null)
            {
                string error = GetQuiver4LaunchError(_quiver4DataFolder, _quiver4AppId);
                if (error != null)
                {
                    SimpleLogger.Instance.Error("[QuiverLauncher] " + error);
                    SetCustomError("Quiver Launcher: " + error);
                    return ret;
                }
            }

            // Ports or Quiver itself (update) may restart : wait for any remaining instance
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

        public static bool IsQuiverGame(string rom)
        {
            string path = Program.AppConfig.GetFullPath("quiverlauncher");
            if (string.IsNullOrEmpty(path) || !File.Exists(Path.Combine(path, LauncherExe)))
                return false;

            string arguments;
            string target = RecompRouter.ResolveTarget(rom, out arguments);
            if (!string.IsNullOrEmpty(target) && Path.GetFileName(target).Equals(LauncherExe, StringComparison.InvariantCultureIgnoreCase))
                return true;

            string exe;
            return ResolveShortcut(rom, path, out exe, out arguments) == ShortcutKind.Managed;
        }

        private enum ShortcutKind { Unresolved, Managed, External }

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

                // RetroBat folder moved, or game moved to Quiver 4 apps folder : rebase the stored absolute path on the current apps folder
                string rebased = RebaseOnFolder(target, appsFolder);
                if (rebased == null && IsQuiver4(launcherPath))
                    rebased = RebaseOnFolder(target, Quiver4Library.Load(launcherPath).AppsFolder);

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

        private static bool IsManagedPath(string file, string launcherPath, string appsFolder)
        {
            var folders = new List<string>() { appsFolder };
            folders.AddRange(LoadApps(launcherPath).Select(a => a.GetInstallFolder(appsFolder)).Where(f => !string.IsNullOrEmpty(f)));

            if (IsQuiver4(launcherPath))
                folders.AddRange(Quiver4Library.Load(launcherPath).GetManagedFolders());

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

                // Quiver 4 : its library includes the Quiver 3 games it imported
                if (IsQuiver4(launcherPath))
                {
                    UpdateQuiver4Games(launcherPath);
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

        #region Quiver Launcher 4
        private const string LaunchArgument = "--launch";

        internal static bool IsQuiver4(string launcherPath)
        {
            if (string.IsNullOrEmpty(launcherPath))
                return false;

            if (File.Exists(Path.Combine(launcherPath, "portable.txt")))
                return true;

            try
            {
                string exe = Path.Combine(launcherPath, LauncherExe);
                return File.Exists(exe) && FileVersionInfo.GetVersionInfo(exe).FileMajorPart >= 4;
            }
            catch { return false; }
        }

        private static string GetQuiver4DataFolder(string launcherPath)
        {
            string data = Environment.GetEnvironmentVariable("QUIVER_DATA");
            if (!string.IsNullOrEmpty(data))
                return data;

            if (File.Exists(Path.Combine(launcherPath, "portable.txt")))
                return Path.Combine(launcherPath, "data");

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "com.quiverlauncher.app");
        }

        private static string GetLaunchArgument(string args)
        {
            if (string.IsNullOrEmpty(args))
                return null;

            // --launch <app id> [-- game arguments]
            var match = System.Text.RegularExpressions.Regex.Match(args, @"(?:^|\s)--launch\s+(""[^""]+""|\S+)");
            return match.Success ? match.Groups[1].Value.Trim('"') : null;
        }

        private static void SetupQuiver4Launcher(string launcherPath, bool fullscreen, IEnumerable<string> consoles)
        {
            string dataFolder = GetQuiver4DataFolder(launcherPath);
            string conf = Path.Combine(dataFolder, "settings.json");

            JObject settings = LoadJson(conf);
            bool changed = false;

            // Closing the window must end the process, otherwise RetroBat keeps waiting for a launcher hidden in the tray
            if (settings["closeToTray"] == null || settings["closeToTray"].Type != JTokenType.Boolean || (bool)settings["closeToTray"])
            {
                settings["closeToTray"] = false;
                changed = true;
            }

            // TV mode (controller layout) when started fullscreen, unless the user chose it in Quiver
            if (fullscreen && settings["tvMode"] == null)
            {
                settings["tvMode"] = "on";
                changed = true;
            }

            // Usage data disabled until the user decides in Quiver settings
            if (settings["telemetryNoticeSeen"] == null || settings["telemetryNoticeSeen"].Type != JTokenType.Boolean || !(bool)settings["telemetryNoticeSeen"])
            {
                settings["telemetryOff"] = true;
                settings["telemetryNoticeSeen"] = true;
                changed = true;
            }

            // Game copies : RetroBat rom folders where Quiver looks first for the original game a port needs
            if (AddCopyFolders(settings, consoles))
                changed = true;

            if (!changed)
                return;

            try { Directory.CreateDirectory(dataFolder); }
            catch { }

            SaveJson(conf, settings);
        }

        // Quiver catalog console ids, and the RetroBat systems whose rom folders hold their games
        private static readonly Dictionary<string, string[]> CopyFolderSystems = new Dictionary<string, string[]>()
        {
            { "nes", new[] { "nes", "fds" } },
            { "snes", new[] { "snes", "satellaview", "sufami" } },
            { "n64", new[] { "n64", "n64dd" } },
            { "gcn", new[] { "gamecube" } },
            { "wii", new[] { "wii" } },
            { "wiiu", new[] { "wiiu" } },
            { "switch", new[] { "switch" } },
            { "gb", new[] { "gb" } },
            { "gbc", new[] { "gbc" } },
            { "gba", new[] { "gba" } },
            { "vb", new[] { "virtualboy" } },
            { "nds", new[] { "nds" } },
            { "3ds", new[] { "3ds" } },
            { "ps1", new[] { "psx" } },
            { "ps2", new[] { "ps2" } },
            { "ps3", new[] { "ps3" } },
            { "ps4", new[] { "ps4" } },
            { "psp", new[] { "psp" } },
            { "vita", new[] { "psvita" } },
            { "og xbox", new[] { "xbox" } },
            { "x360", new[] { "xbox360" } },
            { "sms", new[] { "mastersystem" } },
            { "gg", new[] { "gamegear" } },
            { "gen", new[] { "megadrive" } },
            { "segacd", new[] { "megacd" } },
            { "32x", new[] { "sega32x" } },
            { "saturn", new[] { "saturn" } },
            { "dreamcast", new[] { "dreamcast" } },
            { "cdi", new[] { "cdi" } },
            { "3do", new[] { "3do" } },
            { "ami", new[] { "amiga500", "amiga1200", "amiga4000", "amigacd32", "amigacdtv" } },
            { "arcade", new[] { "mame", "fbneo", "cps1", "cps2", "cps3", "naomi", "naomi2", "model1", "model2", "model3" } },
        };

        // Files and folders of an empty RetroBat rom folder
        private static readonly string[] RomFolderExtras = { "_info.txt", "gamelist.xml", "images", "videos", "manuals", "media" };

        /// <summary>
        /// Adds the RetroBat rom folders holding games to Quiver "Game copies" folders (settings.copyFolders), for the given consoles or all of them.
        /// Folders added by the user are kept.
        /// </summary>
        private static bool AddCopyFolders(JObject settings, IEnumerable<string> consoles)
        {
            string romsPath = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "roms");
            if (!Directory.Exists(romsPath))
                return false;

            var copyFolders = settings["copyFolders"] as JObject ?? new JObject();
            bool changed = false;

            foreach (var console in (consoles ?? CopyFolderSystems.Keys).Distinct())
            {
                string[] systems;
                if (!CopyFolderSystems.TryGetValue(console, out systems))
                    continue;

                var list = copyFolders[console] as JArray ?? new JArray();

                foreach (var system in systems)
                {
                    string folder = Path.Combine(romsPath, system);
                    if (!HasGames(folder))
                        continue;

                    if (list.Any(f => SameFolder((string)f, folder)))
                        continue;

                    list.Add(folder);
                    changed = true;
                }

                if (list.Count > 0)
                    copyFolders[console] = list;
            }

            if (changed)
                settings["copyFolders"] = copyFolders;

            return changed;
        }

        private static bool SameFolder(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
                return false;

            if (string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.InvariantCultureIgnoreCase))
                return true;

            try { return string.Equals(PathHelper.ResolvePath(a).TrimEnd('\\'), PathHelper.ResolvePath(b).TrimEnd('\\'), StringComparison.InvariantCultureIgnoreCase); }
            catch { return false; }
        }

        private static bool HasGames(string folder)
        {
            try
            {
                return Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder)
                    .Any(e => !RomFolderExtras.Contains(Path.GetFileName(e), StringComparer.InvariantCultureIgnoreCase));
            }
            catch { return false; }
        }

        private static string GetQuiver4LaunchError(string dataFolder, string appId)
        {
            string logFile = Path.Combine(dataFolder ?? "", "quiver.log");
            if (!File.Exists(logFile))
                return null;

            try
            {
                string content;
                using (var fs = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var sr = new StreamReader(fs))
                    content = sr.ReadToEnd();

                string prefix = "shortcut: " + appId + ": ";
                string last = content.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault(l => l.Contains(prefix));
                if (last == null)
                    return null;

                string what = last.Substring(last.IndexOf(prefix) + prefix.Length).Trim();
                if (what.StartsWith("not started") || what.StartsWith("couldn't") || what.StartsWith("Quiver didn't"))
                    return what;
            }
            catch { }

            return null;
        }

        private static void UpdateQuiver4Games(string launcherPath)
        {
            var library = Quiver4Library.Load(launcherPath);

            var ids = library.InstalledIds.ToList();
            if (ids.Count == 0)
            {
                SimpleLogger.Instance.Error("[QuiverLauncher] No game in library.");
                return;
            }

            string romPath = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "roms", "recomp");
            if (!Directory.Exists(romPath))
                try { Directory.CreateDirectory(romPath); } catch { return; }

            string launcherExe = Path.Combine(launcherPath, LauncherExe);
            var gamelist = new RecompGamelist(romPath);

            foreach (var id in ids)
            {
                // Nothing to start : folder removed or not installed for Windows
                if (library.GetExecutables(id).Count == 0)
                    continue;

                string name = library.GetName(id);
                SimpleLogger.Instance.Info("[QuiverLauncher] Found: " + name);

                string romFile = CreateQuiver4Shortcut(id, name, launcherExe, romPath);
                if (romFile != null && !gamelist.IsComplete(romFile))
                    gamelist.Update(romFile, library.GetGameInfo(id, name));
            }

            gamelist.Save();
        }

        private static string CreateQuiver4Shortcut(string appId, string displayName, string launcherExe, string romPath)
        {
            string name = FileTools.CleanupName(displayName);
            string shortcutPath = Path.Combine(romPath, name + ".lnk");
            string m3uPath = Path.Combine(romPath, name + ".m3u");

            // Shortcut from a previous scan, or Quiver 3 shortcut still valid : keep it
            foreach (var existing in new string[] { shortcutPath, m3uPath }.Where(File.Exists))
            {
                string args;
                string target = RecompRouter.ResolveTarget(existing, out args);
                if (string.IsNullOrEmpty(target))
                    continue;

                if (Path.GetFileName(target).Equals(LauncherExe, StringComparison.InvariantCultureIgnoreCase))
                {
                    if (string.Equals(GetLaunchArgument(args), appId, StringComparison.InvariantCultureIgnoreCase))
                        return existing;
                }
                else if (File.Exists(target))
                    return existing;
            }

            // Broken .m3u replaced by the Quiver 4 shortcut
            if (File.Exists(m3uPath))
                try { File.Delete(m3uPath); } catch { }

            dynamic shell = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = launcherExe;
                shortcut.Arguments = LaunchArgument + " \"" + appId + "\"";
                shortcut.WorkingDirectory = Path.GetDirectoryName(launcherExe);
                shortcut.Save();

                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shortcut);
            }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[QuiverLauncher] Unable to create shortcut for " + displayName + ": " + ex.Message); }
            finally
            {
                if (shell != null)
                    System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
            }

            return File.Exists(shortcutPath) ? shortcutPath : null;
        }

        private class Quiver4Library
        {
            public string DataFolder { get; private set; }
            public string AppsFolder { get; private set; }

            private JArray _library = new JArray();
            private JObject _installs = new JObject();
            private JObject _catalog = new JObject();

            public static Quiver4Library Load(string launcherPath)
            {
                var ret = new Quiver4Library();
                ret.DataFolder = GetQuiver4DataFolder(launcherPath);
                ret.AppsFolder = Path.Combine(ret.DataFolder, "apps");

                // Apps folder chosen in Quiver (absolute path)
                string appsFolder = (string)LoadJson(Path.Combine(ret.DataFolder, "apps-folder.json"))["path"];
                if (!string.IsNullOrWhiteSpace(appsFolder) && Path.IsPathRooted(appsFolder))
                    ret.AppsFolder = appsFolder;

                try
                {
                    string libraryFile = Path.Combine(ret.DataFolder, "library.json");
                    if (File.Exists(libraryFile))
                        ret._library = JArray.Parse(File.ReadAllText(libraryFile));
                }
                catch (Exception ex) { SimpleLogger.Instance.Error("[QuiverLauncher] Unable to read library.json: " + ex.Message); }

                ret._installs = LoadJson(Path.Combine(ret.DataFolder, "installs.json"));
                ret._catalog = LoadJson(Path.Combine(ret.DataFolder, "catalog.json"));
                return ret;
            }

            /// <summary>
            /// Games of the library with an installation on this computer.
            /// </summary>
            public IEnumerable<string> InstalledIds
            {
                get
                {
                    return _library.OfType<JObject>()
                        .Where(i => i["removed"] == null || i["removed"].Type != JTokenType.Boolean || !(bool)i["removed"])
                        .Select(i => (string)i["id"])
                        .Where(id => !string.IsNullOrEmpty(id) && _installs[id] is JObject)
                        .Distinct();
                }
            }

            /// <summary>
            /// Original consoles of the game a port is based on (catalog ids), empty if unknown.
            /// </summary>
            public List<string> GetConsoles(string id)
            {
                var consoles = _catalog[id] is JObject ? _catalog[id]["consoles"] as JArray : null;
                return consoles == null ? new List<string>() : consoles.Select(c => (string)c).Where(c => !string.IsNullOrEmpty(c)).ToList();
            }

            public string GetName(string id)
            {
                var item = _library.OfType<JObject>().FirstOrDefault(i => (string)i["id"] == id);

                // Name chosen by the user, then local or custom app name, then catalog name
                var names = new string[]
                {
                    item == null ? null : (string)item.SelectToken("overrides.name"),
                    item == null ? null : (string)item.SelectToken("local.name"),
                    item == null ? null : (string)item.SelectToken("custom.name"),
                    _catalog[id] is JObject ? (string)_catalog[id]["name"] : null
                };

                return names.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? id;
            }

            public RecompGamelist.GameInfo GetGameInfo(string id, string name)
            {
                var item = _library.OfType<JObject>().FirstOrDefault(i => (string)i["id"] == id);

                var info = new RecompGamelist.GameInfo()
                {
                    Name = RecompGamelist.GetDisplayName(null, name, "Quiver"),
                    Cover = GetArtUrl(item == null ? null : (string)item.SelectToken("overrides.cover"))
                };

                var entry = _catalog[id] as JObject;
                if (entry == null)
                    return info;

                info.Desc = (string)entry["description"];

                var games = entry["games"] as JArray;
                if (games != null)
                    info.Family = games.OfType<JObject>().Select(g => (string)g["title"]).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));

                info.Name = RecompGamelist.GetDisplayName(info.Family, name, "Quiver");

                info.Cover = info.Cover ?? GetArtUrl((string)entry.SelectToken("libraryArt.capsule"));
                info.Hero = GetArtUrl((string)entry.SelectToken("libraryArt.hero")) ?? GetArtUrl((string)entry.SelectToken("libraryArt.header"));
                info.Logo = GetArtUrl((string)entry.SelectToken("libraryArt.logo"));
                return info;
            }

            private static string GetArtUrl(string url)
            {
                if (string.IsNullOrWhiteSpace(url))
                    return null;

                if (url.StartsWith("http://", StringComparison.InvariantCultureIgnoreCase) || url.StartsWith("https://", StringComparison.InvariantCultureIgnoreCase))
                    return url;

                return url.StartsWith("/") ? "https://quiverlauncher.com" + url : null;
            }

            public IEnumerable<string> GetManagedFolders()
            {
                var ret = new List<string>() { AppsFolder };

                foreach (var install in _installs.Properties().Select(p => p.Value).OfType<JObject>())
                {
                    string dir = GetInstallFolder(install);
                    if (!string.IsNullOrEmpty(dir))
                        ret.Add(dir);
                }

                return ret;
            }

            private string GetInstallFolder(JObject install)
            {
                string dir = (string)install["dir"];
                if (!string.IsNullOrWhiteSpace(dir))
                    return dir;

                string folder = (string)install["folder"];
                return string.IsNullOrWhiteSpace(folder) ? null : Path.Combine(AppsFolder, folder);
            }

            public List<string> GetExecutables(string id)
            {
                var ret = new List<string>();

                var install = _installs[id] as JObject;
                if (install == null)
                    return ret;

                string dir = GetInstallFolder(install);
                bool hasDir = !string.IsNullOrEmpty(dir) && Directory.Exists(dir);
                if (hasDir)
                    dir = Path.GetFullPath(dir).TrimEnd('\\', '/');

                // Executable chosen in Quiver launch options (relative to the game folder or absolute)
                string chosen = (string)install.SelectToken("launch.executable");
                if (!string.IsNullOrWhiteSpace(chosen) && (Path.IsPathRooted(chosen) || hasDir))
                    ret.Add(Path.IsPathRooted(chosen) ? chosen : Path.Combine(dir, chosen));

                // Program picked by the user or installed by a setup
                string program = (string)install["program"];
                if (!string.IsNullOrWhiteSpace(program))
                    ret.Add(program);

                ret = ret.Where(File.Exists).ToList();
                if (ret.Count > 0 || !hasDir)
                    return ret;

                var files = FindExecutableCandidates(dir, SearchOption.AllDirectories)
                    .OrderBy(f => Depth(f))
                    .ThenBy(f => f, StringComparer.InvariantCultureIgnoreCase)
                    .ToList();

                // Catalog patterns : "bin/Game.exe" matches the path in the game folder, "Game*.exe" the file name
                var patterns = install["executables"] as JArray;
                if (patterns != null)
                {
                    foreach (var pattern in patterns.Select(p => (string)p).Where(p => !string.IsNullOrWhiteSpace(p)))
                    {
                        string normalized = pattern.Replace('\\', '/');
                        bool withFolder = normalized.Contains('/');
                        var regex = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(normalized).Replace("\\*", ".*").Replace("\\?", ".") + "$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                        string match = files.FirstOrDefault(f => regex.IsMatch(withFolder ? f.Substring(dir.Length + 1).Replace('\\', '/') : Path.GetFileName(f)));
                        if (match != null)
                            return new List<string>() { match };
                    }
                }

                // Quiver's own choice is unknown : executables of the top-most folder containing some, most likely first
                var top = files.Where(f => FileTools.IsExtension(f, ".exe")).ToList();
                if (top.Count == 0)
                    return files;

                int depth = Depth(top[0]);
                string folderName = Letters(Path.GetFileName(dir));

                return top.Where(f => Depth(f) == depth)
                    .OrderBy(f => IsHelper(f))
                    .ThenBy(f => { string name = Letters(Path.GetFileNameWithoutExtension(f)); return name.Length >= 3 && (folderName.Contains(name) || name.Contains(folderName)) ? 0 : 1; })
                    .ThenBy(f => f, StringComparer.InvariantCultureIgnoreCase)
                    .ToList();
            }

            private static readonly string[] HelperWords = { "setup", "install", "unins", "update", "settings", "config", "crash", "handler", "helper", "tool", "server", "editor", "report", "debug", "patch", "benchmark", "extract" };

            private static bool IsHelper(string file)
            {
                string name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                return HelperWords.Any(w => name.Contains(w));
            }

            private static string Letters(string name)
            {
                return new string((name ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            }

            private static int Depth(string file)
            {
                return file.Count(c => c == '\\' || c == '/');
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