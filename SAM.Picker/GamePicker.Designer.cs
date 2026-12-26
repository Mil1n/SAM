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
        private ActionButton _all, _favorites, _local, _free, _cards, _batch, _typeMenu, _open, _theme, _language, _refresh;
        private ActionButton _badges, _inventory;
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
            _free = new ActionButton("", () => SelectView(LibraryView.Free), ButtonKind.Tab);
            _cards = new ActionButton("", () => SelectView(LibraryView.Cards), ButtonKind.Tab);
            _badges = new ActionButton("", () => Visit(CardLinks.Badges));
            _inventory = new ActionButton("", () => Visit(CardLinks.Inventory));
            _batch = new ActionButton("", ShowBatch, ButtonKind.Risk);
            _typeMenu = new ActionButton("", () =>
            {
                if (InStore) Visit(StoreOffers.Browse);
                else if (InCards) { _knownCardsOnly = !_knownCardsOnly; Filter(true); }
                else _types.Show(_typeMenu, 0, _typeMenu.Height);
            });
            _open = new ActionButton("", OpenSelected, ButtonKind.Primary);
            _language = new ActionButton("", ToggleLanguage);
            _theme = new ActionButton("", ToggleTheme);
            _refresh = new ActionButton("", Reload);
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
                if (e.KeyCode == Keys.F5 && _refresh.Enabled) Reload();
            };
            Controls.AddRange(new Control[] { _search, _open, _all, _local, _favorites, _free, _cards, _batch, _badges, _inventory, _typeMenu,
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
            Place(_search, 30, 94, w - 260, 44);
            Place(_open, w - 218, 94, 188, 44);
            int gap = Math.Min(18, Math.Max(2, (w - 774) / 5));
            int x = 30;
            void Tab(ActionButton button, int width)
            {
                Place(button, x, 154, width, 36);
                x += width + gap;
            }
            Tab(_all, 91);
            Tab(_local, 130);
            Tab(_favorites, 116);
            Tab(_free, 107);
            Tab(_cards, 108);
            Place(_typeMenu, w - 178, 154, 148, 36);
            Place(_grid, 22, 200, w - 28, h - 252);
            Place(_batch, w - 350, h - 45, 320, 38);
            Place(_badges, w - 350, h - 45, 154, 38);
            Place(_inventory, w - 184, h - 45, 154, 38);
            int right = InStore ? w - 30 : w - 362;
            Place(_status, 30, h - 48, right - 235, 42);
            Place(_count, right - 200, h - 48, 200, 42);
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
            Text = "Steam Achievement Manager 7.3";
            _language.Text = Russian ? "EN" : "RU";
            _theme.Text = Dark ? L("Light theme", "Светлая тема") : L("Dark theme", "Тёмная тема");
            _refresh.Text = L("Refresh", "Обновить");
            _all.Text = L("All games", "Все игры");
            _local.Text = L("Installed", "Установлены");
            _favorites.Text = L("Favorites", "Избранное");
            _free.Text = L("Free games", "Бесплатно");
            _cards.Text = L("Cards", "Карточки");
            _badges.Text = L("Badges ↗", "Значки ↗");
            _inventory.Text = L("Inventory ↗", "Инвентарь ↗");
            _batch.Text = L("Unlock across all games (Warning)", "Открыть всё во всех играх (Риск)");
            ViewLabels();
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
            Label(g, "Steam Achievement Manager   /   7.3", Small, Muted,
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
