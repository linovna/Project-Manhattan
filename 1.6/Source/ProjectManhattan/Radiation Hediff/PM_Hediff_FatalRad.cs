using Rimatomics;
using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class Hediff_FatalRad : HediffWithComps
    {
        public override void Tick()
        {
            base.Tick();
            if (!pawn.IsHashIntervalTick(60))
            {
                return;
            }

            HediffSet hediffSet = pawn.health.hediffSet;
            bool flag = hediffSet.HasHediff(DubDef.RimatomicsRadiation);
            bool flag2 = hediffSet.HasHediff(DubDef.RadiationIncurable);
            if (flag)
            {
                float severity = hediffSet.GetFirstHediffOfDef(DubDef.RimatomicsRadiation).Severity;
                if (severity > 0.5f && Rand.Chance(0.02f))
                {
                    pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, 2f));
                }
            }

            if (flag2)
            {
                float severity2 = hediffSet.GetFirstHediffOfDef(DubDef.RadiationIncurable).Severity;
                if (severity2 > 0.5f && Rand.Chance(0.04f))
                {
                    pawn.health.DropBloodFilth();
                }

                if (Rand.Chance(0.02f))
                {
                    pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, 2f));
                }
            }
        }
    }
}