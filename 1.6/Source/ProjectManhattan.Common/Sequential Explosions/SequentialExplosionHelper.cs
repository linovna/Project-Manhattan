using System;
using System.Linq;
using RimWorld;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Orchestration layer for sequential explosions system.
    /// 
    /// ROLE IN ARCHITECTURE:
    /// - Main entry point for processing sequential explosions
    /// - Decides whether effects execute immediately or get scheduled
    /// - Bridges between projectile classes and execution/scheduling logic
    /// 
    /// CALLED BY:
    /// - Projectile_SequentialExplosive (Vanilla): After base.Explode()
    /// - Projectile_SequentialExplosive (CE): After base.Impact()
    /// - CompTriggerSwap: When building triggers explosion
    /// 
    /// CALLS:
    /// - SequentialExplosionScheduler: For delayed effects (countdown > 0)
    /// - SequentialExplosionLogic: For immediate effects (countdown = 0)
    /// 
    /// WORKFLOW:
    /// 1. ProcessSequentialExplosions() is called with ModExtension
    /// 2. For each effect type (explosions, hediffs, conditions, letters):
    ///    - If countdown = 0: Call SequentialExplosionLogic.Execute...()
    ///    - If countdown > 0: Call SequentialExplosionScheduler.Queue...()
    /// </summary>
    public static class SequentialExplosionHelper
    {
        public static void ProcessSequentialExplosions(
            Map map,
            IntVec3 center,
            Thing instigator,
            ThingDef weapon,
            Thing intended,
            ThingDef projectileDef,
            ModExtension_SequentialExplosions extension)
        {
            if (extension == null || map == null)
            {
                return;
            }

            ProjectileProperties props = projectileDef?.projectile;
            int baseDelay = props?.explosionDelay ?? 0;

            // Execute vaporization immediately
            VaporizationApplication vaporization = extension.vaporization?.FirstOrDefault();
            if (vaporization != null)
            {
                SequentialExplosionLogic.ExecuteVaporization(vaporization, map, center, instigator, projectileDef, extension);
            }

            SequentialExplosionScheduler scheduler = null;

            // Schedule composite explosions
            if (!extension.compositeExplosions.NullOrEmpty())
            {
                for (int i = 0; i < extension.compositeExplosions.Count; i++)
                {
                    ScheduleExplosion(extension.compositeExplosions[i], i, map, ref scheduler, center, instigator, weapon, projectileDef, intended, baseDelay, extension);
                }
            }

            // Schedule hediff applications
            if (!extension.hediffApplications.NullOrEmpty())
            {
                for (int i = 0; i < extension.hediffApplications.Count; i++)
                {
                    ScheduleHediffApplication(extension.hediffApplications[i], i, map, ref scheduler, center, instigator, projectileDef, props, baseDelay, extension);
                }
            }

            // Schedule game condition applications
            if (!extension.gameConditionApplications.NullOrEmpty())
            {
                for (int i = 0; i < extension.gameConditionApplications.Count; i++)
                {
                    ScheduleGameConditionApplication(extension.gameConditionApplications[i], i, map, ref scheduler, center, instigator, projectileDef, props, baseDelay, extension);
                }
            }

            // Schedule letter applications
            if (!extension.letterApplications.NullOrEmpty())
            {
                for (int i = 0; i < extension.letterApplications.Count; i++)
                {
                    ScheduleLetterApplication(extension.letterApplications[i], i, map, ref scheduler, center, instigator, projectileDef, baseDelay, extension);
                }
            }
        }

        #region Scheduling Methods

        private static void ScheduleExplosion(ExplosionApplication step, int stepIndex, Map map, ref SequentialExplosionScheduler scheduler, IntVec3 center, Thing instigator, ThingDef weapon, ThingDef projectileDef, Thing intended, int baseDelay, ModExtension_SequentialExplosions extension)
        {
            if (step == null)
                return;

            int totalDelay = Math.Max(0, baseDelay) + Math.Max(0, step.countdown);
            if (totalDelay <= 0)
            {
                SequentialExplosionLogic.ExecuteExplosionStep(step, map, center, instigator, weapon, projectileDef, intended, extension);
                return;
            }

            if (scheduler == null)
            {
                scheduler = SequentialExplosionScheduler.GetOrCreate(map);
            }

            if (scheduler != null)
            {
                int triggerTick = Find.TickManager.TicksGame + Math.Max(1, totalDelay);
                scheduler.QueueExplosion(step, stepIndex, center, instigator, weapon, projectileDef, intended, extension, triggerTick);
            }
            else
            {
                Log.Warning("[Project Manhattan] Unable to queue sequential explosion; applying immediately.");
                SequentialExplosionLogic.ExecuteExplosionStep(step, map, center, instigator, weapon, projectileDef, intended, extension);
            }
        }

        private static void ScheduleHediffApplication(HediffApplication application, int applicationIndex, Map map, ref SequentialExplosionScheduler scheduler, IntVec3 center, Thing instigator, ThingDef projectileDef, ProjectileProperties props, int baseDelay, ModExtension_SequentialExplosions extension)
        {
            if (application == null)
            {
                return;
            }

            int totalDelay = Math.Max(0, baseDelay) + Math.Max(0, application.countdown);
            if (totalDelay <= 0)
            {
                SequentialExplosionLogic.ExecuteHediffApplication(application, map, center, instigator, props, projectileDef, extension);
                return;
            }

            if (scheduler == null)
            {
                scheduler = SequentialExplosionScheduler.GetOrCreate(map);
            }

            if (scheduler != null)
            {
                int targetTick = Find.TickManager.TicksGame + Math.Max(1, totalDelay);
                scheduler.QueueHediffApplication(application, applicationIndex, center, instigator, props, projectileDef, extension, targetTick);
            }
            else
            {
                Log.Warning("[Project Manhattan] Unable to queue sequential hediff application; applying immediately.");
                SequentialExplosionLogic.ExecuteHediffApplication(application, map, center, instigator, props, projectileDef, extension);
            }
        }

        private static void ScheduleGameConditionApplication(GameConditionApplication application, int applicationIndex, Map map, ref SequentialExplosionScheduler scheduler, IntVec3 center, Thing instigator, ThingDef projectileDef, ProjectileProperties props, int baseDelay, ModExtension_SequentialExplosions extension)
        {
            if (application == null)
            {
                return;
            }

            int totalDelay = Math.Max(0, baseDelay) + Math.Max(0, application.countdown);
            if (totalDelay <= 0)
            {
                SequentialExplosionLogic.ExecuteGameConditionApplication(application, map, center, instigator, props, projectileDef);
                return;
            }

            if (scheduler == null)
            {
                scheduler = SequentialExplosionScheduler.GetOrCreate(map);
            }

            if (scheduler != null)
            {
                int targetTick = Find.TickManager.TicksGame + Math.Max(1, totalDelay);
                scheduler.QueueGameConditionApplication(application, applicationIndex, center, instigator, props, projectileDef, extension, targetTick);
            }
            else
            {
                Log.Warning("[Project Manhattan] Unable to queue sequential game condition application; applying immediately.");
                SequentialExplosionLogic.ExecuteGameConditionApplication(application, map, center, instigator, props, projectileDef);
            }
        }

        private static void ScheduleLetterApplication(LetterApplication application, int applicationIndex, Map map, ref SequentialExplosionScheduler scheduler, IntVec3 center, Thing instigator, ThingDef projectileDef, int baseDelay, ModExtension_SequentialExplosions extension)
        {
            if (application == null)
            {
                return;
            }

            int totalDelay = Math.Max(0, baseDelay) + Math.Max(0, application.countdown);
            if (totalDelay <= 0)
            {
                SequentialExplosionLogic.ExecuteLetterApplication(application, map, center, instigator, projectileDef);
                return;
            }

            if (scheduler == null)
            {
                scheduler = SequentialExplosionScheduler.GetOrCreate(map);
            }

            if (scheduler != null)
            {
                int targetTick = Find.TickManager.TicksGame + Math.Max(1, totalDelay);
                scheduler.QueueLetterApplication(application, applicationIndex, center, instigator, projectileDef, extension, targetTick);
            }
            else
            {
                Log.Warning("[Project Manhattan] Unable to queue sequential letter application; applying immediately.");
                SequentialExplosionLogic.ExecuteLetterApplication(application, map, center, instigator, projectileDef);
            }
        }

        #endregion
    }
}
