using RimWorld;
using System.Collections.Generic;
using System.Text;
using Verse;

namespace ProjectManhattan
{
    public class HediffComp_ChangeSeverity : HediffComp
    {
        private HediffCompProperties_TargetedSeverityPerDay Props => (HediffCompProperties_TargetedSeverityPerDay)props;

        private const int CheckInterval = 200;

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            if (Pawn.IsHashIntervalTick(CheckInterval, delta))
            {
                foreach (var hediffEntry in AffectedHediffs())
                {
                    float num = hediffEntry.severityPerDay * CheckInterval / GenDate.TicksPerDay;
                    var targetHediff = base.Pawn.health.hediffSet.GetFirstHediffOfDef(hediffEntry.hediffDef);
                    if (targetHediff != null)
                    {
                        targetHediff.Severity += num;
                    }
                }
            }
        }

        protected virtual List<HediffSeverityEntry> AffectedHediffs()
        {
            return Props.affectedHediffs;
        }

        public override string CompDebugString()
        {
            StringBuilder stringBuilder = new StringBuilder();
            stringBuilder.Append(base.CompDebugString());
            if (!base.Pawn.Dead)
            {
                foreach (var entry in AffectedHediffs())
                {
                    stringBuilder.AppendLine($"targeted hediff {entry.hediffDef?.defName} severity/day: {entry.severityPerDay:F3}");
                }
            }
            return stringBuilder.ToString().TrimEndNewlines();
        }
    }
}