extern alias Picker;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using SAM.API.Types;
using SAM.Game;
using SAM.Game.Stats;
using SAM.Shared;
using Catalog = Picker::SAM.Picker.Catalog;

namespace SAM.Tests
{
    internal static partial class Program
    {
        private static int _passed;
        private static string _current;

        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--fake-worker") return FakeWorker();
            if (args.Length == 1 && args[0] == "--fake-cards") return FakeCards();
            string root = Path.Combine(Path.GetTempPath(), "SAM-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            Preferences.DirectoryPath = Picker::SAM.Shared.Preferences.DirectoryPath = root;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            try
            {
                Test("Filter and clear pending checkboxes", FilterAndDiscard);
                Test("Commit includes filtered rows and preserves the draft", Commit);
                Test("Partial errors never report success", Failure);
                Test("Read-back rejects missing or different values", Verify);
                Test("Protected and trusted-server statistics", Protected);
                Test("Range, increase only and max change", Limits);
                Test("Localized float input, NaN and infinity", FloatInput);
                Test("Callback game, user, phase and timeout", Callbacks);
                Test("Nested, truncated and invalid binary KeyValues", Parser);
                Test("Localized schema and invariant limits", Schema);
                Test("Local Steam libraries and manifest IDs", Installed);
                Test("Catalog validation, DTD rejection and duplicates", ParseCatalog);
                Test("Settings persistence and cached catalog", Cache);
                Test("Store links, search markup, deduplication and free weekends", Offers);
                Test("Free games, full discounts, paid offers and missing prices", ManualPrices);
                Test("Batch scope, protected rows, matching callbacks and verification", BatchSuccess);
                Test("Batch account changes, cancellation and unconfirmed writes", BatchFailures);
                Test("Isolated worker process, approval and cancellation", WorkerProcess);
                Test("Card inventory pagination, game tags, duplicates and foil cards", InventoryCount);
                Test("Unavailable, empty and partial card inventories", InventoryErrors);
                Test("Card session timeout, stop, account change and invalid input", CardLifetime);
                Test("Card worker startup and shutdown through the process pipe", CardProcess);
                if (args.Contains("--ui")) RunUi();
                Console.WriteLine($"{_passed} passed");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
                {
                    string detail = ex.ToString().Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");
                    Console.WriteLine($"::error title=SAM test failure::{_current} — {detail}");
                }
                return 1;
            }
            finally { Directory.Delete(root, true); }
        }

        private static void Test(string name, Action run)
        {
            _current = name;
            run();
            _passed++;
            Console.WriteLine("PASS  " + name);
        }

        private static void Check(bool condition, string message = "Assertion failed",
            [CallerMemberName] string caller = "", [CallerLineNumber] int line = 0)
        {
            if (!condition) throw new Exception($"{caller} line {line} — {message}");
        }

        private static void Throws<T>(Action body) where T : Exception
        {
            try { body(); }
            catch (T) { return; }
            throw new Exception($"Expected {typeof(T).Name}");
        }

        private sealed class Client : API.IUserStats
        {
            public List<string> Calls { get; } = new();
            public string Reject;
            public bool GetAchievementAndUnlockTime(string id, out bool unlocked, out uint time)
            {
                unlocked = id == "north";
                time = unlocked ? 1759000000u : 0;
                return id != "missing";
            }
            public bool GetStatValue(string id, out int value) { value = 5; return true; }
            public bool GetStatValue(string id, out float value) { value = 2.5f; return true; }
            private bool Record(string id) { Calls.Add(id); return id != Reject; }
            public bool SetAchievement(string name, bool state) => Record(name + "=" + state);
            public bool SetStatValue(string name, int value) => Record(name + "=" + value);
            public bool SetStatValue(string name, float value) => Record(name + "=" + value);
            public bool StoreStats() => Record("Store");
        }

        private static GameData Sample()
        {
            var schema = new GameSchema();
            schema.Achievements.Add(new() { Id = "north", Name = "True north", Description = "Find the compass" });
            schema.Achievements.Add(new() { Id = "sea", Name = "Open water", Description = "Sail past the harbor" });
            schema.Achievements.Add(new() { Id = "hidden", Name = "Moonrise", IsHidden = true, Permission = 1 });
            schema.Achievements.Add(new() { Id = "missing" });
            schema.Statistics.Add(new IntegerStatDefinition
            {
                Id = "wins", DisplayName = "Voyages", MinValue = 1, MaxValue = 10, MaxChange = 2, IncrementOnly = true
            });
            schema.Statistics.Add(new FloatStatDefinition { Id = "score", MinValue = 0, MaxValue = 5 });
            return GameData.Read(schema, new Client());
        }

        private static void FilterAndDiscard()
        {
            var data = Sample();
            Check(data.Unavailable == 1);
            data.Filter("harBOR", AchievementFilter.Locked).Single().Set(true);
            data.Filter("hidden", AchievementFilter.All).Single().Set(true);
            Check(data.Filter("", AchievementFilter.Unlocked).Single().Id == "north");
            Check(data.Filter("", AchievementFilter.Edited).Single().Id == "sea");
            Check(data.Filter("", AchievementFilter.All)[1].Selected);
            Check(data.Statistics[0].TryEdit("7") == null && data.Pending == 2);
            data.Discard();
            Check(data.Pending == 0 && data.Statistics[0].Value == "5" && !data.Achievements[1].Selected);
        }

        private static void Commit()
        {
            var client = new Client();
            var data = Sample();
            data.Achievements[0].Set(false);
            data.Achievements[1].Set(true);
            data.Statistics[0].TryEdit("6");
            data.Statistics[1].TryEdit("4.5");
            Check(data.Filter("north", AchievementFilter.All).Count == 1);
            data.Submit(client);
            Check(client.Calls.SequenceEqual(new[] { "north=False", "sea=True", "wins=6", "score=4.5", "Store" }));
            Check(data.Preview().Count() == 4 && data.Pending == 4);
        }

        private static void Verify()
        {
            var data = Sample();
            var current = Sample();
            data.Achievements[1].Set(true);
            data.Statistics[0].TryEdit("6");
            Check(!data.MatchesSubmittedValues(current));
            current.Achievements[1] = new(current.Achievements[1].Definition, true, 0);
            Check(!data.MatchesSubmittedValues(current));
            current.Statistics[0] = new IntStatInfo((IntegerStatDefinition)current.Statistics[0].Definition, 6);
            Check(data.MatchesSubmittedValues(current));
            current.Achievements.Clear();
            Check(!data.MatchesSubmittedValues(current));
        }

        private static void Failure()
        {
            var data = Sample();
            var client = new Client { Reject = "wins=6" };
            Throws<InvalidOperationException>(() => data.Submit(client));
            data.Achievements[1].Set(true);
            data.Statistics[0].TryEdit("6");
            Throws<InvalidOperationException>(() => data.Submit(client));
            Check(data.Pending == 2 && !client.Calls.Contains("Store"));
            client.Reject = "Store";
            Throws<InvalidOperationException>(() => data.Submit(client));
            Check(data.Pending == 2);
        }

        private static void Protected()
        {
            var stat = new IntStatInfo(new IntegerStatDefinition { Permission = 2, MaxValue = 9 }, 4);
            Check(stat.TryEdit("6") != null && !stat.IsModified);
            var server = new FloatStatInfo(new FloatStatDefinition { SetByTrustedGameServer = true, MaxValue = 9 }, 4);
            Check(server.TryEdit("6") != null && !server.IsModified);
        }

        private static void Limits()
        {
            var stat = Sample().Statistics[0];
            Check(stat.TryEdit("7") == null);
            foreach (string value in new[] { "8", "4", "0", "11", "99999999999", "2.5" })
                Check(stat.TryEdit(value) != null && stat.Value == "7");
            var large = new IntStatInfo(new IntegerStatDefinition
                { MinValue = int.MinValue, MaxValue = int.MaxValue, MaxChange = 1 }, int.MinValue);
            Check(large.TryEdit("2147483647") != null);
            Check(Sample().Statistics[1].TryEdit("6") != null);
        }

        private static void FloatInput()
        {
            var stat = Sample().Statistics[1];
            foreach (string invalid in new[] { "NaN", "Infinity", "1,23", "1e90", "" })
                Check(stat.TryEdit(invalid) != null);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            Check(stat.TryEdit("3,25") == null && stat.Value == "3,25");
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        }

        private static void Callbacks()
        {
            var request = new SteamRequest(42, 17);
            var ok = new UserStatsStored { GameId = 42, Result = 1 };
            Check(!request.Matches(ok));
            request.Begin(RequestKind.Load);
            Check(!request.Matches(ok));
            Check(!request.Matches(new UserStatsReceived { GameId = 42, SteamIdUser = 18 }));
            Check(request.Matches(new UserStatsReceived { GameId = 42, SteamIdUser = 17 }));
            request.Finish();
            request.Begin(RequestKind.Store);
            Throws<InvalidOperationException>(() => request.Begin(RequestKind.Reset));
            Check(!request.Matches(new UserStatsStored { GameId = 41 }));
            Check(request.Matches(ok) && request.Expired(DateTime.UtcNow.AddSeconds(32)));
            request.Finish();
            Check(!request.Matches(ok) && new API.Callbacks.UserStatsStored().Id == 1102);
        }

        private static void Parser()
        {
            var bytes = Encoding.UTF8.GetBytes("\0parent\0\u0001child\0Привет\0\b\b");
            var kv = new KeyValue();
            Check(kv.ReadAsBinary(new MemoryStream(bytes)));
            Check(kv["parent"]["child"].AsString("") == "Привет");
            for (int i = 0; i < bytes.Length; i++)
                Check(!new KeyValue().ReadAsBinary(new MemoryStream(bytes, 0, i)));
            Check(!new KeyValue().ReadAsBinary(new MemoryStream(new byte[] { 0, 0, 5, 0, 8, 8 })));
        }

        private static void Schema()
        {
            var bytes = Encoding.UTF8.GetBytes("\0" + "42\0\0stats\0\0value\0\u0001type\0Float\0\u0001name\0time\0" +
                "\u0001max\0" + "2.5\0\u0001bSetByTrustedGS\0" + "1\0\0display\0\0name\0\u0001english\0Time\0" +
                "\u0001russian\0Время\0\b\b\b\b\b\b");
            var kv = new KeyValue();
            Check(kv.ReadAsBinary(new MemoryStream(bytes)));
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            var def = (FloatStatDefinition)GameSchema.Parse(kv, 42, "russian").Statistics.Single();
            Check(def.DisplayName == "Время" && def.MaxValue == 2.5f && def.IsProtected);
            Check(GameSchema.Parse(kv, 42, "german").Statistics.Single().DisplayName == "Time");
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        }

        private static void Installed()
        {
            string root = Preferences.DirectoryPath;
            string other = Path.Combine(root, "other");
            foreach (var dir in new[] { root, other }) Directory.CreateDirectory(Path.Combine(dir, "steamapps"));
            File.WriteAllText(Path.Combine(root, "steamapps", "libraryfolders.vdf"),
                "\"path\"  \"" + other.Replace("\\", "\\\\") + "\"");
            File.WriteAllText(Path.Combine(root, "steamapps", "appmanifest_13.acf"), "");
            File.WriteAllText(Path.Combine(other, "steamapps", "appmanifest_55.acf"), "");
            File.WriteAllText(Path.Combine(other, "steamapps", "appmanifest_bad.acf"), "");
            Check(Catalog.Installed(root).SetEquals(new uint[] { 13, 55 }));
            var stats = Directory.CreateDirectory(Path.Combine(root, "appcache", "stats"));
            File.WriteAllText(Path.Combine(stats.FullName, "UserGameStatsSchema_83.bin"), "");
            Check(Catalog.KnownSchemas(root).Single() == 83);
        }

        private static void ParseCatalog()
        {
            var catalog = Catalog.Parse(Encoding.UTF8.GetBytes(
                "<games><game>19</game><game>19</game><game type='demo'>60</game><game>0</game></games>"));
            Check(catalog.Count == 2 && catalog[60] == "demo" && catalog[19] == "normal");
            Throws<XmlException>(() => Catalog.Parse(Encoding.UTF8.GetBytes("<!DOCTYPE games><games/>")));
            Throws<XmlException>(() => Catalog.Parse(Encoding.UTF8.GetBytes("<games><game>9</game></games><bad/>")));
            Throws<InvalidDataException>(() => Catalog.Parse(Encoding.UTF8.GetBytes("<games/>")));
        }

        private static void Cache()
        {
            Check(Preferences.Write("theme", "light") && Preferences.Write("theme", "dark"));
            Check(Preferences.Read("theme") == "dark");
            Check(Preferences.Write("games.xml", "<games><game>73</game></games>"));
            Check(Catalog.Cached().ContainsKey(73));
            Check(Preferences.Write("games.xml", "<bad>"));
            Check(Catalog.Cached().Count == 0);
        }
    }
}
