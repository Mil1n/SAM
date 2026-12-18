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
using SAM.Game.Stats;
using SAM.Shared;
using static SAM.Shared.Preferences;
using static SAM.Shared.Ui;

namespace SAM.Game
{
    internal sealed class AchievementList : VirtualList
    {
        private List<AchievementInfo> _rows = new();
        public uint GameId { get; set; }
        public event Action<AchievementInfo> Toggle;
        protected override int ColumnWidth => 0;
        protected override int RowHeight(int width) => 86;

        public void ShowRows(List<AchievementInfo> rows, bool reset)
        {
            _rows = rows;
            SetCount(rows.Count, reset);
        }

        protected override string Describe(int index) => _rows[index].Name + " " + _rows[index].Description;
        protected override void Activate(int index, Keys key, Point? point) => Toggle?.Invoke(_rows[index]);

        protected override void DrawItem(Graphics g, int index, Rectangle rect, bool hover, bool selected)
        {
            var a = _rows[index];
            var card = Rectangle.Inflate(rect, -Px(2), -Px(4));
            Box(g, card, 10, hover ? Hover : a.IsModified ? Tint : Card, selected ? Accent : a.IsModified ? Accent : Line);
            int center = card.Y + card.Height / 2;
            var check = new Rectangle(card.X + Px(18), center - Px(10), Px(20), Px(20));
            var color = a.IsProtected ? Muted : Accent;
            Box(g, check, 5, a.Selected ? color : Page, a.Selected ? color : Muted);
            if (a.Selected)
            {
                using var pen = new Pen(Page, Px(2)) { LineJoin = LineJoin.Round };
                g.DrawLines(pen, new[] { new Point(check.X + Px(4), center), new Point(check.X + Px(8), center + Px(4)),
                    new Point(check.X + Px(15), center - Px(5)) });
            }

            var art = new Rectangle(card.Left + Px(56), center - Px(27), Px(54), Px(54));
            var image = string.IsNullOrEmpty(a.Icon) ? null :
                Images.Get($"https://cdn.steamstatic.com/steamcommunity/public/images/apps/{GameId}/{a.Icon}");
            if (image != null) g.DrawImage(image, art);
            else
            {
                Box(g, art, 8, Page);
                Trophy(g, art.Left + Px(6), art.Top + Px(6));
            }

            int textX = art.Right + Px(16);
            int width = card.Right - textX - Px(196);
            Label(g, a.Name, Heading, Ink, new Rectangle(textX, center - Px(24), width, Px(25)));
            Label(g, string.IsNullOrWhiteSpace(a.Description) ? a.Id : a.Description, Body, Muted,
                new Rectangle(textX, center + Px(1), width, Px(25)));
            string state = a.IsModified ? (a.Selected ? L("Unlock", "Открыть") : L("Lock", "Закрыть")) :
                a.IsAchieved ? L("Unlocked", "Открыто") : L("Locked", "Закрыто");
            string details = a.IsProtected ? L("Protected", "Защищено") :
                a.UnlockTime?.ToString("g") ?? (a.Definition.IsHidden ? L("Hidden", "Скрытое") : "");
            int right = card.Right - Px(188);
            Label(g, state, Strong, a.IsModified ? Warning : a.IsAchieved ? Accent : Muted,
                new Rectangle(right, center - Px(details.Length == 0 ? 12 : 23), Px(168), Px(24)), TextFormatFlags.Right);
            Label(g, details, Small, Muted, new Rectangle(right, center, Px(168), Px(23)), TextFormatFlags.Right);
        }
    }
}
