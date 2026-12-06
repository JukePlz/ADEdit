using System;

namespace ADEdit.Core
{
    /// <summary>
    /// One 0x54-byte monster record (table at save offset 0xA80). Only fields confirmed in game or against the
    /// data tables are exposed; every other byte is carried through unchanged.
    /// </summary>
    public sealed class MonsterRecord
    {
        public const int Size = 0x54;

        private const int AtkOffset = 0x00, DefOffset = 0x01, AgilityOffset = 0x02, LuckOffset = 0x03;
        private const int MpOffset = 0x04, HpOffset = 0x05, ExpGivenOffset = 0x06;
        //Spell slot n (0-2) is 3 bytes at 0x08 + 3n: id, level copy, level shown in game; all 0 = empty.
        public const int SpellSlotCount = 3;
        private const int SpellOffset = 0x08, SpellSlotSize = 3, SpellLevelAltDelta = 1, SpellLevelDelta = 2;
        public const int MaxSpellLevel = 99;
        private const int LevelOffset = 0x11, SpeciesOffset = 0x13, ExpOffset = 0x18;
        //0x24-0x25: current MP, u16 with 8 fraction bits (0x25 = whole MP); 0x28: current HP; 0x29: max HP. Current values
        //are full in every town save (0x24 = 0xFF, 0x25 = max MP, 0x28 = 0x29) and partly used in the tower save.
        private const int MpCurrentFractionOffset = 0x24, MpCurrentOffset = 0x25, HpCurrentOffset = 0x28, HpMaxOffset = 0x29;
        private const int AtkShownOffset = 0x26, DefShownOffset = 0x27;
        //The fields after the name sit 4 bytes earlier in the Japanese release (8-byte names; SaveLayout.RecordTailShift).
        private const int NameOffset = 0x34;
        private readonly int IndexOffset, PartyFlagOffset, TalentsOffset;
        private readonly SaveLayout layout;
        private const int ElementTalentOffset = 0x14, MovementTalentOffset = 0x15;

        private readonly byte[] data;

        //Current HP / MP as loaded, and whether they were full: edits keep a full monster full and never give a hurt one
        //more than it had (see ChangeStats).
        private byte loadedHp, loadedMp;
        private bool loadedFullHp, loadedFullMp;

        public MonsterRecord(byte[] data) : this(data, SaveLayout.International)
        {
        }

        public MonsterRecord(byte[] data, SaveLayout layout)
        {
            if (data == null || data.Length != layout.RecordSize)
                throw new ArgumentException($"A monster record is 0x{layout.RecordSize:X2} bytes.", nameof(data));
            this.layout = layout;
            IndexOffset = 0x43 + layout.RecordTailShift;
            PartyFlagOffset = 0x44 + layout.RecordTailShift;
            TalentsOffset = 0x50 + layout.RecordTailShift;
            this.data = (byte[])data.Clone();
            RememberCurrentPools();
        }

        /// <summary>Takes the current HP / MP as the baseline that later stat edits keep (see ChangeStats).</summary>
        private void RememberCurrentPools()
        {
            loadedHp = data[HpCurrentOffset];
            loadedMp = data[MpCurrentOffset];
            loadedFullHp = loadedHp >= MaxHp;
            loadedFullMp = loadedMp >= MaxMp;
        }

        public byte[] ToBytes() => (byte[])data.Clone();

        public bool IsBlank
        {
            get
            {
                foreach (byte b in data) if (b != 0) return false;
                return true;
            }
        }

        public byte Species => data[SpeciesOffset];
        public byte RecordIndex => data[IndexOffset];

        /// <summary>
        /// Set on a hut record while that monster is carried in Koh's inventory.
        /// The live copy is then the inventory monster record (table at 0x2F0); the game copies it back over the
        /// hut record when the monster is returned, and clears this flag.
        /// </summary>
        public bool IsCarried => data[PartyFlagOffset] != 0;

        public string Name
        {
            get => MonsterName.Decode(data, NameOffset, layout.NameMaxLength, layout);
            set
            {
                byte[] encoded = MonsterName.Encode(value, layout);
                Buffer.BlockCopy(encoded, 0, data, NameOffset, encoded.Length);
                //Japanese records: the game's rename also zeroes the byte after the 8-byte name (+0x3C), which held the
                //third byte of a longer default name.
                if (layout.IsJapanese) data[NameOffset + encoded.Length] = 0;
            }
        }

        public byte Level => data[LevelOffset];

        // Stored stats. In town the game shows each of these as both the value and its MAX, doubled by the
        // matching talent (HP/MP/Strength Increased, Hard), capped at 255. The game derives the
        // displayed numbers from these bytes; bytes 0x25-0x29 hold the talent-adjusted copies and are kept in sync.
        public byte Hp { get => data[HpOffset]; set => ChangeStats(() => data[HpOffset] = value); }
        public byte Mp { get => data[MpOffset]; set => ChangeStats(() => data[MpOffset] = value); }
        public byte Atk { get => data[AtkOffset]; set => ChangeStats(() => data[AtkOffset] = value); }
        public byte Def { get => data[DefOffset]; set => ChangeStats(() => data[DefOffset] = value); }
        public byte Luck { get => data[LuckOffset]; set => data[LuckOffset] = value; }
        /// <summary>Read-only: agility is never shown or changed by the editor.</summary>
        public byte Agility => data[AgilityOffset];

        /// <summary>Maximums as shown in game (talent-adjusted).</summary>
        public byte ShownHp => data[HpMaxOffset];
        public byte ShownMp => MaxMp;
        public byte ShownAtk => data[AtkShownOffset];
        public byte ShownDef => data[DefShownOffset];

        /// <summary>Current HP (+0x28). Never raised by the editor except to keep a full monster full.</summary>
        public byte CurrentHp => data[HpCurrentOffset];

        /// <summary>Current MP, whole part (+0x25; +0x24 holds the fraction).</summary>
        public byte CurrentMp => data[MpCurrentOffset];

        /// <summary>Max MP: not stored in the record; the MP stat, doubled by MP Increased, max 255.</summary>
        private byte MaxMp => Doubled(data[MpOffset], (Talents & 0x04) != 0);

        private byte MaxHp => Doubled(data[HpOffset], (Talents & 0x02) != 0);

        /// <summary>
        /// Accumulated EXP (s32 at 0x18 in the game; never above 8,808,582 in practice). Not edited directly: a level
        /// change with "Stats defined by level" sets it to the level's minimum when it is out of range.
        /// </summary>
        public int Exp
        {
            get => BitConverter.ToInt32(data, ExpOffset);
            private set => Buffer.BlockCopy(BitConverter.GetBytes(value), 0, data, ExpOffset, 4);
        }

        public ushort ExpGiven
        {
            get => (ushort)(data[ExpGivenOffset] | data[ExpGivenOffset + 1] << 8);
            set { data[ExpGivenOffset] = (byte)value; data[ExpGivenOffset + 1] = (byte)(value >> 8); }
        }

        public byte Spell { get => GetSpell(0); set => SetSpell(0, value); }

        /// <summary>Spell level of slot 0 shown in game (0x0A). Setting it also updates the effective level (0x09).</summary>
        public byte SpellLevel { get => GetSpellLevel(0); set => SetSpellLevel(0, value); }

        /// <summary>Spell id in slot 0-2 (0 = no spell).</summary>
        public byte GetSpell(int slot) => data[SpellBase(slot)];

        public void SetSpell(int slot, byte id)
        {
            data[SpellBase(slot)] = id;
            UpdateEffectiveSpellLevels();
        }

        /// <summary>Level shown in game for spell slot 0-2.</summary>
        public byte GetSpellLevel(int slot) => data[SpellBase(slot) + SpellLevelDelta];

        /// <summary>Stored level of a spell slot (0x0A, max 99); the effective level (0x09) follows it.</summary>
        public void SetSpellLevel(int slot, byte level)
        {
            data[SpellBase(slot) + SpellLevelDelta] = Math.Min(level, (byte)MaxSpellLevel);
            UpdateEffectiveSpellLevels();
        }

        /// <summary>Effective level (0x09) of a spell slot: the stored level, doubled by talent 0x80, never above 99.</summary>
        public byte GetEffectiveSpellLevel(int slot) => data[SpellBase(slot) + SpellLevelAltDelta];

        /// <summary>
        /// As the game computes it: effective level = stored level, doubled when talent bit 0x80
        /// (Magic Attack increased) is set; both capped at 99.
        /// </summary>
        private void UpdateEffectiveSpellLevels()
        {
            bool doubled = (Talents & SpellLevelTalent) != 0;
            for (int slot = 0; slot < SpellSlotCount; slot++)
            {
                int stored = Math.Min((int)data[SpellBase(slot) + SpellLevelDelta], MaxSpellLevel);
                data[SpellBase(slot) + SpellLevelDelta] = (byte)stored;
                data[SpellBase(slot) + SpellLevelAltDelta] = (byte)Math.Min(doubled ? stored * 2 : stored, MaxSpellLevel);
            }
        }

        private const uint SpellLevelTalent = 0x80;

        private static int SpellBase(int slot)
        {
            if (slot < 0 || slot >= SpellSlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
            return SpellOffset + slot * SpellSlotSize;
        }

        /// <summary>The monster's element (record +0x14 bits 0-2).</summary>
        public SpellElement Element => (SpellElement)(data[ElementTalentOffset] & 0x07);

        public uint Talents
        {
            get => BitConverter.ToUInt32(data, TalentsOffset);
            set => ChangeStats(() =>
            {
                var bytes = BitConverter.GetBytes(value);
                Buffer.BlockCopy(bytes, 0, data, TalentsOffset, 4);
                //Mirrors kept by the game:
                //0x14 bits 4-7 = talent bits 27-30, 0x15 bits 1-2 = talent bits 25-26.
                data[ElementTalentOffset] = (byte)((uint)(data[ElementTalentOffset] & 0x0F) | ((value >> 23) & 0xF0));
                data[MovementTalentOffset] = (byte)((uint)(data[MovementTalentOffset] & 0xF9) | ((value >> 24) & 0x06));
                UpdateEffectiveSpellLevels();
            });
        }

        /// <summary>
        /// Changes the level. With <paramref name="recalculate"/> it steps one level at a time the way the game does:
        /// - each growing stat (ATK, DEF, MP, HP, luck) moves by the species curve's difference between adjacent levels,
        ///   capped at 255 (and kept at 1 or more for ATK/DEF/MP/HP, 0 for luck, when lowering); agility is never touched
        ///   (the game grows it too);
        /// - raising adds each gain to the current HP, MP, ATK and DEF too (the game lets these bytes wrap; the editor
        ///   stops at 255); lowering then caps each current value at its new maximum;
        /// - raising grows every spell whose element matches the monster's, or that has no element:
        ///   a = min(99, a+1 + (99-(a+1)) / (100-L)) at old level L; lowering takes 1 level (never below 1) from spells of
        ///   the monster's own element only;
        /// - EXP given follows its formula; EXP is set to the new level's minimum T[L-1] unless it already fits.
        /// </summary>
        public void SetLevel(int level, bool recalculate)
        {
            if (level < 1 || level > MonsterDatabase.MaxLevel) throw new ArgumentOutOfRangeException(nameof(level));
            int oldLevel = Math.Max(1, (int)Level);
            var species = recalculate ? MonsterDatabase.FindSpecies(Species) : null;
            if (species == null)
            {
                data[LevelOffset] = (byte)level;
                return;
            }

            for (int l = oldLevel; l < level; l++) RaiseOneLevel(species, l);
            for (int l = oldLevel; l > level; l--) LowerOneLevel(species, l);
            data[LevelOffset] = (byte)level;
            ExpGiven = (ushort)MonsterDatabase.ExpGivenAtLevel(species.Exp, level);
            if (!MonsterDatabase.IsExpValidForLevel(Exp, level)) Exp = MonsterDatabase.MinExpForLevel(level);

            //Effective levels, then the caps of a level loss.
            uint t = Talents;
            data[HpMaxOffset] = MaxHp;
            if (data[HpCurrentOffset] > MaxHp) data[HpCurrentOffset] = MaxHp;
            if (data[MpCurrentOffset] > MaxMp)
            {
                data[MpCurrentOffset] = MaxMp;
                data[MpCurrentFractionOffset] = 0xFF;
            }
            data[AtkShownOffset] = Math.Min(data[AtkShownOffset], Doubled(data[AtkOffset], (t & 0x08) != 0));
            data[DefShownOffset] = Math.Min(data[DefShownOffset], Doubled(data[DefOffset], (t & 0x10) != 0));
            UpdateEffectiveSpellLevels();
            RememberCurrentPools();
        }

        private void RaiseOneLevel(SpeciesInfo species, int l)
        {
            data[HpCurrentOffset] = Saturate(data[HpCurrentOffset] + Grow(HpOffset, MonsterDatabase.HpAtLevel(species.Hp, l + 1) - MonsterDatabase.HpAtLevel(species.Hp, l)));
            data[MpCurrentOffset] = Saturate(data[MpCurrentOffset] + Grow(MpOffset, MonsterDatabase.SlowStatAtLevel(species.Mp, l + 1) - MonsterDatabase.SlowStatAtLevel(species.Mp, l)));
            data[AtkShownOffset] = Saturate(data[AtkShownOffset] + Grow(AtkOffset, MonsterDatabase.StatAtLevel(species.Atk, l + 1) - MonsterDatabase.StatAtLevel(species.Atk, l)));
            data[DefShownOffset] = Saturate(data[DefShownOffset] + Grow(DefOffset, MonsterDatabase.StatAtLevel(species.Def, l + 1) - MonsterDatabase.StatAtLevel(species.Def, l)));
            Grow(LuckOffset, MonsterDatabase.SlowStatAtLevel(species.Luck, l + 1) - MonsterDatabase.SlowStatAtLevel(species.Luck, l));

            byte element = (byte)Element;
            for (int slot = 0; slot < SpellSlotCount; slot++)
            {
                byte spell = GetSpell(slot);
                if (spell == 0) continue;
                byte spellElement = (byte)MonsterDatabase.SpellElementOf(spell);
                if ((spellElement & element) == 0 && spellElement != 0) continue;
                int a = data[SpellBase(slot) + SpellLevelDelta];
                if (a >= MaxSpellLevel) continue;
                int a1 = a + 1;
                data[SpellBase(slot) + SpellLevelDelta] = (byte)Math.Min(MaxSpellLevel, a1 + (MaxSpellLevel - a1) / (100 - l));
            }
        }

        private void LowerOneLevel(SpeciesInfo species, int l)
        {
            AddDelta(HpOffset, MonsterDatabase.HpAtLevel(species.Hp, l - 1) - MonsterDatabase.HpAtLevel(species.Hp, l), 1);
            AddDelta(MpOffset, MonsterDatabase.SlowStatAtLevel(species.Mp, l - 1) - MonsterDatabase.SlowStatAtLevel(species.Mp, l), 1);
            AddDelta(AtkOffset, MonsterDatabase.StatAtLevel(species.Atk, l - 1) - MonsterDatabase.StatAtLevel(species.Atk, l), 1);
            AddDelta(DefOffset, MonsterDatabase.StatAtLevel(species.Def, l - 1) - MonsterDatabase.StatAtLevel(species.Def, l), 1);
            AddDelta(LuckOffset, MonsterDatabase.SlowStatAtLevel(species.Luck, l - 1) - MonsterDatabase.SlowStatAtLevel(species.Luck, l), 0);

            byte element = (byte)Element;
            for (int slot = 0; slot < SpellSlotCount; slot++)
            {
                byte spell = GetSpell(slot);
                if (spell == 0 || ((byte)MonsterDatabase.SpellElementOf(spell) & element) == 0) continue;
                int a = data[SpellBase(slot) + SpellLevelDelta];
                if (a >= 2) data[SpellBase(slot) + SpellLevelDelta] = (byte)(a - 1);
            }
        }

        /// <summary>Adds a level's growth to a stat (max 255) and returns the gain actually applied.</summary>
        private int Grow(int offset, int delta)
        {
            int before = data[offset];
            data[offset] = Saturate(before + delta);
            return data[offset] - before;
        }

        private static byte Saturate(int value) => (byte)Math.Min(255, value);

        private void AddDelta(int offset, int delta, int min) => data[offset] = Clamp(data[offset] + delta, min);

        /// <summary>
        /// Applies a change to the stats or talents, then updates the derived bytes: shown ATK/DEF (0x26/0x27) and max HP
        /// (0x29) are recomputed (rule holds for all 42 reference familiars). Current HP (0x28) and current MP (0x24-0x25)
        /// are not refilled, so editing a save made in the tower doesn't heal a hurt monster: a monster that was at full
        /// when the save was loaded stays at full (every town save stores full values); otherwise current is the loaded
        /// value, lowered to the new max when needed (so lowering and raising the max again doesn't heal either).
        /// </summary>
        private void ChangeStats(Action change)
        {
            change();
            uint t = Talents;
            data[AtkShownOffset] = Doubled(data[AtkOffset], (t & 0x08) != 0);
            data[DefShownOffset] = Doubled(data[DefOffset], (t & 0x10) != 0);

            byte maxHp = MaxHp, maxMp = MaxMp;
            data[HpMaxOffset] = maxHp;
            data[HpCurrentOffset] = loadedFullHp ? maxHp : Math.Min(loadedHp, maxHp);
            //MP: only the whole part is set; the fraction byte (0xFF when full) is kept.
            data[MpCurrentOffset] = loadedFullMp ? maxMp : Math.Min(loadedMp, maxMp);
        }

        private static byte Doubled(byte value, bool doubled) => (byte)Math.Min(255, doubled ? value * 2 : value);

        private static byte Clamp(int value, int min) => (byte)Math.Max(min, Math.Min(255, value));
    }
}
