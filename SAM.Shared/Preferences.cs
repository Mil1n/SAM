using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

[assembly: InternalsVisibleTo("SAM.Tests")]

namespace SAM.Shared
{
    internal static class Preferences
    {
        internal static string DirectoryPath { get; set; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mil1n", "SAM");

        public static bool Russian = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
        public static bool Dark = true;

        public static string L(string english, string russian) => Russian ? russian : english;

        public static void Load()
        {
            var language = Read("language");
            if (language == "ru" || language == "en") Russian = language == "ru";
            Dark = Read("theme") != "light";
        }

        public static string Read(string name)
        {
            try { return File.ReadAllText(Path.Combine(DirectoryPath, name)); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return ""; }
        }

        public static bool Write(string name, string text) => Write(name, Encoding.UTF8.GetBytes(text));

        public static bool Write(string name, byte[] bytes)
        {
            var path = Path.Combine(DirectoryPath, name);
            var temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                try { File.Delete(temp); }
                catch (Exception cleanup) when (cleanup is IOException || cleanup is UnauthorizedAccessException) { }
                return false;
            }
        }
    }
}
