using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SAM.Shared;
using static SAM.Shared.Preferences;
using static SAM.Shared.Ui;

namespace SAM.Picker
{
    internal sealed class BatchDialog : Form
    {
        private readonly GameInfo[] _games;
        private readonly ulong _owner;
        private readonly Func<uint, ulong, CancellationToken, Task<BatchResult>> _run;
        private readonly CancellationTokenSource _stop = new();
        private readonly CheckBox _agree = new();
        private readonly ListBox _list = new();
        private readonly Label _status = new();
        private readonly ProgressBar _progress = new();
        private readonly ActionButton _start, _close, _copy;
        private bool _running;

        public static GameInfo[] Candidates(IEnumerable<GameInfo> games) =>
            games.Where(g => g.Type == "normal" && g.Id > 0 && g.Offer == OfferKind.None)
                .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

        public BatchDialog(GameInfo[] games, ulong owner, bool offline,
            Func<uint, ulong, CancellationToken, Task<BatchResult>> run)
        {
            _games = games;
            _owner = owner;
            _run = run;
            Text = L("Unlock across all games (Warning)", "Открыть всё во всех играх (Риск)");
            BackColor = Page;
            ForeColor = Ink;
            Font = Body;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(Px(708), Px(526));

            var title = new Label { Font = Heading, Text = L("Unlock across all games", "Открыть достижения во всех играх") };
            var total = new Label { Font = Strong, ForeColor = Accent, TextAlign = ContentAlignment.TopRight,
                Text = L($"Games  ·  {games.Length}", $"Игр  ·  {games.Length}") };
            var warning = new Label { ForeColor = Warning, Text = L(
                "Filters are ignored. SAM will send changes to Steam for every listed game. Some changes may be irreversible. Protected achievements and statistics are skipped.",
                "Фильтры не учитываются. SAM отправит изменения в Steam по всем играм из списка. Откат не гарантирован. Защищённые достижения и статистика останутся без изменений.") };
            _status.Text = offline ? L("Catalog offline. Only games found locally are listed.",
                "Каталог недоступен. В списке только найденные локально игры.") :
                L("Check the list before starting. Close any open game editors.",
                    "Проверьте список и закройте открытые редакторы игр перед запуском.");
            _status.ForeColor = Muted;
            _status.AutoEllipsis = true;
            _list.BackColor = Card;
            _list.ForeColor = Ink;
            _list.BorderStyle = BorderStyle.None;
            _list.IntegralHeight = false;
            _list.HorizontalScrollbar = true;
            _list.Items.AddRange(games.Select(g => Display(g)).ToArray());
            _progress.Maximum = games.Length;
            _progress.Visible = false;
            _agree.Text = L("I understand the risk and want to unlock achievements in all listed games.",
                "Я понимаю риск и хочу открыть достижения во всех перечисленных играх.");
            _start = new ActionButton(L("Start unlocking", "Начать открытие"), Start, ButtonKind.Risk) { Enabled = false };
            _agree.CheckedChanged += (_, __) => _start.Enabled = _agree.Checked && !_running;
            _close = new ActionButton(L("Cancel", "Отмена"), StopOrClose);
            _copy = new ActionButton(L("Copy report", "Скопировать отчёт"), CopyReport) { Visible = false };
            Place(title, 24, 21, 488, 28);
            Place(total, 520, 22, 164, 28);
            Place(warning, 24, 58, 660, 62);
            Place(_status, 24, 126, 660, 30);
            Place(_list, 38, 169, 632, 188);
            Place(_progress, 24, 381, 660, 8);
            Place(_agree, 24, 403, 660, 36);
            Place(_copy, 24, 460, 200, 42);
            Place(_start, 496, 460, 188, 42);
            Place(_close, 320, 460, 164, 42);
            Controls.AddRange(new Control[] { title, total, warning, _list, _status, _progress, _agree, _start, _close, _copy });
            ActiveControl = _close;
            CancelButton = _close;
            _close.DialogResult = DialogResult.None;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Box(e.Graphics, new Rectangle(Px(24), Px(157), Px(660), Px(212)), 10, Card, Line);
        }

        private static string Display(GameInfo game) => $"{game.Name}   ·   AppID {game.AppId}";

        private void StopOrClose()
        {
            if (!_running) { Close(); return; }
            _stop.Cancel();
            _close.Enabled = false;
            _status.Text = L("Stopping after the current game…", "Остановка после текущей игры…");
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_running && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                StopOrClose();
            }
            base.OnFormClosing(e);
        }

        private async void Start()
        {
            if (_running || !_agree.Checked || !_start.Enabled) return;
            _running = _progress.Visible = true;
            _start.Enabled = _start.Visible = _agree.Visible = false;
            _close.Text = L("Stop", "Остановить");
            Place(_close, 496, 460, 188, 42);
            int unlocked = 0, skipped = 0, failed = 0;
            for (int i = 0; i < _games.Length && !_stop.IsCancellationRequested; i++)
            {
                var game = _games[i];
                _status.Text = $"{i + 1} / {_games.Length}    ·    {game.Name}";
                _list.SelectedIndex = i;
                BatchResult result;
                try { result = await _run(game.Id, _owner, _stop.Token); }
                catch (Exception)
                {
                    if (IsDisposed) return;
                    result = new BatchResult(Outcome.Failed);
                    _stop.Cancel();
                }
                if (IsDisposed) return;
                string detail = result.Status switch
                {
                    Outcome.Verified => L($"Verified +{result.Count}", $"Проверено +{result.Count}"),
                    Outcome.Skipped => L("Nothing to unlock", "Нечего открывать"),
                    Outcome.Unavailable => L("Unavailable", "Недоступно"),
                    Outcome.Cancelled => L("Stopped", "Остановлено"),
                    Outcome.SessionChanged => L("Steam account changed", "Аккаунт изменился"),
                    Outcome.Unconfirmed => L("Check in Steam", "Проверьте в Steam"),
                    _ => L("Error", "Ошибка")
                };
                _list.Items[i] = detail + "    ·    " + Display(game);
                _progress.Value = i + 1;
                if (result.Status == Outcome.Cancelled || result.Status == Outcome.SessionChanged) _stop.Cancel();
                else if (result.Status == Outcome.Verified) unlocked += result.Count;
                else if (result.Status == Outcome.Skipped) skipped++;
                else failed++;
            }
            _running = false;
            _list.ClearSelected();
            _status.Text = (_stop.IsCancellationRequested ? L("Stopped", "Остановлено") : L("Finished", "Готово"))
                + $"   {_progress.Value} / {_games.Length}    ·    " + L($"Verified +{unlocked}    ·    Skipped {skipped}    ·    Issues {failed}",
                    $"Открыто +{unlocked}    ·    Пропущено {skipped}    ·    Проблем {failed}");
            _close.Enabled = _copy.Visible = true;
            _close.Text = L("Close", "Закрыть");
        }

        private void CopyReport()
        {
            try
            {
                Clipboard.SetText(_status.Text + Environment.NewLine +
                    string.Join(Environment.NewLine, _list.Items.Cast<string>().Take(_progress.Value)));
                _copy.Text = L("Copied", "Скопировано");
            }
            catch (ExternalException) { _copy.Text = L("Clipboard busy", "Буфер занят"); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed) { _stop.Cancel(); _stop.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
