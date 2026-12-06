using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class CompBreakdownableTemperature : ThingComp
    {
        private CompBreakdownable breakdownComp;
        private int rareTickCounter;

        public CompProperties_BreakdownableTemperature Props => (CompProperties_BreakdownableTemperature)props;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            breakdownComp = parent.GetComp<CompBreakdownable>();
            if (breakdownComp == null)
            {
                Log.Error($"CompBreakdownableTemperature on {parent.def.defName} requires CompBreakdownable to function.");
            }
        }

        public override void CompTickRare()
        {
            base.CompTickRare();

            if (breakdownComp == null)
            {
                return;
            }

            rareTickCounter++;
            if (rareTickCounter >= Props.checkIntervalRareTicks)
            {
                rareTickCounter = 0;
                CheckTemperature();
            }
        }

        private void CheckTemperature()
        {
            if (breakdownComp.BrokenDown)
            {
                return;
            }

            // Once the temperature exceeds the threshold, each check has a chance to break the machine down.
            float currentTemp = parent.AmbientTemperature;
            if (currentTemp > Props.temperatureThreshold && Rand.Chance(Props.breakdownChancePerCheck))
            {
                breakdownComp.DoBreakdown();

                if (!Props.temperatureBreakdownMessageKey.NullOrEmpty())
                {
                    MessageTypeDef messageType = Props.temperatureBreakdownMessageDef ?? MessageTypeDefOf.NegativeEvent;

                    Messages.Message(
                        Props.temperatureBreakdownMessageKey.Translate(parent.Label, currentTemp.ToStringTemperature()),
                        parent,
                        messageType
                    );
                }
            }
        }

        public override string CompInspectStringExtra()
        {
            if (breakdownComp != null && !breakdownComp.BrokenDown)
            {
                float currentTemp = parent.AmbientTemperature;
                return "ProjectManhattan.TemperatureStatus".Translate(
                    currentTemp.ToStringTemperature(),
                    Props.temperatureThreshold.ToStringTemperature()
                );
            }
            return null;
        }
    }
}
