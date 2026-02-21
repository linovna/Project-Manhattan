using Verse;

namespace ProjectManhattan
{
    public class CompProperties_TriggerSwapOnDamage : CompProperties
    {
        public float healthThresholdPercent = 0.2f;

        public CompProperties_TriggerSwapOnDamage()
        {
            compClass = typeof(CompTriggerSwapOnDamage);
        }
    }
}
