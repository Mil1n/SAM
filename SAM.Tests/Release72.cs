extern alias Picker;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SAM.API.Types;
using SAM.Game;
using SAM.Shared;
using Picker::SAM.Picker;
using PickerResult = Picker::SAM.Shared.BatchResult;
using PickerOutcome = Picker::SAM.Shared.Outcome;

namespace SAM.Tests
{
    internal static partial class Program
    {
        private static void Offers()
        {
            Check(StoreOffers.TryAppId(" https://store.steampowered.com/app/42/Example/?l=russian ", out uint id) && id == 42);
            Check(StoreOffers.TryAppId("42", out id) && id == 42);
            foreach (var invalid in new[] { "0", "-1", "4294967296", "42/7", "https://store.steampowered.com.evil/app/42/",
                "https://store.steampowered.com/sub/42/", "https://store.steampowered.com@other.org/app/42/", "file:///app/42/" })
                Check(!StoreOffers.TryAppId(invalid, out _));

            const string feed = "{\"total_count\":6,\"results_html\":\"" +
                "<a data-ds-appid='99' data-ds-itemkey='App_99'><span class='title'>Blue &amp; Gold</span>" +
                "<div data-discount='100' data-price-final='0'>-100%</div></a>" +
                "<a data-ds-appid='100'><span class='title'>Free Bird</span><div data-price-final='199'>-50%</div></a>" +
                "<a data-ds-appid='102'><span class='title'>Night</span>Free To Play</a>" +
                "<a data-ds-appid='102'><span class='title'>Night</span>Free To Play</a>" +
                "<a data-ds-appid='103,104'><span class='title'>Bundle</span>Free</a>" +
                "<a data-ds-appid='105'><span class='title'>Trial</span>Free Weekend</a>\"}";
            var promo = StoreOffers.ParseSearch(feed, true).Single();
            Check(promo.Name == "Blue & Gold" && promo.Id == 99 && promo.Offer == OfferKind.Giveaway);
            var all = StoreOffers.ParseSearch(feed, false);
            Check(all.Count == 2 && all.Single(g => g.Id == 102).Offer == OfferKind.Free);
            Throws<InvalidDataException>(() => StoreOffers.ParseSearch("{}", false));
        }

        private static void ManualPrices()
        {
            GameInfo Lookup(string info, string type = "game") => StoreOffers.ParseDetails(
                "{\"42\":{\"success\":true,\"data\":{\"name\":\"Horizon\",\"type\":\"" + type + "\"," + info + "}}}", 42);
            const string free = "\"is_free\":true";
            const string sale = "\"is_free\":false,\"price_overview\":{\"initial\":999,\"final\":0,\"discount_percent\":100}";
            Check(Lookup(free).Offer == OfferKind.Free);
            Check(Lookup(sale).Offer == OfferKind.Giveaway);
            Check(Lookup("\"package_groups\":[{\"subs\":[{\"percent_savings\":100,\"price_in_cents_with_discount\":0}]}]").Offer
                == OfferKind.Giveaway);
            Check(Lookup(sale.Replace("100", "80")) == null && Lookup(sale.Replace(":0,", ":199,")) == null);
            Check(Lookup(free, "demo") == null && Lookup("\"is_free\":false") == null);
            Check(StoreOffers.ParseDetails("{\"42\":{\"success\":false}}", 42) == null);
            Throws<InvalidDataException>(() => StoreOffers.ParseDetails("{\"14\":{}}", 42));
        }

        private sealed class BatchGame : IGame
        {
            public uint Id => 42;
            public ulong User { get; set; } = 17;
            public string Name => "Test";
            public event Action<UserStatsReceived> Received;
            public event Action<UserStatsStored> Stored;
            public Client Steam = new();
            public int Requests;
            public int Result = 1;
            public bool ReadBack = true;
            public bool Empty;

            public void Poll() => throw new Exception("Expected a matching callback");
            public bool Request()
            {
                Requests++;
                Received?.Invoke(new UserStatsReceived { GameId = Id, SteamIdUser = User + 1, Result = 2 });
                Received?.Invoke(new UserStatsReceived { GameId = Id, SteamIdUser = User, Result = 1 });
                return true;
            }
            public GameData Read()
            {
                if (Empty) return new GameData();
                var data = Sample();
                if (Requests > 1 && ReadBack) data.Achievements[1] = new(data.Achievements[1].Definition, true, 0);
                return data;
            }
            public void Submit(GameData changes)
            {
                changes.Submit(Steam);
                Stored?.Invoke(new UserStatsStored { GameId = 51, Result = 2 });
                Stored?.Invoke(new UserStatsStored { GameId = Id, Result = Result });
            }
            public bool Reset(bool achievements) => throw new Exception("Unexpected reset");
        }

        private static void BatchSuccess()
        {
            var game = new BatchGame();
            var reply = BatchUnlock.Run(game, 17, () => true);
            Check(reply.Status == Outcome.Verified && reply.Count == 1 && game.Requests == 2);
            Check(game.Steam.Calls.SequenceEqual(new[] { "sea=True", "Store" }));
            Check(PickerResult.Parse(reply.ToString()).Count == 1);
            Throws<FormatException>(() => PickerResult.Parse("Verified 0"));
            Throws<FormatException>(() => PickerResult.Parse("FAILED"));
            Check(BatchUnlock.Run(new BatchGame { Empty = true }, 17, () => true).Status == Outcome.Skipped);
            var games = BatchDialog.Candidates(new[] { new GameInfo(1, "demo"), new GameInfo(2, "mod"),
                new GameInfo(3, "normal") { Offer = OfferKind.Free }, new GameInfo(4, "normal") });
            Check(games.Single().Id == 4);
        }

        private static void BatchFailures()
        {
            var game = new BatchGame();
            Check(BatchUnlock.Run(game, 18, () => true).Status == Outcome.SessionChanged && game.Requests == 0);
            Check(BatchUnlock.Run(game, 17, () => false).Status == Outcome.Cancelled);
            game = new BatchGame();
            Check(BatchUnlock.Run(game, 17, () => { game.User++; return true; }).Status == Outcome.SessionChanged);
            Check(game.Steam.Calls.Count == 0);
            foreach (var failure in new[] { new BatchGame { Result = 2 }, new BatchGame { ReadBack = false } })
            {
                Check(BatchUnlock.Run(failure, 17, () => true).Status == Outcome.Unconfirmed);
                Check(failure.Steam.Calls.Count(c => c == "Store") == 1);
            }
            var output = new StringWriter();
            BatchUnlock.Worker(new StringReader("42 0\nAPPLY\n"), output, (_, _, _) => throw new Exception());
            Check(BatchResult.Parse(output.ToString().Trim()).Status == Outcome.Unavailable);
        }

        private static int FakeWorker()
        {
            BatchUnlock.Listen((id, user, approve) =>
            {
                Check(id == 42 && user == 17, "Unexpected worker input");
                return BatchUnlock.Run(new BatchGame(), user, approve);
            });
            return 0;
        }

        private static void WorkerProcess()
        {
            PickerResult Launch(string file, string args, uint id, bool cancel = false)
            {
                if (Type.GetType("Mono.Runtime") != null)
                {
                    args = "\"" + file + "\" " + args;
                    file = "mono";
                }
                return BatchWorker.Run(file, args, id, 17, new CancellationToken(cancel));
            }

            // A zero AppID exercises the shipping WinExe pipe without initializing Steam.
            var invalid = Launch(typeof(BatchUnlock).Assembly.Location, "--batch", 0);
            Check(invalid.Status == PickerOutcome.Unavailable, invalid.ToString());
            string test = typeof(Program).Assembly.Location;
            var accepted = Launch(test, "--fake-worker", 42);
            Check(accepted.Status == PickerOutcome.Verified && accepted.Count == 1, accepted.ToString());
            var stopped = Launch(test, "--fake-worker", 42, true);
            Check(stopped.Status == PickerOutcome.Cancelled, stopped.ToString());
        }

        private sealed class StoreStub : IOfferSource
        {
            public bool Expired;
            public bool Offline;
            public Task<List<GameInfo>> Search(bool specials, CancellationToken token)
            {
                if (Offline) throw new IOException();
                return Task.FromResult(new List<GameInfo>
                {
                    new(specials ? 110u : 120u, "normal") {
                        Name = specials ? "Winter" : "Autumn", Offer = specials ? OfferKind.Giveaway : OfferKind.Free
                    }
                });
            }
            public Task<GameInfo> Lookup(uint id, CancellationToken token) => Task.FromResult(
                Expired ? null : new GameInfo(id, "normal") { Name = "Summer", Offer = OfferKind.Giveaway });
        }

        private static void StoreWindow()
        {
            Picker::SAM.Shared.Preferences.Russian = false;
            var store = new StoreStub();
            using var form = new GamePicker(new Library(), store);
            form.Show();
            PumpUntil(() => Button(form, "Refresh").Enabled);
            var grid = form.Controls.OfType<GameGrid>().Single();
            var query = form.Controls.OfType<Picker::SAM.Shared.SearchBox>().Single().Input;
            query.Text = "amber";
            Button(form, "Free games").PerformClick();
            Check(grid.AccessibleName == "Winter" && !Button(form, "Unlock across").Visible);
            query.Text = "https://store.steampowered.com/app/321/";
            Button(form, "+ Add game").PerformClick();
            Check(Preferences.Read("offers") == "321" && grid.AccessibleName == "Summer");
            Check(Button(form, "View on Steam").Enabled);
            Button(form, "All games").PerformClick();
            Check(query.Text == "amber" && grid.AccessibleName == "Amber Isles");
            Button(form, "Free games").PerformClick();
            store.Expired = true;
            Button(form, "Refresh").PerformClick();
            Check(Preferences.Read("offers") == "" && grid.Current == -1);
            store.Offline = true;
            query.Clear();
            Button(form, "Refresh").PerformClick();
            Check(grid.Current == -1 && Button(form, "Steam Store").Enabled);
            form.Close();
        }

        private static void BatchWindow()
        {
            Picker::SAM.Shared.Preferences.Russian = false;
            int calls = 0;
            var pending = new TaskCompletionSource<PickerResult>();
            var games = new[] { new GameInfo(1, "normal"), new GameInfo(2, "normal") };
            using var form = new BatchDialog(games, 17, true, (id, user, token) => { calls++; return pending.Task; });
            form.Show();
            var start = Button(form, "Start unlocking");
            Check(!start.Enabled && calls == 0);
            form.Controls.OfType<CheckBox>().Single().Checked = true;
            start.PerformClick();
            Check(calls == 1 && !start.Enabled);
            Button(form, "Stop").PerformClick();
            pending.SetResult(new PickerResult(PickerOutcome.Verified, 3));
            PumpUntil(() => Button(form, "Copy report").Visible);
            Check(calls == 1 && form.Controls.OfType<ListBox>().Single().Items[0].ToString().Contains("Verified +3"));
            form.Close();
        }

        private static void UnlockButton()
        {
            Preferences.Russian = true;
            var game = new GameStub();
            using var form = new Manager(game);
            form.Show();
            PumpUntil(() => game.Requests == 1);
            game.Reply();
            Check(Button(form, "Открыть все").Text.EndsWith("3") && !Button(form, "Сбросить").Visible);
            var query = form.Controls.OfType<SearchBox>().Single().Input;
            query.Text = "PORT";
            Button(form, "Открыть видимые").PerformClick();
            Check(game.Data.Pending == 1 && game.Submissions == 0);
            query.Clear();
            Button(form, "Открыть все").PerformClick();
            Check(game.Data.Pending == 3 && !Button(form, "Открыть все").Enabled && game.Submissions == 0);
            form.Dispose();
        }
    }
}
