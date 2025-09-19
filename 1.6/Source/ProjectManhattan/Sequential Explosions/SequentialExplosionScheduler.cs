using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    public class SequentialExplosionScheduler : MapComponent
    {
        private readonly List<QueuedExplosion> queuedExplosions = new List<QueuedExplosion>();

        public SequentialExplosionScheduler(Map map) : base(map)
        {
        }

        public override void MapComponentTick()
        {
            if (queuedExplosions.Count == 0)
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
    }
}