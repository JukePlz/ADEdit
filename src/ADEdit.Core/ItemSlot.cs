namespace ADEdit.Core
{
    /// <summary>Known bits of an item entry's flags byte. Other bits are always preserved.</summary>
    public static class ItemFlags
    {
        public const byte Cursed = 0x40;
        public const byte Unidentified = 0x80;
        public const byte KnownMask = Cursed | Unidentified;
    }

    /// <summary>
    /// One 4-byte item entry as stored in the inventory and the safe:
    /// [id, category, value (unsigned; bonus or uses, see ItemValueKind), flags (see ItemFlags)].
    /// All zero means the slot is empty.
    /// </summary>
    public readonly struct ItemSlot : System.IEquatable<ItemSlot>
    {
        public static readonly ItemSlot Empty = default;

        public ItemSlot(byte id, byte category, byte quality, byte flags)
        {
            Id = id;
            Category = category;
            Quality = quality;
            Flags = flags;
        }

        public byte Id { get; }
        public byte Category { get; }
        /// <summary>Byte 2: equipment bonus or remaining uses depending on the category.</summary>
        public byte Quality { get; }
        public byte Flags { get; }

        public bool IsEmpty => Id == 0 && Category == 0 && Quality == 0 && Flags == 0;

        public bool HasFlag(byte mask) => (Flags & mask) != 0;

        /// <summary>A freshly picked item: value and flags 0, coins worth their default gold (<see cref="ItemDatabase.NewSlot"/>).</summary>
        public static ItemSlot FromItem(ItemInfo item) => ItemDatabase.NewSlot(item);

        public ItemSlot WithQuality(byte quality) => new ItemSlot(Id, Category, quality, Flags);

        /// <summary>Sets or clears the given flag bits, leaving every other bit as it was.</summary>
        public ItemSlot WithFlag(byte mask, bool set) =>
            new ItemSlot(Id, Category, Quality, (byte)(set ? Flags | mask : Flags & ~mask));

        public bool Equals(ItemSlot other) =>
            Id == other.Id && Category == other.Category && Quality == other.Quality && Flags == other.Flags;

        public override bool Equals(object? obj) => obj is ItemSlot other && Equals(other);

        public override int GetHashCode() => Id | Category << 8 | Quality << 16 | Flags << 24;

        public static bool operator ==(ItemSlot a, ItemSlot b) => a.Equals(b);
        public static bool operator !=(ItemSlot a, ItemSlot b) => !a.Equals(b);

        public override string ToString() => $"{Id:X2} {Category:X2} {Quality:X2} {Flags:X2}";
    }
}
