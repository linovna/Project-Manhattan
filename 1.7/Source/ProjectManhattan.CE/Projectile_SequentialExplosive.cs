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
    /// LoadFolders.xml loads only one of the two DLLs, depending on the presence of Combat Extended.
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

            // The projectile's explosionDelay is 0 (enforced by the extension's ConfigErrors): every delay is a countdown,
            // so CE and vanilla time the effects the same way.
            SequentialExplosionHelper.ProcessSequentialExplosions(map, Position, launcher, equipmentDef, intendedTarget.Thing, def, extension);
        }
    }
}
