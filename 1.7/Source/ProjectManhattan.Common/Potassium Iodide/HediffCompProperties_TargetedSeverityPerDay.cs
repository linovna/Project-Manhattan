using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    public class HediffSeverityEntry
    {
        public HediffDef hediffDef;
        public float severityPerDay;
    }

    /// <summary>Changes the severity of other hediffs of the pawn (see <see cref="HediffComp_ChangeSeverity"/>).</summary>
    public class HediffCompProperties_TargetedSeverityPerDay : HediffCompProperties
    {
        public List<HediffSeverityEntry> affectedHediffs = new List<HediffSeverityEntry>();

        public HediffCompProperties_TargetedSeverityPerDay()
        {
            compClass = typeof(HediffComp_ChangeSeverity);
        }

        public override IEnumerable<string> ConfigErrors(HediffDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }
            for (int i = 0; i < affectedHediffs.Count; i++)
            {
                if (affectedHediffs[i]?.hediffDef == null)
                {
                    yield return $"affectedHediffs[{i}] has no hediffDef.";
                }
            }
        }
    }
}