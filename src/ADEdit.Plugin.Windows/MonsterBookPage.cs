using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// "Monster Book" tab (save 0x3614): the game's four pages of two 8-monster columns, all shown at once in a 2 x 2
    /// grid of page boxes. Names coloured by element, "Seen" and "Obtained" checkboxes under column headers
    /// (obtained implies seen; only hut species can be obtained, the others have no Obtained box). Mirrors the GTK page.
    /// </summary>
    internal sealed class MonsterBookPage : TableLayoutPanel
    {
        private const int PerColumn = 8, PerPage = PerColumn * 2, PagesPerRow = 2;
        private const int CheckWidth = 56;
        private readonly List<Action> refreshers = new List<Action>();

        public MonsterBookPage(EditSession session)
        {
            DoubleBuffered = true;
            SuspendLayout();
            var book = EditSession.MonsterBook;
            //The name column fits the widest name in the dialog's font (Segoe UI on Windows is wider than other fonts).
            int nameWidth = BookName.IconSpace + book.Max(e => TextRenderer.MeasureText(e.Name, Font, Size.Empty, BookName.Flags).Width) + 6;
            ColumnCount = PagesPerRow;
            Dock = DockStyle.Fill;
            Padding = new Padding(Ui.Gap);
            int pages = (book.Count + PerPage - 1) / PerPage;
            for (int page = 0; page < pages; page++)
            {
                var columns = Ui.Grid(2);
                for (int column = 0; column < 2; column++)
                {
                    var entries = book.Skip(page * PerPage + column * PerColumn).Take(PerColumn).ToList();
                    var grid = Ui.Grid(3);
                    grid.Margin = new Padding(0, 0, column == 0 ? Ui.Gap * 2 : 0, 0);
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, nameWidth));
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, CheckWidth));
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, CheckWidth));
                    if (entries.Count > 0)
                    {
                        grid.Controls.Add(Header("Seen"), 1, 0);
                        grid.Controls.Add(Header("Obtained"), 2, 0);
                    }
                    for (int row = 0; row < entries.Count; row++) refreshers.Add(AddRow(session, grid, row + 1, entries[row], nameWidth));
                    columns.Controls.Add(grid, column, 0);
                }
                var box = Ui.Section($"Page {page + 1}", columns);
                box.Dock = DockStyle.None;
                box.Anchor = AnchorStyles.Left | AnchorStyles.Top;
                box.Margin = new Padding(0, 0, Ui.Gap * 2, Ui.Gap);
                if (page < pages - 1) { Controls.Add(box, page % PagesPerRow, page / PagesPerRow); continue; }
                //Under the last page: two big buttons: mark every entry seen, and tick the whole book.
                Button BookButton(string text, string icon, Action<EditSession> apply)
                {
                    var button = new Button { Text = text, Height = 40, Anchor = AnchorStyles.Left | AnchorStyles.Right,
                        Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 0, Ui.Gap * 2, Ui.Gap),
                        TextAlign = ContentAlignment.MiddleCenter };
                    //The text stays centred in the button; the icon is drawn just left of it (an Image with
                    //ImageBeforeText would push the text off centre).
                    var image = Ui.Icon(icon, GameIcons.SmallSize);
                    button.Paint += (_, e) =>
                    {
                        if (image == null) return;
                        int textWidth = TextRenderer.MeasureText(button.Text, button.Font).Width;
                        int x = (button.Width - textWidth) / 2 - Ui.Gap - image.Width;
                        e.Graphics.DrawImage(image, x, (button.Height - image.Height) / 2, image.Width, image.Height);
                    };
                    button.Click += (_, _) => { apply(session); foreach (var refresh in refreshers) refresh(); };
                    return button;
                }
                var seenAll = BookButton("Mark all seen", "eye", s => s.MarkAllSeen());
                var complete = BookButton("Complete book", "book_complete", s => s.CompleteBook());
                var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
                    Margin = new Padding(0), Anchor = AnchorStyles.Left | AnchorStyles.Top };
                stack.Controls.Add(box);
                stack.Controls.Add(seenAll);
                stack.Controls.Add(complete);
                Controls.Add(stack, page % PagesPerRow, page / PagesPerRow);
            }
            var hint = Ui.Hint("Seen: met in the tower or hatched. Obtained: hatched at home (hut species only).", 820);
            Controls.Add(hint, 0, (pages + PagesPerRow - 1) / PagesPerRow);
            SetColumnSpan(hint, PagesPerRow);
            //Other tabs can change the book (a new monster from the hut tab marks its species obtained).
            VisibleChanged += (_, _) => { if (Visible) foreach (var refresh in refreshers) refresh(); };
            ResumeLayout();
        }

        private static Label Header(string text) => new Label
        {
            Text = text,
            AutoSize = false,
            Width = CheckWidth,
            Height = 18,
            TextAlign = ContentAlignment.BottomCenter,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0),
        };

        private static CheckBox Box(string accessibleName, bool enabled) => new CheckBox
        {
            AutoSize = true,
            Anchor = AnchorStyles.None,   //centred under its header
            AccessibleName = accessibleName,
            Enabled = enabled,
            Margin = new Padding(0, 2, 0, 2),
        };

        private static Action AddRow(EditSession session, TableLayoutPanel grid, int row, MonsterBookEntry entry, int nameWidth)
        {
            var name = new BookName(entry, nameWidth);
            var seen = Box(entry.Name + " seen", true);
            var obtained = Box(entry.Name + " obtained", true);
            obtained.Visible = entry.CanBeObtained;   //no box at all for entries that can't be obtained
            bool updating = false;
            void Load()
            {
                updating = true;
                int state = session.GetBookState(entry);
                seen.Checked = (state & 1) != 0;
                obtained.Checked = (state & 2) != 0;
                updating = false;
            }
            Load();
            void Changed(bool fromObtained)
            {
                if (updating) return;
                updating = true;
                if (fromObtained && obtained.Checked) seen.Checked = true;
                if (!fromObtained && !seen.Checked) obtained.Checked = false;
                session.SetBookState(entry, seen.Checked, obtained.Checked);
                updating = false;
            }
            seen.CheckedChanged += (_, _) => Changed(false);
            obtained.CheckedChanged += (_, _) => Changed(true);

            grid.Controls.Add(name, 0, row);
            grid.Controls.Add(seen, 1, row);
            grid.Controls.Add(obtained, 2, row);
            return Load;
        }
    
        /// <summary>
        /// One book name drawn by a single control: the element icon (an empty space when unknown, so the names line
        /// up), then the name in its element's colour (HiKewne: the tri-elemental gradient, one run per character).
        /// </summary>
        private sealed class BookName : Control
        {
            public const int IconSpace = 20;
            public const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine
                | TextFormatFlags.VerticalCenter;
            private readonly Image? icon;
            private readonly List<(string Text, Color Color)> runs;

            public BookName(MonsterBookEntry entry, int width)
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
                BackColor = Color.Transparent;
                TabStop = false;
                Text = entry.Name;   //for accessibility
                icon = Elements.Icon(entry.Shown) is string name ? Ui.Icon(name, 16) : null;
                runs = Ui.ElementRuns(entry.Name, entry.Shown, SystemColors.ControlText);
                Size = new Size(width, 18);
                Margin = new Padding(0);
                Anchor = AnchorStyles.Left;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (icon != null) e.Graphics.DrawImage(icon, 0, (Height - 16) / 2, 16, 16);
                //Each run starts where the text before it ends, measured as one string (adding run widths drifts).
                string before = "";
                foreach (var (text, color) in runs)
                {
                    int x = IconSpace + (before.Length == 0 ? 0 : TextRenderer.MeasureText(e.Graphics, before, Font, Size.Empty, Flags).Width);
                    TextRenderer.DrawText(e.Graphics, text, Font, new Rectangle(x, 0, Width - x, Height), color, Flags);
                    before += text;
                }
            }
        }
    }
}
