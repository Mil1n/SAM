using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SAM.Shared;
using static SAM.Shared.Preferences;
using static SAM.Shared.Ui;

namespace SAM.Picker
{
    internal static class CardLinks
    {
        private const string Community = "steam://openurl/https://steamcommunity.com/my/";
        public const string Badges = Community + "badges/";
        public const string Inventory = Community + "inventory/#753_6";
        public static string Badge(uint id) => Community + "gamecards/" + id + "/";
        public static string Play(uint id) => "steam://rungameid/" + id;
    }

    internal sealed class CardDialog : Form
    {
        private readonly GameInfo _game;
        private readonly ulong _owner;
        private readonly IGameLibrary _library;
        private readonly Action<string> _visit;
        private readonly Func<ulong, uint, CancellationToken, Task<CardCount>> _read;
        private readonly CardWorker.Launch _launch;
        private readonly CancellationTokenSource _closed = new();
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
        private readonly Stopwatch _elapsed = new();
        private readonly Stopwatch _sinceCheck = new();
        private readonly ActionButton _play, _start, _check;
        private readonly ActionButton[] _times = new ActionButton[4];
        private static readonly int[] Minutes = { 30, 60, 120, 240 };
        private readonly Label _status, _counts, _detail;
        private readonly CheckBox _auto, _consent;
        private CancellationTokenSource _session;
        private int _minutes = 60;
        private int? _baseline;
        private bool _reading, _closing, _lost;

        public CardDialog(GameInfo game, ulong owner, IGameLibrary library, Action<string> visit,
            Func<ulong, uint, CancellationToken, Task<CardCount>> read, CardWorker.Launch launch)
        {
            _game = game;
            _owner = owner;
            _library = library;
            _visit = visit;
            _read = read;
            _launch = launch;

            Text = L("Steam Trading Cards", "Коллекционные карточки Steam");
            Font = Body;
            ForeColor = Ink;
            BackColor = Page;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Px(724), Px(548));

            Label LineOfText(string text, int x, int y, int w, int h, Font font, Color color)
            {
                var label = new Label { Text = text, AutoEllipsis = true, Font = font, ForeColor = color,
                    TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
                Place(label, x, y, w, h);
                Controls.Add(label);
                return label;
            }
            ActionButton Button(string text, Action action, int x, int y, int w, ButtonKind kind = ButtonKind.Normal)
            {
                var button = new ActionButton(text, action, kind);
                Place(button, x, y, w, 38);
                Controls.Add(button);
                return button;
            }
            CheckBox Option(string text, int y, int width)
            {
                var box = new CheckBox { Text = text };
                Place(box, 28, y, width, 30);
                Controls.Add(box);
                return box;
            }

            LineOfText(game.Name, 90, 15, 364, 35, Title, Ink);
            string support = game.HasCards ? L("Trading cards", "С карточками") :
                L("Card support unknown", "Наличие карточек не подтверждено");
            LineOfText("AppID " + game.AppId + "   ·   " + support, 91, 48, 364, 22, Small, Muted);
            Button(L("Badge ↗", "Значок ↗"), () => Open(CardLinks.Badge(game.Id)), 460, 24, 104);
            Button(L("Inventory ↗", "Инвентарь ↗"), () => Open(CardLinks.Inventory), 574, 24, 122);
            LineOfText(L("Play via Steam", "Игра через Steam"), 26, 91, 475, 26, Heading, Ink);
            LineOfText(L("Check your remaining drops on the badge page. Steam decides when cards drop.",
                "Проверьте доступные выпадения на странице значка. Время выдачи карточек определяет Steam."),
                26, 119, 463, 49, Body, Muted);
            _play = Button(game.Installed ? L("Play", "Играть") : L("Launch in Steam", "Запустить в Steam"),
                () => Open(CardLinks.Play(game.Id)), 502, 111, 194, ButtonKind.Primary);

            LineOfText(L("Timed background session", "Фоновый сеанс"), 26, 184, 660, 25, Heading, Ink);
            LineOfText(L("SAM keeps a Steam session open without launching the game. This can add playtime, affect refunds and put the account at risk. Drops are not guaranteed.",
                "SAM поддерживает сеанс Steam без запуска игры. Это может увеличить игровое время, повлиять на возврат средств и создать риск для аккаунта. Выпадение не гарантировано."),
                26, 211, 668, 49, Body, Warning);
            for (int i = 0; i < Minutes.Length; i++)
            {
                int value = Minutes[i];
                string duration = value < 60 ? L("30 min", "30 мин") : (value / 60) + L(" hr", " ч");
                _times[i] = Button(duration, () => Choose(value), 28 + i * 87, 270, 80);
            }
            Choose(_minutes);
            _start = Button(L("Start session", "Начать сеанс"), StartOrStop, 502, 270, 194, ButtonKind.Risk);
            _start.Enabled = false;
            _consent = Option(L("I understand the risk", "Я понимаю риск"), 314, 234);
            _consent.CheckedChanged += (_, __) =>
            {
                if (_session == null) _start.Enabled = !_lost && _consent.Checked;
            };
            _status = LineOfText("", 264, 314, 432, 30, Strong, Accent);
            _status.TextAlign = ContentAlignment.MiddleRight;
            LineOfText(L("Cards in inventory", "Карточки в инвентаре"), 26, 366, 434, 27, Heading, Ink);
            _counts = LineOfText(L("Regular  —      Foil  —", "Обычные  —      Металлические  —"), 26, 395, 458, 27, Strong, Accent);
            _check = Button(L("Check inventory", "Проверить"), CheckInventory, 502, 377, 194);
            _detail = LineOfText(L("Checking requests your public inventory from Steam Community. No login is needed in SAM.",
                "Для проверки SAM запросит открытый инвентарь в Steam Community. Пароль не нужен."),
                26, 426, 668, 48, Body, Muted);
            _auto = Option(L("Check every 3 minutes while this window is open",
                "Проверять каждые 3 минуты, пока окно открыто"), 493, 502);
            _auto.CheckedChanged += (_, __) => { if (_auto.Checked) CheckInventory(); };
            var close = Button(L("Close", "Закрыть"), Close, 566, 488, 130);
            CancelButton = close;
            close.DialogResult = DialogResult.None;
            ActiveControl = close;
            _timer.Tick += (_, __) => Tick();
            Shown += (_, __) => { Tick(); _timer.Start(); };
        }

        private void Choose(int minutes)
        {
            _minutes = minutes;
            for (int i = 0; i < Minutes.Length; i++) _times[i].Selected = Minutes[i] == minutes;
        }

        private bool HasAccess()
        {
            if (_lost || IsDisposed || _closing) return false;
            try
            {
                if (_owner != 0 && _owner == _library.User && _library.Owns(_game.Id)) return true;
            }
            catch (Exception) { /* Stop if Steam is no longer reachable. */ }
            _lost = true;
            _session?.Cancel();
            _closed.Cancel();
            _auto.Checked = false;
            _check.Enabled = _auto.Enabled = _consent.Enabled = _play.Enabled = _start.Enabled = false;
            _counts.Text = _detail.Text = "";
            _status.ForeColor = Warning;
            _status.Text = L("Steam access changed. Reopen this window.", "Доступ изменился. Откройте окно заново.");
            return false;
        }

        private void Open(string url)
        {
            if (HasAccess()) _visit(url);
        }

        private void Tick()
        {
            if (!HasAccess()) return;
            if (_elapsed.IsRunning && _session?.IsCancellationRequested == false)
            {
                var left = TimeSpan.FromMinutes(_minutes) - _elapsed.Elapsed;
                if (left < TimeSpan.Zero) left = TimeSpan.Zero;
                _status.Text = L("Session active   ·   ", "Осталось   ·   ") + left.ToString(@"hh\:mm\:ss");
            }
            if (_auto.Checked && _sinceCheck.Elapsed >= TimeSpan.FromMinutes(3)) CheckInventory();
        }

        private async void StartOrStop()
        {
            if (_session != null) { Stop(); return; }
            if (!_consent.Checked || !HasAccess()) return;
            using var session = new CancellationTokenSource();
            _session = session;
            _play.Enabled = _consent.Enabled = false;
            foreach (var time in _times) time.Enabled = false;
            _start.Text = L("Stop", "Остановить");
            _status.ForeColor = Accent;
            _status.Text = L("Connecting…", "Подключение…");
            var progress = new Progress<CardState>(state =>
            {
                if (!IsDisposed && _session == session && !session.IsCancellationRequested && state == CardState.Running)
                {
                    _elapsed.Restart();
                    Tick();
                }
            });
            CardState outcome;
            try { outcome = await _launch(_game.Id, _owner, _minutes, progress, session.Token); }
            catch (Exception) { outcome = CardState.Failed; }
            _elapsed.Reset();
            _session = null;
            if (IsDisposed) return;
            if (_closing) { Close(); return; }
            if (!HasAccess()) return;
            _start.Text = L("Start session", "Начать сеанс");
            _start.Enabled = _consent.Checked = false;
            _play.Enabled = _consent.Enabled = true;
            foreach (var time in _times) time.Enabled = true;
            _status.ForeColor = outcome is CardState.Stopped or CardState.Finished ? Accent : Warning;
            _status.Text = outcome switch
            {
                CardState.Finished => L("Time is up. Check inventory.", "Время вышло. Проверьте инвентарь."),
                CardState.Stopped => L("Session stopped", "Сеанс остановлен"),
                CardState.SessionChanged => L("Check your Steam connection and account.", "Проверьте подключение и аккаунт Steam."),
                CardState.Unavailable => L("Game unavailable", "Игра недоступна"),
                _ => L("Session failed. Check Steam and SAM.Game.exe.", "Ошибка сеанса. Проверьте Steam и SAM.Game.exe.")
            };
            if (_auto.Checked) CheckInventory();
        }

        private void Stop()
        {
            _start.Enabled = false;
            _status.Text = L("Stopping…", "Остановка…");
            _session?.Cancel();
        }

        private async void CheckInventory()
        {
            if (_reading || !HasAccess()) return;
            _reading = true;
            _check.Enabled = false;
            _detail.ForeColor = Muted;
            _detail.Text = L("Reading Steam inventory…", "Проверка инвентаря Steam…");
            var token = _closed.Token;
            try
            {
                var cards = await _read(_owner, _game.Id, token);
                if (token.IsCancellationRequested || !HasAccess()) return;
                _baseline ??= cards.Total;
                int change = cards.Total - _baseline.Value;
                _counts.Text = L($"Regular  {cards.Regular}     Foil  {cards.Foil}     Total  {cards.Total}",
                    $"Обычные  {cards.Regular}     Металлические  {cards.Foil}     Всего  {cards.Total}");
                _detail.Text = DateTime.Now.ToString("HH:mm") + "   ·   " +
                    L($"Change since first check  {change:+0;-0;0}   ·   Includes trades and purchases.",
                        $"С первой проверки  {change:+0;-0;0}   ·   Учитываются обмены и покупки.");
            }
            catch (Exception)
            {
                if (token.IsCancellationRequested) return;
                _auto.Checked = false;
                _counts.Text = L("Current count unavailable", "Текущее количество неизвестно");
                _detail.ForeColor = Warning;
                _detail.Text = L("Inventory is private or unavailable. Check it in Steam. Automatic checks paused.",
                    "Инвентарь закрыт или недоступен. Проверьте его в Steam. Автопроверка приостановлена.");
            }
            finally
            {
                _reading = false;
                _sinceCheck.Restart();
                if (!token.IsCancellationRequested) _check.Enabled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Line);
            foreach (int top in new[] { 81, 175, 354 })
                g.DrawLine(pen, Px(28), Px(top), Px(696), Px(top));
            Box(g, new Rectangle(Px(28), Px(21), Px(48), Px(48)), 12, Tint);
            Box(g, new Rectangle(Px(39), Px(31), Px(20), Px(24)), 4, Tint, Accent);
            Box(g, new Rectangle(Px(46), Px(36), Px(20), Px(24)), 4, Accent);
            Label(g, "★", Strong, Tint, new Rectangle(Px(46), Px(36), Px(20), Px(24)), TextFormatFlags.HorizontalCenter);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_session != null && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = _closing = true;
                Stop();
            }
            else _closed.Cancel();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                _timer.Dispose();
                _session?.Cancel();
                _closed.Cancel();
                _closed.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
