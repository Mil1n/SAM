using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using SAM.Shared;

namespace SAM.Picker
{
    internal static class Catalog
    {
        private const string Url = "https://gib.me/sam/games.xml";
        private const string Cache = "games.xml";

        internal static Dictionary<uint, string> Parse(byte[] xml)
        {
            using var stream = new MemoryStream(xml, false);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 16 * 1024 * 1024
            });
            var games = new Dictionary<uint, string>();
            reader.MoveToContent();
            if (reader.Name != "games") throw new InvalidDataException("Expected games.xml");
            reader.ReadStartElement();
            while (reader.MoveToContent() == XmlNodeType.Element)
            {
                if (reader.Name != "game") { reader.Skip(); continue; }
                var type = reader.GetAttribute("type");
                if (uint.TryParse(reader.ReadElementContentAsString(), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out uint id) && id != 0)
                    games[id] = string.IsNullOrEmpty(type) ? "normal" : type;
            }
            if (reader.NodeType == XmlNodeType.EndElement) reader.ReadEndElement();
            reader.MoveToContent();
            if (games.Count == 0) throw new InvalidDataException("Empty games.xml");
            return games;
        }

        public static async Task<Dictionary<uint, string>> Fetch(CancellationToken token)
        {
            var bytes = await Downloads.GetAsync(Url, token).ConfigureAwait(false);
            var result = Parse(bytes);
            token.ThrowIfCancellationRequested();
            Preferences.Write(Cache, bytes);
            return result;
        }

        public static Dictionary<uint, string> Cached()
        {
            try { return Parse(File.ReadAllBytes(Path.Combine(Preferences.DirectoryPath, Cache))); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is InvalidDataException || ex is XmlException) { return new(); }
        }

        public static IEnumerable<uint> KnownSchemas(string steamPath)
        {
            if (string.IsNullOrEmpty(steamPath)) yield break;
            string[] files;
            try
            {
                files = Directory.GetFiles(Path.Combine(steamPath, "appcache", "stats"), "UserGameStatsSchema_*.bin");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { yield break; }

            foreach (var file in files)
            {
                var number = Path.GetFileNameWithoutExtension(file).Substring("UserGameStatsSchema_".Length);
                if (uint.TryParse(number, out uint id) && id != 0) yield return id;
            }
        }

        // Treat manifests as candidates only. The signed-in Steam client still checks ownership.
        public static HashSet<uint> Installed(string steamPath)
        {
            var ids = new HashSet<uint>();
            if (string.IsNullOrEmpty(steamPath)) return ids;
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { steamPath };
            try
            {
                foreach (var line in File.ReadLines(Path.Combine(steamPath, "steamapps", "libraryfolders.vdf")))
                {
                    var path = Regex.Match(line, "^\\s*\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                    if (!path.Success) continue;
                    var folder = path.Groups[1].Value.Replace(@"\\", @"\");
                    if (Path.IsPathRooted(folder) && !folder.StartsWith(@"\\", StringComparison.Ordinal))
                        folders.Add(folder);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }

            foreach (var folder in folders)
            {
                try
                {
                    foreach (var file in Directory.EnumerateFiles(Path.Combine(folder, "steamapps"), "appmanifest_*.acf"))
                    {
                        var id = Path.GetFileNameWithoutExtension(file).Substring("appmanifest_".Length);
                        if (uint.TryParse(id, out uint value) && value != 0) ids.Add(value);
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                    ex is ArgumentException || ex is NotSupportedException) { }
            }
            return ids;
        }
    }
}
