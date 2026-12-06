using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Reactor core: heat output and core temperature scale with the active fuel rods.
    /// heatPerSecond (inherited) is unused: see heatPerSecondByRods.
    /// </summary>
    public class CompProperties_NuclearReactorCore : CompProperties_HeatPusher
    {
        /// <summary>Heat pushed into the room per second, by number of active fuel rods (x: rods, y: heat).</summary>
        public SimpleCurve heatPerSecondByRods;

        /// <summary>
        /// Core temperature above the outdoor one at full load (every rod active) when the reactor is not in an enclosed
        /// room: without a room to dump its heat into, nothing cools it. Scales linearly with the active rods.
        /// </summary>
        public float exposedTemperatureRise = 540f;

        /// <summary>Max rise of the core temperature, in °C per in-game hour, whatever the load.</summary>
        public float coreHeatingRatePerHour = 34f;

        /// <summary>Max fall of the core temperature, in °C per in-game hour, whatever the load.</summary>
        public float coreCoolingRatePerHour = 22f;

        /// <summary>
        /// Gap between the core and its target, in °C, giving 76% of the max rate (tanh(1)): the rate is about
        /// max × gap / scale for a small gap, and tends to the max for a gap several times larger.
        /// </summary>
        public float temperatureGapScale = 50f;

        /// <summary>Inspect string shown while the reactor runs outside an enclosed room. Empty: none.</summary>
        public string exposedStatusKey = "ProjectManhattan.ReactorCoreExposed";

        public CompProperties_NuclearReactorCore()
        {
            compClass = typeof(CompNuclearReactorCore);
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }
            if (heatPerSecondByRods == null)
            {
                yield return "heatPerSecondByRods is required.";
            }
            if (coreHeatingRatePerHour <= 0f || coreCoolingRatePerHour <= 0f || temperatureGapScale <= 0f)
            {
                yield return "coreHeatingRatePerHour, coreCoolingRatePerHour and temperatureGapScale must be positive.";
            }
            if (parentDef.tickerType != TickerType.Normal)
            {
                yield return $"requires tickerType Normal (heat pushed every second), but it is {parentDef.tickerType}.";
            }
            if (parentDef.comps?.Exists(c => c is CompProperties_RefuelableScaledConsumption) != true)
            {
                yield return "requires a CompProperties_RefuelableScaledConsumption: without it, no rod is ever active.";
            }
        }
    }
}
