extern alias Picker;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SAM.Game;
using SAM.Shared;
using Picker::SAM.Picker;
using PickerState = Picker::SAM.Shared.CardState;

namespace SAM.Tests
{
    internal static partial class Program
    {
        private static CardCount ReadInventory(params string[] pages)
        {
            int index = 0;
            return CardInventory.Read(17, 42, CancellationToken.None, (url, _) =>
            {
                Check(url.StartsWith("https://steamcommunity.com/inventory/17/753/6?", StringComparison.Ordinal));
                if (index > 0) Check(url.EndsWith("&start_assetid=77", StringComparison.Ordinal));
                return Task.FromResult(Encoding.UTF8.GetBytes(pages[index++].Replace('\'', '"')));
            }).GetAwaiter().GetResult();
        }

        private static void InventoryCount()
        {
            var cards = ReadInventory(
                @"{'success':1,'total_inventory_count':5,'more_items':1,'last_assetid':'77',
                'assets':[
                 {'assetid':'1','classid':'10','instanceid':'0','amount':'2'},
                 {'assetid':'2','classid':'20','instanceid':'0','amount':'1'},
                 {'assetid':'3','classid':'30','amount':'1'}],
                'descriptions':[
                 {'classid':'10','instanceid':'0','tags':[{'category':'Game','internal_name':'app_42'},
                 {'category':'item_class','internal_name':'item_class_2'}]},
                 {'classid':'20','tags':[{'category':'Game','internal_name':'app_420'},
                 {'category':'item_class','internal_name':'item_class_2'}]},
                 {'classid':'30','tags':[{'category':'Game','internal_name':'app_42'},
                 {'category':'item_class','internal_name':'item_class_3'}]}]}",
                @"{'success':1,'total_inventory_count':5,
                'assets':[{'assetid':'3','classid':'30','amount':'1'},
                 {'assetid':'4','classid':'10','amount':'1'},
                 {'assetid':'5','classid':'10','instanceid':'1','amount':'1'}],
                'descriptions':[{'classid':'10','instanceid':'1','market_fee_app':42,
                 'tags':[{'category':'item_class','internal_name':'item_class_2'},
                  {'category':'cardborder','internal_name':'cardborder_1'}]}]}");
            Check(cards.Regular == 3 && cards.Foil == 1 && cards.Total == 4);
        }

        private static void InventoryErrors()
        {
            Check(ReadInventory("{'success':1,'total_inventory_count':0}").Total == 0);
            Throws<InvalidDataException>(() => ReadInventory("{'success':0}"));
            Throws<InvalidDataException>(() => ReadInventory(
                "{'success':1,'total_inventory_count':4,'assets':[],'descriptions':[]}"));
            Throws<InvalidDataException>(() => ReadInventory(
                "{'success':1,'assets':[{'assetid':'5','classid':'55'}],'descriptions':[]}"));
            const string page = "{'success':1,'assets':[],'descriptions':[],'more_items':true,'last_assetid':'77'}";
            Throws<InvalidDataException>(() => ReadInventory(page, page));
            Throws<OperationCanceledException>(() => CardInventory.Read(17, 42, new CancellationToken(true),
                (_, _) => throw new Exception("Unexpected download")).GetAwaiter().GetResult());
        }

        private static void CardLifetime()
        {
            foreach (var job in new[] { "0 17 30", "1 0 30", "1 17 0", "1 17 241", "1 -1 30", "bad" })
            {
                var response = new StringWriter();
                CardSession.Worker(new StringReader(job), response, (_, _, _, _, _) => throw new Exception());
                Check(response.ToString().Trim() == "Unavailable");
            }
            int started = 0;
            var stop = new TaskCompletionSource<bool>();
            void Ready() => started++;
            var result = CardSession.Hold(TimeSpan.Zero, stop.Task, Ready, () => CardState.Running);
            Check(started == 1 && result == CardState.Finished);
            result = CardSession.Hold(TimeSpan.FromMinutes(60), stop.Task, Ready, () => CardState.Unavailable);
            Check(started == 1 && result == CardState.Unavailable);
            int polls = 0;
            result = CardSession.Hold(TimeSpan.FromMinutes(60), stop.Task, Ready,
                () => ++polls == 1 ? CardState.Running : CardState.SessionChanged);
            Check(started == 2 && result == CardState.SessionChanged);
            stop.SetResult(true);
            result = CardSession.Hold(TimeSpan.FromHours(4), stop.Task, Ready, () => throw new Exception());
            Check(started == 2 && result == CardState.Stopped);
        }

        private static int FakeCards()
        {
            CardSession.Listen((app, user, duration, stop, ready) =>
            {
                Check((app == 42 || app == 43) && user == 17 && duration == TimeSpan.FromMinutes(30));
                return CardSession.Hold(app == 43 ? TimeSpan.Zero : duration, stop, ready, () => CardState.Running);
            });
            return 0;
        }

        private sealed class StopOnStart : IProgress<PickerState>
        {
            public CancellationTokenSource Stop;
            public bool Cancel;
            public void Report(PickerState value)
            {
                Check(value == PickerState.Running);
                if (Cancel) Stop.Cancel();
            }
        }

        private static void CardProcess()
        {
            using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var progress = new StopOnStart { Stop = cancel };
            PickerState Launch(string file, string args, uint appId)
            {
                if (Type.GetType("Mono.Runtime") != null)
                {
                    args = "\"" + file + "\" " + args;
                    file = "mono";
                }
                return CardWorker.Run(file, args, appId, 17, 30, progress, cancel.Token);
            }

            Check(Launch(typeof(CardSession).Assembly.Location, "--cards", 0) == PickerState.Unavailable);
            Check(Launch(typeof(Program).Assembly.Location, "--fake-cards", 43) == PickerState.Finished);
            progress.Cancel = true;
            Check(Launch(typeof(Program).Assembly.Location, "--fake-cards", 42) == PickerState.Stopped);
            Check(cancel.IsCancellationRequested);
        }

        private static void CardTab()
        {
            Picker::SAM.Shared.Preferences.Russian = true;
            using var form = new GamePicker(new Library(), new StoreStub());
            form.Show();
            PumpUntil(() => Button(form, "Обновить").Enabled);
            var grid = form.Controls.OfType<GameGrid>().Single();
            Button(form, "Карточки").PerformClick();
            Check(grid.AccessibleName == "Blue Horizon" && !Button(form, "Открыть всё").Visible);
            Check(Button(form, "Инвентарь").Visible && Button(form, "Значки").Visible);
            Button(form, "С карточками").PerformClick();
            var query = form.Controls.OfType<Picker::SAM.Shared.SearchBox>().Single().Input;
            query.Text = "Amber";
            Check(grid.Current == -1 && !Button(form, "Открыть карточки").Enabled);
            Button(form, "С карточками").PerformClick();
            Check(grid.AccessibleName == "Amber Isles");
            query.Clear();
            Capture(form, "cards");
            Button(form, "Бесплатно").PerformClick();
            Check(grid.AccessibleName == "Winter" && !Button(form, "Значки").Visible);
            Button(form, "Все игры").PerformClick();
            Check(grid.AccessibleName == "Amber Isles" && Button(form, "Открыть всё").Visible);
            form.Close();
        }

        private static void CardWindow()
        {
            Picker::SAM.Shared.Preferences.Russian = false;
            var library = new Library();
            var visits = new List<string>();
            int checks = 0, duration = 0;
            var finish = new TaskCompletionSource<PickerState>();
            CancellationToken stop = default;
            using var dialog = new CardDialog(new GameInfo(42, "normal") { Name = "Horizon", Installed = true, HasCards = true },
                17, library, visits.Add, (user, game, token) => Task.FromResult(new CardCount(++checks, 1)),
                (game, owner, minutes, progress, token) =>
                {
                    Check(game == 42 && owner == 17);
                    duration = minutes;
                    stop = token;
                    progress.Report(PickerState.Running);
                    return finish.Task;
                });
            dialog.Show();
            Application.DoEvents();
            var start = Button(dialog, "Start session");
            Check(!start.Enabled && duration == 0 && checks == 0 && visits.Count == 0);
            Button(dialog, "Play").PerformClick();
            Button(dialog, "Badge").PerformClick();
            Button(dialog, "Inventory").PerformClick();
            Check(visits.SequenceEqual(new[] { "steam://rungameid/42", "steam://openurl/https://steamcommunity.com/my/gamecards/42/",
                "steam://openurl/https://steamcommunity.com/my/inventory/#753_6" }));
            Button(dialog, "Check inventory").PerformClick();
            Button(dialog, "Check inventory").PerformClick();
            Check(dialog.Controls.OfType<Label>().Any(l => l.Text.Contains("+1")));
            Button(dialog, "2 hr").PerformClick();
            dialog.Controls.OfType<CheckBox>().Single(c => c.Text.StartsWith("I understand")).Checked = true;
            start.PerformClick();
            Check(duration == 120 && !Button(dialog, "Play").Enabled && !stop.IsCancellationRequested);
            Application.DoEvents();
            Capture(dialog, "session");
            Button(dialog, "Stop").PerformClick();
            Check(stop.IsCancellationRequested);
            finish.SetResult(PickerState.Stopped);
            PumpUntil(() => Button(dialog, "Play").Enabled);
            Check(!start.Enabled);
            library.User = 99;
            Button(dialog, "Play").PerformClick();
            Check(visits.Count == 3 && !Button(dialog, "Play").Enabled && !Button(dialog, "Check inventory").Enabled);
            dialog.Close();
        }
    }
}
