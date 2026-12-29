using System;
using System.IO;
using System.Text;

namespace EmulatorLauncher.Common.FileFormats
{
    /// <summary>
    /// Nintendo 3DS title ID (16 hex digits), as Azahar names the save states.
    /// .3ds / .cci: program ID of the first NCCH partition, .cxi / .app: NCCH program ID, .cia: title ID of the TMD,
    /// Azahar compressed files (.z3ds, .zcci, .zcxi, .zcia): "titleinfo" metadata. .3dsx / .elf have no title ID.
    /// </summary>
    static class N3dsReader
    {
        private const int MediaUnit = 0x200;

        public static GameInfo Read(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                string format;
                ulong id = ReadTitleId(fs, out format);
                if (id == 0)
                    return null;

                return new GameInfo() { TitleId = id.ToString("X16"), Source = format };
            }
        }

        private static ulong ReadTitleId(FileStream fs, out string format)
        {
            format = null;

            var header = ReadAt(fs, 0, 0x200);
            if (header == null)
                return 0;

            // Azahar compressed file: uncompressed header and metadata
            if (Encoding.ASCII.GetString(header, 0, 4) == "Z3DS")
            {
                format = "z3ds";
                return ReadZ3dsTitleId(fs, header);
            }

            string magic = Encoding.ASCII.GetString(header, 0x100, 4);

            // NCSD (.3ds, .cci): program ID of the first partition, like Azahar
            if (magic == "NCSD")
            {
                format = "ncsd";
                long ncchOffset = (long)BitConverter.ToUInt32(header, 0x120) * MediaUnit;
                var ncch = ReadAt(fs, ncchOffset, 0x200);
                if (ncch != null && Encoding.ASCII.GetString(ncch, 0x100, 4) == "NCCH")
                    return BitConverter.ToUInt64(ncch, 0x118);

                return 0;
            }

            // NCCH (.cxi, .app): header is never encrypted
            if (magic == "NCCH")
            {
                format = "ncch";
                return BitConverter.ToUInt64(header, 0x118);
            }

            // CIA: CIA header (0x2020 bytes) followed by the certificates, the ticket and the TMD
            if (BitConverter.ToUInt32(header, 0) == 0x2020)
            {
                format = "cia";
                return ReadCiaTitleId(fs, header);
            }

            return 0;
        }

        private static ulong ReadCiaTitleId(FileStream fs, byte[] header)
        {
            long certOffset = AlignUp(BitConverter.ToUInt32(header, 0x00));
            long ticketOffset = AlignUp(certOffset + BitConverter.ToUInt32(header, 0x08));
            long tmdOffset = AlignUp(ticketOffset + BitConverter.ToUInt32(header, 0x0C));

            var signature = ReadAt(fs, tmdOffset, 4);
            if (signature == null)
                return 0;

            // TMD body offset: signature type (4) + signature + padding (3dbrew)
            int bodyOffset;
            switch (ReadUInt32BE(signature, 0))
            {
                case 0x10000: // RSA-4096
                case 0x10003:
                    bodyOffset = 0x240;
                    break;
                case 0x10001: // RSA-2048 (used by retail titles)
                case 0x10004:
                    bodyOffset = 0x140;
                    break;
                case 0x10002: // ECDSA
                case 0x10005:
                    bodyOffset = 0x80;
                    break;
                default:
                    return 0;
            }

            // Title ID at 0x4C of the TMD body (big endian)
            var titleId = ReadAt(fs, tmdOffset + bodyOffset + 0x4C, 8);
            return titleId == null ? 0 : ReadUInt64BE(titleId, 0);
        }

        /// <summary>
        /// Z3DSFileHeader (0x20 bytes): magic, underlying magic, version, reserved, header_size (u16), metadata_size (u32)...
        /// Metadata at header_size: version (1), then items: type (u8, 0 = end), name length (u8), data length (u16), name, data.
        /// "titleinfo" item: title ID (u64) first. Bundled files have none.
        /// </summary>
        private static ulong ReadZ3dsTitleId(FileStream fs, byte[] header)
        {
            int headerSize = BitConverter.ToUInt16(header, 0x0A);
            int metadataSize = (int)BitConverter.ToUInt32(header, 0x0C);
            if (header[0x08] != 1 || headerSize < 0x20 || metadataSize <= 1 || metadataSize > 0x100000)
                return 0;

            var metadata = ReadAt(fs, headerSize, metadataSize);
            if (metadata == null || metadata[0] != 1)
                return 0;

            int pos = 1;
            while (pos + 4 <= metadata.Length)
            {
                int type = metadata[pos];
                int nameLength = metadata[pos + 1];
                int dataLength = BitConverter.ToUInt16(metadata, pos + 2);
                pos += 4;

                if (type == 0 || pos + nameLength + dataLength > metadata.Length)
                    break;

                string name = Encoding.ASCII.GetString(metadata, pos, nameLength);
                if (type == 1 && name == "titleinfo" && dataLength >= 8)
                    return BitConverter.ToUInt64(metadata, pos + nameLength);

                pos += nameLength + dataLength;
            }

            return 0;
        }

        private static long AlignUp(long value)
        {
            return (value + 0x3F) & ~0x3FL;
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
    }
}
