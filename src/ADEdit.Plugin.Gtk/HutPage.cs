using System;
using System.Collections.Generic;
using System.Linq;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>"Monster Hut" tab of the GTK editor window.</summary>
    internal sealed class HutPage
    {
        private readonly EditSession session;
        private readonly Gtk.ListBox slotList;
        private readonly List<Ui.SlotRow> slotRows = new List<Ui.SlotRow>();

        private readonly Gtk.Label title;
        private readonly Gtk.Label note;

        //Slot actions
        private readonly Gtk.DropDown eggSpecies;
        private readonly Gtk.Button eggButton;
        private readonly Gtk.Button emptyButton;
        private readonly Gtk.Button newMonsterButton;
        private readonly Gtk.Label actionNote;

        //Monster fields
        private readonly Gtk.Widget monsterFrame, talentFrame;
        private readonly Gtk.Entry nameEntry;
        private readonly Gtk.Label nameError;
        private readonly Gtk.Label speciesLabel;
        /// <summary>After the species name: the species' element icon, then the monster's current one when it differs.</summary>
        private readonly Gtk.Box speciesElements = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap / 2);
        private readonly Gtk.SpinButton levelSpin;
        private readonly Gtk.CheckButton byLevelCheck;
        private readonly Gtk.SpinButton hpSpin, mpSpin, atkSpin, defSpin, luckSpin;
        private readonly Gtk.Label hpShown, mpShown, atkShown, defShown;
        private readonly Gtk.Label expLabel, expGivenLabel;
        private readonly SpellPicker[] spellPickers = new SpellPicker[MonsterRecord.SpellSlotCount];
        private readonly Gtk.SpinButton[] spellLevelSpins = new Gtk.SpinButton[MonsterRecord.SpellSlotCount];
        private readonly List<(Gtk.CheckButton check, uint bit)> talentChecks = new List<(Gtk.CheckButton, uint)>();

        private int current;
        private bool updating;

        private readonly Gtk.ScrolledWindow listScroller;

        public Gtk.Widget Widget { get; }

        public HutPage(EditSession session, Gtk.Window? parent = null)
        {
            this.session = session;

            var root = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap * 2);
            Ui.Margins(root, Ui.Gap);

            //Slot list
            slotList = Gtk.ListBox.New();
            slotList.SetSelectionMode(Gtk.SelectionMode.Browse);
            for (int i = 0; i < AzureDreamsSave.HutSlotCount; i++)
            {
                var slotRow = new Ui.SlotRow((i + 1).ToString(), iconColumn: true, flagColumns: false,
                    iconSide: GameIcons.HasPortraits ? GameIcons.PortraitSize : 0);
                slotRows.Add(slotRow);
                slotList.Append(slotRow.Widget);
                if (i >= session.HutCapacity) slotList.GetRowAtIndex(i)!.SetSensitive(false);
            }
            listScroller = Gtk.ScrolledWindow.New();
            listScroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
            listScroller.SetSizeRequest(280, 400);
            listScroller.SetVexpand(true);
            listScroller.SetChild(slotList);
            //Short reorder hint above the list.
            var listBox = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap / 2);
            listBox.Append(Ui.Hint("Drag to reorder", 40));
            listBox.Append(listScroller);
            root.Append(listBox);
            new ReorderableList(slotList, listScroller, () => session.HutCapacity, _ => true, (from, to) =>
            {
                session.MoveHutSlot(from, to);
                for (int i = Math.Min(from, to); i <= Math.Max(from, to); i++) RefreshLabel(i);
                Load(to);
            }, () => current);
            var dictionaryButton = Gtk.Button.NewWithLabel("Rename dictionary…");
            dictionaryButton.SetHalign(Gtk.Align.Start);
            dictionaryButton.SetMarginTop(Ui.Gap / 2);
            dictionaryButton.OnClicked += (_, _) => RenameDictionaryDialog.Show(session, parent);
            listBox.Append(dictionaryButton);

            //Editor: title, note, slot actions, monster, talents
            var editor = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            editor.SetSizeRequest(560, -1);
            var heading = Gtk.Box.New(Gtk.Orientation.Vertical, 2);
            title = Gtk.Label.New(null);
            title.SetHalign(Gtk.Align.Start);
            title.AddCssClass("heading");
            heading.Append(title);
            //One line is always reserved for the note, so the frames below don't jump between slots.
            note = Ui.Hint("", 80);
            note.SetLines(1);
            note.SetText(" ");
            heading.Append(note);
            editor.Append(heading);

            //Slot actions
            var actions = Ui.Grid();
            actions.Attach(Ui.Caption("Species"), 0, 0, 1, 1);
            eggSpecies = Gtk.DropDown.NewFromStrings(MonsterDatabase.Species.Select(s => s.Name).ToArray());
            eggSpecies.SetSizeRequest(160, -1);
            actions.Attach(eggSpecies, 1, 0, 1, 1);
            eggButton = Gtk.Button.NewWithLabel("Make egg");
            actions.Attach(eggButton, 2, 0, 1, 1);
            newMonsterButton = Gtk.Button.NewWithLabel("New monster");
            actions.Attach(newMonsterButton, 3, 0, 1, 1);
            emptyButton = Gtk.Button.NewWithLabel("Empty slot");
            emptyButton.SetMarginStart(Ui.Gap * 2);
            actions.Attach(emptyButton, 4, 0, 1, 1);
            actionNote = Ui.Hint("", 70);
            actionNote.RemoveCssClass("dim-label");
            actionNote.AddCssClass("warning");   //why the slot can't be replaced
            actions.Attach(actionNote, 0, 1, 5, 1);
            editor.Append(Ui.Section("Slot", actions));

            //Monster: two caption / field / note column pairs, then the spells
            var grid = Ui.Grid();
            int row = 0;
            nameEntry = Gtk.Entry.New();
            nameEntry.SetMaxLength(session.MonsterNameMaxLength);
            nameEntry.SetWidthChars(8);
            nameEntry.SetHalign(Gtk.Align.Start);
            speciesLabel = Ui.Value();
            AddPair(grid, row, 0, "Name", nameEntry, null);
            var speciesCell = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap / 2);
            speciesCell.Append(speciesLabel);
            speciesCell.Append(speciesElements);
            AddPair(grid, row, 4, "Species", speciesCell, null);
            row++;
            levelSpin = Ui.Spin(1, MonsterDatabase.MaxLevel);
            byLevelCheck = Gtk.CheckButton.NewWithLabel("Stats defined by level");
            byLevelCheck.SetActive(true);
            AddPair(grid, row, 0, "Level", levelSpin, null);
            grid.Attach(byLevelCheck, 4, row, 3, 1);
            row++;
            hpSpin = Ui.Spin(1, 255); hpShown = Ui.Hint("", 20);
            mpSpin = Ui.Spin(0, 255); mpShown = Ui.Hint("", 20);
            atkSpin = Ui.Spin(0, 255); atkShown = Ui.Hint("", 20);
            defSpin = Ui.Spin(0, 255); defShown = Ui.Hint("", 20);
            AddPair(grid, row, 0, "HP", hpSpin, hpShown);
            AddPair(grid, row, 4, "MP", mpSpin, mpShown);
            row++;
            AddPair(grid, row, 0, "ATK", atkSpin, atkShown);
            AddPair(grid, row, 4, "DEF", defSpin, defShown);
            row++;
            luckSpin = Ui.Spin(0, 255);
            expLabel = Ui.Value();
            AddPair(grid, row, 0, "Luck", luckSpin, null);
            grid.Attach(Ui.Caption("EXP"), 4, row, 1, 1);
            grid.Attach(expLabel, 5, row, 2, 1);
            row++;
            //EXP given, as smaller grey text under the total
            expGivenLabel = Ui.Hint("", 40);
            expGivenLabel.AddCssClass("caption");
            grid.Attach(expGivenLabel, 5, row, 2, 1);
            row++;
            nameError = Ui.Hint("", 70);
            nameError.AddCssClass("error");
            nameError.SetVisible(false);
            grid.Attach(nameError, 0, row, 7, 1);
            row++;
            var columnGap = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
            columnGap.SetSizeRequest(Ui.Gap * 2, -1);
            grid.Attach(columnGap, 3, 0, 1, 1);
            for (int n = 0; n < MonsterRecord.SpellSlotCount; n++)
            {
                var caption = Ui.Caption($"Spell {n + 1}");
                spellPickers[n] = new SpellPicker();
                spellLevelSpins[n] = Ui.Spin(0, MonsterRecord.MaxSpellLevel);
                var levelCaption = Ui.Caption("Level");
                if (n == 0)
                    foreach (var w in new Gtk.Widget[] { caption, spellPickers[n].Widget, spellLevelSpins[n], levelCaption }) w.SetMarginTop(Ui.Gap);
                grid.Attach(caption, 0, row, 1, 1);
                grid.Attach(spellPickers[n].Widget, 1, row, 2, 1);
                grid.Attach(levelCaption, 4, row, 1, 1);
                grid.Attach(spellLevelSpins[n], 5, row, 1, 1);
                row++;
            }
            monsterFrame = Ui.Section("Monster", grid);
            editor.Append(monsterFrame);

            //Talents: three columns, every talent visible without scrolling
            var talentGrid = Gtk.Grid.New();
            talentGrid.SetColumnSpacing(Ui.Gap * 2);
            talentGrid.SetColumnHomogeneous(true);
            int rows = (MonsterDatabase.Talents.Count + 2) / 3;
            int t = 0;
            foreach (var talent in MonsterDatabase.Talents)
            {
                var check = Gtk.CheckButton.NewWithLabel(talent.Name);
                talentGrid.Attach(check, t / rows, t % rows, 1, 1);
                talentChecks.Add((check, talent.Bit));
                uint bit = talent.Bit;
                check.OnToggled += (_, _) => Edit(r => r.Talents = check.GetActive() ? r.Talents | bit : r.Talents & ~bit);
                t++;
            }
            talentFrame = Ui.Section("Talents", talentGrid);
            editor.Append(talentFrame);

            root.Append(editor);
            Widget = root;

            //Events
            slotList.OnRowSelected += (_, args) => { if (args.Row != null) Load(args.Row.GetIndex()); };
            eggButton.OnClicked += (_, _) =>
            {
                session.ReplaceHutSlot(current, MonsterDatabase.Species[(int)eggSpecies.GetSelected()].Id);
                Load(current);
            };
            newMonsterButton.OnClicked += (_, _) =>
            {
                session.ReplaceWithNewMonster(current, MonsterDatabase.Species[(int)eggSpecies.GetSelected()].Id);
                Load(current);
            };
            eggSpecies.OnNotify += (_, args) => { if (args.Pspec.GetName() == "selected") UpdateNewMonsterButton(); };
            emptyButton.OnClicked += (_, _) =>
            {
                session.ReplaceHutSlot(current, null);
                Load(current);
            };
            nameEntry.OnNotify += (_, args) =>
            {
                if (updating || args.Pspec.GetName() != "text") return;
                string name = nameEntry.GetText();
                string? error = session.ValidateMonsterName(name);
                nameError.SetText(error ?? "");
                nameError.SetVisible(error != null);
                if (error == null) Edit(r => r.Name = name);
            };
            levelSpin.OnValueChanged += (_, _) =>
            {
                if (updating) return;
                Edit(r => r.SetLevel(levelSpin.GetValueAsInt(), recalculate: byLevelCheck.GetActive()));
                Load(current);
            };
            hpSpin.OnValueChanged += (_, _) => Edit(r => r.Hp = (byte)hpSpin.GetValueAsInt());
            mpSpin.OnValueChanged += (_, _) => Edit(r => r.Mp = (byte)mpSpin.GetValueAsInt());
            atkSpin.OnValueChanged += (_, _) => Edit(r => r.Atk = (byte)atkSpin.GetValueAsInt());
            defSpin.OnValueChanged += (_, _) => Edit(r => r.Def = (byte)defSpin.GetValueAsInt());
            luckSpin.OnValueChanged += (_, _) => Edit(r => r.Luck = (byte)luckSpin.GetValueAsInt());
            for (int n = 0; n < MonsterRecord.SpellSlotCount; n++)
            {
                int s = n;
                spellPickers[s].Changed += () =>
                {
                    if (updating) return;
                    byte spell = spellPickers[s].SelectedSpell;
                    Edit(r =>
                    {
                        r.SetSpell(s, spell);
                        //Keep the slot like the game writes it: an empty slot has level 0, a spell has at least level 1.
                        if (spell == 0) r.SetSpellLevel(s, 0);
                        else if (r.GetSpellLevel(s) == 0) r.SetSpellLevel(s, 1);
                    });
                    Load(current);
                };
                spellLevelSpins[s].OnValueChanged += (_, _) => Edit(r => r.SetSpellLevel(s, (byte)spellLevelSpins[s].GetValueAsInt()));
            }

            for (int i = 0; i < AzureDreamsSave.HutSlotCount; i++) RefreshLabel(i);
            slotList.SelectRow(slotList.GetRowAtIndex(0));
            Load(0);
        }

        private void Edit(Action<MonsterRecord> change)
        {
            if (updating) return;
            session.EditFamiliar(current, change);
            RefreshShown();
            RefreshLabel(current);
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

            note.SetText(live != null && readOnly != null ? readOnly
                : session.GetCarriedCopy(index) != null
                ? "Carried in Koh's inventory. The game uses the inventory copy; edits are written to both copies."
                : " ");

            eggSpecies.SetSensitive(cantReplace == null);
            eggButton.SetSensitive(cantReplace == null);
            UpdateNewMonsterButton();
            emptyButton.SetSensitive(cantReplace == null && slot.Kind != HutSlotKind.Empty);
            actionNote.SetText(cantReplace ?? "");
            //Default the egg species to the slot's own monster (or egg); an empty slot keeps the last choice.
            byte species = live?.Species ?? slot.Species;
            if (slot.Kind != HutSlotKind.Empty && MonsterDatabase.FindSpecies(species) != null)
                eggSpecies.SetSelected((uint)(species - 1));

            monsterFrame.SetVisible(live != null);
            monsterFrame.SetSensitive(readOnly == null);
            talentFrame.SetVisible(live != null);
            talentFrame.SetSensitive(readOnly == null);
            if (live != null)
            {
                nameEntry.SetText(live.Name);
                nameError.SetText("");
                nameError.SetVisible(false);
                speciesLabel.SetText(MonsterDatabase.SpeciesName(live.Species));
                while (speciesElements.GetFirstChild() is Gtk.Widget old) speciesElements.Remove(old);
                var shown = new System.Collections.Generic.List<ShownElement> { Elements.OfSpecies(live.Species) };
                var currentElement = Elements.OfMonster(live.Species, live.Element);
                if (currentElement != shown[0]) shown.Add(currentElement);
                foreach (var e in shown)
                    if (Elements.Icon(e) is string icon)
                    {
                        var image = Gtk.Image.NewFromPaintable(Ui.Icon(icon));
                        image.SetPixelSize(16);
                        speciesElements.Append(image);
                    }
                levelSpin.SetValue(Math.Max(1, (int)live.Level));
                hpSpin.SetValue(live.Hp);
                mpSpin.SetValue(live.Mp);
                atkSpin.SetValue(live.Atk);
                defSpin.SetValue(live.Def);
                luckSpin.SetValue(live.Luck);
                expLabel.SetText($"{live.Exp:N0}");
                expGivenLabel.SetText($"{live.ExpGiven:N0} given when defeated");
                for (int n = 0; n < MonsterRecord.SpellSlotCount; n++)
                {
                    spellPickers[n].SelectSpell(live.GetSpell(n));
                    spellLevelSpins[n].SetValue(Math.Min((int)live.GetSpellLevel(n), MonsterRecord.MaxSpellLevel));
                    spellLevelSpins[n].SetSensitive(live.GetSpell(n) != 0);
                }
                foreach (var (check, bit) in talentChecks) check.SetActive((live.Talents & bit) != 0);
                RefreshShown();
            }

            updating = false;
            RefreshLabel(index);
        }

        private void RefreshShown()
        {
            var live = session.GetLiveFamiliar(current);
            if (live == null) return;
            hpShown.SetText(Shown(live.Hp, live.ShownHp));
            mpShown.SetText(Shown(live.Mp, live.ShownMp));
            atkShown.SetText(Shown(live.Atk, live.ShownAtk));
            defShown.SetText(Shown(live.Def, live.ShownDef));
        }

        private static string Shown(byte value, byte shown) => shown != value ? $"shown as {shown}" : "";

        /// <summary>
        /// "Slot N: NAME (Species LvX)": the monster's own name in the colour of its actual element (record +0x14, which
        /// items can change), the species name in the species' default element colour. Eggs colour the species name.
        /// </summary>
        private void RefreshTitle() => title.SetMarkup($"Slot {current + 1}: {SlotMarkup(current)}");

        /// <summary>
        /// A slot's text as markup, for the title and the slot list: "NAME (Species LvX)" with the monster's own name in
        /// the colour of its actual element (record +0x14, which items can change) and the species name in the species'
        /// default element colour; eggs colour the species name.
        /// </summary>
        private string SlotMarkup(int index)
        {
            static string E(string text) => GLib.Functions.MarkupEscapeText(text, -1);
            static string Species(byte species) => Ui.ElementMarkup(MonsterDatabase.SpeciesName(species), Elements.OfSpecies(species));
            var slot = session.GetHutSlot(index);
            var live = slot.Kind == HutSlotKind.Familiar ? session.GetLiveFamiliar(index) : null;
            return live != null
                ? $"{Ui.ElementMarkup(live.Name, Elements.OfMonster(live.Species, live.Element))} ({Species(live.Species)} Lv{live.Level})"
                : slot.Kind == HutSlotKind.Egg
                ? $"Egg of {Species(slot.Species)}"
                : E(session.DescribeHutSlot(index));
        }

        /// <summary>After the hut changed stage on the Buildings tab: locked rows follow it and an unlocked slot stays selected.</summary>
        public void RefreshCapacity()
        {
            for (int i = 0; i < AzureDreamsSave.HutSlotCount; i++)
            {
                slotList.GetRowAtIndex(i)!.SetSensitive(i < session.HutCapacity);
                RefreshLabel(i);
            }
            if (current >= session.HutCapacity)
            {
                slotList.SelectRow(slotList.GetRowAtIndex(0));
                Load(0);
            }
            else Load(current);
        }

        private void RefreshLabel(int index)
        {
            bool locked = index >= session.HutCapacity;
            slotRows[index].Set(locked ? "Locked" : session.DescribeHutSlot(index), !locked && session.IsHutSlotChanged(index),
                iconName: session.HutSlotPortrait(index) is string portrait && GameIcons.PathFor(portrait) != null ? portrait : session.HutSlotIcon(index), markup: locked ? null : SlotMarkup(index));
        }

        /// <summary>Caption, field and an optional note in columns <paramref name="column"/> .. +2.</summary>
        private static void AddPair(Gtk.Grid grid, int row, int column, string caption, Gtk.Widget field, Gtk.Widget? extra)
        {
            grid.Attach(Ui.Caption(caption), column, row, 1, 1);
            grid.Attach(field, column + 1, row, 1, 1);
            if (extra != null) grid.Attach(extra, column + 2, row, 1, 1);
        }

        /// <summary>New monster: every species that hatches from an egg (not Kewne), when the slot can be replaced.</summary>
        private void UpdateNewMonsterButton()
        {
            int selected = (int)eggSpecies.GetSelected();
            newMonsterButton.SetSensitive(session.WhyHutSlotCantBeReplaced(current) == null
                && selected >= 0 && selected < MonsterDatabase.Species.Count
                && MonsterDatabase.FindFreshMonster(MonsterDatabase.Species[selected].Id) != null);
        }
    }
}
