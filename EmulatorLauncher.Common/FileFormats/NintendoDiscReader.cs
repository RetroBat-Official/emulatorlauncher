using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace EmulatorLauncher.Common.FileFormats
{
    /// <summary>
    /// Reads GameCube / Wii / Triforce game ID and internal name, like "DolphinTool header".
    /// Supported: iso, gcm, nkit.iso, ciso, gcz, rvz, wia, wbfs, tgc, wad.
    /// </summary>
    static class NintendoDiscReader
    {
        public static readonly string[] Extensions = new string[] { ".iso", ".gcm", ".ciso", ".gcz", ".rvz", ".wia", ".wbfs", ".tgc", ".wad" };

        private const uint WiiMagic = 0x5D1C9EA3;   // Disc header 0x18 (big endian)
        private const uint GcMagic = 0xC2339F3D;    // Disc header 0x1C (big endian)

        // Returns 'count' bytes of the disc image at 'offset', or null if not available
        private delegate byte[] DiscRead(long offset, int count);

        public static GameInfo Read(string path, string system)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (Path.GetExtension(path).ToLowerInvariant() == ".wad")
                    return ReadWad(fs);

                var magic = ReadAt(fs, 0, 4);
                if (magic == null)
                    return null;

                string format;
                bool canSeek; // false: only the disc header is available (compressed containers)
                var read = OpenContainer(fs, magic, out format, out canSeek);
                if (read == null)
                    return null;

                return ReadDisc(read, format, canSeek, system);
            }
        }

        #region Containers
        private static DiscRead OpenContainer(FileStream fs, byte[] magic, out string format, out bool canSeek)
        {
            string tag = Encoding.ASCII.GetString(magic);
            uint magicLE = BitConverter.ToUInt32(magic, 0);

            format = "iso";
            canSeek = false;

            // WIA / RVZ : uncompressed copy of the first 0x80 bytes of the disc (WIAHeader2.disc_header at 0x58)
            if (tag == "WIA\x01" || tag == "RVZ\x01")
            {
                format = tag == "RVZ\x01" ? "rvz" : "wia";
                var header = ReadAt(fs, 0x58, 0x80);
                return HeaderOnly(header);
            }

            // WBFS : copy of the disc header at the start of the first hd sector
            if (tag == "WBFS")
            {
                format = "wbfs";
                var shift = ReadAt(fs, 8, 1);
                if (shift == null || shift[0] < 9 || shift[0] > 31)
                    return null;

                return HeaderOnly(ReadAt(fs, 1L << shift[0], 0x100));
            }

            // TGC : GameCube disc after the TGC header (file offsets are relocated, so header only)
            if (magicLE == 0xA2380FAE)
            {
                format = "tgc";
                var size = ReadAt(fs, 8, 4);
                if (size == null)
                    return null;

                return HeaderOnly(ReadAt(fs, ReadUInt32BE(size, 0), 0x80));
            }

            // CISO : block map, data blocks start at 0x8000
            if (tag == "CISO")
            {
                format = "ciso";
                canSeek = true;
                return OpenCiso(fs);
            }

            // GCZ : zlib compressed blocks
            if (magicLE == 0xB10BC001)
            {
                format = "gcz";
                canSeek = true;
                return OpenGcz(fs);
            }

            // Plain disc image (iso, gcm, nkit.iso)
            canSeek = true;
            return (offset, count) => ReadAt(fs, offset, count);
        }

        private static DiscRead HeaderOnly(byte[] header)
        {
            if (header == null)
                return null;

            return (offset, count) =>
            {
                if (offset < 0 || offset + count > header.Length)
                    return null;

                var ret = new byte[count];
                Array.Copy(header, offset, ret, 0, count);
                return ret;
            };
        }

        private static DiscRead OpenCiso(FileStream fs)
        {
            const int cisoHeaderSize = 0x8000;

            var header = ReadAt(fs, 0, cisoHeaderSize);
            if (header == null)
                return null;

            int blockSize = (int)BitConverter.ToUInt32(header, 4);
            if (blockSize <= 0)
                return null;

            // Physical position of each used block
            var map = new int[cisoHeaderSize - 8];
            int used = 0;
            for (int i = 0; i < map.Length; i++)
                map[i] = header[8 + i] == 1 ? used++ : -1;

            return (offset, count) => ReadBlocks(offset, count, blockSize, block =>
            {
                if (block >= map.Length)
                    return null;

                if (map[block] < 0)
                    return new byte[blockSize]; // Unused block = zeroes

                return ReadAt(fs, cisoHeaderSize + (long)map[block] * blockSize, blockSize);
            });
        }

        private static DiscRead OpenGcz(FileStream fs)
        {
            const ulong uncompressedFlag = 1UL << 63;

            var header = ReadAt(fs, 0, 32);
            if (header == null)
                return null;

            ulong compressedSize = BitConverter.ToUInt64(header, 8);
            int blockSize = (int)BitConverter.ToUInt32(header, 24);
            int numBlocks = (int)BitConverter.ToUInt32(header, 28);
            if (blockSize <= 0 || numBlocks <= 0)
                return null;

            var pointers = ReadAt(fs, 32, numBlocks * 8);
            if (pointers == null)
                return null;

            long dataOffset = 32 + (long)numBlocks * 12; // header + block pointers (u64) + hashes (u32)

            int cachedBlock = -1;
            byte[] cache = null;

            return (offset, count) => ReadBlocks(offset, count, blockSize, block =>
            {
                if (block >= numBlocks)
                    return null;

                if (block == cachedBlock)
                    return cache;

                ulong ptr = BitConverter.ToUInt64(pointers, block * 8);
                ulong start = ptr & ~uncompressedFlag;
                ulong end = block + 1 < numBlocks ? BitConverter.ToUInt64(pointers, (block + 1) * 8) & ~uncompressedFlag : compressedSize;
                if (end < start)
                    return null;

                byte[] data;
                if ((ptr & uncompressedFlag) != 0)
                    data = ReadAt(fs, dataOffset + (long)start, blockSize);
                else
                {
                    var compressed = ReadAt(fs, dataOffset + (long)start, (int)(end - start));
                    data = compressed == null || compressed.Length < 2 ? null : Inflate(compressed, blockSize);
                }

                cachedBlock = block;
                cache = data;
                return data;
            });
        }

        // Reads a range of a block based image
        private static byte[] ReadBlocks(long offset, int count, int blockSize, Func<int, byte[]> getBlock)
        {
            var ret = new byte[count];
            int done = 0;

            while (done < count)
            {
                long pos = offset + done;
                var block = getBlock((int)(pos / blockSize));
                if (block == null)
                    return null;

                int inBlock = (int)(pos % blockSize);
                int len = Math.Min(count - done, block.Length - inBlock);
                if (len <= 0)
                    return null;

                Array.Copy(block, inBlock, ret, done, len);
                done += len;
            }

            return ret;
        }

        private static byte[] Inflate(byte[] zlibData, int maxSize)
        {
            // Skip the 2 bytes zlib header
            using (var ms = new MemoryStream(zlibData, 2, zlibData.Length - 2))
            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
            {
                var ret = new byte[maxSize];
                int total = 0;
                int read;
                while (total < maxSize && (read = ds.Read(ret, total, maxSize - total)) > 0)
                    total += read;

                if (total < maxSize)
                    Array.Resize(ref ret, total);

                return ret;
            }
        }
        #endregion

        #region Disc
        private static GameInfo ReadDisc(DiscRead read, string format, bool canSeek, string system)
        {
            var header = read(0, 0x80);
            if (header == null)
                return null;

            bool isWii = ReadUInt32BE(header, 0x18) == WiiMagic;
            bool isGc = ReadUInt32BE(header, 0x1C) == GcMagic;
            if (!isWii && !isGc)
                return null;

            string id = FilterGameId(header, 0, 6);
            string name = DecodeName(header, 0x20, 0x60, id[3] == 'J');

            if (isGc)
            {
                var bootId = canSeek ? ReadTriforceBootId(read) : null;
                if (bootId != null)
                {
                    id = GetTriforceGameId(bootId, header);
                    name = DecodeName(bootId, 0x80, 0x20, id[3] == 'J' || id[3] == 'W');
                }
                else if (!canSeek && system == "triforce")
                    return null; // boot.id can't be read in this format, let DolphinTool handle it
            }

            return new GameInfo() { TitleId = id, Name = name, Region = GetRegionName(id), Source = format };
        }

        // Triforce games store their ID in the boot.id file at the root of the disc
        private static byte[] ReadTriforceBootId(DiscRead read)
        {
            var fstInfo = read(0x424, 8);
            if (fstInfo == null)
                return null;

            uint fstOffset = ReadUInt32BE(fstInfo, 0);
            uint fstSize = ReadUInt32BE(fstInfo, 4);
            if (fstOffset == 0 || fstSize < 12 || fstSize > 0x1000000)
                return null;

            var fst = read(fstOffset, (int)fstSize);
            if (fst == null || fst[0] != 1)
                return null;

            uint entries = ReadUInt32BE(fst, 8);
            long namesOffset = (long)entries * 12;
            if (entries < 2 || namesOffset > fst.Length)
                return null;

            // Root entries only: skip the content of sub directories
            uint i = 1;
            while (i < entries)
            {
                int e = (int)i * 12;
                bool isDir = fst[e] != 0;
                uint nameOffset = ReadUInt32BE(fst, e) & 0xFFFFFF;

                if (isDir)
                {
                    uint next = ReadUInt32BE(fst, e + 8);
                    i = next > i ? next : i + 1;
                    continue;
                }

                if (ReadCString(fst, namesOffset + nameOffset).Equals("boot.id", StringComparison.OrdinalIgnoreCase))
                {
                    uint fileOffset = ReadUInt32BE(fst, e + 4);
                    uint fileSize = ReadUInt32BE(fst, e + 8);
                    if (fileSize < 0xA0)
                        return null;

                    var bootId = read(fileOffset, 0xA0);
                    return bootId != null && Encoding.ASCII.GetString(bootId, 0, 4) == "BTID" ? bootId : null;
                }

                i++;
            }

            return null;
        }

        // Same rule as Dolphin (VolumeDisc::GetGameID) : 'G' + 2 chars of boot.id game id + country + maker
        private static string GetTriforceGameId(byte[] bootId, byte[] header)
        {
            char country;
            switch (bootId[0x38])  // region_flags (little endian)
            {
                case 0x08: country = 'W'; break; // Asia
                case 0x0E: country = 'E'; break; // USA
                case 0x0C: country = 'P'; break; // Export
                default: country = 'J'; break;   // Japan
            }

            string maker;
            switch ((char)bootId[0x60]) // manufacturer
            {
                case 'S': // SEGA CORPORATION
                case 'H': // Hitmaker co,ltd
                    maker = "6E";
                    break;
                case 'N': // NAMCO CORPORATION
                    maker = "82";
                    break;
                default:
                    maker = Encoding.ASCII.GetString(header, 4, 2);
                    break;
            }

            var id = new byte[6];
            id[0] = (byte)'G';
            id[1] = bootId[0x32];
            id[2] = bootId[0x33];
            id[3] = (byte)country;
            id[4] = (byte)maker[0];
            id[5] = (byte)maker[1];

            return FilterGameId(id, 0, 6);
        }
        #endregion

        #region Wad
        // Wii channels : game ID comes from the TMD (title ID + group ID)
        private static GameInfo ReadWad(FileStream fs)
        {
            var header = ReadAt(fs, 0, 0x20);
            if (header == null || ReadUInt32BE(header, 0) != 0x20)
                return null;

            long certOffset = AlignUp(ReadUInt32BE(header, 0x00));
            long ticketOffset = certOffset + AlignUp(ReadUInt32BE(header, 0x08));
            long tmdOffset = ticketOffset + AlignUp(ReadUInt32BE(header, 0x10));

            var tmd = ReadAt(fs, tmdOffset, 0x1A0);
            if (tmd == null)
                return null;

            var raw = new byte[6];
            Array.Copy(tmd, 0x18C + 4, raw, 0, 4); // title_id (low part)
            Array.Copy(tmd, 0x198, raw, 4, 2);     // group_id

            string id = raw.All(b => IsAlnum((char)b))
                ? Encoding.ASCII.GetString(raw)
                : ReadUInt64BE(tmd, 0x18C).ToString("x16");

            return new GameInfo() { TitleId = id, Name = "", Region = GetRegionName(id), Source = "wad" };
        }

        private static long AlignUp(uint value)
        {
            return ((long)value + 0x3F) & ~0x3FL;
        }
        #endregion

        #region Helpers
        // Same mapping as the previous EmulatorLauncher code
        public static string GetRegionName(string gameId)
        {
            if (string.IsNullOrEmpty(gameId) || gameId.Length < 4)
                return null;

            switch (gameId[3])
            {
                case 'E':
                    return "USA";
                case 'P':
                case 'D':
                case 'F':
                case 'I':
                case 'S':
                case 'R':
                    return "EUR";
                case 'J':
                case 'K':
                case 'T':
                case 'A':
                    return "JAP";
            }

            return null;
        }

        // Non alphanumeric characters are replaced with '-' (Dolphin FilterGameID)
        private static string FilterGameId(byte[] data, int offset, int length)
        {
            var sb = new StringBuilder(length);
            for (int i = 0; i < length; i++)
            {
                char c = (char)data[offset + i];
                sb.Append(IsAlnum(c) ? c : '-');
            }

            return sb.ToString();
        }

        private static bool IsAlnum(char c)
        {
            return (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
        }

        // Shift-JIS for Japanese games, Windows-1252 otherwise (like Dolphin)
        private static string DecodeName(byte[] data, int offset, int length, bool japanese)
        {
            int len = 0;
            while (len < length && data[offset + len] != 0)
                len++;

            Encoding encoding;
            try { encoding = Encoding.GetEncoding(japanese ? 932 : 1252); }
            catch { encoding = Encoding.Default; }

            return encoding.GetString(data, offset, len).Trim();
        }

        private static string ReadCString(byte[] data, long offset)
        {
            if (offset < 0 || offset >= data.Length)
                return string.Empty;

            int end = (int)offset;
            while (end < data.Length && data[end] != 0)
                end++;

            return Encoding.ASCII.GetString(data, (int)offset, end - (int)offset);
        }

        private static byte[] ReadAt(FileStream fs, long offset, int count)
        {
            if (offset < 0 || count <= 0 || offset + count > fs.Length)
                return null;

            var buffer = new byte[count];
            fs.Seek(offset, SeekOrigin.Begin);

            int total = 0;
            int read;
            while (total < count && (read = fs.Read(buffer, total, count - total)) > 0)
                total += read;

            return total == count ? buffer : null;
        }

        private static uint ReadUInt32BE(byte[] data, int offset)
        {
            return (uint)(data[offset] << 24 | data[offset + 1] << 16 | data[offset + 2] << 8 | data[offset + 3]);
        }

        private static ulong ReadUInt64BE(byte[] data, int offset)
        {
            return ((ulong)ReadUInt32BE(data, offset) << 32) | ReadUInt32BE(data, offset + 4);
        }
        #endregion
    }
}
