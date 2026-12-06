using System;
using System.Collections.Generic;
using System.Linq;

namespace ADEdit.Core
{
    /// <summary>An editable number stored somewhere in the save (minigame records, counters).</summary>
    public sealed class SaveNumberField
    {
        public SaveNumberField(string label, string note, int offset, SaveNumberKind kind, int max, SaveLayout? layout = null)
        {
            Label = label;
            Note = note;
            Offset = offset;
            Kind = kind;
            Max = max;
            Layout = layout ?? SaveLayout.International;
        }

        /// <summary>The release whose offset <see cref="Offset"/> is.</summary>
        public SaveLayout Layout { get; }

        /// <summary>The same field in another release's layout, or null when it isn't mapped there.</summary>
        public SaveNumberField? In(SaveLayout layout)
        {
            if (layout == Layout) return this;
            int? offset = layout.MapRecordOffset(Offset);
            return offset.HasValue ? new SaveNumberField(Label, Note, offset.Value, Kind, Max, layout) : null;
        }

        public string Label { get; }
        /// <summary>Where the meaning comes from / what is unsure (shown as a tooltip).</summary>
        public string Note { get; }
        public int Offset { get; }
        public SaveNumberKind Kind { get; }
        public int Min => 0;
        public int Max { get; }
    }

    public enum SaveNumberKind
    {
        /// <summary>Little-endian 16-bit.</summary>
        U16,
        /// <summary>Little-endian 32-bit.</summary>
        S32,
        /// <summary>Two bytes, high byte first (the Ghosh counters: high * 256 + low).</summary>
        HighLowPair,
    }

    /// <summary>One monster book entry: its index in the 2-bit table at 0x3614 and how the editor shows it.</summary>
    public sealed class MonsterBookEntry
    {
        public MonsterBookEntry(int index, string name, SpellElement element, bool canBeObtained)
        {
            Index = index;
            Name = name;
            Element = element;
            CanBeObtained = canBeObtained;
        }

        /// <summary>Species id: bits 2*Index (seen) and 2*Index+1 (obtained) counted from 0x3614.</summary>
        public int Index { get; }
        public string Name { get; }
        public SpellElement Element { get; }
        /// <summary>Only hut species (1-45) can be hatched, so only they have an "obtained" bit in use.</summary>
        public bool CanBeObtained { get; }
        /// <summary>The element icon / colour: the Book's element page (HiKewne tri-elemental).</summary>
        public ShownElement Shown => Elements.OfMonster((byte)Index, Element);
    }

    /// <summary>One rename dictionary entry (international 0x57C0, 64 × 0x13 bytes; Japanese 0x55A4, 64 × 0x0D).</summary>
    public sealed class RenameDictionaryEntry
    {
        public RenameDictionaryEntry(int index, string name, byte species, bool isNext)
        {
            Index = index;
            Name = name;
            Species = species;
            IsNext = isNext;
        }

        public int Index { get; }
        public string Name { get; }
        public byte Species { get; }
        /// <summary>The entry the next rename will overwrite (next index: international 0x5C80, Japanese 0x58E4).</summary>
        public bool IsNext { get; }
    }

    /// <summary>Insert-and-shift reordering shared by every reorderable list (hut, building lots).</summary>
    public static class Reorder
    {
        /// <summary>
        /// The slot an item dragged from <paramref name="from"/> lands in when dropped at insertion gap
        /// <paramref name="gap"/> (gap g = the line above slot g; gap = count is below the last slot). Null when the drop
        /// changes nothing (the gaps right above and below the dragged slot) or is out of range.
        /// </summary>
        public static int? DropTarget(int from, int gap, int count)
        {
            if (from < 0 || from >= count || gap < 0 || gap > count) return null;
            int to = gap > from ? gap - 1 : gap;
            return to == from ? (int?)null : to;
        }
    }

    /// <summary>Player, town, records, monster book and rename dictionary fields.</summary>
    public sealed partial class EditSession
    {
        //Pending single-byte changes outside the item / hut tables; untouched bytes are never written.
        private readonly Dictionary<int, byte> pendingBytes = new Dictionary<int, byte>();

        private byte GetByte(int offset) => pendingBytes.TryGetValue(offset, out byte b) ? b : Save.ReadByte(offset);

        private void SetByte(int offset, byte value)
        {
            if (Save.ReadByte(offset) == value) pendingBytes.Remove(offset);
            else pendingBytes[offset] = value;
        }

        private int GetU16(int offset) => GetByte(offset) | GetByte(offset + 1) << 8;

        private void SetU16(int offset, int value)
        {
            SetByte(offset, (byte)value);
            SetByte(offset + 1, (byte)(value >> 8));
        }

        private int GetS32(int offset) => GetByte(offset) | GetByte(offset + 1) << 8 | GetByte(offset + 2) << 16 | GetByte(offset + 3) << 24;

        private void SetS32(int offset, int value)
        {
            for (int i = 0; i < 4; i++) SetByte(offset + i, (byte)(value >> (8 * i)));
        }

        // ---- Player ----

        public const int TitleOffset = 0x04, TitleSize = 0x40;
        public const int SavedInTowerOffset = 0x208, PlayerNameOffset = 0x20C, PlayerNameSize = 16;
        public const int TowerTripsOffset = 0x22C, CurrentFloorOffset = 0x234;
        /// <summary>International offset; <see cref="SaveLayout.DeepestFloorOffset"/> has this save's.</summary>
        public const int DeepestFloorOffset = 0x2D60;
        public const int MaxTowerTrips = 9999, MaxDeepestFloor = 40;

        /// <summary>0x208: 1 when the game was saved inside the tower. Display only.</summary>
        public bool SavedInTower => (GetByte(SavedInTowerOffset) | GetByte(SavedInTowerOffset + 1)) != 0;

        /// <summary>Player name at 0x20C: 16 bytes, Shift-JIS full-width like monster names, with the same limit
        /// (6 characters, Japanese 4) and characters; the rest is 0.</summary>
        public string PlayerName
        {
            get
            {
                //Not named "field": that is a keyword inside property accessors from C# 14 (LangVersion latest on newer SDKs).
                var nameBytes = new byte[PlayerNameSize];
                for (int i = 0; i < nameBytes.Length; i++) nameBytes[i] = GetByte(PlayerNameOffset + i);
                return MonsterName.Decode(nameBytes, 0, Layout.NameMaxLength, Layout);
            }
            set
            {
                byte[] encoded = MonsterName.Encode(value, Layout);   //validates: 1-6 (Japanese 1-4) rename-screen characters
                for (int i = 0; i < PlayerNameSize; i++) SetByte(PlayerNameOffset + i, i < encoded.Length ? encoded[i] : (byte)0);
                UpdateTitle();
            }
        }

        /// <summary>0x22C: trips into the tower; the game prints it at the end of the card title.</summary>
        public int TowerTrips
        {
            get => GetS32(TowerTripsOffset);
            set
            {
                if (value < 0 || value > MaxTowerTrips) throw new ArgumentOutOfRangeException(nameof(value));
                SetS32(TowerTripsOffset, value);
                UpdateTitle();
            }
        }

        /// <summary>0x234: the floor Koh is on (display only for now).</summary>
        public int CurrentFloor => GetS32(CurrentFloorOffset);

        /// <summary>0x2D60: deepest floor reached (the tower has 40 floors).</summary>
        public int DeepestFloor
        {
            get => GetS32(Layout.DeepestFloorOffset);
            set
            {
                if (value < 0 || value > MaxDeepestFloor) throw new ArgumentOutOfRangeException(nameof(value));
                SetS32(Layout.DeepestFloorOffset, value);
            }
        }

        /// <summary>Event flag bitmap (0x2D70, one bit per story flag, 32 per little-endian word).</summary>
        public const int EventFlagsOffset = 0x2D70;   //international; Layout.EventFlagsOffset has this save's

        /// <summary>Flag 5009: Beldo has been killed; the save screen's Beldo icon (0x230 bit 7).</summary>
        public const int BeldoKilledFlag = 5009;
        /// <summary>Flag 0xA2: the ending has played.</summary>
        public const int EndingFlag = 0xA2;
        /// <summary>Flag 0xA3: set during the ending's choice.</summary>
        public const int EndingChoiceFlag = 0xA3;
        /// <summary>Beldo's bit in the save screen's s32 at 0x230.</summary>
        public const int BeldoMaskBit = 7;

        /// <summary>Beldo is defeated (flag 5009 set).</summary>
        public bool BeldoDefeated => GetEventFlag(BeldoKilledFlag);

        /// <summary>
        /// Experimental (Events tab): defeated = every flag of a beaten game as a beaten game has them: 5009,
        /// 0xA2, 0xA3 and 0x230 bit 7; not defeated clears the same four bits. Nothing else is written. Every release (the Japanese flag numbers are the same).
        /// </summary>
        public void SetBeldoDefeated(bool defeated)
        {
            SetEventFlag(BeldoKilledFlag, defeated);
            SetEventFlag(EndingFlag, defeated);
            SetEventFlag(EndingChoiceFlag, defeated);
            byte bit = 1 << BeldoMaskBit;
            byte mask = GetByte(LoveMaskOffset);
            SetByte(LoveMaskOffset, defeated ? (byte)(mask | bit) : (byte)(mask & ~bit));
        }

        private bool GetEventFlag(int flag) => (GetByte(Layout.EventFlagsOffset + flag / 8) & (1 << (flag % 8))) != 0;

        private void SetEventFlag(int flag, bool on)
        {
            int offset = Layout.EventFlagsOffset + flag / 8;
            byte bit = (byte)(1 << (flag % 8));
            SetByte(offset, on ? (byte)(GetByte(offset) | bit) : (byte)(GetByte(offset) & ~bit));
        }

        /// <summary>The card title as stored (Shift-JIS, e.g. "Azure Dreams 1:Koh:T:117").</summary>
        public string Title
        {
            get
            {
                var bytes = new byte[TitleSize];
                for (int i = 0; i < TitleSize; i++) bytes[i] = GetByte(TitleOffset + i);
                return Layout.IsJapanese ? MonsterName.Decode(bytes, 0, TitleSize / 2, Layout) : ShiftJisFullWidth.Decode(bytes);
            }
        }

        /// <summary>
        /// Rebuilds the card title the way the game does:
        /// "Ａｚｕｒｅ　Ｄｒｅａｍｓ　" + slot number + "：" + player name + "：" + Ｔ (town) / Ｄ (tower) + "：" + tower trips
        /// (Japanese release: its own game name, and 街 / 塔 for town / tower),
        /// in full-width Shift-JIS. The part up to the first "：" (game name and slot number) is kept as stored. A title
        /// without that separator is left alone.
        /// </summary>
        public byte[]? BuildTitle()
        {
            var current = new byte[TitleSize];
            for (int i = 0; i < TitleSize; i++) current[i] = GetByte(TitleOffset + i);
            int prefixEnd = -1;
            for (int i = 0; i + 1 < TitleSize; i += 2)
                if (current[i] == 0x81 && current[i + 1] == 0x46) { prefixEnd = i + 2; break; }
            if (prefixEnd < 0) return null;

            var title = new List<byte>();
            for (int i = 0; i < prefixEnd; i++) title.Add(current[i]);
            for (int i = 0; i < Layout.NameMaxLength * 2; i += 2)
            {
                byte hi = GetByte(PlayerNameOffset + i), lo = GetByte(PlayerNameOffset + i + 1);
                if (hi == 0) break;
                title.Add(hi);
                title.Add(lo);
            }
            title.Add(0x81); title.Add(0x46);
            ushort mark = SavedInTower ? Layout.TowerMark : Layout.TownMark;   //Ｄ / Ｔ, Japanese 塔 / 街
            title.Add((byte)(mark >> 8)); title.Add((byte)mark);
            title.Add(0x81); title.Add(0x46);
            foreach (char digit in TowerTrips.ToString(System.Globalization.CultureInfo.InvariantCulture))
            {
                title.Add(0x82);
                title.Add((byte)(0x4F + (digit - '0')));
            }
            if (title.Count > TitleSize) return null;
            while (title.Count < TitleSize) title.Add(0);
            return title.ToArray();
        }

        private void UpdateTitle()
        {
            byte[]? title = BuildTitle();
            if (title == null) return;
            for (int i = 0; i < TitleSize; i++) SetByte(TitleOffset + i, title[i]);
        }

        // ---- Minigame records and Ghosh ----

        /// <summary>
        /// Minigame records and the two Ghosh counters (high byte first, capped at 9999:
        /// wins / losses). 0x339C / 0x339E aren't offered: the game doesn't use them.
        /// </summary>
        public static IReadOnlyList<SaveNumberField> RecordFields { get; } = new[]
        {
            new SaveNumberField("Race circuit best time", "0x35B4 keima_best_time (s32, raw units), racing circuit lap record", 0x35B4, SaveNumberKind.S32, 999_999),
            new SaveNumberField("Bowling best", "0x35C0 snowball_best_score, bowling high score (starts at 30)", 0x35C0, SaveNumberKind.U16, 32767),
            new SaveNumberField("Gym best", "0x35C2 gym_high_score (the game raises it to 20 when lower)", 0x35C2, SaveNumberKind.U16, 32767),
            new SaveNumberField("Tako best", "0x35BE tako_best_score (points: +2 per deflected throw, +1 per hit)", 0x35BE, SaveNumberKind.U16, 32767),
            new SaveNumberField("Whack-a-mole best", "0x35BC high_display_best_score (moles hit)", 0x35BC, SaveNumberKind.U16, 32767),
        };

        public static IReadOnlyList<SaveNumberField> GhoshFields { get; } = new[]
        {
            new SaveNumberField("Wins against Ghosh", "0x3610-0x3611 ghosh_counter (high, low), capped at 9999", 0x3610, SaveNumberKind.HighLowPair, 9999),
            new SaveNumberField("Losses against Ghosh", "0x3612-0x3613 ghosh_second_counter (high, low), capped at 9999", 0x3612, SaveNumberKind.HighLowPair, 9999),
        };

        /// <summary>The minigame records this save's release has mapped, with its offsets.</summary>
        public IReadOnlyList<SaveNumberField> AvailableRecordFields => InThisLayout(RecordFields);

        /// <summary>The Ghosh counters with this save's offsets.</summary>
        public IReadOnlyList<SaveNumberField> AvailableGhoshFields => InThisLayout(GhoshFields);

        private IReadOnlyList<SaveNumberField> InThisLayout(IEnumerable<SaveNumberField> fields) =>
            fields.Select(f => f.In(Layout)).Where(f => f != null).Select(f => f!).ToList();

        private SaveNumberField InLayout(SaveNumberField field) =>
            field.In(Layout) ?? throw new InvalidOperationException(field.Label + " isn't mapped in this release.");

        public int GetNumber(SaveNumberField field)
        {
            field = InLayout(field);
            return field.Kind switch
            {
                SaveNumberKind.U16 => GetU16(field.Offset),
                SaveNumberKind.S32 => GetS32(field.Offset),
                _ => GetByte(field.Offset) << 8 | GetByte(field.Offset + 1),
            };
        }

        public void SetNumber(SaveNumberField field, int value)
        {
            field = InLayout(field);
            if (value < field.Min || value > field.Max) throw new ArgumentOutOfRangeException(nameof(value));
            switch (field.Kind)
            {
                case SaveNumberKind.U16: SetU16(field.Offset, value); break;
                case SaveNumberKind.S32: SetS32(field.Offset, value); break;
                default:
                    SetByte(field.Offset, (byte)(value >> 8));
                    SetByte(field.Offset + 1, (byte)value);
                    break;
            }
        }

        // ---- Monster book ----

        public const int MonsterBookOffset = 0x3614;   //international; Layout.MonsterBookOffset has this save's

        /// <summary>
        /// The in-game Book's pages: its order and spellings, entries 01-50 grouped by
        /// element. Species ids of the hut species come from the species table by name ("BALLOON" is species 25, which
        /// the table spells "Baloon"); the rest are the save's own indices.
        /// </summary>
        private static readonly (string Name, SpellElement Element, int Index)[] gameBook =
        {
            ("KEWNE", SpellElement.Fire, 0), ("DRAGON", SpellElement.Fire, 0), ("KID", SpellElement.Fire, 0),
            ("IFRIT", SpellElement.Fire, 0), ("FLAME", SpellElement.Fire, 0), ("GRINEUT", SpellElement.Fire, 0),
            ("GRIFFON", SpellElement.Fire, 0), ("TROLL", SpellElement.Fire, 0), ("BALLOON", SpellElement.Fire, 25),
            ("VOLCANO", SpellElement.Fire, 0), ("BARONG", SpellElement.Fire, 0), ("WEADOG", SpellElement.Fire, 0),
            ("NAPLASS", SpellElement.Fire, 0), ("KILLER", SpellElement.Fire, 0), ("TYRANT", SpellElement.Fire, 0),
            ("MAXIMUM", SpellElement.Fire, 0),
            ("SABER", SpellElement.Water, 0), ("SNOWMAN", SpellElement.Water, 0), ("ASHRA", SpellElement.Water, 0),
            ("ARACHNE", SpellElement.Water, 0), ("BATTNEL", SpellElement.Water, 0), ("NYUEL", SpellElement.Water, 0),
            ("PULUNPA", SpellElement.Water, 0), ("U-BOAT", SpellElement.Water, 0), ("BLUME", SpellElement.Water, 0),
            ("MANOEVA", SpellElement.Water, 0), ("KRAKEN", SpellElement.Water, 0), ("VIPER", SpellElement.Water, 0),
            ("MANDARA", SpellElement.Water, 0), ("GLACIER", SpellElement.Water, 0), ("TAKOPOO", SpellElement.Water, 60),
            ("MUSHROM", SpellElement.Water, 61),
            ("DEATH", SpellElement.Wind, 0), ("CLOWN", SpellElement.Wind, 0), ("UNIVERN", SpellElement.Wind, 0),
            ("UNICORN", SpellElement.Wind, 0), ("METAL", SpellElement.Wind, 0), ("BLOCK", SpellElement.Wind, 0),
            ("NOISE", SpellElement.Wind, 0), ("DREAMIN", SpellElement.Wind, 0), ("CYCLONE", SpellElement.Wind, 0),
            ("PICKET", SpellElement.Wind, 0), ("STEALTH", SpellElement.Wind, 0), ("ZU", SpellElement.Wind, 0),
            ("GARUDA", SpellElement.Wind, 0), ("GOLEM", SpellElement.Wind, 0), ("MALILING", SpellElement.Wind, 62),
            ("SOILCLAW", SpellElement.Wind, 63),
            ("HIKEWNE", SpellElement.None, 1), ("LAZYFROG", SpellElement.Water, 46),
        };

        /// <summary>
        /// Book entries in the game's Book order and spelling (entries 01-50: fire, water, wind, then HiKewne and Lazyfrog).
        /// Takopoo / Mushrom / Maliling / Soilclaw (indices 60-63) are town-only monsters, Lazyfrog (46) the Tumna fruit
        /// transformation; only hut species (1-45) can be obtained. Elements as the Book's pages show them (HiKewne:
        /// tri-elemental).
        /// </summary>
        public static IReadOnlyList<MonsterBookEntry> MonsterBook { get; } = BuildBook();

        private static MonsterBookEntry[] BuildBook()
        {
            var list = new List<MonsterBookEntry>();
            foreach (var (name, element, given) in gameBook)
            {
                int index = given != 0 ? given
                    : MonsterDatabase.Species.First(sp => sp.Name.ToUpperInvariant() == name).Id;
                list.Add(new MonsterBookEntry(index, name, element, index >= 1 && index <= 45));
            }
            return list.ToArray();
        }

        /// <summary>Bit 0 = seen, bit 1 = obtained (the game writes 1 or 3).</summary>
        public int GetBookState(MonsterBookEntry entry) =>
            (GetByte(Layout.MonsterBookOffset + entry.Index / 4) >> ((entry.Index & 3) * 2)) & 3;

        /// <summary>Sets seen / obtained like the game: obtained implies seen; clearing seen clears obtained.</summary>
        public void SetBookState(MonsterBookEntry entry, bool seen, bool obtained)
        {
            if (obtained && !entry.CanBeObtained) throw new InvalidOperationException("This monster can't be hatched.");
            int bits = obtained ? 3 : seen ? 1 : 0;
            int offset = Layout.MonsterBookOffset + entry.Index / 4, shift = (entry.Index & 3) * 2;
            SetByte(offset, (byte)((GetByte(offset) & ~(3 << shift)) | (bits << shift)));
        }

        /// <summary>
        /// Ticks the whole Book: every entry seen, every hut species (1-45) obtained. Writes only the Book's
        /// 2-bit entries, the same values the game writes (1 = seen, 3 = seen + obtained).
        /// </summary>
        public void CompleteBook()
        {
            foreach (var entry in MonsterBook) SetBookState(entry, true, entry.CanBeObtained);
        }

        /// <summary>
        /// Marks every Book entry seen: entries not seen yet get 1; seen and obtained entries are left as they are,
        /// so no Obtained mark is added or removed.
        /// </summary>
        public void MarkAllSeen()
        {
            foreach (var entry in MonsterBook)
                if (GetBookState(entry) == 0) SetBookState(entry, true, false);
        }

        // ---- Building lots ----

        public const int BuildingLotCount = 34;

        public (byte Current, byte Ordered) GetLot(int lot)
        {
            if (lot < 0 || lot >= BuildingLotCount) throw new ArgumentOutOfRangeException(nameof(lot));
            int offset = Layout.BuildingTableOffset + lot * 2;
            return (GetByte(offset), GetByte(offset + 1));
        }

        // Lot rules from the game's town tables.

        public const int KohHouseLot = 11, HutLot = 33;

        /// <summary>The lots that take new buildings and each one's own empty land id (16×14 lots, and the 12×8 Library lot).</summary>
        private static readonly Dictionary<int, byte> vacantLots = new Dictionary<int, byte>
        {
            [4] = 0x2E, [5] = 0x2F, [7] = 0x31, [28] = 0x32, [31] = 0x33, [18] = 0x2D,
        };

        /// <summary>Kind 1 buildings by footprint: the five 16×14 ones fit every vacant lot but 18; the Library (12×8) only lot 18.</summary>
        private static readonly byte[] largeLotBuildings = { 0x06, 0x08, 0x09, 0x0B, 0x0C };
        private static readonly byte[] libraryLotBuildings = { 0x07 };

        /// <summary>Upgrade chains (kinds 4, 8, 16), by the lot they stand on, lowest stage first.</summary>
        private static readonly Dictionary<int, byte[]> upgradeLots = new Dictionary<int, byte[]>
        {
            [1] = new byte[] { 0x2C, 0x0A },                    //race circuit, expanded
            [2] = new byte[] { 0x11, 0x12 },                    //temple, expanded
            [KohHouseLot] = new byte[] { 0x01, 0x02, 0x03 },    //Koh's house: safe 10 / 30 / 60
            [16] = new byte[] { 0x04, 0x05 },                   //fountain not built, built
            [17] = new byte[] { 0x0F, 0x10 },                   //hospital, expanded
            [HutLot] = new byte[] { 0x25, 0x26, 0x27, 0x28, 0x29 },   //monster hut: 4 / 9 / 16 / 36 / 64 slots
        };

        /// <summary>The upgrade chain of an upgrade lot (lowest stage first), or null for other lots.</summary>
        public static byte[]? UpgradeChain(int lot) => upgradeLots.TryGetValue(lot, out var chain) ? chain : null;

        /// <summary>Flag 4604: most likely set once the W. Medal is delivered (not confirmed).</summary>
        public const int PoolOpenFlag = 4604;

        /// <summary>The pool is open (flag 4604; the same number in every release).</summary>
        public bool PoolOpen => GetEventFlag(PoolOpenFlag);

        /// <summary>Koh's house stage as edited (lot 11 byte 0).</summary>
        public byte KohHouseStage => GetLot(KohHouseLot).Current;

        /// <summary>Safe slots for the edited house stage, or null if the stage isn't recognised.</summary>
        public int? SafeCapacity => AzureDreamsSave.SafeCapacityFor(KohHouseStage);

        /// <summary>
        /// The buildings a lot can hold, in menu order, or empty when the lot is fixed (homes, shops,
        /// scenery) or holds a value outside its known set. Vacant lots: the buildings that fit the lot's size and stand
        /// on no other lot (byte 0 or 1), then the lot's own empty land; the story flags that unlock a building in game
        /// are ignored. Upgrade lots: every stage of the lot's chain.
        /// </summary>
        public IReadOnlyList<byte> BuildingChoices(int lot)
        {
            var (current, _) = GetLot(lot);
            if (upgradeLots.TryGetValue(lot, out var chain))
                return Array.IndexOf(chain, current) >= 0 ? chain : Array.Empty<byte>();
            if (!vacantLots.TryGetValue(lot, out byte land)) return Array.Empty<byte>();
            var fits = lot == 18 ? libraryLotBuildings : largeLotBuildings;
            if (current != land && Array.IndexOf(fits, current) < 0) return Array.Empty<byte>();
            var choices = new List<byte>();
            foreach (byte building in fits)
            {
                bool elsewhere = false;
                for (int other = 0; other < BuildingLotCount && !elsewhere; other++)
                {
                    if (other == lot) continue;
                    var (b, o) = GetLot(other);
                    elsewhere = b == building || o == building;
                }
                if (!elsewhere) choices.Add(building);
            }
            choices.Add(land);
            return choices;
        }

        /// <summary>
        /// Null when <paramref name="building"/> can be put on <paramref name="lot"/> now, otherwise why not. A smaller
        /// Koh's house or monster hut is allowed; the slots it locks are emptied (<see cref="DowngradeLoss"/>, which the
        /// tab confirms first). It is refused only when a hut slot it would lock can't be emptied (a carried monster, the
        /// only Kewne, data the editor doesn't understand).
        /// </summary>
        public string? WhyBuildingNotAllowed(int lot, byte building)
        {
            if (!BuildingChoices(lot).Contains(building)) return "This building can't stand on this lot.";
            if (lot == HutLot && AzureDreamsSave.HutCapacityFor(building) is int hut && hut < HutCapacity)
            {
                var stuck = Enumerable.Range(hut, HutCapacity - hut).Where(i => GetHutSlot(i).Kind != HutSlotKind.Empty
                    && WhyHutSlotCantBeReplaced(i) != null).ToList();
                if (stuck.Count > 0)
                    return $"Hut {SlotList(stuck)} can't be emptied (Kewne or a monster in Koh's inventory); move {(stuck.Count == 1 ? "it" : "them")} to slots 1-{hut} first.";
            }
            return null;
        }

        /// <summary>
        /// What a smaller Koh's house or monster hut would delete ("items in safe slots 31-60"), or null when the slots
        /// it locks are empty (or it isn't a downgrade).
        /// </summary>
        public string? DowngradeLoss(int lot, byte building)
        {
            if (lot == KohHouseLot && AzureDreamsSave.SafeCapacityFor(building) is int safe && safe < EditableSafeSlots
                && LockedSafeSlotsInUse(safe).Any())
                return $"items in safe slots {safe + 1}-{EditableSafeSlots}";
            if (lot == HutLot && AzureDreamsSave.HutCapacityFor(building) is int hut && hut < HutCapacity
                && LockedHutSlotsInUse(hut).Any())
                return $"monsters and eggs in hut slots {hut + 1}-{HutCapacity}";
            return null;
        }

        private IEnumerable<int> LockedSafeSlotsInUse(int safe) =>
            Enumerable.Range(safe, EditableSafeSlots - safe).Where(i => !SafeSlots.Get(i).IsEmpty);

        private IEnumerable<int> LockedHutSlotsInUse(int hut) =>
            Enumerable.Range(hut, HutCapacity - hut).Where(i => GetHutSlot(i).Kind != HutSlotKind.Empty);

        private static string SlotList(List<int> slots) =>
            (slots.Count == 1 ? "slot " : "slots ") + string.Join(", ", slots.Take(6).Select(i => (i + 1).ToString())) + (slots.Count > 6 ? ", ..." : "");

        /// <summary>
        /// Puts <paramref name="building"/> on <paramref name="lot"/> as built now (byte 0) and clears any ordered building
        /// (byte 1), so the game doesn't replace it when Koh comes back from the tower (built now). A downgrade that
        /// locks used safe or hut slots needs <paramref name="deleteLockedSlots"/>: those slots are emptied first, like
        /// "Empty slot" on the safe and hut tabs.
        /// </summary>
        public void SetLotBuilding(int lot, byte building, bool deleteLockedSlots = false)
        {
            if (WhyBuildingNotAllowed(lot, building) is string reason) throw new InvalidOperationException(reason);
            if (DowngradeLoss(lot, building) is string loss)
            {
                if (!deleteLockedSlots) throw new InvalidOperationException("Downgrading would delete the " + loss + ".");
                if (lot == KohHouseLot)
                    foreach (int i in LockedSafeSlotsInUse(AzureDreamsSave.SafeCapacityFor(building)!.Value).ToList()) SafeSlots.Set(i, null);
                else
                    foreach (int i in LockedHutSlotsInUse(AzureDreamsSave.HutCapacityFor(building)!.Value).ToList()) ReplaceHutSlot(i, null);
            }
            int offset = Layout.BuildingTableOffset + lot * 2;
            SetByte(offset, building);
            SetByte(offset + 1, 0);
        }

        /// <summary>The lots the Buildings tab lists: vacant lots and upgrade lots, in lot order; the rest are fixed.</summary>
        public static IReadOnlyList<int> EditableLots { get; } =
            vacantLots.Keys.Concat(upgradeLots.Keys).OrderBy(lot => lot).ToArray();

        /// <summary>The 16×14 vacant lots, whose buildings can be swapped by drag and drop.</summary>
        public static bool IsSwappableLot(int lot) => lot != 18 && vacantLots.ContainsKey(lot);

        /// <summary>
        /// Null when the buildings on two 16×14 vacant lots can trade places, otherwise why not. Both lots must hold
        /// one of the five 16×14 buildings or their own empty land, and not both empty land (nothing would change).
        /// </summary>
        public string? WhyLotsCantSwap(int a, int b)
        {
            if (a == b) return "Same lot.";
            if (!IsSwappableLot(a) || !IsSwappableLot(b)) return "Only the five large vacant lots can swap buildings.";
            bool aLand = GetLot(a).Current == vacantLots[a], bLand = GetLot(b).Current == vacantLots[b];
            if (!aLand && Array.IndexOf(largeLotBuildings, GetLot(a).Current) < 0
                || !bLand && Array.IndexOf(largeLotBuildings, GetLot(b).Current) < 0)
                return "A lot holds an unknown value.";
            if (aLand && bLand) return "Both lots are empty.";
            return null;
        }

        /// <summary>
        /// Swaps the buildings on two 16×14 vacant lots as built now: byte 0 trades places, except that empty land is
        /// each lot's own id (a building moved off a lot leaves that lot's land behind), and byte 1 (an ordered
        /// building) is cleared on both, like <see cref="SetLotBuilding"/>.
        /// </summary>
        public void SwapLots(int a, int b)
        {
            if (WhyLotsCantSwap(a, b) is string reason) throw new InvalidOperationException(reason);
            byte Moved(int from, int to) => GetLot(from).Current == vacantLots[from] ? vacantLots[to] : GetLot(from).Current;
            byte toA = Moved(b, a), toB = Moved(a, b);
            foreach (var (lot, building) in new[] { (a, toA), (b, toB) })
            {
                int offset = Layout.BuildingTableOffset + lot * 2;
                SetByte(offset, building);
                SetByte(offset + 1, 0);
            }
        }

        /// <summary>True when the lot's bytes differ from the loaded save.</summary>
        public bool IsLotChanged(int lot)
        {
            int offset = Layout.BuildingTableOffset + lot * 2;
            return pendingBytes.ContainsKey(offset) || pendingBytes.ContainsKey(offset + 1);
        }

        /// <summary>Lot names (lot index → place in town); null when not known.</summary>
        public static string? LotName(int lot) => lot switch
        {
            1 => "Race circuit",
            2 => "Temple",
            4 => "Top-left vacant lot",
            5 => "Top-middle vacant lot",
            7 => "Top-right vacant lot",
            11 => "Koh's house",
            16 => "Fountain",
            17 => "Hospital",
            18 => "Library",
            28 => "Bottom-left vacant lot",
            31 => "Bottom-right vacant lot",
            33 => "Monster hut",
            _ => null,
        };

        /// <summary>Building names by value (0x2D and up, except 0x30, is empty land).</summary>
        /// <summary>
        /// The Buildings list icon for a lot value (assets/icons/buildings): one symbol per building, shared by
        /// all its stages; the unbuilt fountain and every empty-land value show empty_land; null for fixed or unknown values.
        /// </summary>
        public static string? BuildingIcon(byte value) => value switch
        {
            0x01 or 0x02 or 0x03 => "koh_house",
            0x04 => "empty_land",
            0x05 => "fountain",
            0x06 => "casino",
            0x07 => "library",
            0x08 => "gym",
            0x09 => "amusement_park",
            0x0A or 0x2C => "race_circuit",
            0x0B => "theater",
            0x0C => "bowling_alley",
            0x0F or 0x10 => "hospital",
            0x11 or 0x12 => "temple",
            >= 0x25 and <= 0x29 => "monster_hut",
            0x2D or 0x2E or 0x2F or 0x31 or 0x32 or 0x33 => "empty_land",
            _ => null,
        };

        /// <summary>
        /// Building names in title case, from the town itself where the game shows none;
        /// generic homes carry their lot number.
        /// </summary>
        public static string BuildingName(byte value) => value switch
        {
            0x00 => "(Nothing)",
            0x01 => "Koh's House (Stage 1)",
            0x02 => "Koh's House (Stage 2)",
            0x03 => "Koh's House (Stage 3)",
            0x04 => "Fountain (Not Built)",
            0x05 => "Fountain",
            0x06 => "Casino",
            0x07 => "Library",
            0x08 => "Gym",
            0x09 => "Arcade",   //the in-game name
            0x0A => "Race Circuit (Built)",
            0x0B => "Theater",
            0x0C => "Bowling Alley",
            0x0D => "Pool",   //lot 3, the W. Medal place
            0x0E => "Restaurant",   //lot 25
            0x0F => "Hospital",
            0x10 => "Hospital (Expanded)",
            0x11 => "Temple",
            0x12 => "Temple (Expanded)",
            0x13 => "Carpenter",   //lot 21
            0x14 => "Monster Shop",   //lot 19
            0x15 => "Blacksmith",   //lot 20
            0x16 => "Fur's Shop",   //lot 24
            0x17 => "Fortune House",   //lot 23
            0x18 => "Cherrl's House",   //lot 8
            0x19 => "House (Lot 9)",   //generic residents
            0x1A => "House (Lot 14)",   //a generic "Aunt"
            0x1B => "Jacof's House",   //lot 22
            0x1C => "House (Lot 27)",   //one generic resident
            0x1D => "House (Lot 32)",   //empty inside
            0x1E => "Windmills (Lot 29)",
            0x1F => "Windmills and Stalls (Lot 30)",   //T-shirt seller and the Dumplings stall on its left
            0x20 => "Bar",   //lot 26
            0x21 => "Ghosh and Selfi's House",   //lot 13; they are siblings
            0x22 => "Nico's House",   //lot 12
            0x23 => "House (Lot 10)",   //generic residents
            0x24 => "House (Lot 15)",   //empty but for two bookshelves
            0x25 => "Monster Hut (4 Slots)",
            0x26 => "Monster Hut (9 Slots)",
            0x27 => "Monster Hut (16 Slots)",
            0x28 => "Monster Hut (36 Slots)",
            0x29 => "Monster Hut (64 Slots)",
            0x2C => "Race Circuit (Not Built)",   //a house with an old man and his Nyuels; no track, no minigame
            0x30 => "Building 0x30",
            _ => value >= 0x2D ? "Empty Land" : $"Building 0x{value:X2}",
        };

        // ---- Rename dictionary ----

        /// <summary>International offsets; the session reads its own release's through Layout.</summary>
        public const int RenameDictionaryOffset = 0x57C0, RenameDictionaryEntrySize = 0x13, RenameDictionaryCapacity = 64;
        public const int RenameDictionaryNextOffset = 0x5C80;

        /// <summary>The rename screen's stored names, oldest overwritten after 64. Read only.</summary>
        public IReadOnlyList<RenameDictionaryEntry> RenameDictionary
        {
            get
            {
                var list = new List<RenameDictionaryEntry>();
                int next = RenameDictionaryNext;
                int nameSize = Layout.NameMaxLength * 2;
                for (int i = 0; i < RenameDictionaryCapacity; i++)
                {
                    int offset = Layout.RenameDictionaryOffset + i * Layout.RenameDictionaryEntrySize;
                    var nameBytes = new byte[nameSize];
                    for (int b = 0; b < nameBytes.Length; b++) nameBytes[b] = GetByte(offset + b);
                    if (nameBytes[0] == 0) continue;
                    list.Add(new RenameDictionaryEntry(i, MonsterName.Decode(nameBytes, 0, Layout.NameMaxLength, Layout),
                        GetByte(offset + Layout.RenameDictionarySpeciesOffset), i == next % RenameDictionaryCapacity));
                }
                return list;
            }
        }

        public int RenameDictionaryNext => GetS32(Layout.RenameDictionaryNextOffset);
    }

    /// <summary>Decodes full-width Shift-JIS text (titles) with the rename-screen character table; others become "?".</summary>
    internal static class ShiftJisFullWidth
    {
        public static string Decode(byte[] bytes)
        {
            var sb = new System.Text.StringBuilder();
            var one = new byte[MonsterName.FieldSize];
            for (int i = 0; i + 1 < bytes.Length && bytes[i] != 0; i += 2)
            {
                if (bytes[i] == 0x81 && bytes[i + 1] == 0x40) { sb.Append(' '); continue; }   //full-width space
                one[0] = bytes[i];
                one[1] = bytes[i + 1];
                sb.Append(MonsterName.Decode(one));
            }
            return sb.ToString();
        }
    }
}
