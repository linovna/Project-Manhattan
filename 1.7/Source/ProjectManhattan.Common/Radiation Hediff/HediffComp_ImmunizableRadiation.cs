using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Immunizable hediff whose severity gain is reduced by the pawn's toxic resistance.
    /// Only the gain: recovery (negative change) is not slowed down by a high resistance.
    /// </summary>
    public class HediffComp_ImmunizableRadiation : HediffComp_Immunizable
    {
        public override float SeverityChangePerDay()
        {
            float change = base.SeverityChangePerDay();
            if (change > 0f)
            {
                return change * Mathf.Max(0f, 1f - Pawn.GetStatValue(StatDefOf.ToxicResistance));
            }
            return change;
        }
    }

    /// <summary>
    /// Immunizable hediff that naturally regresses (negative severityPerDayNotImmune), except for a pawn standing outside
    /// during a radioactive fallout: it does not recover while the fallout keeps irradiating it (any protection below 100%).
    /// </summary>
    public class HediffComp_ImmunizableRadiationFallout : HediffComp_Immunizable
    {
        public override float SeverityChangePerDay()
        {
            float change = base.SeverityChangePerDay();
            Pawn pawn = Pawn;
            if (change >= 0f || !pawn.Spawned)
            {
                return change;
            }

            // Recovery stops only while the fallout actually irradiates the pawn: fully protected pawns
            // (100% toxic resistance, or hazmat suit + hood) recover as usual.
            if (!pawn.Position.Roofed(pawn.Map)
                && RadiationUtility.ExposureFactor(pawn) > 0f
                && RadiationUtility.IsRadioactiveFalloutActive(pawn.Map))
            {
                return 0f;
            }

            return change;
        }
    }
}
