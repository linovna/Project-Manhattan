using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Runs the swaps that <see cref="CompTriggerSwap"/> decided during its tick, outside of the things' ticks.
    ///
    /// The swap despawns the parent: done from the comp's tick, the comps ticked after it (including ones other mods
    /// add to the def) would run on a despawned thing. Not saved: a pending swap is saved by its comp, which registers
    /// again when it spawns after load.
    /// </summary>
    public class TriggerSwapExecutor : MapComponent
    {
        private readonly List<CompTriggerSwap> pending = new List<CompTriggerSwap>();

        public TriggerSwapExecutor(Map map) : base(map)
        {
        }

        public void Register(CompTriggerSwap comp)
        {
            if (!pending.Contains(comp))
            {
                pending.Add(comp);
            }
        }

        public override void MapComponentTick()
        {
            if (pending.Count == 0)
            {
                return;
            }
            // Copied: a swap can change the list (its explosions forcing other reactors to melt down).
            List<CompTriggerSwap> toRun = new List<CompTriggerSwap>(pending);
            pending.Clear();
            foreach (CompTriggerSwap comp in toRun)
            {
                comp.ExecutePendingSwap();
            }
        }
    }
}
