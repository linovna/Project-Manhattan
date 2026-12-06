using System;
using System.Collections.Generic;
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
    /// - Projectile_SequentialExplosive (Vanilla): from Explode()
    /// - Projectile_SequentialExplosive (CE): from Impact()
    /// - CompTriggerSwap: When building triggers explosion
    ///
    /// CALLS:
    /// - QueuedEffect.Execute (→ SequentialExplosionLogic): For immediate effects (countdown = 0)
    /// - SequentialExplosionScheduler.Queue: For delayed effects (countdown > 0)
    ///
    /// WORKFLOW:
    /// 1. ProcessSequentialExplosions() is called with ModExtension
    /// 2. Vaporization is executed immediately
    /// 3. For each effect (explosions, hediffs, conditions, letters), a QueuedEffect is built:
    ///    - If countdown = 0: QueuedEffect.Execute()
    ///    - If countdown > 0: SequentialExplosionScheduler.Queue()
    /// The projectile's own explosionDelay must be 0 (checked by the extension's ConfigErrors): every delay is a countdown.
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

            if (extension.vaporization != null)
            {
                SequentialExplosionLogic.ExecuteVaporization(extension.vaporization, map, center, instigator, projectileDef);
            }

            SequentialExplosionScheduler scheduler = map.GetComponent<SequentialExplosionScheduler>();

            void Process<TApplication, TEffect>(List<TApplication> applications, Func<TApplication, int> countdown)
                where TApplication : class
                where TEffect : QueuedEffect<TApplication>, new()
            {
                if (applications.NullOrEmpty())
                {
                    return;
                }
                for (int i = 0; i < applications.Count; i++)
                {
                    TApplication application = applications[i];
                    if (application == null)
                    {
                        continue;
                    }

                    TEffect effect = new TEffect
                    {
                        application = application,
                        index = i,
                        center = center,
                        instigator = instigator,
                        projectileDef = projectileDef,
                        extension = extension
                    };
                    if (effect is QueuedExplosion explosion)
                    {
                        explosion.weapon = weapon;
                        explosion.intended = intended;
                    }

                    int delay = Math.Max(0, countdown(application));
                    if (delay == 0)
                    {
                        effect.Execute(map);
                        continue;
                    }

                    effect.triggerTick = Find.TickManager.TicksGame + delay;
                    scheduler.Queue(effect);
                }
            }

            Process<ExplosionApplication, QueuedExplosion>(extension.compositeExplosions, a => a.countdown);
            Process<HediffApplication, QueuedHediffApplication>(extension.hediffApplications, a => a.countdown);
            Process<GameConditionApplication, QueuedGameConditionApplication>(extension.gameConditionApplications, a => a.countdown);
            Process<LetterApplication, QueuedLetterApplication>(extension.letterApplications, a => a.countdown);
        }
    }
}
