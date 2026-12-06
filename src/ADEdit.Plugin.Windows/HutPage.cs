using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>"Monster Hut" tab of the WinForms editor. Mirrors the GTK HutPage.</summary>
    internal sealed class HutPage : TableLayoutPanel
    {
        private readonly EditSession session;
        private readonly ListBox slotList;

        private readonly ColoredTitle title;
        private readonly Label note;

        private readonly ComboBox eggSpecies;
        private readonly Button eggButton;
        private readonly Button emptyButton;
        private readonly Button newMonsterButton;
        private readonly Label actionNote;

        private readonly GroupBox monsterGroup;
        private readonly TextBox nameBox;
        private readonly Label nameError;
        private readonly Label speciesLabel;
        /// <summary>After the species name: the species' element icon, then the monster's current one when it differs.</summary>
        private readonly FlowLayoutPanel speciesElements = new FlowLayoutPanel
        {
            AutoSize = true, WrapContents = false, Margin = new Padding(0), Anchor = AnchorStyles.Left,
        };
        private readonly NumericUpDown levelInput;
        private readonly CheckBox byLevelCheck;
        private readonly NumericUpDown hpInput, mpInput, atkInput, defInput, luckInput;
        private readonly Label hpShown, mpShown, atkShown, defShown;
        private readonly Label expLabel, expGivenLabel;
        private readonly SpellComboBox[] spellCombos = new SpellComboBox[MonsterRecord.SpellSlotCount];
        private readonly NumericUpDown[] spellLevelInputs = new NumericUpDown[MonsterRecord.SpellSlotCount];
        private readonly CheckedListBox talentList;
        private readonly GroupBox talentGroup;

        private int current;
        private bool updating;

        public HutPage(EditSession session)
        {
            this.session = session;
            ColumnCount = 2;
            RowCount = 1;
            Dock = DockStyle.Fill;
            Padding = new Padding(Ui.Gap);
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            //Left: short reorder hint above the list, slot list, rename dictionary
            var left = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Margin = new Padding(0, 0, Ui.Gap * 2, 0) };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(Ui.Hint("Drag to reorder", 260), 0, 0);
            slotList = new ListBox { Dock = DockStyle.Fill, Margin = new Padding(0) };
            for (int i = 0; i < AzureDreamsSave.HutSlotCount; i++) slotList.Items.Add(SlotText(i));
            left.Controls.Add(slotList, 0, 1);
            var dictionaryButton = new Button { Text = "Rename dictionary…", AutoSize = true, Margin = new Padding(0, Ui.Gap, 0, 0) };
            dictionaryButton.Click += (_, _) => RenameDictionaryDialog.Show(session, FindForm());
            left.Controls.Add(dictionaryButton, 0, 2);
            Controls.Add(left, 0, 0);

            //Right: title, note, slot actions, monster, talents
            var editor = new TableLayoutPanel { ColumnCount = 1, RowCount = 5, Dock = DockStyle.Fill, Margin = new Padding(0), AutoScroll = true };
            for (int i = 0; i < 5; i++) editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            title = new ColoredTitle { Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 0, 0, 2) };
            editor.Controls.Add(title, 0, 0);
            //One line is always reserved for the note, so the boxes below don't jump between slots.
            note = Ui.Hint("", 560);
            note.MinimumSize = new Size(0, note.Font.Height);
            note.Margin = new Padding(0, 0, 0, Ui.Gap);
            editor.Controls.Add(note, 0, 1);

            //Slot actions
            var actions = Ui.Grid(5);
            actions.Controls.Add(Ui.Caption("Species"), 0, 0);
            eggSpecies = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140, Anchor = AnchorStyles.Left };
            eggSpecies.Items.AddRange(MonsterDatabase.Species.Cast<object>().ToArray());
            eggSpecies.SelectedIndex = 0;
            actions.Controls.Add(eggSpecies, 1, 0);
            eggButton = new Button { Text = "Make egg", AutoSize = true, Anchor = AnchorStyles.Left };
            actions.Controls.Add(eggButton, 2, 0);
            newMonsterButton = new Button { Text = "New monster", AutoSize = true, Anchor = AnchorStyles.Left };
            actions.Controls.Add(newMonsterButton, 3, 0);
            emptyButton = new Button { Text = "Empty slot", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(Ui.Gap * 3, 3, 0, 3) };
            actions.Controls.Add(emptyButton, 4, 0);
            actionNote = Ui.Hint("", 540);
            actionNote.ForeColor = Ui.WarningText;   //why the slot can't be replaced
            actions.Controls.Add(actionNote, 0, 1);
            actions.SetColumnSpan(actionNote, 5);
            editor.Controls.Add(Ui.Section("Slot", actions), 0, 2);

            //Monster: two caption / field / note column pairs, then the spells
            var grid = Ui.Grid(7);
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.Gap * 2));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            int row = 0;
            nameBox = new TextBox { MaxLength = session.MonsterNameMaxLength, Width = Ui.NumberWidth + 24, Anchor = AnchorStyles.Left };
            speciesLabel = Ui.Value();
            AddPair(grid, row, 0, "Name", nameBox, null);
            var speciesCell = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), Anchor = AnchorStyles.Left };
            speciesLabel.Margin = new Padding(0, 0, Ui.Gap / 2, 0);
            speciesCell.Controls.Add(speciesLabel);
            speciesCell.Controls.Add(speciesElements);
            AddPair(grid, row, 4, "Species", speciesCell, null);
            row++;
            levelInput = Ui.Number(1, MonsterDatabase.MaxLevel);
            byLevelCheck = new CheckBox { Text = "Stats defined by level", AutoSize = true, Checked = true, Anchor = AnchorStyles.Left };
            AddPair(grid, row, 0, "Level", levelInput, null);
            grid.Controls.Add(byLevelCheck, 4, row);
            grid.SetColumnSpan(byLevelCheck, 3);
            row++;
            hpInput = Ui.Number(1, 255); hpShown = Dim();
            mpInput = Ui.Number(0, 255); mpShown = Dim();
            atkInput = Ui.Number(0, 255); atkShown = Dim();
            defInput = Ui.Number(0, 255); defShown = Dim();
            AddPair(grid, row, 0, "HP", hpInput, hpShown);
            AddPair(grid, row, 4, "MP", mpInput, mpShown);
            row++;
            AddPair(grid, row, 0, "ATK", atkInput, atkShown);
            AddPair(grid, row, 4, "DEF", defInput, defShown);
            row++;
            luckInput = Ui.Number(0, 255);
            expLabel = Ui.Value();
            AddPair(grid, row, 0, "Luck", luckInput, null);
            grid.Controls.Add(Ui.Caption("EXP"), 4, row);
            grid.Controls.Add(expLabel, 5, row);
            grid.SetColumnSpan(expLabel, 2);
            row++;
            //EXP given, as smaller grey text under the total
            expGivenLabel = Dim();
            expGivenLabel.Font = new Font(Font.FontFamily, Font.Size - 1);
            expGivenLabel.Margin = new Padding(3, 0, Ui.Gap, 3);
            grid.Controls.Add(expGivenLabel, 5, row);
            grid.SetColumnSpan(expGivenLabel, 2);
            row++;
            nameError = new Label { AutoSize = true, ForeColor = Color.DarkRed, Margin = new Padding(0, 0, 0, 3), Visible = false };
            grid.Controls.Add(nameError, 0, row);
            grid.SetColumnSpan(nameError, 7);
            row++;
            for (int slot = 0; slot < MonsterRecord.SpellSlotCount; slot++)
            {
                var caption = Ui.Caption($"Spell {slot + 1}");
                if (slot == 0) caption.Margin = new Padding(0, Ui.Gap + 3, Ui.Gap, 3);
                grid.Controls.Add(caption, 0, row);
                spellCombos[slot] = new SpellComboBox { Anchor = AnchorStyles.Left };
                if (slot == 0) spellCombos[slot].Margin = new Padding(3, Ui.Gap + 3, 3, 3);
                grid.Controls.Add(spellCombos[slot], 1, row);
                grid.SetColumnSpan(spellCombos[slot], 2);
                spellLevelInputs[slot] = Ui.Number(0, MonsterRecord.MaxSpellLevel);
                if (slot == 0) spellLevelInputs[slot].Margin = new Padding(3, Ui.Gap + 3, 3, 3);
                var levelCaption = Ui.Caption("Level");
                if (slot == 0) levelCaption.Margin = new Padding(0, Ui.Gap + 3, Ui.Gap, 3);
                grid.Controls.Add(levelCaption, 4, row);
                grid.Controls.Add(spellLevelInputs[slot], 5, row);
                row++;
            }
            monsterGroup = Ui.Section("Monster", grid);
            editor.Controls.Add(monsterGroup, 0, 3);

            //Talents: three columns, every talent visible without scrolling
            talentList = new CheckedListBox { CheckOnClick = true, MultiColumn = true, BorderStyle = BorderStyle.None, BackColor = SystemColors.Control, IntegralHeight = false };
            foreach (var talent in MonsterDatabase.Talents) talentList.Items.Add(talent);
            int rows = (talentList.Items.Count + 2) / 3;
            talentList.Height = rows * talentList.ItemHeight + 2;
            talentList.Resize += (_, _) => talentList.ColumnWidth = Math.Max(1, talentList.ClientSize.Width / 3);
            talentGroup = Ui.Section("Talents", talentList);
            talentList.Dock = DockStyle.Top;   //keep the exact height, so the talents fill three columns
            talentGroup.AutoSize = false;
            talentGroup.Dock = DockStyle.Top;   //the last table row takes the spare height; the box shouldn't
            talentGroup.Height = talentList.Height + talentGroup.Height - talentGroup.DisplayRectangle.Height;
            editor.Controls.Add(talentGroup, 0, 4);

            Controls.Add(editor, 1, 0);

            //Events
            slotList.SelectedIndexChanged += (_, _) =>
            {
                if (updating || slotList.SelectedIndex < 0) return;
                if (slotList.SelectedIndex >= session.HutCapacity)
                {
                    updating = true;
                    slotList.SelectedIndex = current;
                    updating = false;
                    return;
                }
                Load(slotList.SelectedIndex);
            };
            new ListReorder(slotList, () => session.HutCapacity, _ => true, (from, to) =>
            {
                session.MoveHutSlot(from, to);
                for (int i = Math.Min(from, to); i <= Math.Max(from, to); i++) RefreshText(i);
            }, SlotRow, GameIcons.HasPortraits ? GameIcons.PortraitSize : 0);
            eggButton.Click += (_, _) =>
            {
                session.ReplaceHutSlot(current, ((SpeciesInfo)eggSpecies.SelectedItem!).Id);
                Load(current);
            };
            newMonsterButton.Click += (_, _) =>
            {
                session.ReplaceWithNewMonster(current, ((SpeciesInfo)eggSpecies.SelectedItem!).Id);
                Load(current);
                RefreshText(current);
            };
            eggSpecies.SelectedIndexChanged += (_, _) => UpdateNewMonsterButton();
            emptyButton.Click += (_, _) =>
            {
                session.ReplaceHutSlot(current, null);
                Load(current);
            };
            nameBox.TextChanged += (_, _) =>
            {
                if (updating) return;
                string name = nameBox.Text;
                string? error = session.ValidateMonsterName(name);
                nameError.Text = error ?? "";
                nameError.Visible = error != null;
                if (error == null) Edit(r => r.Name = name);
            };
            levelInput.ValueChanged += (_, _) =>
            {
                if (updating) return;
                Edit(r => r.SetLevel((int)levelInput.Value, recalculate: byLevelCheck.Checked));
                Load(current);
            };
            hpInput.ValueChanged += (_, _) => Edit(r => r.Hp = (byte)hpInput.Value);
            mpInput.ValueChanged += (_, _) => Edit(r => r.Mp = (byte)mpInput.Value);
            atkInput.ValueChanged += (_, _) => Edit(r => r.Atk = (byte)atkInput.Value);
            defInput.ValueChanged += (_, _) => Edit(r => r.Def = (byte)defInput.Value);
            luckInput.ValueChanged += (_, _) => Edit(r => r.Luck = (byte)luckInput.Value);
            for (int slot = 0; slot < MonsterRecord.SpellSlotCount; slot++)
            {
                int s = slot;
                spellCombos[s].SelectedIndexChanged += (_, _) =>
                {
                    if (updating) return;
                    byte spell = spellCombos[s].SelectedSpell;
                    Edit(r =>
                    {
                        r.SetSpell(s, spell);
                        //Keep the slot like the game writes it: an empty slot has level 0, a spell has at least level 1.
                        if (spell == 0) r.SetSpellLevel(s, 0);
                        else if (r.GetSpellLevel(s) == 0) r.SetSpellLevel(s, 1);
                    });
                    Load(current);
                };
                spellLevelInputs[s].ValueChanged += (_, _) => Edit(r => r.SetSpellLevel(s, (byte)spellLevelInputs[s].Value));
            }
            talentList.ItemCheck += (_, e) =>
            {
                uint bit = ((TalentInfo)talentList.Items[e.Index]).Bit;
                bool set = e.NewValue == CheckState.Checked;
                Edit(r => r.Talents = set ? r.Talents | bit : r.Talents & ~bit);
            };

            slotList.SelectedIndex = 0;
        }

        private void Edit(Action<MonsterRecord> change)
        {
            if (updating) return;
            session.EditFamiliar(current, change);
            RefreshShown();
            RefreshText(current);
            RefreshTitle();
        }

        private void Load(int index)
        {
            current = index;
            updating = true;

            RefreshTitle();
            var slot = session.GetHutSlot(index);
            var live = session.GetLiveFamiliar(index);
            string? readOnly = session.WhyFamiliarIsReadOnly(index);
            string? cantReplace = session.WhyHutSlotCantBeReplaced(index);

            note.Text = live != null && readOnly != null ? readOnly
                : session.GetCarriedCopy(index) != null
                ? "Carried in Koh's inventory. The game uses the inventory copy; edits are written to both copies."
                : "";

            eggSpecies.Enabled = cantReplace == null;
            eggButton.Enabled = cantReplace == null;
            UpdateNewMonsterButton();
            emptyButton.Enabled = cantReplace == null && slot.Kind != HutSlotKind.Empty;
            actionNote.Text = cantReplace ?? "";
            //Default the egg species to the slot's own monster (or egg); an empty slot keeps the last choice.
            byte species = live?.Species ?? slot.Species;
            if (slot.Kind != HutSlotKind.Empty && MonsterDatabase.FindSpecies(species) != null)
                eggSpecies.SelectedIndex = species - 1;

            monsterGroup.Visible = live != null;
            monsterGroup.Enabled = readOnly == null;
            talentGroup.Visible = live != null;
            talentGroup.Enabled = readOnly == null;
            if (live != null)
            {
                nameBox.Text = live.Name;
                nameError.Text = "";
                nameError.Visible = false;
                speciesLabel.Text = MonsterDatabase.SpeciesName(live.Species);
                ShowSpeciesElements(live.Species, live.Element);
                levelInput.Value = Math.Max(1, (int)live.Level);
                hpInput.Value = Math.Max(1, (int)live.Hp);
                mpInput.Value = live.Mp;
                atkInput.Value = live.Atk;
                defInput.Value = live.Def;
                luckInput.Value = live.Luck;
                expLabel.Text = $"{live.Exp:N0}";
                expGivenLabel.Text = $"{live.ExpGiven:N0} given when defeated";
                for (int n = 0; n < MonsterRecord.SpellSlotCount; n++)
                {
                    spellCombos[n].SelectSpell(live.GetSpell(n));
                    spellLevelInputs[n].Value = Math.Min((int)live.GetSpellLevel(n), MonsterRecord.MaxSpellLevel);
                    spellLevelInputs[n].Enabled = live.GetSpell(n) != 0;
                }
                for (int i = 0; i < talentList.Items.Count; i++)
                    talentList.SetItemChecked(i, (live.Talents & ((TalentInfo)talentList.Items[i]).Bit) != 0);
                RefreshShown();
            }

            updating = false;
            RefreshText(index);
        }

        private void RefreshShown()
        {
            var live = session.GetLiveFamiliar(current);
            if (live == null) return;
            hpShown.Text = Shown(live.Hp, live.ShownHp);
            mpShown.Text = Shown(live.Mp, live.ShownMp);
            atkShown.Text = Shown(live.Atk, live.ShownAtk);
            defShown.Text = Shown(live.Def, live.ShownDef);
        }

        private static string Shown(byte value, byte shown) => shown != value ? $"shown as {shown}" : "";

        /// <summary>
        /// "Slot N: NAME (Species LvX)": the monster's own name in the colour of its actual element (record +0x14, which
        /// items can change), the species name in the species' default element colour. Eggs colour the species name.
        /// </summary>
        private void RefreshTitle()
        {
            var runs = new System.Collections.Generic.List<(string, Color)> { ($"Slot {current + 1}: ", SystemColors.ControlText) };
            runs.AddRange(SlotRuns(current, SystemColors.ControlText));
            title.SetRuns(runs);
        }

        /// <summary>
        /// A slot's text as coloured runs, for the title and the slot list: "NAME (Species LvX)" with the monster's own
        /// name in the colour of its actual element (record +0x14, which items can change) and the species name in the
        /// species' default element colour; eggs colour the species name. <paramref name="text"/> is the plain colour.
        /// </summary>
        private System.Collections.Generic.List<(string Text, Color Color)> SlotRuns(int index, Color text)
        {
            var runs = new System.Collections.Generic.List<(string, Color)>();
            var slot = session.GetHutSlot(index);
            var live = slot.Kind == HutSlotKind.Familiar ? session.GetLiveFamiliar(index) : null;
            if (live != null)
            {
                runs.AddRange(Ui.ElementRuns(live.Name, Elements.OfMonster(live.Species, live.Element), text));
                runs.Add((" (", text));
                runs.AddRange(Ui.ElementRuns(MonsterDatabase.SpeciesName(live.Species), Elements.OfSpecies(live.Species), text));
                runs.Add(($" Lv{live.Level})", text));
            }
            else if (slot.Kind == HutSlotKind.Egg)
            {
                runs.Add(("Egg of ", text));
                runs.AddRange(Ui.ElementRuns(MonsterDatabase.SpeciesName(slot.Species), Elements.OfSpecies(slot.Species), text));
            }
            else runs.Add((session.DescribeHutSlot(index), text));
            return runs;
        }

        private string SlotText(int index) => index >= session.HutCapacity ? "Locked" : session.DescribeHutSlot(index);

        private Ui.SlotRow SlotRow(int index) => new Ui.SlotRow((index + 1).ToString(), SlotText(index),
            index < session.HutCapacity && session.IsHutSlotChanged(index), index >= session.HutCapacity,
            IconColumn: true, IconName: session.HutSlotPortrait(index) is string portrait && GameIcons.PathFor(portrait) != null ? portrait : session.HutSlotIcon(index), FlagColumns: false,
            Runs: index < session.HutCapacity ? SlotRuns(index, SystemColors.WindowText) : null);

        /// <summary>After the hut changed stage on the Buildings tab: relabels every slot (locked rows) and keeps an unlocked one selected.</summary>
        public void RefreshCapacity()
        {
            if (current >= session.HutCapacity) current = 0;
            for (int i = 0; i < slotList.Items.Count; i++) RefreshText(i);
            Load(current);
        }

        private void RefreshText(int index)
        {
            bool wasUpdating = updating;
            updating = true;
            slotList.Items[index] = SlotText(index);
            slotList.Invalidate(slotList.GetItemRectangle(index));   //the icon can change with the same text
            if (slotList.SelectedIndex != current) slotList.SelectedIndex = current;
            updating = wasUpdating;
        }

        /// <summary>Caption, field and an optional note in columns <paramref name="column"/> .. +2.</summary>
        private void ShowSpeciesElements(byte species, SpellElement element)
        {
            speciesElements.Controls.Clear();
            var shown = new System.Collections.Generic.List<ShownElement> { Elements.OfSpecies(species) };
            var current = Elements.OfMonster(species, element);
            if (current != shown[0]) shown.Add(current);
            foreach (var e in shown)
                if (Elements.Icon(e) is string icon)
                    speciesElements.Controls.Add(new PictureBox
                    {
                        Size = new Size(16, 16), SizeMode = PictureBoxSizeMode.Zoom, Image = Ui.Icon(icon, 16),
                        Margin = new Padding(0, 0, Ui.Gap / 2, 0),
                    });
        }

        private static void AddPair(TableLayoutPanel grid, int row, int column, string caption, Control field, Control? extra)
        {
            grid.Controls.Add(Ui.Caption(caption), column, row);
            grid.Controls.Add(field, column + 1, row);
            if (extra != null) grid.Controls.Add(extra, column + 2, row);
        }

        private static Label Dim()
        {
            var label = Ui.Value();
            label.ForeColor = SystemColors.GrayText;
            return label;
        }

        /// <summary>New monster: every species that hatches from an egg (not Kewne), when the slot can be replaced.</summary>
        private void UpdateNewMonsterButton()
        {
            newMonsterButton.Enabled = session.WhyHutSlotCantBeReplaced(current) == null
                && eggSpecies.SelectedItem is SpeciesInfo species && MonsterDatabase.FindFreshMonster(species.Id) != null;
        }
    }
}
