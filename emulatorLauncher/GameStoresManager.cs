
using EmulatorLauncher.Common;
using EmulatorLauncher.Common.Launchers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Documents;
using System.Windows.Forms;

namespace EmulatorLauncher
{
    class GameStoresManager
    {
        public static void UpdateGames()
        {
            if (!Program.SystemConfig.getOptBoolean("scanStore") 
                && !Program.SystemConfig.getOptBoolean("exodosScan")
                && !Program.SystemConfig.isOptSet("agsPath") 
                && !Program.SystemConfig.getOptBoolean("exowin3xScan")
                && !Program.SystemConfig.getOptBoolean("exowin9xScan") 
                && !Program.SystemConfig.getOptBoolean("n64_recompscan"))
            {
                SimpleLogger.Instance.Info("[ImportStore] Option to scan installed store games is disabled.");
                return;
            }

            if (Program.SystemConfig.getOptBoolean("n64_recompscan"))
            {
                QuiverLauncherGenerator.UpdateQuiverGames();
                RecompLauncherGenerator.UpdateRecompLauncherGames();
            }

            if (Program.SystemConfig.getOptBoolean("exodosScan") && Program.SystemConfig.isOptSet("exodosPath") && !string.IsNullOrEmpty(Program.SystemConfig["exodosPath"]))
            {
                exoDOSGenerator.UpdateDOSGames();
            }

            if (Program.SystemConfig.getOptBoolean("exowin3xScan") && Program.SystemConfig.isOptSet("exowin3xScan") && !string.IsNullOrEmpty(Program.SystemConfig["exowin3xPath"]))
            {
                exoDOSGenerator.UpdateWin3xGames();
            }

            if (Program.SystemConfig.getOptBoolean("exowin9xScan") && Program.SystemConfig.isOptSet("exowin9xScan") && !string.IsNullOrEmpty(Program.SystemConfig["exowin9xPath"]))
            {
                exoDOSGenerator.UpdateWin9xGames();
            }

            if (Program.SystemConfig.isOptSet("agsPath") && !string.IsNullOrEmpty(Program.SystemConfig["agsPath"]))
            {
                UaeGenerator.UpdateAGS(Program.SystemConfig["agsPath"]);
            }

            if (Program.SystemConfig.getOptBoolean("scanStore"))
            {
                string retrobatPath = Program.AppConfig.GetFullPath("retrobat");
                bool getUninstalled = Program.SystemConfig.getOptBoolean("scanStoreUninstalled");

                Parallel.Invoke(
                   () => ImportStore("amazon", AmazonLibrary.GetInstalledGames),
                   () => ImportStore("eagames", EaGamesLibrary.GetInstalledGames),
                   () => ImportStore("epic", EpicLibrary.GetInstalledGames),
                   () => ImportStore("gog", GogLibrary.GetInstalledGames),
                   () => ImportStore("steam", () => SteamLibrary.GetAllGames(retrobatPath, getUninstalled)));
            }
        }

        private static void ImportStore(string name, Func<LauncherGameInfo[]> getInstalledGames)
        {
            try
            {
                var roms = Program.AppConfig.GetFullPath("roms");

                var dir = Path.Combine(roms, name);
                Directory.CreateDirectory(dir);

                var files = new HashSet<string>(new[] { "*.url", "*.lnk" }.SelectMany(ext => Directory.GetFiles(dir, ext)));

                List<String> ignoreList = new List<String>();
                string ignoreListPath = Path.Combine(dir, name + "_ignore.txt");
                if (File.Exists(ignoreListPath))
                    ignoreList = File.ReadAllLines(ignoreListPath).ToList();

                dynamic shell = null;

                foreach (var game in getInstalledGames())
                {
                    try
                    {
                        Uri uri = new Uri(game.LauncherUrl);

                        string gameName = FileTools.CleanupName(game.Name);

                        string path = Path.Combine(dir, gameName + ".url");
                        if (uri.Scheme == "file")
                            path = Path.Combine(dir, gameName + ".lnk");

                        // If shortcut already exists, do not recreate it
                        if (files.Contains(path))
                        {
                            files.Remove(path);
                            continue;
                        }

                        // Remove ignored games
                        if (ignoreList.Contains(game.Id))
                        {
                            SimpleLogger.Instance.Info("[ImportStore] " + name + " app " + game.Id + " ignored.");
                            continue;
                        }

                        if (uri.Scheme == "file")
                        {
                            try
                            {
                                if (shell == null)
                                    shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));

                                dynamic shortcut = shell.CreateShortcut(Path.Combine(dir, gameName + ".lnk"));
                                shortcut.TargetPath = game.LauncherUrl;
                                shortcut.Arguments = game.Parameters;
                                shortcut.WorkingDirectory = game.InstallDirectory;

                                if (!string.IsNullOrEmpty(game.IconPath))
                                    shortcut.IconLocation = game.IconPath;

                                shortcut.Save();

                                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shortcut);
                                continue;
                            }
                            catch { }
                        }

                        if (!string.IsNullOrEmpty(game.IconPath))
                        {
                            var iconline = "IconFile=" + game.IconPath + "\r\n";
                            string content = "[InternetShortcut]\r\n" + $"URL={game.LauncherUrl}\r\n" + iconline + "IconIndex=0" ;
                            File.WriteAllText(path, content);
                            
                        }
                        else
                            File.WriteAllText(path, "[InternetShortcut]\r\nURL=" + game.LauncherUrl);
                    }
                    catch (Exception ex) { SimpleLogger.Instance.Error("[ImportStore] " + name + " : " + ex.Message, ex); }
                }

                if (shell != null)
                    System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);

                if (!Program.SystemConfig.getOptBoolean("storekeep"))
                {
                    foreach (var file in files)
                        FileTools.TryDeleteFile(file);
                }
            }

            catch (Exception ex) { SimpleLogger.Instance.Error("[ImportStore] " + name + " : " + ex.Message, ex); }
        }
    }
}
