using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Core execution engine for sequential explosions system.
    /// 
    /// ROLE IN ARCHITECTURE:
    /// - Contains all static Execute... methods that perform actual effects
    /// - Pure logic layer with no scheduling or orchestration
    /// - Shared between Vanilla and Combat Extended versions (in Common library)
    /// 
    /// CALLED BY:
    /// - SequentialExplosionHelper: For immediate execution (countdown = 0)
    /// - SequentialExplosionScheduler: For delayed execution when trigger tick is reached
    /// 
    /// METHODS:
    /// - ExecuteExplosionStep: Creates and configures Explosion objects
    /// - ExecuteHediffApplication: Applies hediffs to pawns in radius
    /// - ExecuteGameConditionApplication: Adds game conditions to map
    /// - ExecuteLetterApplication: Sends letters to player
    /// - ExecuteVaporization: Destroys all things in radius
    /// 
    /// WORKFLOW:
    /// Execute... method → Reads configuration → Performs effect on map
    /// </summary>
    public static class SequentialExplosionLogic
    {
        private static readonly HashSet<Pawn> HediffApplicationPawnSet = new HashSet<Pawn>();
        private static readonly List<Pawn> HediffApplicationPawnList = new List<Pawn>();

        #region Explosion Execution

        public static void ExecuteExplosionStep(ExplosionApplication step, Map map, IntVec3 center, Thing instigator, ThingDef weapon, ThingDef projectileDef, Thing intended, ModExtension_SequentialExplosions extension)
        {
            if (step == null || map == null)
            {
                return;
            }

            float radius = step.ResolveRadius();
            DamageDef damageDef = step.damageDef;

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

            int damageAmount = Mathf.Max(0, step.damageAmount ?? damageDef.defaultDamage);
            float armorPenetration = Mathf.Max(0f, step.armorPenetration ?? (damageDef.defaultArmorPenetration >= 0f ? damageDef.defaultArmorPenetration : 0f));
            float chanceToStartFire = Mathf.Clamp01(step.chanceToStartFire ?? damageDef.igniteCellChance);
            bool damageFalloff = step.damageFalloff ?? false;
            bool applyDamageToNeighbors = step.applyDamageToNeighbors ?? false;

            float propagationDefault = damageDef.expolosionPropagationSpeed > 0f ? damageDef.expolosionPropagationSpeed : 1f;
            float propagationSpeed = Mathf.Max(0f, step.propagationSpeed ?? propagationDefault);
            float screenShakeFactor = step.screenShakeFactor ?? 0f;
            float excludeRadius = Mathf.Max(0f, step.excludeRadius ?? 0f);
            bool doSoundEffects = step.doSoundEffects ?? true;
            bool doVisualEffects = step.doVisualEffects ?? true;

            explosion.radius = radius;
            explosion.damType = damageDef;
            explosion.damAmount = damageAmount;
            explosion.armorPenetration = armorPenetration;
            explosion.applyDamageToExplosionCellsNeighbors = applyDamageToNeighbors;
            explosion.chanceToStartFire = chanceToStartFire;
            explosion.damageFalloff = damageFalloff;
            explosion.screenShakeFactor = screenShakeFactor;
            explosion.propagationSpeed = propagationSpeed;
            explosion.excludeRadius = excludeRadius;
            explosion.doSoundEffects = doSoundEffects;
            explosion.doVisualEffects = doVisualEffects;
            explosion.instigator = instigator;
            explosion.weapon = weapon;
            explosion.projectile = projectileDef;
            explosion.intendedTarget = intended;

            step.preExplosionSpawnThingDef.SetIfNotNull(v => explosion.preExplosionSpawnThingDef = v);
            step.preExplosionSpawnChance.SetIfValue(v => explosion.preExplosionSpawnChance = v);
            step.preExplosionSpawnThingCount.SetIfValue(v => explosion.preExplosionSpawnThingCount = v);
            step.preExplosionSpawnSingleThingDef.SetIfNotNull(v => explosion.preExplosionSpawnSingleThingDef = v);
            step.postExplosionSpawnThingDef.SetIfNotNull(v => explosion.postExplosionSpawnThingDef = v);
            step.postExplosionSpawnThingDefWater.SetIfNotNull(v => explosion.postExplosionSpawnThingDefWater = v);
            step.postExplosionSpawnChance.SetIfValue(v => explosion.postExplosionSpawnChance = v);
            step.postExplosionSpawnThingCount.SetIfValue(v => explosion.postExplosionSpawnThingCount = v);
            step.postExplosionSpawnSingleThingDef.SetIfNotNull(v => explosion.postExplosionSpawnSingleThingDef = v);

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
            bool ignoreInstigator = step.ignoreInstigator ?? extension?.ignoreInstigatorByDefault ?? false;
            if (ignoreInstigator && instigator != null)
            {
                ignoredThings = new List<Thing> { instigator };
            }

            SoundDef sound = step.explosionSound ?? damageDef.soundExplosion;
            explosion.StartExplosion(sound, ignoredThings);
        }

        #endregion

        #region Hediff Application

        public static void ExecuteHediffApplication(HediffApplication application, Map map, IntVec3 center, Thing instigator, ProjectileProperties props, ThingDef projectileDef, ModExtension_SequentialExplosions extension)
        {
            if (application == null || map == null)
            {
                return;
            }

            HediffDef hediffDef = application.hediffDef;
            float radius = application.ResolveRadius(props);

            bool useFalloff = application.SeverityFalloffEnabled;

            float maxSeverity = 0f;
            float minSeverity = 0f;
            float minFullRadius = 0f;
            float fixedSeverity = 0f;

            if (useFalloff)
            {
                maxSeverity = application.MaxSeverityOrDefault;
                if (maxSeverity <= 0f)
                {
                    return;
                }

                minSeverity = Mathf.Clamp(application.MinSeverityOrDefault, 0f, maxSeverity);
                minFullRadius = Mathf.Clamp(application.MinFullSeverityRadiusOrDefault, 0f, radius);
            }
            else
            {
                fixedSeverity = Mathf.Max(0f, application.SeverityOrDefault);
                if (fixedSeverity <= 0f)
                {
                    return;
                }
            }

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

            if (radius > 0f && radius <= GenRadial.MaxRadialPatternRadius)
            {
                foreach (Thing thing in GenRadial.RadialDistinctThingsAround(center, map, radius, true))
                {
                    if (thing is Pawn pawn)
                    {
                        Vector3 pawnPosition = pawn.DrawPos;
                        RegisterPawnIfEligible(pawn, pawnPosition, true);
                        Thing carriedThing = pawn.carryTracker?.CarriedThing;
                        if (carriedThing is Pawn carriedPawn)
                        {
                            RegisterPawnIfEligible(carriedPawn, pawnPosition, false);
                        }
                    }
                }
            }
            else
            {
                IReadOnlyList<Pawn> pawnsOnMap = map.mapPawns?.AllPawnsSpawned;
                if (pawnsOnMap != null)
                {
                    for (int i = 0; i < pawnsOnMap.Count; i++)
                    {
                        Pawn pawn = pawnsOnMap[i];
                        Vector3 pawnPosition = pawn.DrawPos;
                        RegisterPawnIfEligible(pawn, pawnPosition, true);
                        Thing carriedThing = pawn.carryTracker?.CarriedThing;
                        if (carriedThing is Pawn carriedPawn)
                        {
                            RegisterPawnIfEligible(carriedPawn, pawnPosition, false);
                        }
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
            bool applyToxicResistance = application.UseToxicResistance;

            for (int i = 0; i < HediffApplicationPawnList.Count; i++)
            {
                Pawn pawn = HediffApplicationPawnList[i];
                Vector3 pawnPos = pawn.DrawPos;
                float distance = Vector3.Distance(centerVector, pawnPos);

                float severity;
                if (useFalloff)
                {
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
                }
                else
                {
                    severity = fixedSeverity;
                }

                if (applyToxicResistance)
                {
                    float toxicResistance = pawn.GetStatValue(StatDefOf.ToxicResistance);
                    float environmentResistance = pawn.GetStatValue(StatDefOf.ToxicEnvironmentResistance);
                    float resistanceFactor = Mathf.Max(0f, 1f - toxicResistance) * Mathf.Max(0f, 1f - environmentResistance);
                    severity *= resistanceFactor;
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

        #endregion

        #region Game Condition Application

        public static void ExecuteGameConditionApplication(GameConditionApplication application, Map map, IntVec3 center, Thing instigator, ProjectileProperties props, ThingDef projectileDef)
        {
            if (application == null || map == null)
            {
                return;
            }

            GameConditionDef gameConditionDef = application.gameConditionDef;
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

            GameCondition condition = GameConditionMaker.MakeCondition(gameConditionDef, durationTicks);

            condition.conditionCauser = instigator;
            map.gameConditionManager.RegisterCondition(condition);
        }

        #endregion

        #region Letter Application

        public static void ExecuteLetterApplication(LetterApplication application, Map map, IntVec3 center, Thing instigator, ThingDef projectileDef)
        {
            if (application == null || map == null)
            {
                return;
            }

            LetterDef letterDef = application.LetterTypeOrDefault;

            try
            {
                string translatedTitle = application.letterTitle.Translate();
                string translatedText = application.letterText.Translate();
                Find.LetterStack.ReceiveLetter(translatedTitle, translatedText, letterDef, new TargetInfo(center, map));
            }
            catch (Exception ex)
            {
                Log.Error($"[Project Manhattan] Failed to send sequential letter on {projectileDef?.defName ?? "unknown"}: {ex}");
            }
        }

        #endregion

        #region Vaporization

        public static void ExecuteVaporization(VaporizationApplication application, Map map, IntVec3 center, Thing instigator, ThingDef projectileDef, ModExtension_SequentialExplosions extension)
        {
            if (application == null || map == null)
            {
                return;
            }

            float radius = application.ResolveRadius();
            bool forceDestroy = application.destroyIndestructible;

            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!cell.InBounds(map))
                {
                    continue;
                }

                List<Thing> thingsAtCell = cell.GetThingList(map);

                for (int i = thingsAtCell.Count - 1; i >= 0; i--)
                {
                    Thing thing = thingsAtCell[i];

                    if (thing == null || thing.Destroyed)
                    {
                        continue;
                    }

                    if (thing is Pawn pawn)
                    {
                        if (!pawn.Dead)
                        {
                            DamageInfo damageInfo = new DamageInfo(
                                DamageDefOf.Bomb,
                                9999f,
                                9999f,
                                -1f,
                                instigator,
                                null,
                                projectileDef
                            );
                            pawn.Kill(damageInfo);
                        }
                        if (forceDestroy && pawn.Corpse != null && !pawn.Corpse.Destroyed)
                        {
                            pawn.Corpse.Destroy(DestroyMode.Vanish);
                        }
                    }
                    else
                    {
                        if (thing.def.destroyable || forceDestroy)
                        {
                            thing.Destroy(DestroyMode.Vanish);
                        }
                    }
                }
            }
        }

        #endregion
    }
}
