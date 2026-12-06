using System;
using System.Collections.Generic;
using System.Linq;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>Modal GTK4 editor window. <see cref="Run"/> blocks until it closes.</summary>
    internal sealed class EditorWindow
    {

        private readonly EditSession session;
        private readonly Gtk.Window window;
        private readonly Gtk.Entry goldEntry;

        //Inventory / Safe: one list each in a stack with a switcher; the slot editor works on the visible one.
        private sealed class SlotListView
        {
            public IItemSlotList Slots = null!;
            public Gtk.ListBox List = null!;
            public readonly List<Ui.SlotRow> Rows = new List<Ui.SlotRow>();
            public SafeItemDrop Drop = null!;
            public int Selected;
        }
        private readonly SlotListView inventoryView, safeView;
        //Icon-only mode ("Icon Only" / "Item Labels" button): the picker shows each item as its icon alone, on square buttons, with
        //the name in the native tooltip (0.5 s); items with a variant icon show it there and in both slot lists.
        private bool iconOnlyMode;
        private const int IconOnlyIconSize = 32;
        private const string IconOnlyText = "Icon Only", ItemLabelsText = "Item Labels";
        private SlotListView view;
        private IItemSlotList current => view.Slots;
        private readonly Gtk.Frame itemSection;
        private readonly Gtk.Button emptyButton;
        private readonly Gtk.Label editorHint;

        //Slot editor
        private readonly Gtk.Label slotTitle;
        private readonly Gtk.Image titleCursed, titleUnidentified;   //flag icons after the slot title
        private readonly Gtk.DropDown categoryDropDown;
        private readonly Gtk.Grid itemGrid;
        private readonly Gtk.ScrolledWindow gridScroller;
        private int itemButtonWidth = 1, itemColumns = 3;
        private readonly List<Gtk.Widget> itemButtons = new List<Gtk.Widget>();
        private readonly Gtk.Label valueLabel;
        private readonly Gtk.SpinButton valueSpin;
        private readonly Gtk.CheckButton cursedCheck;
        private readonly Gtk.CheckButton unidentifiedCheck;

        private int currentSlot;
        private bool updating;
        private bool isDone;
        private byte[]? result;

        public EditorWindow(EditSession session, Gtk.Window? parent)
        {
            this.session = session;

            window = Gtk.Window.New();
            window.SetTitle(PluginInfo.FullName + " - Azure Dreams");
            window.SetModal(true);
            window.SetResizable(false);
            if (parent != null) window.SetTransientFor(parent);

            var root = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            Ui.Margins(root, 12);

            var warnings = new List<string>();
            if (!session.Save.IsChecksumValid)
                warnings.Add("This save's checksum doesn't match its contents. It will be recalculated when you click OK.");
            if (!session.Save.GoldCopiesMatch)
                warnings.Add($"The two stored gold values differ ({session.Save.Gold:N0} / {session.Save.GoldSummary:N0}). Changing gold writes both.");
            if (session.Save.SafeCapacity == null)
                warnings.Add($"Unrecognised Koh's house stage ({session.Save.KohHouseStage}); all 60 safe slots are editable.");
            if (session.ReleaseNote != null) warnings.Add(session.ReleaseNote);
            if (warnings.Count > 0) root.Append(Ui.InfoBar(warnings));

            //Player
            goldEntry = Ui.GroupedNumber((int)session.InitialGoldForEditor, (int)AzureDreamsSave.MaxGold);
            var mainPage = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            Ui.Margins(mainPage, Ui.Gap);
            mainPage.Append(Ui.Section("Player", BuildPlayerSection()));

            //Safe: slot list | slot editor
            var safeBox = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap * 2);

            var stack = Gtk.Stack.New();
            stack.SetVexpand(true);
            inventoryView = NewSlotListView(session.InventorySlots, stack, "inventory", "Inventory", out var inventoryScroller);
            new ReorderableList(inventoryView.List, inventoryScroller, () => inventoryView.Slots.MovableRows, _ => true, (from, to) =>
            {
                inventoryView.Slots.Move(from, to);
                RefreshAllRows();
                LoadSlot(to);
            }, () => currentSlot);
            safeView = NewSlotListView(session.SafeSlots, stack, "safe", "Safe", out _);
            view = inventoryView;
            var switcher = Gtk.StackSwitcher.New();
            switcher.SetStack(stack);
            switcher.SetHalign(Gtk.Align.Start);
            var listBox = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap / 2);
            listBox.Append(switcher);
            listBox.Append(stack);
            listBox.Append(Ui.Hint("A dot marks slots changed in this session.", 36));
            safeBox.Append(listBox);

            var editorBox = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            editorBox.SetHexpand(true);

            slotTitle = Gtk.Label.New(null);
            slotTitle.SetHalign(Gtk.Align.Start);
            slotTitle.AddCssClass("heading");
            Gtk.Image FlagIcon(string name)
            {
                var image = Gtk.Image.New();
                image.SetPixelSize(18);
                if (Ui.Icon(name) is Gdk.Texture texture) image.SetFromPaintable(texture);
                image.SetVisible(false);
                return image;
            }
            titleCursed = FlagIcon("cursed");
            titleUnidentified = FlagIcon("unidentified");
            var titleRow = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap / 2);
            titleRow.Append(slotTitle);
            titleRow.Append(titleCursed);
            titleRow.Append(titleUnidentified);
            editorBox.Append(titleRow);

            var categoryRow = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap);
            //Picker groups, not save categories: a group can hold several categories (display only).
            categoryDropDown = Gtk.DropDown.NewFromStrings(ItemDatabase.PickerGroups.Select(g => g.Name).ToArray());
            categoryDropDown.SetSelected((uint)IndexOfGroup(ItemDatabase.DefaultPickerGroup));
            categoryDropDown.SetSizeRequest(160, -1);
            emptyButton = Gtk.Button.New();
            var emptyContent = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap / 2);
            var emptyIcon = Gtk.Image.NewFromPaintable(Ui.Icon("empty_slot"));
            emptyIcon.SetPixelSize(16);
            emptyContent.Append(emptyIcon);
            emptyContent.Append(Gtk.Label.New("Empty slot"));
            emptyButton.SetChild(emptyContent);
            emptyButton.SetMarginStart(Ui.Gap * 2);
            categoryRow.Append(Ui.Caption("Category"));
            categoryRow.Append(categoryDropDown);
            categoryRow.Append(emptyButton);
            //Icon-only mode: the picker shows icons alone (names in tooltips); variant icons there and in both slot lists.
            //A plain button (no pressed state) whose label names the mode it switches to.
            var iconOnly = Gtk.Button.NewWithLabel(IconOnlyText);
            iconOnly.OnClicked += (_, _) =>
            {
                iconOnlyMode = !iconOnlyMode;
                iconOnly.SetLabel(iconOnlyMode ? ItemLabelsText : IconOnlyText);
                PopulateItems();
                foreach (var v in new[] { inventoryView, safeView })
                    for (int i = 0; i < v.Slots.RowCount; i++) SetRow(v.Rows[i], v.Slots, i);
            };
            categoryRow.Append(iconOnly);
            editorBox.Append(categoryRow);

            itemGrid = Gtk.Grid.New();
            itemGrid.SetRowSpacing(Ui.Gap / 2);
            itemGrid.SetColumnSpacing(Ui.Gap / 2);
            //Homogeneous columns at their natural size: every button is as wide as the group's longest name
            //(not stretched), left-aligned in the scroller.
            itemGrid.SetColumnHomogeneous(true);
            itemGrid.SetHalign(Gtk.Align.Start);
            itemGrid.SetValign(Gtk.Align.Start);
            gridScroller = Gtk.ScrolledWindow.New();
            gridScroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
            gridScroller.SetSizeRequest(480, 250);
            gridScroller.SetVexpand(true);
            gridScroller.SetChild(itemGrid);
            editorBox.Append(gridScroller);
            //As many columns as fit the visible width; re-laid out when that width is known or changes.
            gridScroller.GetHadjustment().OnNotify += (_, args) =>
            {
                if (args.Pspec.GetName() == "page-size" && ColumnsThatFit() != itemColumns && !updating) PopulateItems();
            };

            var valueRow = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap);
            valueLabel = Ui.Caption("Value");
            valueSpin = Ui.Spin(0, ItemDatabase.MaxItemValue);
            cursedCheck = Gtk.CheckButton.NewWithLabel("Cursed");
            cursedCheck.SetMarginStart(Ui.Gap * 3);
            unidentifiedCheck = Gtk.CheckButton.NewWithLabel("Unidentified");
            valueRow.Append(valueLabel);
            valueRow.Append(valueSpin);
            valueRow.Append(cursedCheck);
            valueRow.Append(unidentifiedCheck);
            editorBox.Append(valueRow);

            editorHint = Ui.Hint(PickHint, 70);
            editorBox.Append(editorHint);

            safeBox.Append(editorBox);
            itemSection = Ui.Section(current.Title, safeBox);
            itemSection.SetVexpand(true);
            mainPage.Append(itemSection);

            var notebook = Gtk.Notebook.New();
            notebook.AppendPage(mainPage, Gtk.Label.New("Player & Safe"));
            var hutPage = new HutPage(session, window);
            notebook.AppendPage(hutPage.Widget, Gtk.Label.New("Monster Hut"));
            var buildingsPage = new BuildingsPage(session, () => { hutPage.RefreshCapacity(); SafeCapacityChanged(); });
            notebook.AppendPage(buildingsPage.Widget,
                Gtk.Label.New("Buildings"));
            notebook.AppendPage(RecordsPage.Create(session), Gtk.Label.New("Records"));
            notebook.AppendPage(MonsterBookPage.Create(session), Gtk.Label.New("Monster Book"));
            if (PluginSettings.Current.ExperimentalFeatures)
                notebook.AppendPage(EventsPage.Create(session, buildingsPage.RefreshAll), Gtk.Label.New("Events"));
            root.Append(notebook);

            //Buttons, in the GNOME order: Cancel, then OK on the right.
            var buttonBox = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap);
            buttonBox.SetHalign(Gtk.Align.End);
            var cancelButton = Gtk.Button.NewWithLabel("Cancel");
            var okButton = Gtk.Button.NewWithLabel("OK");
            okButton.AddCssClass("suggested-action");
            cancelButton.SetSizeRequest(88, -1);
            okButton.SetSizeRequest(88, -1);
            buttonBox.Append(cancelButton);
            buttonBox.Append(okButton);
            root.Append(buttonBox);

            //Events
            cancelButton.OnClicked += (_, _) => window.Destroy();
            okButton.OnClicked += (_, _) =>
            {
                session.NewGold = (uint)Ui.ReadGrouped(goldEntry, (int)AzureDreamsSave.MaxGold);
                result = session.Apply();
                window.Destroy();
            };
            window.OnUnrealize += (_, _) => isDone = true;

            foreach (var v in new[] { inventoryView, safeView })
            {
                var owner = v;
                owner.List.OnRowSelected += (_, args) =>
                {
                    if (!updating && owner == view && args.Row != null) LoadSlot(args.Row.GetIndex());
                };
            }
            stack.OnNotify += (_, args) =>
            {
                if (args.Pspec.GetName() != "visible-child-name") return;
                view.Selected = currentSlot;
                view = stack.GetVisibleChildName() == "safe" ? safeView : inventoryView;
                itemSection.SetLabel(current.Title);
                LoadSlot(view.Selected);
            };
            categoryDropDown.OnNotify += (_, args) =>
            {
                if (!updating && args.Pspec.GetName() == "selected") PopulateItems();
            };
            emptyButton.OnClicked += (_, _) => ItemChanged(current.Set(currentSlot, null));
            valueSpin.OnValueChanged += (_, _) =>
            {
                if (updating) return;
                current.SetValue(currentSlot, valueSpin.GetValueAsInt());
                int stored = ItemDatabase.ValueOf(current.Get(currentSlot));   //coin gold can round to what the game can hold
                if (stored != valueSpin.GetValueAsInt()) { updating = true; valueSpin.SetValue(stored); updating = false; }
                RefreshSlotLabel(currentSlot);
                RefreshTitle();
            };
            cursedCheck.OnToggled += (_, _) => FlagToggled(cursedCheck, ItemFlags.Cursed);
            unidentifiedCheck.OnToggled += (_, _) => FlagToggled(unidentifiedCheck, ItemFlags.Unidentified);

            window.SetChild(root);
            view.List.SelectRow(view.List.GetRowAtIndex(0));
            LoadSlot(0);
        }

        public byte[]? Run()
        {
            window.Present();
            while (!isDone)
                GLib.Functions.MainContextDefault().Iteration(true);
            return result;
        }

        private void LoadSlot(int index)
        {
            currentSlot = index;
            var slot = current.Get(index);
            updating = true;
            if (view.List.GetSelectedRow()?.GetIndex() != index) view.List.SelectRow(view.List.GetRowAtIndex(index));
            updating = false;

            updating = true;
            var group = ItemDatabase.PickerGroupFor(slot);
            if (group != null)
                categoryDropDown.SetSelected((uint)IndexOfGroup(group));
            updating = false;

            PopulateItems();
            RefreshEditorControls();
        }

        private const string PickHint = "Picking an item resets its value and flags to 0 (coins: their default gold).";

        private SlotListView NewSlotListView(IItemSlotList slots, Gtk.Stack stack, string name, string title, out Gtk.ScrolledWindow scroller)
        {
            var v = new SlotListView { Slots = slots, List = Gtk.ListBox.New() };
            v.List.SetSelectionMode(Gtk.SelectionMode.Browse);
            for (int i = 0; i < slots.RowCount; i++)
            {
                var row = new Ui.SlotRow((i + 1).ToString(), iconColumn: true);
                v.Rows.Add(row);
                v.List.Append(row.Widget);
                if (i >= slots.SelectableRows) v.List.GetRowAtIndex(i)!.SetSensitive(false);
                SetRow(row, slots, i);
            }
            scroller = Gtk.ScrolledWindow.New();
            scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
            scroller.SetSizeRequest(260, 380);
            scroller.SetVexpand(true);
            scroller.SetChild(v.List);
            v.Drop = new SafeItemDrop(v.List, scroller, slots.CanInsert, (gap, item) =>
            {
                slots.Insert(gap, item);
                RefreshAllRows();
                LoadSlot(gap);   //the dropped item
            });
            stack.AddTitled(scroller, name, title);
            return v;
        }

        /// <summary>After Koh's house changed stage on the Buildings tab: the safe's locked rows and title follow it.</summary>
        private void SafeCapacityChanged()
        {
            for (int i = 0; i < safeView.Slots.RowCount; i++)
            {
                safeView.List.GetRowAtIndex(i)!.SetSensitive(i < safeView.Slots.SelectableRows);
                SetRow(safeView.Rows[i], safeView.Slots, i);
            }
            if (view != safeView && safeView.Selected >= safeView.Slots.SelectableRows) safeView.Selected = 0;
            if (view == safeView && currentSlot >= safeView.Slots.SelectableRows)
            {
                safeView.List.SelectRow(safeView.List.GetRowAtIndex(0));
                LoadSlot(0);
            }
            itemSection.SetLabel(current.Title);
        }

        /// <summary>Relabels every row of the visible list (an inventory change can move every row below it) and the section title.</summary>
        private void RefreshAllRows()
        {
            for (int i = 0; i < current.RowCount; i++) RefreshSlotLabel(i);
            itemSection.SetLabel(current.Title);
        }

        /// <summary>After an item was put in or emptied: <paramref name="row"/> now holds it (the inventory appends at its end).</summary>
        private void ItemChanged(int row)
        {
            RefreshAllRows();
            LoadSlot(row);
        }

        private void RefreshEditorControls()
        {
            var slot = current.Get(currentSlot);
            string? readOnly = current.WhyReadOnly(currentSlot);
            bool writable = readOnly == null;
            var kind = slot.IsEmpty || slot.Category == EditSession.FamiliarCategory ? ItemValueKind.None : ItemDatabase.ValueKindFor(slot.Category);

            updating = true;
            valueLabel.SetText(kind == ItemValueKind.Bonus ? "Bonus (+/-)" : kind == ItemValueKind.Uses ? "Uses" : kind == ItemValueKind.Gold ? "Gold" : "Value");
            valueSpin.SetSensitive(writable && kind != ItemValueKind.None);
            valueSpin.SetRange(ItemDatabase.MinValueFor(kind), ItemDatabase.MaxValueFor(kind));
            valueSpin.SetValue(kind != ItemValueKind.None
                ? System.Math.Clamp(ItemDatabase.ValueOf(slot), ItemDatabase.MinValueFor(kind), ItemDatabase.MaxValueFor(kind)) : 0);

            cursedCheck.SetSensitive(writable && !slot.IsEmpty && (ItemDatabase.CanBeCursed(slot.Category) || slot.HasFlag(ItemFlags.Cursed)));
            unidentifiedCheck.SetSensitive(writable && !slot.IsEmpty);
            emptyButton.SetSensitive(writable && !slot.IsEmpty);
            itemGrid.SetSensitive(writable);
            editorHint.SetText(readOnly ?? PickHint);
            if (writable) { editorHint.RemoveCssClass("warning"); editorHint.AddCssClass("dim-label"); }
            else { editorHint.RemoveCssClass("dim-label"); editorHint.AddCssClass("warning"); }
            cursedCheck.SetActive(slot.HasFlag(ItemFlags.Cursed));
            unidentifiedCheck.SetActive(slot.HasFlag(ItemFlags.Unidentified));
            updating = false;

            RefreshTitle();
        }

        private void RefreshTitle()
        {
            slotTitle.SetText($"Slot {currentSlot + 1}: {current.Describe(currentSlot, flagWords: false)}");
            var titleSlot = current.Get(currentSlot);
            titleCursed.SetVisible(ItemDatabase.IsCursed(titleSlot));
            titleUnidentified.SetVisible(ItemDatabase.IsUnidentified(titleSlot));
        }

        private void RefreshSlotLabel(int index) => SetRow(view.Rows[index], current, index);

        private void SetRow(Ui.SlotRow row, IItemSlotList slots, int index) =>
            row.Set(slots.Describe(index, flagWords: false), slots.IsChanged(index), ItemDatabase.IsUnobtainable(slots.Get(index)),
                ItemDatabase.IconFor(slots.Get(index), iconOnlyMode), ItemDatabase.IsCursed(slots.Get(index)), ItemDatabase.IsUnidentified(slots.Get(index)));

        private void FlagToggled(Gtk.CheckButton check, byte flag)
        {
            if (updating) return;
            current.SetFlag(currentSlot, flag, check.GetActive());
            RefreshSlotLabel(currentSlot);
            RefreshTitle();
        }

        private void PopulateItems()
        {
            foreach (var widget in itemButtons) itemGrid.Remove(widget);
            itemButtons.Clear();

            var group = ItemDatabase.PickerGroups[(int)categoryDropDown.GetSelected()];
            var slot = current.Get(currentSlot);
            Gtk.ToggleButton? radioGroup = null;
            //Size every button for the group's longest name in bold (the selected style), so selecting doesn't resize
            //and the columns line up across its sections.
            //Groups with icons: icon on the left, text left-aligned after it (an empty icon column for items without one).
            bool iconColumn = group.Items.Any(it => ItemDatabase.IconFor(it) != null);
            int boldWidth = 0;
            foreach (var it in group.Items)
            {
                var layout = itemGrid.CreatePangoLayout(null);
                layout.SetMarkup($"<b>{GLib.Functions.MarkupEscapeText(it.Name, -1)}</b>", -1);
                layout.GetPixelSize(out int w, out _);
                boldWidth = Math.Max(boldWidth, w + 2 * 14);
                if (it.Subtext == null) continue;
                layout.SetMarkup($"<small>{GLib.Functions.MarkupEscapeText(it.Subtext, -1)}</small>", -1);
                layout.GetPixelSize(out w, out _);
                boldWidth = Math.Max(boldWidth, w + 2 * 14);
            }
            if (iconColumn) boldWidth += ButtonIconSize + Ui.Gap / 2;
            if (iconOnlyMode) boldWidth = IconOnlyIconSize + 2 * 8;   //square: the icon plus the button's padding
            itemButtonWidth = Math.Max(1, boldWidth);
            itemColumns = ColumnsThatFit();
            int columns = itemColumns;

            int row = 0;
            foreach (var section in group.Sections)
            {
                if (group.HasSeparators)
                {
                    var separator = Ui.SectionSeparator(section.Title);
                    itemGrid.Attach(separator, 0, row, columns, 1);
                    itemButtons.Add(separator);
                    row++;
                }
                for (int i = 0; i < section.Items.Count; i++)
                {
                    var item = section.Items[i];
                    var button = ItemButton(item, iconColumn);
                    button.AddCssClass("adedit-item");   //selected: inverted, bold
                    if (item.Unobtainable) button.AddCssClass("adedit-unobtainable");   //light amber border and tint
                    button.SetSizeRequest(boldWidth, iconOnlyMode ? boldWidth : -1);
                    if (radioGroup == null) radioGroup = button;
                    else button.SetGroup(radioGroup);

                    if (!slot.IsEmpty && slot.Category == item.Category && slot.Id == item.Id) button.SetActive(true);

                    button.OnToggled += (_, _) =>
                    {
                        if (updating || !button.GetActive()) return;
                        int target = current.Set(currentSlot, item);
                        RefreshAllRows();
                        if (target != currentSlot) LoadSlot(target);
                        else RefreshEditorControls();
                    };

                    view.Drop.AddSource(button, item);   //buttons are rebuilt when the list switches
                    itemGrid.Attach(button, i % columns, row + i / columns, 1, 1);
                    itemButtons.Add(button);
                }
                row += (section.Items.Count + columns - 1) / columns;
            }
        }

        private const int ButtonIconSize = 20;

        /// <summary>
        /// A picker button: the item's name, plus a small dim second line for items with a subtext; in groups with icons, the
        /// icon on the left and the text left-aligned after it (an empty icon column for items without one).
        /// </summary>
        private Gtk.ToggleButton ItemButton(ItemInfo item, bool iconColumn)
        {
            if (iconOnlyMode)
            {
                var only = Gtk.Image.New();
                only.SetPixelSize(IconOnlyIconSize);
                if (Ui.ItemIcon(item, true, IconOnlyIconSize) is Gdk.Texture t) only.SetFromPaintable(t);
                var square = Gtk.ToggleButton.New();
                square.SetChild(only);
                square.AddCssClass("adedit-icon-only");
                square.SetTooltipText(item.Subtext == null ? item.Name : item.Name + "\n" + item.Subtext);
                return square;
            }
            if (item.Subtext == null && !iconColumn) return Gtk.ToggleButton.NewWithLabel(item.Name);
            var lines = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
            lines.SetValign(Gtk.Align.Center);
            lines.Append(Gtk.Label.New(item.Name));
            var button = Gtk.ToggleButton.New();
            if (item.Subtext != null)
            {
                var subtext = Gtk.Label.New(item.Subtext);
                subtext.AddCssClass("caption");
                subtext.AddCssClass("dim-label");
                lines.Append(subtext);
                button.AddCssClass("adedit-subtext");   //no vertical padding: as tall as the other buttons
            }
            if (!iconColumn)
            {
                button.SetChild(lines);
                return button;
            }
            for (var child = lines.GetFirstChild(); child != null; child = child.GetNextSibling())
                if (child is Gtk.Label label) label.SetXalign(0);
            var content = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap - 2);
            content.SetHalign(Gtk.Align.Start);
            var icon = Gtk.Image.New();
            icon.SetPixelSize(ButtonIconSize);
            icon.SetSizeRequest(ButtonIconSize, ButtonIconSize);
            var texture = Ui.ItemIcon(item, iconOnlyMode, ButtonIconSize);
            if (texture != null) icon.SetFromPaintable(texture);
            content.Append(icon);
            content.Append(lines);
            button.SetChild(content);
            return button;
        }

        /// <summary>How many item buttons fit side by side in the scroller's visible width (3 until it is known).</summary>
        private int ColumnsThatFit()
        {
            double width = gridScroller.GetHadjustment().GetPageSize();
            if (width <= 1) return 3;
            return Math.Max(1, (int)((width - 12) / (itemButtonWidth + Ui.Gap / 2)));
        }

        private static int IndexOfGroup(ItemPickerGroup group)
        {
            for (int i = 0; i < ItemDatabase.PickerGroups.Count; i++)
                if (ItemDatabase.PickerGroups[i] == group) return i;
            return 0;
        }

        /// <summary>
        /// Name, gold, tower trips, floors, and where the game was saved, in three rows like the WinForms build:
        /// Name / Tower trips, Gold / Highest floor, the name error / Current floor; the Tower/Town icon on the right.
        /// </summary>
        private Gtk.Widget BuildPlayerSection()
        {
            var grid = Ui.Grid();
            grid.SetHexpand(true);

            var nameEntry = Gtk.Entry.New();
            nameEntry.SetMaxLength(session.MonsterNameMaxLength);
            nameEntry.SetWidthChars(10);
            nameEntry.SetMaxWidthChars(10);   //same width as the Gold field (without it GTK uses a wider default natural width)
            nameEntry.SetHalign(Gtk.Align.Start);
            nameEntry.SetText(session.PlayerName);
            var nameError = Ui.Hint("", 40);
            nameError.AddCssClass("error");
            nameEntry.OnNotify += (_, args) =>
            {
                if (args.Pspec.GetName() != "text") return;
                string name = nameEntry.GetText();
                string? error = session.ValidateMonsterName(name);
                nameError.SetText(error ?? "");
                if (error == null) session.PlayerName = name;
            };

            var trips = Ui.Spin(0, EditSession.MaxTowerTrips);
            trips.SetValue(System.Math.Min(EditSession.MaxTowerTrips, session.TowerTrips));
            trips.OnValueChanged += (_, _) => session.TowerTrips = trips.GetValueAsInt();

            var deepest = Ui.Spin(0, EditSession.MaxDeepestFloor);
            deepest.SetValue(System.Math.Min(EditSession.MaxDeepestFloor, session.DeepestFloor));
            deepest.OnValueChanged += (_, _) => session.DeepestFloor = deepest.GetValueAsInt();

            var gap = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
            gap.SetSizeRequest(Ui.Gap * 4, -1);
            grid.Attach(Ui.Caption("Name"), 0, 0, 1, 1);
            grid.Attach(nameEntry, 1, 0, 1, 1);
            grid.Attach(gap, 2, 3, 1, 1);   //width only; row 0 of this column holds the Koh's Head icon
            grid.Attach(Ui.Caption("Tower trips"), 3, 0, 1, 1);
            grid.Attach(trips, 4, 0, 1, 1);
            //Small icons beside the fields (display only): Koh's Head by the name, the tower by the trips,
            //stairs with an up arrow by the highest floor.
            var kohIcon = Gtk.Image.NewFromPaintable(Ui.Icon("kohs_head", 20));
            kohIcon.SetPixelSize(20);
            kohIcon.SetHalign(Gtk.Align.Start);
            kohIcon.SetMarginStart(Ui.Gap / 2);
            grid.Attach(kohIcon, 2, 0, 1, 1);
            var towerIcon = LocationIcon.SmallTower(20);
            towerIcon.SetHalign(Gtk.Align.Start);
            towerIcon.SetValign(Gtk.Align.Center);
            towerIcon.SetMarginStart(Ui.Gap / 2);
            grid.Attach(towerIcon, 5, 0, 1, 1);
            var floorIcon = Gtk.Image.NewFromPaintable(Ui.Icon("highest_floor"));
            floorIcon.SetPixelSize(20);
            floorIcon.SetHalign(Gtk.Align.Start);
            floorIcon.SetMarginStart(Ui.Gap / 2);
            grid.Attach(floorIcon, 5, 1, 1, 1);
            grid.Attach(Ui.Caption("Gold"), 0, 1, 1, 1);
            grid.Attach(goldEntry, 1, 1, 1, 1);
            //The coin the tower would drop for this much gold (display only, ItemDatabase.CoinIconForGold).
            var coin = Gtk.Image.New();
            coin.SetPixelSize(20);
            coin.SetHalign(Gtk.Align.Start);
            coin.SetMarginStart(Ui.Gap / 2);
            void UpdateCoin() => coin.SetFromPaintable(Ui.Icon(ItemDatabase.CoinIconForGold(Ui.ReadGrouped(goldEntry, (int)AzureDreamsSave.MaxGold)), 20));
            goldEntry.OnNotify += (_, args) => { if (args.Pspec.GetName() == "text") UpdateCoin(); };
            UpdateCoin();
            grid.Attach(coin, 2, 1, 1, 1);
            grid.Attach(Ui.Caption("Highest floor"), 3, 1, 1, 1);
            grid.Attach(deepest, 4, 1, 1, 1);
            grid.Attach(nameError, 0, 2, 2, 1);
            grid.Attach(Ui.Caption("Current floor"), 3, 2, 1, 1);
            grid.Attach(Ui.Value(session.CurrentFloor.ToString()), 4, 2, 1, 1);

            var box = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap * 2);
            box.Append(grid);
            var icon = LocationIcon.Create(session.SavedInTower);
            icon.SetValign(Gtk.Align.Center);
            box.Append(icon);
            return box;
        }
    }
}
