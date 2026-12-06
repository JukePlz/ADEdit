using System;

namespace ADEdit.Core
{
    /// <summary>
    /// Where each edited field sits in one release's save. NTSC-U and PAL share
    /// one layout. The Japanese release stores monster names in 8 bytes instead of 12, so every actor record is 4 bytes
    /// shorter and every table after the first records moves.
    /// </summary>
    public sealed class SaveLayout
    {
        /// <summary>NTSC-U (SLUS-00614) and PAL (SLES-01219).</summary>
        public static readonly SaveLayout International = new SaveLayout(
            isJapanese: false, recordSize: 0x54, nameMaxLength: 6,
            hut: 0x980, monsterRecords: 0xA80, safe: 0x1F80,
            gold: 0x2D5C, deepestFloor: 0x2D60, eventFlags: 0x2D70, bestScores: 0x339C, buildingTable: 0x33A4,
            minigameRecords: 0x35B4, ghosh: 0x3610, monsterBook: 0x3614,
            renameDictionary: 0x57C0, renameDictionaryEntrySize: 0x13, renameDictionaryNext: 0x5C80,
            townMark: 0x8273, towerMark: 0x8263);   //Ｔ / Ｄ

        /// <summary>NTSC-J (SLPM-86047).</summary>
        public static readonly SaveLayout Japanese = new SaveLayout(
            isJapanese: true, recordSize: 0x50, nameMaxLength: 4,
            hut: 0x930, monsterRecords: 0xA30, safe: 0x1E30,
            gold: 0x2BB8, deepestFloor: 0x2BBC, eventFlags: 0x2BCC, bestScores: 0x31F8, buildingTable: 0x3200,
            minigameRecords: 0x3398, ghosh: 0x33F4, monsterBook: 0x33F8,
            renameDictionary: 0x55A4, renameDictionaryEntrySize: 0x0D, renameDictionaryNext: 0x58E4,
            townMark: 0x8A58, towerMark: 0x9383);   //街 / 塔

        public const string JapaneseProductCode = "SLPM-86047";

        private SaveLayout(bool isJapanese, int recordSize, int nameMaxLength, int hut, int monsterRecords, int safe,
            int gold, int deepestFloor, int eventFlags, int bestScores, int buildingTable, int? minigameRecords, int ghosh,
            int monsterBook, int renameDictionary, int renameDictionaryEntrySize, int renameDictionaryNext, ushort townMark,
            ushort towerMark)
        {
            IsJapanese = isJapanese;
            RecordSize = recordSize;
            NameMaxLength = nameMaxLength;
            HutOffset = hut;
            MonsterRecordOffset = monsterRecords;
            SafeOffset = safe;
            GoldOffset = gold;
            DeepestFloorOffset = deepestFloor;
            EventFlagsOffset = eventFlags;
            BestScoresOffset = bestScores;
            BuildingTableOffset = buildingTable;
            MinigameRecordsOffset = minigameRecords;
            GhoshOffset = ghosh;
            MonsterBookOffset = monsterBook;
            RenameDictionaryOffset = renameDictionary;
            RenameDictionaryEntrySize = renameDictionaryEntrySize;
            RenameDictionaryNextOffset = renameDictionaryNext;
            TownMark = townMark;
            TowerMark = towerMark;
        }

        public bool IsJapanese { get; }

        /// <summary>Monster record size (hut and carried tables): 0x54, Japanese 0x50.</summary>
        public int RecordSize { get; }

        /// <summary>Name characters in a monster record (+0x34): 6, Japanese 4.</summary>
        public int NameMaxLength { get; }

        /// <summary>How far the record fields after the name sit from their international place (0 or -4).</summary>
        public int RecordTailShift => RecordSize - International.RecordSize;

        public int HutOffset { get; }
        public int MonsterRecordOffset { get; }
        public int SafeOffset { get; }
        /// <summary>Gold (the town copy; the summary copy at 0x224 is the same in every release).</summary>
        public int GoldOffset { get; }
        public int DeepestFloorOffset { get; }
        public int EventFlagsOffset { get; }
        /// <summary>Start of the range before the building lots (international 0x339C; two scores the retail game never
        /// uses, not edited), kept so offsets in that range still map between the releases.</summary>
        public int BestScoresOffset { get; }
        public int BuildingTableOffset { get; }
        /// <summary>Race best time and four minigame best scores (international 0x35B4-0x35C3); null where not mapped.</summary>
        public int? MinigameRecordsOffset { get; }
        public int GhoshOffset { get; }
        public int MonsterBookOffset { get; }
        /// <summary>Rename dictionary: 64 entries of the name, zeros, species and 0x13 (international 0x57C0, 0x13 bytes each;
        /// Japanese 0x55A4, 0x0D bytes each), then the next index (s32).</summary>
        public int RenameDictionaryOffset { get; }
        public int RenameDictionaryEntrySize { get; }
        public int RenameDictionaryNextOffset { get; }
        /// <summary>Species byte inside a rename dictionary entry: the second-to-last byte (international +0x11, Japanese +0x0B).</summary>
        public int RenameDictionarySpeciesOffset => RenameDictionaryEntrySize - 2;

        /// <summary>Full-width Shift-JIS character the card title ends with before the trips: in town / in the tower.</summary>
        public ushort TownMark { get; }
        public ushort TowerMark { get; }

        /// <summary>Maps an international save offset of a field in the minigame records / Ghosh block to this layout.</summary>
        public int? MapRecordOffset(int internationalOffset)
        {
            var i = International;
            if (internationalOffset >= i.BestScoresOffset && internationalOffset < i.BuildingTableOffset)
                return internationalOffset - i.BestScoresOffset + BestScoresOffset;
            if (internationalOffset >= i.GhoshOffset && internationalOffset < i.MonsterBookOffset)
                return internationalOffset - i.GhoshOffset + GhoshOffset;
            if (i.MinigameRecordsOffset is int start && internationalOffset >= start && internationalOffset < start + 0x10)
                return MinigameRecordsOffset is int mine ? internationalOffset - start + mine : (int?)null;
            if (!IsJapanese) return internationalOffset;
            throw new ArgumentOutOfRangeException(nameof(internationalOffset));
        }

        /// <summary>
        /// The layout of a save, from the product code in the plugin buffer's directory frame (file name at 0x0A,
        /// e.g. "BISLPM-8604700") or the code the host passed.
        /// </summary>
        public static SaveLayout Detect(byte[] pluginData, string? productCode = null)
        {
            if (productCode != null && productCode.IndexOf(JapaneseProductCode, StringComparison.OrdinalIgnoreCase) >= 0)
                return Japanese;
            if (pluginData.Length >= 0x80)
            {
                var name = new char[20];
                for (int i = 0; i < name.Length; i++) name[i] = (char)pluginData[0x0A + i];
                if (new string(name).IndexOf(JapaneseProductCode, StringComparison.Ordinal) >= 0) return Japanese;
            }
            return International;
        }
    }
}
