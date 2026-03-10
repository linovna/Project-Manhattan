using RimWorld;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Vanilla version of the sequential explosive projectile.
    /// All logic is delegated to SequentialExplosionHelper in the Common library.
    /// </summary>
    public class Projectile_SequentialExplosive : Projectile_Explosive
    {
        protected override void Explode()
        {
            Map map = Map;
            if (map == null)
            {
                base.Explode();
                return;
            }

            ModExtension_SequentialExplosions extension = def?.GetModExtension<ModExtension_SequentialExplosions>();

            // Execute primary explosion if not suppressed
            if (extension == null || !extension.suppressPrimaryExplosion)
            {
                base.Explode();
            }
            else
            {
                Destroy(DestroyMode.Vanish);
            }

            if (extension == null)
            {
                return;
            }

            // Delegate all sequential explosion logic to the helper
            SequentialExplosionHelper.ProcessSequentialExplosions(
                map,
                Position,
                launcher,
                equipmentDef,
                intendedTarget.Thing,
                def,
                extension);
        }
    }
}
