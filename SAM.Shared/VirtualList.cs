using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static SAM.Shared.Ui;

namespace SAM.Shared
{
    internal abstract class VirtualList : Control
    {
        private readonly VScrollBar _scroll = new() { Dock = DockStyle.Right, TabStop = false };
        private readonly ToolTip _tip = new() { AutoPopDelay = 12000 };
        private int _columns = 1;
        private int _rowHeight;
        private int _itemWidth;
        private int _count;
        private int _hover = -1;
        protected readonly Artwork Images;
        public int Current { get; private set; } = -1;
        public string EmptyText { get; set; }
        protected abstract int ColumnWidth { get; }
        protected abstract int RowHeight(int width);
        protected abstract void DrawItem(Graphics g, int index, Rectangle rect, bool hover, bool selected);
        protected abstract void Activate(int index, Keys key, Point? point);
        protected abstract string Describe(int index);

        protected VirtualList()
        {
            SetStyle(ControlStyles.Selectable | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            Controls.Add(_scroll);
            _scroll.ValueChanged += (_, __) => { _hover = -1; Invalidate(); };
            Images = new Artwork(this);
            AccessibleRole = AccessibleRole.List;
            TabStop = true;
        }

        protected void SetCount(int count, bool reset)
        {
            _count = count;
            _hover = -1;
            if (reset) _scroll.Value = 0;
            Current = count == 0 ? -1 : reset ? 0 : Math.Max(0, Math.Min(Current, count - 1));
            LayoutItems();
            AccessibleName = Current >= 0 ? Describe(Current) : EmptyText;
        }

        private void LayoutItems()
        {
            int width = Math.Max(1, Width - _scroll.Width);
            _columns = ColumnWidth == 0 ? 1 : Math.Max(1, width / Px(ColumnWidth));
            _itemWidth = width / _columns;
            _rowHeight = Px(RowHeight(Units(_itemWidth)));
            int content = (_count + _columns - 1) / _columns * _rowHeight;
            _scroll.Value = Math.Min(_scroll.Value, Math.Max(0, content - Height));
            _scroll.Maximum = Math.Max(0, content - 1);
            _scroll.LargeChange = Math.Max(1, Height);
            _scroll.SmallChange = _rowHeight;
            _scroll.Visible = content > Height;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_scroll != null) LayoutItems();
        }

        private Rectangle BoundsAt(int index) => new(index % _columns * _itemWidth,
            index / _columns * _rowHeight - _scroll.Value, _itemWidth, _rowHeight);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Page);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_count == 0)
            {
                Label(g, EmptyText, Heading, Muted, ClientRectangle, TextFormatFlags.HorizontalCenter);
                return;
            }

            for (int i = _scroll.Value / _rowHeight * _columns; i < _count; i++)
            {
                var box = BoundsAt(i);
                if (box.Top >= Height) break;
                if (box.IntersectsWith(e.ClipRectangle)) DrawItem(g, i, box, i == _hover, i == Current && Focused);
            }
        }

        private void ScrollTo(int y) => _scroll.Value = Math.Max(0, Math.Min(y, _scroll.Maximum + 1 - Height));

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            ScrollTo(_scroll.Value - Math.Sign(e.Delta) * Math.Max(Px(70), _rowHeight / 2));
            base.OnMouseWheel(e);
        }

        private int Hit(Point pt)
        {
            if (_itemWidth <= 0 || pt.X >= _itemWidth * _columns || pt.X < 0 || pt.Y < 0) return -1;
            int index = (pt.Y + _scroll.Value) / _rowHeight * _columns + pt.X / _itemWidth;
            return index < _count ? index : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hit = Hit(e.Location);
            if (_hover != hit)
            {
                _hover = hit;
                _tip.SetToolTip(this, hit >= 0 ? Describe(hit) : null);
                Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            int hit = Hit(e.Location);
            if (hit < 0 || e.Button != MouseButtons.Left || e.Clicks != 1) return;
            Current = hit;
            var bounds = BoundsAt(hit);
            AccessibleName = Describe(hit);
            Activate(hit, Keys.None, new Point(e.X - bounds.Left, e.Y - bounds.Top));
            Invalidate();
        }

        protected override bool IsInputKey(Keys key) => key == Keys.Enter || key == Keys.Left ||
            key == Keys.Right || key == Keys.Up || key == Keys.Down || base.IsInputKey(key);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Current < 0) return;
            int page = Math.Max(1, Height / _rowHeight) * _columns;
            int next = e.KeyCode switch
            {
                Keys.Home => 0,
                Keys.End => _count - 1,
                Keys.PageDown => Current + page,
                Keys.PageUp => Current - page,
                Keys.Up => Current - _columns,
                Keys.Down => Current + _columns,
                Keys.Left => Current - 1,
                Keys.Right => Current + 1,
                _ => Current,
            };
            Current = Math.Min(_count - 1, Math.Max(0, next));
            var bounds = BoundsAt(Current);
            if (bounds.Top < 0) ScrollTo(_scroll.Value + bounds.Top);
            if (bounds.Bottom > Height) ScrollTo(_scroll.Value + bounds.Bottom - Height);
            AccessibleName = Describe(Current);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                Activate(Current, e.KeyCode, null);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                _tip.Dispose();
                Images.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
