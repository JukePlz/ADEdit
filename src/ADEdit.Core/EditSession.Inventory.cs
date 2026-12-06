using System;
using System.Collections.Generic;
using System.Linq;

namespace ADEdit.Core
{
    /// <summary>
    /// Koh's inventory: 20 entries at 0x248 and the list at 0x29C
    /// that says which entries Koh has and in what order. Edits follow the game's own add / remove: an added item goes
    /// into the lowest entry the list doesn't use and is appended to the list; a removed item's entry is zeroed and the
    /// list closes the gap. Monsters (category 0x13) can only be moved in the order. A save made in the tower, or one
    /// whose list isn't in the expected format, is read only.
    /// </summary>
    public sealed partial class EditSession
    {
        /// <summary>Category byte of a monster carried in the inventory.</summary>
        public const byte FamiliarCategory = 0x13;

        private ItemSlot[]? originalInventoryEntries, inventoryEntries;
        private List<int>? originalInventoryOrder, inventoryOrder;
        private string? inventoryReadOnlyReason;
        private InventorySlotList? inventoryList;
        private SafeSlotList? safeList;

        /// <summary>The safe as a slot list for the Player &amp; safe tab.</summary>
        public IItemSlotList SafeSlots => safeList ??= new SafeSlotList(this);

        /// <summary>Koh's inventory as a slot list for the Player &amp; safe tab.</summary>
        public IItemSlotList InventorySlots
        {
            get
            {
                LoadInventory();
                return inventoryList ??= new InventorySlotList(this);
            }
        }

        /// <summary>Why the whole inventory is read only (tower save, unrecognised list), or null.</summary>
        public string? InventoryReadOnlyReason
        {
            get
            {
                LoadInventory();
                return inventoryReadOnlyReason;
            }
        }

        /// <summary>Number of items Koh carries (pointers before the list's first 0).</summary>
        public int InventoryCount
        {
            get
            {
                LoadInventory();
                return inventoryOrder!.Count;
            }
        }

        private void LoadInventory()
        {
            if (inventoryEntries != null) return;
            originalInventoryEntries = new ItemSlot[AzureDreamsSave.InventorySlotCount];
            for (int i = 0; i < originalInventoryEntries.Length; i++) originalInventoryEntries[i] = Save.GetInventoryItem(i);
            inventoryEntries = (ItemSlot[])originalInventoryEntries.Clone();

            originalInventoryOrder = new List<int>();
            bool terminated = false;
            for (int i = 0; i < AzureDreamsSave.InventoryListWords; i++)
            {
                uint word = Save.GetInventoryListWord(i);
                if (word == 0) { terminated = true; break; }
                long offset = (long)word - AzureDreamsSave.InventoryRamAddress;
                int slot = (int)(offset / AzureDreamsSave.ItemSize);
                if (offset < 0 || offset % AzureDreamsSave.ItemSize != 0 || slot >= AzureDreamsSave.InventorySlotCount
                    || originalInventoryOrder.Contains(slot))
                {
                    terminated = false;
                    break;
                }
                originalInventoryOrder.Add(slot);
            }
            inventoryOrder = new List<int>(originalInventoryOrder);

            if (!terminated)
                inventoryReadOnlyReason = "Read only: the inventory list (0x29C) isn't in the format the game writes.";
            else if (SavedInTower)
                inventoryReadOnlyReason = "Read only: this save was made in the tower, where the game restores the inventory from its own tower copy when the save is loaded.";
        }

        private bool InventoryChanged
        {
            get
            {
                if (inventoryEntries == null) return false;
                return !inventoryOrder!.SequenceEqual(originalInventoryOrder!) || !inventoryEntries.SequenceEqual(originalInventoryEntries!);
            }
        }

        /// <summary>Writes changed entries, then the list: the pointers, and 0 from the end of the list up to where the old list ended (as the game's removals leave it).</summary>
        private void ApplyInventory()
        {
            if (!InventoryChanged) return;
            for (int i = 0; i < inventoryEntries!.Length; i++)
                if (inventoryEntries[i] != originalInventoryEntries![i]) Save.SetInventoryItem(i, inventoryEntries[i]);

            int count = inventoryOrder!.Count;
            for (int i = 0; i < count; i++)
                Save.SetInventoryListWord(i, AzureDreamsSave.InventoryRamAddress + (uint)(inventoryOrder[i] * AzureDreamsSave.ItemSize));
            //The game's add writes list[count] and list[count + 1] = 0; its removals shift the old terminator up, leaving
            //zeros where the old list ended. Words past that are left as they were.
            int clearTo = Math.Min(AzureDreamsSave.InventoryListWords - 1, Math.Max(originalInventoryOrder!.Count, count + 1));
            for (int i = count; i <= clearTo; i++)
                if (Save.GetInventoryListWord(i) != 0) Save.SetInventoryListWord(i, 0);
        }

        private sealed class InventorySlotList : IItemSlotList
        {
            private const string MonsterReason =
                "Monsters are taken out of and returned to the hut in the game; here they can only be moved in the order.";

            private readonly EditSession s;

            public InventorySlotList(EditSession session) => s = session;

            private List<int> Order => s.inventoryOrder!;
            private ItemSlot[] Entries => s.inventoryEntries!;

            public string Title => $"Inventory: {Order.Count} of {AzureDreamsSave.InventorySlotCount} items"
                + (s.inventoryReadOnlyReason != null ? " (read only)" : "");

            public int RowCount => AzureDreamsSave.InventorySlotCount;
            public int SelectableRows => AzureDreamsSave.InventorySlotCount;

            public ItemSlot Get(int row) => row < Order.Count ? Entries[Order[row]] : ItemSlot.Empty;

            private ItemSlot Original(int row) =>
                row < s.originalInventoryOrder!.Count ? s.originalInventoryEntries![s.originalInventoryOrder[row]] : ItemSlot.Empty;

            public string Describe(int row, bool flagWords = true)
            {
                var item = Get(row);
                if (item.Category != FamiliarCategory) return ItemDatabase.Describe(item, flagWords);
                var record = s.Save.GetCarriedRecord(item.Flags & 0x1F);
                string name = record.Name;
                if (string.IsNullOrEmpty(name)) name = MonsterDatabase.FindSpecies(item.Id)?.Name ?? $"species {item.Id}";
                return "Monster: " + name;
            }

            public bool IsChanged(int row) => Get(row) != Original(row);

            public string? WhyReadOnly(int row)
            {
                if (s.inventoryReadOnlyReason != null) return s.inventoryReadOnlyReason;
                return Get(row).Category == FamiliarCategory ? MonsterReason : null;
            }

            private void CheckWritable(int row)
            {
                string? why = WhyReadOnly(row);
                if (why != null) throw new InvalidOperationException(why);
                if (row < 0 || row >= RowCount) throw new ArgumentOutOfRangeException(nameof(row));
            }

            /// <summary>Lowest entry the list doesn't use (as the game picks one).</summary>
            private int UnusedEntry()
            {
                for (int i = 0; i < Entries.Length; i++)
                    if (!Order.Contains(i)) return i;
                throw new InvalidOperationException("The inventory is full.");
            }

            public int Set(int row, ItemInfo? item)
            {
                CheckWritable(row);
                if (row < Order.Count)
                {
                    if (item != null)
                    {
                        Entries[Order[row]] = ItemSlot.FromItem(item);
                        return row;
                    }
                    Entries[Order[row]] = ItemSlot.Empty;   //the game zeroes a removed entry
                    Order.RemoveAt(row);
                    return row;
                }
                if (item == null) return row;   //already empty
                int entry = UnusedEntry();
                Entries[entry] = ItemSlot.FromItem(item);
                Order.Add(entry);
                return Order.Count - 1;
            }

            public void SetValue(int row, int value)
            {
                CheckWritable(row);
                Entries[Order[row]] = ItemDatabase.WithValue(Get(row), value);
            }

            public void SetFlag(int row, byte flag, bool set)
            {
                CheckWritable(row);
                if ((flag & ~ItemFlags.KnownMask) != 0) throw new ArgumentException("Unknown flag.", nameof(flag));
                var slot = Get(row);
                if (slot.IsEmpty) throw new InvalidOperationException("Empty slots have no flags.");
                if (flag == ItemFlags.Cursed && set && !ItemDatabase.CanBeCursed(slot.Category))
                    throw new InvalidOperationException("Only equippable items can be cursed.");
                Entries[Order[row]] = slot.WithFlag(flag, set);
            }

            public bool CanInsert(int gap) =>
                s.inventoryReadOnlyReason == null && Order.Count < AzureDreamsSave.InventorySlotCount && gap >= 0 && gap <= Order.Count;

            public void Insert(int gap, ItemInfo item)
            {
                if (!CanInsert(gap)) throw new InvalidOperationException("The item can't be inserted there.");
                int entry = UnusedEntry();
                Entries[entry] = ItemSlot.FromItem(item);
                Order.Insert(gap, entry);
            }

            public int MovableRows => s.inventoryReadOnlyReason == null ? Order.Count : 0;

            public void Move(int from, int to)
            {
                if (MovableRows == 0) throw new InvalidOperationException(s.inventoryReadOnlyReason);
                if (from < 0 || to < 0 || from >= Order.Count || to >= Order.Count) throw new ArgumentOutOfRangeException(nameof(from));
                int entry = Order[from];
                Order.RemoveAt(from);
                Order.Insert(to, entry);
            }
        }
    }
}
