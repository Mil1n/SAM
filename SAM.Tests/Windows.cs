extern alias Picker;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SAM.API.Types;
using SAM.Game;
using SAM.Shared;
using Picker::SAM.Picker;

namespace SAM.Tests
{
    internal static partial class Program
    {
        private sealed class Library : IGameLibrary
        {
            public event Action<uint> DataChanged;
            public void Poll() { }
            public ulong User { get; set; } = 17;
            public bool Owns(uint id) => id != 50;
            public HashSet<uint> Installed() => new() { 1, 2, 6, 8, 10 };
            public Dictionary<uint, string> Cached() => Enumerable.Range(1, 28).Append(50).ToDictionary(i => (uint)i, i => "normal");
            public Task<Dictionary<uint, string>> Fetch(CancellationToken token)
            {
                DataChanged?.Invoke(1);
                return Task.FromException<Dictionary<uint, string>>(new IOException());
            }

            public void ReadDetails(GameInfo game)
            {
                game.HasCards = game.Id == 3 || game.Id == 6;
                var names = new[] { "Amber Isles", "Arrowhead", "Blue Horizon", "Clockwork", "Deep Woods",
                    "Evergreen", "Firefly", "High Tides", "Iron Skies", "Lunar Echo", "Meridian", "Northwind" };
                game.Name = game.Id <= names.Length ? names[game.Id - 1] : $"Voyage {game.Id}";
            }
        }

        private sealed class GameStub : IGame
        {
            public uint Id => 42;
            public ulong User => 17;
            public string Name => "Blue Horizon";
            public event Action<UserStatsReceived> Received;
            public event Action<UserStatsStored> Stored;
            public int Requests;
            public int Submissions;
            public void Poll() { }
            public bool Request() { Requests++; return true; }
            public void Reply() => Received?.Invoke(new UserStatsReceived { GameId = Id, SteamIdUser = User, Result = 1 });
            public void Confirm(ulong id, int result) => Stored?.Invoke(new UserStatsStored { GameId = id, Result = result });
            public GameData Data;
            public GameData Read()
            {
                var data = Sample();
                data.Achievements.Add(new(new() { Id = "SUN", Name = "First light", Description = "Watch the sunrise at sea" }, true, 1759000800));
                data.Achievements.Add(new(new() { Id = "PORT", Name = "Port of call", Description = "Dock in five different ports" }, false, 0));
                data.Achievements.Add(new(new() { Id = "MAP", Name = "Cartographer", Description = "Complete the coastal map", IsHidden = true }, false, 0));
                data.Achievements.Add(new(new() { Id = "HOME", Name = "Homecoming", Description = "Return to the first island" }, true, 1759001200));
                if (Submissions > 0) data.Achievements[0] = new(data.Achievements[0].Definition, false, 0);
                return Data = data;
            }
            public void Submit(GameData changes) { changes.Submit(new Client()); Submissions++; }
            public bool Reset(bool achievements) => throw new Exception("Unexpected reset");
        }

        private static void RunUi()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Test("Library offline, favorites, themes and localization", LibraryWindow);
            Test("Store tab, manual promotion, expiry and offline fallback", StoreWindow);
            Test("Batch confirmation, progress and stop", BatchWindow);
            Test("Trading card tab, filters and store separation", CardTab);
            Test("Steam launch, inventory delta, consent and manual stop", CardWindow);
            Test("Unlock button stages only eligible visible rows", UnlockButton);
            Test("Editor search, grid changes, confirmation, errors and reload", EditorWindow);
        }

        private static Button Button(Form form, string name) =>
            form.Controls.OfType<Button>().Single(b => b.Text.StartsWith(name, StringComparison.Ordinal));

        private static void Key(Control control, Keys key) => control.GetType()
            .GetMethod("OnKeyDown", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(control, new object[] { new KeyEventArgs(key) });

        private static void PumpUntil(Func<bool> done)
        {
            var watch = Stopwatch.StartNew();
            do
            {
                Application.DoEvents();
                if (done()) return;
                Thread.Sleep(10);
            } while (watch.Elapsed < TimeSpan.FromSeconds(5));
            throw new TimeoutException("Timed out waiting for form");
        }

        private static void Capture(Form form, string name)
        {
            var directory = Environment.GetEnvironmentVariable("SAM_TEST_IMAGES");
            if (string.IsNullOrEmpty(directory)) return;
            Directory.CreateDirectory(directory);
            form.Refresh();
            Application.DoEvents();
            using var image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            using var g = Graphics.FromImage(image);
            g.CopyFromScreen(form.PointToScreen(Point.Empty), Point.Empty, form.ClientSize);
            image.Save(Path.Combine(directory, name + ".png"));
        }

        private static void LibraryWindow()
        {
            Picker::SAM.Shared.Preferences.Russian = true;
            using var form = new GamePicker(new Library());
            form.Show();
            PumpUntil(() => Button(form, "Обновить").Enabled);
            var grid = form.Controls.OfType<GameGrid>().Single();
            Check(grid.AccessibleName == "Amber Isles", "No installed games");
            Check(form.Controls.OfType<Label>().Any(l => l.Text == "Показано 28 из 28"), "Missing games or unowned item");
            Key(grid, Keys.Space);
            Capture(form, "library");
            Button(form, "Избранное").PerformClick();
            Check(grid.AccessibleName == "Amber Isles" && Preferences.Read("favorites") == "1");
            Button(form, "Светлая").PerformClick();
            Button(form, "EN").PerformClick();
            Button(form, "Installed").PerformClick();
            Check(form.Controls.OfType<Label>().Any(l => l.Text == "Showing 5 of 28"));
            form.ClientSize = new Size(800, 540);
            Capture(form, "installed");
            form.Close();
        }

        private static void AcceptReview(Manager form)
        {
            using var timer = new System.Windows.Forms.Timer { Interval = 60 };
            timer.Tick += (_, __) =>
            {
                var dialog = Application.OpenForms.OfType<ReviewDialog>().SingleOrDefault();
                if (dialog == null) return;
                timer.Stop();
                if (dialog.Controls.OfType<Panel>().Single().Controls.OfType<TextBox>().Single().Text.Contains("[wins]"))
                    Capture(dialog, "review");
                Button(dialog, "Отправить").PerformClick();
            };
            timer.Start();
            Button(form, "Проверить").PerformClick();
        }

        private static void EditorWindow()
        {
            Preferences.Russian = true;
            var game = new GameStub();
            using var form = new Manager(game);
            form.Show();
            PumpUntil(() => game.Requests == 1);
            game.Reply();
            var list = form.Controls.OfType<AchievementList>().Single();
            var search = form.Controls.OfType<SearchBox>().Single().Input;
            Key(list, Keys.Down);
            Key(list, Keys.Space);
            Check(game.Data.Pending == 1);
            Capture(form, "editor");
            search.Text = "north";
            Check(list.AccessibleName.StartsWith("True") && game.Data.Pending == 1);
            Button(form, "Статистика").PerformClick();
            var grid = form.Controls.OfType<StatGrid>().Single();
            Check(grid.Rows.Count == 2 && grid.Columns[2].ReadOnly);
            form.Controls.OfType<CheckBox>().Single().Checked = true;
            grid.CurrentCell = grid.Rows[0].Cells[2];
            Check(grid.BeginEdit(true), "Cannot start editing");
            grid.EditingControl.Text = "3";
            Check(!grid.FinishEdit() && game.Data.Pending == 1 && grid.CurrentCell.ErrorText.Length > 0 &&
                game.Data.Statistics[0].Value == "5", "Decreasing a counter should fail");
            Button(form, "Достижения").PerformClick();
            Check(grid.Visible && game.Submissions == 0, "Invalid values must block leaving the editor");
            grid.EditingControl.Text = "7";
            Check(grid.FinishEdit() && game.Data.Pending == 2 && game.Data.Statistics[0].Value == "7",
                "Edited value was not staged");
            Capture(form, "stats");
            AcceptReview(form);
            Check(game.Requests == 1 && game.Submissions == 1 && !grid.Enabled);
            game.Confirm(7, 1);
            Check(game.Requests == 1 && game.Data.Pending == 2);
            game.Confirm(42, 2);
            Check(game.Requests == 1 && game.Data.Pending == 2 && !grid.Enabled);
            Check(form.Controls.OfType<Label>().Single().Text.Contains("код 2"));
            form.Dispose();

            var success = new GameStub();
            using var other = new Manager(success);
            other.Show();
            PumpUntil(() => success.Requests == 1);
            success.Reply();
            Key(other.Controls.OfType<AchievementList>().Single(), Keys.Space);
            AcceptReview(other);
            success.Confirm(42, 1);
            Check(success.Requests == 2 && !Button(other, "Обновить").Enabled);
            success.Reply();
            Check(Button(other, "Обновить").Enabled && success.Data.Pending == 0);
            Check(other.Controls.OfType<Label>().Single().Text.Contains("проверены"));
            other.Close();
        }
    }
}
