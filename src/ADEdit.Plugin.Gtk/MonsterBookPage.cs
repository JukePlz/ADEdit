using System;
using System.Collections.Generic;
using System.Linq;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// "Monster Book" tab (save 0x3614): four pages of two 8-monster columns, names coloured by element, with
    /// "Seen" and "Obtained" checkboxes (obtained implies seen, like the game; only hut species can be obtained, the others have no Obtained box).
    /// </summary>
    internal static class MonsterBookPage
    {
        private const int PerColumn = 8, PerPage = PerColumn * 2;

        public static Gtk.Widget Create(EditSession session)
        {
            //All four pages at once, in a 2 x 2 grid of page frames (like the WinForms build).
            var pagesGrid = Gtk.Grid.New();
            pagesGrid.SetRowSpacing(Ui.Gap);
            pagesGrid.SetColumnSpacing(Ui.Gap * 2);
            var refreshers = new List<Action>();
            var book = EditSession.MonsterBook;
            int pages = (book.Count + PerPage - 1) / PerPage;
            for (int page = 0; page < pages; page++)
            {
                var columns = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap * 3);
                for (int column = 0; column < 2; column++)
                {
                    var entries = book.Skip(page * PerPage + column * PerColumn).Take(PerColumn).ToList();
                    var grid = Gtk.Grid.New();
                    grid.SetColumnSpacing(Ui.Gap);
                    if (entries.Count > 0)
                    {
                        grid.Attach(Header("Seen"), 1, 0, 1, 1);
                        grid.Attach(Header("Obtained"), 2, 0, 1, 1);
                    }
                    for (int row = 0; row < entries.Count; row++) refreshers.Add(AddRow(session, grid, row + 1, entries[row]));
                    columns.Append(grid);
                }
                var frame = Ui.Section($"Page {page + 1}", columns);
                frame.SetValign(Gtk.Align.Start);
                if (page < pages - 1) { pagesGrid.Attach(frame, page % 2, page / 2, 1, 1); continue; }
                //Under the last page: two big buttons: mark every entry seen, and tick the whole book.
                Gtk.Button BookButton(string text, string icon, Action<EditSession> apply)
                {
                    var content = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap);
                    content.SetHalign(Gtk.Align.Center);
                    var image = Gtk.Image.NewFromPaintable(Ui.Icon(icon, GameIcons.SmallSize));
                    image.SetPixelSize(GameIcons.SmallSize);
                    content.Append(image);
                    var label = Gtk.Label.New(text);
                    label.AddCssClass("heading");
                    content.Append(label);
                    //A blank as wide as the icon on the right keeps the text itself centred in the button.
                    var balance = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
                    balance.SetSizeRequest(GameIcons.SmallSize, -1);
                    content.Append(balance);
                    var button = Gtk.Button.New();
                    button.SetChild(content);
                    button.SetSizeRequest(-1, 40);
                    button.OnClicked += (_, _) => { apply(session); foreach (var refresh in refreshers) refresh(); };
                    return button;
                }
                var seenAll = BookButton("Mark all seen", "eye", s => s.MarkAllSeen());
                var complete = BookButton("Complete book", "book_complete", s => s.CompleteBook());
                var stack = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
                stack.SetValign(Gtk.Align.Start);
                stack.Append(frame);
                stack.Append(seenAll);
                stack.Append(complete);
                pagesGrid.Attach(stack, page % 2, page / 2, 1, 1);
            }

            var root = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            Ui.Margins(root, Ui.Gap);
            root.Append(pagesGrid);
            root.Append(Ui.Hint("Seen: met in the tower or hatched. Obtained: hatched at home (hut species only).", 110));
            //Other tabs can change the book (a new monster from the hut tab marks its species obtained).
            root.OnMap += (_, _) => { foreach (var refresh in refreshers) refresh(); };
            return root;
        }

        private static Gtk.Label Header(string text)
        {
            var label = Gtk.Label.New(text);
            label.AddCssClass("dim-label");
            label.SetSizeRequest(64, -1);
            return label;
        }

        private static Action AddRow(EditSession session, Gtk.Grid grid, int row, MonsterBookEntry entry)
        {
            //The element icon (an empty space when unknown, so the names line up), then the name in its element's colour
            //(HiKewne: the tri-elemental gradient).
            var label = Gtk.Label.New(null);
            label.SetMarkup(Ui.ElementMarkup(entry.Name, entry.Shown));
            label.SetXalign(0);
            var icon = Elements.Icon(entry.Shown) is string iconName ? Gtk.Image.NewFromPaintable(Ui.Icon(iconName)) : Gtk.Image.New();
            icon.SetPixelSize(16);
            var name = Gtk.Box.New(Gtk.Orientation.Horizontal, 4);
            name.Append(icon);
            name.Append(label);
            name.SetHalign(Gtk.Align.Start);
            name.SetSizeRequest(110, -1);
            var seen = Gtk.CheckButton.New();
            var obtained = Gtk.CheckButton.New();
            seen.SetHalign(Gtk.Align.Center);
            obtained.SetHalign(Gtk.Align.Center);
            obtained.SetVisible(entry.CanBeObtained);   //no box at all for entries that can't be obtained
            bool updating = false;
            void Load()
            {
                updating = true;
                int state = session.GetBookState(entry);
                seen.SetActive((state & 1) != 0);
                obtained.SetActive((state & 2) != 0);
                updating = false;
            }
            Load();
            void Changed(bool fromObtained)
            {
                if (updating) return;
                updating = true;
                if (fromObtained && obtained.GetActive()) seen.SetActive(true);
                if (!fromObtained && !seen.GetActive()) obtained.SetActive(false);
                session.SetBookState(entry, seen.GetActive(), obtained.GetActive());
                updating = false;
            }
            seen.OnToggled += (_, _) => Changed(false);
            obtained.OnToggled += (_, _) => Changed(true);

            grid.Attach(name, 0, row, 1, 1);
            grid.Attach(seen, 1, row, 1, 1);
            grid.Attach(obtained, 2, row, 1, 1);
            return Load;
        }

    }
}
