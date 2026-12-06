using System.Collections.Generic;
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
        /// <summary>Ticks between two temperature checks. 0: use <see cref="checkIntervalRareTicks"/> instead.</summary>
        public int checkIntervalTicks = 0;
        /// <summary>Rare ticks (250 ticks) between two temperature checks, when <see cref="checkIntervalTicks"/> is 0.</summary>
        public int checkIntervalRareTicks = 1;

        /// <summary>The warning letter is sent at temperatureThreshold - temperatureWarningOffset.</summary>
        public float temperatureWarningOffset = 100f;
        /// <summary>
        /// Once warned, the temperature must drop this far below the warning temperature before a new warning can be sent
        /// (avoids a letter each time the temperature hovers around the warning temperature).
        /// </summary>
        public float temperatureWarningResetMargin = 20f;

        public string temperatureWarningLabelKey;
        public string temperatureWarningTextKey;
        public LetterDef temperatureWarningLetterDef;

        /// <summary>Letter sent when the temperature trigger fires, given the label, the temperature and the threshold.</summary>
        public string temperatureThresholdLabelKey;
        public string temperatureThresholdTextKey;
        public LetterDef temperatureThresholdLetterDef;

        /// <summary>Letter sent when the damage trigger fires (including when destroyed outright), given the label.</summary>
        public string damageTriggerLabelKey;
        public string damageTriggerTextKey;
        public LetterDef damageTriggerLetterDef;

        /// <summary>
        /// Inspect string key, given the current temperature and the threshold. Empty: no inspect string.
        /// The temperature comes from the parent's <see cref="ISwapTriggerSource"/> comp if any, else it's the ambient temperature.
        /// </summary>
        public string temperatureStatusKey = "ProjectManhattan.ReactorTemperatureStatus";

        /// <summary>
        /// Inspect string key, given the current temperature change per hour, shown after the temperature status when the
        /// parent has an <see cref="ISwapTriggerSource"/> comp. Empty: not shown.
        /// </summary>
        public string temperatureRateKey = "ProjectManhattan.ReactorTemperatureRate";

        public ThingDef sequentialExplosionProjectileDef;

        /// <summary>Interval between two temperature checks, in ticks.</summary>
        public int TemperatureCheckIntervalTicks => checkIntervalTicks > 0
            ? checkIntervalTicks
            : System.Math.Max(1, checkIntervalRareTicks) * GenTicks.TickRareInterval;

        public CompProperties_TriggerSwap()
        {
            compClass = typeof(CompTriggerSwap);
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }
            if (!enableDamageTrigger && !enableTemperatureTrigger)
            {
                yield return "both enableDamageTrigger and enableTemperatureTrigger are false: at least one trigger must be enabled.";
            }
            if (!typeof(VEF.Buildings.SwappableBuilding).IsAssignableFrom(parentDef.thingClass))
            {
                yield return "requires thingClass to be VEF.Buildings.SwappableBuilding.";
            }
            if (parentDef.GetModExtension<VEF.Buildings.SwappableBuildingDetails>()?.buildingLeft == null)
            {
                yield return "requires a VEF.Buildings.SwappableBuildingDetails mod extension with a buildingLeft.";
            }
            if (sequentialExplosionProjectileDef != null && !sequentialExplosionProjectileDef.HasModExtension<ModExtension_SequentialExplosions>())
            {
                yield return $"sequentialExplosionProjectileDef {sequentialExplosionProjectileDef.defName} has no ModExtension_SequentialExplosions.";
            }
            if (enableDamageTrigger && (healthThresholdPercent < 0f || healthThresholdPercent > 1f))
            {
                yield return $"healthThresholdPercent must be between 0 and 1, but is {healthThresholdPercent}.";
            }
            if (enableTemperatureTrigger && checkIntervalTicks <= 0 && checkIntervalRareTicks <= 0)
            {
                yield return "checkIntervalTicks or checkIntervalRareTicks must be positive.";
            }
        }
    }
}
