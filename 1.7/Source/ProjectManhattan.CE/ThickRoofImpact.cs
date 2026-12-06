using CombatExtended;
using CombatExtended.Compatibility;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// CE destroys a flyOverhead projectile hitting a thick roof without any impact (ProjectileCE.ImpactSomething,
    /// which can't be overridden). Its ImpactSomething callback runs first: sequential explosive projectiles with
    /// explodesOnThickRoof (default) impact on the cell instead, as CE's ImpactSomething would on open ground.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class ThickRoofImpact
    {
        static ThickRoofImpact()
        {
            BlockerRegistry.RegisterImpactSomethingCallback(TryImpactThickRoof);
        }

        private static bool TryImpactThickRoof(ProjectileCE projectile, Thing launcher)
        {
            if (!(projectile is Projectile_SequentialExplosive) || !projectile.Spawned)
            {
                return false;
            }
            IntVec3 cell = projectile.ExactPosition.ToIntVec3();
            if (!ModExtension_SequentialExplosions.ShouldImpactThickRoof(projectile.def, projectile.Map, cell))
            {
                return false;
            }
            projectile.landed = true;
            projectile.Impact(null);
            return true;
        }
    }
}
