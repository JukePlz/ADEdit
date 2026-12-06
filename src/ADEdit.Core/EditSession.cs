using System;
using System.Collections.Generic;
using System.Linq;

namespace ADEdit.Core
{
    /// <summary>
    /// UI-independent state for the edit window. Values are only written when the user actually
    /// changed them, so untouched slots (and unknown flag bits) pass through byte-for-byte.
    /// </summary>
    public sealed partial class EditSession
    {
        private readonly ItemSlot[] originalSafe;
        private readonly ItemSlot[] safe;

        private readonly HutSlot[] originalHut;
        private readonly HutSlot[] hut;
        private readonly byte[][] originalRecords;
        private readonly MonsterRecord[] records;
        private readonly byte[][] originalCarried;
        private readonly MonsterRecord[] carried;

        public EditSession(AzureDreamsSave save)
        {
            Save = save;
            OriginalGold = save.Gold;

            originalSafe = new ItemSlot[AzureDreamsSave.SafeSlotCount];
            for (int i = 0; i < originalSafe.Length; i++) originalSafe[i] = save.GetSafeItem(i);
            safe = (ItemSlot[])originalSafe.Clone();

            originalHut = new HutSlot[AzureDreamsSave.HutSlotCount];
            for (int i = 0; i < originalHut.Length; i++) originalHut[i] = save.GetHutSlot(i);
            hut = (HutSlot[])originalHut.Clone();

            originalRecords = new byte[AzureDreamsSave.MonsterRecordCount][];
            records = new MonsterRecord[AzureDreamsSave.MonsterRecordCount];
            for (int i = 0; i < records.Length; i++)
            {
                records[i] = save.GetMonsterRecord(i);
                originalRecords[i] = records[i].ToBytes();
            }

            originalCarried = new byte[AzureDreamsSave.CarriedRecordCount][];
            carried = new MonsterRecord[AzureDreamsSave.CarriedRecordCount];
            for (int i = 0; i < carried.Length; i++)
            {
                carried[i] = save.GetCarriedRecord(i);
                originalCarried[i] = carried[i].ToBytes();
            }
        }

        public AzureDreamsSave Save { get; }

        /// <summary>Where this release keeps each field (international or Japanese).</summary>
        public SaveLayout Layout => Save.Layout;

        /// <summary>Monster and player name length limit of this release (6, Japanese 4).</summary>
        public int MonsterNameMaxLength => Layout.NameMaxLength;

        /// <summary>Checks a monster name against this release's rename screen; null when valid, otherwise a reason.</summary>
        public string? ValidateMonsterName(string name) => MonsterName.Validate(name, Layout);

        /// <summary>A note for the UI about what this release can't edit yet, or null.</summary>
        public string? ReleaseNote => Layout.IsJapanese
            ? "Japanese save: item and species names are shown in English."
            : null;

        public uint OriginalGold { get; }

        /// <summary>Gold value shown in the editor, clamped to the allowed range.</summary>
        public uint InitialGoldForEditor => OriginalGold > AzureDreamsSave.MaxGold ? AzureDreamsSave.MaxGold : OriginalGold;

        public uint? NewGold { get; set; }

        /// <summary>Number of safe slots the editor lets the user change.</summary>
        public int EditableSafeSlots => SafeCapacity ?? AzureDreamsSave.SafeSlotCount;

        public ItemSlot GetOriginalSafeItem(int index) => originalSafe[index];

        public ItemSlot GetSafeItem(int index) => safe[index];

        public bool IsSafeSlotChanged(int index) => safe[index] != originalSafe[index];

        /// <summary>Puts an item in the slot (value and flags reset to 0), or empties it when <paramref name="item"/> is null.</summary>
        public void SetSafeItem(int index, ItemInfo? item)
        {
            CheckEditable(index);
            safe[index] = item == null ? ItemSlot.Empty : ItemSlot.FromItem(item);
        }

        /// <summary>Sets the value (bonus -99..99, uses 0..99, coin gold capped to 1..39,370; see
        /// <see cref="ItemDatabase.WithValue"/>). Only allowed for categories that have one.</summary>
        public void SetSafeItemValue(int index, int value)
        {
            CheckEditable(index);
            safe[index] = ItemDatabase.WithValue(safe[index], value);
        }

        /// <summary>Sets or clears a known flag (see <see cref="ItemFlags"/>); other bits are kept.</summary>
        public void SetSafeItemFlag(int index, byte flag, bool set)
        {
            CheckEditable(index);
            if ((flag & ~ItemFlags.KnownMask) != 0) throw new ArgumentException("Unknown flag.", nameof(flag));
            var slot = safe[index];
            if (slot.IsEmpty) throw new InvalidOperationException("Empty slots have no flags.");
            if (flag == ItemFlags.Cursed && set && !ItemDatabase.CanBeCursed(slot.Category))
                throw new InvalidOperationException("Only equippable items can be cursed.");
            safe[index] = slot.WithFlag(flag, set);
        }

        /// <summary>
        /// Whether an item can be dropped at insertion gap <paramref name="gap"/> of the safe (gap g = the line above
        /// slot g): there must be an empty slot at or below it among the unlocked slots, so that nothing is pushed out.
        /// </summary>
        public bool CanInsertSafeItem(int gap) => gap >= 0 && gap < EditableSafeSlots && FirstEmptySafeSlotFrom(gap) >= 0;

        /// <summary>
        /// Drag and drop from the item picker: puts <paramref name="item"/> in slot <paramref name="gap"/> (value and
        /// flags 0, like picking it) and shifts the slots from there down by one into the first empty slot below.
        /// Moved slots keep their value and flags.
        /// </summary>
        public void InsertSafeItem(int gap, ItemInfo item)
        {
            if (!CanInsertSafeItem(gap)) throw new InvalidOperationException("There is no empty unlocked slot below the drop point.");
            int empty = FirstEmptySafeSlotFrom(gap);
            for (int i = empty; i > gap; i--) safe[i] = safe[i - 1];
            safe[gap] = ItemSlot.FromItem(item);
        }

        private int FirstEmptySafeSlotFrom(int start)
        {
            for (int i = start; i < EditableSafeSlots; i++)
                if (safe[i].IsEmpty) return i;
            return -1;
        }

        // ---- Monster hut ----

        /// <summary>Hut slots unlocked by the current hut stage (all 64 when the stage is unrecognised).</summary>
        public int HutCapacity => AzureDreamsSave.HutCapacityFor(GetLot(HutLot).Current) ?? AzureDreamsSave.HutSlotCount;

        private const string LockedSlotReason = "This hut slot is locked: the monster hut hasn't been upgraded that far.";

        public HutSlot GetHutSlot(int index) => hut[index];

        public bool IsHutSlotChanged(int index)
        {
            if (hut[index] != originalHut[index]) return true;
            var slot = hut[index];
            if (slot.Kind != HutSlotKind.Familiar) return false;
            int? carriedIndex = CarriedIndexFor(index);
            return IsRecordChanged(slot.RecordIndex) || (carriedIndex.HasValue && IsCarriedChanged(carriedIndex.Value));
        }

        private bool IsCarriedChanged(int index) => !SameBytes(carried[index].ToBytes(), originalCarried[index]);

        private bool AnyCarriedChanged()
        {
            for (int i = 0; i < carried.Length; i++)
                if (IsCarriedChanged(i)) return true;
            return false;
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>The working record of the familiar in a hut slot, or null when the slot holds no familiar.</summary>
        public MonsterRecord? GetFamiliar(int slotIndex)
        {
            var slot = hut[slotIndex];
            return slot.Kind == HutSlotKind.Familiar && slot.RecordIndex < records.Length ? records[slot.RecordIndex] : null;
        }

        /// <summary>
        /// For a monster that is out of the hut in Koh's inventory: the inventory monster record that holds its live
        /// data (found through the inventory entry with category 0x13, whose byte 3 indexes the carried records,
        /// and whose record points back to this hut record at +0x43). Null when the monster is in the hut.
        /// </summary>
        public MonsterRecord? GetCarriedCopy(int slotIndex)
        {
            int? index = CarriedIndexFor(slotIndex);
            return index.HasValue ? carried[index.Value] : null;
        }

        private const int CarriedIndexMask = 0x1F;

        private int? CarriedIndexFor(int slotIndex)
        {
            var record = GetFamiliar(slotIndex);
            if (record == null || !record.IsCarried) return null;
            byte recordIndex = hut[slotIndex].RecordIndex;
            for (int i = 0; i < AzureDreamsSave.InventorySlotCount; i++)
            {
                var item = Save.GetInventoryItem(i);
                if (item.Category != HutSlot.FamiliarType) continue;
                //Byte 3 holds the carried-record index in its low 5 bits; bit 0x20 is a separate flag (set on the
                //familiar, sword and shield in a tower save, probably "equipped / active").
                int index = item.Flags & CarriedIndexMask;
                if (index >= carried.Length) continue;
                var copy = carried[index];
                if (copy.RecordIndex == recordIndex && copy.Species == record.Species) return index;
            }
            return null;
        }

        /// <summary>The record whose values the game currently uses for this hut slot's monster.</summary>
        /// <summary>
        /// The hut list icon of a slot: an egg in its species' element colour, a monster in its current element's colour
        /// (ItemDatabase.EggIcon / MonsterIcon); null for empty, unknown and locked slots.
        /// </summary>
        public string? HutSlotIcon(int slotIndex)
        {
            if (slotIndex >= HutCapacity) return null;
            var slot = GetHutSlot(slotIndex);
            if (slot.Kind == HutSlotKind.Egg) return ItemDatabase.EggIcon(slot.Species);
            if (slot.Kind != HutSlotKind.Familiar) return null;
            var live = GetLiveFamiliar(slotIndex);
            return live == null ? "monster" : ItemDatabase.MonsterIcon(live.Species, live.Element);
        }

        /// <summary>
        /// A hatched monster's species portrait (GameIcons.PortraitIcon), shown instead of <see cref="HutSlotIcon"/> when game
        /// icons are on and the portrait file exists; null for other slots.
        /// </summary>
        public string? HutSlotPortrait(int slotIndex)
        {
            if (slotIndex >= HutCapacity || GetHutSlot(slotIndex).Kind != HutSlotKind.Familiar) return null;
            return GetLiveFamiliar(slotIndex) is MonsterRecord live ? GameIcons.PortraitIcon(live.Species) : null;
        }

        public MonsterRecord? GetLiveFamiliar(int slotIndex) => GetCarriedCopy(slotIndex) ?? GetFamiliar(slotIndex);

        /// <summary>Null when the familiar's data can be edited, otherwise why not.</summary>
        public string? WhyFamiliarIsReadOnly(int slotIndex)
        {
            if (slotIndex >= HutCapacity) return LockedSlotReason;
            var record = GetFamiliar(slotIndex);
            if (record == null) return "This slot doesn't hold a hatched monster.";
            if (record.IsCarried && GetCarriedCopy(slotIndex) == null)
                return "This monster is marked as carried in Koh's inventory, but its inventory copy wasn't found.";
            //In a tower save the game uses its own tower copy (0x2260) of carried monsters and later overwrites 0x2F0 from
            //it; writing 0x2260 is unconfirmed, so no edits here yet.
            if (record.IsCarried && SavedInTower)
                return "Read only: this save was made in the tower, where the game uses its own copy of carried monsters.";
            return null;
        }

        /// <summary>
        /// Applies a change to the familiar in a hut slot (name, level, stats, spell, talents). For a monster carried
        /// in Koh's inventory the same change is applied to the inventory copy (which the game uses) and the hut record.
        /// </summary>
        public void EditFamiliar(int slotIndex, Action<MonsterRecord> change)
        {
            string? reason = WhyFamiliarIsReadOnly(slotIndex);
            if (reason != null) throw new InvalidOperationException(reason);
            var copy = GetCarriedCopy(slotIndex);
            if (copy != null) change(copy);
            change(GetFamiliar(slotIndex)!);
        }

        /// <summary>Null when the slot can be emptied or turned into an egg, otherwise why not.</summary>
        public string? WhyHutSlotCantBeReplaced(int slotIndex)
        {
            if (slotIndex >= HutCapacity) return LockedSlotReason;
            var slot = hut[slotIndex];
            if (slot.Kind == HutSlotKind.Unknown) return "This slot holds data the editor doesn't understand.";
            if (GetFamiliar(slotIndex)?.IsCarried == true)
                return "This monster is out of the hut, in Koh's inventory. Put it back in the hut in game first.";
            if (slot.Kind == HutSlotKind.Familiar && slot.Species == MonsterDatabase.KewneSpecies && CountKewnes() <= 1)
                return "Kewne is essential to the story and can't be removed or turned into an egg.";
            return null;
        }

        /// <summary>Puts an egg of the given species in the slot (null = empty the slot).</summary>
        public void ReplaceHutSlot(int slotIndex, byte? eggSpecies)
        {
            string? reason = WhyHutSlotCantBeReplaced(slotIndex);
            if (reason != null) throw new InvalidOperationException(reason);
            if (eggSpecies.HasValue && MonsterDatabase.FindSpecies(eggSpecies.Value) == null)
                throw new ArgumentOutOfRangeException(nameof(eggSpecies));

            var old = hut[slotIndex];
            hut[slotIndex] = eggSpecies.HasValue ? HutSlot.Egg(eggSpecies.Value) : HutSlot.Empty;

            //Free the released familiar's record (cleared like never-used records) unless
            //another slot still points at it.
            if (old.Kind == HutSlotKind.Familiar && old.RecordIndex < records.Length && !IsRecordReferenced(old.RecordIndex))
                records[old.RecordIndex] = new MonsterRecord(new byte[Save.Layout.RecordSize], Save.Layout);
        }

        /// <summary>Species that can be created as a new level-1 monster (every species with an egg: 1 and 3-45).</summary>
        public static IReadOnlyList<FreshMonster> NewMonsterSpecies => MonsterDatabase.FreshMonsters;

        /// <summary>
        /// Puts a new level-1 monster of the given species in the slot, as if its egg had just hatched: record bytes 0x00-0x33 from the fresh-record table of this release, the default
        /// name, the record index, approach direction 6, no weapon / shield and the species' talents; the hut entry becomes
        /// `species 13 00 index`; the species is marked seen and obtained in the monster book, like a hatch. The record
        /// is the slot's own one when it held a monster no other slot uses, otherwise the lowest record no hut slot uses.
        /// </summary>
        public void ReplaceWithNewMonster(int slotIndex, byte species)
        {
            string? reason = WhyHutSlotCantBeReplaced(slotIndex);
            if (reason != null) throw new InvalidOperationException(reason);
            var fresh = MonsterDatabase.FindFreshMonster(species) ?? throw new ArgumentOutOfRangeException(nameof(species));

            var old = hut[slotIndex];
            hut[slotIndex] = HutSlot.Empty;
            int recordIndex = -1;
            if (old.Kind == HutSlotKind.Familiar && old.RecordIndex < records.Length && !IsRecordReferenced(old.RecordIndex))
                recordIndex = old.RecordIndex;
            for (int i = 0; recordIndex < 0 && i < records.Length; i++)
                if (!IsRecordReferenced((byte)i)) recordIndex = i;
            if (recordIndex < 0)
            {
                hut[slotIndex] = old;
                throw new InvalidOperationException("Every monster record is in use.");
            }

            var layout = Save.Layout;
            int shift = layout.RecordTailShift;
            var data = new byte[layout.RecordSize];
            Buffer.BlockCopy(fresh.Head(layout), 0, data, 0, FreshMonster.HeadSize);
            byte[] name = MonsterName.Encode(fresh.DefaultName(layout), layout);
            Buffer.BlockCopy(name, 0, data, 0x34, name.Length);
            data[0x43 + shift] = (byte)recordIndex;
            data[0x45 + shift] = 6;      //approach direction
            data[0x4C + shift] = 0xFF;   //no weapon
            data[0x4D + shift] = 0xFF;   //no shield
            uint talents = MonsterDatabase.FindSpecies(species)!.Talents;
            for (int i = 0; i < 4; i++) data[0x50 + shift + i] = (byte)(talents >> (8 * i));
            records[recordIndex] = new MonsterRecord(data, layout);
            hut[slotIndex] = new HutSlot(species, HutSlot.FamiliarType, 0, (byte)recordIndex);

            var book = MonsterBook.First(e => e.Index == species);
            SetBookState(book, true, true);
        }

        /// <summary>
        /// Moves the entry in slot <paramref name="from"/> to slot <paramref name="to"/>; every entry in between
        /// (empty slots included) shifts one slot towards <paramref name="from"/>. Only the 4-byte hut entries move
        /// (byte 2 travels with its entry); monster records stay where they are, so no monster's data changes.
        /// A move is a chain of swaps of neighbouring entries.
        /// </summary>
        public void MoveHutSlot(int from, int to)
        {
            if (from < 0 || to < 0 || from >= HutCapacity || to >= HutCapacity)
                throw new ArgumentOutOfRangeException(from < 0 || from >= HutCapacity ? nameof(from) : nameof(to), "Slot is outside the hut's current capacity.");
            var moved = hut[from];
            int step = to > from ? 1 : -1;
            for (int i = from; i != to; i += step) hut[i] = hut[i + step];
            hut[to] = moved;
        }

        /// <summary>
        /// For drag and drop: the slot <see cref="MoveHutSlot"/> should move <paramref name="from"/> to when it is
        /// dropped at insertion gap <paramref name="gap"/> (gap g is the line above slot g; gap = capacity is below the
        /// last unlocked slot). Null when the drop would change nothing (the gaps right above and below the dragged
        /// slot) or is outside the unlocked slots.
        /// </summary>
        public int? HutDropTarget(int from, int gap) => Reorder.DropTarget(from, gap, HutCapacity);

        public string DescribeHutSlot(int index)
        {
            var slot = hut[index];
            switch (slot.Kind)
            {
                case HutSlotKind.Empty: return "(empty)";
                case HutSlotKind.Egg: return "Egg of " + MonsterDatabase.SpeciesName(slot.Species);
                case HutSlotKind.Familiar:
                    var record = GetLiveFamiliar(index);
                    return record == null
                        ? MonsterDatabase.SpeciesName(slot.Species)
                        : $"{record.Name} ({MonsterDatabase.SpeciesName(record.Species)} Lv{record.Level})";
                default: return $"Unknown ({slot})";
            }
        }

        private int CountKewnes()
        {
            int count = 0;
            for (int i = 0; i < hut.Length; i++)
                if (hut[i].Kind == HutSlotKind.Familiar && hut[i].Species == MonsterDatabase.KewneSpecies) count++;
            return count;
        }

        private bool IsRecordReferenced(byte recordIndex)
        {
            foreach (var slot in hut)
                if (slot.Kind == HutSlotKind.Familiar && slot.RecordIndex == recordIndex) return true;
            return false;
        }

        private bool IsRecordChanged(int index)
        {
            var now = records[index].ToBytes();
            var before = originalRecords[index];
            for (int i = 0; i < now.Length; i++)
                if (now[i] != before[i]) return true;
            return false;
        }

        public bool HasChanges
        {
            get
            {
                if (NewGold.HasValue && NewGold.Value != OriginalGold) return true;
                for (int i = 0; i < safe.Length; i++)
                    if (IsSafeSlotChanged(i)) return true;
                for (int i = 0; i < hut.Length; i++)
                    if (hut[i] != originalHut[i]) return true;
                for (int i = 0; i < records.Length; i++)
                    if (IsRecordChanged(i)) return true;
                return AnyCarriedChanged() || InventoryChanged || pendingBytes.Count > 0;
            }
        }

        /// <summary>Applies pending changes and returns the buffer for the host, or null when nothing changed.</summary>
        public byte[]? Apply()
        {
            if (!HasChanges) return null;

            if (NewGold.HasValue && NewGold.Value != OriginalGold)
                Save.SetGold(NewGold.Value);

            for (int i = 0; i < safe.Length; i++)
                if (IsSafeSlotChanged(i)) Save.SetSafeItem(i, safe[i]);

            for (int i = 0; i < hut.Length; i++)
                if (hut[i] != originalHut[i]) Save.SetHutSlot(i, hut[i]);

            for (int i = 0; i < records.Length; i++)
                if (IsRecordChanged(i)) Save.SetMonsterRecord(i, records[i]);

            for (int i = 0; i < carried.Length; i++)
                if (IsCarriedChanged(i)) Save.SetCarriedRecord(i, carried[i]);

            ApplyInventory();

            foreach (var change in pendingBytes) Save.WriteByte(change.Key, change.Value);

            return Save.ToPluginData();
        }

        private void CheckEditable(int index)
        {
            if (index < 0 || index >= EditableSafeSlots)
                throw new ArgumentOutOfRangeException(nameof(index), "Slot is outside the safe's current capacity.");
        }
    }
}
