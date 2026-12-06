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
        private static readonly List<Pawn> HediffApplicationPawnList = new List<Pawn>();
        private static readonly List<float> HediffApplicationDistanceList = new List<float>();
        private static readonly HashSet<Thing> VaporizationListed = new HashSet<Thing>();
        private static readonly List<Thing> HeldThingsBuffer = new List<Thing>();

        /// <summary>True while a vaporization destroys things (lets their comps tell it from a regular despawn).</summary>
        public static bool Vaporizing { get; private set; }

        #region Explosion Execution

        public static void ExecuteExplosionStep(ExplosionApplication step, Map map, IntVec3 center, Thing instigator, ThingDef weapon, ThingDef projectileDef, Thing intended)
        {
            if (step == null || map == null)
            {
                return;
            }

            DamageDef damageDef = step.damageDef;

            if (step.explosionEffect != null)
            {
                Effecter effecter = step.explosionEffect.Spawn();
                effecter.Trigger(new TargetInfo(center, map), new TargetInfo(center, map));
                effecter.Cleanup();
            }

            if (step.cloudMote != null)
            {
                Mote cloud = (Mote)ThingMaker.MakeThing(step.cloudMote);
                cloud.exactPosition = center.ToVector3Shifted();
                GenSpawn.Spawn(cloud, center, map);
            }

            Explosion explosion = (Explosion)GenSpawn.Spawn(ThingDefOf.Explosion, center, map);

            float propagationDefault = damageDef.expolosionPropagationSpeed > 0f ? damageDef.expolosionPropagationSpeed : 1f;

            explosion.radius = step.ResolveRadius();
            explosion.damType = damageDef;
            explosion.damAmount = Mathf.Max(0, step.damageAmount ?? damageDef.defaultDamage);
            explosion.armorPenetration = Mathf.Max(0f, step.armorPenetration ?? (damageDef.defaultArmorPenetration >= 0f ? damageDef.defaultArmorPenetration : 0f));
            explosion.chanceToStartFire = Mathf.Clamp01(step.chanceToStartFire ?? damageDef.igniteCellChance);
            explosion.damageFalloff = step.damageFalloff ?? false;
            explosion.screenShakeFactor = step.screenShakeFactor ?? 1f; // GenExplosion's default
            explosion.propagationSpeed = Mathf.Max(0f, step.propagationSpeed ?? propagationDefault);
            explosion.doSoundEffects = step.doSoundEffects ?? true;
            explosion.doVisualEffects = step.doVisualEffects ?? true;
            explosion.instigator = instigator;
            explosion.weapon = weapon;
            explosion.projectile = projectileDef;
            explosion.intendedTarget = intended;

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
            if (step.postExplosionSpawnChance.HasValue)
            {
                explosion.postExplosionSpawnChance = step.postExplosionSpawnChance.Value;
            }
            if (step.postExplosionSpawnThingCount.HasValue)
            {
                explosion.postExplosionSpawnThingCount = step.postExplosionSpawnThingCount.Value;
            }

            SoundDef sound = step.explosionSound ?? damageDef.soundExplosion;
            explosion.StartExplosion(sound, null);

            step.filthScatter?.Scatter(map, center);
        }

        #endregion

        #region Hediff Application

        /// <summary>
        /// Applies the hediff to every pawn within the radius (horizontal distance from the center), carried pawns
        /// included (at their carrier's position). Severity drops with distance when severityFalloff is set.
        /// </summary>
        public static void ExecuteHediffApplication(HediffApplication application, Map map, IntVec3 center)
        {
            if (application == null || map == null)
            {
                return;
            }

            HediffDef hediffDef = application.hediffDef;
            float radius = application.radius;
            if (radius <= 0f)
            {
                return;
            }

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
            bool applyToxicResistance = application.UseToxicResistance;
            float hediffMax = hediffDef.maxSeverity > 0f ? hediffDef.maxSeverity : float.PositiveInfinity;
            float radiusSquared = radius * radius;

            // Targets (and their distance) listed first: applying a hediff can kill a pawn, which changes the pawn list.
            HediffApplicationPawnList.Clear();
            HediffApplicationDistanceList.Clear();
            IReadOnlyList<Pawn> pawnsOnMap = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawnsOnMap.Count; i++)
            {
                Pawn pawn = pawnsOnMap[i];
                float distanceSquared = (pawn.Position - center).LengthHorizontalSquared;
                if (distanceSquared > radiusSquared)
                {
                    continue;
                }
                float distance = Mathf.Sqrt(distanceSquared);
                AddHediffTarget(pawn, distance, affectsMechanoids);
                if (pawn.carryTracker?.CarriedThing is Pawn carriedPawn)
                {
                    AddHediffTarget(carriedPawn, distance, affectsMechanoids);
                }
            }

            for (int i = 0; i < HediffApplicationPawnList.Count; i++)
            {
                Pawn pawn = HediffApplicationPawnList[i];
                if (pawn.Dead || pawn.Destroyed)
                {
                    continue;
                }
                float distance = HediffApplicationDistanceList[i];

                float severity;
                if (!useFalloff)
                {
                    severity = fixedSeverity;
                }
                else if (distance <= minFullRadius)
                {
                    severity = maxSeverity;
                }
                else
                {
                    severity = Mathf.Lerp(maxSeverity, minSeverity, Mathf.InverseLerp(minFullRadius, radius, distance));
                }

                if (applyToxicResistance)
                {
                    severity *= RadiationUtility.ExposureFactor(pawn);
                }

                if (severity <= 0f)
                {
                    continue;
                }

                HealthUtility.AdjustSeverity(pawn, hediffDef, Mathf.Min(severity, hediffMax));
            }

            HediffApplicationPawnList.Clear();
            HediffApplicationDistanceList.Clear();
        }

        private static void AddHediffTarget(Pawn pawn, float distance, bool affectsMechanoids)
        {
            if (pawn.health == null || pawn.Dead)
            {
                return;
            }
            if (!affectsMechanoids && pawn.RaceProps.IsMechanoid)
            {
                return;
            }
            HediffApplicationPawnList.Add(pawn);
            HediffApplicationDistanceList.Add(distance);
        }

        #endregion

        #region Game Condition Application

        public static void ExecuteGameConditionApplication(GameConditionApplication application, Map map)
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

            // A second detonation while the condition is still active lengthens it instead of stacking a duplicate
            // (two fallouts at once would double the irradiation and the sky overlays).
            GameCondition existing = map.gameConditionManager.GetActiveCondition(gameConditionDef);
            if (existing != null)
            {
                if (!existing.Permanent && durationTicks > existing.TicksLeft)
                {
                    existing.TicksLeft = durationTicks;
                }
                return;
            }

            // No conditionCauser: the instigator (mortar, ammunition, reactor) is usually destroyed or irrelevant.
            map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(gameConditionDef, durationTicks));
        }

        #endregion

        #region Letter Application

        public static void ExecuteLetterApplication(LetterApplication application, Map map, IntVec3 center)
        {
            if (application == null || map == null)
            {
                return;
            }

            Find.LetterStack.ReceiveLetter(application.letterTitle.Translate(), application.letterText.Translate(),
                application.LetterTypeOrDefault, new TargetInfo(center, map));
        }

        #endregion

        #region Vaporization

        /// <summary>
        /// Kills every pawn and destroys every thing in the radius.
        /// Pawns are killed (death letters, mourning), their corpses and dropped gear are left to the explosions that follow
        /// (or vanish with destroyIndestructible). Pawns inside a container (cryptosleep casket, shuttle, transport pod,
        /// holding platform...) or carried by a pawn are killed too before their container vanishes. Buildings with a
        /// CompTriggerSwap (the reactor) trigger their swap instead: meltdown and radioactive wreck.
        /// With removeRoofs, every roof in the radius goes too, mountain roofs included (no collapse, no debris).
        /// </summary>
        public static void ExecuteVaporization(VaporizationApplication application, Map map, IntVec3 center, Thing instigator, ThingDef projectileDef)
        {
            if (application == null || map == null)
            {
                return;
            }

            float radius = application.ResolveRadius();
            bool forceDestroy = application.destroyIndestructible;
            DamageInfo damageInfo = new DamageInfo(DamageDefOf.Bomb, 9999f, 9999f, -1f, instigator, null, projectileDef);

            // Everything in the radius, listed before anything is touched: what appears during the vaporization (corpses,
            // dropped gear, a reactor's wreck) is left alone. The shared set is emptied before anything is destroyed: a
            // vaporized reactor melts down, and a meltdown could vaporize too (re-entrant call).
            List<Thing> targets = new List<Thing>();
            HashSet<Thing> listed = VaporizationListed;
            listed.Clear();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!cell.InBounds(map))
                {
                    continue;
                }
                if (application.removeRoofs && cell.Roofed(map))
                {
                    map.roofGrid.SetRoof(cell, null);
                }
                List<Thing> thingsAtCell = cell.GetThingList(map);
                for (int i = 0; i < thingsAtCell.Count; i++)
                {
                    if (listed.Add(thingsAtCell[i]))
                    {
                        targets.Add(thingsAtCell[i]);
                    }
                }
            }
            listed.Clear();

            List<Pawn> occupants = new List<Pawn>();
            bool wasVaporizing = Vaporizing;
            Vaporizing = true;
            try
            {
                DestroyTargets(targets, occupants, damageInfo, forceDestroy);
            }
            finally
            {
                Vaporizing = wasVaporizing;
            }
        }

        private static void DestroyTargets(List<Thing> targets, List<Pawn> occupants, DamageInfo damageInfo, bool forceDestroy)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                Thing thing = targets[i];
                if (thing == null || thing.Destroyed)
                {
                    continue;
                }

                if (thing is Pawn pawn)
                {
                    if (pawn.carryTracker?.CarriedThing is Pawn carried && !carried.Dead)
                    {
                        carried.Kill(damageInfo);
                    }
                    if (!pawn.Dead)
                    {
                        pawn.Kill(damageInfo);
                    }
                    if (forceDestroy && pawn.Corpse != null && !pawn.Corpse.Destroyed)
                    {
                        pawn.Corpse.Destroy(DestroyMode.Vanish);
                    }
                    continue;
                }

                if (!thing.def.destroyable && !forceDestroy)
                {
                    continue;
                }

                if (thing.TryGetComp<CompTriggerSwap>() is CompTriggerSwap swap && swap.TryForceTrigger())
                {
                    continue;
                }

                KillOccupants(thing, damageInfo, occupants);
                thing.Destroy(DestroyMode.Vanish);
            }
        }

        /// <summary>Kills the pawns held by a thing or by its comps (any depth), so they don't vanish without dying.</summary>
        private static void KillOccupants(Thing container, DamageInfo damageInfo, List<Pawn> buffer)
        {
            buffer.Clear();
            if (container is IThingHolder holder)
            {
                AddHeldPawns(holder, buffer);
            }
            if (container is ThingWithComps withComps)
            {
                List<ThingComp> comps = withComps.AllComps;
                for (int i = 0; i < comps.Count; i++)
                {
                    if (comps[i] is IThingHolder compHolder)
                    {
                        AddHeldPawns(compHolder, buffer);
                    }
                }
            }
            for (int i = 0; i < buffer.Count; i++)
            {
                Pawn occupant = buffer[i];
                if (!occupant.Dead && !occupant.Destroyed)
                {
                    occupant.Kill(damageInfo);
                }
            }
            buffer.Clear();
        }

        private static void AddHeldPawns(IThingHolder holder, List<Pawn> into)
        {
            List<Thing> held = HeldThingsBuffer;
            held.Clear();
            ThingOwnerUtility.GetAllThingsRecursively(holder, held, true, null);
            for (int i = 0; i < held.Count; i++)
            {
                if (held[i] is Pawn pawn && !into.Contains(pawn))
                {
                    into.Add(pawn);
                }
            }
            held.Clear();
        }

        #endregion
    }
}
