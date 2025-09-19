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
        private static readonly HashSet<Pawn> HediffApplicationPawnSet = new HashSet<Pawn>();
        private static readonly List<Pawn> HediffApplicationPawnList = new List<Pawn>();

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

            if (extension == null)
            {
                return;
            }

            if (!extension.compositeExplosions.NullOrEmpty())
            {
                foreach (SequentialExplosionStep step in extension.compositeExplosions)
                {
                    ScheduleExplosion(step, map, center, instigator, weapon, projectileDef, intended, props, fallbackDamage, fallbackArmorPen, baseDelay, extension);
                }
            }

            if (!extension.hediffApplications.NullOrEmpty())
            {
                foreach (SequentialHediffApplication application in extension.hediffApplications)
                {
                    ScheduleHediffApplication(application, map, center, instigator, projectileDef, props, baseDelay, extension);
                }
            }

            if (!extension.gameConditionApplications.NullOrEmpty())
            {
                foreach (SequentialGameConditionApplication application in extension.gameConditionApplications)
                {
                    ScheduleGameConditionApplication(application, map, center, instigator, projectileDef, props, baseDelay, extension);
                }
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
                    int targetTick = Find.TickManager.TicksGame + Math.Max(1, totalDelay);
                    scheduler.QueueExplosion(step, center, instigator, weapon, projectileDef, intended, props, fallbackDamage, fallbackArmorPen, extension, targetTick);
                    return;
                }

                Log.Warning("[Project Manhattan] Unable to queue sequential explosion with reloadMap; falling back to immediate scheduling.");
            }

            ExecuteExplosionStep(step, map, center, instigator, weapon, projectileDef, intended, props, fallbackDamage, fallbackArmorPen, extension, totalDelay);
        }

        private void ScheduleHediffApplication(SequentialHediffApplication application, Map map, IntVec3 center, Thing instigator, ThingDef projectileDef, ProjectileProperties props, int baseDelay, ModExtension_SequentialExplosions extension)
        {
            if (application == null)
            {
                return;
            }

            int totalDelay = Math.Max(0, baseDelay) + Math.Max(0, application.countdown);
            int currentTick = Find.TickManager.TicksGame;

            if (totalDelay > 0 || application.reloadMap)
            {
                SequentialExplosionScheduler scheduler = SequentialExplosionScheduler.GetOrCreate(map);
                if (scheduler != null)
                {
                    int targetTick = currentTick + Math.Max(1, totalDelay);
                    scheduler.QueueHediffApplication(application, center, instigator, props, projectileDef, extension, targetTick);
                    return;
                }

                Log.Warning("[Project Manhattan] Unable to queue sequential hediff application; applying immediately.");
            }

            ExecuteHediffApplication(application, map, center, instigator, props, projectileDef, extension);
        }

        private void ScheduleGameConditionApplication(SequentialGameConditionApplication application, Map map, IntVec3 center, Thing instigator, ThingDef projectileDef, ProjectileProperties props, int baseDelay, ModExtension_SequentialExplosions extension)
        {
            if (application == null)
            {
                return;
            }

            int totalDelay = Math.Max(0, baseDelay) + Math.Max(0, application.countdown);
            int currentTick = Find.TickManager.TicksGame;

            if (totalDelay > 0)
            {
                SequentialExplosionScheduler scheduler = SequentialExplosionScheduler.GetOrCreate(map);
                if (scheduler != null)
                {
                    int targetTick = currentTick + Math.Max(1, totalDelay);
                    scheduler.QueueGameConditionApplication(application, center, instigator, props, projectileDef, extension, targetTick);
                    return;
                }

                Log.Warning("[Project Manhattan] Unable to queue sequential game condition application; applying immediately.");
            }

            ExecuteGameConditionApplication(application, map, center, instigator, props, projectileDef);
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

            DamageDef damageDef = step.damageDef ?? props?.damageDef;
            if (damageDef == null)
            {
                Log.Warning($"[Project Manhattan] Sequential explosion skipped (missing damageDef) on {projectileDef?.defName ?? "unknown"}.");
                return;
            }

            if (step.explosionEffect != null)
            {
                Effecter effecter = step.explosionEffect.Spawn();
                if (step.explosionEffectLifetimeTicks != 0)
                {
                    map.effecterMaintainer.AddEffecterToMaintain(effecter, center.ToVector3().ToIntVec3(), step.explosionEffectLifetimeTicks);
                }
                else
                {
                    effecter.Trigger(new TargetInfo(center, map), new TargetInfo(center, map));
                    effecter.Cleanup();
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

            step.damageAmount.SetIfValue(v => explosion.damAmount = v);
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

            if (totalDelay > 0 && StartTickField != null)
            {
                int targetTick = Find.TickManager.TicksGame + totalDelay;
                if (targetTick <= Find.TickManager.TicksGame)
                {
                    targetTick = Find.TickManager.TicksGame + 1;
                }

                StartTickField.SetValue(explosion, targetTick);
            }
        }

        internal static void ExecuteHediffApplication(SequentialHediffApplication application, Map map, IntVec3 center, Thing instigator, ProjectileProperties props, ThingDef projectileDef, ModExtension_SequentialExplosions extension)
        {
            if (application == null || map == null)
            {
                return;
            }

            HediffDef hediffDef = application.hediffDef;
            if (hediffDef == null)
            {
                Log.Warning($"[Project Manhattan] Sequential hediff application skipped (missing hediffDef) on {projectileDef?.defName ?? "unknown"}.");
                return;
            }

            float radius = application.ResolveRadius(props);
            if (radius <= 0f)
            {
                Log.Warning($"[Project Manhattan] Sequential hediff application skipped (radius <= 0) on {projectileDef?.defName ?? "unknown"}.");
                return;
            }

            float maxSeverity = application.MaxSeverityOrDefault;
            if (maxSeverity <= 0f)
            {
                return;
            }

            float minSeverity = Mathf.Clamp(application.MinSeverityOrDefault, 0f, maxSeverity);
            float minFullRadius = Mathf.Clamp(application.MinFullSeverityRadiusOrDefault, 0f, radius);

            bool affectsMechanoids = application.AffectsMechanoids;
            bool ignoreInstigator = application.ignoreInstigator ?? extension?.ignoreInstigatorByDefault ?? false;
            Pawn instigatorPawn = instigator as Pawn;

            Vector3 centerVector = center.ToVector3Shifted();
            float radiusSquared = radius * radius;

            HediffApplicationPawnSet.Clear();
            HediffApplicationPawnList.Clear();

            void RegisterPawnIfEligible(Pawn pawn, Vector3 assumedPosition, bool requireSpawned)
            {
                if (pawn == null || pawn.health == null || pawn.Destroyed || pawn.Dead)
                {
                    return;
                }

                Map pawnMap = requireSpawned ? pawn.Map : pawn.MapHeld;
                if (pawnMap != map)
                {
                    return;
                }

                if (requireSpawned && !pawn.Spawned)
                {
                    return;
                }

                if (!affectsMechanoids && pawn.RaceProps != null && pawn.RaceProps.IsMechanoid)
                {
                    return;
                }

                if (ignoreInstigator && pawn == instigatorPawn)
                {
                    return;
                }

                if ((assumedPosition - centerVector).sqrMagnitude > radiusSquared)
                {
                    return;
                }

                if (HediffApplicationPawnSet.Add(pawn))
                {
                    HediffApplicationPawnList.Add(pawn);
                }
            }

            IReadOnlyList<Pawn> pawnsOnMap = map.mapPawns?.AllPawnsSpawned;
            if (pawnsOnMap != null)
            {
                for (int i = 0; i < pawnsOnMap.Count; i++)
                {
                    Pawn pawn = pawnsOnMap[i];
                    RegisterPawnIfEligible(pawn, pawn.DrawPos, true);

                    Thing carriedThing = pawn.carryTracker?.CarriedThing;
                    if (carriedThing is Pawn carriedPawn)
                    {
                        RegisterPawnIfEligible(carriedPawn, pawn.DrawPos, false);
                    }
                }
            }

            if (HediffApplicationPawnList.Count == 0)
            {
                HediffApplicationPawnSet.Clear();
                HediffApplicationPawnList.Clear();
                return;
            }

            float hediffMax = hediffDef.maxSeverity > 0f ? hediffDef.maxSeverity : float.PositiveInfinity;

            for (int i = 0; i < HediffApplicationPawnList.Count; i++)
            {
                Pawn pawn = HediffApplicationPawnList[i];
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
                    HealthUtility.AdjustSeverity(pawn, hediffDef, severity);
                }
                catch (Exception ex)
                {
                    Log.Error($"[Project Manhattan] Failed to apply sequential hediff ({hediffDef?.defName ?? "unknown"}) on {pawn?.LabelShort ?? "unknown"}: {ex}");
                }
            }

            HediffApplicationPawnSet.Clear();
            HediffApplicationPawnList.Clear();
        }

        internal static void ExecuteGameConditionApplication(SequentialGameConditionApplication application, Map map, IntVec3 center, Thing instigator, ProjectileProperties props, ThingDef projectileDef)
        {
            if (application == null || map == null)
            {
                return;
            }

            GameConditionDef gameConditionDef = application.gameConditionDef;
            if (gameConditionDef == null)
            {
                Log.Warning($"[Project Manhattan] Sequential game condition application skipped (missing gameConditionDef) on {projectileDef?.defName ?? "unknown"}.");
                return;
            }

            float chance = application.ChanceFraction;
            if (chance <= 0f)
            {
                return;
            }

            if (chance < 1f && !Rand.Chance(chance))
            {
                return;
            }

            int durationTicks = application.GetDurationTicks();
            if (durationTicks <= 0)
            {
                Log.Warning($"[Project Manhattan] Sequential game condition application skipped (duration <= 0) on {projectileDef?.defName ?? "unknown"}.");
                return;
            }

            GameCondition condition = GameConditionMaker.MakeCondition(gameConditionDef, durationTicks);
            if (condition == null)
            {
                Log.Warning($"[Project Manhattan] Unable to create game condition {gameConditionDef?.defName ?? "unknown"}.");
                return;
            }

            condition.conditionCauser = instigator;
            map.gameConditionManager.RegisterCondition(condition);
        }
    }
}
