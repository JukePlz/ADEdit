using System;
using System.Collections.Generic;
using System.Linq;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Read-only table of the rename screen's DIC page (save 0x57C0), opened from the monster hut tab: ID, name and
    /// species columns, sortable by clicking a header (display only; the save is never changed), and an amber dot on
    /// the name the next rename overwrites. Data right-aligned, headers centred and upper case. Mirrors the WinForms dialog.
    /// </summary>
    internal static class RenameDictionaryDialog
    {
        private const int DotWidth = 14, IdWidth = 44, NameWidth = 110, SpeciesWidth = 140;

        public static void Show(EditSession session, Gtk.Window? parent)
        {
            var window = Gtk.Window.New();
            window.SetTitle("Rename dictionary");
            window.SetModal(true);
            if (parent != null) window.SetTransientFor(parent);
            window.SetDefaultSize(400, 540);

            var root = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            Ui.Margins(root, Ui.Gap + 2);

            var entries = session.RenameDictionary;
            root.Append(Ui.Hint($"{entries.Count} of {EditSession.RenameDictionaryCapacity} entries. " +
                $"The next rename is stored in entry {session.RenameDictionaryNext % EditSession.RenameDictionaryCapacity + 1}. " +
                "Names renamed in this editor are not added.", 52));

            var list = Gtk.ListBox.New();
            list.SetSelectionMode(Gtk.SelectionMode.None);
            int sortColumn = 0;
            bool ascending = true;
            var headerButtons = new List<Gtk.Button>();
            string[] titles = { "ID", "NAME", "SPECIES" };

            void Fill()
            {
                while (list.GetRowAtIndex(0) is Gtk.ListBoxRow row) list.Remove(row);
                IEnumerable<RenameDictionaryEntry> sorted = sortColumn switch
                {
                    1 => entries.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ThenBy(e => e.Index),
                    2 => entries.OrderBy(e => MonsterDatabase.SpeciesName(e.Species), StringComparer.OrdinalIgnoreCase).ThenBy(e => e.Index),
                    _ => entries.OrderBy(e => e.Index),
                };
                if (!ascending) sorted = sorted.Reverse();
                foreach (var entry in sorted) list.Append(Row(entry));
                for (int i = 0; i < headerButtons.Count; i++)
                    headerButtons[i].SetLabel(titles[i] + (i == sortColumn ? (ascending ? " ▲" : " ▼") : ""));
            }

            //Header: click a column title to sort by it, click again to reverse (display only).
            var header = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
            var spacer = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
            spacer.SetSizeRequest(DotWidth + 4, -1);
            header.Append(spacer);
            int[] widths = { IdWidth, NameWidth, SpeciesWidth };
            for (int c = 0; c < titles.Length; c++)
            {
                int column = c;
                var button = Gtk.Button.NewWithLabel(titles[c]);
                button.AddCssClass("flat");
                button.SetSizeRequest(widths[c], -1);
                ((Gtk.Label)button.GetChild()!).SetXalign(0.5f);   //headers centred
                button.OnClicked += (_, _) =>
                {
                    ascending = sortColumn != column || !ascending;
                    sortColumn = column;
                    Fill();
                };
                headerButtons.Add(button);
                header.Append(button);
            }
            root.Append(header);

            var scroller = Gtk.ScrolledWindow.New();
            scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
            scroller.SetVexpand(true);
            scroller.SetChild(list);
            root.Append(scroller);
            Fill();

            var legend = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap);
            var legendDot = Dot(true);
            legendDot.SetValign(Gtk.Align.Start);
            legendDot.SetMarginTop(4);
            legend.Append(legendDot);
            legend.Append(Ui.Hint("Overwritten by the next rename. Shown once all 64 entries are used; until then new names " +
                "go into free entries.", 48));
            root.Append(legend);

            var close = Gtk.Button.NewWithLabel("Close");
            close.SetHalign(Gtk.Align.End);
            close.OnClicked += (_, _) => window.Destroy();
            root.Append(close);

            window.SetChild(root);
            window.Present();
        }

        private static Gtk.Widget Row(RenameDictionaryEntry entry)
        {
            var box = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
            Ui.Margins(box, 3);
            box.SetMarginStart(6);
            var dot = Dot(entry.IsNext);
            dot.SetMarginEnd(DotWidth - 8 + 4);
            box.Append(dot);
            box.Append(Cell((entry.Index + 1).ToString(), IdWidth));
            box.Append(Cell(entry.Name, NameWidth));
            box.Append(Cell(MonsterDatabase.SpeciesName(entry.Species), SpeciesWidth));
            return box;
        }

        private static Gtk.Label Cell(string text, int width)
        {
            var label = Gtk.Label.New(text);
            label.SetXalign(1);   //data right-aligned
            label.SetSizeRequest(width, -1);
            label.SetMarginEnd(10);   //lines up with the flat header buttons' label padding
            return label;
        }

        /// <summary>An 8 px amber dot, or an invisible placeholder of the same size.</summary>
        private static Gtk.Widget Dot(bool visible)
        {
            var dot = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
            dot.AddCssClass("adedit-warning-dot");
            dot.SetSizeRequest(8, 8);
            dot.SetValign(Gtk.Align.Center);
            dot.SetOpacity(visible ? 1 : 0);
            Ui.EnsureCss();
            return dot;
        }
    }
}
