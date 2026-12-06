using System;
using System.Collections.Generic;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>"Records" tab: minigame records and the Ghosh win / loss counters. Mirrors the GTK RecordsPage.</summary>
    internal sealed class RecordsPage : TableLayoutPanel
    {
        public RecordsPage(EditSession session)
        {
            ColumnCount = 3;
            RowCount = 1;
            Dock = DockStyle.Fill;
            Padding = new Padding(Ui.Gap);
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var records = Section(session, "Minigame records", session.AvailableRecordFields);
            records.Dock = DockStyle.None;
            records.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            records.Margin = new Padding(0, 0, Ui.Gap * 2, Ui.Gap);
            Controls.Add(records, 0, 0);
            var ghosh = Section(session, "Ghosh", session.AvailableGhoshFields);
            ghosh.Dock = DockStyle.None;
            ghosh.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            Controls.Add(ghosh, 1, 0);

        }

        private static GroupBox Section(EditSession session, string title, IReadOnlyList<SaveNumberField> fields)
        {
            var grid = Ui.Grid(2);
            for (int row = 0; row < fields.Count; row++)
            {
                var field = fields[row];
                var label = Ui.Caption(field.Label);
                var input = Ui.Number(field.Min, field.Max);
                input.Value = Math.Min(field.Max, session.GetNumber(field));
                input.ValueChanged += (_, _) => session.SetNumber(field, (int)input.Value);
                grid.Controls.Add(label, 0, row);
                grid.Controls.Add(input, 1, row);
            }
            return Ui.Section(title, grid);
        }
    }
}
