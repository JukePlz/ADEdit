using System;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Spell picker for the GTK editor: rows from <see cref="SpellMenu"/>, element section headers that can't be
    /// picked, and the element icon in front of each spell (tri-elemental for Dark Wave).
    /// </summary>
    internal sealed class SpellPicker
    {
        private readonly Gtk.DropDown dropDown;
        private uint lastValid;
        private bool reverting;

        public SpellPicker()
        {
            var entries = SpellMenu.Entries;
            var names = new string[entries.Count];
            for (int i = 0; i < names.Length; i++) names[i] = entries[i].ToString();
            dropDown = Gtk.DropDown.NewFromStrings(names);

            var factory = Gtk.SignalListItemFactory.New();
            factory.OnSetup += (_, args) =>
            {
                var item = (Gtk.ListItem)args.Object;
                var box = Gtk.Box.New(Gtk.Orientation.Horizontal, 6);
                var image = Gtk.Image.New();
                image.SetPixelSize(16);
                var label = Gtk.Label.New(null);
                label.SetXalign(0);
                box.Append(image);
                box.Append(label);
                item.SetChild(box);
            };
            factory.OnBind += (_, args) =>
            {
                var item = (Gtk.ListItem)args.Object;
                var box = (Gtk.Box)item.GetChild()!;
                var image = (Gtk.Image)box.GetFirstChild()!;
                var label = (Gtk.Label)image.GetNextSibling()!;
                var entry = entries[(int)item.GetPosition()];
                //Headers and "None" have no icon (and no space for one); every spell row has one.
                image.SetVisible(entry.Icon != null);
                if (entry.Icon is string icon) image.SetFromPaintable(Ui.Icon(icon));
                image.SetSensitive(entry.IsSelectable);
                label.SetMarkup(Markup(entry));
                item.SetSelectable(entry.IsSelectable);
                item.SetActivatable(entry.IsSelectable);
            };
            dropDown.SetFactory(factory);
            dropDown.SetSizeRequest(190, -1);

            dropDown.OnNotify += (_, args) =>
            {
                if (args.Pspec.GetName() != "selected" || reverting) return;
                uint selected = dropDown.GetSelected();
                if (selected < entries.Count && !Pickable(entries[(int)selected]))
                {
                    reverting = true;
                    dropDown.SetSelected(lastValid);
                    reverting = false;
                    return;
                }
                lastValid = selected;
                Changed?.Invoke();
            };
        }

        public Gtk.Widget Widget => dropDown;

        /// <summary>Raised when the user picks a spell (not when <see cref="SelectSpell"/> is called while loading).</summary>
        public event Action? Changed;

        public byte SelectedSpell
        {
            get
            {
                var entries = SpellMenu.Entries;
                uint selected = dropDown.GetSelected();
                return selected < entries.Count && !entries[(int)selected].IsHeader ? entries[(int)selected].SpellId : (byte)0;
            }
        }

        /// <summary>
        /// Shows a spell id, including ones that can't be picked (Acid Rain); ids outside the table fall back to "None".
        /// Nothing is written unless the user picks another spell.
        /// </summary>
        public void SelectSpell(byte id)
        {
            int index = SpellMenu.IndexOf(id);
            lastValid = (uint)Math.Max(0, index);
            reverting = true;
            dropDown.SetSelected(lastValid);
            reverting = false;
        }

        public void SetSensitive(bool sensitive) => dropDown.SetSensitive(sensitive);

        /// <summary>"None" and every offered spell; not headers or spells the editor doesn't offer.</summary>
        private static bool Pickable(SpellMenuEntry entry) => entry.IsSelectable;

        private static string Markup(SpellMenuEntry entry)
        {
            string text = GLib.Functions.MarkupEscapeText(entry.Text, -1);
            if (entry.IsHeader) return $"<b><span foreground=\"gray\">— {text} —</span></b>";
            if (!Pickable(entry)) return $"<span foreground=\"gray\">{text}</span>";
            return text;
        }
    }
}
