using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using EmulatorLauncher.Common;

namespace retrobat_support
{
    // Finds the last emulator started by emulatorLauncher and adds its config files / logs written during that session
    static class LastLaunch
    {
        const int MaxFiles = 40;
        const int MaxDepth = 3;

        static readonly string[] Extensions = { ".ini", ".cfg", ".conf", ".toml", ".json", ".xml", ".yml", ".yaml", ".log", ".txt" };

        public static void AddEmulatorFiles(SupportFolder zip, string launcherLog, string retroarchPath)
        {
            try
            {
                string exe;
                DateTime sessionStart;
                if (!FindLastSession(launcherLog, out exe, out sessionStart))
                    return;

                string emulatorPath = Path.GetDirectoryName(exe);
                if (string.IsNullOrEmpty(emulatorPath) || !Directory.Exists(emulatorPath))
                    return;

                // RetroArch files are already in config\retroarch
                if (!string.IsNullOrEmpty(retroarchPath) && emulatorPath.StartsWith(retroarchPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    return;

                // Files written by the generator just before the launch, or by the emulator itself
                DateTime minDate = sessionStart.AddSeconds(-5);

                var files = new List<string>();
                CollectFiles(emulatorPath, 0, minDate, files);

                string folder = Path.Combine("emulator", Path.GetFileNameWithoutExtension(exe));
                foreach (var file in files.Take(MaxFiles))
                {
                    string relative = file.Substring(emulatorPath.Length).TrimStart('\\', '/');
                    zip.AddFile(file, Path.Combine(folder, Path.GetDirectoryName(relative)), Path.GetFileName(relative));
                }

                SimpleLogger.Instance.Info("[Support] Last emulator : " + exe + ", " + files.Count + " file(s)");
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Support] Unable to read the last launch : " + ex.Message);
            }
        }

        // emulatorLauncher.log : "[Startup] <command line> -system <system>" opens a game session, "[Running] <exe> <args>" starts the emulator
        static bool FindLastSession(string launcherLog, out string exe, out DateTime sessionStart)
        {
            exe = null;
            sessionStart = DateTime.MinValue;

            if (!File.Exists(launcherLog))
                return false;

            string[] lines;
            using (var fs = new FileStream(launcherLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(fs))
                lines = reader.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

            // Game launches only : ES also starts emulatorLauncher for tools (-updatestores at each ES start...)
            Predicate<string> isGameStart = l => l.Contains("[Startup] ") && l.Contains(" -system ");

            int running = Array.FindLastIndex(lines, l => l.Contains("[Running] "));
            if (running < 0)
                return false;

            // The last game stopped before starting an emulator (missing bios...) : older files are not relevant
            if (Array.FindLastIndex(lines, isGameStart) > running)
                return false;

            string command = lines[running].Substring(lines[running].IndexOf("[Running] ") + "[Running] ".Length).Trim();
            int exeEnd = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeEnd < 0)
                return false;

            exe = command.Substring(0, exeEnd + 4).Trim('"');

            int start = Array.FindLastIndex(lines, running, isGameStart);
            if (start < 0 || !TryGetDate(lines[start], out sessionStart))
                TryGetDate(lines[running], out sessionStart);

            return true;
        }

        // Log lines start with "yyyy-MM-dd HH:mm:ss.fff"
        static bool TryGetDate(string line, out DateTime date)
        {
            date = DateTime.MinValue;
            return line.Length >= 23 && DateTime.TryParseExact(line.Substring(0, 23), "yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        static void CollectFiles(string path, int depth, DateTime minDate, List<string> files)
        {
            if (files.Count >= MaxFiles)
                return;

            try
            {
                foreach (var file in Directory.GetFiles(path))
                {
                    if (!Extensions.Contains(Path.GetExtension(file).ToLowerInvariant()))
                        continue;

                    if (File.GetLastWriteTime(file) >= minDate)
                        files.Add(file);
                }

                if (depth < MaxDepth)
                {
                    foreach (var dir in Directory.GetDirectories(path))
                        CollectFiles(dir, depth + 1, minDate, files);
                }
            }
            catch { } // access denied, junctions...
        }
    }
}
