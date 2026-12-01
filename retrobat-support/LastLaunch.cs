using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using EmulatorLauncher.Common;

namespace retrobat_support
{
    // Finds the last emulator started by emulatorLauncher and adds its config files / logs written during that session
    static class LastLaunch
    {
        const int MaxFiles = 40;
        const int MaxDepth = 3;

        static readonly string[] Extensions = { ".ini", ".cfg", ".conf", ".toml", ".json", ".xml", ".yml", ".yaml", ".log", ".txt" };

        public static void AddEmulatorFiles(SupportFolder zip, string launcherLog, string retroarchPath, string romsPath)
        {
            try
            {
                string exe;
                string arguments;
                DateTime sessionStart;
                if (!FindLastSession(launcherLog, out exe, out arguments, out sessionStart))
                    return;

                string emulatorPath = Path.GetDirectoryName(exe);
                if (string.IsNullOrEmpty(emulatorPath) || !Directory.Exists(emulatorPath))
                    return;

                // RetroArch files are already in config\retroarch
                if (IsUnder(emulatorPath, retroarchPath))
                    return;

                // Emulator folder, then folders given on the command line (ex : Ryujinx -r saves\switch\ryujinx\portable)
                var roots = new List<string> { emulatorPath };
                foreach (var dir in GetFolderArguments(arguments))
                {
                    if (!IsUnder(dir, romsPath) && !roots.Any(r => IsUnder(dir, r)))
                        roots.Add(dir);
                }

                // Files written by the generator just before the launch, or by the emulator itself
                DateTime minDate = sessionStart.AddSeconds(-5);
                string folder = Path.Combine("emulator", Path.GetFileNameWithoutExtension(exe));
                int count = 0;

                foreach (var root in roots)
                {
                    var files = new List<string>();
                    CollectFiles(root, 0, minDate, files);

                    string target = root == emulatorPath ? folder : Path.Combine(folder, "arguments", Path.GetFileName(root));
                    foreach (var file in files.Take(MaxFiles - count))
                    {
                        string relative = file.Substring(root.Length).TrimStart('\\', '/');
                        zip.AddFile(file, Path.Combine(target, Path.GetDirectoryName(relative)), Path.GetFileName(relative));
                        count++;
                    }
                }

                SimpleLogger.Instance.Info("[Support] Last emulator : " + exe + ", " + count + " file(s) from " + roots.Count + " folder(s)");
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Support] Unable to read the last launch : " + ex.Message);
            }
        }

        // emulatorLauncher.log : "[Startup] <command line> -system <system>" opens a game session, "[Running] <exe> <args>" starts the emulator
        static bool FindLastSession(string launcherLog, out string exe, out string arguments, out DateTime sessionStart)
        {
            exe = null;
            arguments = null;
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
            arguments = command.Substring(exeEnd + 4).TrimStart('"').Trim();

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

        // Quoted or plain arguments that are existing folders ("-r C:\...\portable", "--config=C:\...")
        static List<string> GetFolderArguments(string arguments)
        {
            var ret = new List<string>();
            if (string.IsNullOrEmpty(arguments))
                return ret;

            foreach (Match m in Regex.Matches(arguments, "\"([^\"]+)\"|(\\S+)"))
            {
                string value = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;

                int equal = value.IndexOf('=');
                if (equal > 0)
                    value = value.Substring(equal + 1).Trim('"');

                try
                {
                    if (value.Length < 3 || !Path.IsPathRooted(value) || !Directory.Exists(value))
                        continue;

                    string dir = Path.GetFullPath(value).TrimEnd('\\', '/');

                    // Never scan a whole drive
                    if (dir.Length > 3 && !ret.Contains(dir, StringComparer.OrdinalIgnoreCase))
                        ret.Add(dir);
                }
                catch { }
            }

            return ret;
        }

        static bool IsUnder(string path, string parent)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(parent))
                return false;

            path = path.TrimEnd('\\', '/');
            parent = parent.TrimEnd('\\', '/');

            return path.Equals(parent, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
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