using CombatExtended;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Properties for CompDetonateOnHealthThreshold.
    /// Defines the health threshold at which ammunition should detonate
    /// and the projectile definition that configures the explosion behavior.
    /// </summary>
    public class CompProperties_DetonateOnHealthThreshold : CompProperties
    {
        /// <summary>
        /// Health threshold as a percentage (0.0 to 1.0).
        /// When the ammo's HitPoints fall at or below this threshold, it detonates.
        /// Example: 0.5 = detonate at 50% health or lower.
        /// </summary>
        public float healthThresholdPercent = 0.5f;

        /// <summary>
        /// Reference to a ProjectileDef that defines the explosion behavior.
        /// This projectile should have a ModExtension_SequentialExplosions
        /// that configures the actual explosion effects.
        /// </summary>
        public ThingDef detonateProjectile;

        public CompProperties_DetonateOnHealthThreshold()
        {
            compClass = typeof(CompDetonateOnHealthThreshold);
        }

        public override System.Collections.Generic.IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }

            if (detonateProjectile == null)
            {
                yield return "detonateProjectile is null. Must reference a valid ProjectileDef.";
            }

            if (healthThresholdPercent < 0f || healthThresholdPercent > 1f)
            {
                yield return $"healthThresholdPercent must be between 0.0 and 1.0, but is {healthThresholdPercent}.";
            }

            // Verify the projectile has the required extension
            if (detonateProjectile != null)
            {
                ModExtension_SequentialExplosions extension = detonateProjectile.GetModExtension<ModExtension_SequentialExplosions>();
                if (extension == null)
                {
                    Log.Warning($"{parentDef.defName}: detonateProjectile '{detonateProjectile.defName}' does not have ModExtension_SequentialExplosions. " +
                               $"The explosion will use Combat Extended's default behavior.");
                }
            }
        }
    }

    /// <summary>
    /// ThingComp that monitors ammunition health and triggers detonation
    /// when HitPoints fall below a configured threshold.
    /// 
    /// BEHAVIOR:
    /// - Monitors the parent Thing's HitPoints every tick
    /// - When HitPoints <= threshold, triggers immediate detonation
    /// - For stacked items: destroys entire stack and triggers ONE explosion
    /// - Uses referenced ProjectileDef to define explosion behavior
    /// 
    /// INTEGRATION:
    /// - The detonateProjectile should have ModExtension_SequentialExplosions
    /// - This allows complex explosion configurations (sequential, AoE hediffs, etc.)
    /// - Works with Combat Extended's ammunition system
    /// 
    /// XML USAGE:
    /// <![CDATA[
    /// <ThingDef ParentName="AmmoBase">
    ///   <defName>Ammo_Example</defName>
    ///   <comps>
    ///     <li Class="ProjectManhattan.CompProperties_DetonateOnHealthThreshold">
    ///       <healthThresholdPercent>0.5</healthThresholdPercent>
    ///       <detonateProjectile>Bullet_AmmoDetonation_Example</detonateProjectile>
    ///     </li>
    ///   </comps>
    /// </ThingDef>
    /// ]]>
    /// </summary>
    public class CompDetonateOnHealthThreshold : ThingComp
    {
        private CompProperties_DetonateOnHealthThreshold Props => (CompProperties_DetonateOnHealthThreshold)props;

        private bool hasDetonated = false;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref hasDetonated, "hasDetonated", false);
        }

        public override void CompTick()
        {
            base.CompTick();

            // Already detonated, nothing more to do
            if (hasDetonated)
            {
                return;
            }

            // Parent is being destroyed or invalid
            if (parent == null || parent.Destroyed)
            {
                return;
            }

            // Check if health has fallen below threshold
            if (!ShouldDetonate())
            {
                return;
            }

            // Trigger detonation
            TriggerDetonation();
        }

        /// <summary>
        /// Determines if the ammunition should detonate based on current health.
        /// </summary>
        private bool ShouldDetonate()
        {
            if (parent.MaxHitPoints <= 0)
            {
                return false;
            }

            float currentHealthPercent = (float)parent.HitPoints / (float)parent.MaxHitPoints;
            return currentHealthPercent <= Props.healthThresholdPercent;
        }

        /// <summary>
        /// Triggers the ammunition detonation.
        /// Destroys the entire stack and spawns a single explosion.
        /// 
        /// IMPLEMENTATION:
        /// Spawns the detonateProjectile and immediately impacts it, allowing CE's
        /// normal projectile systems to work (base explosion, fragments, etc.).
        /// If using Projectile_SequentialExplosive, the sequential explosions
        /// will be layered on top automatically.
        /// </summary>
        private void TriggerDetonation()
        {
            hasDetonated = true;

            Map map = parent.Map;
            IntVec3 position = parent.Position;

            if (map == null || !position.IsValid)
            {
                parent.Destroy(DestroyMode.Vanish);
                return;
            }

            ThingDef projectileDef = Props.detonateProjectile;
            if (projectileDef == null)
            {
                Log.Error($"CompDetonateOnHealthThreshold on {parent.def.defName}: detonateProjectile is null.");
                parent.Destroy(DestroyMode.Vanish);
                return;
            }

            // Cache stack size before destruction (for potential logging or scaling)
            int stackSize = parent.stackCount;

            // Destroy the ammunition stack
            parent.Destroy(DestroyMode.KillFinalize);

            // Spawn the projectile at the detonation location
            // This is the key: we let CE's projectile system handle everything
            ProjectileCE projectile = (ProjectileCE)ThingMaker.MakeThing(projectileDef);
            if (projectile == null)
            {
                Log.Error($"CompDetonateOnHealthThreshold: Failed to create projectile from {projectileDef.defName}");
                return;
            }

            // Spawn it at the position
            GenSpawn.Spawn(projectile, position, map);

            // Configure the projectile as if it just arrived at this location
            // We don't need to Launch() it since it's already at the target
            projectile.ExactPosition = position.ToVector3Shifted();

            // Immediately trigger impact
            // This will:
            // 1. Trigger CE's base explosion (from ProjectilePropertiesCE)
            // 2. Trigger fragment spawning (from CompProperties_Fragments)
            // 3. If it's Projectile_SequentialExplosive, trigger sequential explosions
            projectile.Impact(null);
        }
    }
}
