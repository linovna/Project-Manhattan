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
        /// <summary>
        /// Makes this (spawned) projectile impact right where it lies, launched by <paramref name="launcherThing"/>.
        /// Unlike a launch onto its own cell, it can't be stopped by a thick roof: used to detonate ammunition in place.
        /// </summary>
        public void ImpactInPlace(Thing launcherThing)
        {
            launcher = launcherThing;
            Impact(null);
        }

        /// <summary>
        /// Vanilla destroys a flyOverhead projectile hitting a thick roof without any impact (no explosion, no effects).
        /// With explodesOnThickRoof (default), it impacts on the cell instead.
        /// </summary>
        protected override void ImpactSomething()
        {
            if (ModExtension_SequentialExplosions.ShouldImpactThickRoof(def, Map, Position))
            {
                Impact(null);
                return;
            }
            base.ImpactSomething();
        }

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

            SequentialExplosionHelper.ProcessSequentialExplosions(map, Position, launcher, equipmentDef, intendedTarget.Thing, def, extension);
        }
    }
}
