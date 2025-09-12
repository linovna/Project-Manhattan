using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    public class HediffComp_ImmunizableRadiation : HediffComp_Immunizable
    {
        // Reduce the severity change based on the pawn's toxic resistance.
        public override float SeverityChangePerDay()
        {
            return base.SeverityChangePerDay() * (1f - base.Pawn.GetStatValue(StatDefOf.ToxicResistance));
        }
    }

    public class HediffComp_ImmunizableRadiationFallout : HediffComp_Immunizable
    {
        public override float SeverityChangePerDay()
        {
            float num = base.SeverityChangePerDay();

            // If the severity is reducing but the pawn is outside during radiation fallout, they should not heal.
            if (num < 0f && base.Pawn.Spawned)
            {
                if (!base.Pawn.Position.Roofed(base.Pawn.Map) && base.Pawn.Map.GameConditionManager.ActiveConditions.Any((GameCondition x) => x.def.conditionClass == typeof(GameCondition_RadioactiveFallout)) && base.Pawn.GetStatValue(StatDefOf.ToxicResistance) < 1f)
                {
                    num = 0f;
                }
            }
            // If the severity in increasing, apply toxic resistance to reduce the change.
            else if (num > 0f && base.Pawn.Spawned)
            {
                num *= Mathf.Max(1f - base.Pawn.GetStatValue(StatDefOf.ToxicResistance), 0f);
            }

            return num;
        }
    }
}
