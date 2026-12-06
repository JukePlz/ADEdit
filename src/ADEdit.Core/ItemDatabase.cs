using System;
using System.Collections.Generic;

namespace ADEdit.Core
{
    /// <summary>A known item: (category, id) pair as stored in the save, plus its display name.</summary>
    public sealed class ItemInfo
    {
        public ItemInfo(byte category, byte id, string name, string? subtext = null, bool unobtainable = false)
        {
            Category = category;
            Id = id;
            Name = name;
            Subtext = subtext;
            Unobtainable = unobtainable;
        }

        public byte Category { get; }
        public byte Id { get; }
        public string Name { get; }
        /// <summary>Small second line under the name on the item picker's button (display only), or null.</summary>
        public string? Subtext { get; }
        /// <summary>
        /// Not obtainable in normal play: shown last in its
        /// picker section with a subtle highlight (display only).
        /// </summary>
        public bool Unobtainable { get; }

        public override string ToString() => Name;
    }

    /// <summary>A group of items sharing the same category byte.</summary>
    public sealed class ItemCategory
    {
        public ItemCategory(byte id, string name, IReadOnlyList<ItemInfo> items)
        {
            Id = id;
            Name = name;
            Items = items;
        }

        public byte Id { get; }
        public string Name { get; }
        public IReadOnlyList<ItemInfo> Items { get; }

        /// <summary>What byte 2 of the item entry means for this category.</summary>
        public ItemValueKind ValueKind => ItemDatabase.ValueKindFor(Id);

        public override string ToString() => Name;
    }

    /// <summary>Meaning of an item's byte 2 (a signed byte in the game; see <see cref="ItemDatabase.ValueOf"/>).</summary>
    public enum ItemValueKind
    {
        /// <summary>Unused; always 0 in observed saves.</summary>
        None,
        /// <summary>Equipment bonus, signed (rust traps lower it below 0), shown in game as "+N" / "-N" and only when not 0
        /// (swords, wands, shields).</summary>
        Bonus,
        /// <summary>Remaining uses (spell balls), shown in game as "(N)", also when 0.</summary>
        Uses,
        /// <summary>Gold a coin is worth (coins): byte 2 with the multiplier in flag bits 0x1F, see
        /// <see cref="ItemDatabase.CoinGold"/>. Edited in gold, 1..<see cref="ItemDatabase.MaxCoinGold"/>.</summary>
        Gold,
    }

    /// <summary>Every item known to the editor. Entries come from ItemDatabase.Data.cs.</summary>
    public static partial class ItemDatabase
    {
        private static Dictionary<int, ItemInfo>? lookup;

        public static IReadOnlyList<ItemCategory> Categories => categoryTable;

        /// <summary>Highest value the editor allows for byte 2.</summary>
        public const int MaxItemValue = 99;

        /// <summary>Lowest equipment bonus the editor allows (the byte is signed; uses never go below 0).</summary>
        public const int MinBonus = -99;

        /// <summary>Most gold a coin can be worth: 127 (byte 2) x 10 x 31 (flag bits 0x1F).</summary>
        public const int MaxCoinGold = 127 * 10 * 31;

        /// <summary>Lowest value the editor allows for a value kind.</summary>
        public static int MinValueFor(ItemValueKind kind) =>
            kind == ItemValueKind.Bonus ? MinBonus : kind == ItemValueKind.Gold ? 1 : 0;

        /// <summary>Highest value the editor allows for a value kind.</summary>
        public static int MaxValueFor(ItemValueKind kind) => kind == ItemValueKind.Gold ? MaxCoinGold : MaxItemValue;

        /// <summary>The value as the game reads it for this slot's kind: signed for equipment bonuses, gold for coins.</summary>
        public static int ValueOf(ItemSlot slot) => ValueKindFor(slot.Category) switch
        {
            ItemValueKind.Bonus => (sbyte)slot.Quality,
            ItemValueKind.Gold => CoinGold(slot),
            _ => slot.Quality,
        };

        /// <summary>
        /// The slot with a new value. Bonus and uses must be in range (<see cref="MinValueFor"/> / <see cref="MaxValueFor"/>).
        /// Coins take gold: capped to 1..<see cref="MaxCoinGold"/> and stored as the nearest amount the game can hold
        /// (<see cref="EncodeCoinGold"/>); flag bits other than 0x1F are kept.
        /// </summary>
        public static ItemSlot WithValue(ItemSlot slot, int value)
        {
            var kind = ValueKindFor(slot.Category);
            if (slot.IsEmpty || kind == ItemValueKind.None) throw new InvalidOperationException("This item has no editable value.");
            if (kind == ItemValueKind.Gold)
            {
                var (amount, multiplier) = EncodeCoinGold(value);
                return new ItemSlot(slot.Id, slot.Category, amount, (byte)(slot.Flags & ~0x1F | multiplier));
            }
            if (value < MinValueFor(kind) || value > MaxValueFor(kind)) throw new ArgumentOutOfRangeException(nameof(value));
            return slot.WithQuality(unchecked((byte)value));
        }

        /// <summary>
        /// Byte 2 and the flag bits 0x1F for a coin worth <paramref name="gold"/> (capped to 1..<see cref="MaxCoinGold"/>):
        /// up to 127 G the gold itself with no multiplier (as the game stores copper and silver coins); above, amount a
        /// (1..127) and multiplier m (1..31) with 10 x a x m nearest to the gold, the smallest m on a tie (the game's own
        /// gold coins use m = 1). Gold that no pair gives exactly (not a multiple of 10, or e.g. 1,310) is rounded.
        /// </summary>
        public static (byte Amount, byte Multiplier) EncodeCoinGold(int gold)
        {
            gold = Math.Min(Math.Max(gold, 1), MaxCoinGold);
            if (gold <= 127) return ((byte)gold, 0);
            int bestAmount = 0, bestMultiplier = 0, bestError = int.MaxValue;
            for (int m = 1; m <= 31; m++)
            {
                int a = Math.Min(Math.Max((int)Math.Round(gold / (10.0 * m), MidpointRounding.AwayFromZero), 1), 127);
                int error = Math.Abs(10 * a * m - gold);
                if (error < bestError) { bestError = error; bestAmount = a; bestMultiplier = m; }
            }
            return ((byte)bestAmount, (byte)bestMultiplier);
        }

        /// <summary>Gold a coin picked in the editor is worth: Copper 150, Silver 300, Gold 600 (others 0).</summary>
        public static int DefaultCoinGold(byte id) => id switch { 1 => 150, 2 => 300, 3 => 600, _ => 0 };

        /// <summary>A freshly picked item: value and flags 0, except coins, which get <see cref="DefaultCoinGold"/>.</summary>
        public static ItemSlot NewSlot(ItemInfo item)
        {
            var slot = new ItemSlot(item.Id, item.Category, 0, 0);
            int gold = item.Category == CoinCategory ? DefaultCoinGold(item.Id) : 0;
            return gold > 0 ? WithValue(slot, gold) : slot;
        }

        /// <summary>Category of coins. A coin's byte 2 is its gold value, multiplied by 10 x (flags and 0x1F) when those
        /// bits aren't 0 (tower gold coins carry 1 there).</summary>
        public const byte CoinCategory = 14;

        /// <summary>Gold a coin is worth when picked up.</summary>
        public static int CoinGold(ItemSlot slot)
        {
            int multiplier = slot.Flags & 0x1F;
            int value = (sbyte)slot.Quality;
            return multiplier != 0 ? value * 10 * multiplier : value;
        }

        //Categories that have a value byte.
        public static ItemValueKind ValueKindFor(byte category)
        {
            switch (category)
            {
                case 4: return ItemValueKind.Uses;    //Spell Balls
                case 15: return ItemValueKind.Bonus;  //Swords
                case 16: return ItemValueKind.Bonus;  //Wands: weapons, "+N" like swords
                case 17: return ItemValueKind.Bonus;  //Shields
                case CoinCategory: return ItemValueKind.Gold;
                default: return ItemValueKind.None;
            }
        }

        /// <summary>Only equippable items (wands, swords, shields) can be cursed.</summary>
        public static bool CanBeCursed(byte category) => category == 15 || category == 16 || category == 17;

        public static ItemCategory? FindCategory(byte category)
        {
            foreach (var cat in categoryTable)
                if (cat.Id == category) return cat;
            return null;
        }

        /// <summary>Returns the known item for this (category, id), or null if it isn't in the table.</summary>
        /// <summary>Whether a slot holds an item not obtainable in normal play (highlighted in the slot lists, display only).</summary>
        public static bool IsUnobtainable(ItemSlot slot) => !slot.IsEmpty && Find(slot.Category, slot.Id)?.Unobtainable == true;

        public static ItemInfo? Find(byte category, byte id)
        {
            if (lookup == null)
            {
                var map = new Dictionary<int, ItemInfo>();
                foreach (var cat in categoryTable)
                    foreach (var item in cat.Items)
                        map[Key(item.Category, item.Id)] = item;
                lookup = map;
            }

            return lookup.TryGetValue(Key(category, id), out var found) ? found : null;
        }

        /// <summary>
        /// Human readable description of whatever is stored in a slot, e.g. "Spell Balls: Blaze (7)". Item names are the
        /// game's short names without the category word, so the category is shown in front.
        /// </summary>
        /// <param name="flagWords">False: leave out " [cursed]" / " [unidentified]" (the slot lists show icons for them,
        /// <see cref="IsCursed"/> / <see cref="IsUnidentified"/>); unknown flag bits are always written out.</param>
        public static string Describe(ItemSlot slot, bool flagWords = true)
        {
            if (slot.IsEmpty) return "(empty)";
            var item = Find(slot.Category, slot.Id);
            string text = item != null
                ? FindCategory(DisplayCategory(slot.Category, slot.Id))!.Name + ": " + item.Name
                : $"Unknown item (category {slot.Category}, id {slot.Id})";

            switch (ValueKindFor(slot.Category))
            {
                case ItemValueKind.Bonus:   //like the game: a sign, no "+0"
                    int bonus = ValueOf(slot);
                    if (bonus != 0) text += (bonus > 0 ? " +" : " -") + Math.Abs(bonus);
                    break;
                case ItemValueKind.Uses: text += " (" + slot.Quality + ")"; break;
                case ItemValueKind.Gold: text += $" ({CoinGold(slot)} G)"; break;
                default:
                    if (slot.Quality != 0) text += $" [byte2={slot.Quality}]";
                    break;
            }

            if (flagWords && IsCursed(slot)) text += " [cursed]";
            if (flagWords && IsUnidentified(slot)) text += " [unidentified]";
            int knownFlags = ItemFlags.KnownMask | (slot.Category == CoinCategory ? 0x1F : 0);
            if ((slot.Flags & ~knownFlags & 0xFF) != 0) text += $" [flags=0x{slot.Flags:X2}]";
            return text;
        }

        /// <summary>
        /// The category an item is shown under, in the picker and in the slot text (display only; the save keeps the
        /// item's own category). The tower's Oleem (Special 9, light purple) is shown with the
        /// fruits, the unused Oleem (Fruit 9, red) with the special items, and Herb 8 "Healing" (Cherrl's quest herb)
        /// with the quest items. Every other item: its own category.
        /// </summary>
        private static readonly Dictionary<int, byte> displayCategories = new Dictionary<int, byte>
        {
            [Key(12, 9)] = 2,    //Oleem (the tower's) -> Fruits
            [Key(2, 9)] = 12,    //Oleem (unused) -> Special
            [Key(1, 8)] = 13,    //Healing -> Quest
        };

        public static byte DisplayCategory(byte category, byte id) =>
            displayCategories.TryGetValue(Key(category, id), out var shown) ? shown : category;

        public static byte DisplayCategory(ItemInfo item) => DisplayCategory(item.Category, item.Id);

        /// <summary>Flag 0x40 on an item (not on a monster entry, whose low flag bits are its carried slot).</summary>
        public static bool IsCursed(ItemSlot slot) => !slot.IsEmpty && slot.Category != 0x13 && (slot.Flags & ItemFlags.Cursed) != 0;

        /// <summary>Flag 0x80 on an item (not on a monster entry).</summary>
        public static bool IsUnidentified(ItemSlot slot) => !slot.IsEmpty && slot.Category != 0x13 && (slot.Flags & ItemFlags.Unidentified) != 0;

        private static int Key(byte category, byte id) => (category << 8) | id;
    }
}
