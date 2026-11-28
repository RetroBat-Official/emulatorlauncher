using EmulatorLauncher.Common;
using EmulatorLauncher.Common.FileFormats;
using EmulatorLauncher.VPinballLauncher;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace EmulatorLauncher
{
    partial class Rpcs3Generator : Generator
    {
        private enum Ps3PackageKind { Game, Update, Dlc, Other }

        private class Ps3Package
        {
            public string Path;
            public Ps3PackageKind Kind;
            public string ContentId;
            public int DrmType;
            public string Version;
            public bool FromDisc;

            public string TitleId { get { return ContentId.Substring(7, 9); } }
            public string Name { get { return System.IO.Path.GetFileName(Path); } }
        }

        private List<Ps3Package> _ps3Packages = new List<Ps3Package>();
        private string _ps3PackagesFolder;

        private static readonly Regex ContentIdRegex = new Regex(@"^[A-Z0-9]{6}-[A-Z]{4}[0-9]{5}_[0-9]{2}-[A-Z0-9_]{16}$");
        private const string InstalledPackagesFile = "retrobat_packages.txt";

        /// <summary>
        /// Packages (.pkg) of a game folder: PSN game, updates and DLC. Packages carried by a disc (PS3_GAME, PS3_EXTRA) are left out.
        /// </summary>
        private void LoadFolderPackages(string folder)
        {
            _ps3Packages.Clear();
            _ps3PackagesFolder = null;

            try
            {
                foreach (string file in Directory.GetFiles(folder, "*.pkg", SearchOption.AllDirectories))
                {
                    string relative = file.Substring(folder.Length).ToUpperInvariant();
                    if (relative.Contains("\\PS3_GAME\\") || relative.Contains("\\PS3_EXTRA\\"))
                        continue;

                    var pkg = ReadPackage(file);
                    if (pkg == null)
                        SimpleLogger.Instance.Warning("[Generator] Not a PS3 package, skipped: " + file);
                    else
                        _ps3Packages.Add(pkg);
                }
            }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[Generator] Unable to list PS3 packages: " + ex.Message); }

            if (_ps3Packages.Count > 0)
                _ps3PackagesFolder = folder;
        }

        /// <summary>
        /// Install the packages of the game folder not yet installed, with a progress screen.
        /// </summary>
        private void InstallFolderPackages(string exe, string emulatorPath, string hdd0, string rom)
        {
            if (_ps3PackagesFolder == null)
                return;

            string gamesPath = Path.Combine(hdd0, "game");
            string exdata = Path.Combine(hdd0, "home", "00000001", "exdata");

            // Licenses are copied at every launch, a license added later is taken
            CopyLicenses(_ps3PackagesFolder, exdata);

            var pending = _ps3Packages.Where(p => !IsInstalled(p, gamesPath, null, null)).ToList();
            if (pending.Count == 0)
                return;

            // Without its license the game does not start
            var missing = pending
                .Where(p => (p.Kind == Ps3PackageKind.Game || p.Kind == Ps3PackageKind.Update) && (p.DrmType == 1 || p.DrmType == 2))
                .Select(p => p.ContentId + ".rap")
                .Where(rap => !File.Exists(Path.Combine(exdata, rap)))
                .Distinct()
                .ToList();

            if (missing.Count > 0)
                throw new ApplicationException("Missing PS3 license file: " + string.Join(", ", missing) + "\r\nPlace it in the game folder.");

            string lockFile = null;
            IsoFile mountedIso = null;

            try
            {
                // Disc game: updates the disc already has are skipped, and the packages it carries are installed first
                // (RPCS3 installs them at the first boot and refuses to boot if one is older than an installed update)
                string discRoot = null;
                if (FileTools.IsExtension(rom, ".iso"))
                {
                    mountedIso = IsoFile.MountIso(rom);
                    if (mountedIso != null)
                        discRoot = mountedIso.Drive.Name;
                    else
                        SimpleLogger.Instance.Warning("[Generator] Unable to mount " + rom + ", packages of the disc are not checked.");
                }
                else if (File.Exists(rom) && Path.GetFileName(rom).Equals("EBOOT.BIN", StringComparison.OrdinalIgnoreCase))
                    discRoot = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(rom)));

                string discSfo = discRoot == null ? null : Path.Combine(discRoot, "PS3_GAME", "PARAM.SFO");
                string discTitleId = discSfo != null && File.Exists(discSfo) ? GetSfoValue(discSfo, "TITLE_ID") : null;
                string discVersion = discTitleId != null ? GetSfoValue(discSfo, "APP_VER") : null;

                var packages = new List<Ps3Package>(_ps3Packages);

                if (!string.IsNullOrEmpty(discTitleId) && !string.IsNullOrEmpty(discVersion))
                {
                    string discLock = Path.Combine(gamesPath, "＄locks", discTitleId + "_v" + discVersion);
                    if (!File.Exists(discLock) && !File.Exists(Path.Combine(gamesPath, ".locks", discTitleId)))
                    {
                        var discPackages = GetDiscPackages(discRoot);
                        if (discPackages.Count > 0)
                        {
                            packages.AddRange(discPackages);
                            lockFile = discLock;
                        }
                    }
                }

                pending = packages
                    .Where(p => !IsInstalled(p, gamesPath, discTitleId, discVersion))
                    .OrderBy(p => (int)p.Kind)
                    .ThenBy(p => p.TitleId)
                    .ThenBy(p => VersionNumber(p.Version))
                    .ToList();

                if (pending.Count > 0)
                    InstallPackages(exe, emulatorPath, gamesPath, pending, discTitleId, discVersion);

                // RPCS3 does not install the disc packages again
                if (lockFile != null)
                {
                    FileTools.EnsureDirectoryExists(Path.GetDirectoryName(lockFile));
                    File.WriteAllBytes(lockFile, new byte[0]);
                }
            }
            finally
            {
                mountedIso?.Dispose();
            }
        }

        private void InstallPackages(string exe, string emulatorPath, string gamesPath, List<Ps3Package> pending, string discTitleId, string discVersion)
        {
            foreach (Process px in Process.GetProcessesByName("rpcs3"))
                try { px.Kill(); } catch { }

            using (var screen = ShowInstallScreen())
            {
                for (int i = 0; i < pending.Count; i++)
                {
                    var pkg = pending[i];

                    // An update installed with an earlier package of the list
                    if (pkg.Kind == Ps3PackageKind.Update && IsInstalled(pkg, gamesPath, discTitleId, discVersion))
                        continue;

                    if (screen != null)
                    {
                        screen.WarningText = "Installing PS3 packages, please wait...\r\n\r\n" + (i + 1) + " / " + pending.Count + "\r\n" + pkg.Name;
                        screen.Invalidate();
                        screen.Update();
                    }

                    SimpleLogger.Instance.Info("[Generator] Installing PS3 package " + pkg.Kind + " " + pkg.Version + ": " + pkg.Path);

                    // Disc packages are only checked through RPCS3 log
                    if (!InstallPackage(exe, emulatorPath, pkg) || (!pkg.FromDisc && !IsInstalled(pkg, gamesPath, null, null, true)))
                        throw new ApplicationException("Unable to install the PS3 package " + pkg.Name + ".\r\nSee the RPCS3 log for details.");

                    RecordInstalled(pkg, gamesPath);
                }
            }
        }

        private static bool InstallPackage(string exe, string emulatorPath, Ps3Package pkg)
        {
            string[] logFiles = { Path.Combine(emulatorPath, "log", "RPCS3.log"), Path.Combine(emulatorPath, "RPCS3.log") };
            foreach (string log in logFiles)
                try { if (File.Exists(log)) File.Delete(log); } catch { }

            var start = new ProcessStartInfo()
            {
                FileName = exe,
                WorkingDirectory = emulatorPath,
                Arguments = "--headless --installpkg " + StringExtensions.QuoteString(pkg.Path, true),
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using (var process = Process.Start(start))
            {
                while (!process.WaitForExit(50))
                    Application.DoEvents();
            }

            // Exit code is not reliable: RPCS3 log tells whether the package went in
            string logFile = logFiles.FirstOrDefault(File.Exists);
            if (logFile == null)
                return false;

            try
            {
                using (var stream = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line.Contains("Successfully installed ") && line.IndexOf(pkg.Name, StringComparison.OrdinalIgnoreCase) >= 0)
                            return true;
                    }
                }
            }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[Generator] Unable to read RPCS3 log: " + ex.Message); }

            return false;
        }

        /// <summary>
        /// Game: its EBOOT.BIN, update: the installed or disc version, others: the list written by RetroBat after install.
        /// </summary>
        private static bool IsInstalled(Ps3Package pkg, string gamesPath, string discTitleId, string discVersion, bool exactVersion = false)
        {
            string gamePath = Path.Combine(gamesPath, pkg.TitleId);

            switch (pkg.Kind)
            {
                case Ps3PackageKind.Game:
                    return File.Exists(Path.Combine(gamePath, "USRDIR", "EBOOT.BIN"));

                case Ps3PackageKind.Update:
                    string sfo = Path.Combine(gamePath, "PARAM.SFO");
                    string installed = File.Exists(sfo) ? GetSfoValue(sfo, "APP_VER") : null;
                    if (string.IsNullOrEmpty(installed) && pkg.TitleId == discTitleId)
                        installed = discVersion;

                    if (string.IsNullOrEmpty(installed))
                        return false;

                    return exactVersion ? VersionNumber(installed) == VersionNumber(pkg.Version) : VersionNumber(installed) >= VersionNumber(pkg.Version);

                default:
                    if (exactVersion)
                        return true;

                    string list = Path.Combine(gamePath, InstalledPackagesFile);
                    return File.Exists(list) && File.ReadAllLines(list).Any(l => l.Trim().Equals(pkg.ContentId + " " + pkg.Version, StringComparison.OrdinalIgnoreCase));
            }
        }

        private static void RecordInstalled(Ps3Package pkg, string gamesPath)
        {
            if (pkg.Kind == Ps3PackageKind.Game || pkg.Kind == Ps3PackageKind.Update)
                return;

            try
            {
                string gamePath = Path.Combine(gamesPath, pkg.TitleId);
                FileTools.EnsureDirectoryExists(gamePath);
                File.AppendAllText(Path.Combine(gamePath, InstalledPackagesFile), pkg.ContentId + " " + pkg.Version + "\r\n");
            }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[Generator] Unable to record installed package: " + ex.Message); }
        }

        /// <summary>
        /// Copy .rap and .edat files to exdata, where RPCS3 looks for them (lowercase extension).
        /// </summary>
        private static void CopyLicenses(string folder, string exdata)
        {
            try
            {
                var licenses = Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories)
                    .Where(f => FileTools.IsExtension(f, ".rap") || FileTools.IsExtension(f, ".edat"))
                    .ToList();

                if (licenses.Count == 0)
                    return;

                FileTools.EnsureDirectoryExists(exdata);

                foreach (string license in licenses)
                {
                    string target = Path.Combine(exdata, Path.GetFileNameWithoutExtension(license) + Path.GetExtension(license).ToLowerInvariant());
                    if (!File.Exists(target) || new FileInfo(target).Length != new FileInfo(license).Length)
                        File.Copy(license, target, true);
                }
            }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[Generator] Unable to copy PS3 licenses: " + ex.Message); }
        }

        /// <summary>
        /// Packages RPCS3 installs from a disc at its first boot.
        /// </summary>
        private static List<Ps3Package> GetDiscPackages(string discRoot)
        {
            var files = new List<string>();

            try
            {
                string insDir = Path.Combine(discRoot, "PS3_GAME", "INSDIR");
                if (Directory.Exists(insDir))
                    files.AddRange(Directory.GetFiles(insDir, "*.PKG"));

                string pkgDir = Path.Combine(discRoot, "PS3_GAME", "PKGDIR");
                if (Directory.Exists(pkgDir))
                    files.AddRange(Directory.GetDirectories(pkgDir, "PKG*").Select(d => Path.Combine(d, "INSTALL.PKG")).Where(File.Exists));

                string extraDir = Path.Combine(discRoot, "PS3_EXTRA");
                if (Directory.Exists(extraDir))
                    files.AddRange(Directory.GetDirectories(extraDir, "D*").Select(d => Path.Combine(d, "DATA000.PKG")).Where(File.Exists));
            }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[Generator] Unable to list disc packages: " + ex.Message); }

            var packages = new List<Ps3Package>();
            foreach (var pkg in files.Select(ReadPackage).Where(p => p != null))
            {
                pkg.FromDisc = true;
                packages.Add(pkg);
            }

            return packages;
        }

        /// <summary>
        /// Package type, content id, DRM and version from the unencrypted header.
        /// </summary>
        private static Ps3Package ReadPackage(string file)
        {
            try
            {
                byte[] header = new byte[4096];
                int length;
                using (var stream = File.OpenRead(file))
                    length = stream.Read(header, 0, header.Length);

                if (length < 0x54 || ReadUInt32(header, 0) != 0x7F504B47)
                    return null;

                string contentId = Encoding.ASCII.GetString(header, 0x30, 36).TrimEnd('\0');
                if (!ContentIdRegex.IsMatch(contentId))
                    return null;

                uint contentType = 0, flags = 0;
                int drmType = 0;
                string version = "00.00";

                long offset = ReadUInt32(header, 0x08);
                uint count = ReadUInt32(header, 0x0C);

                // Metadata packets: id, size, data
                for (uint i = 0; i < count && offset + 8 <= length; i++)
                {
                    uint id = ReadUInt32(header, (int)offset);
                    uint size = ReadUInt32(header, (int)offset + 4);
                    int data = (int)offset + 8;

                    if (data + Math.Min(size, 8) > length)
                        break;

                    if (id == 1) drmType = (int)ReadUInt32(header, data);
                    else if (id == 2) contentType = ReadUInt32(header, data);
                    else if (id == 3) flags = ReadUInt32(header, data);
                    else if (id == 8 && size == 8) version = header[data + 6].ToString("X2") + "." + header[data + 7].ToString("X2");

                    offset = data + size;
                }

                Ps3PackageKind kind;
                if ((flags & 0x10) != 0 && (contentType == 4 || contentType == 5))
                    kind = Ps3PackageKind.Update;
                else if (contentType == 5)
                    kind = Ps3PackageKind.Game;
                else if (contentType == 4)
                    kind = Ps3PackageKind.Dlc;
                else
                    kind = Ps3PackageKind.Other;

                return new Ps3Package() { Path = file, Kind = kind, ContentId = contentId, DrmType = drmType, Version = version };
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Generator] Unable to read PS3 package " + file + ": " + ex.Message);
                return null;
            }
        }

        private static uint ReadUInt32(byte[] data, int offset)
        {
            return (uint)(data[offset] << 24 | data[offset + 1] << 16 | data[offset + 2] << 8 | data[offset + 3]);
        }

        /// <summary>
        /// Value of a PARAM.SFO key (little endian file).
        /// </summary>
        private static string GetSfoValue(string file, string key)
        {
            try
            {
                byte[] sfo = File.ReadAllBytes(file);
                if (sfo.Length < 20 || BitConverter.ToUInt32(sfo, 0) != 0x46535000)
                    return null;

                int keyTable = BitConverter.ToInt32(sfo, 8);
                int dataTable = BitConverter.ToInt32(sfo, 12);
                int count = BitConverter.ToInt32(sfo, 16);

                for (int i = 0; i < count; i++)
                {
                    int entry = 20 + i * 16;
                    int keyOffset = keyTable + BitConverter.ToUInt16(sfo, entry);
                    int keyEnd = Array.IndexOf(sfo, (byte)0, keyOffset);
                    if (keyEnd < 0 || Encoding.ASCII.GetString(sfo, keyOffset, keyEnd - keyOffset) != key)
                        continue;

                    int dataLength = BitConverter.ToInt32(sfo, entry + 4);
                    int dataOffset = dataTable + BitConverter.ToInt32(sfo, entry + 12);
                    return Encoding.UTF8.GetString(sfo, dataOffset, dataLength).TrimEnd('\0').Trim();
                }
            }
            catch { }

            return null;
        }

        /// <summary>
        /// "01.05" -> 105
        /// </summary>
        private static int VersionNumber(string version)
        {
            int.TryParse((version ?? "").Replace(".", ""), out int value);
            return value;
        }

        private static LoadingForm ShowInstallScreen()
        {
            try
            {
                var frm = new LoadingForm
                {
                    TopMost = true,
                    Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 20)
                };

                var target = Program.TargetScreen;
                if (target != null)
                {
                    frm.StartPosition = FormStartPosition.Manual;
                    frm.Location = target.Bounds.Location;
                }

                frm.Show();
                Application.DoEvents();
                return frm;
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Generator] Unable to show install screen: " + ex.Message);
                return null;
            }
        }
    }
}
