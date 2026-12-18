using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SAM.Shared;
using static SAM.Shared.Preferences;
using static SAM.Shared.Ui;

namespace SAM.Picker
{
    partial class GamePicker
    {
        private readonly GameGrid _grid = new();
        private readonly SearchBox _search = new();
        private readonly Timer _timer = new() { Interval = 120 };
        private readonly ContextMenuStrip _types = new();
        private ActionButton _all, _favorites, _local, _typeMenu, _open, _theme, _language, _refresh;
        private readonly Label _status = new() { TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        private readonly Label _count = new() { TextAlign = ContentAlignment.MiddleRight };

        private void InitializeComponent()
        {
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            ResizeRedraw = true;
            Font = Body;
            StartPosition = FormStartPosition.CenterScreen;
            Icon = (Icon)new ComponentResourceManager(typeof(GamePicker)).GetObject("$this.Icon");
            MinimumSize = new Size(Px(800), Px(540));
            ClientSize = new Size(Math.Min(Px(1030), Screen.PrimaryScreen.WorkingArea.Width - Px(24)),
                Math.Min(Px(766), Screen.PrimaryScreen.WorkingArea.Height - Px(48)));
            KeyPreview = true;
            _all = new ActionButton("", () => SelectView(LibraryView.All), ButtonKind.Tab);
            _favorites = new ActionButton("", () => SelectView(LibraryView.Favorites), ButtonKind.Tab);
            _local = new ActionButton("", () => SelectView(LibraryView.Local), ButtonKind.Tab);
            _typeMenu = new ActionButton("", () => _types.Show(_typeMenu, 0, _typeMenu.Height));
            _open = new ActionButton("", OpenSelected, ButtonKind.Primary);
            _language = new ActionButton("", ToggleLanguage);
            _theme = new ActionButton("", ToggleTheme);
            _refresh = new ActionButton("", LoadGames);
            _grid.OpenGame += Open;
            _grid.ToggleFavorite += ToggleFavorite;
            _search.Input.TextChanged += (_, __) => Filter(true);
            _search.Input.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; OpenSelected(); }
                if (e.KeyCode == Keys.Down) { e.SuppressKeyPress = true; _grid.Focus(); }
            };
            _timer.Tick += (_, __) => Poll();
            KeyDown += (_, e) =>
            {
                if (e.Control && e.KeyCode == Keys.F) { _search.Input.Focus(); _search.Input.SelectAll(); e.SuppressKeyPress = true; }
                if (e.KeyCode == Keys.F5 && _refresh.Enabled) LoadGames();
            };
            Controls.AddRange(new Control[] { _search, _open, _all, _local, _favorites, _typeMenu,
                _grid, _refresh, _language, _theme, _status, _count });
            _count.Font = Strong;
            _status.Font = Body;
            Resize += (_, __) => LayoutPicker();
            ApplyStyle();
            LayoutPicker();
            ResumeLayout();
        }

        private void LayoutPicker()
        {
            int w = Units(ClientSize.Width), h = Units(ClientSize.Height);
            Place(_language, w - 372, 26, 54, 36);
            Place(_theme, w - 308, 26, 134, 36);
            Place(_refresh, w - 164, 26, 134, 36);
            Place(_search, 30, 94, w - 220, 44);
            Place(_open, w - 178, 94, 148, 44);
            Place(_all, 30, 154, 110, 36);
            Place(_local, 146, 154, 146, 36);
            Place(_favorites, 298, 154, 130, 36);
            Place(_typeMenu, w - 178, 154, 148, 36);
            Place(_grid, 22, 200, w - 28, h - 252);
            Place(_status, 30, h - 48, w - 252, 42);
            Place(_count, w - 222, h - 48, 192, 42);
        }

        private void ApplyStyle()
        {
            BackColor = Page;
            ForeColor = Ink;
            _grid.BackColor = Page;
            _search.ApplyTheme();
            _status.ForeColor = Muted;
            _count.ForeColor = Accent;
            _types.BackColor = Card;
            _types.ForeColor = Ink;
            _types.RenderMode = ToolStripRenderMode.System;
            Text = "Steam Achievement Manager 7.1";
            _language.Text = Russian ? "EN" : "RU";
            _theme.Text = Dark ? L("Light theme", "Светлая тема") : L("Dark theme", "Тёмная тема");
            _refresh.Text = L("Refresh", "Обновить");
            _all.Text = L("All games", "Все игры");
            _local.Text = L("Installed", "Установлены");
            _favorites.Text = L("Favorites", "Избранное");
            _typeMenu.Text = L("Game types  ▾", "Типы игр  ▾");
            _open.Text = L("Open game", "Открыть игру");
            _search.Hint = L("Search by name or enter an AppID", "Найти игру по названию или ввести AppID");
            _types.Items.Clear();
            AddType("normal", L("Games", "Игры"));
            AddType("demo", L("Demos", "Демоверсии"));
            AddType("mod", L("Mods", "Модификации"));
            AddType("junk", L("Other", "Прочее"));
            Filter(false);
            Invalidate(true);
        }

        private void AddType(string type, string name)
        {
            var item = new ToolStripMenuItem(name) { CheckOnClick = true, Checked = _allowed.Contains(type) };
            item.CheckedChanged += (_, __) =>
            {
                if (item.Checked) _allowed.Add(type);
                else _allowed.Remove(type);
                Filter(true);
            };
            _types.Items.Add(item);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Box(g, new Rectangle(Px(30), Px(22), Px(48), Px(48)), 12, Tint);
            Trophy(g, Px(33), Px(25));
            Label(g, L("Library", "Библиотека"), Title, Ink, new Rectangle(Px(94), Px(15), Px(290), Px(37)));
            Label(g, "Steam Achievement Manager   /   7.1", Small, Muted,
                new Rectangle(Px(95), Px(50), Px(300), Px(23)));
            using var pen = new Pen(Line);
            g.DrawLine(pen, Px(30), ClientSize.Height - Px(52), ClientSize.Width - Px(30), ClientSize.Height - Px(52));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                _stop.Cancel();
                _timer.Dispose();
                _types.Dispose();
                _stop.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
