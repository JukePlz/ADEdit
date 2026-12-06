using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>Modal WinForms editor window. Mirrors the GTK EditorWindow.</summary>
    internal sealed class EditorForm : Form
    {

        private readonly EditSession session;
        private readonly NumericUpDown goldInput;

        //Inventory / Safe: one list each, on a small tab control; the slot editor on the right works on the active one.
        private readonly ListBox inventoryList, safeList;
        //Icon-only mode ("Icon Only" / "Item Labels" button): the picker shows each item as its icon alone, on square buttons, with
        //the name in a tooltip (0.5 s); items with a variant icon show it there and in both slot lists.
        private bool iconOnlyMode;
        private const int IconOnlyIconSize = 32, IconOnlyButtonSize = 40;
        private const string IconOnlyText = "Icon Only", ItemLabelsText = "Item Labels";
        private readonly ToolTip itemTips = new ToolTip { InitialDelay = 500, ReshowDelay = 100, AutoPopDelay = 10000 };
        private readonly SafeItemDrop inventoryDrop, safeDrop;
        private readonly TabControl listTabs;
        private readonly GroupBox itemSection;
        private readonly int[] selectedRow = new int[2];
        private IItemSlotList current;
        private ListBox currentList;
        private readonly Font boldFont, subtextFont;
        private readonly Button emptyButton;
        private readonly Label editorHint;

        private readonly Label slotTitle;
        private readonly PictureBox titleCursed, titleUnidentified;   //flag icons after the slot title
        private readonly ComboBox categoryCombo;
        private readonly TableLayoutPanel itemGrid;
        private readonly Panel gridScroller;
        private int itemButtonWidth = 1;
        private bool itemGroupHasIcons;
        /// <summary>Item icon size on the picker buttons (28 px tall).</summary>
        private const int ButtonIconSize = 20;

        /// <summary>With game icons on, item rows fit the game's 16 px item icons at their own size.</summary>
        private static int ItemRowIcon => PluginSettings.Current.GameIcons ? GameIcons.SmallSize : 0;
        private readonly Label valueLabel;
        private readonly NumericUpDown valueInput;
        private readonly CheckBox cursedCheck;
        private readonly CheckBox unidentifiedCheck;

        private int currentSlot;
        private bool updating;

        public byte[]? Result { get; private set; }

        public EditorForm(EditSession session)
        {
            this.session = session;

            Text = PluginInfo.FullName + " - Azure Dreams";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(10);

            var root = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Location = new Point(10, 10),
            };

            var warnings = new System.Collections.Generic.List<string>();
            if (!session.Save.IsChecksumValid)
                warnings.Add("This save's checksum doesn't match its contents. It will be recalculated when you click OK.");
            if (!session.Save.GoldCopiesMatch)
                warnings.Add($"The two stored gold values differ ({session.Save.Gold:N0} / {session.Save.GoldSummary:N0}). Changing gold writes both.");
            if (session.Save.SafeCapacity == null)
                warnings.Add($"Unrecognised Koh's house stage ({session.Save.KohHouseStage}); all 60 safe slots are editable.");
            if (session.ReleaseNote != null) warnings.Add(session.ReleaseNote);
            if (warnings.Count > 0) root.Controls.Add(InfoBar(warnings));

            //Player
            goldInput = Ui.Number(0, (int)AzureDreamsSave.MaxGold, 96);
            goldInput.ThousandsSeparator = true;   //display only; the value stays a plain number
            goldInput.Value = session.InitialGoldForEditor;
            var mainPage = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, Dock = DockStyle.Fill, Padding = new Padding(Ui.Gap) };
            mainPage.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainPage.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            mainPage.Controls.Add(Ui.Section("Player", BuildPlayerSection()), 0, 0);

            //Safe: slot list | slot editor
            var safeLayout = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, Margin = new Padding(0) };
            safeLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
            safeLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            safeLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            safeLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            boldFont = new Font(Font, FontStyle.Bold);
            subtextFont = new Font(Font.FontFamily, Font.Size - 1.5f);
            var inventory = session.InventorySlots;
            var safe = session.SafeSlots;

            //Inventory: rows can be dragged (or Alt+Up / Alt+Down) to reorder, and item buttons dropped to insert.
            inventoryList = NewSlotList(inventory);
            new ListReorder(inventoryList, () => inventory.MovableRows, _ => true, (from, to) =>
            {
                inventory.Move(from, to);
                RefreshAllRows();
            }, row => SlotRow(inventory, row), ItemRowIcon);
            inventoryDrop = NewItemDrop(inventoryList, inventory);
            inventoryList.DrawItem += (_, e) => inventoryDrop.DrawLine(e);   //after ListReorder's own row painting

            safeList = NewSlotList(safe);
            safeDrop = NewItemDrop(safeList, safe);
            safeList.DrawItem += (_, e) =>
            {
                if (e.Index < 0) return;
                Ui.DrawSlotRow(e, SlotRow(safe, e.Index));
                safeDrop.DrawLine(e);
            };

            listTabs = new TabControl { Dock = DockStyle.Fill, Margin = new Padding(0, 0, Ui.Gap * 2, 0) };
            foreach (var (name, list) in new[] { ("Inventory", inventoryList), ("Safe", safeList) })
            {
                var page = new TabPage(name) { Padding = new Padding(0) };
                page.Controls.Add(list);
                listTabs.TabPages.Add(page);
            }
            current = inventory;
            currentList = inventoryList;
            safeLayout.Controls.Add(listTabs, 0, 0);
            safeLayout.Controls.Add(Ui.Hint("A dot marks slots changed in this session.", 250), 0, 1);

            var editor = new TableLayoutPanel { ColumnCount = 1, RowCount = 5, Dock = DockStyle.Fill, Margin = new Padding(0) };
            editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            slotTitle = new Label { AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 0, 0, 0) };
            int titleIcon = slotTitle.Font.Height + 2;
            PictureBox FlagIcon(string name) => new PictureBox
            {
                Image = Ui.Icon(name, titleIcon),
                Size = new Size(titleIcon, titleIcon),
                Margin = new Padding(Ui.Gap / 2, 0, 0, 0),
                Visible = false,
            };
            titleCursed = FlagIcon("cursed");
            titleUnidentified = FlagIcon("unidentified");
            var titleRow = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                Margin = new Padding(0, 0, 0, Ui.Gap), Padding = new Padding(0),
            };
            titleRow.Controls.AddRange(new Control[] { slotTitle, titleCursed, titleUnidentified });
            editor.Controls.Add(titleRow, 0, 0);

            var categoryRow = Ui.Grid(4);
            categoryRow.Margin = new Padding(0, 0, 0, Ui.Gap);
            categoryRow.Controls.Add(Ui.Caption("Category"), 0, 0);
            //Picker groups, not save categories: a group can hold several categories (display only).
            categoryCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left };
            categoryCombo.Items.AddRange(ItemDatabase.PickerGroups.Cast<object>().ToArray());
            categoryCombo.Width = ItemDatabase.PickerGroups.Max(g => TextRenderer.MeasureText(g.Name, Font).Width)
                + SystemInformation.VerticalScrollBarWidth + Ui.Gap * 2;
            categoryRow.Controls.Add(categoryCombo, 1, 0);
            emptyButton = new Button { Text = "Empty slot", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(Ui.Gap * 2, 0, 0, 0),
                Image = Ui.Icon("empty_slot", 16), ImageAlign = ContentAlignment.MiddleLeft, TextImageRelation = TextImageRelation.ImageBeforeText };
            categoryRow.Controls.Add(emptyButton, 2, 0);
            //Icon-only mode: the picker shows icons alone (names in tooltips); variant icons there and in both slot lists.
            //A plain button (no pressed state) whose text names the mode it switches to.
            var iconOnly = new Button { Text = IconOnlyText, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(Ui.Gap, 0, 0, 0) };
            iconOnly.Click += (_, _) =>
            {
                iconOnlyMode = !iconOnlyMode;
                iconOnly.Text = iconOnlyMode ? ItemLabelsText : IconOnlyText;
                PopulateItems();
                inventoryList.Invalidate();
                safeList.Invalidate();
            };
            categoryRow.Controls.Add(iconOnly, 3, 0);
            editor.Controls.Add(categoryRow, 0, 1);

            //Buttons are as wide as the group's longest name (not stretched), left-aligned in the scroller, in as
            //many columns as fit its width (PopulateItems; recomputed when the scroller is resized).
            itemGrid = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new Point(Ui.Gap / 2, Ui.Gap / 2) };
            gridScroller = new Panel
            {
                AutoScroll = true,
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(Ui.Gap / 2),
                Margin = new Padding(0, 0, 0, Ui.Gap),
            };
            gridScroller.Controls.Add(itemGrid);
            editor.Controls.Add(gridScroller, 0, 2);
            gridScroller.Resize += (_, _) => { if (categoryCombo.SelectedItem != null && ColumnsThatFit() != itemGrid.ColumnCount) PopulateItems(); };

            var valueRow = Ui.Grid(4);
            valueLabel = Ui.Caption("");
            valueInput = Ui.Number(0, ItemDatabase.MaxItemValue);
            cursedCheck = new CheckBox { Text = "Cursed", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(Ui.Gap * 3, 3, Ui.Gap, 3) };
            unidentifiedCheck = new CheckBox { Text = "Unidentified", AutoSize = true, Anchor = AnchorStyles.Left };
            valueRow.Controls.Add(valueLabel, 0, 0);
            valueRow.Controls.Add(valueInput, 1, 0);
            valueRow.Controls.Add(cursedCheck, 2, 0);
            valueRow.Controls.Add(unidentifiedCheck, 3, 0);
            editor.Controls.Add(valueRow, 0, 3);

            editorHint = Ui.Hint(PickHint, 560);
            editor.Controls.Add(editorHint, 0, 4);

            safeLayout.Controls.Add(editor, 1, 0);
            safeLayout.SetRowSpan(editor, 2);

            itemSection = Ui.Section(current.Title, safeLayout, autoSize: false);
            mainPage.Controls.Add(itemSection, 0, 1);

            var tabs = new TabControl { Width = 900, Height = 640, Padding = new Point(10, 4) };
            var mainTab = new TabPage("Player & Safe");
            mainTab.Controls.Add(mainPage);
            var hutTab = new TabPage("Monster Hut");
            var hutPage = new HutPage(session);
            hutTab.Controls.Add(hutPage);
            tabs.TabPages.Add(mainTab);
            tabs.TabPages.Add(hutTab);
            var buildingsTab = new TabPage("Buildings");
            var buildingsPage = new BuildingsPage(session, () => { hutPage.RefreshCapacity(); SafeCapacityChanged(); });
            buildingsTab.Controls.Add(buildingsPage);
            tabs.TabPages.Add(buildingsTab);
            var recordsTab = new TabPage("Records");
            recordsTab.Controls.Add(new RecordsPage(session));
            tabs.TabPages.Add(recordsTab);
            var bookTab = new TabPage("Monster Book");
            bookTab.Controls.Add(new MonsterBookPage(session));
            tabs.TabPages.Add(bookTab);
            if (PluginSettings.Current.ExperimentalFeatures)
            {
                var eventsTab = new TabPage("Events");
                eventsTab.Controls.Add(new EventsPage(session, buildingsPage.RefreshAll));
                tabs.TabPages.Add(eventsTab);
            }
            root.Controls.Add(tabs);
            //Windows creates a tab's controls the first time it is shown, which made the first switch to a busy tab
            //(the Monster Book's ~140 controls) slow and drawn in pieces. Create them once the dialog is up instead.
            Shown += (_, _) => BeginInvoke(() => { foreach (TabPage page in tabs.TabPages) CreateHandles(page); });
            //Draw a newly selected tab in one go: without this its controls appear one by one over the old tab's picture.
            tabs.Selecting += (_, _) => SetRedraw(tabs, false);
            tabs.Selected += (_, _) => { SetRedraw(tabs, true); tabs.Refresh(); };

            //Buttons, in the Windows order: OK, then Cancel on the right.
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, Ui.Gap, 0, 0) };
            var okButton = new Button { Text = "OK", Width = 88 };
            var cancelButton = new Button { Text = "Cancel", Width = 88, DialogResult = DialogResult.Cancel };
            buttons.Controls.Add(cancelButton);
            buttons.Controls.Add(okButton);
            root.Controls.Add(buttons);

            AcceptButton = okButton;
            CancelButton = cancelButton;
            Controls.Add(root);

            //Events
            okButton.Click += (_, _) =>
            {
                session.NewGold = (uint)goldInput.Value;
                Result = session.Apply();
                DialogResult = DialogResult.OK;
                Close();
            };

            foreach (var list in new[] { inventoryList, safeList })
            {
                var owner = list;
                owner.SelectedIndexChanged += (_, _) =>
                {
                    if (updating || owner != currentList || owner.SelectedIndex < 0) return;
                    if (owner.SelectedIndex >= current.SelectableRows)
                    {
                        //Locked slots can't be selected; go back to the slot being edited.
                        updating = true;
                        owner.SelectedIndex = currentSlot;
                        updating = false;
                        return;
                    }
                    LoadSlot(owner.SelectedIndex);
                };
            }
            listTabs.SelectedIndexChanged += (_, _) =>
            {
                selectedRow[currentList == inventoryList ? 0 : 1] = currentSlot;
                bool inv = listTabs.SelectedIndex == 0;
                current = inv ? session.InventorySlots : session.SafeSlots;
                currentList = inv ? inventoryList : safeList;
                itemSection.Text = current.Title;
                updating = true;
                currentList.SelectedIndex = selectedRow[inv ? 0 : 1];
                updating = false;
                LoadSlot(currentList.SelectedIndex);
            };
            categoryCombo.SelectedIndexChanged += (_, _) =>
            {
                if (!updating) PopulateItems();
            };
            emptyButton.Click += (_, _) => ItemChanged(current.Set(currentSlot, null));
            valueInput.ValueChanged += (_, _) =>
            {
                if (updating) return;
                current.SetValue(currentSlot, (int)valueInput.Value);
                int stored = ItemDatabase.ValueOf(current.Get(currentSlot));   //coin gold can round to what the game can hold
                if (stored != (int)valueInput.Value) { updating = true; valueInput.Value = stored; updating = false; }
                RefreshSlotText(currentSlot);
                RefreshTitle();
            };
            cursedCheck.CheckedChanged += (_, _) => FlagChanged(cursedCheck, ItemFlags.Cursed);
            unidentifiedCheck.CheckedChanged += (_, _) => FlagChanged(unidentifiedCheck, ItemFlags.Unidentified);

            categoryCombo.SelectedItem = ItemDatabase.DefaultPickerGroup;
            currentList.SelectedIndex = 0;
        }

        private void LoadSlot(int index)
        {
            currentSlot = index;
            var slot = current.Get(index);
            var group = ItemDatabase.PickerGroupFor(slot);

            updating = true;
            if (group != null) categoryCombo.SelectedItem = group;
            updating = false;

            PopulateItems();
            RefreshEditorControls();
        }

        private void RefreshEditorControls()
        {
            var slot = current.Get(currentSlot);
            string? readOnly = current.WhyReadOnly(currentSlot);
            bool writable = readOnly == null;
            var kind = slot.IsEmpty || slot.Category == EditSession.FamiliarCategory ? ItemValueKind.None : ItemDatabase.ValueKindFor(slot.Category);

            updating = true;
            valueLabel.Text = kind == ItemValueKind.Bonus ? "Bonus (+/-)" : kind == ItemValueKind.Uses ? "Uses" : kind == ItemValueKind.Gold ? "Gold" : "Value";
            valueInput.Enabled = writable && kind != ItemValueKind.None;
            valueInput.Minimum = ItemDatabase.MinValueFor(kind);
            valueInput.Maximum = ItemDatabase.MaxValueFor(kind);
            valueInput.Value = kind != ItemValueKind.None
                ? Math.Clamp(ItemDatabase.ValueOf(slot), ItemDatabase.MinValueFor(kind), ItemDatabase.MaxValueFor(kind)) : 0;
            cursedCheck.Enabled = writable && !slot.IsEmpty && (ItemDatabase.CanBeCursed(slot.Category) || slot.HasFlag(ItemFlags.Cursed));
            unidentifiedCheck.Enabled = writable && !slot.IsEmpty;
            emptyButton.Enabled = writable && !slot.IsEmpty;
            itemGrid.Enabled = writable;
            editorHint.Text = readOnly ?? PickHint;
            editorHint.ForeColor = readOnly != null ? Ui.WarningText : SystemColors.GrayText;
            cursedCheck.Checked = slot.HasFlag(ItemFlags.Cursed);
            unidentifiedCheck.Checked = slot.HasFlag(ItemFlags.Unidentified);
            updating = false;

            RefreshTitle();
        }

        private void RefreshTitle()
        {
            slotTitle.Text = $"Slot {currentSlot + 1}: {current.Describe(currentSlot, flagWords: false)}";
            var titleSlot = current.Get(currentSlot);
            titleCursed.Visible = ItemDatabase.IsCursed(titleSlot);
            titleUnidentified.Visible = ItemDatabase.IsUnidentified(titleSlot);
        }

        private const string PickHint = "Picking an item resets its value and flags to 0 (coins: their default gold).";

        private ListBox NewSlotList(IItemSlotList list)
        {
            var box = new ListBox { Dock = DockStyle.Fill, Margin = new Padding(0), BorderStyle = BorderStyle.None };
            Ui.UseSlotRows(box, ItemRowIcon);
            for (int i = 0; i < list.RowCount; i++) box.Items.Add(list.Describe(i, flagWords: false));
            return box;
        }

        private SafeItemDrop NewItemDrop(ListBox box, IItemSlotList list) => new SafeItemDrop(box, list.CanInsert, (gap, item) =>
        {
            list.Insert(gap, item);
            RefreshAllRows();
            box.SelectedIndex = gap;   //loads the dropped item
        });

        private Ui.SlotRow SlotRow(IItemSlotList list, int index) => new Ui.SlotRow((index + 1).ToString(), list.Describe(index, flagWords: false),
            list.IsChanged(index), index >= list.SelectableRows, ItemDatabase.IsUnobtainable(list.Get(index)),
            IconColumn: true, IconName: ItemDatabase.IconFor(list.Get(index), iconOnlyMode),
            Cursed: ItemDatabase.IsCursed(list.Get(index)), Unidentified: ItemDatabase.IsUnidentified(list.Get(index)));

        private void RefreshSlotText(int index)
        {
            updating = true;
            currentList.Items[index] = current.Describe(index, flagWords: false);
            currentList.Invalidate(currentList.GetItemRectangle(index));   //same text when only a flag changed: repaint the icons
            if (currentList.SelectedIndex != currentSlot) currentList.SelectedIndex = currentSlot;
            updating = false;
        }

        /// <summary>After Koh's house changed stage on the Buildings tab: the safe's locked rows and title follow it.</summary>
        private void SafeCapacityChanged()
        {
            if (selectedRow[1] >= session.SafeSlots.SelectableRows) selectedRow[1] = 0;   //the safe's remembered row
            if (currentSlot >= current.SelectableRows)
            {
                currentSlot = 0;
                updating = true;
                currentList.SelectedIndex = 0;
                updating = false;
            }
            RefreshAllRows();
            safeList.Invalidate();
            RefreshTitle();
            RefreshEditorControls();
        }

        /// <summary>Redraws every row of the active list (an inventory change can move every row below it) and its section title.</summary>
        private void RefreshAllRows()
        {
            updating = true;
            for (int i = 0; i < current.RowCount; i++) currentList.Items[i] = current.Describe(i, flagWords: false);
            currentList.Invalidate();   //rows whose text didn't change can still have new icons or a changed dot
            updating = false;
            itemSection.Text = current.Title;
        }

        /// <summary>After an item was put in, emptied or inserted: <paramref name="row"/> now holds it (the inventory appends at its end).</summary>
        private void ItemChanged(int row)
        {
            RefreshAllRows();
            if (row != currentSlot || currentList.SelectedIndex != row)
            {
                updating = true;
                currentList.SelectedIndex = row;
                updating = false;
            }
            LoadSlot(row);
        }

        private void FlagChanged(CheckBox check, byte flag)
        {
            if (updating) return;
            current.SetFlag(currentSlot, flag, check.Checked);
            RefreshSlotText(currentSlot);
            RefreshTitle();
        }

        /// <summary>How many item buttons (with their margins) fit side by side in the scroller, leaving room for its scroll bar.</summary>
        private int ColumnsThatFit()
        {
            int available = gridScroller.ClientSize.Width - gridScroller.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth;
            return Math.Max(1, available / (itemButtonWidth + Ui.Gap));
        }

        /// <summary>
        /// The selected item reads as inverted bold text on the highlight colour; the others as normal buttons, with a light
        /// amber border and tint for items not obtainable in normal play.
        /// </summary>
        private void StyleItemButton(RadioButton button)
        {
            bool unobtainable = (button.Tag as ItemInfo)?.Unobtainable == true;
            button.Font = button.Checked ? boldFont : Font;
            button.ForeColor = button.Checked ? SystemColors.HighlightText : SystemColors.ControlText;
            button.BackColor = button.Checked ? SystemColors.Highlight : unobtainable ? Ui.UnobtainableBack : SystemColors.Window;
            button.FlatAppearance.BorderColor = unobtainable ? Ui.UnobtainableBorder : SystemColors.ControlDark;
        }

        private void PopulateItems()
        {
            itemGrid.SuspendLayout();
            itemGrid.Controls.Clear();

            var group = (ItemPickerGroup)categoryCombo.SelectedItem!;
            var slot = current.Get(currentSlot);
            //Every button in the group gets the width of its longest name (measured in bold, the selected style) plus
            //padding, so the columns line up across its sections.
            var items = group.Items.ToList();
            //Groups with icons: icon on the left, text left-aligned after it (an empty icon column for items without one).
            itemGroupHasIcons = items.Any(it => ItemDatabase.IconFor(it) != null);
            itemTips.RemoveAll();
            int buttonWidth = items.Count == 0 ? 0 : items.Max(it => Math.Max(TextRenderer.MeasureText(it.Name, boldFont).Width,
                it.Subtext == null ? 0 : TextRenderer.MeasureText(it.Subtext, subtextFont).Width)) + Ui.Gap * 3
                + (itemGroupHasIcons ? ButtonIconSize + Ui.Gap / 2 : 0);
            if (iconOnlyMode) buttonWidth = IconOnlyButtonSize;
            itemButtonWidth = Math.Max(1, buttonWidth);
            int columns = ColumnsThatFit();
            itemGrid.ColumnStyles.Clear();
            itemGrid.ColumnCount = columns;
            for (int c = 0; c < columns; c++) itemGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            itemGrid.RowStyles.Clear();
            itemGrid.RowCount = group.Sections.Sum(sec => (group.HasSeparators ? 1 : 0) + (sec.Items.Count + columns - 1) / columns);

            RadioButton? selected = null;
            int row = 0;
            foreach (var section in group.Sections)
            {
                if (group.HasSeparators)
                {
                    var separator = new Ui.SectionSeparator(section.Title) { Font = Font };
                    itemGrid.Controls.Add(separator, 0, row);
                    itemGrid.SetColumnSpan(separator, columns);
                    row++;
                }
                for (int i = 0; i < section.Items.Count; i++)
                {
                    var button = ItemButton(section.Items[i], buttonWidth, slot);
                    if (button.Checked) selected = button;
                    itemGrid.Controls.Add(button, i % columns, row + i / columns);
                }
                row += (section.Items.Count + columns - 1) / columns;
            }

            itemGrid.ResumeLayout();
            if (selected != null) gridScroller.ScrollControlIntoView(selected);
        }

        /// <summary>
        /// A picker button's content: the icon on the left with the text left-aligned after it (groups with icons) or the text
        /// centred (groups without), and the small dim subtext line under the name for items that have one.
        /// </summary>
        private void DrawItemButton(Graphics g, RadioButton button, ItemInfo item, bool iconColumn)
        {
            if (iconOnlyMode)
            {
                var only = Ui.ItemIcon(item, IconOnlyIconSize, true);
                if (only != null) g.DrawImage(only, (button.Width - IconOnlyIconSize) / 2, (button.Height - IconOnlyIconSize) / 2, IconOnlyIconSize, IconOnlyIconSize);
                return;
            }
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            int x = 0;
            if (iconColumn)
            {
                int left = Ui.Gap - 2;
                var icon = Ui.ItemIcon(item, ButtonIconSize, iconOnlyMode);
                if (icon != null) g.DrawImage(icon, left, (button.Height - ButtonIconSize) / 2, ButtonIconSize, ButtonIconSize);
                x = left + ButtonIconSize + Ui.Gap - 2;
                flags |= TextFormatFlags.Left;
            }
            else flags |= TextFormatFlags.HorizontalCenter;
            var nameFont = button.Checked ? boldFont : Font;
            int nameHeight = TextRenderer.MeasureText(g, item.Name, nameFont, Size.Empty, flags).Height;
            int subtextHeight = item.Subtext == null ? 0 : subtextFont.Height;
            int top = (button.Height - nameHeight - subtextHeight) / 2;
            int width = button.Width - x;
            TextRenderer.DrawText(g, item.Name, nameFont, new Rectangle(x, top, width, nameHeight), button.ForeColor, flags);
            if (item.Subtext != null)
                TextRenderer.DrawText(g, item.Subtext, subtextFont, new Rectangle(x, top + nameHeight, width, subtextHeight),
                    button.Checked ? SystemColors.HighlightText : SystemColors.GrayText, flags);
        }

        private RadioButton ItemButton(ItemInfo item, int width, ItemSlot slot)
        {
            //Button-style radio buttons: one group per grid, so only one can be selected.
            var button = new RadioButton
            {
                Text = item.Name,
                Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter,
                Width = width,
                Height = iconOnlyMode ? IconOnlyButtonSize : 28,
                Margin = new Padding(Ui.Gap / 2),
                Checked = !slot.IsEmpty && slot.Category == item.Category && slot.Id == item.Id,
                Tag = item,
            };
            button.FlatAppearance.CheckedBackColor = SystemColors.Highlight;
            StyleItemButton(button);
            //The button draws only its background; icon, name and subtext (a small second line, in the same height as every
            //other button) are painted here.
            button.Text = "";
            button.AccessibleName = item.Subtext == null ? item.Name : item.Name + ", " + item.Subtext;
            if (iconOnlyMode) itemTips.SetToolTip(button, item.Subtext == null ? item.Name : item.Name + "\n" + item.Subtext);
            bool iconColumn = itemGroupHasIcons;
            button.Paint += (_, e) => DrawItemButton(e.Graphics, button, item, iconColumn);
            button.CheckedChanged += (_, _) =>
            {
                StyleItemButton(button);
                if (updating || !button.Checked) return;
                int row = current.Set(currentSlot, item);
                if (row != currentSlot) ItemChanged(row);
                else
                {
                    RefreshAllRows();
                    RefreshEditorControls();
                }
            };
            inventoryDrop.AddSource(button, item);
            safeDrop.AddSource(button, item);
            return button;
        }

        /// <summary>
        /// Name, gold, tower trips, floors, and where the game was saved, in three rows:
        /// Name / Tower trips, Gold / Highest floor, the name error / Current floor; the Tower/Town icon
        /// on the right.
        /// </summary>
        private Control BuildPlayerSection()
        {
            var grid = Ui.Grid(7);
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.Gap * 5));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));   //small icons after the right-hand fields
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var nameBox = new TextBox { MaxLength = session.MonsterNameMaxLength, Width = 96, Text = session.PlayerName, Anchor = AnchorStyles.Left };
            var nameError = new Label { AutoSize = true, ForeColor = Color.DarkRed, Anchor = AnchorStyles.Left, MaximumSize = new Size(300, 0) };
            nameBox.TextChanged += (_, _) =>
            {
                string? error = session.ValidateMonsterName(nameBox.Text);
                nameError.Text = error ?? "";
                if (error == null) session.PlayerName = nameBox.Text;
            };

            var trips = Ui.Number(0, EditSession.MaxTowerTrips);
            trips.Value = Math.Min(EditSession.MaxTowerTrips, session.TowerTrips);
            trips.ValueChanged += (_, _) => session.TowerTrips = (int)trips.Value;

            var deepest = Ui.Number(0, EditSession.MaxDeepestFloor);
            deepest.Value = Math.Min(EditSession.MaxDeepestFloor, session.DeepestFloor);
            deepest.ValueChanged += (_, _) => session.DeepestFloor = (int)deepest.Value;

            grid.Controls.Add(Ui.Caption("Name"), 0, 0);
            grid.Controls.Add(nameBox, 1, 0);
            grid.Controls.Add(Ui.Caption("Tower trips"), 3, 0);
            grid.Controls.Add(trips, 4, 0);
            //Small icons beside the fields (display only): Koh's Head by the name, the tower by the trips,
            //stairs with an up arrow by the highest floor.
            PictureBox FieldIcon(Image? image) => new PictureBox { Size = new Size(20, 20), SizeMode = PictureBoxSizeMode.Zoom,
                Image = image, Anchor = AnchorStyles.Left, Margin = new Padding(Ui.Gap / 2, 0, 0, 0) };
            grid.Controls.Add(FieldIcon(Ui.Icon("kohs_head", 20)), 2, 0);
            grid.Controls.Add(FieldIcon(LocationIcon.SmallTower(20)), 5, 0);
            grid.Controls.Add(FieldIcon(Ui.Icon("highest_floor", 20)), 5, 1);

            grid.Controls.Add(Ui.Caption("Gold"), 0, 1);
            grid.Controls.Add(goldInput, 1, 1);
            //The coin the tower would drop for this much gold (display only, ItemDatabase.CoinIconForGold).
            var coin = new PictureBox { Size = new Size(20, 20), SizeMode = PictureBoxSizeMode.Zoom, Anchor = AnchorStyles.Left,
                Margin = new Padding(Ui.Gap / 2, 0, 0, 0) };
            void UpdateCoin()
            {
                //While typing, Value lags behind the text: read the digits, like OK does after validation.
                string digits = new string(goldInput.Text.Where(char.IsAsciiDigit).ToArray());
                long gold = digits.Length == 0 ? 0 : digits.Length > 9 ? AzureDreamsSave.MaxGold : long.Parse(digits);
                coin.Image = Ui.Icon(ItemDatabase.CoinIconForGold(gold), 20);
            }
            goldInput.ValueChanged += (_, _) => UpdateCoin();
            goldInput.TextChanged += (_, _) => UpdateCoin();
            UpdateCoin();
            grid.Controls.Add(coin, 2, 1);
            grid.Controls.Add(Ui.Caption("Highest floor"), 3, 1);
            grid.Controls.Add(deepest, 4, 1);

            grid.Controls.Add(nameError, 0, 2);
            grid.SetColumnSpan(nameError, 2);
            grid.Controls.Add(Ui.Caption("Current floor"), 3, 2);
            grid.Controls.Add(Ui.Value(session.CurrentFloor.ToString()), 4, 2);

            var icon = new LocationIcon(session.SavedInTower) { Anchor = AnchorStyles.Right | AnchorStyles.Top, Margin = new Padding(0) };
            grid.Controls.Add(icon, 6, 0);
            grid.SetRowSpan(icon, 3);
            return grid;
        }

        /// <summary>Warnings about the loaded save, in the system tooltip colours above the tabs.</summary>
        private static Control InfoBar(System.Collections.Generic.IEnumerable<string> warnings) => new Label
        {
            Text = string.Join("\n", warnings),
            AutoSize = true,
            MaximumSize = new Size(900, 0),
            MinimumSize = new Size(900, 0),
            Padding = new Padding(Ui.Gap),
            Margin = new Padding(0, 0, 0, Ui.Gap),
            BackColor = SystemColors.Info,
            ForeColor = SystemColors.InfoText,
            BorderStyle = BorderStyle.FixedSingle,
        };

        private static void CreateHandles(Control control)
        {
            _ = control.Handle;
            foreach (Control child in control.Controls) CreateHandles(child);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        private static void SetRedraw(Control control, bool on)
        {
            const int WM_SETREDRAW = 0x000B;
            if (control.IsHandleCreated) SendMessage(control.Handle, WM_SETREDRAW, on ? 1 : 0, IntPtr.Zero);
        }
    }
}
