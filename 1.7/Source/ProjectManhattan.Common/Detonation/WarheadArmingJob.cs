using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectManhattan
{
    /// <summary>
    /// Sends a colonist to arm / disarm ammunition designated through <see cref="CompDetonateOnHealthThreshold"/>'s toggle,
    /// the same way vanilla's WorkGiver_Flick handles switches.
    /// It is a non-scanner work giver on purpose: scanners skip forbidden things, and an armed warhead is forbidden
    /// (to keep haulers away) but must stay reachable to be disarmed.
    /// </summary>
    public class WorkGiver_ToggleWarheadArming : WorkGiver
    {
        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            return !pawn.Map.designationManager.AnySpawnedDesignationOfDef(PM_DefOf.PM_ArmingToggle);
        }

        public override Job NonScanJob(Pawn pawn)
        {
            Thing best = null;
            float bestDistance = float.MaxValue;
            foreach (Designation designation in pawn.Map.designationManager.SpawnedDesignationsOfDef(PM_DefOf.PM_ArmingToggle))
            {
                Thing thing = designation.target.Thing;
                if (thing == null || !thing.Spawned)
                {
                    continue;
                }
                float distance = (thing.Position - pawn.Position).LengthHorizontalSquared;
                if (distance >= bestDistance
                    || !(thing.TryGetComp<CompDetonateOnHealthThreshold>()?.WantsToggle ?? false)
                    || !pawn.CanReserveAndReach(thing, PathEndMode.Touch, pawn.NormalMaxDanger()))
                {
                    continue;
                }
                best = thing;
                bestDistance = distance;
            }
            return best == null ? null : JobMaker.MakeJob(PM_DefOf.PM_ToggleWarheadArming, best);
        }
    }

    /// <summary>Walks to the ammunition, works on it for a moment, then applies the requested armed state.</summary>
    public class JobDriver_ToggleWarheadArming : JobDriver
    {
        private const int WorkTicks = 60;

        private CompDetonateOnHealthThreshold Comp => job.targetA.Thing?.TryGetComp<CompDetonateOnHealthThreshold>();

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        public override string GetReport()
        {
            CompDetonateOnHealthThreshold comp = Comp;
            if (comp == null)
            {
                return base.GetReport();
            }
            string key = comp.Armed ? "ProjectManhattan.DisarmingWarheadReport" : "ProjectManhattan.ArmingWarheadReport";
            return key.Translate(job.targetA.Thing.LabelShort);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            // Order cancelled by the player (or already applied) in the meantime
            this.FailOn(() => !(Comp?.WantsToggle ?? false));

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(WorkTicks, TargetIndex.A)
                .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                .WithProgressBarToilDelay(TargetIndex.A);

            Toil toggle = ToilMaker.MakeToil("ToggleWarheadArming");
            toggle.initAction = () => Comp?.DoToggle(pawn);
            toggle.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return toggle;
        }
    }
}
