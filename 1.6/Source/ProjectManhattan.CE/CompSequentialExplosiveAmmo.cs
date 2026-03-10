using CombatExtended;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// ThingComp for CE ammunition that triggers sequential explosions on detonation.
    /// 
    /// PROBLEM:
    /// When CE ammo is damaged and detonates via detonateProjectile, the projectile
    /// is never actually spawned/impacted, so Projectile_SequentialExplosive.Impact()
    /// never runs.
    /// 
    /// SOLUTION:
    /// This comp is added to the ammo ThingDef. When the ammo is destroyed by damage,
    /// we check if it has a detonateProjectile with ModExtension_SequentialExplosions
    /// and manually trigger the sequential explosion logic.
    /// </summary>
    public class CompSequentialExplosiveAmmo : ThingComp
    {
        public CompProperties_SequentialExplosiveAmmo Props => (CompProperties_SequentialExplosiveAmmo)props;

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);

            // Only trigger on violent destruction (explosion, damage)
            if (mode != DestroyMode.KillFinalize && mode != DestroyMode.Vanish)
            {
                return;
            }

            if (previousMap == null)
            {
                return;
            }

            // Check if this ammo has a detonateProjectile defined
            AmmoDef ammoDef = parent.def as AmmoDef;
            if (ammoDef?.detonateProjectile == null)
            {
                return;
            }

            // Check if the detonateProjectile has sequential explosion configuration
            ModExtension_SequentialExplosions extension = ammoDef.detonateProjectile.GetModExtension<ModExtension_SequentialExplosions>();
            if (extension == null)
            {
                return;
            }

            // Trigger sequential explosions at the ammo's last position
            IntVec3 position = parent.Position;
            
            Log.Message($"[Project Manhattan] Triggering sequential explosions for CE ammo detonation: {ammoDef.defName} at {position}");

            SequentialExplosionHelper.ProcessSequentialExplosions(
                previousMap,
                position,
                null,  // No instigator for ammo cook-off
                null,  // No weapon
                null,  // No intended target
                ammoDef.detonateProjectile,
                extension);
        }
    }

    public class CompProperties_SequentialExplosiveAmmo : CompProperties
    {
        public CompProperties_SequentialExplosiveAmmo()
        {
            compClass = typeof(CompSequentialExplosiveAmmo);
        }
    }
}
