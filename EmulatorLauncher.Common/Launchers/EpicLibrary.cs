using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.Common.Launchers.Epic;
using Microsoft.Win32;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace EmulatorLauncher.Common.Launchers
{
    public class EpicLibrary
    {
        const string GameLaunchUrl = @"com.epicgames.launcher://apps/{0}?action=launch&silent=true";

        public static string GetEpicGameExecutableName(Uri uri)
        {
            if (GetMetadataPath() == null && !IsNewLauncherInstalled)
                throw new ApplicationException("There is a problem: Epic Launcher is not installed");

            // URL is apps/<AppName> or apps/<Namespace>:<CatalogItemId>:<AppName>
            string urlPath = Uri.UnescapeDataString(uri.LocalPath);
            string appName = urlPath.Split(new char[] { '/', ':' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            string shorturl = Regex.Replace(urlPath, @"[^a-zA-Z0-9]", "");

            var manifests = GetInstalledManifests()
                .Where(m => !string.IsNullOrEmpty(m.AppName) && !string.IsNullOrEmpty(m.LaunchExecutable))
                .ToList();

            // Exact match on the application name
            var game = manifests.FirstOrDefault(m => m.AppName.Equals(appName, StringComparison.OrdinalIgnoreCase));

            // Else wider search, DLC manifests excluded (they are linked to the main game but are not the game)
            if (game == null)
            {
                game = manifests
                    .Where(m => string.IsNullOrEmpty(m.MainGameAppName) || m.MainGameAppName == m.AppName)
                    .FirstOrDefault(m => shorturl.EndsWith(Regex.Replace(m.AppName, @"[^a-zA-Z0-9]", ""), StringComparison.OrdinalIgnoreCase));
            }

            if (game != null)
                return Path.GetFileNameWithoutExtension(game.LaunchExecutable);

            // New launcher (Preview) : artifactId is the application name
            if (IsNewLauncherInstalled && !string.IsNullOrEmpty(appName))
            {
                var installation = GetNewLauncherInstallations().FirstOrDefault(i => i.ArtifactId.Equals(appName, StringComparison.OrdinalIgnoreCase));
                if (installation != null)
                {
                    // Unknown executable : the game process will be found by its window
                    if (string.IsNullOrEmpty(installation.LaunchExecutable))
                        return null;

                    return Path.GetFileNameWithoutExtension(installation.LaunchExecutable);
                }
            }

            throw new ApplicationException("There is a problem: The Game is not installed");
        }

        public static LauncherGameInfo[] GetInstalledGames()
        {
            var games = new List<LauncherGameInfo>();

            // Legacy launcher first : the new launcher (Preview) uninstalls it, so if present it is the one in use
            try { games.AddRange(GetLegacyInstalledGames()); }
            catch (Exception ex) { SimpleLogger.Instance.Error("[EpicLibrary] Legacy launcher : " + ex.Message, ex); }

            try
            {
                foreach (var game in GetNewLauncherInstalledGames())
                {
                    if (!games.Any(g => g.Id.Equals(game.Id, StringComparison.OrdinalIgnoreCase)))
                        games.Add(game);
                }
            }
            catch (Exception ex) { SimpleLogger.Instance.Error("[EpicLibrary] New launcher : " + ex.Message, ex); }

            return games.ToArray();
        }

        static LauncherGameInfo[] GetLegacyInstalledGames()
        {
            if (!IsInstalled)
                return new LauncherGameInfo[0];

            var appList = GetInstalledAppList();
            var manifests = GetInstalledManifests();

            if (appList == null || manifests == null)
                return new LauncherGameInfo[0];

            // Index manifests for O(1) lookup (a leftover *.item file can duplicate an AppName)
            var manifestDict = manifests
                .Where(m => !string.IsNullOrEmpty(m.AppName))
                .GroupBy(m => m.AppName)
                .ToDictionary(g => g.Key, g => g.First());

            var games = new ConcurrentBag<LauncherGameInfo>();

            Parallel.ForEach(appList, app =>
            {
                try
                {
                    if (app.AppName.StartsWith("UE_"))
                        return;

                    if (!manifestDict.TryGetValue(app.AppName, out var manifest))
                        return;

                    // Skip DLCs
                    if (!string.IsNullOrEmpty(manifest.MainGameAppName) && (manifest.AppName != manifest.MainGameAppName))
                        return;

                    // Skip Plugins
                    if (manifest.AppCategories?.Any(a => a == "plugins" || a == "plugins/engine") == true)
                        return;

                    var installLocation = manifest.InstallLocation ?? app.InstallLocation;
                    if (string.IsNullOrEmpty(installLocation))
                        return;

                    var fullInstallPath = Path.GetFullPath(installLocation);
                    var exePath = Path.Combine(fullInstallPath, manifest.LaunchExecutable);

                    var game = new LauncherGameInfo()
                    {
                        Id = app.AppName,
                        Name = manifest.DisplayName ?? Path.GetFileName(installLocation),
                        LauncherUrl = string.Format(GameLaunchUrl, manifest.AppName),
                        InstallDirectory = fullInstallPath,
                        ExecutableName = manifest.LaunchExecutable,
                        Launcher = GameLauncherType.Epic,
                        IconPath = File.Exists(exePath) ? exePath : null
                    };

                    games.Add(game);
                }
                catch
                {
                    // Ignore individual failures to keep the loop robust
                }
            });

            return games.ToArray();
        }


        static string AllUsersPath { get { return Path.Combine(Environment.ExpandEnvironmentVariables("%PROGRAMDATA%"), "Epic"); } }

        public static bool IsInstalled
        {
            get
            {
                return File.Exists(GetExecutablePath());
            }
        }

        static string GetExecutablePath()
        {
            var modSdkMetadataDir = Registry.GetValue("HKEY_CURRENT_USER\\Software\\Epic Games\\EOS", "ModSdkCommand", null);
            if (modSdkMetadataDir != null)
                return modSdkMetadataDir.ToString();

            return null;
        }

        static string GetMetadataPath()
        {
            var modSdkMetadataDir = Registry.GetValue("HKEY_CURRENT_USER\\Software\\Epic Games\\EOS", "ModSdkMetadataDir", null);
            if (modSdkMetadataDir != null)
                return modSdkMetadataDir.ToString();

            return null;
        }

        static List<LauncherInstalled.InstalledApp> GetInstalledAppList()
        {
            var installListPath = Path.Combine(AllUsersPath, "UnrealEngineLauncher", "LauncherInstalled.dat");
            if (!File.Exists(installListPath))
                return new List<LauncherInstalled.InstalledApp>();

            var list = JsonSerializer.DeserializeString<LauncherInstalled>(File.ReadAllText(installListPath));
            return list?.InstallationList ?? new List<LauncherInstalled.InstalledApp>();
        }

        static IEnumerable<EpicGame> GetInstalledManifests()
        {
            var installListPath = GetMetadataPath();
            if (Directory.Exists(installListPath))
            {
                foreach (var manFile in Directory.GetFiles(installListPath, "*.item"))
                {
                    EpicGame manifest = null;

                    try { manifest = JsonSerializer.DeserializeString<EpicGame>(File.ReadAllText(manFile)); }
                    catch { }

                    if (manifest != null)
                        yield return manifest;
                }
            }
        }

        #region New Epic Games Launcher (2026)
        // The new launcher replaces the *.item manifests by %LOCALAPPDATA%\com.epicgames.eglv2\installations.jsonl
        // and removes the old manifests folder when it migrates the legacy launcher.

        const string NewGameLaunchUrl = @"com.epicgames.launcher://apps/{0}%3A{1}%3A{2}?action=launch&silent=true";

        static string NewLauncherDataPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "com.epicgames.eglv2"); } }

        static bool IsNewLauncherInstalled
        {
            get
            {
                string file = Path.Combine(NewLauncherDataPath, "installations.jsonl");
                return File.Exists(file) || File.Exists(file + ".prev");
            }
        }

        static List<EpicInstallation> GetNewLauncherInstallations()
        {
            string file = Path.Combine(NewLauncherDataPath, "installations.jsonl");
            if (!File.Exists(file))
                file += ".prev";

            if (!File.Exists(file))
                return new List<EpicInstallation>();

            // The launcher may have the file open
            string content;
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs, Encoding.UTF8))
                content = sr.ReadToEnd();

            // Append-only log : the last record of an installation is its current state
            var installations = new Dictionary<string, EpicInstallation>();

            foreach (var line in content.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                EpicInstallation installation = null;

                try { installation = JsonSerializer.DeserializeString<EpicInstallation>(line); }
                catch { }

                // First line is a header without installationId
                if (installation != null && !string.IsNullOrEmpty(installation.InstallationId))
                    installations[installation.InstallationId] = installation;
            }

            // Skip uninstalled games and DLCs
            return installations.Values
                .Where(i => !i.Deleted && string.IsNullOrEmpty(i.ParentInstallationId) && !string.IsNullOrEmpty(i.ArtifactId))
                .ToList();
        }

        static List<LauncherGameInfo> GetNewLauncherInstalledGames()
        {
            var games = new List<LauncherGameInfo>();

            var installations = GetNewLauncherInstallations();
            if (installations.Count == 0)
                return games;

            // Game titles are only stored in the catalog cache
            DynamicJson catalog = null;
            string catalogFile = Path.Combine(NewLauncherDataPath, "cache", "prod", "catalog-cache.json");
            if (File.Exists(catalogFile))
            {
                try { catalog = DynamicJson.Load(catalogFile).GetObject("items"); }
                catch { }
            }

            foreach (var installation in installations)
            {
                try
                {
                    if (installation.ArtifactId.StartsWith("UE_"))
                        continue;

                    if (!string.IsNullOrEmpty(installation.Platform) && !installation.Platform.Equals("Windows", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (string.IsNullOrEmpty(installation.Dir) || !Directory.Exists(installation.Dir))
                        continue;

                    var installDir = Path.GetFullPath(installation.Dir);

                    string exePath = null;
                    if (!string.IsNullOrEmpty(installation.LaunchExecutable))
                        exePath = Path.GetFullPath(Path.Combine(installDir, installation.LaunchExecutable));

                    // Download running, paused or cancelled
                    if (installation.Complete == false && (exePath == null || !File.Exists(exePath)))
                        continue;

                    var item = catalog?.GetObject(installation.ItemId ?? "")?.GetObject("item");

                    // Skip Plugins
                    if (item != null && item.GetArray("categories").OfType<DynamicJson>().Any(c => c["path"] == "plugins" || c["path"] == "plugins/engine"))
                        continue;

                    string title = item?["title"];

                    games.Add(new LauncherGameInfo()
                    {
                        Id = installation.ArtifactId,
                        Name = string.IsNullOrEmpty(title) ? Path.GetFileName(installDir.TrimEnd('\\', '/')) : title,
                        LauncherUrl = string.IsNullOrEmpty(installation.Namespace) || string.IsNullOrEmpty(installation.ItemId) ?
                            string.Format(GameLaunchUrl, installation.ArtifactId) :
                            string.Format(NewGameLaunchUrl, installation.Namespace, installation.ItemId, installation.ArtifactId),
                        InstallDirectory = installDir,
                        ExecutableName = installation.LaunchExecutable,
                        Launcher = GameLauncherType.Epic,
                        IconPath = exePath != null && File.Exists(exePath) ? exePath : null
                    });
                }
                catch
                {
                    // Ignore individual failures to keep the loop robust
                }
            }

            return games;
        }
        #endregion
    }
}

namespace EmulatorLauncher.Common.Launchers.Epic
{
    [DataContract]
    public class LauncherInstalled
    {
        [DataContract]
        public class InstalledApp
        {
            [DataMember]
            public string InstallLocation { get; set; }
            [DataMember]
            public string AppName { get; set; }
            [DataMember]
            public long AppID { get; set; }
            [DataMember]
            public string AppVersion { get; set; }
        }

        [DataMember]
        public List<InstalledApp> InstallationList { get; set; }
    }

    [DataContract]
    public class EpicGame
    {
        [DataMember]
        public string AppName { get; set; } = "";

        [DataMember]
        public string CatalogNamespace { get; set; } = "";

        [DataMember]
        public string CatalogItemId { get; set; } = "";

        [DataMember]
        public string LaunchExecutable { get; set; }

        [DataMember]
        public string InstallLocation;

        [DataMember]
        public string MainGameCatalogNamespace = "";

        [DataMember]
        public string MainGameAppName = "";

        [DataMember]
        public string MainGameCatalogItemId = "";

        [DataMember]
        public string DisplayName;

        [DataMember]
        public List<string> AppCategories { get; set; }
    }

    // One line of installations.jsonl (new Epic Games Launcher, 2026)
    [DataContract]
    public class EpicInstallation
    {
        [DataMember(Name = "installationId")]
        public string InstallationId { get; set; }

        [DataMember(Name = "deleted")]
        public bool Deleted { get; set; }

        [DataMember(Name = "complete")]
        public bool? Complete { get; set; }

        [DataMember(Name = "dir")]
        public string Dir { get; set; }

        [DataMember(Name = "platform")]
        public string Platform { get; set; }

        [DataMember(Name = "namespace")]
        public string Namespace { get; set; }

        [DataMember(Name = "itemId")]
        public string ItemId { get; set; }

        [DataMember(Name = "artifactId")]
        public string ArtifactId { get; set; }

        [DataMember(Name = "launchExecutable")]
        public string LaunchExecutable { get; set; }

        [DataMember(Name = "parentInstallationId")]
        public string ParentInstallationId { get; set; }
    }
}
