using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using static SAM.Shared.Preferences;

namespace SAM.Picker
{
    partial class GamePicker
    {
        private readonly IOfferSource _store;
        private readonly Dictionary<uint, GameInfo> _offers = new();
        private readonly HashSet<uint> _tracked = new();
        private readonly HashSet<uint> _visited = new();
        private bool InStore => _view == LibraryView.Free;
        private bool _fetching, _checking, _storeError;
        private DateTime _nextRefresh;
        private string _otherQuery = "";

        private void FilterOffers(string query, bool reset)
        {
            bool add = StoreOffers.TryAppId(query, out uint id);
            _visible = _offers.Values.Where(g => add ? g.Id == id : g.Matches(query))
                .OrderByDescending(g => g.Favorite).ThenByDescending(g => g.Offer)
                .ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            _grid.EmptyText = add ? L("Add this game to check its current price.", "Добавьте игру, чтобы проверить цену в Steam.") :
                _fetching ? L("Checking Steam Store…", "Загрузка предложений Steam…") :
                _storeError && _offers.Count == 0 ? L("Store data unavailable. Try a link or open Steam Store.",
                    "Данные недоступны. Вставьте ссылку или откройте магазин Steam.") :
                L("No matches. Paste a Steam store link or AppID.", "Нет совпадений. Введите ссылку Steam или AppID.");
            _grid.ShowGames(_visible, reset);
            bool pin = add && (!_tracked.Contains(id) || _visible.Count == 0);
            _open.Text = _checking ? L("Checking…", "Проверка…") :
                pin ? L("+ Add game", "+ Добавить игру") : L("View on Steam ↗", "Открыть в Steam ↗");
            _open.Enabled = !_checking && (add || _grid.Current >= 0);
            _count.Text = L($"Offers  ·  {_visible.Count}", $"Предложений  ·  {_visible.Count}");
            _status.Text = _fetching ? L("Updating offers…", "Обновление предложений…") :
                _storeError ? L("Some offers unavailable · Check prices in Steam", "Часть данных недоступна · Сверяйте цены в Steam") :
                L("★  Pin a game     Check the price and claim it in Steam", "★  Закрепить игру     Проверьте цену и получите игру в Steam");
        }

        private void Track(GameInfo game, bool track)
        {
            game.Favorite = track;
            if (track) _tracked.Add(game.Id);
            else _tracked.Remove(game.Id);
            Remember("offers", string.Join(",", _tracked.OrderBy(id => id)));
        }

        private async void LoadOffers()
        {
            if (_fetching || _checking) return;
            _fetching = true;
            _storeError = false;
            _offers.Clear();
            Filter(true);
            var token = _stop.Token;
            var pinned = _tracked.ToArray();
            try
            {
                await Task.WhenAll(Search(true), Search(false));
                foreach (uint id in pinned)
                {
                    token.ThrowIfCancellationRequested();
                    if (_offers.ContainsKey(id) || !_tracked.Contains(id)) continue;
                    try
                    {
                        var game = await _store.Lookup(id, token);
                        token.ThrowIfCancellationRequested();
                        if (game != null) Add(game);
                        else if (_tracked.Remove(id)) Remember("offers", string.Join(",", _tracked));
                    }
                    catch (Exception)
                    {
                        token.ThrowIfCancellationRequested();
                        _storeError = true;
                        break; // Keep pins on connection failure and avoid repeating a timeout per game.
                    }
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            finally
            {
                _fetching = false;
                _nextRefresh = DateTime.UtcNow.AddMinutes(_storeError ? 1 : 10);
                if (!token.IsCancellationRequested && InStore) Filter(false);
            }

            async Task Search(bool specials)
            {
                try
                {
                    var games = await _store.Search(specials, token);
                    token.ThrowIfCancellationRequested();
                    foreach (var game in games)
                        if (!_offers.TryGetValue(game.Id, out var current) || game.Offer > current.Offer) Add(game);
                    if (InStore) Filter(false);
                }
                catch (Exception) { token.ThrowIfCancellationRequested(); _storeError = true; }
            }

            void Add(GameInfo game)
            {
                game.Favorite = _tracked.Contains(game.Id);
                _offers[game.Id] = game;
            }
        }

        private async void AddOffer(uint id)
        {
            if (_checking) return;
            var token = _stop.Token;
            _checking = true;
            bool Current() => !token.IsCancellationRequested && InStore &&
                StoreOffers.TryAppId(_search.Input.Text, out uint value) && value == id;
            Filter(false);
            try
            {
                GameInfo game;
                try
                {
                    if (!_offers.TryGetValue(id, out game)) game = await _store.Lookup(id, token);
                }
                catch (Exception)
                {
                    if (Current()) CheckInSteam();
                    return;
                }
                if (!Current()) return;
                if (game == null)
                {
                    _offers.Remove(id);
                    CheckInSteam();
                    return;
                }
                Track(game, true);
                _offers[id] = game;
                _search.Input.Text = game.AppId;
                _grid.Focus();
            }
            finally
            {
                _checking = false;
                if (!token.IsCancellationRequested && InStore) Filter(false);
            }

            void CheckInSteam()
            {
                if (MessageBox.Show(this, L("A free offer could not be confirmed. Check this game in Steam Store?",
                    "Бесплатное предложение не подтверждено. Проверить игру в магазине Steam?"),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes) OpenStore(id);
            }
        }

        private void OpenStore(uint id)
        {
            _visited.Add(id);
            Visit($"https://store.steampowered.com/app/{id}/");
        }

        private void Visit(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }
            catch (Win32Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }
}
