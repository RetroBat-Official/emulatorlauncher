using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using EmulatorLauncher.Common.Compression;

namespace EmulatorLauncher.Common.FileFormats
{
    /// <summary>
    /// PS Vita title ID (e.g. PCSE00000).
    /// .m3u: first line of the file, folder: sce_sys\param.sfo, .vpk/.zip: [ID] in file name, then sce_sys/param.sfo inside the package
    /// </summary>
    static class VitaReader
    {
        public static GameInfo Read(string rom)
        {
            string ext = Path.GetExtension(rom).ToLowerInvariant();
            string titleId = null;
            string name = null;
            string source = null;

            try
            {
                if (ext == ".m3u" && File.Exists(rom))
                {
                    titleId = File.ReadAllLines(rom)
                        .Select(l => l.Trim())
                        .FirstOrDefault(l => !string.IsNullOrEmpty(l) && !l.StartsWith("#"));
                    source = "m3u";
                }
                else if (Directory.Exists(rom))
                {
                    var sfo = SfoFile.FromFile(Path.Combine(rom, "sce_sys", "param.sfo"));
                    if (sfo != null)
                    {
                        titleId = sfo.TitleId;
                        name = sfo.Title;
                        source = "sfo";
                    }
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[WARNING] Unable to read title ID from '" + rom + "': " + ex.Message);
            }

            // Title ID between brackets in the file name, e.g. "Game [PCSE00000].vpk"
            if (string.IsNullOrEmpty(titleId))
            {
                var match = Regex.Match(Path.GetFileName(rom.TrimEnd('\\', '/')), @"\[([A-Za-z0-9]{9})\]");
                if (match.Success)
                {
                    titleId = match.Groups[1].Value;
                    source = "file name";
                }
            }

            // Last resort for packages: read sce_sys/param.sfo inside the archive
            if (string.IsNullOrEmpty(titleId) && (ext == ".vpk" || ext == ".zip") && File.Exists(rom))
            {
                var sfo = GetSfoFromArchive(rom);
                if (sfo != null)
                {
                    titleId = sfo.TitleId;
                    name = sfo.Title;
                    source = ext.TrimStart('.');
                }
            }

            if (string.IsNullOrEmpty(titleId))
                return null;

            return new GameInfo() { TitleId = titleId.Trim().ToUpperInvariant(), Name = name, Source = source };
        }

        private static SfoFile GetSfoFromArchive(string archive)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "retrobat_vita3k_sfo");

            try
            {
                using (var zip = Zip.Open(archive))
                {
                    if (zip == null)
                        return null;

                    // Shortest path = param.sfo of the game itself, not of an embedded content
                    var entry = zip.Entries
                        .Where(e => !e.IsDirectory && e.Filename.Replace('\\', '/').EndsWith("sce_sys/param.sfo", StringComparison.OrdinalIgnoreCase))
                        .OrderBy(e => e.Filename.Length)
                        .FirstOrDefault();

                    if (entry == null)
                        return null;

                    entry.Extract(tempDir);
                    return SfoFile.FromFile(Path.Combine(tempDir, entry.Filename.Replace('/', Path.DirectorySeparatorChar)));
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[WARNING] Unable to read param.sfo from '" + archive + "': " + ex.Message);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempDir))
                        Directory.Delete(tempDir, true);
                }
                catch { }
            }

            return null;
        }
    }
}
