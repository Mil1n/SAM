using System;
using System.Drawing;
using System.Windows.Forms;
using SAM.Shared;
using static SAM.Shared.Preferences;
using static SAM.Shared.Ui;

namespace SAM.Game
{
    internal sealed class ReviewDialog : Form
    {
        public ReviewDialog(string game, GameData data, bool canSubmit)
        {
            Text = L("Review changes", "Проверка изменений");
            BackColor = Page;
            ForeColor = Ink;
            Font = Body;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(Px(660), Px(476));

            var title = new Label { Text = game + L("    ·    Changes ", "    ·    Правок ") + data.Pending,
                AutoEllipsis = true, Font = Heading };
            Place(title, 24, 20, 612, 28);
            var warning = new Label
            {
                ForeColor = Warning,
                Text = canSubmit ? L("Includes filtered items. Changes to this Steam account may be irreversible.",
                    "Включены скрытые фильтром записи. Изменения в аккаунте могут быть необратимы.") :
                    L("Steam has not confirmed these changes. Reload before editing.",
                        "Steam не подтвердил изменения. Обновите данные перед редактированием.")
            };
            Place(warning, 24, 54, 612, 46);
            var list = new TextBox
            {
                Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical,
                BackColor = Card, ForeColor = Ink, BorderStyle = BorderStyle.None,
                Text = string.Join(Environment.NewLine + Environment.NewLine, data.Preview()), Font = Body
            };
            var panel = new Panel { BackColor = Card, Padding = new Padding(Px(14)) };
            Place(panel, 24, 102, 612, 294);
            list.Dock = DockStyle.Fill;
            panel.Controls.Add(list);
            var cancel = new ActionButton(L("Cancel", "Отмена"), () => DialogResult = DialogResult.Cancel);
            var save = new ActionButton(L("Apply to Steam", "Отправить в Steam"),
                () => DialogResult = DialogResult.OK, ButtonKind.Primary) { Enabled = canSubmit };
            Place(cancel, 308, 416, 120, 40);
            Place(save, 440, 416, 196, 40);
            Controls.AddRange(new Control[] { title, warning, panel, cancel, save });
            CancelButton = cancel;
            ActiveControl = cancel;
        }
    }
}
