using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class CompProperties_TriggerSwap : CompProperties
    {
        public bool enableDamageTrigger = false;
        public float healthThresholdPercent = 0.2f;

        public bool enableTemperatureTrigger = false;
        public float temperatureThreshold = 1000f;
        public int checkIntervalTicks = 0;
        public int checkIntervalRareTicks = 1;

        public float temperatureWarningOffset = 100f;

        public string temperatureWarningLabelKey;
        public string temperatureWarningTextKey;
        public LetterDef temperatureWarningLetterDef;

        public string temperatureThresholdLabelKey;
        public string temperatureThresholdTextKey;
        public LetterDef temperatureThresholdLetterDef;

        public ThingDef sequentialExplosionProjectileDef;

        public CompProperties_TriggerSwap()
        {
            compClass = typeof(CompTriggerSwap);
        }
    }
}
