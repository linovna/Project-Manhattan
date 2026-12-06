using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    public static class RadiationUtility
    {
        /// <summary>
        /// Share of a radiation dose a pawn actually receives, from 0 (fully protected) to 1.
        /// Biological toxic resistance and environmental protection (hazmat suit, roofs excluded) stack multiplicatively.
        /// Mechanoids get the full dose: their toxic resistances come from their race, and radiation fries circuits anyway.
        /// Insects keep their natural toxic resistance (design choice).
        /// </summary>
        public static float ExposureFactor(Pawn pawn)
        {
            if (pawn.RaceProps.IsMechanoid)
            {
                return 0.75f;
            }
            float toxicResistance = pawn.GetStatValue(StatDefOf.ToxicResistance);
            float environmentResistance = pawn.GetStatValue(StatDefOf.ToxicEnvironmentResistance);
            return Mathf.Max(0f, 1f - toxicResistance) * Mathf.Max(0f, 1f - environmentResistance);
        }

        public static bool IsRadioactiveFalloutActive(Map map)
        {
            return map != null && map.gameConditionManager.ConditionIsActive(PM_DefOf.PM_RadioactiveFallout);
        }
    }
}
