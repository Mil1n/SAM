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
using System.Linq;
using System.Windows.Forms;
using SAM.API.Types;
using SAM.Game.Stats;
using static SAM.Shared.Preferences;
using static SAM.Shared.Ui;

namespace SAM.Game
{
    internal partial class Manager : Form
    {
        private readonly IGame _game;
        private readonly SteamRequest _request;
        private GameData _data = new();
        private List<AchievementInfo> _visible = new();
        private AchievementFilter _filter;
        private bool _ready;
        private bool _verifying;
        private bool _showStats;
        private int _unlocked;
        private string _message = "";
        private bool _error;

        public Manager(IGame game)
        {
            _game = game;
            _request = new SteamRequest(game.Id, game.User);
            InitializeComponent();
            _game.Received += OnReceived;
            _game.Stored += OnStored;
            Shown += (_, __) => { _timer.Start(); LoadStats(); };
        }

        private void Poll()
        {
            _timer.Stop();
            try
            {
                _game.Poll();
                if (_request.Expired(DateTime.UtcNow))
                {
                    Fail(_request.Kind == RequestKind.Load
                        ? L("Steam did not reply. Try refreshing.", "Steam не ответил. Обновите данные.")
                        : L("Save not confirmed. Refresh to check the result.",
                            "Сохранение не подтверждено. Обновите данные для проверки."));
                }
            }
            catch (Exception ex) { Fail(ex.Message); }
            finally { if (!IsDisposed) _timer.Start(); }
        }

        private void Fail(string message)
        {
            _request.Finish();
            _ready = false;
            ShowStatus(message, true);
            UpdateControls();
        }

        private void LoadStats(bool verify = false)
        {
            _ready = false;
            _verifying = verify;
            _request.Begin(RequestKind.Load);
            _agreement.Checked = false;
            ShowStatus(verify ? L("Checking the saved values…", "Проверка сохранённых значений…") :
                L("Reading Steam data…", "Загрузка данных Steam…"));
            UpdateControls();
            try
            {
                if (!_game.Request()) Fail(L("Steam rejected the request.", "Steam отклонил запрос."));
            }
            catch (Exception ex) { Fail(ex.Message); }
        }

        private void OnReceived(UserStatsReceived response)
        {
            if (!_request.Matches(response)) return;
            if (response.Result != 1)
            {
                Fail(L($"Steam could not load data (code {response.Result}).",
                    $"Ошибка загрузки данных Steam (код {response.Result})."));
                return;
            }
            try
            {
                var current = _game.Read();
                if (_verifying && !_data.MatchesSubmittedValues(current))
                {
                    Fail(L("Steam returned different values. Review your edits, then refresh.",
                        "Данные Steam отличаются. Проверьте правки и обновите данные."));
                    return;
                }
                _data = current;
                _unlocked = _data.Achievements.Count(a => a.IsAchieved);
                _stats.Fill(_data.Statistics);
                _request.Finish();
                _ready = true;
                ShowStatus(_verifying ? L("Saved and verified with Steam.", "Изменения сохранены и проверены.") : "");
                Filter(true);
                Invalidate();
            }
            catch (Exception ex)
            {
                Fail(L("Could not read the game schema. ", "Не удалось прочитать схему игры. ") + ex.Message);
            }
        }

        private void OnStored(UserStatsStored response)
        {
            if (!_request.Matches(response)) return;
            if (response.Result != 1)
            {
                Fail(L($"Steam did not confirm the changes (code {response.Result}). Refresh to check.",
                    $"Steam не подтвердил изменения (код {response.Result}). Обновите данные."));
                return;
            }

            bool verify = _request.Kind == RequestKind.Store;
            _request.Finish();
            LoadStats(verify);
        }

        private void SelectTab(bool stats)
        {
            if (_showStats && !_stats.FinishEdit()) return;
            _showStats = stats;
            _achievementsTab.Selected = !stats;
            _statsTab.Selected = stats;
            _stats.Visible = _agreement.Visible = _reset.Visible = stats;
            _search.Visible = _list.Visible = _unlock.Visible = _bulk.Visible = !stats;
            foreach (var filter in _filters) filter.Visible = !stats;
            Filter(false);
        }

        private void Filter(bool reset)
        {
            _visible = _data.Filter(_search.Input.Text.Trim(), _filter);
            for (int i = 0; i < _filters.Length; i++) _filters[i].Selected = i == (int)_filter;
            _list.EmptyText = _ready ? L("No matching achievements", "Нет подходящих достижений") : "";
            _list.ShowRows(_visible, reset);
            UpdateControls();
        }

        private void Toggle(AchievementInfo info)
        {
            if (!_ready || _request.Busy) return;
            if (info.IsProtected)
            {
                ShowStatus(L("This achievement is protected.", "Это достижение защищено."), true);
                UpdateControls();
                return;
            }
            info.Set(!info.Selected);
            ShowStatus("");
            Filter(false);
        }

        private void SetVisible(bool? value)
        {
            if (!_ready || _request.Busy) return;
            foreach (var info in _visible) info.Set(value ?? !info.Selected);
            ShowStatus("");
            Filter(false);
        }

        private void ShowStatus(string message, bool error = false)
        {
            _message = message;
            _error = error;
        }

        private void UpdateControls()
        {
            bool idle = !_request.Busy;
            bool editable = idle && _ready;
            int count = _data.Pending;
            _reload.Enabled = idle;
            _list.Enabled = _stats.Enabled = _agreement.Enabled = editable;
            _reset.Enabled = editable && count == 0 && !_stats.IsCurrentCellDirty;
            int eligible = _visible.Count(a => !a.IsProtected && !a.Selected);
            _unlock.Enabled = editable && eligible > 0;
            _unlock.Text = (_filter == AchievementFilter.All && string.IsNullOrWhiteSpace(_search.Input.Text)
                ? L("Unlock all", "Открыть все") : L("Unlock visible", "Открыть видимые")) + $"   {eligible}";
            _bulk.Enabled = editable && _visible.Any(a => !a.IsProtected);
            _discard.Enabled = _store.Enabled = idle && (count > 0 || _stats.IsCurrentCellDirty);
            _achievementsTab.Text = L("Achievements", "Достижения") + $"   {_data.Achievements.Count}";
            _statsTab.Text = L("Statistics", "Статистика") + $"   {_data.Statistics.Count}";
            _store.Text = L("Review changes", "Проверить правки") + $"   {count}";
            var summary = _showStats ? L("Statistics", "Статистика") + $"   {_data.Statistics.Count}" :
                L("Visible", "Показано") + $"   {_visible.Count} / {_data.Achievements.Count}";
            if (_data.Unavailable > 0) summary += L("    Unavailable ", "    Недоступно ") + _data.Unavailable;
            _status.Text = _message.Length > 0 ? _message : summary;
            _status.ForeColor = _error ? Danger : _message.Length == 0 ? Muted : Accent;
        }

        private bool Confirm(string message) => MessageBox.Show(this, message, _game.Name,
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        private void Reload()
        {
            if (_request.Busy || !_stats.FinishEdit()) return;
            if (_data.Pending > 0 && !Confirm(L("Discard all edits and refresh from Steam?",
                "Отменить все правки и загрузить данные из Steam?"))) return;
            LoadStats();
        }

        private void Discard()
        {
            if (_request.Busy || !Confirm(L("Discard all pending changes, including filtered items?",
                "Отменить все правки, включая скрытые фильтром?"))) return;
            _stats.CancelEdit();
            _data.Discard();
            _stats.Fill(_data.Statistics);
            if (_ready) ShowStatus("");
            Filter(false);
        }

        private void Review()
        {
            if (_request.Busy || !_stats.FinishEdit() || _data.Pending == 0) return;
            using var dialog = new ReviewDialog(_game.Name, _data, _ready);
            if (dialog.ShowDialog(this) != DialogResult.OK || !_ready) return;
            Send(RequestKind.Store, () => _game.Submit(_data));
        }

        private void Send(RequestKind kind, Action operation)
        {
            _request.Begin(kind);
            _ready = false;
            ShowStatus(L("Waiting for Steam to confirm…", "Ожидание подтверждения Steam…"));
            UpdateControls();
            try { operation(); }
            catch (Exception ex)
            {
                Fail(L("Changes not confirmed. Refresh to check. ", "Изменения не подтверждены. Обновите данные. ") + ex.Message);
            }
        }

        private void ResetStats()
        {
            if (_request.Busy || !_ready || !_stats.FinishEdit() || _data.Pending != 0) return;
            var option = MessageBox.Show(this, L("Reset all statistics. Reset achievements too?",
                "Будет сброшена вся статистика. Сбросить и достижения?"), _game.Name,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button3);
            if (option == DialogResult.Cancel) return;
            bool both = option == DialogResult.Yes;
            if (!Confirm(both
                ? L("Permanently reset ALL statistics and achievements for this game?",
                    "Безвозвратно сбросить ВСЮ статистику и достижения этой игры?")
                : L("Permanently reset ALL statistics for this game?",
                    "Безвозвратно сбросить ВСЮ статистику этой игры?"))) return;

            Send(RequestKind.Reset, () =>
            {
                if (!_game.Reset(both)) throw new InvalidOperationException("ResetAllStats");
            });
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                if (_request.Kind == RequestKind.Store || _request.Kind == RequestKind.Reset)
                    e.Cancel = !Confirm(L("Steam has not yet confirmed the changes. Close anyway?",
                        "Steam ещё не подтвердил изменения. Всё равно закрыть?"));
                else if (_data.Pending > 0 || _stats.IsCurrentCellDirty)
                    e.Cancel = !Confirm(L("Close and discard your unsaved edits?", "Закрыть окно и потерять несохранённые правки?"));
            }
            base.OnFormClosing(e);
        }
    }
}
