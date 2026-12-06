using System.Collections.Generic;
using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class CompProperties_RefuelableScaledConsumption : CompProperties_Refuelable
    {
        /// <summary>
        /// Refueling is requested once the fuel drops to (target - 1 + refuelMargin), so that the next unit is added
        /// slightly before one runs out instead of after. Not at the highest target (the fuel capacity): no room above it,
        /// the next unit is requested when one runs out.
        /// </summary>
        public float refuelMargin = 0.04f;

        /// <summary>Most units burning at once: the highest target the player can set, the fuel capacity in whole units.</summary>
        public int MaxActiveUnits => UnityEngine.Mathf.FloorToInt(fuelCapacity);

        public CompProperties_RefuelableScaledConsumption()
        {
            compClass = typeof(CompRefuelableScaledConsumption);
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }
            // The comp burns the fuel itself every 250 ticks: the vanilla per tick consumption must be off.
            if (!consumeFuelOnlyWhenUsed)
            {
                yield return "consumeFuelOnlyWhenUsed must be true: CompRefuelableScaledConsumption consumes the fuel itself.";
            }
            if (parentDef.tickerType != TickerType.Normal)
            {
                yield return $"requires tickerType Normal, but it is {parentDef.tickerType}.";
            }
            // Below 0.5: the player's target is read back by rounding the raised one.
            if (refuelMargin < 0f || refuelMargin >= 0.5f)
            {
                yield return $"refuelMargin must be in [0, 0.5), but is {refuelMargin}.";
            }
        }
    }
}
