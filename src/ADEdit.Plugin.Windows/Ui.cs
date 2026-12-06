using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using ADEdit.Core;
using System.Windows.Forms;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Layout helpers shared by the WinForms pages, so every tab uses the same spacing and control sizes:
    /// an 8 px grid, captions vertically centred on their field (Anchor = Left in a TableLayoutPanel cell),
    /// system colours only.
    /// </summary>
    internal static class Ui
    {
        public const int Gap = 8;
        public const int NumberWidth = 72;

        /// <summary>Text colour for warnings (dark amber: readable on the light window background).</summary>
        public static readonly Color WarningText = Color.FromArgb(166, 84, 0);

        /// <summary>Item buttons for items not obtainable in normal play: a light amber border and tint.</summary>
        public static readonly Color UnobtainableBorder = Color.FromArgb(214, 160, 72), UnobtainableBack = Color.FromArgb(255, 247, 230);

        /// <summary>A field caption. In a TableLayoutPanel cell it is centred vertically on the field next to it.</summary>
        public static Label Caption(string text) => new Label
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 3, Gap, 3),
        };

        /// <summary>A read-only value shown where a field would be.</summary>
        public static Label Value(string text = "") => new Label
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 3, Gap, 3),
        };

        /// <summary>Grey explanatory text, wrapped at <paramref name="width"/>.</summary>
        public static Label Hint(string text, int width) => new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(width, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 3, 0, 3),
        };

        public static NumericUpDown Number(int min, int max, int width = NumberWidth) => new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Width = width,
            Anchor = AnchorStyles.Left,
            TextAlign = HorizontalAlignment.Right,
        };

        /// <summary>An auto-sized grid with no outer margin, for caption / field rows.</summary>
        public static TableLayoutPanel Grid(int columns) => new TableLayoutPanel
        {
            ColumnCount = columns,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };

        /// <summary>A group box whose content fills it, below the caption.</summary>
        public static GroupBox Section(string title, Control content, bool autoSize = true)
        {
            var group = new GroupBox
            {
                Text = title,
                Dock = DockStyle.Fill,
                Padding = new Padding(Gap, Gap / 2, Gap, Gap),
                Margin = new Padding(0, 0, 0, Gap),
                AutoSize = autoSize,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
            };
            content.Dock = DockStyle.Fill;
            group.Controls.Add(content);
            return group;
        }

        /// <summary>
        /// A section title inside a list of buttons: grey text followed by a line to the right edge. Give it the full
        /// width (a TableLayoutPanel column span with Anchor Left | Right).
        /// </summary>
        public sealed class SectionSeparator : Control
        {
            public SectionSeparator(string text)
            {
                Text = text;
                Height = Font.Height + 4;
                Anchor = AnchorStyles.Left | AnchorStyles.Right;
                Margin = new Padding(Gap / 2, Gap, Gap / 2, 0);
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left;
                var size = TextRenderer.MeasureText(e.Graphics, Text, Font, Size.Empty, flags);
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, size.Width, Height), SystemColors.GrayText, flags);
                int y = Height / 2;
                using var pen = new Pen(SystemColors.ControlDark);
                if (size.Width + Gap < Width) e.Graphics.DrawLine(pen, size.Width + Gap, y, Width - 1, y);
            }
        }

        private static readonly Dictionary<(string, int), Image?> icons = new Dictionary<(string, int), Image?>();

        /// <summary>
        /// The item icon for a category at <paramref name="size"/> x <paramref name="size"/> pixels (scaled down from the
        /// embedded 64 px PNG, cached), or null if the category has no icon yet.
        /// </summary>
        public static Image? ItemIcon(ItemInfo item, int size, bool variant = false) =>
            ItemDatabase.IconFor(item, variant) is string name ? Icon(name, size) : null;

        /// <summary>Element text colour (Elements.Rgb); plain for none. Tri-elemental text uses <see cref="ElementRuns"/>.</summary>
        public static Color ElementColor(ShownElement element, Color plain) =>
            element is ShownElement.None or ShownElement.Tri ? plain
                : Color.FromArgb(Elements.Rgb(element).R, Elements.Rgb(element).G, Elements.Rgb(element).B);

        /// <summary>Text in its element's colour as runs: one run, or one per character (Elements.TriGradient) for tri.</summary>
        public static List<(string Text, Color Color)> ElementRuns(string text, ShownElement element, Color plain)
        {
            var runs = new List<(string, Color)>();
            if (element != ShownElement.Tri) { runs.Add((text, ElementColor(element, plain))); return runs; }
            var colors = Elements.TriGradient(text.Length);
            for (int i = 0; i < text.Length; i++) runs.Add((text[i].ToString(), Color.FromArgb(colors[i].R, colors[i].G, colors[i].B)));
            return runs;
        }

        /// <summary>An embedded icon by name (an item icon or "cursed" / "unidentified") at the given size, cached.</summary>
        public static Image? Icon(string name, int size)
        {
            if (size <= 0) return null;
            if (icons.TryGetValue((name, size), out var cached)) return cached;
            Image? icon = GameIcon(name, size);
            if (icon == null)
            using (var stream = IconResources.Open(name))
            {
                if (stream != null)
                {
                    using var source = new Bitmap(stream);
                    var bitmap = new Bitmap(size, size);
                    using (var g = Graphics.FromImage(bitmap))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.DrawImage(source, new Rectangle(0, 0, size, size));
                    }
                    icon = bitmap;
                }
            }
            icons[(name, size)] = icon;
            return icon;
        }

        /// <summary>
        /// The game icon replacing <paramref name="name"/> (GameIcons), or null. Pixel art: scaled by the largest whole
        /// factor that fits, without smoothing, centred; never stretched (shrunk without smoothing if it is too big).
        /// </summary>
        private static Image? GameIcon(string name, int size)
        {
            if (GameIcons.PathFor(name) is not string path) return null;
            try
            {
                using var source = new Bitmap(new System.IO.MemoryStream(System.IO.File.ReadAllBytes(path)));
                if (source.Width <= 0 || source.Height <= 0 || source.Width > 512 || source.Height > 512) return null;
                //The game's size (16, portraits 32) whatever the file's size; GameIcons.Fit picks the box and the filter.
                var (w, h, sharp) = GameIcons.Fit(source.Width, source.Height, size, GameIcons.ArtSize(name));
                var bitmap = new Bitmap(size, size);
                using (var g = Graphics.FromImage(bitmap))
                {
                    g.InterpolationMode = sharp ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = sharp ? PixelOffsetMode.Half : PixelOffsetMode.HighQuality;
                    g.DrawImage(source, new Rectangle((size - w) / 2, (size - h) / 2, w, h));
                }
                return bitmap;
            }
            catch (System.Exception)
            {
                return null;   //not a readable image: the plugin's own icon
            }
        }

        /// <summary>Forgets the loaded icons (after the game icons option changed).</summary>
        public static void ClearIconCache()
        {
            icons.Clear();
            GameIcons.Reset();
        }

        /// <summary>One row of a slot list: number, text, changed since loading, locked (past the unlocked capacity).</summary>
        /// <param name="Highlight">An item not obtainable in normal play: light amber tint and border, like its picker button.</param>
        /// <param name="IconColumn">Item lists: a square icon column after the number (empty when <paramref name="IconName"/>
        /// is null).</param>
        /// <param name="IconName">The item's icon (ItemDatabase.IconFor), or null.</param>
        /// <param name="Cursed">Item lists: a red skull at the right end of the row (flag 0x40).</param>
        /// <param name="Unidentified">Item lists: a box with a question mark at the right end of the row (flag 0x80).</param>
        /// <param name="FlagColumns">With an icon column: keep the right-hand place for the flag icons (item lists; off in
        /// the hut list).</param>
        /// <param name="Runs">The text as coloured runs (hut list: names by element), drawn instead of <paramref name="Text"/>
        /// unless the row is selected (then in the highlight text colour).</param>
        public readonly record struct SlotRow(string Number, string Text, bool Changed, bool Locked, bool Highlight = false,
            bool IconColumn = false, string? IconName = null, bool Cursed = false, bool Unidentified = false, bool FlagColumns = true,
            IReadOnlyList<(string Text, Color Color)>? Runs = null);

        /// <summary>Makes a ListBox draw <see cref="SlotRow"/>s; call <see cref="DrawSlotRow"/> from its DrawItem.</summary>
        /// <param name="iconSide">The game icon size the rows must fit (16 items, 32 hut portraits), 0 for none.</param>
        public static void UseSlotRows(ListBox list, int iconSide = 0)
        {
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = System.Math.Max(list.Font.Height + 5, iconSide + 2);
            list.IntegralHeight = false;
        }

        /// <summary>
        /// Draws a slot row: a dot for a changed slot, the number right-aligned in a gutter, the item icon (item lists), then
        /// the text.
        /// Locked rows are grey.
        /// </summary>
        public static void DrawSlotRow(DrawItemEventArgs e, SlotRow row)
        {
            e.DrawBackground();
            var g = e.Graphics;
            var font = e.Font ?? SystemFonts.DefaultFont;
            var b = e.Bounds;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            if (row.Highlight && !selected)
            {
                using var back = new SolidBrush(UnobtainableBack);
                using var border = new Pen(UnobtainableBorder);
                g.FillRectangle(back, b);
                g.DrawRectangle(border, b.X, b.Y, b.Width - 1, b.Height - 1);
            }
            var fore = selected ? SystemColors.HighlightText : row.Locked ? SystemColors.GrayText : SystemColors.WindowText;
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

            const int dotArea = 14;
            if (row.Changed)
            {
                int d = 6;
                using var dot = new SolidBrush(selected ? SystemColors.HighlightText : SystemColors.Highlight);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(dot, b.X + (dotArea - d) / 2, b.Y + (b.Height - d) / 2, d, d);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.Default;
            }
            int numberWidth = TextRenderer.MeasureText(g, "00", font, Size.Empty, TextFormatFlags.NoPadding).Width + 2;
            TextRenderer.DrawText(g, row.Number, font, new Rectangle(b.X + dotArea, b.Y, numberWidth, b.Height), fore,
                flags | TextFormatFlags.Right | TextFormatFlags.NoPadding);
            int x = b.X + dotArea + numberWidth + Gap;
            if (row.IconColumn)
            {
                int size = b.Height - 2;
                var icon = row.IconName == null ? null : Icon(row.IconName, size);
                if (icon != null) g.DrawImage(icon, x, b.Y + (b.Height - size) / 2, size, size);
                x += size + Gap / 2;
            }
            //Flag icons, right-aligned in fixed places (skull, then box), so they line up down the list.
            int right = b.Right - 2;
            if (row.IconColumn && row.FlagColumns)
            {
                int size = b.Height - 2;
                foreach (var (on, name) in new[] { (row.Unidentified, "unidentified"), (row.Cursed, "cursed") })
                {
                    if (on && Icon(name, size) is Image flag) g.DrawImage(flag, right - size, b.Y + (b.Height - size) / 2, size, size);
                    right -= size + 2;
                }
                right -= Gap / 2;
            }
            if (row.Runs != null && !selected)
            {
                var clip = g.Clip;
                g.SetClip(new Rectangle(x, b.Y, right - x, b.Height), CombineMode.Intersect);
                const TextFormatFlags runFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.Left;
                //Each run starts where the text before it ends, measured as one string on this surface (adding run
                //widths drifts). Some renderers draw the font a few pixels narrower than they
                //measure, which leaves small gaps between the runs; on Windows measuring and drawing agree.
                string before = "";
                foreach (var (text, color) in row.Runs)
                {
                    int start = before.Length == 0 ? 0 : TextRenderer.MeasureText(g, before, font, Size.Empty, runFlags).Width;
                    TextRenderer.DrawText(g, text, font, new Point(x + start, b.Y + (b.Height - font.Height) / 2), color, runFlags & ~TextFormatFlags.VerticalCenter);
                    before += text;
                }
                g.Clip = clip;
            }
            else
                TextRenderer.DrawText(g, row.Text, font, new Rectangle(x, b.Y, right - x, b.Height), fore,
                    flags | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        }
    }
}
