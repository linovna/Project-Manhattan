using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class CompTriggerSwapOnDamage : ThingComp
    {
        private bool hasTriggered = false;

        public CompProperties_TriggerSwapOnDamage Props => (CompProperties_TriggerSwapOnDamage)props;

        public override void CompTick()
        {
            base.CompTick();

            if (hasTriggered)
            {
                return;
            }

            float healthPercent = (float)parent.HitPoints / parent.MaxHitPoints;

            if (healthPercent <= Props.healthThresholdPercent)
            {
                TriggerSwap();
            }
        }

        private void TriggerSwap()
        {
            hasTriggered = true;

            if (parent is VEF.Buildings.SwappableBuilding swappable)
            {
                swappable.Notify_Swap();
            }
            else
            {
                Log.Error($"CompTriggerSwapOnDamage on {parent.def.defName} requires thingClass to be VEF.Buildings.SwappableBuilding");
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref hasTriggered, "hasTriggered", false);
        }
    }
}
