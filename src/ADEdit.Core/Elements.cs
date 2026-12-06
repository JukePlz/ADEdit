using System;
using System.Collections.Generic;

namespace ADEdit.Core
{
    /// <summary>An element as the plugin shows it: the game's four element icons.</summary>
    public enum ShownElement
    {
        /// <summary>Unknown or none: no icon, plain text.</summary>
        None,
        Fire,
        Water,
        Wind,
        /// <summary>Three elements: HiKewne, a monster with several element bits, and Dark Wave (no element bit).</summary>
        Tri,
    }

    /// <summary>Element icons and colours shared by both plugin builds.</summary>
    public static class Elements
    {
        /// <summary>The element icon (assets/icons/ui/element_*.svg), or null for <see cref="ShownElement.None"/>.</summary>
        public static string? Icon(ShownElement element) => element switch
        {
            ShownElement.Fire => "element_fire",
            ShownElement.Water => "element_water",
            ShownElement.Wind => "element_wind",
            ShownElement.Tri => "element_tri",
            _ => null,
        };

        /// <summary>A spell's element. Spells without an element bit (Dark Wave) are shown as tri-elemental, like the game;
        /// "None" (id 0) has no icon.</summary>
        public static ShownElement OfSpell(byte spellId) => spellId == 0 ? ShownElement.None : OfSpellElement(MonsterDatabase.SpellElementOf(spellId));

        /// <summary>A spell element as shown (no element bit = tri-elemental).</summary>
        public static ShownElement OfSpellElement(SpellElement element) => OfBits((byte)element, noBits: ShownElement.Tri);

        /// <summary>A species' default element; HiKewne (species 1, no element bit) is tri-elemental.</summary>
        public static ShownElement OfSpecies(byte species) => species == 1 ? ShownElement.Tri
            : OfBits(MonsterDatabase.FindSpecies(species)?.Element ?? 0, noBits: ShownElement.None);

        /// <summary>A monster's current element (record +0x14): several bits, or HiKewne, = tri-elemental.</summary>
        public static ShownElement OfMonster(byte species, SpellElement element) => species == 1 ? ShownElement.Tri
            : OfBits((byte)element, noBits: ShownElement.None);

        private static ShownElement OfBits(byte bits, ShownElement noBits) => (bits & 7) switch
        {
            0 => noBits,
            1 => ShownElement.Fire,
            2 => ShownElement.Water,
            4 => ShownElement.Wind,
            _ => ShownElement.Tri,
        };

        /// <summary>Element text colours (RGB; darker than pure red / blue / green so they read on a light background).</summary>
        public static (byte R, byte G, byte B) Rgb(ShownElement element) => element switch
        {
            ShownElement.Fire => (196, 43, 28),
            ShownElement.Water => (0, 90, 170),
            ShownElement.Wind => (16, 124, 16),
            _ => (0, 0, 0),
        };

        /// <summary>
        /// Tri-elemental text (HiKewne's name): one colour per character, a straight mix from the fire colour through
        /// the wind colour to the water colour (red &gt; green &gt; blue), sampled at each character's
        /// centre.
        /// </summary>
        public static IReadOnlyList<(byte R, byte G, byte B)> TriGradient(int count)
        {
            var result = new (byte, byte, byte)[Math.Max(0, count)];
            var (a, b, c) = (Rgb(ShownElement.Fire), Rgb(ShownElement.Wind), Rgb(ShownElement.Water));
            for (int i = 0; i < result.Length; i++)
            {
                double t = (i + 0.5) / result.Length;
                var (from, to, u) = t < 0.5 ? (a, b, t * 2) : (b, c, t * 2 - 1);
                byte Mix(byte x, byte y) => (byte)Math.Round(x + (y - x) * u);
                result[i] = (Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B));
            }
            return result;
        }
    }
}
