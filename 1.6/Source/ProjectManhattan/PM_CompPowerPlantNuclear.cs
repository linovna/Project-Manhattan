using RimWorld;
using UnityEngine;

namespace ProjectManhattan
{
    public class CompPowerPlantNuclear : CompPowerTrader
    {
        protected CompRefuelable refuelableComp;
        protected virtual float DesiredPowerOutput
        {
            get
            {
                if (!base.PowerOn)
                {
                    return 0f;
                }

                if (!refuelableComp.HasFuel)
                {
                    return 0f;
                }

                return 0f - Mathf.Ceil(refuelableComp.Fuel) * base.Props.PowerConsumption;
            }
        }
        public void UpdateDesiredPowerOutput()
        {
            base.PowerOutput = DesiredPowerOutput;
        }
        public override void CompTick()
        {
            base.CompTick();
            UpdateDesiredPowerOutput();
        }
        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            refuelableComp = parent.GetComp<CompRefuelable>();
            if (base.Props.PowerConsumption < 0f && !parent.IsBrokenDown() && FlickUtility.WantsToBeOn(parent))
            {
                base.PowerOn = true;
            }
        }
    }
}