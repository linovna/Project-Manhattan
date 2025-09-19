using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    public class SequentialExplosionScheduler : MapComponent
    {
        private readonly List<QueuedExplosion> queuedExplosions = new List<QueuedExplosion>();
        private readonly List<QueuedHediffApplication> queuedHediffApplications = new List<QueuedHediffApplication>();
        private readonly List<QueuedGameConditionApplication> queuedGameConditionApplications = new List<QueuedGameConditionApplication>();

        public SequentialExplosionScheduler(Map map) : base(map)
        {
        }

        public override void MapComponentTick()
        {
            if (queuedExplosions.Count == 0 && queuedHediffApplications.Count == 0 && queuedGameConditionApplications.Count == 0)
            {
                return;
            }

            int currentTick = Find.TickManager.TicksGame;

            for (int i = queuedExplosions.Count - 1; i >= 0; i--)
            {
                QueuedExplosion queued = queuedExplosions[i];
                if (currentTick < queued.triggerTick)
                {
                    continue;
                }

                queuedExplosions.RemoveAt(i);

                if (queued.step == null)
                {
                    continue;
                }

                Projectile_SequentialExplosive.ExecuteExplosionStep(
                    queued.step,
                    map,
                    queued.center,
                    queued.instigator,
                    queued.weapon,
                    queued.projectileDef,
                    queued.intended,
                    queued.props,
                    queued.fallbackDamage,
                    queued.fallbackArmorPen,
                    queued.extension,
                    0);
            }

            for (int i = queuedHediffApplications.Count - 1; i >= 0; i--)
            {
                QueuedHediffApplication queued = queuedHediffApplications[i];
                if (currentTick < queued.triggerTick)
                {
                    continue;
                }

                queuedHediffApplications.RemoveAt(i);

                if (queued.application == null)
                {
                    continue;
                }

                Projectile_SequentialExplosive.ExecuteHediffApplication(
                    queued.application,
                    map,
                    queued.center,
                    queued.instigator,
                    queued.props,
                    queued.projectileDef,
                    queued.extension);
            }

            for (int i = queuedGameConditionApplications.Count - 1; i >= 0; i--)
            {
                QueuedGameConditionApplication queued = queuedGameConditionApplications[i];
                if (currentTick < queued.triggerTick)
                {
                    continue;
                }

                queuedGameConditionApplications.RemoveAt(i);

                if (queued.application == null)
                {
                    continue;
                }

                Projectile_SequentialExplosive.ExecuteGameConditionApplication(
                    queued.application,
                    map,
                    queued.center,
                    queued.instigator,
                    queued.props,
                    queued.projectileDef);
            }
        }

        public static SequentialExplosionScheduler GetOrCreate(Map map)
        {
            if (map == null)
            {
                return null;
            }

            SequentialExplosionScheduler component = map.GetComponent<SequentialExplosionScheduler>();
            if (component != null)
            {
                return component;
            }

            component = new SequentialExplosionScheduler(map);
            map.components.Add(component);
            component.FinalizeInit();
            return component;
        }

        public void QueueExplosion(SequentialExplosionStep step, IntVec3 center, Thing instigator, ThingDef weapon, ThingDef projectileDef, Thing intended, ProjectileProperties props, int fallbackDamage, float fallbackArmorPen, ModExtension_SequentialExplosions extension, int triggerTick)
        {
            if (step == null)
            {
                return;
            }

            queuedExplosions.Add(new QueuedExplosion
            {
                triggerTick = triggerTick,
                step = step,
                center = center,
                instigator = instigator,
                weapon = weapon,
                projectileDef = projectileDef,
                intended = intended,
                props = props,
                fallbackDamage = fallbackDamage,
                fallbackArmorPen = fallbackArmorPen,
                extension = extension
            });
        }

        public void QueueHediffApplication(SequentialHediffApplication application, IntVec3 center, Thing instigator, ProjectileProperties props, ThingDef projectileDef, ModExtension_SequentialExplosions extension, int triggerTick)
        {
            if (application == null)
            {
                return;
            }

            queuedHediffApplications.Add(new QueuedHediffApplication
            {
                triggerTick = triggerTick,
                application = application,
                center = center,
                instigator = instigator,
                props = props,
                projectileDef = projectileDef,
                extension = extension
            });
        }

        public void QueueGameConditionApplication(SequentialGameConditionApplication application, IntVec3 center, Thing instigator, ProjectileProperties props, ThingDef projectileDef, ModExtension_SequentialExplosions extension, int triggerTick)
        {
            if (application == null)
            {
                return;
            }

            queuedGameConditionApplications.Add(new QueuedGameConditionApplication
            {
                triggerTick = triggerTick,
                application = application,
                center = center,
                instigator = instigator,
                props = props,
                projectileDef = projectileDef,
                extension = extension
            });
        }

        private struct QueuedExplosion
        {
            public int triggerTick;
            public SequentialExplosionStep step;
            public IntVec3 center;
            public Thing instigator;
            public ThingDef weapon;
            public ThingDef projectileDef;
            public Thing intended;
            public ProjectileProperties props;
            public int fallbackDamage;
            public float fallbackArmorPen;
            public ModExtension_SequentialExplosions extension;
        }

        private struct QueuedHediffApplication
        {
            public int triggerTick;
            public SequentialHediffApplication application;
            public IntVec3 center;
            public Thing instigator;
            public ProjectileProperties props;
            public ThingDef projectileDef;
            public ModExtension_SequentialExplosions extension;
        }

        private struct QueuedGameConditionApplication
        {
            public int triggerTick;
            public SequentialGameConditionApplication application;
            public IntVec3 center;
            public Thing instigator;
            public ProjectileProperties props;
            public ThingDef projectileDef;
            public ModExtension_SequentialExplosions extension;
        }
    }
}
