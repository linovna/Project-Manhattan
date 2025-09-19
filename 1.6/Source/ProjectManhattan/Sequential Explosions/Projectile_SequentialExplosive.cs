using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class Projectile_SequentialExplosive : Projectile_Explosive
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
            ModExtension_SequentialExplosions extension = projectileDef?.GetModExtension<ModExtension_SequentialExplosions>();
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

            foreach (SequentialExplosionStep step in extension.compositeExplosions)
            {
                ScheduleExplosion(step, map, center, instigator, weapon, projectileDef, intended, props, fallbackDamage, fallbackArmorPen, baseDelay, extension);
            }
        }

        private void ScheduleExplosion(SequentialExplosionStep step, Map map, IntVec3 center, Thing instigator, ThingDef weapon, ThingDef projectileDef, Thing intended, ProjectileProperties props, int fallbackDamage, float fallbackArmorPen, int baseDelay, ModExtension_SequentialExplosions extension)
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

            step.amount.SetIfValue(v => explosion.damAmount = v);
            step.armorPenetration.SetIfValue(v => explosion.armorPenetration = v);
            step.applyDamageToNeighbors.SetIfValue(v => explosion.applyDamageToExplosionCellsNeighbors = v);
            step.damageFalloff.SetIfValue(v => explosion.damageFalloff = v);
            step.chanceToStartFire.SetIfValue(v => explosion.chanceToStartFire = v);
            step.preExplosionSpawnThingDef.SetIfNotNull(v => explosion.preExplosionSpawnThingDef = v);
            step.preExplosionSpawnChance.SetIfValue(v => explosion.preExplosionSpawnChance = v);
            step.preExplosionSpawnThingCount.SetIfValue(v => explosion.preExplosionSpawnThingCount = v);
            step.preExplosionSpawnSingleThingDef.SetIfNotNull(v => explosion.preExplosionSpawnSingleThingDef = v);
            step.postExplosionSpawnThingDef.SetIfNotNull(v => explosion.postExplosionSpawnThingDef = v);
            step.postExplosionSpawnThingDefWater.SetIfNotNull(v => explosion.postExplosionSpawnThingDefWater = v);
            step.postExplosionSpawnChance.SetIfValue(v => explosion.postExplosionSpawnChance = v);
            step.postExplosionSpawnThingCount.SetIfValue(v => explosion.postExplosionSpawnThingCount = v);
            step.postExplosionSpawnSingleThingDef.SetIfNotNull(v => explosion.postExplosionSpawnSingleThingDef = v);
            step.screenShakeFactor.SetIfValue(v => explosion.screenShakeFactor = v);
            step.doSoundEffects.SetIfValue(v => explosion.doSoundEffects = v);
            step.doVisualEffects.SetIfValue(v => explosion.doVisualEffects = v);
            step.propagationSpeed.SetIfValue(v => explosion.propagationSpeed = v);
            step.excludeRadius.SetIfValue(v => explosion.excludeRadius = v);

            if (step.postExplosionGasType.HasValue)
            {
                explosion.postExplosionGasType = step.postExplosionGasType;
                explosion.postExplosionGasAmount = step.postExplosionGasAmount ?? explosion.postExplosionGasAmount;
                if (step.postExplosionGasRadiusOverride.HasValue)
                    explosion.postExplosionGasRadiusOverride = step.postExplosionGasRadiusOverride;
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
