using System;
using System.Text.RegularExpressions;

namespace retrobat_support
{
    // Masks passwords, tokens, API keys, netplay nickname and the Windows account name
    static class Redactor
    {
        // A key is secret when its name ends with one of these words (ScreenScraperPass, cheevos_token, netplay_nickname...)
        const string SecretWord = @"(?:pass(?:word|wd|key)?|pwd|token|api_?key|secret|nickname)";

        // es_settings.cfg : <string name="global.retroachievements.password" value="..." />
        static readonly Regex XmlSetting = new Regex(@"(name=""[^""]*?" + SecretWord + @"""\s+value="")[^""]+("")", RegexOptions.IgnoreCase);

        // ini, cfg, toml, json : key = value / "key": "value",
        static readonly Regex KeyValueLine = new Regex(@"^(?<k>[ \t]*""?[\w.\-]*?" + SecretWord + @"""?[ \t]*[=:][ \t]*)(?<v>[^\r\n]*?)(?<e>,?)[ \t]*(?=\r?$)", RegexOptions.IgnoreCase | RegexOptions.Multiline);

        // Inside log lines and urls : password=xxx, token: xxx, &token=xxx
        static readonly Regex InlineValue = new Regex(@"(?<k>\b[\w.\-]*(?:password|passwd|token|api_?key|secret)\b[ \t]*[=:][ \t]*)(?<v>""[^""\r\n]*""|[^\s,;&""]+)", RegexOptions.IgnoreCase);

        // RetroAchievements requests : password, token and web API key (?p=, &t=, &y=)
        static readonly Regex RetroAchievementsUrl = new Regex(@"(?<=(?:retroachievements\.org|\br=login2?\b)[^\s""']*[?&](?:p|t|y)=)[^&\s""'#]+", RegexOptions.IgnoreCase);

        // Authorization headers
        static readonly Regex Bearer = new Regex(@"(Bearer\s+)[A-Za-z0-9\-._~+/]+=*", RegexOptions.IgnoreCase);

        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            text = XmlSetting.Replace(text, "$1***$2");
            text = KeyValueLine.Replace(text, m => m.Groups["v"].Value.Trim('"', '\'').Length == 0 ? m.Value : m.Groups["k"].Value + "***" + m.Groups["e"].Value);
            text = InlineValue.Replace(text, m => m.Groups["v"].Value.Trim('"').Length == 0 || m.Groups["v"].Value == "***" ? m.Value : m.Groups["k"].Value + "***");
            text = RetroAchievementsUrl.Replace(text, "***");
            text = Bearer.Replace(text, "$1***");

            return MaskUserName(text);
        }

        // C:\Users\<name>\... -> C:\Users\<user>\...
        static string MaskUserName(string text)
        {
            string user = Environment.UserName;
            if (string.IsNullOrEmpty(user))
                return text;

            return Regex.Replace(text, @"([\\/]Users[\\/])" + Regex.Escape(user) + @"(?=[\\/""']|\s|$)", "$1<user>", RegexOptions.IgnoreCase | RegexOptions.Multiline);
        }
    }
}
