using CombatExtended;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// CompProperties for health-threshold ammunition detonation.
    /// Dual-DLL: Same name as vanilla version, loaded based on CE presence.
    /// </summary>
    public class CompProperties_DetonateOnHealthThreshold : CompProperties
    {
        /// <summary>Health threshold (0.0-1.0). Ammo detonates when HP <= this. Default: 0.5 (50%)</summary>
        public float healthThresholdPercent = 0.5f;

        /// <summary>ProjectileDef defining explosion behavior. Should have ModExtension_SequentialExplosions.</summary>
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

            if (detonateProjectile != null)
            {
                ModExtension_SequentialExplosions extension = detonateProjectile.GetModExtension<ModExtension_SequentialExplosions>();
                if (extension == null)
                {
                    Log.Warning($"{parentDef.defName}: detonateProjectile '{detonateProjectile.defName}' lacks ModExtension_SequentialExplosions. Will use CE's default explosion.");
                }
            }
        }
    }

    /// <summary>
    /// Monitors ammo HP every tick. Detonates at threshold by spawning/impacting detonateProjectile.
    /// Stack-safe: destroys entire stack, triggers ONE explosion. Supports CE features (fragments, etc).
    /// Dual-DLL: Same name as vanilla version, loaded based on CE presence.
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

            if (hasDetonated)
            {
                return;
            }

            if (parent == null || parent.Destroyed)
            {
                return;
            }

            if (!ShouldDetonate())
            {
                return;
            }

            TriggerDetonation();
        }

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
        /// Destroys stack, spawns detonateProjectile, impacts immediately.
        /// Lets CE handle base explosion, fragments, and sequential effects.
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

            int stackSize = parent.stackCount;
            parent.Destroy(DestroyMode.KillFinalize);

            ProjectileCE projectile = (ProjectileCE)ThingMaker.MakeThing(projectileDef);
            if (projectile == null)
            {
                Log.Error($"CompDetonateOnHealthThreshold: Failed to create projectile from {projectileDef.defName}");
                return;
            }

            GenSpawn.Spawn(projectile, position, map);
            projectile.ExactPosition = position.ToVector3Shifted();
            projectile.Impact(null);
        }
    }
}
