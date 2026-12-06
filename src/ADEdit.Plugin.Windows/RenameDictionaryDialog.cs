using System;
using System.Collections;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Read-only table of the rename screen's DIC page (save 0x57C0), opened from the monster hut tab: ID, name and
    /// species columns, sortable by clicking a header (display only; the save is never changed), and an amber dot on
    /// the name the next rename overwrites. Data right-aligned, headers centred and upper case. Mirrors the GTK dialog.
    /// </summary>
    internal static class RenameDictionaryDialog
    {
        public static void Show(EditSession session, IWin32Window? owner)
        {
            var entries = session.RenameDictionary;
            using var form = new Form
            {
                Text = "Rename dictionary",
                FormBorderStyle = FormBorderStyle.SizableToolWindow,
                StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false,
                ClientSize = new Size(380, 500),
                Padding = new Padding(Ui.Gap),
            };
            var info = new Label
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                MaximumSize = new Size(360, 0),
                Padding = new Padding(0, 0, 0, Ui.Gap),
                Text = $"{entries.Count} of {EditSession.RenameDictionaryCapacity} entries. The next rename is stored in entry " +
                       $"{session.RenameDictionaryNext % EditSession.RenameDictionaryCapacity + 1}. Names renamed in this editor are not added.",
            };

            var dots = new ImageList { ImageSize = new Size(10, 10), ColorDepth = ColorDepth.Depth32Bit };
            dots.Images.Add(new Bitmap(10, 10));       //0: no marker
            dots.Images.Add(Dot(Ui.WarningText));       //1: overwritten next
            var table = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HeaderStyle = ColumnHeaderStyle.Clickable,
                SmallImageList = dots,
            };
            //Column 0 holds only the dot (Windows never right-aligns a list's first column); the data columns are
            //right-aligned, and the headers are drawn centred and upper case.
            table.Columns.Add("", 22);
            table.Columns.Add("ID", 50, HorizontalAlignment.Right);
            table.Columns.Add("NAME", 110, HorizontalAlignment.Right);
            table.Columns.Add("SPECIES", 150, HorizontalAlignment.Right);
            foreach (var entry in entries)
            {
                var item = new ListViewItem("", entry.IsNext ? 1 : 0) { Tag = entry };
                item.SubItems.Add((entry.Index + 1).ToString());
                item.SubItems.Add(entry.Name);
                item.SubItems.Add(MonsterDatabase.SpeciesName(entry.Species));
                table.Items.Add(item);
            }

            //Click a header to sort by it; click again to reverse. Display only.
            var sorter = new EntrySorter { Column = 1 };
            table.ListViewItemSorter = sorter;
            table.ColumnClick += (_, e) =>
            {
                if (e.Column == 0) return;
                sorter.Ascending = sorter.Column != e.Column || !sorter.Ascending;
                sorter.Column = e.Column;
                table.Sort();
                table.Invalidate(true);   //includes the header, so the triangle moves
            };

            table.OwnerDraw = true;
            table.DrawItem += (_, e) => e.DrawDefault = true;
            table.DrawSubItem += (_, e) => e.DrawDefault = true;
            table.DrawColumnHeader += (_, e) =>
            {
                e.DrawBackground();
                var bounds = e.Bounds;
                TextRenderer.DrawText(e.Graphics, e.Header?.Text, e.Font ?? table.Font, bounds, SystemColors.ControlText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                if (e.ColumnIndex == sorter.Column)
                {
                    //A small triangle at the top centre, like the system's sort arrow.
                    int cx = bounds.Left + bounds.Width / 2, top = bounds.Top + 1;
                    var points = sorter.Ascending
                        ? new[] { new Point(cx - 4, top + 4), new Point(cx + 4, top + 4), new Point(cx, top) }
                        : new[] { new Point(cx - 4, top), new Point(cx + 4, top), new Point(cx, top + 4) };
                    e.Graphics.FillPolygon(SystemBrushes.GrayText, points);
                }
            };

            var legend = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, Ui.Gap, 0, 0), WrapContents = false };
            legend.Controls.Add(new PictureBox { Image = Dot(Ui.WarningText), Size = new Size(10, 10), Margin = new Padding(0, 4, 6, 0) });
            legend.Controls.Add(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(340, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0),
                Text = "Overwritten by the next rename. Shown once all 64 entries are used; until then new names go into free entries.",
            });

            var close = new Button { Text = "Close", Width = 88, DialogResult = DialogResult.OK };
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, Ui.Gap, 0, 0) };
            buttons.Controls.Add(close);

            form.Controls.Add(table);
            form.Controls.Add(info);
            form.Controls.Add(legend);
            form.Controls.Add(buttons);
            form.AcceptButton = close;
            form.ShowDialog(owner);
        }

        private static Bitmap Dot(Color color)
        {
            var bitmap = new Bitmap(10, 10);
            using var g = Graphics.FromImage(bitmap);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, 1, 1, 8, 8);
            return bitmap;
        }

        private sealed class EntrySorter : IComparer
        {
            public int Column { get; set; }
            public bool Ascending { get; set; } = true;

            public int Compare(object? x, object? y)
            {
                var a = (RenameDictionaryEntry)((ListViewItem)x!).Tag!;
                var b = (RenameDictionaryEntry)((ListViewItem)y!).Tag!;
                int result = Column switch
                {
                    2 => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase),
                    3 => string.Compare(MonsterDatabase.SpeciesName(a.Species), MonsterDatabase.SpeciesName(b.Species), StringComparison.OrdinalIgnoreCase),
                    _ => 0,   //1: ID (dictionary order)
                };
                if (result == 0) result = a.Index.CompareTo(b.Index);   //ties keep dictionary order
                return Ascending ? result : -result;
            }
        }
    }
}
