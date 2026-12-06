using System;
using System.Collections.Generic;
using System.Linq;

namespace ADEdit.Core
{
    /// <summary>What the save's event flags say about one girlfriend quest (read only).</summary>
    public sealed class QuestStatus
    {
        internal QuestStatus(Quest quest, int path, HashSet<int> done, bool wooed)
        {
            Quest = quest; Path = path; this.done = done; Wooed = wooed;
            Tracked = quest.Steps.Where(s => s.Path == 0 || s.Path == path).ToList();
            Last = Tracked.LastOrDefault(IsDone);
            Next = Tracked.FirstOrDefault(s => !IsDone(s));
        }

        private readonly HashSet<int> done;
        public Quest Quest { get; }
        /// <summary>0 = no branch chosen yet, else 1 or 2.</summary>
        public int Path { get; }
        public bool Wooed { get; }
        /// <summary>The shared steps and the chosen path's, in play order (only the shared part before the branch).</summary>
        public IReadOnlyList<QuestStep> Tracked { get; }
        public QuestStep? Last { get; }
        /// <summary>First tracked step not done; null when finished (or, before the branch, when the shared part is done).</summary>
        public QuestStep? Next { get; }
        public int DoneCount => Tracked.Count(IsDone);

        /// <summary>Done = its flag is set, on the shared part or the chosen path (steps of the other path never count).</summary>
        public bool IsDone(QuestStep step)
        {
            if (step.Path != 0 && step.Path != Path) return false;
            if (step.Flag is int f) return done.Contains(f);
            //No known flag (the herb on 28F): done once the next step with a flag is.
            var later = Tracked.SkipWhile(s => s != step).Skip(1).FirstOrDefault(s => s.Flag != null);
            return later != null && done.Contains(later.Flag!.Value);
        }
    }

    public sealed partial class EditSession
    {
        /// <summary>The girl's love flag is set (she is wooed; her portrait is shown).</summary>
        public bool IsWooed(Girlfriend girl) => GetEventFlag(girl.LoveFlag);

        public QuestStatus QuestStatusOf(Quest quest)
        {
            var flags = new HashSet<int>(quest.Steps.Where(s => s.Flag != null).Select(s => s.Flag!.Value)
                .Concat(new[] { quest.Path2Flag, quest.Path1Flag, quest.HerbGivenFlag, quest.WooedFlag }).Where(GetEventFlag));
            int path = flags.Contains(quest.Path2Flag) ? 2
                : flags.Contains(quest.Path1Flag) || flags.Contains(quest.HerbGivenFlag) ? 1 : 0;
            return new QuestStatus(quest, path, flags, flags.Contains(quest.WooedFlag));
        }
    
        /// <summary>The s32 the game rebuilds from the love flags on saving.</summary>
        public const int LoveMaskOffset = 0x230;

        /// <summary>
        /// Experimental: sets the quest to the state recorded right after <paramref name="step"/> (null = not started).
        /// <paramref name="path"/> picks the branch for a step with one state per path (the herb step; 2 = path 2, else
        /// path 1). Writes every flag of <see cref="QuestEditing.Flags"/>, the portrait bit at 0x230 (set with the love
        /// flag), and the building lot: <see cref="QuestEditing.BuildingBefore"/> before the order step, the upgrade
        /// ordered at it (kept built if it already is), built after it. Going back and switching paths is allowed.
        /// </summary>
        public void SetQuestProgress(Quest quest, QuestStep? step, int path = 1)
        {
            var ed = quest.Editing ?? throw new InvalidOperationException(quest.Girl + "'s quest can't be edited.");
            var state = ed.StateFor(step?.Number ?? 0, step != null && step.Path != 0 ? step.Path : path)
                ?? throw new ArgumentException("Step " + step!.Number + " has no recorded state.", nameof(step));
            var on = new HashSet<int>(state.On);
            foreach (int f in ed.Flags) SetEventFlag(f, on.Contains(f));

            int maskByte = LoveMaskOffset + ed.PortraitMaskBit / 8;
            byte bit = (byte)(1 << (ed.PortraitMaskBit % 8));
            SetByte(maskByte, on.Contains(quest.WooedFlag) ? (byte)(GetByte(maskByte) | bit) : (byte)(GetByte(maskByte) & ~bit));

            int lot = Layout.BuildingTableOffset + ed.Lot * 2;
            int n = state.Step;
            if (n < ed.OrderStep) { SetByte(lot, ed.BuildingBefore); SetByte(lot + 1, 0); }
            else if (n == ed.OrderStep && GetByte(lot) != ed.BuildingAfter) { SetByte(lot, ed.BuildingBefore); SetByte(lot + 1, ed.BuildingAfter); }
            else { SetByte(lot, ed.BuildingAfter); SetByte(lot + 1, 0); }
        }
    }
}
