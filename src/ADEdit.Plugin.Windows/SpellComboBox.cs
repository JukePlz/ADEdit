using System;
using System.Drawing;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Spell picker: rows from <see cref="SpellMenu"/>, with element section headers (not selectable) and the
    /// element icon in front of each spell (tri-elemental for Dark Wave).
    /// </summary>
    internal sealed class SpellComboBox : ComboBox
    {
        private static readonly Color SelectedBack = Color.FromArgb(204, 232, 255);
        private int lastValid;
        private bool reverting;

        public SpellComboBox()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            //With game icons on, rows fit the game's 16 px element icons.
            if (PluginSettings.Current.GameIcons) ItemHeight = Math.Max(ItemHeight, GameIcons.SmallSize + 2);
            Width = 170;
            MaxDropDownItems = 20;
            foreach (var entry in SpellMenu.Entries) Items.Add(entry);
            SelectedIndex = 0;
        }

        public byte SelectedSpell => SelectedItem is SpellMenuEntry e && !e.IsHeader ? e.SpellId : (byte)0;

        /// <summary>
        /// Shows a spell id, including ones that can't be picked (Acid Rain); ids outside the table fall back to "None".
        /// Nothing is written unless the user picks another spell.
        /// </summary>
        public void SelectSpell(byte id)
        {
            int index = SpellMenu.IndexOf(id);
            reverting = true;   //showing a value isn't a user pick, and may show a row that can't be picked
            SelectedIndex = index >= 0 ? index : 0;
            reverting = false;
            lastValid = SelectedIndex;
        }

        /// <summary>"None" and every offered spell; not headers or spells the editor doesn't offer.</summary>
        private static bool Pickable(SpellMenuEntry entry) => entry.IsSelectable;

        private SpellMenuEntry Entry(int index) => (SpellMenuEntry)Items[index]!;

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            if (reverting) return;
            if (SelectedIndex >= 0 && !Pickable(Entry(SelectedIndex)))
            {
                //Headers and spells that aren't offered can't be picked: step past them in the direction the selection moved.
                int step = SelectedIndex > lastValid ? 1 : -1;
                int target = SelectedIndex + step;
                while (target >= 0 && target < Items.Count && !Pickable(Entry(target))) target += step;
                if (target < 0 || target >= Items.Count) target = lastValid;
                reverting = true;
                SelectedIndex = target;
                reverting = false;
                if (target == lastValid) return;
            }
            lastValid = SelectedIndex;
            base.OnSelectedIndexChanged(e);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var entry = Entry(e.Index);
            bool editBox = (e.State & DrawItemState.ComboBoxEdit) != 0;
            bool selected = (e.State & DrawItemState.Selected) != 0 && Pickable(entry);

            using (var back = new SolidBrush(selected && !editBox ? SelectedBack : (Enabled ? BackColor : SystemColors.Control)))
                e.Graphics.FillRectangle(back, e.Bounds);

            var bounds = e.Bounds;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            Color text = Enabled && Pickable(entry) ? SystemColors.WindowText : SystemColors.GrayText;

            if (entry.IsHeader)
            {
                using var bold = new Font(e.Font ?? Font, FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics, "— " + entry.Text + " —", bold, bounds, SystemColors.GrayText, flags);
                return;
            }

            int x = bounds.X + 2;
            if (entry.Icon is string icon)
            {
                int size = Math.Min(16, bounds.Height - 2);
                if (Ui.Icon(icon, size) is Image image)
                {
                    if (Enabled && Pickable(entry)) e.Graphics.DrawImage(image, x, bounds.Y + (bounds.Height - size) / 2, size, size);
                    else ControlPaint.DrawImageDisabled(e.Graphics, image, x, bounds.Y + (bounds.Height - size) / 2, BackColor);
                }
                x += size + 6;
            }
            TextRenderer.DrawText(e.Graphics, entry.Text, e.Font ?? Font, new Rectangle(x, bounds.Y, bounds.Right - x, bounds.Height), text, flags);
        }
    }
}
