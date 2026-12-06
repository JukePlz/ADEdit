using System;
using System.Collections.Generic;

namespace ADEdit.Core
{
    /// <summary>Base value and growth rate of one stat for a species.</summary>
    public readonly struct StatGrowth
    {
        public StatGrowth(int baseValue, int growth)
        {
            Base = baseValue;
            Growth = growth;
        }

        public int Base { get; }
        public int Growth { get; }

        public static implicit operator StatGrowth((int baseValue, int growth) t) => new StatGrowth(t.baseValue, t.growth);
    }

    /// <summary>One hut species (1-45).</summary>
    public sealed class SpeciesInfo
    {
        public SpeciesInfo(byte id, string name, StatGrowth atk, StatGrowth def, StatGrowth agility, StatGrowth luck,
            StatGrowth mp, StatGrowth hp, StatGrowth exp, byte spell, byte element, bool pushable, bool liftable,
            bool flying, uint talents, byte evolvesInto)
        {
            Id = id;
            Name = name;
            Atk = atk;
            Def = def;
            Agility = agility;
            Luck = luck;
            Mp = mp;
            Hp = hp;
            Exp = exp;
            NativeSpell = spell;
            Element = element;
            Pushable = pushable;
            Liftable = liftable;
            Flying = flying;
            Talents = talents;
            EvolvesInto = evolvesInto;
        }

        public byte Id { get; }
        public string Name { get; }
        public StatGrowth Atk { get; }
        public StatGrowth Def { get; }
        public StatGrowth Agility { get; }
        public StatGrowth Luck { get; }
        public StatGrowth Mp { get; }
        public StatGrowth Hp { get; }
        public StatGrowth Exp { get; }
        public byte NativeSpell { get; }
        public byte Element { get; }
        public bool Pushable { get; }
        public bool Liftable { get; }
        public bool Flying { get; }
        public uint Talents { get; }
        /// <summary>Species this one evolves into, or 0.</summary>
        public byte EvolvesInto { get; }

        public override string ToString() => Name;
    }

    /// <summary>Element bits, as stored in record +0x14 bits 0-2 (1 Fire, 2 Water, 4 Wind).</summary>
    public enum SpellElement : byte
    {
        None = 0,
        Fire = 1,
        Water = 2,
        Wind = 4,
    }

    public sealed class TalentInfo
    {
        public TalentInfo(uint bit, string name)
        {
            Bit = bit;
            Name = name;
        }

        public uint Bit { get; }
        public string Name { get; }

        public override string ToString() => Name;
    }

    /// <summary>Monster tables and the level formulas.</summary>
    public static partial class MonsterDatabase
    {
        public const byte KewneSpecies = 2;
        public const int MaxLevel = 99;

        public static IReadOnlyList<SpeciesInfo> Species => speciesTable;
        public static IReadOnlyList<TalentInfo> Talents => talentTable;
        public static int SpellCount => spellNames.Length;

        public static SpeciesInfo? FindSpecies(byte id) => id >= 1 && id <= speciesTable.Length ? speciesTable[id - 1] : null;

        /// <summary>Element of a spell; None for unknown ids.</summary>
        public static SpellElement SpellElementOf(byte id) => id < spellElements.Length ? spellElements[id] : SpellElement.None;

        /// <summary>
        /// Spells the editor never offers. Acid Rain (0x31) as a monster spell is bugged in NTSC-U and often crashes
        /// the game; the Acid Rain ball item is unaffected. A monster that already has one keeps it untouched.
        /// </summary>
        public static readonly IReadOnlyDictionary<byte, string> UnselectableSpells = new Dictionary<byte, string>
        {
            [0x31] = "bugged in NTSC-U, often crashes the game",
        };

        public static bool IsSpellSelectable(byte id) => !UnselectableSpells.ContainsKey(id);

        public static string SpellName(byte id) => id < spellNames.Length ? spellNames[id] : $"Unknown spell ({id})";

        public static string SpeciesName(byte id) => FindSpecies(id)?.Name ?? $"Unknown species ({id})";

        /// <summary>ATK, DEF and agility at a level: base + floor(base * growth * (level - 1) / 64), max 255.</summary>
        public static int StatAtLevel(StatGrowth s, int level) => Scaled(s, level, 64);

        /// <summary>MP and luck at a level: same as <see cref="StatAtLevel"/> with a divisor of 1024.</summary>
        public static int SlowStatAtLevel(StatGrowth s, int level) => Scaled(s, level, 1024);

        /// <summary>HP at a level (a close approximation of the game's formula), max 255.</summary>
        public static int HpAtLevel(StatGrowth s, int level)
        {
            int n = level - 1;
            long value = s.Base + (long)s.Growth * n / 16 + (long)Math.Floor(2896.0 * s.Growth * Math.Sqrt((double)s.Growth * n) / 32768);
            return (int)Math.Min(value, 255);
        }

        /// <summary>
        /// Cumulative EXP thresholds, built like the game builds them:
        /// T[0] = 0, T[i] = T[i-1] + floor((i+3)^3 / 8)
        /// + 32 * max(i-20, 0)^2. A monster of level L levels up once its EXP reaches T[L], so EXP for level L is
        /// in [T[L-1], T[L]).
        /// </summary>
        public static IReadOnlyList<int> LevelThresholds { get; } = BuildThresholds();

        /// <summary>Lowest EXP of a monster at this level (what the game's level-up item sets): T[level-1].</summary>
        public static int MinExpForLevel(int level) => LevelThresholds[Math.Max(1, Math.Min(MaxLevel, level)) - 1];

        /// <summary>True when the EXP total is valid for the level (level 99 has no upper bound).</summary>
        public static bool IsExpValidForLevel(int exp, int level) =>
            exp >= MinExpForLevel(level) && (level >= MaxLevel || exp < LevelThresholds[level]);

        private static int[] BuildThresholds()
        {
            var t = new int[100];
            for (int i = 1; i < t.Length; i++)
                t[i] = t[i - 1] + (i + 3) * (i + 3) * (i + 3) / 8 + 32 * Math.Max(i - 20, 0) * Math.Max(i - 20, 0);
            return t;
        }

        /// <summary>EXP given when defeated: base * level + floor((level-1)^2 * (base + growth * (level-1)) / 512), max 65535.</summary>
        public static int ExpGivenAtLevel(StatGrowth s, int level)
        {
            long x = level - 1;
            long value = (long)s.Base * level + x * x * (s.Base + (long)s.Growth * x) / 512;
            return (int)Math.Min(value, 65535);
        }

        private static int Scaled(StatGrowth s, int level, int divisor)
        {
            long value = s.Base + (long)s.Base * s.Growth * (level - 1) / divisor;
            return (int)Math.Min(value, 255);
        }
    }
}
