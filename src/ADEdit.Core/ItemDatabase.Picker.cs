using System.Collections.Generic;
using System.Linq;

namespace ADEdit.Core
{
    /// <summary>A titled run of items inside a picker group (usually one save category).</summary>
    public sealed class ItemPickerSection
    {
        public ItemPickerSection(string title, IReadOnlyList<ItemInfo> items)
        {
            Title = title;
            Items = items;
        }

        public string Title { get; }
        public IReadOnlyList<ItemInfo> Items { get; }
    }

    /// <summary>
    /// One entry of the safe's item picker. Display only: a group gathers items from one or more save categories,
    /// each item keeps its own (category, id) in the save. Groups with more than one section show a separator per
    /// section.
    /// </summary>
    public sealed class ItemPickerGroup
    {
        public ItemPickerGroup(string name, IReadOnlyList<ItemPickerSection> sections)
        {
            Name = name;
            Sections = sections;
        }

        public string Name { get; }
        public IReadOnlyList<ItemPickerSection> Sections { get; }
        public IEnumerable<ItemInfo> Items => Sections.SelectMany(s => s.Items);
        public bool HasSeparators => Sections.Count > 1;

        public bool Contains(byte category, byte id) => Items.Any(i => i.Category == category && i.Id == id);

        public override string ToString() => Name;
    }

    public static partial class ItemDatabase
    {
        //Troll-only weapons (Sword 13-15): shown under Special & Quest, not with the other swords.
        private static bool IsTrollWeapon(ItemInfo item) => item.Category == 15 && item.Id >= 13 && item.Id <= 15;

        //Shown after the rest of their section: the HiKewne (Ultimate) egg, Egg 1, and the items not
        //obtainable in normal play (Fruit 9, shown under Special, and Sword 11).
        private static bool ShownLast(ItemInfo item) => item.Unobtainable || item.Category == 18 && item.Id == 1;

        //The items shown under a category (DisplayCategory: the two Oleems trade places), in id order.
        private static ItemPickerSection Section(byte category) =>
            new ItemPickerSection(FindCategory(category)!.Name, Categories.SelectMany(c => c.Items)
                .Where(i => DisplayCategory(i) == category && !IsTrollWeapon(i))
                .OrderBy(i => ShownLast(i) ? 1 : 0).ThenBy(i => i.Id).ToArray());

        private static ItemPickerGroup Group(string name, params ItemPickerSection[] sections) => new ItemPickerGroup(name, sections);

        //Built on first use: static initializers in different partial files run in no guaranteed order.
        private static ItemPickerGroup[]? pickerGroups;

        private static ItemPickerGroup[] BuildPickerGroups() => new[]
        {
            Group("Herbs, Fruits & Seeds", Section(1), Section(2), Section(3)),
            Group("Spell Balls", Section(4)),
            Group("Scrolls & Bells", Section(5), Section(7)),
            Group("Crystals, Sands & Coins", Section(6), Section(10), Section(14)),
            Group("Glasses & Loupes", Section(8), Section(9)),
            Group("Gifts", Section(11)),
            Group("Special & Quest", Section(12), Section(13),
                new ItemPickerSection("Troll Weapons", FindCategory(15)!.Items.Where(IsTrollWeapon).ToArray())),
            Group("Weapons & Shields", Section(15), Section(16), Section(17)),
            Group("Egg", Section(18)),
        };

        /// <summary>The safe's item picker groups, in display order. Every known item is in exactly one group.</summary>
        public static IReadOnlyList<ItemPickerGroup> PickerGroups => pickerGroups ??= BuildPickerGroups();

        /// <summary>The group the picker shows when it opens on an empty slot.</summary>
        public static ItemPickerGroup DefaultPickerGroup => PickerGroups.First(g => g.Name == "Weapons & Shields");

        /// <summary>The group holding this item, or null for an empty slot or an unknown item.</summary>
        public static ItemPickerGroup? PickerGroupFor(ItemSlot slot) =>
            slot.IsEmpty ? null : PickerGroups.FirstOrDefault(g => g.Contains(slot.Category, slot.Id));
    }
}
