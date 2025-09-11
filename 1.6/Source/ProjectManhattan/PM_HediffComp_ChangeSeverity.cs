using Rimatomics;
using RimWorld;
using System.Text;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    public class HediffComp_ChangeSeverity : HediffComp
    {
        private HediffCompProperties_TargetedSeverityPerDay Props => (HediffCompProperties_TargetedSeverityPerDay)props;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (base.Pawn.IsHashIntervalTick(200))
            {
                float num = SeverityChangePerDay();
                num *= 0.0033333333f;
                var targetHediff = base.Pawn.health.hediffSet.GetFirstHediffOfDef(AffectedHediff());
                if (targetHediff != null)
                {
                    targetHediff.Severity += num;
                }
            }
        }

        protected virtual float SeverityChangePerDay()
        {
            return Props.severityPerDay;
        }

        protected virtual HediffDef AffectedHediff()
        {
            return Props.affectedHeddiff;
        }

        public override string CompDebugString()
        {
            StringBuilder stringBuilder = new StringBuilder();
            stringBuilder.Append(base.CompDebugString());
            if (!base.Pawn.Dead)
            {
                stringBuilder.AppendLine("targeted hediff severity/day: " + SeverityChangePerDay().ToString("F3"));
            }

            return stringBuilder.ToString().TrimEndNewlines();
        }
    }
}