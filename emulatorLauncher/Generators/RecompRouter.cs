using EmulatorLauncher.Common;
using System;
using System.IO;

namespace EmulatorLauncher
{
    /// <summary>
    /// Shared helpers for the recomp system : resolves .lnk / .m3u files and finds which launcher owns a game.
    /// </summary>
    static class RecompRouter
    {
        public const string RecompLauncherExe = "RecompLauncher.exe";

        /// <summary>
        /// Target of a .lnk or .m3u file, relative .m3u paths start from the .m3u folder.
        /// </summary>
        public static string ResolveTarget(string rom, out string arguments)
        {
            arguments = null;

            if (FileTools.IsExtension(rom, ".m3u"))
            {
                string target = FileTools.ReadFirstValidLine(rom);
                if (string.IsNullOrWhiteSpace(target))
                    return null;

                target = target.Trim().Trim('"');

                try
                {
                    if (!Path.IsPathRooted(target))
                        target = Path.Combine(Path.GetDirectoryName(rom), target);

                    return Path.GetFullPath(target);
                }
                catch { return null; }
            }

            if (!FileTools.IsExtension(rom, ".lnk"))
                return null;

            string lnkTarget = null;
            try { lnkTarget = FileTools.GetShortcutTargetwsh(rom); }
            catch { }

            if (string.IsNullOrEmpty(lnkTarget))
                lnkTarget = FileTools.GetShortcutTarget(rom);

            if (string.IsNullOrEmpty(lnkTarget))
                return null;

            string args = FileTools.GetShortcutArgswsh(rom);
            if (!string.IsNullOrWhiteSpace(args))
                arguments = args.Trim();

            return lnkTarget;
        }

        /// <summary>
        /// RecompLauncher game id for this rom, null if RecompLauncher is missing or does not own the game.
        /// </summary>
        public static string GetRecompLauncherGameId(string rom)
        {
            string launcherPath = Program.AppConfig.GetFullPath("recomplauncher");
            if (string.IsNullOrEmpty(launcherPath) || !File.Exists(Path.Combine(launcherPath, RecompLauncherExe)))
                return null;

            string arguments;
            string target = ResolveTarget(rom, out arguments);
            if (string.IsNullOrEmpty(target))
                return null;

            // Shortcut to the launcher itself : "--play <id>"
            if (Path.GetFileName(target).Equals(RecompLauncherExe, StringComparison.InvariantCultureIgnoreCase))
                return GetPlayArgument(arguments);

            return RecompLauncherGenerator.FindGameByExecutable(launcherPath, target);
        }

        /// <summary>
        /// roms\recomp folder, created if missing.
        /// </summary>
        public static string GetRomPath()
        {
            string romPath = Path.Combine(Program.AppConfig.GetFullPath("retrobat"), "roms", "recomp");
            if (!Directory.Exists(romPath))
                try { Directory.CreateDirectory(romPath); } catch { return null; }

            return romPath;
        }

        /// <summary>
        /// Writes a .m3u pointing to the game executable, relative when the game is inside RetroBat so the folder can be moved.
        /// An existing .m3u that still points to an executable, or a .m3u renamed by the user for the same executable, is kept.
        /// Returns the .m3u used for the game, null if it could not be written.
        /// </summary>
        public static string WriteM3u(string m3uPath, string exe)
        {
            if (File.Exists(m3uPath))
            {
                string arguments;
                string existing = ResolveTarget(m3uPath, out arguments);
                if (!string.IsNullOrEmpty(existing) && File.Exists(existing))
                    return m3uPath;
            }
            else
            {
                string renamed = FindM3u(Path.GetDirectoryName(m3uPath), exe);
                if (renamed != null)
                    return renamed;
            }

            string target = exe;
            string retrobatPath = Program.AppConfig.GetFullPath("retrobat");
            if (IsInFolder(exe, retrobatPath))
                target = FileTools.GetRelativePath(Path.GetDirectoryName(m3uPath).TrimEnd('\\') + "\\", exe);

            try
            {
                File.WriteAllText(m3uPath, target);
                return m3uPath;
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Recomp] Unable to write " + m3uPath + ": " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// .m3u of the folder pointing to this executable, whatever its name.
        /// </summary>
        private static string FindM3u(string folder, string exe)
        {
            try
            {
                string exePath = Path.GetFullPath(exe);

                foreach (var file in Directory.GetFiles(folder, "*.m3u"))
                {
                    string arguments;
                    string target = ResolveTarget(file, out arguments);
                    if (!string.IsNullOrEmpty(target) && target.Equals(exePath, StringComparison.InvariantCultureIgnoreCase))
                        return file;
                }
            }
            catch { }

            return null;
        }

        public static bool IsInFolder(string file, string folder)
        {
            if (string.IsNullOrEmpty(file) || string.IsNullOrEmpty(folder))
                return false;

            try { return Path.GetFullPath(file).StartsWith(Path.GetFullPath(folder).TrimEnd('\\') + "\\", StringComparison.InvariantCultureIgnoreCase); }
            catch { return false; }
        }

        private static string GetPlayArgument(string args)
        {
            if (string.IsNullOrEmpty(args))
                return null;

            var parts = args.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int index = Array.FindIndex(parts, p => p.Equals("--play", StringComparison.InvariantCultureIgnoreCase));
            if (index < 0 || index + 1 >= parts.Length)
                return null;

            return parts[index + 1].Trim('"');
        }
    }
}
