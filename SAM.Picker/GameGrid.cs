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
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SAM.Shared;
using static SAM.Shared.Preferences;
using static SAM.Shared.Ui;

namespace SAM.Picker
{
    internal sealed class GameGrid : VirtualList
    {
        private List<GameInfo> _items = new();
        private int _width;
        private bool _cards;
        public event Action<GameInfo> OpenGame;
        public event Action<GameInfo> ToggleFavorite;

        public void ShowGames(List<GameInfo> games, bool reset, bool cards = false)
        {
            _cards = cards;
            _items = games;
            SetCount(_items.Count, reset);
        }

        protected override int ColumnWidth => 210;
        protected override int RowHeight(int width)
        {
            _width = Px(width);
            return (width - 16) * 69 / 184 + 83;
        }

        protected override string Describe(int index) => _items[index].Name;

        protected override void Activate(int index, Keys key, Point? point)
        {
            if (key == Keys.Space || point.HasValue && point.Value.X >= _width - Px(52)
                && point.Value.Y >= Px(Units(_width) - 16) * 69 / 184 + Px(7))
                ToggleFavorite?.Invoke(_items[index]);
            else OpenGame?.Invoke(_items[index]);
        }

        protected override void DrawItem(Graphics g, int index, Rectangle rect, bool hover, bool selected)
        {
            var game = _items[index];
            var card = Rectangle.Inflate(rect, -Px(8), -Px(8));
            Box(g, card, 12, hover ? Hover : Card, selected || hover ? Accent : Line);
            var art = new Rectangle(card.X + Px(2), card.Y + Px(2), card.Width - Px(4), card.Height - Px(67));
            var image = Images.Get(game.ImageUrl);
            var state = g.Save();
            using (var crop = new GraphicsPath())
            {
                int d = Px(20);
                crop.AddArc(art.Left, art.Top, d, d, 180, 90);
                crop.AddArc(art.Right - d, art.Top, d, d, 270, 90);
                crop.AddLine(art.Right, art.Bottom, art.Left, art.Bottom);
                crop.CloseFigure();
                g.SetClip(crop, CombineMode.Intersect);
                if (image != null) g.DrawImage(image, art);
                else DrawPlaceholder(g, art, game);
            }
            g.Restore(state);

            Label(g, game.Name, Strong, Ink, new Rectangle(card.X + Px(14), art.Bottom + Px(7),
                card.Width - Px(58), Px(23)));
            bool offer = game.Offer != OfferKind.None;
            string detail = offer ? L("View on Steam ↗", "Получить в Steam ↗") :
                _cards && !game.HasCards ? L("Support unknown", "Нет данных о картах") : "AppID " + game.AppId;
            Label(g, detail, Small, offer ? Accent : Muted, new Rectangle(card.X + Px(14),
                art.Bottom + Px(30), card.Width - Px(55), Px(23)));
            if (game.Installed || offer || _cards && game.HasCards)
            {
                bool promo = game.Offer == OfferKind.Giveaway;
                string text = promo ? L("−100%  ·  Giveaway", "−100%  ·  Раздача") :
                    offer ? L("Free", "Бесплатно") : _cards && game.HasCards ? L("Trading cards", "С карточками") :
                    L("Installed", "На диске");
                int labelWidth = TextRenderer.MeasureText(g, text, Small).Width + Px(12);
                var pos = new Rectangle(art.X + Px(9), art.Y + Px(8), labelWidth, Px(22));
                Box(g, pos, 6, Hex(0x10232c));
                Label(g, text, Small, promo ? Hex(0xffc362) : Hex(0x88f2ce), pos, TextFormatFlags.HorizontalCenter);
            }
            DrawStar(g, card.Right - Px(26), art.Bottom + Px(27), game.Favorite);
        }

        private static void DrawStar(Graphics g, int x, int y, bool filled)
        {
            var vertices = new PointF[10];
            for (int i = 0; i < vertices.Length; i++)
            {
                double angle = Math.PI * i / 5 - Math.PI / 2;
                float r = Px(i % 2 == 0 ? 10 : 5);
                vertices[i] = new PointF(x + (float)Math.Cos(angle) * r, y + (float)Math.Sin(angle) * r);
            }
            using var brush = new SolidBrush(Warning);
            using var pen = new Pen(filled ? Warning : Muted, Px(2)) { LineJoin = LineJoin.Round };
            if (filled) g.FillPolygon(brush, vertices);
            g.DrawPolygon(pen, vertices);
        }

        private static readonly Color[] Colors = { Hex(0x235f75), Hex(0x524592), Hex(0x813e64),
            Hex(0x216155), Hex(0x995539), Hex(0x395c92) };

        private static void DrawPlaceholder(Graphics g, Rectangle rect, GameInfo game)
        {
            var color = Colors[game.Id % Colors.Length];
            using var bg = new LinearGradientBrush(rect, Hex(0x131b33), color, 80f);
            g.FillRectangle(bg, rect);
            // A stable landscape for games without a capsule or a cached image.
            var random = new Random((int)game.Id);
            using var sun = new SolidBrush(Color.FromArgb(206, 255, 242, 205));
            int diameter = rect.Height * random.Next(27, 55) / 100;
            int x = rect.Left + rect.Width * random.Next(32, 75) / 100;
            g.FillEllipse(sun, x, rect.Top + rect.Height / 5, diameter, diameter);
            for (int layer = 0; layer < 3; layer++)
            {
                var points = new Point[12];
                for (int i = 0; i < 10; i++)
                {
                    int height = random.Next(28, 73) - layer * 12;
                    points[i] = new Point(rect.Left + rect.Width * i / 9, rect.Bottom - height * rect.Height / 100);
                }
                points[10] = new Point(rect.Right, rect.Bottom);
                points[11] = new Point(rect.Left, rect.Bottom);
                using var ridge = new SolidBrush(Color.FromArgb(95 + layer * 44, Hex(0x0d1529)));
                g.FillPolygon(ridge, points);
            }
        }
    }
}
