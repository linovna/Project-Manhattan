using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    public class SequentialExplosionScheduler : MapComponent
    {
        private List<QueuedExplosion> queuedExplosions = new List<QueuedExplosion>();
        private List<QueuedHediffApplication> queuedHediffApplications = new List<QueuedHediffApplication>();
        private List<QueuedGameConditionApplication> queuedGameConditionApplications = new List<QueuedGameConditionApplication>();

        public SequentialExplosionScheduler(Map map) : base(map)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();

            Scribe_Collections.Look(ref queuedExplosions, "queuedExplosions", LookMode.Deep);
            Scribe_Collections.Look(ref queuedHediffApplications, "queuedHediffApplications", LookMode.Deep);
            Scribe_Collections.Look(ref queuedGameConditionApplications, "queuedGameConditionApplications", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (queuedExplosions == null) queuedExplosions = new List<QueuedExplosion>();
                if (queuedHediffApplications == null) queuedHediffApplications = new List<QueuedHediffApplication>();
                if (queuedGameConditionApplications == null) queuedGameConditionApplications = new List<QueuedGameConditionApplication>();

                queuedExplosions.RemoveAll(q => q == null);
                queuedHediffApplications.RemoveAll(q => q == null);
                queuedGameConditionApplications.RemoveAll(q => q == null);
            }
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

                if (!queued.TryResolve(out SequentialExplosionStep step, out ModExtension_SequentialExplosions extension, out ProjectileProperties props))
                {
                    Log.Warning($"[Project Manhattan] Dropping delayed explosion queued for {queued.projectileDef?.defName ?? "unknown"}; configuration could not be resolved.");
                    continue;
                }

                Projectile_SequentialExplosive.ExecuteExplosionStep(
                    step,
                    map,
                    queued.center,
                    queued.instigator,
                    queued.weapon,
                    queued.projectileDef,
                    queued.intended,
                    props,
                    queued.fallbackDamage,
                    queued.fallbackArmorPen,
                    extension);
            }

            for (int i = queuedHediffApplications.Count - 1; i >= 0; i--)
            {
                QueuedHediffApplication queued = queuedHediffApplications[i];
                if (currentTick < queued.triggerTick)
                {
                    continue;
                }

                queuedHediffApplications.RemoveAt(i);

                if (!queued.TryResolve(out SequentialHediffApplication application, out ModExtension_SequentialExplosions extension, out ProjectileProperties props))
                {
                    Log.Warning($"[Project Manhattan] Dropping delayed hediff application queued for {queued.projectileDef?.defName ?? "unknown"}; configuration could not be resolved.");
                    continue;
                }

                Projectile_SequentialExplosive.ExecuteHediffApplication(
                    application,
                    map,
                    queued.center,
                    queued.instigator,
                    props,
                    queued.projectileDef,
                    extension);
            }

            for (int i = queuedGameConditionApplications.Count - 1; i >= 0; i--)
            {
                QueuedGameConditionApplication queued = queuedGameConditionApplications[i];
                if (currentTick < queued.triggerTick)
                {
                    continue;
                }

                queuedGameConditionApplications.RemoveAt(i);

                if (!queued.TryResolve(out SequentialGameConditionApplication application, out ModExtension_SequentialExplosions extension, out ProjectileProperties props))
                {
                    Log.Warning($"[Project Manhattan] Dropping delayed game condition application queued for {queued.projectileDef?.defName ?? "unknown"}; configuration could not be resolved.");
                    continue;
                }

                Projectile_SequentialExplosive.ExecuteGameConditionApplication(
                    application,
                    map,
                    queued.center,
                    queued.instigator,
                    props,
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

            int stepIndex = extension?.compositeExplosions?.IndexOf(step) ?? -1;

            queuedExplosions.Add(new QueuedExplosion
            {
                triggerTick = triggerTick,
                step = step,
                stepIndex = stepIndex,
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

            int applicationIndex = extension?.hediffApplications?.IndexOf(application) ?? -1;

            queuedHediffApplications.Add(new QueuedHediffApplication
            {
                triggerTick = triggerTick,
                application = application,
                applicationIndex = applicationIndex,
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

            int applicationIndex = extension?.gameConditionApplications?.IndexOf(application) ?? -1;

            queuedGameConditionApplications.Add(new QueuedGameConditionApplication
            {
                triggerTick = triggerTick,
                application = application,
                applicationIndex = applicationIndex,
                center = center,
                instigator = instigator,
                props = props,
                projectileDef = projectileDef,
                extension = extension
            });
        }

        private class QueuedExplosion : IExposable
        {
            public int triggerTick;
            public int stepIndex = -1;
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

            public QueuedExplosion()
            {
            }

            public void ExposeData()
            {
                Scribe_Values.Look(ref triggerTick, "triggerTick", 0);
                Scribe_Values.Look(ref stepIndex, "stepIndex", -1);
                Scribe_Values.Look(ref center, "center", default(IntVec3));
                Scribe_References.Look(ref instigator, "instigator", true);
                Scribe_Defs.Look(ref weapon, "weapon");
                Scribe_Defs.Look(ref projectileDef, "projectileDef");
                Scribe_References.Look(ref intended, "intended", true);
                Scribe_Values.Look(ref fallbackDamage, "fallbackDamage", 0);
                Scribe_Values.Look(ref fallbackArmorPen, "fallbackArmorPen", 0f);

                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                {
                    step = null;
                    props = null;
                    extension = null;
                }
            }

            public bool TryResolve(out SequentialExplosionStep resolvedStep, out ModExtension_SequentialExplosions resolvedExtension, out ProjectileProperties resolvedProps)
            {
                resolvedStep = step;
                resolvedExtension = extension;
                resolvedProps = props;

                if (projectileDef != null)
                {
                    if (resolvedExtension == null)
                        resolvedExtension = projectileDef.GetModExtension<ModExtension_SequentialExplosions>();
                    if (resolvedProps == null)
                        resolvedProps = projectileDef.projectile;
                }

                if (resolvedStep == null && resolvedExtension != null && !resolvedExtension.compositeExplosions.NullOrEmpty() && stepIndex >= 0 && stepIndex < resolvedExtension.compositeExplosions.Count)
                {
                    resolvedStep = resolvedExtension.compositeExplosions[stepIndex];
                }

                step = resolvedStep;
                extension = resolvedExtension;
                props = resolvedProps;

                return resolvedStep != null;
            }
        }

        private class QueuedHediffApplication : IExposable
        {
            public int triggerTick;
            public int applicationIndex = -1;
            public SequentialHediffApplication application;
            public IntVec3 center;
            public Thing instigator;
            public ProjectileProperties props;
            public ThingDef projectileDef;
            public ModExtension_SequentialExplosions extension;

            public QueuedHediffApplication()
            {
            }

            public void ExposeData()
            {
                Scribe_Values.Look(ref triggerTick, "triggerTick", 0);
                Scribe_Values.Look(ref applicationIndex, "applicationIndex", -1);
                Scribe_Values.Look(ref center, "center", default(IntVec3));
                Scribe_References.Look(ref instigator, "instigator", true);
                Scribe_Defs.Look(ref projectileDef, "projectileDef");

                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                {
                    application = null;
                    props = null;
                    extension = null;
                }
            }

            public bool TryResolve(out SequentialHediffApplication resolvedApplication, out ModExtension_SequentialExplosions resolvedExtension, out ProjectileProperties resolvedProps)
            {
                resolvedApplication = application;
                resolvedExtension = extension;
                resolvedProps = props;

                if (projectileDef != null)
                {
                    if (resolvedExtension == null)
                        resolvedExtension = projectileDef.GetModExtension<ModExtension_SequentialExplosions>();
                    if (resolvedProps == null)
                        resolvedProps = projectileDef.projectile;
                }

                if (resolvedApplication == null && resolvedExtension != null && !resolvedExtension.hediffApplications.NullOrEmpty() && applicationIndex >= 0 && applicationIndex < resolvedExtension.hediffApplications.Count)
                {
                    resolvedApplication = resolvedExtension.hediffApplications[applicationIndex];
                }

                application = resolvedApplication;
                extension = resolvedExtension;
                props = resolvedProps;

                return resolvedApplication != null;
            }
        }

        private class QueuedGameConditionApplication : IExposable
        {
            public int triggerTick;
            public int applicationIndex = -1;
            public SequentialGameConditionApplication application;
            public IntVec3 center;
            public Thing instigator;
            public ProjectileProperties props;
            public ThingDef projectileDef;
            public ModExtension_SequentialExplosions extension;

            public QueuedGameConditionApplication()
            {
            }

            public void ExposeData()
            {
                Scribe_Values.Look(ref triggerTick, "triggerTick", 0);
                Scribe_Values.Look(ref applicationIndex, "applicationIndex", -1);
                Scribe_Values.Look(ref center, "center", default(IntVec3));
                Scribe_References.Look(ref instigator, "instigator", true);
                Scribe_Defs.Look(ref projectileDef, "projectileDef");

                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                {
                    application = null;
                    props = null;
                    extension = null;
                }
            }

            public bool TryResolve(out SequentialGameConditionApplication resolvedApplication, out ModExtension_SequentialExplosions resolvedExtension, out ProjectileProperties resolvedProps)
            {
                resolvedApplication = application;
                resolvedExtension = extension;
                resolvedProps = props;

                if (projectileDef != null)
                {
                    if (resolvedExtension == null)
                        resolvedExtension = projectileDef.GetModExtension<ModExtension_SequentialExplosions>();
                    if (resolvedProps == null)
                        resolvedProps = projectileDef.projectile;
                }

                if (resolvedApplication == null && resolvedExtension != null && !resolvedExtension.gameConditionApplications.NullOrEmpty() && applicationIndex >= 0 && applicationIndex < resolvedExtension.gameConditionApplications.Count)
                {
                    resolvedApplication = resolvedExtension.gameConditionApplications[applicationIndex];
                }

                application = resolvedApplication;
                extension = resolvedExtension;
                props = resolvedProps;

                return resolvedApplication != null;
            }
        }
    }
}

