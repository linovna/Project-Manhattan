using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class Hediff_RadiationBurn : HediffWithComps
    {
        public override void Tick()
        {
            base.Tick();
            if (!pawn.IsHashIntervalTick(120))
            {
                return;
            }

            var severity = base.Severity;

            if (severity > 0.5f && Rand.Chance(0.04f))
            {
                pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, 2f));
                pawn.health.DropBloodFilth();
            }
        }
    }
}