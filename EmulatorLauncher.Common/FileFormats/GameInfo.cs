using System;
using System.IO;
using System.Linq;

namespace EmulatorLauncher.Common.FileFormats
{
    /// <summary>
    /// Game identification read directly from the game file (title ID, internal name, region).
    /// </summary>
    public class GameInfo
    {
        public string TitleId { get; set; }
        public string Name { get; set; }
        public string Region { get; set; }

        /// <summary>Where the information comes from (container format or external tool).</summary>
        public string Source { get; set; }

        /// <summary>
        /// Reads game information from a game file (or folder for some systems). Returns null if not supported or not readable.
        /// </summary>
        public static GameInfo FromFile(string path, string system = null)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            try
            {
                // PS Vita: game folder, package or .m3u holding the title ID
                if (system == "psvita")
                    return VitaReader.Read(path);

                // Switch: ticket of NSP / NSZ files, else title ID in the file name
                if (system == "switch")
                    return SwitchReader.Read(path);

                if (!File.Exists(path))
                    return null;

                string ext = Path.GetExtension(path).ToLowerInvariant();

                // Playlist: use the first disc
                if (ext == ".m3u")
                {
                    var playlist = MultiDiskImageFile.FromFile(path);
                    string firstDisc = playlist == null ? null : playlist.Files.FirstOrDefault(File.Exists);
                    if (firstDisc == null || Path.GetExtension(firstDisc).ToLowerInvariant() == ".m3u")
                        return null;

                    return FromFile(firstDisc, system);
                }

                // Nintendo 3DS: NCSD / NCCH / CIA headers or Azahar compressed file metadata
                if (system == "3ds")
                    return N3dsReader.Read(path);

                // Dolphin game mod descriptor (Riivolution): use the base game
                if (ext == ".json")
                {
                    var json = DynamicJson.Load(path);
                    string baseFile = json["base-file"];
                    if (json["type"] != "dolphin-game-mod-descriptor" || string.IsNullOrEmpty(baseFile))
                        return null;

                    baseFile = Path.Combine(Path.GetDirectoryName(path), baseFile);
                    if (Path.GetExtension(baseFile).ToLowerInvariant() == ".json")
                        return null;

                    var info = FromFile(baseFile, system);
                    if (info != null)
                        info.Source = "json > " + info.Source;

                    return info;
                }

                if (NintendoDiscReader.Extensions.Contains(ext))
                    return NintendoDiscReader.Read(path, system);
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[GameInfo] Unable to read " + path + " : " + ex.Message);
            }

            return null;
        }

        /// <summary>
        /// Fallback using "DolphinTool header -i". The first existing tool path is used.
        /// </summary>
        public static GameInfo FromDolphinTool(string rom, params string[] dolphinToolPaths)
        {
            string dolphinTool = dolphinToolPaths == null ? null : dolphinToolPaths.FirstOrDefault(p => !string.IsNullOrEmpty(p) && File.Exists(p));
            if (dolphinTool == null || string.IsNullOrEmpty(rom))
                return null;

            try
            {
                var output = ProcessExtensions.RunWithOutput(dolphinTool, "header -i \"" + rom + "\"");
                if (string.IsNullOrEmpty(output))
                    return null;

                var info = new GameInfo() { Source = "DolphinTool" };

                foreach (string line in output.Split('\n'))
                {
                    int sep = line.IndexOf(':');
                    if (sep < 0)
                        continue;

                    string key = line.Substring(0, sep).Trim();
                    string value = line.Substring(sep + 1).Trim();

                    if (key.Equals("Internal Name", StringComparison.OrdinalIgnoreCase))
                        info.Name = value;
                    else if (key.Equals("Game ID", StringComparison.OrdinalIgnoreCase))
                        info.TitleId = value;
                }

                if (string.IsNullOrEmpty(info.TitleId))
                    return null;

                info.Region = NintendoDiscReader.GetRegionName(info.TitleId);
                return info;
            }
            catch
            {
                return null;
            }
        }

        public override string ToString()
        {
            string ret = TitleId;

            if (!string.IsNullOrEmpty(Name))
                ret += ", name: " + Name;

            if (!string.IsNullOrEmpty(Region))
                ret += ", region : " + Region;

            return ret + " [" + Source + "]";
        }
    }
}
