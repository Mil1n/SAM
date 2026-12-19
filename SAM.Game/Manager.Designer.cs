using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SAM.Shared;
using static SAM.Shared.Preferences;
using static SAM.Shared.Ui;

namespace SAM.Game
{
    partial class Manager
    {
        private readonly AchievementList _list = new();
        private readonly StatGrid _stats = new();
        private readonly CheckBox _agreement = new();
        private readonly Timer _timer = new() { Interval = 100 };
        private readonly SearchBox _search = new();
        private readonly ContextMenuStrip _actions = new();
        private readonly ActionButton[] _filters = new ActionButton[4];
        private readonly Label _status = new() { TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private ActionButton _achievementsTab, _statsTab, _unlock, _bulk, _reload, _store, _discard, _reset;

        private void InitializeComponent()
        {
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Page;
            ForeColor = Ink;
            Font = Body;
            StartPosition = FormStartPosition.CenterScreen;
            Text = _game.Name + "   ·   Steam Achievement Manager 7.2";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            MinimumSize = new Size(Px(870), Px(570));
            ClientSize = new Size(Math.Min(Px(1030), Screen.PrimaryScreen.WorkingArea.Width - Px(24)),
                Math.Min(Px(740), Screen.PrimaryScreen.WorkingArea.Height - Px(48)));
            KeyPreview = true;
            _list.GameId = _game.Id;
            _list.Toggle += Toggle;
            _search.Hint = L("Find an achievement", "Найти достижение");
            _search.Input.TextChanged += (_, __) => Filter(true);
            _search.Input.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Enter) { _list.Focus(); e.SuppressKeyPress = true; }
            };
            _achievementsTab = new ActionButton("", () => SelectTab(false), ButtonKind.Tab);
            _statsTab = new ActionButton("", () => SelectTab(true), ButtonKind.Tab);
            _reload = new ActionButton(L("Refresh", "Обновить"), Reload);
            _reset = new ActionButton(L("Reset stats", "Сбросить данные"), ResetStats, ButtonKind.Danger);
            _store = new ActionButton("", Review, ButtonKind.Primary);
            _discard = new ActionButton(L("Discard", "Отменить"), Discard);
            _unlock = new ActionButton("", () => SetVisible(true), ButtonKind.Primary);
            _bulk = new ActionButton(L("More  ▾", "Ещё  ▾"), () => _actions.Show(_bulk, 0, _bulk.Height));
            _actions.Items.Add(L("Lock visible", "Закрыть видимые"), null, (_, __) => SetVisible(false));
            _actions.Items.Add(L("Invert visible", "Инвертировать видимые"), null, (_, __) => SetVisible(null));
            var names = new[] { L("All", "Все"), L("Locked", "Закрытые"), L("Unlocked", "Открытые"), L("Edited", "Изменены") };
            for (int i = 0; i < _filters.Length; i++)
            {
                var filter = (AchievementFilter)i;
                _filters[i] = new ActionButton(names[i], () => { _filter = filter; Filter(true); }, ButtonKind.Tab);
            }
            _agreement.Text = L("Allow editing values. Some changes cannot be undone.",
                "Разрешить редактирование значений. Некоторые изменения нельзя отменить.");
            _agreement.CheckedChanged += (_, __) => _stats.SetEditing(_agreement.Checked);
            _stats.CurrentCellDirtyStateChanged += (_, __) => UpdateControls();
            _stats.EditResult += error =>
            {
                ShowStatus(error ?? "", error != null);
                UpdateControls();
            };
            _timer.Tick += (_, __) => Poll();
            KeyDown += (_, e) =>
            {
                if (e.Control && e.KeyCode == Keys.F && !_showStats)
                {
                    _search.Input.Focus();
                    _search.Input.SelectAll();
                    e.SuppressKeyPress = true;
                }
                if (e.Control && e.KeyCode == Keys.S) { Review(); e.SuppressKeyPress = true; }
                if (e.KeyCode == Keys.F5) Reload();
            };
            Controls.AddRange(new Control[] { _achievementsTab, _statsTab, _reload, _reset, _search, _unlock, _bulk,
                _list, _agreement, _stats, _status, _discard, _store });
            Controls.AddRange(_filters);
            Resize += (_, __) => LayoutEditor();
            LayoutEditor();
            SelectTab(false);
            ResumeLayout();
        }

        private void LayoutEditor()
        {
            int w = Units(ClientSize.Width), h = Units(ClientSize.Height);
            Place(_achievementsTab, 30, 94, 186, 36);
            Place(_statsTab, 222, 94, 176, 36);
            Place(_unlock, w - 386, 94, 224, 36);
            Place(_reset, w - 334, 94, 172, 36);
            Place(_reload, w - 150, 94, 120, 36);
            Place(_search, 30, 148, w - 614, 40);
            int x = w - 572;
            int[] widths = { 61, 110, 110, 110 };
            for (int i = 0; i < widths.Length; i++)
            {
                Place(_filters[i], x, 148, widths[i], 40);
                x += widths[i] + 3;
            }
            Place(_bulk, w - 164, 148, 134, 40);
            Place(_list, 28, 198, w - 39, h - 274);
            Place(_agreement, 30, 146, w - 60, 42);
            Place(_stats, 30, 198, w - 60, h - 274);
            Place(_status, 30, h - 66, w - 410, 60);
            Place(_discard, w - 370, h - 56, 122, 40);
            Place(_store, w - 236, h - 56, 206, 40);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = ClientSize.Width;
            Box(g, new Rectangle(Px(30), Px(22), Px(48), Px(48)), 12, Tint);
            Trophy(g, Px(33), Px(25));
            Label(g, _game.Name, Title, Ink, new Rectangle(Px(94), Px(15), w - Px(430), Px(37)));
            Label(g, $"AppID {_game.Id}    /    Steam Achievement Manager", Small, Muted,
                new Rectangle(Px(95), Px(50), w - Px(430), Px(23)));
            int total = _data.Achievements.Count;
            double progress = total == 0 ? 0 : (double)_unlocked / total;
            int x = w - Px(300);
            Label(g, $"{_unlocked} / {total}  " + L("unlocked", "открыто"), Body, Muted,
                new Rectangle(x, Px(18), Px(211), Px(32)));
            Label(g, progress.ToString("P0"), Strong, Accent, new Rectangle(w - Px(100), Px(18), Px(70), Px(32)), TextFormatFlags.Right);
            Box(g, new Rectangle(x, Px(54), Px(270), Px(8)), 4, Line);
            if (progress > 0) Box(g, new Rectangle(x, Px(54), Math.Max(Px(4), (int)(Px(270) * progress)), Px(8)), 4, Accent);
            using var pen = new Pen(Line);
            g.DrawLine(pen, Px(30), ClientSize.Height - Px(70), w - Px(30), ClientSize.Height - Px(70));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                _timer.Dispose();
                _actions.Dispose();
                _game.Received -= OnReceived;
                _game.Stored -= OnStored;
            }
            base.Dispose(disposing);
        }
    }
}
