using CombatExtended;
using HarmonyLib;
using Verse;

namespace ProjectManhattan.HarmonyPatches
{
    /// <summary>
    /// Harmony patch to trigger sequential explosions when CE ammo detonates.
    /// 
    /// PROBLEM:
    /// When ammo is damaged and detonates via detonateProjectile, CE doesn't actually
    /// spawn and Impact() the projectile. Instead, it reads the projectile's properties
    /// and applies them directly. This means Projectile_SequentialExplosive.Impact()
    /// never gets called, so sequential explosions don't trigger.
    /// 
    /// SOLUTION:
    /// Patch CE's ammo detonation to manually check if the detonateProjectile has
    /// ModExtension_SequentialExplosions and trigger it after the primary explosion.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_AmmoCookOff
    {
        /// <summary>
        /// Postfix patch for AmmoCookOff explosion method.
        /// Triggers sequential explosions if the detonateProjectile has the extension.
        /// </summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(CompExplosiveCE), nameof(CompExplosiveCE.Explode))]
        public static void Postfix_CompExplosiveCE_Explode(CompExplosiveCE __instance)
        {
            try
            {
                Thing parent = __instance.parent;
                if (parent == null || parent.Destroyed)
                {
                    return;
                }

                Map map = parent.Map;
                if (map == null)
                {
                    return;
                }

                // Check if this is ammo with a detonateProjectile
                AmmoDef ammoDef = parent.def as AmmoDef;
                if (ammoDef?.detonateProjectile == null)
                {
                    return;
                }

                Log.Message($"[Project Manhattan] CE ammo detonating: {ammoDef.defName}, detonateProjectile: {ammoDef.detonateProjectile.defName}");

                // Check if the detonateProjectile has sequential explosion configuration
                ModExtension_SequentialExplosions extension = ammoDef.detonateProjectile.GetModExtension<ModExtension_SequentialExplosions>();
                if (extension == null)
                {
                    Log.Message($"[Project Manhattan] No ModExtension_SequentialExplosions found on {ammoDef.detonateProjectile.defName}");
                    return;
                }

                Log.Message($"[Project Manhattan] Triggering sequential explosions for CE ammo detonation");

                // Trigger sequential explosions
                IntVec3 position = parent.Position;
                Thing instigator = null; // Ammo has no launcher when it cooks off
                ThingDef weapon = null;
                Thing intended = null;

                SequentialExplosionHelper.ProcessSequentialExplosions(
                    map,
                    position,
                    instigator,
                    weapon,
                    intended,
                    ammoDef.detonateProjectile,
                    extension);
            }
            catch (System.Exception ex)
            {
                Log.Error($"[Project Manhattan] Error in Patch_AmmoCookOff.Postfix_CompExplosiveCE_Explode: {ex}");
            }
        }
    }
}
