using RimWorld;
using Verse;

namespace ProjectManhattan
{
    /// <summary>Severe radiation sickness: past half severity, the pawn's skin randomly burns and bleeds.</summary>
    public class Hediff_RadiationBurn : HediffWithComps
    {
        private const int CheckInterval = 120;
        private const float MinSeverity = 0.5f;
        private const float BurnChance = 0.04f;
        private const float BurnDamage = 2f;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (Severity > MinSeverity && pawn.IsHashIntervalTick(CheckInterval, delta) && Rand.Chance(BurnChance))
            {
                pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, BurnDamage));
                pawn.health.DropBloodFilth();
            }
        }
    }
}
