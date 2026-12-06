using System.Collections.Generic;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>"Records" tab: minigame records and the Ghosh win / loss counters.</summary>
    internal static class RecordsPage
    {
        public static Gtk.Widget Create(EditSession session)
        {
            var root = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            Ui.Margins(root, Ui.Gap);
            var sections = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap * 2);
            var records = Section(session, "Minigame records", session.AvailableRecordFields);
            var ghosh = Section(session, "Ghosh", session.AvailableGhoshFields);
            records.SetValign(Gtk.Align.Start);
            ghosh.SetValign(Gtk.Align.Start);
            sections.Append(records);
            sections.Append(ghosh);
            root.Append(sections);
            return root;
        }

        private static Gtk.Widget Section(EditSession session, string title, IReadOnlyList<SaveNumberField> fields)
        {
            var grid = Ui.Grid();
            for (int row = 0; row < fields.Count; row++)
            {
                var field = fields[row];
                var label = Ui.Caption(field.Label);
                var spin = Ui.Spin(field.Min, field.Max);
                spin.SetHalign(Gtk.Align.Fill);   //every field takes the column's width, so they line up
                spin.SetValue(System.Math.Min(field.Max, session.GetNumber(field)));
                spin.OnValueChanged += (_, _) => session.SetNumber(field, spin.GetValueAsInt());
                grid.Attach(label, 0, row, 1, 1);
                grid.Attach(spin, 1, row, 1, 1);
            }
            var frame = Ui.Section(title, grid);
            return frame;
        }
    }
}
