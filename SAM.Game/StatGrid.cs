using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SAM.Game.Stats;
using static SAM.Shared.Preferences;
using static SAM.Shared.Ui;

namespace SAM.Game
{
    internal sealed class StatGrid : DataGridView
    {
        private const int ValueColumn = 2;
        public event Action<string> EditResult;

        public StatGrid()
        {
            DoubleBuffered = true;
            AutoGenerateColumns = false;
            AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = false;
            RowHeadersVisible = false;
            EnableHeadersVisualStyles = false;
            BackgroundColor = Page;
            BorderStyle = BorderStyle.None;
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            GridColor = Line;
            ColumnHeadersHeight = Px(42);
            RowTemplate.Height = Px(42);
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                Font = Strong, BackColor = Hover, ForeColor = Ink, Padding = new Padding(Px(8), 0, 0, 0),
                Alignment = DataGridViewContentAlignment.MiddleLeft
            };
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Font = Body, BackColor = Card, ForeColor = Ink, SelectionBackColor = Tint, SelectionForeColor = Ink,
                Padding = new Padding(Px(8), 0, 0, 0), Alignment = DataGridViewContentAlignment.MiddleLeft
            };
            AddColumn(L("Name", "Название"), 36);
            AddColumn(L("Original", "Было"), 17);
            AddColumn(L("Value", "Значение"), 18);
            AddColumn(L("Rules", "Ограничения"), 29);
        }

        private void AddColumn(string name, int weight)
        {
            Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = name, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = weight, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable
            });
        }

        public void SetEditing(bool enabled)
        {
            Columns[ValueColumn].ReadOnly = !enabled;
            if (enabled)
            {
                foreach (DataGridViewRow row in Rows)
                    row.Cells[ValueColumn].ReadOnly = ((StatInfo)row.Tag).IsProtected;
            }
        }

        public void Fill(IEnumerable<StatInfo> stats)
        {
            Rows.Clear();
            foreach (var s in stats)
            {
                string rules = Describe(s.Definition);
                var row = Rows[Rows.Add(s.DisplayName, s.Original, s.Value, rules)];
                row.Tag = s;
                row.Cells[0].ToolTipText = s.Id;
                row.Cells[3].ToolTipText = rules;
                row.Cells[ValueColumn].Style.ForeColor = s.IsModified ? Warning : s.IsProtected ? Muted : Accent;
            }
            SetEditing(!Columns[ValueColumn].ReadOnly);
        }

        private static string Describe(StatDefinition definition)
        {
            if (definition.IsProtected) return L("Protected", "Защищено");
            var rules = new List<string>();
            if (definition.IncrementOnly) rules.Add(L("Increase only", "Только увеличение"));
            if (definition is IntegerStatDefinition i)
            {
                if (i.MinValue != int.MinValue) rules.Add($"≥ {i.MinValue}");
                if (i.MaxValue != int.MaxValue) rules.Add($"≤ {i.MaxValue}");
                if (i.MaxChange > 0) rules.Add($"±{i.MaxChange}");
            }
            if (definition is FloatStatDefinition f)
            {
                if (f.MinValue != float.MinValue) rules.Add($"≥ {f.MinValue}");
                if (f.MaxValue != float.MaxValue) rules.Add($"≤ {f.MaxValue}");
                if (f.MaxChange > 0) rules.Add($"±{f.MaxChange}");
            }
            return rules.Count == 0 ? "—" : string.Join("  ·  ", rules);
        }

        // WinForms can end an edit without firing CellValidating when focus stays in the grid
        // (e.g. Ctrl+S). Check the live editor before leaving the tab or reviewing the draft.
        public bool FinishEdit()
        {
            if (IsCurrentCellInEditMode && CurrentCell?.ColumnIndex == ValueColumn && !CurrentCell.ReadOnly &&
                EditingControl != null && !TryValue(CurrentRow, EditingControl.Text)) return false;
            return EndEdit();
        }

        protected override void OnCellValidating(DataGridViewCellValidatingEventArgs e)
        {
            base.OnCellValidating(e);
            if (e.Cancel || e.RowIndex < 0 || e.ColumnIndex != ValueColumn ||
                Rows[e.RowIndex].Cells[ValueColumn].ReadOnly) return;
            e.Cancel = !TryValue(Rows[e.RowIndex], e.FormattedValue?.ToString());
        }

        private bool TryValue(DataGridViewRow row, string value)
        {
            var stat = (StatInfo)row.Tag;
            var error = stat.TryEdit(value);
            row.Cells[ValueColumn].ErrorText = error ?? "";
            row.Cells[ValueColumn].Style.ForeColor = stat.IsModified ? Warning : Accent;
            EditResult?.Invoke(error);
            return error == null;
        }

        protected override void OnCellEndEdit(DataGridViewCellEventArgs e)
        {
            base.OnCellEndEdit(e);
            if (e.RowIndex < 0 || e.RowIndex >= Rows.Count || e.ColumnIndex != ValueColumn) return;
            var row = Rows[e.RowIndex];
            row.Cells[ValueColumn].ErrorText = "";
            row.Cells[ValueColumn].Value = ((StatInfo)row.Tag).Value;
            EditResult?.Invoke(null);
        }
    }
}
