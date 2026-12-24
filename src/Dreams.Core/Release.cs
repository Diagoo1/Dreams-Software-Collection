using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

namespace Dreams.Core
{
    /// <summary>The newest release on the page of the app. Asked only when the user presses the button.</summary>
    public sealed class Release
    {
        public const string Page = "https://github.com/Diagoo1/Dreams-Software-Collection/releases/latest";
        private const string Address = "https://api.github.com/repos/Diagoo1/Dreams-Software-Collection/releases/latest";
        /// <summary>The numbers began again at 1.00 here. What is older carries higher numbers, and is not newer.</summary>
        private static readonly DateTime Restart = new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc);

        public string Version;

        /// <summary>A newer release, or null if this is the newest. Throws if there is no answer.</summary>
        public static Release Newer(string mine)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2: Windows 7 does not offer it by itself
            var ask = (HttpWebRequest)WebRequest.Create(Address);
            (ask.UserAgent, ask.Accept, ask.Timeout) = ("Dreams", "application/vnd.github+json", 10000);
            try { using (var answer = ask.GetResponse()) using (var text = new StreamReader(answer.GetResponseStream())) return Read(text.ReadToEnd(), mine); }
            catch (WebException ex) when ((ex.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotFound) { return null; } // no release yet
        }

        public static Release Read(string json, string mine)
        {
            string tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value, date = Regex.Match(json, "\"published_at\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
            if (!DateTime.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var when)) throw new InvalidDataException("No release in the answer.");
            var theirs = Number(tag);
            return when >= Restart && theirs != null && theirs > Number(mine) ? new Release { Version = tag.TrimStart('v', 'V') } : null;
        }

        private static Version Number(string text)
        {
            var m = Regex.Match(text, @"(\d+)\.(\d+)(?:\.(\d+))?");
            return m.Success ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0) : null;
        }
    }
}
