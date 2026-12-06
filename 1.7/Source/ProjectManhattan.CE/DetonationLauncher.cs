using CombatExtended;
using Verse;

namespace ProjectManhattan
{
    /// <summary>Combat Extended way of detonating ammunition: make its projectile impact right where it lies.</summary>
    [StaticConstructorOnStartup]
    public static class DetonationLauncher
    {
        static DetonationLauncher()
        {
            CompDetonateOnHealthThreshold.Launcher = Launch;
        }

        private static void Launch(Thing ammo, ThingDef projectileDef, IntVec3 position, Map map)
        {
            if (!(ThingMaker.MakeThing(projectileDef) is ProjectileCE projectile))
            {
                Log.Error($"[Project Manhattan] {projectileDef.defName} is not a Combat Extended projectile and cannot be detonated.");
                return;
            }
            GenSpawn.Spawn(projectile, position, map);
            // Like CE ammo cook-off: the ammo is the launcher. Without one, the fragments have no instigator and
            // bullet classes that don't handle it (e.g. Sparks' BulletCESparky) fail to resolve their combat log grammar.
            projectile.launcher = ammo;
            projectile.ExactPosition = position.ToVector3Shifted();
            projectile.Impact(null);
        }
    }
}
