using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Time-based scheduling system for delayed sequential explosions.
    ///
    /// ROLE IN ARCHITECTURE:
    /// - MapComponent that persists across save/load
    /// - Keeps one typed queue per kind of delayed effect (explosions, hediffs, conditions, letters)
    /// - Ticks every game tick to check if effects should trigger
    ///
    /// CALLED BY:
    /// - SequentialExplosionHelper: Queues delayed effects (Queue)
    /// - RimWorld engine: Calls MapComponentTick() every tick
    ///
    /// CALLS:
    /// - QueuedEffect.Execute (→ SequentialExplosionLogic): When trigger tick is reached, executes the effect
    ///
    /// PERSISTENCE:
    /// - ExposeData() saves/loads the queues; see <see cref="QueuedEffect"/> for what is saved
    /// - If configuration can't be restored after load, effect is dropped with warning
    ///
    /// WORKFLOW:
    /// 1. Queue() is called with an effect whose triggerTick is set
    /// 2. MapComponentTick() checks if currentTick >= triggerTick
    /// 3. If yes: Remove from queue → QueuedEffect.Execute()
    ///    Effects due on the same tick run queue by queue (explosions, hediffs, conditions, letters), in XML order.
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
        }

        public override void MapComponentTick()
        {
            int currentTick = Find.TickManager.TicksGame;
            ProcessQueue(queuedExplosions, currentTick);
            ProcessQueue(queuedHediffApplications, currentTick);
            ProcessQueue(queuedGameConditionApplications, currentTick);
            ProcessQueue(queuedLetterApplications, currentTick);
        }

        private void ProcessQueue<T>(List<T> queue, int currentTick) where T : QueuedEffect
        {
            // Forward, in queueing (XML) order. An executed effect may queue new ones (a vaporized reactor melting
            // down): they are appended to the end of the list, so the index stays valid.
            for (int i = 0; i < queue.Count; i++)
            {
                T queued = queue[i];
                if (currentTick < queued.triggerTick)
                {
                    continue;
                }

                queue.RemoveAt(i);
                i--;

                if (!queued.TryResolve())
                {
                    Log.Warning($"[Project Manhattan] Dropping delayed {queued.Label} queued for {queued.projectileDef?.defName ?? "unknown"}; configuration could not be resolved.");
                    continue;
                }

                queued.Execute(map);
            }
        }

        /// <summary>Adds an effect, its triggerTick already set, to the queue of its kind.</summary>
        public void Queue(QueuedEffect effect)
        {
            switch (effect)
            {
                case QueuedExplosion explosion:
                    queuedExplosions.Add(explosion);
                    break;
                case QueuedHediffApplication hediff:
                    queuedHediffApplications.Add(hediff);
                    break;
                case QueuedGameConditionApplication condition:
                    queuedGameConditionApplications.Add(condition);
                    break;
                case QueuedLetterApplication letter:
                    queuedLetterApplications.Add(letter);
                    break;
                default:
                    Log.Error($"[Project Manhattan] SequentialExplosionScheduler has no queue for {effect?.GetType().Name ?? "null"}.");
                    break;
            }
        }
    }
}
