/* Copyright (c) 2024 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;
using static SAM.Shared.Preferences;

namespace SAM.Picker
{
    internal enum LibraryView { All, Local, Favorites }

    internal partial class GamePicker : Form
    {
        private readonly IGameLibrary _library;
        private readonly Dictionary<uint, GameInfo> _games = new();
        private readonly HashSet<uint> _favoritesIds = new();
        private readonly HashSet<string> _allowed = new() { "normal" };
        private readonly CancellationTokenSource _stop = new();
        private List<GameInfo> _visible = new();
        private LibraryView _view;
        private bool _dirty;
        private bool _offline;
        private bool _loading;

        public GamePicker(IGameLibrary library)
        {
            _library = library;
            foreach (var id in Read("favorites").Split(','))
                if (uint.TryParse(id, out uint value)) _favoritesIds.Add(value);

            InitializeComponent();
            _library.DataChanged += OnDataChanged;
            Shown += (_, __) => { _timer.Start(); LoadGames(); };
            FormClosed += (_, __) => _library.DataChanged -= OnDataChanged;
        }

        private void OnDataChanged(uint id)
        {
            if (!_games.TryGetValue(id, out var game)) return;
            _library.ReadDetails(game);
            _dirty = true;
        }

        private void Poll()
        {
            try
            {
                _library.Poll();
                if (_dirty) { _dirty = false; Filter(false); }
            }
            catch (Exception ex)
            {
                _timer.Stop();
                _status.Text = L("Steam connection error", "Ошибка связи со Steam") + " · " + ex.Message;
            }
        }

        private async void LoadGames()
        {
            if (_loading) return;
            var token = _stop.Token;
            _loading = true;
            _refresh.Enabled = false;
            _offline = false;
            _games.Clear();
            Filter(true);
            try
            {
                var installed = await Task.Run(_library.Installed, token);
                token.ThrowIfCancellationRequested();
                var checkedIds = new HashSet<uint>();
                var existing = await Task.Run(_library.Cached, token);
                token.ThrowIfCancellationRequested();
                var local = installed.Union(_favoritesIds).ToDictionary(id => id,
                    id => existing.TryGetValue(id, out var type) ? type : "normal");
                await Check(local);
                Filter(false);
                var remote = _library.Fetch(token);
                await Check(existing);
                Filter(false);
                try { await Check(await remote); }
                catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException ||
                    ex is IOException || ex is InvalidDataException || ex is XmlException)
                {
                    token.ThrowIfCancellationRequested();
                    _offline = true;
                }

                void Add(uint id, string type)
                {
                    if (!checkedIds.Add(id))
                    {
                        if (_games.TryGetValue(id, out var known)) known.Type = type;
                        return;
                    }
                    if (!_library.Owns(id)) return;
                    var game = new GameInfo(id, type) { Favorite = _favoritesIds.Contains(id), Installed = installed.Contains(id) };
                    _library.ReadDetails(game);
                    _games[id] = game;
                }

                async Task Check(Dictionary<uint, string> list)
                {
                    var slice = Stopwatch.StartNew();
                    var display = Stopwatch.StartNew();
                    int checkedCount = 0;
                    foreach (var pair in list)
                    {
                        token.ThrowIfCancellationRequested();
                        Add(pair.Key, pair.Value);
                        checkedCount++;
                        // Keep all native calls on the UI thread, yielding between short batches.
                        if (slice.ElapsedMilliseconds < 12) continue;
                        if (display.ElapsedMilliseconds >= 500)
                        {
                            Filter(false);
                            display.Restart();
                        }
                        _status.Text = L("Checking library", "Проверка библиотеки") + $"   {checkedCount:N0} / {list.Count:N0}";
                        await Task.Delay(1, token);
                        slice.Restart();
                    }
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    _offline = true;
                    MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    _loading = false;
                    _refresh.Enabled = true;
                    Filter(false);
                }
            }
        }

        private void SelectView(LibraryView view) { _view = view; Filter(true); }

        private void Filter(bool reset)
        {
            string query = _search.Input.Text.Trim();
            _all.Selected = _view == LibraryView.All;
            _local.Selected = _view == LibraryView.Local;
            _favorites.Selected = _view == LibraryView.Favorites;
            _visible = _games.Values.Where(game => (_view != LibraryView.Local || game.Installed)
                && (_view != LibraryView.Favorites || game.Favorite)
                && _allowed.Contains(game.Type == "normal" || game.Type == "demo" || game.Type == "mod" ? game.Type : "junk")
                && game.Matches(query)).OrderBy(game => game.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            _grid.EmptyText = _loading ? L("Loading your library…", "Загрузка библиотеки…") :
                L("No matches. Try another filter or enter an AppID.", "Ничего не найдено. Измените фильтр или введите AppID.");
            _grid.ShowGames(_visible, reset);
            _count.Text = L($"Showing {_visible.Count} of {_games.Count}", $"Показано {_visible.Count} из {_games.Count}");
            _status.Text = _loading ? L("Checking library…", "Проверка библиотеки…") :
                _offline ? L("Catalog offline · Showing local and cached games", "Каталог недоступен · Игры с диска и из кеша") :
                L("Enter   Open game      Space   Favorite      Ctrl+F   Search", "Enter   Открыть      Пробел   В избранное      Ctrl+F   Поиск");
            _open.Enabled = _visible.Count > 0 || uint.TryParse(query, out _);
        }

        private void ToggleFavorite(GameInfo game)
        {
            game.Favorite = !game.Favorite;
            if (game.Favorite) _favoritesIds.Add(game.Id);
            else _favoritesIds.Remove(game.Id);
            Filter(false);
            Remember("favorites", string.Join(",", _favoritesIds.OrderBy(x => x)));
        }

        private void ToggleLanguage()
        {
            Russian = !Russian;
            ApplyStyle();
            Remember("language", Russian ? "ru" : "en");
        }

        private void ToggleTheme()
        {
            Dark = !Dark;
            ApplyStyle();
            Remember("theme", Dark ? "dark" : "light");
        }

        private void Remember(string key, string value)
        {
            if (!Write(key, value)) _status.Text = L("Settings could not be saved", "Не удалось сохранить настройки");
        }

        private void OpenSelected()
        {
            if (uint.TryParse(_search.Input.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out uint id))
                Open(new GameInfo(id, "normal"));
            else if (_grid.Current >= 0) Open(_visible[_grid.Current]);
        }

        private void Open(GameInfo game)
        {
            if (game.Id == 0 || !_library.Owns(game.Id))
            {
                MessageBox.Show(this, L("This game is unavailable on the current account.",
                    "Игра недоступна на текущем аккаунте."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                var file = Path.Combine(Application.StartupPath, "SAM.Game.exe");
                Process.Start(new ProcessStartInfo(file, game.AppId) { UseShellExecute = false })?.Dispose();
            }
            catch (Win32Exception ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
