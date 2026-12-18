using EmulatorLauncher.Common;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Xml.Linq;

namespace EmulatorLauncher
{
    /// <summary>
    /// Fills roms\recomp\gamelist.xml with what the recomp launchers already know (texts and pictures), so games show without scraping.
    /// Values already in the gamelist are never replaced : only missing ones are added.
    /// </summary>
    class RecompGamelist
    {
        public class GameInfo
        {
            public string Name { get; set; }
            public string Desc { get; set; }
            public string Family { get; set; }       // Original game title
            public string ReleaseDate { get; set; }  // yyyy-MM-dd or yyyy
            public string Developer { get; set; }
            public string Publisher { get; set; }
            public string Genre { get; set; }
            public double Rating { get; set; }       // 0-100, 0 if unknown

            // Url or local file
            public string Cover { get; set; }
            public string Hero { get; set; }
            public string Logo { get; set; }
        }

        private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
        private const int DownloadBudgetMs = 20000; // Per scan, the rest comes at the next ES start

        private readonly string _romPath;
        private readonly string _gamelistFile;
        private readonly XDocument _doc;
        private bool _changed;
        private bool _networkDown;
        private readonly Stopwatch _downloadTime = new Stopwatch();

        public RecompGamelist(string romPath)
        {
            _romPath = romPath;
            _gamelistFile = Path.Combine(romPath, "gamelist.xml");

            try
            {
                _doc = File.Exists(_gamelistFile) ? XDocument.Load(_gamelistFile) : new XDocument(new XDeclaration("1.0", null, null), new XElement("gameList"));
                if (_doc.Root == null)
                    _doc.Add(new XElement("gameList"));
            }
            catch (Exception ex)
            {
                // Never overwrite a gamelist that can't be read
                SimpleLogger.Instance.Warning("[Recomp] Unable to read " + _gamelistFile + ": " + ex.Message);
                _doc = null;
            }
        }

        /// <summary>
        /// True when the game already has its name, description and pictures : nothing to look up.
        /// </summary>
        public bool IsComplete(string romFile)
        {
            if (_doc == null)
                return true;

            var game = FindGame(romFile);
            return game != null && new[] { "name", "desc", "thumbnail", "image" }.All(t => !IsMissing(game, t));
        }

        /// <summary>
        /// "Original game (recomp) [launcher]", or "recomp [launcher]" when the original game is unknown or has the same name.
        /// </summary>
        public static string GetDisplayName(string game, string recomp, string launcher)
        {
            game = string.IsNullOrWhiteSpace(game) ? null : game.Trim();
            recomp = string.IsNullOrWhiteSpace(recomp) ? null : recomp.Trim();

            if (game == null || recomp == null || game.Equals(recomp, StringComparison.InvariantCultureIgnoreCase))
                return (game ?? recomp) + " [" + launcher + "]";

            return game + " (" + recomp + ") [" + launcher + "]";
        }

        public void Update(string romFile, GameInfo info)
        {
            if (_doc == null || info == null || string.IsNullOrEmpty(romFile))
                return;

            var game = FindGame(romFile);
            if (game == null)
            {
                game = new XElement("game", new XElement("path", "./" + Path.GetFileName(romFile)));
                _doc.Root.Add(game);
                _changed = true;
            }

            SetIfMissing(game, "name", info.Name);
            SetIfMissing(game, "desc", info.Desc);
            SetIfMissing(game, "releasedate", FormatDate(info.ReleaseDate));
            SetIfMissing(game, "developer", info.Developer);
            SetIfMissing(game, "publisher", info.Publisher);
            SetIfMissing(game, "genre", info.Genre);
            SetIfMissing(game, "family", info.Family);

            if (info.Rating > 0)
                SetIfMissing(game, "rating", (Math.Min(info.Rating, 100) / 100).ToString("0.##", CultureInfo.InvariantCulture));

            // Pictures : box art = thumbnail, wide background = fanart and image, logo = marquee
            string baseName = Path.GetFileNameWithoutExtension(romFile);

            string cover = null;
            if (IsMissing(game, "thumbnail") || IsMissing(game, "image"))
                cover = GetMedia(info.Cover, baseName + "-thumb");

            string hero = null;
            if (IsMissing(game, "fanart") || IsMissing(game, "image"))
                hero = GetMedia(info.Hero, baseName + "-fanart");

            SetIfMissing(game, "thumbnail", cover);
            SetIfMissing(game, "fanart", hero);
            // Cover as image only when there is no background at all : a failed download is retried at the next scan
            SetIfMissing(game, "image", hero ?? (string.IsNullOrWhiteSpace(info.Hero) ? cover : null));

            if (IsMissing(game, "marquee"))
                SetIfMissing(game, "marquee", GetMedia(info.Logo, baseName + "-marquee"));
        }

        public void Save()
        {
            if (_doc == null || !_changed)
                return;

            try { _doc.Save(_gamelistFile); }
            catch (Exception ex) { SimpleLogger.Instance.Warning("[Recomp] Unable to write " + _gamelistFile + ": " + ex.Message); }
        }

        private XElement FindGame(string romFile)
        {
            string fileName = Path.GetFileName(romFile);

            return _doc.Root.Elements("game").FirstOrDefault(g =>
            {
                var path = g.Element("path");
                return path != null && path.Value.Replace('\\', '/').TrimStart('.', '/').Equals(fileName, StringComparison.InvariantCultureIgnoreCase);
            });
        }

        private static bool IsMissing(XElement game, string tag)
        {
            var element = game.Element(tag);
            return element == null || string.IsNullOrWhiteSpace(element.Value);
        }

        private void SetIfMissing(XElement game, string tag, string value)
        {
            if (string.IsNullOrWhiteSpace(value) || !IsMissing(game, tag))
                return;

            var element = game.Element(tag);
            if (element != null)
                element.Value = value.Trim();
            else
                game.Add(new XElement(tag, value.Trim()));

            _changed = true;
        }

        /// <summary>
        /// "2006-12-02" or "2006" to the ES date format.
        /// </summary>
        private static string FormatDate(string date)
        {
            if (string.IsNullOrWhiteSpace(date))
                return null;

            DateTime dt;
            if (DateTime.TryParseExact(date.Trim(), new[] { "yyyy-MM-dd", "yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                return dt.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture);

            return null;
        }

        /// <summary>
        /// Copies or downloads a picture into roms\recomp\images, returns its gamelist path. An existing picture is reused.
        /// </summary>
        private string GetMedia(string source, string fileName)
        {
            if (string.IsNullOrWhiteSpace(source))
                return null;

            bool isUrl = source.StartsWith("http://", StringComparison.InvariantCultureIgnoreCase) || source.StartsWith("https://", StringComparison.InvariantCultureIgnoreCase);

            string ext;
            try { ext = Path.GetExtension(isUrl ? new Uri(source).AbsolutePath : source).ToLowerInvariant(); }
            catch { return null; }

            if (!ImageExtensions.Contains(ext))
                return null;

            string imagesPath = Path.Combine(_romPath, "images");
            string target = Path.Combine(imagesPath, fileName + ext);

            if (!File.Exists(target))
            {
                try
                {
                    if (!Directory.Exists(imagesPath))
                        Directory.CreateDirectory(imagesPath);

                    if (isUrl)
                    {
                        // No internet or time budget spent : retried at the next scan
                        if (_networkDown || _downloadTime.ElapsedMilliseconds > DownloadBudgetMs)
                            return null;

                        if (!Download(source, target))
                            return null;
                    }
                    else if (File.Exists(source))
                        File.Copy(source, target);
                    else
                        return null;
                }
                catch (Exception ex)
                {
                    SimpleLogger.Instance.Warning("[Recomp] Unable to get " + source + ": " + ex.Message);
                    return null;
                }
            }

            return "./images/" + fileName + ext;
        }

        private bool Download(string url, string file)
        {
            string tmp = file + ".tmp";
            _downloadTime.Start();

            try
            {
                try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } // TLS 1.2
                catch { }

                var req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "RetroBat";
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;

                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    if (resp.StatusCode != HttpStatusCode.OK || resp.ContentType == null || !resp.ContentType.StartsWith("image/", StringComparison.InvariantCultureIgnoreCase))
                        return false;

                    using (var stream = resp.GetResponseStream())
                    using (var fs = File.Create(tmp))
                        stream.CopyTo(fs);
                }

                File.Move(tmp, file);
                return true;
            }
            catch (Exception ex)
            {
                // Server reached (404...) : only this picture is skipped, otherwise no more downloads for this scan
                var web = ex as WebException;
                if (web == null || web.Status != WebExceptionStatus.ProtocolError)
                    _networkDown = true;

                SimpleLogger.Instance.Warning("[Recomp] Unable to download " + url + ": " + ex.Message);
                try { File.Delete(tmp); } catch { }
                return false;
            }
            finally { _downloadTime.Stop(); }
        }
    }
}