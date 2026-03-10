using CombatExtended;
using RimWorld;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Combat Extended version of the sequential explosive projectile.
    /// All logic is delegated to SequentialExplosionHelper in the Common library.
    /// 
    /// NOTE: This class has the SAME NAME as the Vanilla version, but resides in a different DLL.
    /// RimWorld loads the correct version based on the presence of Combat Extended.
    /// </summary>
    public class Projectile_SequentialExplosive : ProjectileCE_Explosive
    {
        public override void Impact(Thing hitThing)
        {
            Map map = Map;
            if (map == null)
            {
                base.Impact(hitThing);
                return;
            }

            ModExtension_SequentialExplosions extension = def?.GetModExtension<ModExtension_SequentialExplosions>();

            // Execute primary explosion if not suppressed
            if (extension == null || !extension.suppressPrimaryExplosion)
            {
                base.Impact(hitThing);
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
