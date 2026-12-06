using System.Collections.Generic;
using System.Linq;

namespace ADEdit.Core
{
    /// <summary>
    /// One step of a girlfriend quest: done when its key event flag is set. A step without a known flag counts as done
    /// once the next step of its path that has a flag is done.
    /// </summary>
    public sealed class QuestStep
    {
        public QuestStep(int number, string place, string title, int? flag, int path)
        {
            Number = number; Place = place; Title = title; Flag = flag; Path = path;
        }

        public int Number { get; }
        public string Place { get; }
        public string Title { get; }
        public int? Flag { get; }
        public int Path { get; }
    }

    /// <summary>
    /// A girlfriend quest as a list of steps. Path 0 = steps everyone plays; 1 and 2 = the two branches. Steps are listed in the order they
    /// happen; the game stores no day, and a player can let days pass between them.
    /// </summary>
    public sealed class Quest
    {
        public Quest(string girl, IReadOnlyList<QuestStep> steps, IReadOnlyDictionary<int, string> pathNames,
            int path2Flag, int path1Flag, int herbGivenFlag, int wooedFlag, QuestEditing? editing = null)
        {
            Girl = girl; Steps = steps; PathNames = pathNames; Path2Flag = path2Flag; Path1Flag = path1Flag;
            HerbGivenFlag = herbGivenFlag; WooedFlag = wooedFlag; Editing = editing;
        }

        /// <summary>How the editor sets this quest to a step (experimental), or null when it can't.</summary>
        public QuestEditing? Editing { get; }

        public string Girl { get; }
        public IReadOnlyList<QuestStep> Steps { get; }
        public IReadOnlyDictionary<int, string> PathNames { get; }
        /// <summary>Set when the branch is chosen for path 2.</summary>
        public int Path2Flag { get; }
        /// <summary>Set only on path 1 (a later step); path 1 is also the branch once the herb is given without Path2Flag.</summary>
        public int Path1Flag { get; }
        public int HerbGivenFlag { get; }
        public int WooedFlag { get; }

        public IEnumerable<QuestStep> StepsOfPath(int path) => Steps.Where(s => s.Path == path);

        /// <summary>
        /// The Events tab's Progress dropdown (experimental editing): "Not started", then every step with a recorded
        /// state in play order, shared steps first; a step with one state per path is listed once per path. Empty when
        /// the quest can't be edited.
        /// </summary>
        public IReadOnlyList<QuestProgressChoice> ProgressChoices => progressChoices ??= BuildChoices();
        private IReadOnlyList<QuestProgressChoice>? progressChoices;

        private IReadOnlyList<QuestProgressChoice> BuildChoices()
        {
            var list = new List<QuestProgressChoice>();
            if (Editing == null) return list;
            list.Add(new QuestProgressChoice("Not started", null, 0));
            foreach (var step in Steps.Where(Editing.CanSet))
            {
                var branches = step.Path != 0 ? new[] { step.Path }
                    : Editing.States.Where(st => st.Step == step.Number && st.Branch != 0).Select(st => st.Branch).DefaultIfEmpty(0);
                foreach (int b in branches)
                    list.Add(new QuestProgressChoice($"{step.Number}. {step.Title}" + (b != 0 ? $" (Path {b})" : ""), step, b));
            }
            return list;
        }

        /// <summary>The dropdown entry matching <paramref name="status"/>, or -1 when its last step has no state of its own.</summary>
        public int ProgressChoiceFor(QuestStatus status) => IndexOf(ProgressChoices, status);

        private static int IndexOf(IReadOnlyList<QuestProgressChoice> choices, QuestStatus status)
        {
            for (int i = 0; i < choices.Count; i++)
            {
                var c = choices[i];
                if (c.Step != status.Last) continue;
                if (c.Step != null && c.Step.Path == 0 && c.Path != 0 && c.Path != (status.Path == 2 ? 2 : 1)) continue;
                return i;
            }
            return -1;
        }

        /// <summary>The quest's branches (1 and 2), or none when every step is shared.</summary>
        public IReadOnlyList<int> Paths => PathNames.Keys.Where(p => p != 0).OrderBy(p => p).ToList();

        /// <summary>The Path dropdown's entry when a quest is first shown: the save's path, or the first path while the
        /// save hasn't chosen one yet (0 for a quest without branches).</summary>
        public int PathOf(QuestStatus status) => status.Path != 0 ? status.Path : Paths.FirstOrDefault();

        /// <summary>
        /// The Progress dropdown on one path (the Path dropdown picks it): "Not started", the shared steps (a step with
        /// one state per path in that path's state) and the path's own steps, labelled without "(Path N)". Path 0 (a
        /// quest without branches) = <see cref="ProgressChoices"/>.
        /// </summary>
        public IReadOnlyList<QuestProgressChoice> ProgressChoicesOn(int path)
        {
            if (path == 0) return ProgressChoices;
            if (!choicesOn.TryGetValue(path, out var list))
                choicesOn[path] = list = ProgressChoices
                    .Where(c => c.Step == null || (c.Step.Path == 0 ? c.Path == 0 || c.Path == path : c.Step.Path == path))
                    .Select(c => c.Step == null ? c : new QuestProgressChoice($"{c.Step.Number}. {c.Step.Title}", c.Step, c.Path))
                    .ToList();
            return list;
        }
        private readonly Dictionary<int, IReadOnlyList<QuestProgressChoice>> choicesOn = new Dictionary<int, IReadOnlyList<QuestProgressChoice>>();

        /// <summary>The entry of <see cref="ProgressChoicesOn"/>(<paramref name="path"/>) matching the save, or -1 (its last
        /// step has no state of its own, or it is on the other path).</summary>
        public int ProgressChoiceFor(QuestStatus status, int path) => IndexOf(ProgressChoicesOn(path), status);
    }

    /// <summary>One entry of the quest's Progress dropdown: the step to set (null = not started) and its path (0 = none).</summary>
    public sealed class QuestProgressChoice
    {
        public QuestProgressChoice(string label, QuestStep? step, int path) { Label = label; Step = step; Path = path; }
        public string Label { get; }
        public QuestStep? Step { get; }
        public int Path { get; }
        public override string ToString() => Label;
    }

    /// <summary>
    /// The event flags a quest step leaves set, recorded from RAM dumps taken right after it in normal play.
    /// Every flag of
    /// <see cref="QuestEditing.Flags"/> not listed is clear in that state.
    /// </summary>
    public sealed class QuestState
    {
        public QuestState(int step, int branch, int[] on) { Step = step; Branch = branch; On = on; }
        /// <summary>The step number; 0 = not started.</summary>
        public int Step { get; }
        /// <summary>0, or the path the state belongs to when a step has one state per path (the herb step).</summary>
        public int Branch { get; }
        public IReadOnlyList<int> On { get; }
    }

    /// <summary>
    /// What setting a quest's progress writes: every flag in <see cref="Flags"/> (set or cleared to match the step's
    /// recorded state), the portrait bit of the s32 at 0x230 (set with the love flag), and one building lot (before,
    /// ordered or built, by the step).
    /// </summary>
    public sealed class QuestEditing
    {
        public QuestEditing(int[] flags, QuestState[] states, int portraitMaskBit, int lot, byte buildingBefore,
            byte buildingAfter, int orderStep)
        {
            Flags = flags; States = states; PortraitMaskBit = portraitMaskBit; Lot = lot;
            BuildingBefore = buildingBefore; BuildingAfter = buildingAfter; OrderStep = orderStep;
        }

        public IReadOnlyList<int> Flags { get; }
        public IReadOnlyList<QuestState> States { get; }
        public int PortraitMaskBit { get; }
        public int Lot { get; }
        /// <summary>The lot's building before <see cref="OrderStep"/>; ordered upgrade at that step; built after it.</summary>
        public byte BuildingBefore { get; }
        public byte BuildingAfter { get; }
        public int OrderStep { get; }

        /// <summary>True when the step has a recorded state (some steps happen together and share the later one's).</summary>
        public bool CanSet(QuestStep step) => States.Any(s => s.Step == step.Number);

        /// <summary>The state after <paramref name="step"/> (0 = not started) on <paramref name="path"/>, or null.</summary>
        public QuestState? StateFor(int step, int path) =>
            States.FirstOrDefault(s => s.Step == step && (s.Branch == 0 || s.Branch == (path == 2 ? 2 : 1)));
    }

    /// <summary>A girlfriend and her love flag: set when she is wooed.</summary>
    public sealed class Girlfriend
    {
        public Girlfriend(string name, int loveFlag) { Name = name; LoveFlag = loveFlag; }
        public string Name { get; }
        public int LoveFlag { get; }
        /// <summary>Her portrait in assets/icons/girls (shown once she is wooed).</summary>
        public string Icon => Name.ToLowerInvariant();
        /// <summary>Her figure fully black on a grey backdrop: shown while she isn't wooed.</summary>
        public string SilhouetteIcon => Icon + "_silhouette";
        /// <summary>Her mapped quest, or null when it isn't mapped yet.</summary>
        public Quest? Quest => Quests.All.FirstOrDefault(q => q.Girl == Name);
    }

    /// <summary>Beldo's tile on the Events tab: portrait while defeated (<see cref="EditSession.BeldoDefeated"/>).</summary>
    public static class Beldo
    {
        /// <summary>His face, eyes closed, over a red X (assets/icons/girls/beldo.svg), like the save screen's icon.</summary>
        public const string Icon = "beldo";
        /// <summary>Not defeated yet: the figure filled black, no X.</summary>
        public const string SilhouetteIcon = "beldo_silhouette";
    }

    public static class Girlfriends
    {
        /// <summary>
        /// The seven girls in the memory card save screen's order (its icon row = the bits of the s32 at 0x230, which the
        /// game fills on saving from these love flags and Beldo's flag). The flags are
        /// read, not the mask.
        /// </summary>
        public static readonly IReadOnlyList<Girlfriend> All = new[]
        {
            new Girlfriend("Nico", 5230), new Girlfriend("Selfi", 5234), new Girlfriend("Fur", 5232), new Girlfriend("Patty", 5242),
            new Girlfriend("Vivian", 5238), new Girlfriend("Mia", 5236), new Girlfriend("Cherrl", 5240),
        };
    }

    public static class Quests
    {
        public static readonly Quest Cherrl = new Quest("Cherrl", new[]
        {
            new QuestStep(1, "Clinic", "Meet Hush at the clinic", 4001, 0),
            new QuestStep(2, "Clinic", "Donate 4000 G to Hush", 4008, 0),
            new QuestStep(3, "Her house", "Chappy falls from the window", 4029, 0),
            new QuestStep(4, "Her house", "Become her friend", 4047, 0),
            new QuestStep(5, "Her house", "Cherrl home alone", 4060, 0),
            new QuestStep(6, "Her house", "Her mother leaves", 4031, 0),
            new QuestStep(7, "Hospital", "Walk to the hospital", 4032, 0),
            new QuestStep(8, "Her house", "Re-enter and talk", 4035, 0),
            new QuestStep(9, "Tower", "Find the Healing Herb on 28F", null, 0),
            new QuestStep(10, "Clinic", "Give the herb to Hush", 4013, 0),
            new QuestStep(11, "Hospital", "Visit Cherrl", 4015, 1),
            new QuestStep(12, "Hospital", "Talk to her twice", 4018, 1),
            new QuestStep(13, "Her house", "She wants to be a nurse", 4605, 1),
            new QuestStep(14, "Hospital", "Cherrl the nurse", 4071, 1),
            new QuestStep(15, "Hospital", "She walks in", 4072, 1),
            new QuestStep(16, "Hospital", "Wooed at the hospital", 5240, 1),
            new QuestStep(17, "Hospital", "Visit her", 4015, 2),
            new QuestStep(18, "Hospital", "Talk to her twice", 4018, 2),
            new QuestStep(19, "Her house", "\"Super model\"", 4037, 2),
            new QuestStep(20, "Her house", "\"Thanks!\"", 4038, 2),
            new QuestStep(21, "Her house", "The dolls appear", 4053, 2),
            new QuestStep(22, "Her house", "Wooed at home", 5240, 2),
        }, new Dictionary<int, string> { [0] = "Everyone", [1] = "Path 1: the nurse", [2] = "Path 2: at her house" },
        path2Flag: 4017, path1Flag: 4605, herbGivenFlag: 4013, wooedFlag: 5240, editing: CherrlEditing());

        private static int[] F(string list) => list.Split(',').Select(int.Parse).ToArray();

        /// <summary>
        /// Cherrl's recorded states. Steps 3 and 4 happen with 5 (one state), the herb on 28F (9) sets no known flag,
        /// so neither has a state of its own. Not in the set: the scenes' "top" flags (visited today) and flag 3049
        /// (scene 48, set from step 6, not identified).
        /// </summary>
        private static QuestEditing CherrlEditing()
        {
            string s8 = "1616,2002,2003,2008,2009,2011,4001,4003,4006,4008,4011,4012,4021,4022,4028,4029,4031,4032,4034,4035,4043,4047,4058,4059,4060,4061,4062,4070,5219,5220,5239";
            string s18 = "1616,1659,1660,1661,1662,1665,2003,2008,2009,2010,4001,4003,4006,4008,4011,4012,4013,4015,4016,4017,4018,4021,4022,4028,4029,4031,4032,4034,4035,4047,4051,4058,4059,4060,4061,4062,4066,4067,4068,4070,5219,5220,5239";
            var states = new[]
            {
                new QuestState(0, 0, new int[0]),
                new QuestState(1, 0, F("1616,4001,4003")),
                new QuestState(2, 0, F("1616,4001,4003,4006,4008")),
                new QuestState(5, 0, F("1616,2003,2008,2011,4001,4003,4006,4008,4028,4029,4043,4047,4058,4059,4060,4062,4070,5219,5220,5239")),
                new QuestState(6, 0, F("1616,2003,2008,2009,4001,4003,4006,4008,4028,4029,4031,4047,4058,4059,4060,4061,4062,4070,5219,5220,5239")),
                new QuestState(7, 0, F("1616,2002,2003,2008,2009,2011,4001,4003,4006,4008,4011,4012,4021,4022,4028,4029,4031,4032,4034,4043,4047,4058,4059,4060,4061,4062,4070,5219,5220,5239")),
                new QuestState(8, 0, F(s8)),
                new QuestState(10, 1, F(s8 + ",1659,1665,4013")),
                new QuestState(10, 2, F(s8 + ",1659,1665,4013,4017")),
                new QuestState(11, 0, F("1616,1659,1660,1665,2002,2003,2008,2009,2011,4001,4003,4006,4008,4011,4012,4013,4015,4021,4022,4028,4029,4031,4032,4034,4035,4043,4047,4058,4059,4060,4061,4062,4066,4070,5219,5220,5239")),
                new QuestState(12, 0, F("1616,1658,1659,1660,1661,1665,2002,2003,2008,2009,2011,4001,4003,4006,4008,4011,4012,4013,4015,4016,4018,4021,4022,4023,4028,4029,4031,4032,4034,4035,4043,4047,4058,4059,4060,4061,4062,4066,4070,5219,5220,5239")),
                new QuestState(13, 0, F("1616,1658,1659,1660,1661,1665,2003,2008,2009,2010,2011,4001,4003,4006,4008,4011,4012,4013,4015,4016,4018,4021,4022,4023,4028,4029,4031,4032,4034,4035,4043,4047,4058,4059,4060,4061,4062,4066,4067,4070,4605,5219,5220,5239")),
                new QuestState(14, 0, F("1616,1659,1660,1661,1662,1664,1665,2003,2008,2009,2010,2011,4001,4003,4006,4008,4011,4012,4013,4015,4016,4018,4019,4021,4022,4028,4029,4031,4032,4034,4035,4043,4047,4056,4058,4059,4060,4061,4062,4066,4067,4068,4070,4071,4605,5219,5220,5239")),
                new QuestState(15, 0, F("1616,1659,1660,1661,1662,1663,1664,1665,2003,2008,2009,2010,2011,4001,4003,4006,4008,4011,4012,4013,4015,4016,4018,4019,4020,4021,4022,4028,4029,4031,4032,4034,4035,4043,4047,4056,4058,4059,4060,4061,4062,4064,4066,4067,4068,4070,4071,4072,4605,5219,5220,5239")),
                new QuestState(16, 0, F("1616,1658,1659,1660,1661,1662,1663,1664,1665,2003,2008,2009,2010,2011,4001,4003,4006,4008,4011,4012,4013,4015,4016,4018,4019,4020,4021,4022,4028,4029,4031,4032,4034,4035,4043,4047,4056,4057,4058,4059,4060,4061,4062,4064,4066,4067,4068,4070,4071,4072,4605,5219,5220,5239,5240")),
                new QuestState(17, 0, F("1616,1659,1660,1665,2002,2003,2008,2009,2011,4001,4003,4006,4008,4011,4012,4013,4015,4017,4021,4022,4028,4029,4031,4032,4034,4035,4043,4047,4058,4059,4060,4061,4062,4066,4070,5219,5220,5239")),
                new QuestState(18, 0, F(s18)),
                new QuestState(19, 0, F(s18 + ",2011,4037,4043")),
                new QuestState(20, 0, F(s18 + ",2011,4037,4043,2004,4038")),
                new QuestState(21, 0, F("1616,1659,1660,1661,1662,1665,2003,2004,2005,2008,2009,2010,2011,2012,4001,4003,4006,4008,4011,4012,4013,4015,4016,4017,4018,4021,4022,4028,4029,4031,4032,4034,4035,4037,4038,4047,4051,4053,4058,4059,4060,4061,4062,4066,4067,4068,4070,4804,5219,5220,5239")),
                new QuestState(22, 0, F("1616,1659,1660,1661,1662,1665,2002,2003,2004,2005,2006,2008,2009,2010,2011,4001,4003,4006,4008,4011,4012,4013,4015,4016,4017,4018,4021,4022,4028,4029,4031,4032,4034,4035,4037,4038,4047,4051,4053,4054,4058,4059,4060,4061,4062,4066,4067,4068,4070,4804,4805,5219,5220,5239,5240")),
            };
            var flags = states.SelectMany(st => st.On).Distinct().OrderBy(f => f).ToArray();
            return new QuestEditing(flags, states, portraitMaskBit: 6, lot: 17, buildingBefore: 0x0F, buildingAfter: 0x10, orderStep: 2);
        }

        public static readonly IReadOnlyList<Quest> All = new[] { Cherrl };
    }
}
