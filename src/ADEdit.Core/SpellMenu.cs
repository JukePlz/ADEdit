using System;
using System.Collections.Generic;
using System.Linq;

namespace ADEdit.Core
{
    /// <summary>One row of the spell picker: either a section header or a selectable spell.</summary>
    public sealed class SpellMenuEntry
    {
        private SpellMenuEntry(bool isHeader, byte spellId, string text, SpellElement element)
        {
            IsHeader = isHeader;
            SpellId = spellId;
            Text = text;
            Element = element;
        }

        public bool IsHeader { get; }
        /// <summary>False for headers and for spells the editor doesn't offer (shown greyed, can't be picked).</summary>
        public bool IsSelectable => !IsHeader && MonsterDatabase.IsSpellSelectable(SpellId);
        /// <summary>Spell id (only meaningful when <see cref="IsHeader"/> is false).</summary>
        public byte SpellId { get; }
        /// <summary>Header caption, or the spell name.</summary>
        public string Text { get; }
        public SpellElement Element { get; }

        /// <summary>The element icon shown in front of the spell (tri-elemental for Dark Wave), or null for headers and "None".</summary>
        public string? Icon => IsHeader ? null : Elements.Icon(Elements.OfSpell(SpellId));

        public override string ToString() => Text;

        internal static SpellMenuEntry Header(string text, SpellElement element) => new SpellMenuEntry(true, 0, text, element);
        internal static SpellMenuEntry Spell(byte id, string text) => new SpellMenuEntry(false, id, text, MonsterDatabase.SpellElementOf(id));
    }

    /// <summary>
    /// The spell picker's rows: "None" first, then one section per element (Fire, Water, Wind, Tri-elemental = no element bit), each
    /// sorted alphabetically. Spells that share a name (the three Dark Waves) get their id appended.
    /// Spells in <see cref="MonsterDatabase.UnselectableSpells"/> (Acid Rain) are left out of the element sections
    /// and listed last under "Not offered", as rows that can't be picked, so a monster that already has one shows it.
    /// </summary>
    public static class SpellMenu
    {
        private static IReadOnlyList<SpellMenuEntry>? entries;

        public static IReadOnlyList<SpellMenuEntry> Entries => entries ??= Build();

        /// <summary>Row index of a spell id, or -1 when the id isn't in the table.</summary>
        public static int IndexOf(byte spellId)
        {
            var list = Entries;
            for (int i = 0; i < list.Count; i++)
                if (!list[i].IsHeader && list[i].SpellId == spellId) return i;
            return -1;
        }

        public const string NotOfferedSection = "Not offered";

        public static string SectionName(SpellElement element) => element switch
        {
            SpellElement.Fire => "Fire",
            SpellElement.Water => "Water",
            SpellElement.Wind => "Wind",
            _ => "Tri-elemental",   //Dark Wave: no element bit; the game shows the three-element icon
        };

        private static IReadOnlyList<SpellMenuEntry> Build()
        {
            var all = Enumerable.Range(1, MonsterDatabase.SpellCount - 1).Select(i => (byte)i).ToList();
            var ids = all.Where(MonsterDatabase.IsSpellSelectable).ToList();
            var duplicateNames = new HashSet<string>(all.GroupBy(MonsterDatabase.SpellName).Where(g => g.Count() > 1).Select(g => g.Key));
            string Label(byte id) => duplicateNames.Contains(MonsterDatabase.SpellName(id))
                ? $"{MonsterDatabase.SpellName(id)} ({id})"
                : MonsterDatabase.SpellName(id);

            var list = new List<SpellMenuEntry> { SpellMenuEntry.Spell(0, MonsterDatabase.SpellName(0)) };
            foreach (var element in new[] { SpellElement.Fire, SpellElement.Water, SpellElement.Wind, SpellElement.None })
            {
                var section = ids.Where(id => MonsterDatabase.SpellElementOf(id) == element)
                                 .OrderBy(Label, StringComparer.OrdinalIgnoreCase)
                                 .ToList();
                if (section.Count == 0) continue;
                list.Add(SpellMenuEntry.Header(SectionName(element), element));
                list.AddRange(section.Select(id => SpellMenuEntry.Spell(id, Label(id))));
            }
            var notOffered = all.Where(id => !MonsterDatabase.IsSpellSelectable(id)).OrderBy(Label, StringComparer.OrdinalIgnoreCase).ToList();
            if (notOffered.Count > 0)
            {
                list.Add(SpellMenuEntry.Header(NotOfferedSection, SpellElement.None));
                list.AddRange(notOffered.Select(id => SpellMenuEntry.Spell(id, Label(id))));
            }
            return list;
        }
    }
}
