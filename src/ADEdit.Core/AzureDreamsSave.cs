using System;

namespace ADEdit.Core
{
    /// <summary>
    /// Azure Dreams save (NTSC-U SLUS-00614, PAL SLES-01219, NTSC-J SLPM-86047), wrapping the buffer the host hands to plugins:
    /// a 128-byte directory frame followed by the save's blocks (3 x 8 KiB for this game).
    ///
    /// All "save offsets" below are relative to the start of the save (the title frame) and are
    /// shifted by <see cref="HeaderSize"/> when touching the buffer.
    /// Only fields listed here are ever written; every other byte is passed through untouched.
    /// The constants are the international (NTSC-U / PAL) offsets; <see cref="Layout"/> has the ones of this save.
    /// </summary>
    public sealed class AzureDreamsSave
    {
        public const int HeaderSize = 0x80;
        public const int BlockSize = 0x2000;
        public const int BlockCount = 3;
        public const int SaveSize = BlockSize * BlockCount;

        public const int ChecksumOffset = 0x204;
        public const int ChecksumStart = 0x208;

        /// <summary>Gold is stored twice; both copies are always written together.</summary>
        public const int GoldOffset = 0x2D5C;
        public const int GoldSummaryOffset = 0x224;
        public const uint MaxGold = 999_999;

        public const int SafeOffset = 0x1F80;
        public const int SafeSlotCount = 60;
        public const int ItemSize = 4;

        /// <summary>Building table: one 2-byte entry per town lot, low byte = building id.</summary>
        public const int BuildingTableOffset = 0x33A4;
        /// <summary>Lot 0x0B holds Koh's house: 1 / 2 / 3 = stage, which sets the safe size.</summary>
        public const int KohHouseOffset = BuildingTableOffset + 0x0B * 2;
        /// <summary>Lot 0x21 holds the monster hut: 0x25-0x29 = stage, which sets the number of hut slots.</summary>
        public const int HutLotOffset = BuildingTableOffset + 0x21 * 2;

        public const int HutOffset = 0x980;
        public const int HutSlotCount = 64;
        public const int MonsterRecordOffset = 0xA80;
        public const int MonsterRecordCount = 64;

        /// <summary>Koh's inventory: 20 item entries; a carried monster is an entry with category 0x13.</summary>
        public const int InventoryOffset = 0x248;
        public const int InventorySlotCount = 20;
        /// <summary>Records of monsters carried in the inventory: 20 x 0x54 (Japanese 0x50), indexed by the inventory entry's byte 3.</summary>
        public const int CarriedRecordOffset = 0x2F0;
        public const int CarriedRecordCount = 20;

        private readonly byte[] data;

        private AzureDreamsSave(byte[] data, SaveLayout layout)
        {
            this.data = data;
            Layout = layout;
        }

        /// <summary>Where this release keeps each edited field.</summary>
        public SaveLayout Layout { get; }

        /// <summary>Wraps a copy of the plugin buffer. Throws <see cref="FormatException"/> if it doesn't look like this game's save.</summary>
        public static AzureDreamsSave FromPluginData(byte[] pluginData, string? productCode = null)
        {
            if (pluginData == null) throw new ArgumentNullException(nameof(pluginData));
            if (pluginData.Length != HeaderSize + SaveSize)
                throw new FormatException(
                    $"Unexpected save size: {pluginData.Length} bytes (expected {HeaderSize + SaveSize}, a {BlockCount}-block save).");
            if (pluginData[HeaderSize] != (byte)'S' || pluginData[HeaderSize + 1] != (byte)'C')
                throw new FormatException("Save title frame is missing its 'SC' magic.");

            var copy = new byte[pluginData.Length];
            Buffer.BlockCopy(pluginData, 0, copy, 0, copy.Length);
            return new AzureDreamsSave(copy, SaveLayout.Detect(copy, productCode));
        }

        public uint StoredChecksum => ReadU32(ChecksumOffset);

        public bool IsChecksumValid => StoredChecksum == ComputeChecksum();

        /// <summary>XOR of every little-endian 32-bit word from save offset 0x208 to the end of the save.</summary>
        public uint ComputeChecksum()
        {
            uint sum = 0;
            for (int offset = ChecksumStart; offset < SaveSize; offset += 4)
                sum ^= ReadU32(offset);
            return sum;
        }

        public uint Gold => ReadU32(Layout.GoldOffset);

        public uint GoldSummary => ReadU32(GoldSummaryOffset);

        public bool GoldCopiesMatch => Gold == GoldSummary;

        public void SetGold(uint value)
        {
            if (value > MaxGold)
                throw new ArgumentOutOfRangeException(nameof(value), $"Gold must be between 0 and {MaxGold}.");
            WriteU32(Layout.GoldOffset, value);
            WriteU32(GoldSummaryOffset, value);
        }

        /// <summary>Raw building id on Koh's house lot (expected 1, 2 or 3).</summary>
        public byte KohHouseStage => ReadU8(Layout.BuildingTableOffset + 0x0B * 2);

        /// <summary>
        /// Usable safe slots for the current house stage (10 / 30 / 60), or null when the
        /// stage value isn't one we recognise.
        /// </summary>
        public int? SafeCapacity => SafeCapacityFor(KohHouseStage);

        /// <summary>Safe slots for a Koh's house stage (building id 1 / 2 / 3 → 10 / 30 / 60), or null if unknown.</summary>
        public static int? SafeCapacityFor(byte stage) => stage switch { 1 => 10, 2 => 30, 3 => 60, _ => null };

        /// <summary>Raw building id on the monster hut lot (expected 0x25-0x29).</summary>
        public byte HutStage => ReadU8(Layout.BuildingTableOffset + 0x21 * 2);

        /// <summary>Usable hut slots for the current hut stage (4 / 9 / 16 / 36 / 64), or null if unknown.</summary>
        public int? HutCapacity => HutCapacityFor(HutStage);

        /// <summary>Hut slots for a monster hut stage (building id 0x25-0x29 → 4 / 9 / 16 / 36 / 64), or null if unknown.</summary>
        public static int? HutCapacityFor(byte stage) => stage switch { 0x25 => 4, 0x26 => 9, 0x27 => 16, 0x28 => 36, 0x29 => 64, _ => null };

        public HutSlot GetHutSlot(int index)
        {
            int offset = HutSlotOffset(index);
            return new HutSlot(ReadU8(offset), ReadU8(offset + 1), ReadU8(offset + 2), ReadU8(offset + 3));
        }

        public void SetHutSlot(int index, HutSlot slot)
        {
            int offset = HutSlotOffset(index);
            WriteU8(offset, slot.Species);
            WriteU8(offset + 1, slot.Type);
            WriteU8(offset + 2, slot.Unknown);
            WriteU8(offset + 3, slot.RecordIndex);
        }

        public MonsterRecord GetMonsterRecord(int index)
        {
            var bytes = new byte[Layout.RecordSize];
            Buffer.BlockCopy(data, HeaderSize + MonsterRecordOffsetOf(index), bytes, 0, bytes.Length);
            return new MonsterRecord(bytes, Layout);
        }

        public void SetMonsterRecord(int index, MonsterRecord record)
        {
            Buffer.BlockCopy(record.ToBytes(), 0, data, HeaderSize + MonsterRecordOffsetOf(index), Layout.RecordSize);
        }

        public ItemSlot GetInventoryItem(int index)
        {
            if (index < 0 || index >= InventorySlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            int offset = InventoryOffset + index * ItemSize;
            return new ItemSlot(ReadU8(offset), ReadU8(offset + 1), ReadU8(offset + 2), ReadU8(offset + 3));
        }

        public void SetInventoryItem(int index, ItemSlot item)
        {
            if (index < 0 || index >= InventorySlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            int offset = InventoryOffset + index * ItemSize;
            WriteU8(offset, item.Id);
            WriteU8(offset + 1, item.Category);
            WriteU8(offset + 2, item.Quality);
            WriteU8(offset + 3, item.Flags);
        }

        /// <summary>Inventory list at 0x29C: 21 u32 RAM pointers to inventory entries, in menu order, ending at the first 0.</summary>
        public const int InventoryListOffset = 0x29C, InventoryListWords = 21;

        /// <summary>RAM address of inventory entry 0 (save offset + 0x80010000); list words point at 0x80010248 + 4 × slot.</summary>
        public const uint InventoryRamAddress = 0x80010000 + InventoryOffset;

        public uint GetInventoryListWord(int index)
        {
            if (index < 0 || index >= InventoryListWords) throw new ArgumentOutOfRangeException(nameof(index));
            return ReadU32(InventoryListOffset + index * 4);
        }

        public void SetInventoryListWord(int index, uint value)
        {
            if (index < 0 || index >= InventoryListWords) throw new ArgumentOutOfRangeException(nameof(index));
            WriteU32(InventoryListOffset + index * 4, value);
        }

        public MonsterRecord GetCarriedRecord(int index)
        {
            var bytes = new byte[Layout.RecordSize];
            Buffer.BlockCopy(data, HeaderSize + CarriedRecordOffsetOf(index), bytes, 0, bytes.Length);
            return new MonsterRecord(bytes, Layout);
        }

        public void SetCarriedRecord(int index, MonsterRecord record)
        {
            Buffer.BlockCopy(record.ToBytes(), 0, data, HeaderSize + CarriedRecordOffsetOf(index), Layout.RecordSize);
        }

        private int CarriedRecordOffsetOf(int index)
        {
            if (index < 0 || index >= CarriedRecordCount) throw new ArgumentOutOfRangeException(nameof(index));
            return CarriedRecordOffset + index * Layout.RecordSize;
        }

        private int HutSlotOffset(int index)
        {
            if (index < 0 || index >= HutSlotCount) throw new ArgumentOutOfRangeException(nameof(index));
            return Layout.HutOffset + index * 4;
        }

        private int MonsterRecordOffsetOf(int index)
        {
            if (index < 0 || index >= MonsterRecordCount) throw new ArgumentOutOfRangeException(nameof(index));
            return Layout.MonsterRecordOffset + index * Layout.RecordSize;
        }

        public ItemSlot GetSafeItem(int index)
        {
            int offset = SafeItemOffset(index);
            return new ItemSlot(ReadU8(offset), ReadU8(offset + 1), ReadU8(offset + 2), ReadU8(offset + 3));
        }

        public void SetSafeItem(int index, ItemSlot item)
        {
            int offset = SafeItemOffset(index);
            WriteU8(offset, item.Id);
            WriteU8(offset + 1, item.Category);
            WriteU8(offset + 2, item.Quality);
            WriteU8(offset + 3, item.Flags);
        }

        /// <summary>Recomputes the checksum and returns a new buffer in the same layout it was given.</summary>
        public byte[] ToPluginData()
        {
            WriteU32(ChecksumOffset, ComputeChecksum());
            var copy = new byte[data.Length];
            Buffer.BlockCopy(data, 0, copy, 0, copy.Length);
            return copy;
        }

        private int SafeItemOffset(int index)
        {
            if (index < 0 || index >= SafeSlotCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            return Layout.SafeOffset + index * ItemSize;
        }

        /// <summary>One byte at a save offset (0 = the title frame).</summary>
        public byte ReadByte(int saveOffset)
        {
            if (saveOffset < 0 || saveOffset >= SaveSize) throw new ArgumentOutOfRangeException(nameof(saveOffset));
            return data[HeaderSize + saveOffset];
        }

        /// <summary>Writes one byte at a save offset. The checksum is recomputed by <see cref="ToPluginData"/>.</summary>
        public void WriteByte(int saveOffset, byte value)
        {
            if (saveOffset < 0 || saveOffset >= SaveSize) throw new ArgumentOutOfRangeException(nameof(saveOffset));
            data[HeaderSize + saveOffset] = value;
        }

        private byte ReadU8(int saveOffset) => data[HeaderSize + saveOffset];

        private void WriteU8(int saveOffset, byte value) => data[HeaderSize + saveOffset] = value;

        private uint ReadU32(int saveOffset)
        {
            int i = HeaderSize + saveOffset;
            return (uint)(data[i] | data[i + 1] << 8 | data[i + 2] << 16 | data[i + 3] << 24);
        }

        private void WriteU32(int saveOffset, uint value)
        {
            int i = HeaderSize + saveOffset;
            data[i] = (byte)value;
            data[i + 1] = (byte)(value >> 8);
            data[i + 2] = (byte)(value >> 16);
            data[i + 3] = (byte)(value >> 24);
        }
    }
}
