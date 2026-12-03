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
    class RecompLauncherGenerator : Generator
    {
        private const string LauncherProcessName = "RecompLauncher";

        private string _exename;
        private bool _launcherMode = false;
        private QuiverLauncherGenerator _quiver;
        protected override bool UseGenericScreenPlacement { get { return true; } }

        public override ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            string path = AppConfig.GetFullPath("recomplauncher");
            string launcherExe = string.IsNullOrEmpty(path) ? null : Path.Combine(path, RecompRouter.RecompLauncherExe);

            if (launcherExe == null || !File.Exists(launcherExe))
                return DelegateToQuiver(system, emulator, core, rom, playersControllers, resolution);

            // A running launcher would take the command and rewrite library.json
            KillLauncher();
            SetupLauncher(path);

            if (!SystemConfig.getOptBoolean("recomplauncher_useLauncher"))
            {
                string gameId = RecompRouter.GetRecompLauncherGameId(rom);
                if (gameId == null)
                    return DelegateToQuiver(system, emulator, core, rom, playersControllers, resolution);

                string gameExe = GetGameExecutable(path, gameId);
                if (!string.IsNullOrEmpty(gameExe))
                    _exename = Path.GetFileNameWithoutExtension(gameExe);

                SimpleLogger.Instance.Info("[RecompLauncher] Running game " + gameId);

                // --play : no launcher window, the process stays open until the game closes
                return new ProcessStartInfo()
                {
                    FileName = launcherExe,
                    WorkingDirectory = path,
                    Arguments = "--play \"" + gameId + "\""
                };
            }

            _launcherMode = true;
            _exename = LauncherProcessName;

            return new ProcessStartInfo()
            {
                FileName = launcherExe,
                WorkingDirectory = path,
                Arguments = ShouldRunFullscreen() ? "--bigpicture" : "--desktop"
            };
        }

        /// <summary>
        /// Not a RecompLauncher game : Quiver generator handles Quiver games and falls back to ExeLauncher.
        /// </summary>
        private ProcessStartInfo DelegateToQuiver(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            SimpleLogger.Instance.Info("[RecompLauncher] Not a RecompLauncher game, using QuiverLauncher generator.");

            _quiver = new QuiverLauncherGenerator();
            var psi = _quiver.Generate(system, emulator, core, rom, playersControllers, resolution);

            DependsOnDesktopResolution = _quiver.DependsOnDesktopResolution;
            UseEsPadToKey = _quiver.UseEsPadToKey;

            return psi;
        }

        #region configuration
        internal static void SetupLauncher(string path)
        {
            // Portable mode : everything is stored in <path>\data
            string portableFile = Path.Combine(path, "portable.txt");
            if (!File.Exists(portableFile) && !File.Exists(Path.Combine(path, "portable")))
            {
                try { File.WriteAllText(portableFile, ""); }
                catch (Exception ex) { SimpleLogger.Instance.Warning("[RecompLauncher] Unable to create portable.txt: " + ex.Message); }
            }

            string libraryFile = GetLibraryFile(path);

            // First start : no setup wizard
            if (!File.Exists(libraryFile))
                CreateLibrary(path, libraryFile);

            JObject library = LoadJson(libraryFile);
            if (library == null)
                return;

            string before = library.ToString(Formatting.None);

            RebaseLibraryPaths(path, library);

            var settings = library["settings"] as JObject;
            if (settings != null)
            {
                // Closing the window must end the process, otherwise RetroBat keeps waiting for a launcher hidden in the tray
                settings["close_to_tray"] = false;
                settings["start_at_login"] = false;

                var asked = settings["data_asked"];
                if (asked == null || asked.Type != JTokenType.Boolean || !(bool)asked)
                {
                    settings["share_usage"] = false;
                    settings["share_stats"] = false;
                    settings["data_asked"] = true;
                }
            }

            if (library.ToString(Formatting.None) != before)
                SaveJson(libraryFile, library);
        }

        /// <summary>
        /// Minimal library.json : games in data\games, RetroBat roms folder searched for owned games, language follows Windows.
        /// </summary>
        private static void CreateLibrary(string path, string libraryFile)
        {
            var settings = new JObject();
            settings["library_dir"] = Path.Combine(path, "data", "games");
            settings["rom_dirs"] = new JArray(Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "roms"));
            settings["setup_done"] = true;
            settings["asked_location"] = true;

            var library = new JObject();
            library["format"] = 4;
            library["settings"] = settings;

            try { Directory.CreateDirectory(Path.GetDirectoryName(libraryFile)); }
            catch { return; }

            SaveJson(libraryFile, library);
        }

        /// <summary>
        /// RecompLauncher only remaps the drive letter : when the RetroBat folder moved, replace the old RetroBat folder by the new one in all paths.
        /// </summary>
        private static void RebaseLibraryPaths(string path, JObject library)
        {
            var settings = library["settings"] as JObject;
            string libraryDir = settings == null ? null : (string)settings["library_dir"];
            if (string.IsNullOrEmpty(libraryDir))
                return;

            string currentDir = Path.Combine(path, "data", "games");
            if (IsSamePath(libraryDir, currentDir))
                return;

            // Only the default portable library is rebased, a library chosen elsewhere by the user is kept
            string suffix = "\\data\\games";
            string oldLauncherPath = libraryDir.Replace('/', '\\').TrimEnd('\\');
            if (!oldLauncherPath.EndsWith(suffix, StringComparison.InvariantCultureIgnoreCase))
                return;

            oldLauncherPath = oldLauncherPath.Substring(0, oldLauncherPath.Length - suffix.Length);

            // Old RetroBat folder = old launcher folder without "emulators\recomplauncher"
            string oldRoot = oldLauncherPath;
            string newRoot = path.TrimEnd('\\');
            string retrobatPath = Program.AppConfig.GetFullPath("retrobat");

            if (!string.IsNullOrEmpty(retrobatPath) && newRoot.StartsWith(retrobatPath.TrimEnd('\\') + "\\", StringComparison.InvariantCultureIgnoreCase))
            {
                string relative = newRoot.Substring(retrobatPath.TrimEnd('\\').Length);
                if (oldLauncherPath.EndsWith(relative, StringComparison.InvariantCultureIgnoreCase))
                {
                    oldRoot = oldLauncherPath.Substring(0, oldLauncherPath.Length - relative.Length);
                    newRoot = retrobatPath.TrimEnd('\\');
                }
            }

            SimpleLogger.Instance.Info("[RecompLauncher] RetroBat folder moved, replacing " + oldRoot + " with " + newRoot + " in library.json");
            ReplacePathPrefix(library, oldRoot, newRoot);
        }

        private static void ReplacePathPrefix(JToken token, string oldRoot, string newRoot)
        {
            if (token.Type == JTokenType.String)
            {
                var value = (JValue)token;
                string s = (string)value.Value;

                if (s.Equals(oldRoot, StringComparison.InvariantCultureIgnoreCase))
                    value.Value = newRoot;
                else if (s.StartsWith(oldRoot + "\\", StringComparison.InvariantCultureIgnoreCase) || s.StartsWith(oldRoot + "/", StringComparison.InvariantCultureIgnoreCase))
                    value.Value = newRoot + s.Substring(oldRoot.Length);

                return;
            }

            foreach (var child in token.Children().ToList())
                ReplacePathPrefix(child is JProperty ? ((JProperty)child).Value : child, oldRoot, newRoot);
        }
        #endregion

        #region library
        private static string GetLibraryFile(string path)
        {
            return Path.Combine(path, "data", "library.json");
        }

        private static IEnumerable<KeyValuePair<string, JObject>> GetInstalledGames(JObject library)
        {
            var installed = library == null ? null : library["installed"] as JObject;
            if (installed == null)
                yield break;

            foreach (var game in installed.Properties())
            {
                var obj = game.Value as JObject;
                if (obj != null && !string.IsNullOrEmpty((string)obj["path"]))
                    yield return new KeyValuePair<string, JObject>(game.Name, obj);
            }
        }

        private static string GetGameExecutable(string path, string gameId)
        {
            var game = GetInstalledGames(LoadJson(GetLibraryFile(path))).FirstOrDefault(g => g.Key.Equals(gameId, StringComparison.InvariantCultureIgnoreCase));
            return GetGameExecutable(game.Value);
        }

        private static string GetGameExecutable(JObject game)
        {
            string exe = game == null ? null : (string)game["exe"];
            return string.IsNullOrEmpty(exe) ? null : Path.Combine((string)game["path"], exe);
        }

        /// <summary>
        /// Id of the RecompLauncher game containing this executable, null if it is not a RecompLauncher game.
        /// </summary>
        public static string FindGameByExecutable(string path, string exe)
        {
            JObject library = LoadJson(GetLibraryFile(path));
            if (library == null)
                return null;

            var games = GetInstalledGames(library).ToList();

            // Game folder stored in library.json
            foreach (var game in games)
            {
                if (RecompRouter.IsInFolder(exe, (string)game.Value["path"]))
                    return game.Key;
            }

            // RetroBat folder moved and library.json not rebased yet : match the game folder name inside the library folders
            var libraryFolders = new List<string>() { Path.Combine(path, "data", "games") };
            var settings = library["settings"] as JObject;
            if (settings != null)
            {
                libraryFolders.Add((string)settings["library_dir"]);

                var dirs = settings["library_dirs"] as JArray;
                if (dirs != null)
                    libraryFolders.AddRange(dirs.Where(d => d.Type == JTokenType.String).Select(d => (string)d));
            }

            foreach (var folder in libraryFolders.Where(f => !string.IsNullOrEmpty(f)))
            {
                if (!RecompRouter.IsInFolder(exe, folder))
                    continue;

                string gameFolder = Path.GetFullPath(exe).Substring(Path.GetFullPath(folder).TrimEnd('\\').Length + 1).Split('\\')[0];
                var game = games.FirstOrDefault(g => Path.GetFileName(((string)g.Value["path"]).TrimEnd('\\', '/')).Equals(gameFolder, StringComparison.InvariantCultureIgnoreCase));
                if (game.Value != null)
                    return game.Key;
            }

            return null;
        }

        private static bool IsSamePath(string a, string b)
        {
            try { return Path.GetFullPath(a).TrimEnd('\\').Equals(Path.GetFullPath(b).TrimEnd('\\'), StringComparison.InvariantCultureIgnoreCase); }
            catch { return false; }
        }

        /// <summary>
        /// Creates "&lt;name&gt; (RecompLauncher).m3u" in roms\recomp for each installed game.
        /// </summary>
        public static void UpdateRecompLauncherGames()
        {
            try
            {
                string path = Program.AppConfig.GetFullPath("recomplauncher");
                if (string.IsNullOrEmpty(path) || !File.Exists(Path.Combine(path, RecompRouter.RecompLauncherExe)))
                    return;

                // Rebase paths first if RetroBat was moved (library.json is rewritten by a running launcher)
                if (Process.GetProcessesByName(LauncherProcessName).Length == 0)
                    SetupLauncher(path);

                var games = GetInstalledGames(LoadJson(GetLibraryFile(path))).ToList();
                if (games.Count == 0)
                {
                    SimpleLogger.Instance.Info("[RecompLauncher] No game in library.");
                    return;
                }

                string romPath = RecompRouter.GetRomPath();
                if (romPath == null)
                    return;

                foreach (var game in games)
                {
                    string exe = GetGameExecutable(game.Value);
                    if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                        continue;

                    string name = (string)game.Value["name"];
                    if (string.IsNullOrWhiteSpace(name))
                        name = game.Key;

                    SimpleLogger.Instance.Info("[RecompLauncher] Found: " + name);
                    RecompRouter.WriteM3u(Path.Combine(romPath, FileTools.CleanupName(name.Trim()) + " (RecompLauncher).m3u"), exe);
                }
            }
            catch (Exception ex) { SimpleLogger.Instance.Error("[RecompLauncher] Library scan failed: " + ex.Message); }
        }
        #endregion

        #region process
        public override PadToKey SetupCustomPadToKeyMapping(PadToKey mapping)
        {
            if (_quiver != null)
                return _quiver.SetupCustomPadToKeyMapping(mapping);

            if (!string.IsNullOrEmpty(_exename))
                mapping = PadToKey.AddOrUpdateKeyMapping(mapping, _exename, InputKey.hotkey | InputKey.start, "(%{CLOSE})");

            // Launcher mode : games started from RecompLauncher must also close with HOTKEY + START
            if (_launcherMode)
            {
                string path = AppConfig.GetFullPath("recomplauncher");
                foreach (var game in GetInstalledGames(LoadJson(GetLibraryFile(path))))
                {
                    string exe = (string)game.Value["exe"];
                    if (!string.IsNullOrEmpty(exe) && FileTools.IsExtension(exe, ".exe"))
                        mapping = PadToKey.AddOrUpdateKeyMapping(mapping, Path.GetFileNameWithoutExtension(exe), InputKey.hotkey | InputKey.start, "(%{CLOSE})");
                }
            }

            return mapping;
        }

        public override int RunAndWait(ProcessStartInfo path)
        {
            if (_quiver != null)
            {
                int quiverRet = _quiver.RunAndWait(path);
                ExitCode = _quiver.ExitCode;
                return quiverRet;
            }

            int ret = base.RunAndWait(path);
            Thread.Sleep(500);

            // Launcher mode : the launcher may restart (update). Game mode : the game is started by a second launcher process
            if (!string.IsNullOrEmpty(_exename))
                QuiverLauncherGenerator.WaitForProcessName(_exename, 0);

            if (!_launcherMode)
                KillLauncher();

            return ret;
        }

        public override void Cleanup()
        {
            if (_quiver != null)
            {
                _quiver.Cleanup();
                return;
            }

            base.Cleanup();

            if (_launcherMode)
                KillLauncher();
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
                catch (Exception ex) { SimpleLogger.Instance.Warning("[RecompLauncher] Unable to kill launcher process: " + ex.Message); }
                finally { px.Dispose(); }
            }
        }
        #endregion

        #region json
        private static JObject LoadJson(string file)
        {
            if (!File.Exists(file))
                return null;

            try
            {
                // Keep dates as plain strings, Newtonsoft would rewrite them
                using (var reader = new JsonTextReader(new StringReader(File.ReadAllText(file))) { DateParseHandling = DateParseHandling.None })
                    return JObject.Load(reader);
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[RecompLauncher] Invalid json file " + file + ": " + ex.Message);
                return null;
            }
        }

        private static void SaveJson(string file, JObject jsonObj)
        {
            try { File.WriteAllText(file, jsonObj.ToString(Formatting.Indented)); }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[RecompLauncher] Unable to write " + file + ": " + ex.Message); }
        }
        #endregion
    }
}
