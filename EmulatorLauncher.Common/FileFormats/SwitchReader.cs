using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace EmulatorLauncher.Common.FileFormats
{
    /// <summary>
    /// Nintendo Switch title IDs (16 hex digits, e.g. 0100ABCDEF012000).
    /// .nsp / .nsz: ticket names in the PFS0 header (not encrypted), else "[0100...]" in the file name.
    /// .xci and .nca are encrypted: file name only.
    /// </summary>
    public static class SwitchReader
    {
        // Title id as written in file names: "[0100ABCDEF012000]"
        private static readonly Regex _titleIdRegex = new Regex(@"\[(0100[0-9A-Fa-f]{12})\]", RegexOptions.Compiled);

        /// <summary>Base game title ID of a game file (update and DLC IDs are converted to the base ID).</summary>
        public static GameInfo Read(string path)
        {
            ulong id;
            string source = null;

            if (TryGetTitleIdFromTickets(path, out id))
                source = "ticket";
            else if (TryGetTitleIdFromName(Path.GetFileName(path.TrimEnd('\\', '/')), out id))
                source = "file name";
            else
                return null;

            return new GameInfo() { TitleId = GetBaseTitleId(id).ToString("X16"), Source = source };
        }

        /// <summary>Base game of an update (+0x800) or a DLC (+0x1001...).</summary>
        public static ulong GetBaseTitleId(ulong id)
        {
            return id & ~0x1FFFUL;
        }

        public static bool TryParseTitleId(string hex, out ulong id)
        {
            return ulong.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id) && (id >> 48) == 0x0100;
        }

        public static bool TryGetTitleIdFromName(string fileName, out ulong id)
        {
            id = 0;
            var match = _titleIdRegex.Match(fileName ?? "");
            return match.Success && TryParseTitleId(match.Groups[1].Value, out id);
        }

        /// <summary>
        /// Title ID from the ticket names of a NSP / NSZ (rights id = title id + key generation).
        /// With several tickets (game + update / DLC in one file), the base game is preferred.
        /// </summary>
        public static bool TryGetTitleIdFromTickets(string file, out ulong id)
        {
            id = 0;

            string ext = Path.GetExtension(file).ToLowerInvariant();
            if ((ext != ".nsp" && ext != ".nsz") || !File.Exists(file))
                return false;

            var ids = new List<ulong>();
            foreach (string name in GetPfs0FileNames(file).Where(f => f.EndsWith(".tik", StringComparison.OrdinalIgnoreCase) && f.Length >= 16))
            {
                ulong ticketId;
                if (TryParseTitleId(name.Substring(0, 16), out ticketId))
                    ids.Add(ticketId);
            }

            if (ids.Count == 0)
                return false;

            id = ids.Any(i => (i & 0x1FFFUL) == 0) ? ids.First(i => (i & 0x1FFFUL) == 0) : ids[0];
            return true;
        }

        /// <summary>File names of a NSP / NSZ, read from its PFS0 header (not encrypted).</summary>
        public static List<string> GetPfs0FileNames(string file)
        {
            var ret = new List<string>();

            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new BinaryReader(stream))
                {
                    if (stream.Length < 16 || Encoding.ASCII.GetString(reader.ReadBytes(4)) != "PFS0")
                        return ret;

                    int count = reader.ReadInt32();
                    int stringTableSize = reader.ReadInt32();
                    reader.ReadInt32(); // reserved

                    if (count <= 0 || count > 1000 || stringTableSize <= 0 || stringTableSize > 0x100000)
                        return ret;

                    var nameOffsets = new int[count];
                    for (int i = 0; i < count; i++)
                    {
                        reader.ReadInt64(); // data offset
                        reader.ReadInt64(); // data size
                        nameOffsets[i] = reader.ReadInt32();
                        reader.ReadInt32(); // reserved
                    }

                    byte[] stringTable = reader.ReadBytes(stringTableSize);
                    foreach (int offset in nameOffsets)
                    {
                        if (offset < 0 || offset >= stringTable.Length)
                            continue;

                        int end = Array.IndexOf(stringTable, (byte)0, offset);
                        if (end < 0)
                            end = stringTable.Length;

                        ret.Add(Encoding.ASCII.GetString(stringTable, offset, end - offset));
                    }
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[GameInfo] Unable to read " + file + " : " + ex.Message);
            }

            return ret;
        }
    }
}
