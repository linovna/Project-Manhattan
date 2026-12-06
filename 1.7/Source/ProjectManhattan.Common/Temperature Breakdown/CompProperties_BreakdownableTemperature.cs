using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class CompProperties_BreakdownableTemperature : CompProperties
    {
        public float temperatureThreshold = 100f;
        public int checkIntervalRareTicks = 1;
        /// <summary>Chance to break down at each check while the temperature is above the threshold.</summary>
        public float breakdownChancePerCheck = 0.2f;

        public string temperatureBreakdownMessageKey;
        public MessageTypeDef temperatureBreakdownMessageDef;

        public CompProperties_BreakdownableTemperature()
        {
            compClass = typeof(CompBreakdownableTemperature);
        }
    }
}
