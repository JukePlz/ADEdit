using System.Globalization;
using System.Linq;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Layout helpers shared by the GTK pages, matching the WinForms Ui class: an 8 px grid, captions without colons
    /// centred on their field, frames as sections, slot rows with a number gutter, a dot for changed slots and
    /// insensitive (grey) locked rows.
    /// </summary>
    internal static class Ui
    {
        public const int Gap = 8;
        private static bool cssLoaded;

        /// <summary>
        /// Text as markup in its element's colour (Elements.Rgb, shared with the WinForms build); tri-elemental text
        /// gets one colour per character (Elements.TriGradient); none = plain.
        /// </summary>
        public static string ElementMarkup(string text, Core.ShownElement element)
        {
            static string E(string t) => GLib.Functions.MarkupEscapeText(t, -1);
            static string Hex((byte R, byte G, byte B) c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";
            switch (element)
            {
                case Core.ShownElement.None: return E(text);
                case Core.ShownElement.Tri:
                    var colors = Core.Elements.TriGradient(text.Length);
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i < text.Length; i++) sb.Append($"<span foreground=\"{Hex(colors[i])}\">{E(text[i].ToString())}</span>");
                    return sb.ToString();
                default: return $"<span foreground=\"{Hex(Core.Elements.Rgb(element))}\">{E(text)}</span>";
            }
        }

        public static Gtk.Label Caption(string text)
        {
            var label = Gtk.Label.New(text);
            label.SetHalign(Gtk.Align.Start);
            label.SetValign(Gtk.Align.Center);
            label.SetXalign(0);
            return label;
        }

        public static Gtk.Label Value(string text = "") => Caption(text);

        public static Gtk.Label Hint(string text, int maxChars)
        {
            var label = Caption(text);
            label.AddCssClass("dim-label");
            label.SetWrap(true);
            label.SetMaxWidthChars(maxChars);
            return label;
        }

        /// <summary>A section title inside a grid of buttons: dim text followed by a line to the right edge.</summary>
        public static Gtk.Widget SectionSeparator(string text)
        {
            var box = Gtk.Box.New(Gtk.Orientation.Horizontal, Gap);
            box.SetMarginTop(Gap);
            var label = Caption(text);
            label.AddCssClass("dim-label");
            box.Append(label);
            var line = Gtk.Separator.New(Gtk.Orientation.Horizontal);
            line.SetHexpand(true);
            line.SetValign(Gtk.Align.Center);
            box.Append(line);
            return box;
        }

        public static Gtk.SpinButton Spin(int min, int max)
        {
            var spin = Gtk.SpinButton.NewWithRange(min, max, 1);
            spin.SetDigits(0);
            spin.SetNumeric(true);
            spin.SetWidthChars(5);   //same width for every range, so fields line up in a column
            spin.SetHalign(Gtk.Align.Start);
            spin.SetValign(Gtk.Align.Center);
            return spin;
        }

        public static Gtk.Grid Grid()
        {
            var grid = Gtk.Grid.New();
            grid.SetRowSpacing(Gap / 2);
            grid.SetColumnSpacing(Gap);
            return grid;
        }

        public static void Margins(Gtk.Widget widget, int all)
        {
            widget.SetMarginTop(all);
            widget.SetMarginBottom(all);
            widget.SetMarginStart(all);
            widget.SetMarginEnd(all);
        }

        /// <summary>A titled frame around <paramref name="child"/>.</summary>
        public static Gtk.Frame Section(string title, Gtk.Widget child)
        {
            var frame = Gtk.Frame.New(title);
            Margins(child, Gap);
            child.SetMarginTop(Gap / 2);
            frame.SetChild(child);
            return frame;
        }

        /// <summary>Warnings about the loaded save, in a tinted box above the tabs.</summary>
        public static Gtk.Widget InfoBar(System.Collections.Generic.IEnumerable<string> warnings)
        {
            LoadCss();
            var label = Gtk.Label.New(string.Join("\n", warnings));
            label.SetWrap(true);
            label.SetXalign(0);
            label.SetMaxWidthChars(110);
            label.AddCssClass("adedit-info");
            return label;
        }

        /// <summary>
        /// A number field with thousands separators (display only): digits are typed without separators, anything
        /// else is ignored, and the text is reformatted on Enter and when the field loses focus, like the WinForms
        /// NumericUpDown. Read the value with <see cref="ReadGrouped"/>, which never depends on the formatting.
        /// </summary>
        public static Gtk.Entry GroupedNumber(int value, int max)
        {
            var entry = Gtk.Entry.New();
            entry.SetInputPurpose(Gtk.InputPurpose.Digits);
            entry.SetAlignment(1);
            entry.SetWidthChars(10);
            entry.SetMaxWidthChars(10);
            entry.SetHalign(Gtk.Align.Start);
            entry.SetText(value.ToString("N0", CultureInfo.CurrentCulture));
            void Reformat() => entry.SetText(ReadGrouped(entry, max).ToString("N0", CultureInfo.CurrentCulture));
            entry.OnActivate += (_, _) => Reformat();
            var focus = Gtk.EventControllerFocus.New();
            focus.OnLeave += (_, _) => Reformat();
            entry.AddController(focus);
            return entry;
        }

        /// <summary>The digits of a <see cref="GroupedNumber"/> field as a number, clamped to 0 .. <paramref name="max"/>.</summary>
        public static int ReadGrouped(Gtk.Entry entry, int max)
        {
            string digits = new string(entry.GetText().Where(char.IsAsciiDigit).ToArray());
            if (digits.Length == 0) return 0;
            if (digits.Length > 9) return max;
            return System.Math.Min(max, int.Parse(digits, CultureInfo.InvariantCulture));
        }

        private static readonly System.Collections.Generic.Dictionary<(string, int), Gdk.Texture?> icons =
            new System.Collections.Generic.Dictionary<(string, int), Gdk.Texture?>();

        /// <summary>The item icon for a category (the embedded 64 px PNG, cached), or null if the category has no icon yet.</summary>
        public static Gdk.Texture? ItemIcon(ADEdit.Core.ItemInfo item, bool variant = false, int spot = 16) =>
            ADEdit.Core.ItemDatabase.IconFor(item, variant) is string name ? Icon(name, spot) : null;

        /// <summary>
        /// An embedded icon by name (an item icon or "cursed" / "unidentified"), cached. <paramref name="spot"/> is the
        /// pixel size the image is shown at; it matters only for game icons, which are laid out for it (GameIcon).
        /// </summary>
        public static Gdk.Texture? Icon(string name, int spot = 16)
        {
            if (icons.TryGetValue((name, spot), out var cached)) return cached;
            Gdk.Texture? texture = GameIcon(name, spot);
            if (texture == null)
            using (var stream = IconResources.Open(name))
            {
                if (stream != null)
                {
                    using var memory = new System.IO.MemoryStream();
                    stream.CopyTo(memory);
                    texture = Gdk.Texture.NewFromBytes(GLib.Bytes.New(memory.ToArray()));
                }
            }
            icons[(name, spot)] = texture;
            return texture;
        }

        /// <summary>
        /// The game icon replacing <paramref name="name"/> (GameIcons), or null: a square texture for a
        /// <paramref name="spot"/>-pixel image, at 4x so GTK's own scaling down to the spot stays sharp. The icon inside is
        /// at the game's size whatever the file's (GameIcons.ArtSize / Fit: 16, portraits 32, centred, shape kept; sharp
        /// for whole multiples and fractions of the file, else smooth).
        /// </summary>
        private static Gdk.Texture? GameIcon(string name, int spot)
        {
            if (ADEdit.Core.GameIcons.PathFor(name) is not string path) return null;
            try
            {
                var pixbuf = GdkPixbuf.Pixbuf.NewFromFile(path);
                if (pixbuf == null) return null;
                int w = pixbuf.GetWidth(), h = pixbuf.GetHeight();
                if (w <= 0 || h <= 0 || w > 512 || h > 512) return null;
                const int Zoom = 4;
                var (fw, fh, sharp) = ADEdit.Core.GameIcons.Fit(w, h, spot, ADEdit.Core.GameIcons.ArtSize(name));
                if (!pixbuf.GetHasAlpha()) pixbuf = pixbuf.AddAlpha(false, 0, 0, 0) ?? pixbuf;
                var scaled = pixbuf.ScaleSimple(fw * Zoom, fh * Zoom, sharp ? GdkPixbuf.InterpType.Nearest : GdkPixbuf.InterpType.Hyper);
                var canvas = GdkPixbuf.Pixbuf.New(GdkPixbuf.Colorspace.Rgb, true, 8, spot * Zoom, spot * Zoom);
                if (scaled == null || canvas == null) return null;
                canvas.Fill(0);
                scaled.CopyArea(0, 0, fw * Zoom, fh * Zoom, canvas, (spot - fw) * Zoom / 2, (spot - fh) * Zoom / 2);
                return Gdk.Texture.NewForPixbuf(canvas);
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
            ADEdit.Core.GameIcons.Reset();
        }

        /// <summary>
        /// One row of a slot list: a dot for a changed slot, the number right-aligned, the item icon (item lists), then the
        /// text.
        /// </summary>
        public sealed class SlotRow
        {
            private readonly Gtk.Widget dot;
            private readonly Gtk.Label text;
            private readonly Gtk.Image? icon, cursed, unidentified;

            public Gtk.Widget Widget { get; }

            /// <param name="iconColumn">Item lists: a square icon column after the number.</param>
            /// <param name="flagColumns">With an icon column: the cursed / unidentified icons at the right end (item lists).</param>
            private readonly int iconSize = 16;
            /// <param name="iconSide">Game icons the rows show at their own size (32 hut portraits); 0 = the usual 16 px.</param>
            public SlotRow(string number, bool iconColumn = false, bool flagColumns = true, int iconSide = 0)
            {
                LoadCss();
                var box = Gtk.Box.New(Gtk.Orientation.Horizontal, Gap);
                Margins(box, 3);
                box.SetMarginStart(4);
                dot = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
                dot.AddCssClass("adedit-dot");
                dot.SetValign(Gtk.Align.Center);
                dot.SetSizeRequest(6, 6);
                dot.SetOpacity(0);
                var numberLabel = Gtk.Label.New(number);
                numberLabel.SetWidthChars(2);
                numberLabel.SetXalign(1);
                text = Gtk.Label.New(null);
                text.SetXalign(0);
                text.SetEllipsize(Pango.EllipsizeMode.End);
                box.Append(dot);
                box.Append(numberLabel);
                if (iconColumn)
                {
                    iconSize = System.Math.Max(16, iconSide);
                    icon = Gtk.Image.New();
                    icon.SetPixelSize(iconSize);
                    icon.SetSizeRequest(iconSize, iconSize);
                    box.Append(icon);
                }
                box.Append(text);
                if (iconColumn && flagColumns)
                {
                    //Flag icons at the right end, in fixed places (skull, then box), so they line up down the list.
                    text.SetHexpand(true);
                    cursed = FlagImage("cursed");
                    unidentified = FlagImage("unidentified");
                    box.Append(cursed);
                    box.Append(unidentified);
                }
                Widget = box;
            }

            /// <param name="highlight">An item not obtainable in normal play: light amber tint and border on the row.</param>
            private static Gtk.Image FlagImage(string name)
            {
                var image = Gtk.Image.New();
                image.SetPixelSize(16);
                image.SetSizeRequest(16, 16);
                if (Icon(name) is Gdk.Texture texture) image.SetFromPaintable(texture);
                image.SetOpacity(0);
                return image;
            }

            /// <param name="iconName">The item's icon (ItemDatabase.IconFor; item lists), or null.</param>
            /// <param name="isCursed">Item lists: show the red skull (flag 0x40).</param>
            /// <param name="isUnidentified">Item lists: show the box with a question mark (flag 0x80).</param>
            /// <param name="markup">Pango markup to show instead of <paramref name="text"/> (hut list: names coloured by
            /// element).</param>
            public void Set(string text, bool changed, bool highlight = false, string? iconName = null, bool isCursed = false,
                bool isUnidentified = false, string? markup = null)
            {
                cursed?.SetOpacity(isCursed ? 1 : 0);
                unidentified?.SetOpacity(isUnidentified ? 1 : 0);
                if (icon != null)
                {
                    var texture = iconName == null ? null : Icon(iconName, iconSize);
                    if (texture != null) icon.SetFromPaintable(texture);
                    else icon.Clear();
                }
                if (markup != null) this.text.SetMarkup(markup);
                else this.text.SetText(text);
                dot.SetOpacity(changed ? 1 : 0);
                var row = Widget.GetParent();   //the ListBoxRow, once appended
                if (row == null) return;
                if (highlight) row.AddCssClass("adedit-unobtainable-row");
                else row.RemoveCssClass("adedit-unobtainable-row");
            }
        }

        /// <summary>Loads the plugin's CSS (dots, info bar) if it isn't loaded yet.</summary>
        public static void EnsureCss() => LoadCss();

        private static void LoadCss()
        {
            if (cssLoaded) return;
            cssLoaded = true;
            var display = Gdk.Display.GetDefault();
            if (display == null) return;
            var css = Gtk.CssProvider.New();
            css.LoadFromString(
                ".adedit-dot { background-color: @accent_bg_color; border-radius: 3px; min-width: 6px; min-height: 6px; }\n" +
                "row.adedit-unobtainable-row:not(:selected) { box-shadow: inset 0 0 0 1px alpha(@warning_color, 0.7); background-color: alpha(@warning_color, 0.10); }\n" +
                "row.adedit-drop-before { box-shadow: inset 0 2px 0 0 @accent_bg_color; }\n" +
                "row.adedit-drop-after { box-shadow: inset 0 -2px 0 0 @accent_bg_color; }\n" +
                "button.adedit-item.adedit-subtext { padding-top: 0; padding-bottom: 0; }\n" +
                "button.adedit-item.adedit-icon-only { padding: 8px; min-width: 0; min-height: 0; }\n" +
                "button.adedit-item.adedit-subtext label.caption { font-size: 0.75em; margin-top: -2px; }\n" +
                "button.adedit-item.adedit-unobtainable { box-shadow: inset 0 0 0 1px alpha(@warning_color, 0.7); background-color: alpha(@warning_color, 0.10); }\n" +
                "button.adedit-item:checked { background-color: @accent_bg_color; color: @accent_fg_color; font-weight: bold; }\n" +
                "button.adedit-girl { padding: 4px; border-radius: 6px; }\n" +
                ".adedit-girl-name { background-color: rgba(0, 0, 0, 0.62); color: white; font-weight: bold; padding: 1px 0; }\n" +
                "button.adedit-girl-selected { box-shadow: inset 0 0 0 3px @accent_bg_color; }\n" +
                ".adedit-warning-dot { background-color: @warning_color; border-radius: 4px; min-width: 8px; min-height: 8px; }\n" +
                ".adedit-info { background-color: alpha(@warning_bg_color, 0.25); border: 1px solid alpha(@warning_bg_color, 0.6);" +
                " border-radius: 6px; padding: 8px; }\n");
            Gtk.StyleContext.AddProviderForDisplay(display, css, Gtk.Constants.STYLE_PROVIDER_PRIORITY_APPLICATION);
        }
    }
}
