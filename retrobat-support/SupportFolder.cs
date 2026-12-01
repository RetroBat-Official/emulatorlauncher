using System;
using System.IO;
using System.Text;
using EmulatorLauncher.Common;

namespace retrobat_support
{
    // Temporary folder that becomes the zip : every file is copied as text with secrets masked
    class SupportFolder
    {
        public const int MaxFileSize = 2 * 1024 * 1024; // bigger files keep their last 2 MB (logs)

        private readonly string _root;

        public SupportFolder(string root)
        {
            _root = root;
        }

        public void AddFile(string source, string folder, string targetName = null, int maxSize = MaxFileSize)
        {
            if (string.IsNullOrEmpty(source) || !File.Exists(source))
                return;

            try
            {
                AddText(Path.Combine(folder, targetName ?? Path.GetFileName(source)), ReadText(source, maxSize));
            }
            catch (Exception ex)
            {
                SimpleLogger.Instance.Warning("[Support] Unable to add " + source + " : " + ex.Message);
            }
        }

        public void AddText(string relativePath, string text)
        {
            if (text == null)
                return;

            string target = Path.Combine(_root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.WriteAllText(target, Redactor.Clean(text), new UTF8Encoding(false));
        }

        // Logs may still be open by ES or the emulator : read with full sharing
        private static string ReadText(string path, int maxSize)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (fs.Length > maxSize)
                    fs.Seek(-maxSize, SeekOrigin.End);

                using (var reader = new StreamReader(fs, Encoding.UTF8, true))
                    return reader.ReadToEnd();
            }
        }
    }
}
