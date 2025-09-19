using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    public class Projectile_SequentialExplosive : Projectile_Explosive
    {
        private static readonly FieldInfo StartTickField = typeof(Explosion).GetField("startTick", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly HashSet<Pawn> HediffBurstPawnSet = new HashSet<Pawn>();
        private static readonly List<Pawn> HediffBurstPawnList = new List<Pawn>();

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

            int totalDelay = Math.Max(0, baseDelay) + Math.Max(0, step.countdown);
            bool reloadMap = step.reloadMap;

            if (reloadMap)
            {
                SequentialExplosionScheduler scheduler = SequentialExplosionScheduler.GetOrCreate(map);
                if (scheduler != null)
                {
                    int targetTick = Find.TickManager.TicksGame + Math.Max(0, totalDelay);
                    if (targetTick <= Find.TickManager.TicksGame)
                    {
                        targetTick = Find.TickManager.TicksGame + 1;
                    }

                    scheduler.QueueExplosion(step, center, instigator, weapon, projectileDef, intended, props, fallbackDamage, fallbackArmorPen, extension, targetTick);
                    return;
                }

                Log.Warning("[Project Manhattan] Unable to queue sequential explosion with reloadMap; falling back to immediate scheduling.");
            }

            ExecuteExplosionStep(step, map, center, instigator, weapon, projectileDef, intended, props, fallbackDamage, fallbackArmorPen, extension, totalDelay);
        }

        internal static void ExecuteExplosionStep(SequentialExplosionStep step, Map map, IntVec3 center, Thing instigator, ThingDef weapon, ThingDef projectileDef, Thing intended, ProjectileProperties props, int fallbackDamage, float fallbackArmorPen, ModExtension_SequentialExplosions extension, int totalDelay)
        {
            if (step == null || map == null)
            {
                return;
            }

            float resolvedRadius = step.ResolveRadius(props);
            if (resolvedRadius <= 0f)
            {
                Log.Warning($"[Project Manhattan] Sequential explosion skipped (radius <= 0) on {projectileDef?.defName ?? "unknown"}.");
                return;
            }

            bool hediffBurst = step.HasHediffBurst;
            DamageDef damageDef;

            if (hediffBurst)
            {
                if (step.hediffDef == null)
                {
                    Log.Warning($"[Project Manhattan] Sequential hediff burst skipped (missing hediffDef) on {projectileDef?.defName ?? "unknown"}.");
                    return;
                }

                damageDef = step.ResolvedDamageDef ?? DamageDefOf.Stun;
            }
            else
            {
                damageDef = step.ResolvedDamageDef ?? props?.damageDef;
                if (damageDef == null)
                {
                    Log.Warning($"[Project Manhattan] Sequential explosion skipped (missing damageDef) on {projectileDef?.defName ?? "unknown"}.");
                    return;
                }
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

            if (!hediffBurst)
            {
                step.amount.SetIfValue(v => explosion.damAmount = v);
                step.armorPenetration.SetIfValue(v => explosion.armorPenetration = v);
                step.applyDamageToNeighbors.SetIfValue(v => explosion.applyDamageToExplosionCellsNeighbors = v);
                step.damageFalloff.SetIfValue(v => explosion.damageFalloff = v);
                step.chanceToStartFire.SetIfValue(v => explosion.chanceToStartFire = v);
            }
            else
            {
                explosion.damAmount = 0;
                explosion.armorPenetration = 0f;
                explosion.applyDamageToExplosionCellsNeighbors = false;
                explosion.damageFalloff = false;
                explosion.chanceToStartFire = 0f;
            }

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
                {
                    explosion.postExplosionGasRadiusOverride = step.postExplosionGasRadiusOverride;
                }
            }

            List<Thing> ignoredThings = null;
            bool ignoreInstigator = step.ignoreInstigator ?? extension.ignoreInstigatorByDefault;
            if (ignoreInstigator && instigator != null)
            {
                ignoredThings = new List<Thing> { instigator };
            }

            SoundDef sound = step.explosionSound ?? props?.soundExplode;
            explosion.StartExplosion(sound, ignoredThings);

            int? scheduledTick = null;
            if (totalDelay > 0)
            {
                int tick = Find.TickManager.TicksGame + Math.Max(0, totalDelay);
                if (tick <= Find.TickManager.TicksGame)
                {
                    tick = Find.TickManager.TicksGame + 1;
                }
                scheduledTick = tick;
            }

            if (scheduledTick.HasValue && StartTickField != null)
            {
                StartTickField.SetValue(explosion, scheduledTick.Value);
            }

            if (hediffBurst)
            {
                if (scheduledTick.HasValue)
                {
                    SequentialExplosionScheduler scheduler = SequentialExplosionScheduler.GetOrCreate(map);
                    if (scheduler != null)
                    {
                        scheduler.QueueHediffBurst(step, center, instigator, weapon, projectileDef, intended, props, extension, scheduledTick.Value);
                    }
                    else
                    {
                        Log.Warning("[Project Manhattan] Unable to queue hediff burst; applying immediately.");
                        ApplyHediffBurst(step, map, center, instigator, extension, props, projectileDef, weapon, intended);
                    }
                }
                else
                {
                    ApplyHediffBurst(step, map, center, instigator, extension, props, projectileDef, weapon, intended);
                }
            }
        }

        internal static void ApplyHediffBurst(SequentialExplosionStep step, Map map, IntVec3 center, Thing instigator, ModExtension_SequentialExplosions extension, ProjectileProperties props, ThingDef projectileDef, ThingDef weapon, Thing intended)
        {
            if (step == null || map == null || !step.HasHediffBurst || step.hediffDef == null)
            {
                return;
            }

            float radius = step.ResolveRadius(props);
            if (radius <= 0f)
            {
                Log.Warning($"[Project Manhattan] Sequential hediff burst skipped (radius <= 0) on {projectileDef?.defName ?? "unknown"}.");
                return;
            }

            float maxSeverity = step.MaxSeverityOrDefault;
            if (maxSeverity <= 0f)
            {
                return;
            }

            float minSeverity = Mathf.Clamp(step.MinSeverityOrDefault, 0f, maxSeverity);
            float minFullRadius = Mathf.Clamp(step.MinFullSeverityRadiusOrDefault, 0f, radius);

            bool affectsMechanoids = step.AffectsMechanoids;
            bool ignoreInstigator = step.ignoreInstigator ?? extension?.ignoreInstigatorByDefault ?? false;
            Pawn instigatorPawn = instigator as Pawn;
            Vector3 centerVector = center.ToVector3Shifted();

            HediffBurstPawnSet.Clear();
            HediffBurstPawnList.Clear();

            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!cell.InBounds(map))
                {
                    continue;
                }

                List<Thing> thingList = map.thingGrid.ThingsListAtFast(cell);
                for (int i = 0; i < thingList.Count; i++)
                {
                    Pawn pawn = thingList[i] as Pawn;
                    if (pawn == null)
                    {
                        continue;
                    }

                    if (!pawn.Spawned || pawn.Destroyed || pawn.Dead || pawn.health == null)
                    {
                        continue;
                    }

                    if (!affectsMechanoids && pawn.RaceProps != null && pawn.RaceProps.IsMechanoid)
                    {
                        continue;
                    }

                    if (ignoreInstigator && pawn == instigatorPawn)
                    {
                        continue;
                    }

                    if (HediffBurstPawnSet.Add(pawn))
                    {
                        HediffBurstPawnList.Add(pawn);
                    }
                }
            }

            if (HediffBurstPawnList.Count == 0)
            {
                HediffBurstPawnSet.Clear();
                return;
            }

            float hediffMax = step.hediffDef.maxSeverity > 0f ? step.hediffDef.maxSeverity : float.PositiveInfinity;

            foreach (Pawn pawn in HediffBurstPawnList)
            {
                Vector3 pawnPos = pawn.DrawPos;
                float distance = Vector3.Distance(centerVector, pawnPos);

                float severity;
                if (radius <= minFullRadius || distance <= minFullRadius)
                {
                    severity = maxSeverity;
                }
                else
                {
                    float clampedDistance = Mathf.Min(distance, radius);
                    float t = Mathf.InverseLerp(minFullRadius, radius, clampedDistance);
                    severity = Mathf.Lerp(maxSeverity, minSeverity, t);
                }

                if (severity <= 0f)
                {
                    continue;
                }

                if (hediffMax < float.PositiveInfinity)
                {
                    severity = Mathf.Min(severity, hediffMax);
                }

                try
                {
                    HealthUtility.AdjustSeverity(pawn, step.hediffDef, severity);
                }
                catch (Exception ex)
                {
                    Log.Error($"[Project Manhattan] Failed to apply sequential hediff burst ({step.hediffDef?.defName ?? "unknown"}) on {pawn?.LabelShort ?? "unknown"}: {ex}");
                }
            }

            HediffBurstPawnSet.Clear();
            HediffBurstPawnList.Clear();
        }
    }
}


