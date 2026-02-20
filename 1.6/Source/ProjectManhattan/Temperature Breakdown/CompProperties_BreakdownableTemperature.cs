using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class CompProperties_BreakdownableTemperature : CompProperties
    {
        public float temperatureThreshold = 100f;
        public int checkIntervalRareTicks = 1;

        public CompProperties_BreakdownableTemperature()
        {
            compClass = typeof(CompBreakdownableTemperature);
        }
    }
}
