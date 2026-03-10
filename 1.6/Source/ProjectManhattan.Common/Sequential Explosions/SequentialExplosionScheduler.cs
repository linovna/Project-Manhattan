using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Time-based scheduling system for delayed sequential explosions.
    /// 
    /// ROLE IN ARCHITECTURE:
    /// - MapComponent that persists across save/load
    /// - Manages queues of delayed effects (explosions, hediffs, conditions, letters)
    /// - Ticks every game tick to check if effects should trigger
    /// 
    /// CALLED BY:
    /// - SequentialExplosionHelper: Queues delayed effects (Schedule... methods)
    /// - RimWorld engine: Calls MapComponentTick() every tick
    /// 
    /// CALLS:
    /// - SequentialExplosionLogic: When trigger tick is reached, executes the effect
    /// 
    /// PERSISTENCE:
    /// - ExposeData() saves/loads queues
    /// - After load, resolves references using projectileDef and indices
    /// - If configuration can't be restored, effect is dropped with warning
    /// 
    /// WORKFLOW:
    /// 1. Queue...() is called with effect + triggerTick
    /// 2. Effect stored in appropriate queue (QueuedExplosion, QueuedHediff, etc.)
    /// 3. MapComponentTick() checks if currentTick >= triggerTick
    /// 4. If yes: Remove from queue → Call SequentialExplosionLogic.Execute...()
    /// </summary>
    public class SequentialExplosionScheduler : MapComponent
    {
        private List<QueuedExplosion> queuedExplosions = new List<QueuedExplosion>();
        private List<QueuedHediffApplication> queuedHediffApplications = new List<QueuedHediffApplication>();
        private List<QueuedGameConditionApplication> queuedGameConditionApplications = new List<QueuedGameConditionApplication>();
        private List<QueuedLetterApplication> queuedLetterApplications = new List<QueuedLetterApplication>();

        public SequentialExplosionScheduler(Map map) : base(map)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();

            Scribe_Collections.Look(ref queuedExplosions, "queuedExplosions", LookMode.Deep);
            Scribe_Collections.Look(ref queuedHediffApplications, "queuedHediffApplications", LookMode.Deep);
            Scribe_Collections.Look(ref queuedGameConditionApplications, "queuedGameConditionApplications", LookMode.Deep);
            Scribe_Collections.Look(ref queuedLetterApplications, "queuedLetterApplications", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (queuedExplosions == null) queuedExplosions = new List<QueuedExplosion>();
                if (queuedHediffApplications == null) queuedHediffApplications = new List<QueuedHediffApplication>();
                if (queuedGameConditionApplications == null) queuedGameConditionApplications = new List<QueuedGameConditionApplication>();
                if (queuedLetterApplications == null) queuedLetterApplications = new List<QueuedLetterApplication>();

                queuedExplosions.RemoveAll(q => q == null);
                queuedHediffApplications.RemoveAll(q => q == null);
                queuedGameConditionApplications.RemoveAll(q => q == null);
                queuedLetterApplications.RemoveAll(q => q == null);
            }
        }

        public override void MapComponentTick()
        {
            if (queuedExplosions.Count == 0 && queuedHediffApplications.Count == 0 && queuedGameConditionApplications.Count == 0 && queuedLetterApplications.Count == 0)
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

                if (!queued.TryResolve(out ExplosionApplication step, out ModExtension_SequentialExplosions extension))
                {
                    Log.Warning($"[Project Manhattan] Dropping delayed explosion queued for {queued.projectileDef?.defName ?? "unknown"}; configuration could not be resolved.");
                    continue;
                }

                SequentialExplosionLogic.ExecuteExplosionStep(
                    step,
                    map,
                    queued.center,
                    queued.instigator,
                    queued.weapon,
                    queued.projectileDef,
                    queued.intended,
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

                if (!queued.TryResolve(out HediffApplication application, out ModExtension_SequentialExplosions extension, out ProjectileProperties props))
                {
                    Log.Warning($"[Project Manhattan] Dropping delayed hediff application queued for {queued.projectileDef?.defName ?? "unknown"}; configuration could not be resolved.");
                    continue;
                }

                SequentialExplosionLogic.ExecuteHediffApplication(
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

                if (!queued.TryResolve(out GameConditionApplication application, out ModExtension_SequentialExplosions extension, out ProjectileProperties props))
                {
                    Log.Warning($"[Project Manhattan] Dropping delayed game condition application queued for {queued.projectileDef?.defName ?? "unknown"}; configuration could not be resolved.");
                    continue;
                }

                SequentialExplosionLogic.ExecuteGameConditionApplication(
                    application,
                    map,
                    queued.center,
                    queued.instigator,
                    props,
                    queued.projectileDef);
            }

            for (int i = queuedLetterApplications.Count - 1; i >= 0; i--)
            {
                QueuedLetterApplication queued = queuedLetterApplications[i];
                if (currentTick < queued.triggerTick)
                {
                    continue;
                }

                queuedLetterApplications.RemoveAt(i);

                if (!queued.TryResolve(out LetterApplication application, out ModExtension_SequentialExplosions extension))
                {
                    Log.Warning($"[Project Manhattan] Dropping delayed letter application queued for {queued.projectileDef?.defName ?? "unknown"}; configuration could not be resolved.");
                    continue;
                }

                SequentialExplosionLogic.ExecuteLetterApplication(
                    application,
                    map,
                    queued.center,
                    queued.instigator,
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

        #region Queueing
        public void QueueExplosion(ExplosionApplication step, int stepIndex, IntVec3 center, Thing instigator, ThingDef weapon, ThingDef projectileDef, Thing intended, ModExtension_SequentialExplosions extension, int triggerTick)
        {
            if (step == null)
            {
                return;
            }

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
                extension = extension
            });
        }

        public void QueueHediffApplication(HediffApplication application, int applicationIndex, IntVec3 center, Thing instigator, ProjectileProperties props, ThingDef projectileDef, ModExtension_SequentialExplosions extension, int triggerTick)
        {
            if (application == null)
            {
                return;
            }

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

        public void QueueGameConditionApplication(GameConditionApplication application, int applicationIndex, IntVec3 center, Thing instigator, ProjectileProperties props, ThingDef projectileDef, ModExtension_SequentialExplosions extension, int triggerTick)
        {
            if (application == null)
            {
                return;
            }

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

        public void QueueLetterApplication(LetterApplication application, int applicationIndex, IntVec3 center, Thing instigator, ThingDef projectileDef, ModExtension_SequentialExplosions extension, int triggerTick)
        {
            if (application == null)
            {
                return;
            }

            queuedLetterApplications.Add(new QueuedLetterApplication
            {
                triggerTick = triggerTick,
                application = application,
                applicationIndex = applicationIndex,
                center = center,
                instigator = instigator,
                projectileDef = projectileDef,
                extension = extension
            });
        }
        #endregion

        #region QueuedExplosions
        private class QueuedExplosion : IExposable
        {
            public int triggerTick;
            public int stepIndex = -1;
            public ExplosionApplication step;
            public IntVec3 center;
            public Thing instigator;
            public ThingDef weapon;
            public ThingDef projectileDef;
            public Thing intended;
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

                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                {
                    step = null;
                    extension = null;
                }
            }

            public bool TryResolve(out ExplosionApplication resolvedStep, out ModExtension_SequentialExplosions resolvedExtension)
            {
                resolvedStep = step;
                resolvedExtension = extension;

                if (projectileDef != null && resolvedExtension == null)
                {
                    resolvedExtension = projectileDef.GetModExtension<ModExtension_SequentialExplosions>();
                }

                if (resolvedStep == null && resolvedExtension != null && !resolvedExtension.compositeExplosions.NullOrEmpty() && stepIndex >= 0 && stepIndex < resolvedExtension.compositeExplosions.Count)
                {
                    resolvedStep = resolvedExtension.compositeExplosions[stepIndex];
                }

                step = resolvedStep;
                extension = resolvedExtension;

                return resolvedStep != null;
            }
        }
        #endregion

        #region QueuedHediffs
        private class QueuedHediffApplication : IExposable
        {
            public int triggerTick;
            public int applicationIndex = -1;
            public HediffApplication application;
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

            public bool TryResolve(out HediffApplication resolvedApplication, out ModExtension_SequentialExplosions resolvedExtension, out ProjectileProperties resolvedProps)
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
        #endregion

        #region QueuedGameConditions
        private class QueuedGameConditionApplication : IExposable
        {
            public int triggerTick;
            public int applicationIndex = -1;
            public GameConditionApplication application;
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

            public bool TryResolve(out GameConditionApplication resolvedApplication, out ModExtension_SequentialExplosions resolvedExtension, out ProjectileProperties resolvedProps)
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
        #endregion

        #region QueuedLetters
        private class QueuedLetterApplication : IExposable
        {
            public int triggerTick;
            public int applicationIndex = -1;
            public LetterApplication application;
            public IntVec3 center;
            public Thing instigator;
            public ThingDef projectileDef;
            public ModExtension_SequentialExplosions extension;

            public QueuedLetterApplication()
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
                    extension = null;
                }
            }

            public bool TryResolve(out LetterApplication resolvedApplication, out ModExtension_SequentialExplosions resolvedExtension)
            {
                resolvedApplication = application;
                resolvedExtension = extension;

                if (projectileDef != null && resolvedExtension == null)
                {
                    resolvedExtension = projectileDef.GetModExtension<ModExtension_SequentialExplosions>();
                }

                if (resolvedApplication == null && resolvedExtension != null && !resolvedExtension.letterApplications.NullOrEmpty() && applicationIndex >= 0 && applicationIndex < resolvedExtension.letterApplications.Count)
                {
                    resolvedApplication = resolvedExtension.letterApplications[applicationIndex];
                }

                application = resolvedApplication;
                extension = resolvedExtension;

                return resolvedApplication != null;
            }
        }
        #endregion

    }

}
