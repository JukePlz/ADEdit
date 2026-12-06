namespace ADEdit.Core
{
    public enum HutSlotKind
    {
        Empty,
        Egg,
        Familiar,
        /// <summary>A type byte other than 0x12 / 0x13; never written by the editor.</summary>
        Unknown,
    }

    /// <summary>
    /// One 4-byte monster hut entry (table at save offset 0x980):
    /// [species, type (0x12 egg / 0x13 familiar), unknown, record index (familiars only)].
    /// </summary>
    public readonly struct HutSlot : System.IEquatable<HutSlot>
    {
        public const byte EggType = 0x12;
        public const byte FamiliarType = 0x13;

        public static readonly HutSlot Empty = default;

        public HutSlot(byte species, byte type, byte unknown, byte recordIndex)
        {
            Species = species;
            Type = type;
            Unknown = unknown;
            RecordIndex = recordIndex;
        }

        public byte Species { get; }
        public byte Type { get; }
        /// <summary>Byte 2: meaning unknown (0x00-0x62 observed). Moves with the entry when slots are reordered, 0 for new eggs.</summary>
        public byte Unknown { get; }
        public byte RecordIndex { get; }

        public HutSlotKind Kind =>
            Species == 0 && Type == 0 && Unknown == 0 && RecordIndex == 0 ? HutSlotKind.Empty :
            Type == EggType ? HutSlotKind.Egg :
            Type == FamiliarType ? HutSlotKind.Familiar : HutSlotKind.Unknown;

        public static HutSlot Egg(byte species) => new HutSlot(species, EggType, 0, 0);

        public bool Equals(HutSlot other) =>
            Species == other.Species && Type == other.Type && Unknown == other.Unknown && RecordIndex == other.RecordIndex;

        public override bool Equals(object? obj) => obj is HutSlot other && Equals(other);
        public override int GetHashCode() => Species | Type << 8 | Unknown << 16 | RecordIndex << 24;
        public static bool operator ==(HutSlot a, HutSlot b) => a.Equals(b);
        public static bool operator !=(HutSlot a, HutSlot b) => !a.Equals(b);

        public override string ToString() => $"{Species:X2} {Type:X2} {Unknown:X2} {RecordIndex:X2}";
    }
}
