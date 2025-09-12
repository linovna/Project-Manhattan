using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    public class HediffSeverityEntry
    {
        public HediffDef hediffDef;
        public float severityPerDay;
    }

    public class HediffCompProperties_TargetedSeverityPerDay : HediffCompProperties_SeverityPerDay
    {
        public List<HediffSeverityEntry> affectedHediffs = new List<HediffSeverityEntry>();
    }
}