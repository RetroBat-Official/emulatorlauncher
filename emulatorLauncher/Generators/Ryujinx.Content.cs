using EmulatorLauncher.Common;
using EmulatorLauncher.Common.FileFormats;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace EmulatorLauncher
{
    partial class RyujinxGenerator : Generator
    {
        // Version as written in file names: "[v0]"
        private static readonly Regex _versionRegex = new Regex(@"\[v(\d+)\]", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Copy of updates.json / dlc.json while they are disabled for a launch
        private const string ContentBackupExtension = ".retrobat";
        private readonly List<string> _contentBackups = new List<string>();

        /// <summary>
        /// Updates and DLC of roms\switchupdates (also used by Eden and Citron) for the launched game.
        /// Ryujinx reads games\<id>\updates.json and dlc.json at each launch.
        /// ON (default): new files are added and enabled, existing entries are kept as the user set them.
        /// OFF: the selected update and the DLC are disabled for this launch only, Cleanup restores the files.
        /// </summary>
        private void ConfigureUpdatesAndDlc(string setupPath, ulong gameBase)
        {
            // No data folder: Ryujinx uses AppData, creating one would switch it to portable mode
            if (!Directory.Exists(setupPath))
                return;

            string gamesPath = Path.Combine(setupPath, "games");

            // Files left disabled by an interrupted launch
            RestoreContentBackups(gamesPath);

            // Title ID of the game unknown: nothing to add or disable
            if (gameBase == 0)
                return;

            try
            {
                string gameDataPath = Path.Combine(gamesPath, gameBase.ToString("x16"));

                if (SystemConfig["ryujinx_updates_dlc"] == "0")
                {
                    DisableUpdatesAndDlc(gameDataPath);
                    return;
                }

                string contentPath = Path.Combine(AppConfig.GetFullPath("roms"), "switchupdates");
                if (!Directory.Exists(contentPath))
                    return;

                var updates = new List<string>();
                var dlcs = new List<string>();

                // Ryujinx reads updates and DLC from NSP files only
                foreach (string file in Directory.EnumerateFiles(contentPath, "*.nsp", SearchOption.AllDirectories))
                {
                    // Title ID from the file name, else from the ticket of the NSP
                    ulong id;
                    if (!SwitchReader.TryGetTitleIdFromName(Path.GetFileName(file), out id) && !SwitchReader.TryGetTitleIdFromTickets(file, out id))
                        continue;

                    if (SwitchReader.GetBaseTitleId(id) != gameBase)
                        continue;

                    ulong type = id & 0x1FFFUL;
                    if (type == 0x800)
                        updates.Add(file);
                    else if (type > 0x1000)
                        dlcs.Add(file);
                }

                if (updates.Count == 0 && dlcs.Count == 0)
                    return;

                FileTools.TryCreateDirectory(gameDataPath);

                if (updates.Count > 0)
                    AddTitleUpdates(Path.Combine(gameDataPath, "updates.json"), updates);

                if (dlcs.Count > 0)
                    AddDownloadableContents(Path.Combine(gameDataPath, "dlc.json"), dlcs, gameBase);
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Generator] Ryujinx: unable to set updates and DLC: " + ex.Message);
            }
        }

        // Disables the selected update and the enabled DLC. Each file is read first, saved, then changed.
        private void DisableUpdatesAndDlc(string gameDataPath)
        {
            string updatesFile = Path.Combine(gameDataPath, "updates.json");
            if (File.Exists(updatesFile))
            {
                JObject json = JObject.Parse(File.ReadAllText(updatesFile));
                if (json["selected"] != null && !string.IsNullOrEmpty(json["selected"].ToString()))
                {
                    BackupContentFile(updatesFile);
                    json["selected"] = "";
                    File.WriteAllText(updatesFile, json.ToString(Formatting.Indented));
                    SimpleLogger.Instance.Info("[Generator] Ryujinx: update disabled for this launch");
                }
            }

            string dlcFile = Path.Combine(gameDataPath, "dlc.json");
            if (File.Exists(dlcFile))
            {
                JArray json = JArray.Parse(File.ReadAllText(dlcFile));
                var enabled = json.OfType<JObject>()
                    .SelectMany(c => (c["dlc_nca_list"] as JArray ?? new JArray()).OfType<JObject>())
                    .Where(n => n["is_enabled"] != null && n["is_enabled"].Type == JTokenType.Boolean && (bool)n["is_enabled"])
                    .ToList();

                if (enabled.Count > 0)
                {
                    BackupContentFile(dlcFile);
                    foreach (var nca in enabled)
                        nca["is_enabled"] = false;

                    File.WriteAllText(dlcFile, json.ToString(Formatting.Indented));
                    SimpleLogger.Instance.Info("[Generator] Ryujinx: " + enabled.Count + " DLC disabled for this launch");
                }
            }
        }

        private void BackupContentFile(string file)
        {
            string backup = file + ContentBackupExtension;
            File.Copy(file, backup, true);
            _contentBackups.Add(backup);
        }

        // Called from Cleanup: puts back the files disabled for this launch
        private void RestoreDisabledContent()
        {
            foreach (string backup in _contentBackups)
                if (File.Exists(backup))
                    RestoreContentBackup(backup);

            _contentBackups.Clear();
        }

        private static void RestoreContentBackups(string gamesPath)
        {
            if (!Directory.Exists(gamesPath))
                return;

            try
            {
                foreach (string backup in Directory.GetFiles(gamesPath, "*.json" + ContentBackupExtension, SearchOption.AllDirectories))
                    RestoreContentBackup(backup);
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Generator] Ryujinx: unable to look for updates and DLC backups: " + ex.Message);
            }
        }

        private static void RestoreContentBackup(string backup)
        {
            try
            {
                string file = backup.Substring(0, backup.Length - ContentBackupExtension.Length);
                File.Copy(backup, file, true);
                File.Delete(backup);
                SimpleLogger.Instance.Info("[Generator] Ryujinx: restored " + file);
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Generator] Ryujinx: unable to restore " + backup + ": " + ex.Message);
            }
        }

        // updates.json: { "selected": path, "paths": [ ... ] }. A new update is selected when none is, or when it is more recent.
        private static void AddTitleUpdates(string jsonPath, List<string> updates)
        {
            JObject json = File.Exists(jsonPath) ? JObject.Parse(File.ReadAllText(jsonPath)) : new JObject();

            var paths = json["paths"] as JArray ?? new JArray();
            string selected = json["selected"] == null ? "" : json["selected"].ToString();
            bool changed = false;

            foreach (string update in updates.OrderBy(u => GetVersion(u)))
            {
                if (paths.Any(p => string.Equals(p.ToString(), update, StringComparison.OrdinalIgnoreCase)))
                    continue;

                paths.Add(update);
                changed = true;

                if (string.IsNullOrEmpty(selected) || !File.Exists(selected) || GetVersion(update) > GetVersion(selected))
                    selected = update;

                SimpleLogger.Instance.Info("[Generator] Ryujinx: update added: " + update);
            }

            if (!changed)
                return;

            json["selected"] = selected;
            json["paths"] = paths;
            File.WriteAllText(jsonPath, json.ToString(Formatting.Indented));
        }

        // dlc.json: [ { "path": nsp, "dlc_nca_list": [ { "path": "/x.nca", "title_id": id, "is_enabled": true } ] } ]
        private static void AddDownloadableContents(string jsonPath, List<string> dlcs, ulong gameBase)
        {
            JArray json = File.Exists(jsonPath) ? JArray.Parse(File.ReadAllText(jsonPath)) : new JArray();
            bool changed = false;

            foreach (string dlc in dlcs)
            {
                if (json.Any(c => c["path"] != null && string.Equals(c["path"].ToString(), dlc, StringComparison.OrdinalIgnoreCase)))
                    continue;

                var files = SwitchReader.GetPfs0FileNames(dlc);

                // One content NCA (the .cnmt.nca is its metadata): a NSP bundling several DLC is skipped
                var ncas = files.Where(f => f.EndsWith(".nca", StringComparison.OrdinalIgnoreCase) && !f.EndsWith(".cnmt.nca", StringComparison.OrdinalIgnoreCase)).ToList();
                if (ncas.Count != 1)
                {
                    SimpleLogger.Instance.Info("[Generator] Ryujinx: DLC skipped (" + ncas.Count + " content files): " + dlc);
                    continue;
                }

                // Title id: from the ticket name (title id + key generation), else from the file name
                ulong id;
                var tickets = files.Where(f => f.EndsWith(".tik", StringComparison.OrdinalIgnoreCase)).ToList();
                if (tickets.Count != 1 || !SwitchReader.TryParseTitleId(tickets[0].Substring(0, Math.Min(16, tickets[0].Length)), out id) || (id & ~0x1FFFUL) != gameBase)
                    SwitchReader.TryGetTitleIdFromName(Path.GetFileName(dlc), out id);

                var nca = new JObject();
                nca["path"] = "/" + ncas[0];
                nca["title_id"] = id;
                nca["is_enabled"] = true;

                var container = new JObject();
                container["path"] = dlc;
                container["dlc_nca_list"] = new JArray(nca);

                json.Add(container);
                changed = true;

                SimpleLogger.Instance.Info("[Generator] Ryujinx: DLC added: " + dlc);
            }

            if (changed)
                File.WriteAllText(jsonPath, json.ToString(Formatting.Indented));
        }

        private static long GetVersion(string file)
        {
            long version;
            var match = _versionRegex.Match(Path.GetFileName(file) ?? "");
            return match.Success && long.TryParse(match.Groups[1].Value, out version) ? version : 0;
        }
    }
}