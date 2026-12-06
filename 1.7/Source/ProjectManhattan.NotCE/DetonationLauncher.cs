using RimWorld;
using Verse;

namespace ProjectManhattan
{
    /// <summary>Vanilla way of detonating ammunition: make its projectile impact right where it lies.</summary>
    [StaticConstructorOnStartup]
    public static class DetonationLauncher
    {
        static DetonationLauncher()
        {
            CompDetonateOnHealthThreshold.Launcher = Launch;
        }

        private static void Launch(Thing ammo, ThingDef projectileDef, IntVec3 position, Map map)
        {
            if (!(ThingMaker.MakeThing(projectileDef) is Projectile projectile))
            {
                Log.Error($"[Project Manhattan] {projectileDef.defName} is not a projectile and cannot be detonated.");
                return;
            }
            GenSpawn.Spawn(projectile, position, map);
            if (projectile is Projectile_SequentialExplosive sequential)
            {
                // Direct impact: a projectile launched onto its own cell would be stopped by a thick roof
                // (flyOverhead projectiles are destroyed without exploding) and would collapse a thin one.
                sequential.ImpactInPlace(ammo);
                return;
            }
            // Other projectile classes: launch onto its own cell, it impacts on the next tick.
            LocalTargetInfo target = new LocalTargetInfo(position);
            projectile.Launch(ammo, position.ToVector3Shifted(), target, target, ProjectileHitFlags.All, false, null);
        }
    }
}
