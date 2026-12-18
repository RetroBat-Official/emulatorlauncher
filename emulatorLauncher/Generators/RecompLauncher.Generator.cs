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
        public bool ForceLauncher { get; set; }

        public override ProcessStartInfo Generate(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution)
        {
            string path = AppConfig.GetFullPath("recomplauncher");
            string launcherExe = string.IsNullOrEmpty(path) ? null : Path.Combine(path, RecompRouter.RecompLauncherExe);
            bool useLauncher = ForceLauncher || SystemConfig.getOptBoolean("recomplauncher_useLauncher");

            if (launcherExe == null || !File.Exists(launcherExe))
                return DelegateToQuiver(system, emulator, core, rom, playersControllers, resolution, useLauncher);

            KillLauncher();
            SetupLauncher(path);

            string gameId = RecompRouter.GetRecompLauncherGameId(rom);

            // Not a RecompLauncher game : Quiver starts its own games and opens its own launcher
            if (gameId == null && (!useLauncher || QuiverLauncherGenerator.IsQuiverGame(rom)))
                return DelegateToQuiver(system, emulator, core, rom, playersControllers, resolution, useLauncher);

            if (!useLauncher)
            {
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

            // Launcher opened on the game's page
            string arguments = ShouldRunFullscreen() ? "--bigpicture" : "--desktop";
            if (gameId != null)
                arguments += " recomplauncher://game/" + gameId;

            return new ProcessStartInfo()
            {
                FileName = launcherExe,
                WorkingDirectory = path,
                Arguments = arguments
            };
        }

        /// <summary>
        /// Not a RecompLauncher game : Quiver generator handles Quiver games and falls back to ExeLauncher.
        /// </summary>
        private ProcessStartInfo DelegateToQuiver(string system, string emulator, string core, string rom, string playersControllers, ScreenResolution resolution, bool useLauncher)
        {
            SimpleLogger.Instance.Info("[RecompLauncher] Not a RecompLauncher game, using QuiverLauncher generator.");

            _quiver = new QuiverLauncherGenerator() { ForceLauncher = useLauncher };
            var psi = _quiver.Generate(system, emulator, core, rom, playersControllers, resolution);

            DependsOnDesktopResolution = _quiver.DependsOnDesktopResolution;
            UseEsPadToKey = _quiver.UseEsPadToKey;

            return psi;
        }

        #region configuration
        internal static void SetupLauncher(string path)
        {
            // Portable mode : everything is stored in \data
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
                // Closing the window must end the process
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

            // previous versions folder management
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

        public static string FindGameByExecutable(string path, string exe)
        {
            JObject library = LoadJson(GetLibraryFile(path));
            if (library == null)
                return null;

            var games = GetInstalledGames(library).ToList();

            foreach (var game in games)
            {
                if (RecompRouter.IsInFolder(exe, (string)game.Value["path"]))
                    return game.Key;
            }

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
        /// Creates m3u files in roms folder for each installed game.
        /// </summary>
        public static void UpdateRecompLauncherGames()
        {
            try
            {
                string path = Program.AppConfig.GetFullPath("recomplauncher");
                if (string.IsNullOrEmpty(path) || !File.Exists(Path.Combine(path, RecompRouter.RecompLauncherExe)))
                    return;

                // Rebase paths first if RetroBat was moved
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

                var gamelist = new RecompGamelist(romPath);
                Dictionary<string, JObject> catalog = null;

                foreach (var game in games)
                {
                    string exe = GetGameExecutable(game.Value);
                    if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                        continue;

                    string name = (string)game.Value["name"];
                    if (string.IsNullOrWhiteSpace(name))
                        name = game.Key;

                    SimpleLogger.Instance.Info("[RecompLauncher] Found: " + name);
                    string m3u = RecompRouter.WriteM3u(Path.Combine(romPath, FileTools.CleanupName(name.Trim()) + " (RecompLauncher).m3u"), exe);
                    if (m3u == null || gamelist.IsComplete(m3u))
                        continue;

                    // Catalog read only when a game needs it (large file)
                    if (catalog == null)
                        catalog = LoadCatalog(path);

                    JObject app;
                    catalog.TryGetValue(game.Key, out app);
                    gamelist.Update(m3u, GetGameInfo(path, name.Trim(), game.Value, app));
                }

                gamelist.Save();
            }
            catch (Exception ex) { SimpleLogger.Instance.Error("[RecompLauncher] Library scan failed: " + ex.Message); }
        }

        /// <summary>
        /// Games of the catalog (data\cache\pc-catalog.json), by id.
        /// </summary>
        private static Dictionary<string, JObject> LoadCatalog(string path)
        {
            var ret = new Dictionary<string, JObject>(StringComparer.InvariantCultureIgnoreCase);

            var catalog = LoadJson(Path.Combine(path, "data", "cache", "pc-catalog.json"));
            var apps = catalog == null ? null : catalog["apps"] as JArray;
            if (apps == null)
                return ret;

            foreach (var app in apps.OfType<JObject>())
            {
                string id = (string)app["id"];
                if (!string.IsNullOrEmpty(id) && !ret.ContainsKey(id))
                    ret[id] = app;
            }

            return ret;
        }

        private static RecompGamelist.GameInfo GetGameInfo(string path, string name, JObject installed, JObject app)
        {
            // Pictures picked by the player in RecompLauncher first
            var info = new RecompGamelist.GameInfo()
            {
                Name = RecompGamelist.GetDisplayName(app == null ? null : (string)app["game"], name, "RecompLauncher"),
                Cover = GetLocalArt(path, installed, "cover_file"),
                Hero = GetLocalArt(path, installed, "hero_file"),
                Logo = GetLocalArt(path, installed, "logo_file")
            };

            // Game added by its GitHub link : not in the catalog
            if (app == null)
                return info;

            info.Family = (string)app["game"];
            info.Cover = info.Cover ?? GetCatalogArt(app, "cover");
            info.Hero = info.Hero ?? GetCatalogArt(app, "hero");
            info.Logo = info.Logo ?? GetCatalogArt(app, "logo");

            // Recomp blurb, then the original game summary
            var about = app["about"] as JObject;
            info.Desc = string.Join("\n\n", new[] { (string)app["blurb"], about == null ? null : (string)about["summary"] }
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim()));

            if (about == null)
                return info;

            info.ReleaseDate = (string)about["released"];
            info.Developer = (string)about["developer"];
            info.Publisher = (string)about["publisher"];

            var genres = about["genres"] as JArray;
            if (genres != null)
                info.Genre = string.Join(" / ", genres.Select(g => (string)g).Where(g => !string.IsNullOrWhiteSpace(g)));

            var rating = about["rating"];
            if (rating != null && (rating.Type == JTokenType.Integer || rating.Type == JTokenType.Float))
                info.Rating = (double)rating;

            return info;
        }

        private static string GetLocalArt(string path, JObject installed, string key)
        {
            string file = (string)installed[key];
            if (string.IsNullOrWhiteSpace(file))
                return null;

            if (!Path.IsPathRooted(file))
                file = Path.Combine(path, "data", file);

            return File.Exists(file) ? file : null;
        }

        private static string GetCatalogArt(JObject app, string kind)
        {
            string avatar = (string)app["developer_avatar"];

            foreach (var key in new[] { "project_" + kind, kind })
            {
                string url = (string)app[key];
                if (string.IsNullOrWhiteSpace(url) || url == avatar)
                    continue;

                if (url.StartsWith("http://", StringComparison.InvariantCultureIgnoreCase) || url.StartsWith("https://", StringComparison.InvariantCultureIgnoreCase))
                    return url;

                return "https://recomplauncher.com/" + url.TrimStart('/');
            }

            return null;
        }
        #endregion

        #region process
        public override PadToKey SetupCustomPadToKeyMapping(PadToKey mapping)
        {
            if (_quiver != null)
                return _quiver.SetupCustomPadToKeyMapping(mapping);

            if (!string.IsNullOrEmpty(_exename))
                mapping = PadToKey.AddOrUpdateKeyMapping(mapping, _exename, InputKey.hotkey | InputKey.start, "(%{CLOSE})");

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

            int ret = _launcherMode ? base.RunAndWait(path) : RunGame(path);
            Thread.Sleep(500);

            if (!string.IsNullOrEmpty(_exename))
                QuiverLauncherGenerator.WaitForProcessName(_exename, 0);

            if (!_launcherMode)
                KillLauncher();

            return ret;
        }

        /// <summary>
        /// --play : the first launcher process waits up to 5 minutes for the game, even when the player closed the launcher window (no ROM chosen...).
        /// Until the game is seen, stop waiting when no other launcher process is running. Once the game runs, normal wait.
        /// </summary>
        private int RunGame(ProcessStartInfo path)
        {
            var process = StartEmulator(path);
            if (process == null)
                return ExitCode == ExitCodes.CustomError ? -1 : 0;

            var runTime = Stopwatch.StartNew();

            try
            {
                Job.Current.AddProcess(process);

                int idleSeconds = 0;
                while (!process.WaitForExit(1000))
                {
                    var state = GetPlayState(process.Id);
                    if (state == PlayState.GameRunning)
                    {
                        process.WaitForExit();
                        break;
                    }

                    idleSeconds = state == PlayState.LauncherRunning ? 0 : idleSeconds + 1;
                    if (idleSeconds < 3)
                        continue;

                    SimpleLogger.Instance.Info("[RecompLauncher] Launcher closed without running the game.");
                    try { process.Kill(); } catch { }
                    return 0;
                }

                return HandleExitCode(ReportExitCode(process, path), runTime.Elapsed, path);
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Error("[RecompLauncher] Error while waiting for the game : " + ex.Message, ex);
            }

            return -1;
        }

        private enum PlayState { Nothing, LauncherRunning, GameRunning }

        /// <summary>
        /// Is the game running, or a launcher process other than the one waiting (window, game setup) ?
        /// </summary>
        private PlayState GetPlayState(int waitingProcessId)
        {
            var state = PlayState.Nothing;

            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (!string.IsNullOrEmpty(_exename) && p.ProcessName.Equals(_exename, StringComparison.InvariantCultureIgnoreCase))
                        state = PlayState.GameRunning;
                    else if (state == PlayState.Nothing && p.Id != waitingProcessId && p.ProcessName.Equals(LauncherProcessName, StringComparison.InvariantCultureIgnoreCase))
                        state = PlayState.LauncherRunning;
                }
                catch { }
                finally { p.Dispose(); }
            }

            return state;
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
