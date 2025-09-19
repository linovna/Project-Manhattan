using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class PM_ModExtension_SequentialExplosions : DefModExtension
    {
        public List<PM_SequentialExplosionStep> compositeExplosions;

        public bool suppressPrimaryExplosion;

        public bool ignoreInstigatorByDefault = true;

        public override IEnumerable<string> ConfigErrors(Def def)
        {
            foreach (string error in base.ConfigErrors(def))
            {
                yield return error;
            }

            if (compositeExplosions.NullOrEmpty())
            {
                yield return "requires at least one composite explosion entry.";
                yield break;
            }

            ThingDef thingDef = def as ThingDef;
            ProjectileProperties props = thingDef?.projectile;

            for (int i = 0; i < compositeExplosions.Count; i++)
            {
                PM_SequentialExplosionStep step = compositeExplosions[i];
                if (step == null)
                {
                    yield return $"compositeExplosions[{i}] is null.";
                    continue;
                }

                if (step.ResolvedDamageDef == null && props?.damageDef == null)
                {
                    yield return $"compositeExplosions[{i}] is missing a damageDef.";
                }

                float resolvedRadius = step.radius > 0f ? step.radius : props?.explosionRadius ?? 0f;
                if (resolvedRadius <= 0f)
                {
                    yield return $"compositeExplosions[{i}] has no valid radius.";
                }
            }
        }
    }

    public class PM_SequentialExplosionStep
    {
        public int countdown;

        public float radius = -1f;

        public DamageDef damageDef;

        public DamageDef damamgeDef;

        public int? amount;

        public float? armorPenetration;

        public bool? damageFalloff;

        public float? chanceToStartFire;

        public bool? applyDamageToNeighbors;

        public ThingDef preExplosionSpawnThingDef;

        public float? preExplosionSpawnChance;

        public int? preExplosionSpawnThingCount;

        public ThingDef preExplosionSpawnSingleThingDef;

        public ThingDef postExplosionSpawnThingDef;

        public ThingDef postExplosionSpawnThingDefWater;

        public float? postExplosionSpawnChance;

        public int? postExplosionSpawnThingCount;

        public ThingDef postExplosionSpawnSingleThingDef;

        public GasType? postExplosionGasType;

        public int? postExplosionGasAmount;

        public float? postExplosionGasRadiusOverride;

        public SoundDef explosionSound;

        public float? screenShakeFactor;

        public bool? doSoundEffects;

        public bool? doVisualEffects;

        public float? propagationSpeed;

        public float? excludeRadius;

        public bool? ignoreInstigator;

        public DamageDef ResolvedDamageDef => damageDef ?? damamgeDef;

        public float ResolveRadius(ProjectileProperties props)
        {
            if (radius > 0f)
            {
                return radius;
            }

            return props?.explosionRadius ?? 0f;
        }
    }

    public class PM_Projectile_SequentialExplosive : Projectile_Explosive
    {
        private static readonly FieldInfo StartTickField = typeof(Explosion).GetField("startTick", BindingFlags.Instance | BindingFlags.NonPublic);

        protected override void Explode()
        {
            Map map = Map;
            if (map == null)
            {
                base.Explode();
                return;
            }

            IntVec3 center = Position;
            Thing instigator = launcher;
            ThingDef weapon = equipmentDef;
            Thing intended = intendedTarget.Thing;
            ThingDef projectileDef = def;
            ProjectileProperties props = projectileDef?.projectile;
            int fallbackDamage = DamageAmount;
            float fallbackArmorPen = ArmorPenetration;
            PM_ModExtension_SequentialExplosions extension = projectileDef?.GetModExtension<PM_ModExtension_SequentialExplosions>();
            int baseDelay = props?.explosionDelay ?? 0;

            if (extension == null || !extension.suppressPrimaryExplosion)
            {
                base.Explode();
            }
            else
            {
                Destroy(DestroyMode.Vanish);
            }

            if (extension == null || extension.compositeExplosions.NullOrEmpty())
            {
                return;
            }

            foreach (PM_SequentialExplosionStep step in extension.compositeExplosions)
            {
                ScheduleExplosion(step, map, center, instigator, weapon, projectileDef, intended, props, fallbackDamage, fallbackArmorPen, baseDelay, extension);
            }
        }

        private void ScheduleExplosion(PM_SequentialExplosionStep step, Map map, IntVec3 center, Thing instigator, ThingDef weapon, ThingDef projectileDef, Thing intended, ProjectileProperties props, int fallbackDamage, float fallbackArmorPen, int baseDelay, PM_ModExtension_SequentialExplosions extension)
        {
            if (step == null)
            {
                return;
            }

            float resolvedRadius = step.ResolveRadius(props);
            if (resolvedRadius <= 0f)
            {
                Log.Warning($"[Project Manhattan] Sequential explosion skipped (radius <= 0) on {projectileDef?.defName ?? "unknown"}.");
                return;
            }

            DamageDef damageDef = step.ResolvedDamageDef ?? props?.damageDef;
            if (damageDef == null)
            {
                Log.Warning($"[Project Manhattan] Sequential explosion skipped (missing damageDef) on {projectileDef?.defName ?? "unknown"}.");
                return;
            }

            Explosion explosion = (Explosion)GenSpawn.Spawn(ThingDefOf.Explosion, center, map);

            if (props != null)
            {
                explosion.radius = props.explosionRadius;
                explosion.damType = props.damageDef;
                explosion.damAmount = fallbackDamage;
                explosion.armorPenetration = fallbackArmorPen;
                explosion.applyDamageToExplosionCellsNeighbors = props.applyDamageToExplosionCellsNeighbors;
                explosion.chanceToStartFire = props.explosionChanceToStartFire;
                explosion.damageFalloff = props.explosionDamageFalloff;
                explosion.preExplosionSpawnThingDef = props.preExplosionSpawnThingDef;
                explosion.preExplosionSpawnChance = props.preExplosionSpawnChance;
                explosion.preExplosionSpawnThingCount = props.preExplosionSpawnThingCount;
                explosion.preExplosionSpawnSingleThingDef = props.preExplosionSpawnSingleThingDef;
                explosion.postExplosionSpawnThingDef = props.postExplosionSpawnThingDef;
                explosion.postExplosionSpawnThingDefWater = props.postExplosionSpawnThingDefWater;
                explosion.postExplosionSpawnChance = props.postExplosionSpawnChance;
                explosion.postExplosionSpawnThingCount = props.postExplosionSpawnThingCount;
                explosion.postExplosionSpawnSingleThingDef = props.postExplosionSpawnSingleThingDef;
                explosion.postExplosionGasType = props.postExplosionGasType;
                explosion.screenShakeFactor = props.screenShakeFactor;
            }
            else
            {
                explosion.damAmount = fallbackDamage;
                explosion.armorPenetration = fallbackArmorPen;
            }

            explosion.radius = resolvedRadius;
            explosion.damType = damageDef;
            explosion.instigator = instigator;
            explosion.weapon = weapon;
            explosion.projectile = projectileDef;
            explosion.intendedTarget = intended;

            if (step.amount.HasValue)
            {
                explosion.damAmount = step.amount.Value;
            }

            if (step.armorPenetration.HasValue)
            {
                explosion.armorPenetration = step.armorPenetration.Value;
            }

            if (step.applyDamageToNeighbors.HasValue)
            {
                explosion.applyDamageToExplosionCellsNeighbors = step.applyDamageToNeighbors.Value;
            }

            if (step.damageFalloff.HasValue)
            {
                explosion.damageFalloff = step.damageFalloff.Value;
            }

            if (step.chanceToStartFire.HasValue)
            {
                explosion.chanceToStartFire = step.chanceToStartFire.Value;
            }

            if (step.preExplosionSpawnThingDef != null)
            {
                explosion.preExplosionSpawnThingDef = step.preExplosionSpawnThingDef;
            }

            if (step.preExplosionSpawnChance.HasValue)
            {
                explosion.preExplosionSpawnChance = step.preExplosionSpawnChance.Value;
            }

            if (step.preExplosionSpawnThingCount.HasValue)
            {
                explosion.preExplosionSpawnThingCount = step.preExplosionSpawnThingCount.Value;
            }

            if (step.preExplosionSpawnSingleThingDef != null)
            {
                explosion.preExplosionSpawnSingleThingDef = step.preExplosionSpawnSingleThingDef;
            }

            if (step.postExplosionSpawnThingDef != null)
            {
                explosion.postExplosionSpawnThingDef = step.postExplosionSpawnThingDef;
            }

            if (step.postExplosionSpawnThingDefWater != null)
            {
                explosion.postExplosionSpawnThingDefWater = step.postExplosionSpawnThingDefWater;
            }

            if (step.postExplosionSpawnChance.HasValue)
            {
                explosion.postExplosionSpawnChance = step.postExplosionSpawnChance.Value;
            }

            if (step.postExplosionSpawnThingCount.HasValue)
            {
                explosion.postExplosionSpawnThingCount = step.postExplosionSpawnThingCount.Value;
            }

            if (step.postExplosionSpawnSingleThingDef != null)
            {
                explosion.postExplosionSpawnSingleThingDef = step.postExplosionSpawnSingleThingDef;
            }

            if (step.postExplosionGasType.HasValue)
            {
                explosion.postExplosionGasType = step.postExplosionGasType;
                explosion.postExplosionGasAmount = step.postExplosionGasAmount ?? explosion.postExplosionGasAmount;
                if (step.postExplosionGasRadiusOverride.HasValue)
                {
                    explosion.postExplosionGasRadiusOverride = step.postExplosionGasRadiusOverride;
                }
            }

            if (step.screenShakeFactor.HasValue)
            {
                explosion.screenShakeFactor = step.screenShakeFactor.Value;
            }

            if (step.doSoundEffects.HasValue)
            {
                explosion.doSoundEffects = step.doSoundEffects.Value;
            }

            if (step.doVisualEffects.HasValue)
            {
                explosion.doVisualEffects = step.doVisualEffects.Value;
            }

            if (step.propagationSpeed.HasValue)
            {
                explosion.propagationSpeed = step.propagationSpeed.Value;
            }

            if (step.excludeRadius.HasValue)
            {
                explosion.excludeRadius = step.excludeRadius.Value;
            }

            List<Thing> ignoredThings = null;
            bool ignoreInstigator = step.ignoreInstigator ?? extension.ignoreInstigatorByDefault;
            if (ignoreInstigator && instigator != null)
            {
                ignoredThings = new List<Thing> { instigator };
            }

            SoundDef sound = step.explosionSound ?? props?.soundExplode;
            explosion.StartExplosion(sound, ignoredThings);

            int totalDelay = Math.Max(0, baseDelay) + Math.Max(0, step.countdown);
            if (totalDelay > 0 && StartTickField != null)
            {
                int targetTick = Find.TickManager.TicksGame + totalDelay;
                StartTickField.SetValue(explosion, targetTick);
            }
        }
    }
}
