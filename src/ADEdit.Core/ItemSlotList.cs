namespace ADEdit.Core
{
    /// <summary>
    /// A list of item slots the Player &amp; safe tab edits: the safe or Koh's inventory. Rows are what the slot list
    /// shows; the item picker, value and flag controls work on the selected row through this interface.
    /// </summary>
    public interface IItemSlotList
    {
        /// <summary>Heading for the list's section, e.g. "Safe: 60 of 60 slots unlocked (Koh's house stage 3)".</summary>
        string Title { get; }

        /// <summary>Rows shown (60 for the safe, 20 for the inventory).</summary>
        int RowCount { get; }

        /// <summary>Rows that can be selected; rows past this are locked (safe slots past the house stage).</summary>
        int SelectableRows { get; }

        ItemSlot Get(int row);

        /// <param name="flagWords">False for the slot lists, which show the cursed / unidentified flags as icons instead
        /// of " [cursed]" / " [unidentified]" (unknown flag bits are still written out).</param>
        string Describe(int row, bool flagWords = true);

        bool IsChanged(int row);

        /// <summary>Why the row's item can't be replaced, emptied or edited, or null when it can.</summary>
        string? WhyReadOnly(int row);

        /// <summary>Puts an item in the row (value and flags 0), or empties it (null). Returns the row now holding the item.</summary>
        int Set(int row, ItemInfo? item);

        void SetValue(int row, int value);

        void SetFlag(int row, byte flag, bool set);

        /// <summary>Whether an item dragged from the picker can be inserted at gap <paramref name="gap"/> (the line above row gap).</summary>
        bool CanInsert(int gap);

        void Insert(int gap, ItemInfo item);

        /// <summary>Rows that can be reordered by dragging (0 = no reordering): rows 0 .. MovableRows-1.</summary>
        int MovableRows { get; }

        /// <summary>Moves row <paramref name="from"/> to <paramref name="to"/>; the rows in between shift by one.</summary>
        void Move(int from, int to);
    }

    /// <summary>The safe as an <see cref="IItemSlotList"/> (slots stay where they are; no reordering).</summary>
    internal sealed class SafeSlotList : IItemSlotList
    {
        private readonly EditSession session;

        public SafeSlotList(EditSession session) => this.session = session;

        public string Title
        {
            get
            {
                return "Safe: " + (session.SafeCapacity.HasValue
                    ? $"{session.SafeCapacity} of {AzureDreamsSave.SafeSlotCount} slots unlocked (Koh's house stage {session.KohHouseStage})"
                    : "capacity unknown");
            }
        }

        public int RowCount => AzureDreamsSave.SafeSlotCount;
        public int SelectableRows => session.EditableSafeSlots;
        public ItemSlot Get(int row) => session.GetSafeItem(row);
        public string Describe(int row, bool flagWords = true) =>
            row >= SelectableRows ? "Locked" : ItemDatabase.Describe(Get(row), flagWords);
        public bool IsChanged(int row) => row < SelectableRows && session.IsSafeSlotChanged(row);
        public string? WhyReadOnly(int row) => null;

        public int Set(int row, ItemInfo? item)
        {
            session.SetSafeItem(row, item);
            return row;
        }

        public void SetValue(int row, int value) => session.SetSafeItemValue(row, value);
        public void SetFlag(int row, byte flag, bool set) => session.SetSafeItemFlag(row, flag, set);
        public bool CanInsert(int gap) => session.CanInsertSafeItem(gap);
        public void Insert(int gap, ItemInfo item) => session.InsertSafeItem(gap, item);
        public int MovableRows => 0;
        public void Move(int from, int to) => throw new System.InvalidOperationException("Safe slots aren't reordered.");
    }
}
