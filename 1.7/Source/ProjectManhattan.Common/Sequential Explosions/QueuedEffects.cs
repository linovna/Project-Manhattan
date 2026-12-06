using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// One effect of a projectile's ModExtension_SequentialExplosions (explosion, hediff, game condition, letter),
    /// with what it needs to run: executed right away or kept by SequentialExplosionScheduler until its trigger tick.
    ///
    /// Only the projectile def and the effect's index in its list are saved: the configuration is resolved again from
    /// the def after loading.
    /// </summary>
    public abstract class QueuedEffect : IExposable
    {
        public int triggerTick;
        /// <summary>Index of the effect in its list of the projectile's ModExtension_SequentialExplosions.</summary>
        public int index = -1;
        public IntVec3 center;
        public Thing instigator;
        public ThingDef projectileDef;

        // Not saved: resolved from projectileDef after loading.
        public ModExtension_SequentialExplosions extension;

        public abstract string Label { get; }

        public virtual void ExposeData()
        {
            Scribe_Values.Look(ref triggerTick, "triggerTick", 0);
            Scribe_Values.Look(ref index, "index", -1);
            Scribe_Values.Look(ref center, "center", default(IntVec3));
            // The instigator (detonated ammunition, swapped reactor) is often destroyed by the time the game is saved:
            // saved as null rather than as a reference that can't be resolved on load. Only used to attribute damage.
            Scribe_References.Look(ref instigator, "instigator");
            Scribe_Defs.Look(ref projectileDef, "projectileDef");
        }

        /// <summary>Finds the effect's configuration again (after loading). False if it no longer exists.</summary>
        public abstract bool TryResolve();

        public abstract void Execute(Map map);
    }

    /// <summary><see cref="QueuedEffect"/> whose configuration is an entry of type <typeparamref name="TApplication"/>.</summary>
    public abstract class QueuedEffect<TApplication> : QueuedEffect where TApplication : class
    {
        // Not saved: resolved from projectileDef and index after loading.
        public TApplication application;

        /// <summary>The extension's list this kind of effect comes from.</summary>
        protected abstract List<TApplication> ApplicationsOf(ModExtension_SequentialExplosions ext);

        public override bool TryResolve()
        {
            if (application != null)
            {
                return true;
            }
            if (extension == null)
            {
                extension = projectileDef?.GetModExtension<ModExtension_SequentialExplosions>();
            }
            List<TApplication> applications = extension == null ? null : ApplicationsOf(extension);
            if (applications != null && index >= 0 && index < applications.Count)
            {
                application = applications[index];
            }
            return application != null;
        }
    }

    public class QueuedExplosion : QueuedEffect<ExplosionApplication>
    {
        public ThingDef weapon;
        public Thing intended;

        public override string Label => "explosion";

        protected override List<ExplosionApplication> ApplicationsOf(ModExtension_SequentialExplosions ext) => ext.compositeExplosions;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref weapon, "weapon");
            // Often vaporized by the explosion itself: saved as null once destroyed.
            Scribe_References.Look(ref intended, "intended");
        }

        public override void Execute(Map map)
        {
            SequentialExplosionLogic.ExecuteExplosionStep(application, map, center, instigator, weapon, projectileDef, intended);
        }
    }

    public class QueuedHediffApplication : QueuedEffect<HediffApplication>
    {
        public override string Label => "hediff application";

        protected override List<HediffApplication> ApplicationsOf(ModExtension_SequentialExplosions ext) => ext.hediffApplications;

        public override void Execute(Map map)
        {
            SequentialExplosionLogic.ExecuteHediffApplication(application, map, center);
        }
    }

    public class QueuedGameConditionApplication : QueuedEffect<GameConditionApplication>
    {
        public override string Label => "game condition application";

        protected override List<GameConditionApplication> ApplicationsOf(ModExtension_SequentialExplosions ext) => ext.gameConditionApplications;

        public override void Execute(Map map)
        {
            SequentialExplosionLogic.ExecuteGameConditionApplication(application, map);
        }
    }

    public class QueuedLetterApplication : QueuedEffect<LetterApplication>
    {
        public override string Label => "letter application";

        protected override List<LetterApplication> ApplicationsOf(ModExtension_SequentialExplosions ext) => ext.letterApplications;

        public override void Execute(Map map)
        {
            SequentialExplosionLogic.ExecuteLetterApplication(application, map, center);
        }
    }
}
