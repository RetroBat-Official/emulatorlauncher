using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EmulatorLauncher.Common.FileFormats
{
    /// <summary>
    /// PARAM.SFO reader (PSP, PS3, PS Vita, PS4): TITLE_ID, TITLE, APP_VER...
    /// </summary>
    public class SfoFile
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

        public string TitleId { get { return this["TITLE_ID"]; } }
        public string Title { get { return this["TITLE"]; } }

        /// <summary>Value of a key, null if missing. Integer values are returned as decimal strings.</summary>
        public string this[string key]
        {
            get
            {
                string value;
                return key != null && _values.TryGetValue(key, out value) ? value : null;
            }
        }

        public static SfoFile FromFile(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return null;

                return FromBytes(File.ReadAllBytes(path));
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Header: magic "\0PSF", version, key table offset, data table offset, entry count (little endian)
        /// Entry (16 bytes): key offset (u16), format (u16), data length (u32), data max length (u32), data offset (u32)
        /// </summary>
        public static SfoFile FromBytes(byte[] data)
        {
            if (data == null || data.Length < 0x14 || BitConverter.ToUInt32(data, 0) != 0x46535000)
                return null;

            int keyTable = BitConverter.ToInt32(data, 0x08);
            int dataTable = BitConverter.ToInt32(data, 0x0C);
            int count = BitConverter.ToInt32(data, 0x10);

            var ret = new SfoFile();

            for (int i = 0; i < count; i++)
            {
                int entry = 0x14 + i * 0x10;
                if (entry + 0x10 > data.Length)
                    break;

                int keyOffset = keyTable + BitConverter.ToUInt16(data, entry);
                int format = BitConverter.ToUInt16(data, entry + 0x02);
                int dataLength = BitConverter.ToInt32(data, entry + 0x04);
                int dataOffset = dataTable + BitConverter.ToInt32(data, entry + 0x0C);

                if (keyOffset < 0 || keyOffset >= data.Length || dataOffset < 0 || dataLength < 0 || dataOffset + dataLength > data.Length)
                    continue;

                int keyEnd = Array.IndexOf(data, (byte)0, keyOffset);
                if (keyEnd < 0)
                    continue;

                string key = Encoding.ASCII.GetString(data, keyOffset, keyEnd - keyOffset);

                string value;
                if (format == 0x0404 && dataLength >= 4) // Integer
                    value = BitConverter.ToUInt32(data, dataOffset).ToString();
                else
                    value = Encoding.UTF8.GetString(data, dataOffset, dataLength).TrimEnd('\0').Trim();

                ret._values[key] = value;
            }

            return ret;
        }
    }
}
