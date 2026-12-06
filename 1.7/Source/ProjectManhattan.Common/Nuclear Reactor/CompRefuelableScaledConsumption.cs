using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Refuelable burning several units of fuel at once (e.g. fuel rods), each at the def's rate:
    /// as many as the player's target fuel level, limited by the units loaded (a started unit counts), at least one while fueled.
    /// <see cref="CompPowerPlantNuclear"/> and <see cref="CompNuclearReactorCore"/> scale with <see cref="ActiveUnits"/>.
    ///
    /// Early refueling: vanilla requests fuel only once a whole unit is missing (CompRefuelable.IsFull, not overridable),
    /// i.e. when a unit runs out, leaving the building short of one unit until a pawn arrives. So the vanilla target fuel level
    /// is kept at the player's target + <see cref="CompProperties_RefuelableScaledConsumption.refuelMargin"/>: the next unit
    /// is requested, and added, while the last one still has a little fuel left.
    /// The player's target is read back from the vanilla one whenever the gizmo changes it (rounded to whole units).
    /// </summary>
    public class CompRefuelableScaledConsumption : CompRefuelable
    {
        private CompFlickable flickComp;
        private CompPowerTrader powerComp;

        /// <summary>Target fuel level set by the player, in whole units. -1 until read from the vanilla target.</summary>
        private int playerTarget = -1;

        public CompProperties_RefuelableScaledConsumption ScaledProps => (CompProperties_RefuelableScaledConsumption)props;

        /// <summary>Most units burning at once.</summary>
        public int MaxActiveUnits => ScaledProps.MaxActiveUnits;

        /// <summary>Number of units burning at the def's rate.</summary>
        public int ActiveUnits => HasFuel ? ActiveUnitsAt(Fuel) : 0;

        private int ActiveUnitsAt(float fuel) => Mathf.Max(1, Mathf.Min(playerTarget, Mathf.CeilToInt(fuel)));

        private bool IsBurning => HasFuel
            && (flickComp == null || flickComp.SwitchIsOn)
            && (!Props.consumeFuelOnlyWhenPowered || (powerComp != null && powerComp.PowerOn));

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            flickComp = parent.GetComp<CompFlickable>();
            powerComp = parent.GetComp<CompPowerTrader>();
            SyncTarget();
        }

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.IsHashIntervalTick(GenTicks.TickRareInterval))
            {
                return;
            }
            SyncTarget();
            if (IsBurning)
            {
                ConsumeFuel(ActiveUnits * Props.fuelConsumptionRate * GenTicks.TickRareInterval / GenDate.TicksPerDay);
            }
        }

        /// <summary>Vanilla target fuel level matching the player's target.</summary>
        private float RaisedTarget(int target)
        {
            return target <= 0 ? 0f : Mathf.Min(target + ScaledProps.refuelMargin, Props.fuelCapacity);
        }

        /// <summary>Reads a target set by the player through the gizmo, then raises the vanilla target by the refuel margin.</summary>
        private void SyncTarget()
        {
            if (playerTarget >= 0 && TargetFuelLevel == RaisedTarget(playerTarget))
            {
                return;
            }
            playerTarget = Mathf.Clamp(Mathf.RoundToInt(TargetFuelLevel), 0, MaxActiveUnits);
            TargetFuelLevel = RaisedTarget(playerTarget);
        }

        /// <summary>Ticks until the fuel runs out, accounting for the units burning dropping as the fuel runs low.</summary>
        private int TicksUntilEmpty()
        {
            float ratePerTick = Props.fuelConsumptionRate / GenDate.TicksPerDay;
            if (ratePerTick <= 0f)
            {
                return int.MaxValue;
            }
            float fuel = Fuel;
            float ticks = 0f;
            while (fuel > 0f)
            {
                int level = Mathf.CeilToInt(fuel);
                float inThisLevel = fuel - (level - 1);
                ticks += inThisLevel / (ActiveUnitsAt(level) * ratePerTick);
                fuel = level - 1;
            }
            return Mathf.Min(int.MaxValue - 1, Mathf.RoundToInt(ticks));
        }

        /// <summary>Killed: the fuel went down with the building (e.g. melted into corium), nothing is dropped.</summary>
        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            // CompRefuelable.PostDestroy only drops the fuel (ThingComp's is empty): skipped entirely.
            if (mode == DestroyMode.KillFinalize)
            {
                return;
            }
            base.PostDestroy(mode, previousMap);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            // Called each frame while selected: picks up a target just set with the gizmo.
            SyncTarget();
            return base.CompGetGizmosExtra();
        }

        public override string CompInspectStringExtra()
        {
            SyncTarget();
            // The vanilla text shows the configured target: show the player's one, not the one raised by the margin.
            float raisedTarget = TargetFuelLevel;
            TargetFuelLevel = playerTarget;
            string text = base.CompInspectStringExtra();
            TargetFuelLevel = raisedTarget;

            if (HasFuel)
            {
                text += "\n" + "ProjectManhattan.ScaledFuelConsumption".Translate(ActiveUnits, TicksUntilEmpty().ToStringTicksToPeriod());
            }
            return text;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref playerTarget, "playerTarget", -1);
        }
    }
}
