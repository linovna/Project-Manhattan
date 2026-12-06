using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Reactor core, driving the <see cref="CompTriggerSwap"/> meltdown through <see cref="ISwapTriggerSource"/>:
    /// - pushes heat into its room every second, from heatPerSecondByRods for the active fuel rods
    ///   (<see cref="CompRefuelableScaledConsumption.ActiveUnits"/>);
    /// - tracks a core temperature with thermal inertia, moving toward a target at a speed set by the gap:
    ///   max rate × tanh(gap / temperatureGapScale), proportional to a small gap and capped at the max rate for a large one.
    ///   Max rate: coreHeatingRatePerHour rising, coreCoolingRatePerHour falling, whatever the load: the rods act through
    ///   the target (the heat they push into the room, or the exposed temperature), so a fire is as dangerous with one rod
    ///   as with six. Hours pass between the warning and the meltdown, and a short spike of the room temperature barely
    ///   moves the core.
    ///   The target: in an enclosed room, the room temperature (the room is its cooling loop: the player must cool it);
    ///   otherwise (no room, or a room using the outdoor temperature, where pushed heat is lost), nothing cools it:
    ///   the outdoor temperature + exposedTemperatureRise × active rods / max rods;
    /// - can't melt down without fuel: no reaction.
    /// </summary>
    public class CompNuclearReactorCore : CompHeatPusher, ISwapTriggerSource
    {
        private float coreTemperature;
        private CompRefuelableScaledConsumption fuelComp;

        public CompProperties_NuclearReactorCore ReactorProps => (CompProperties_NuclearReactorCore)props;

        public int ActiveRods => fuelComp?.ActiveUnits ?? 0;

        public float CoreTemperature => coreTemperature;

        public float TriggerTemperature => coreTemperature;

        public float TriggerTemperatureRatePerHour => parent.Spawned ? RatePerHour(TargetCoreTemperature) : 0f;

        public bool CanTrigger => fuelComp != null && fuelComp.HasFuel;

        /// <summary>Not in an enclosed room: the heat can't be removed by the player's cooling.</summary>
        public bool IsExposed
        {
            get
            {
                Room room = parent.GetRoom();
                return room == null || room.UsesOutdoorTemperature;
            }
        }

        private float TargetCoreTemperature
        {
            get
            {
                if (!IsExposed)
                {
                    return parent.AmbientTemperature;
                }
                return parent.Map.mapTemperature.OutdoorTemp + ReactorProps.exposedTemperatureRise * LoadFraction;
            }
        }

        /// <summary>Active rods / max active rods, from 0 to 1.</summary>
        private float LoadFraction => fuelComp == null ? 0f : (float)ActiveRods / fuelComp.MaxActiveUnits;

        public override bool ShouldPushHeatNow => ActiveRods > 0 && base.ShouldPushHeatNow;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            fuelComp = parent.GetComp<CompRefuelableScaledConsumption>();
            if (!respawningAfterLoad)
            {
                coreTemperature = parent.AmbientTemperature;
            }
        }

        // Not the base tick: it pushes a fixed heatPerSecond.
        // The heat is pushed every second (60 ticks) like vanilla heat pushers, rather than in big chunks every 250 ticks
        // that would make the room temperature jump; the core temperature moves every 250 ticks.
        public override void CompTick()
        {
            if (!parent.Spawned)
            {
                return;
            }
            if (parent.IsHashIntervalTick(GenTicks.TicksPerRealSecond) && ShouldPushHeatNow)
            {
                GenTemperature.PushHeat(parent, ReactorProps.heatPerSecondByRods.Evaluate(ActiveRods));
            }
            if (parent.IsHashIntervalTick(GenTicks.TickRareInterval))
            {
                StepCoreTemperature(GenTicks.TickRareInterval);
            }
        }

        private void StepCoreTemperature(int ticks)
        {
            float target = TargetCoreTemperature;
            float change = RatePerHour(target) * ticks / GenDate.TicksPerHour;
            // Never past the target
            coreTemperature = change > 0f ? Mathf.Min(target, coreTemperature + change) : Mathf.Max(target, coreTemperature + change);
        }

        /// <summary>
        /// Change of the core temperature toward the target, in °C per in-game hour: max rate × tanh(gap / temperatureGapScale),
        /// the max rate being coreHeatingRatePerHour rising and coreCoolingRatePerHour falling.
        /// </summary>
        private float RatePerHour(float target)
        {
            float gap = target - coreTemperature;
            float maxRate = gap > 0f ? ReactorProps.coreHeatingRatePerHour : ReactorProps.coreCoolingRatePerHour;
            return maxRate * (float)System.Math.Tanh(gap / ReactorProps.temperatureGapScale);
        }

        public override string CompInspectStringExtra()
        {
            if (!parent.Spawned || ActiveRods == 0 || ReactorProps.exposedStatusKey.NullOrEmpty() || !IsExposed)
            {
                return null;
            }
            return ReactorProps.exposedStatusKey.Translate().Colorize(ColorLibrary.RedReadable);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref coreTemperature, "coreTemperature", 0f);
        }
    }
}
