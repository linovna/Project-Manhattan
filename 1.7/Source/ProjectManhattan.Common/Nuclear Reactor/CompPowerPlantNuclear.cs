using RimWorld;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Power plant whose output scales with the fuel units burning: each active unit produces the def's base power.
    /// Works with <see cref="CompRefuelableScaledConsumption"/>, which decides how many units are active.
    /// </summary>
    public class CompPowerPlantNuclear : CompPowerTrader
    {
        protected CompRefuelableScaledConsumption refuelableComp;

        protected virtual float DesiredPowerOutput
        {
            get
            {
                if (!PowerOn || refuelableComp == null)
                {
                    return 0f;
                }
                return -refuelableComp.ActiveUnits * Props.PowerConsumption;
            }
        }

        public void UpdateDesiredPowerOutput()
        {
            PowerOutput = DesiredPowerOutput;
        }

        public override void CompTick()
        {
            base.CompTick();
            UpdateDesiredPowerOutput();
        }

        public override void ReceiveCompSignal(string signal)
        {
            base.ReceiveCompSignal(signal);
            // Fuel added or run out: the output changes right away rather than at the next tick.
            if (signal == CompRefuelable.RefueledSignal || signal == CompRefuelable.RanOutOfFuelSignal)
            {
                UpdateDesiredPowerOutput();
            }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            refuelableComp = parent.GetComp<CompRefuelableScaledConsumption>();
            if (refuelableComp == null)
            {
                Log.ErrorOnce($"[Project Manhattan] CompPowerPlantNuclear on {parent.def.defName} needs a CompRefuelableScaledConsumption: it will produce no power.", parent.def.shortHash ^ 0x4E55);
            }
            if (Props.PowerConsumption < 0f && !parent.IsBrokenDown() && FlickUtility.WantsToBeOn(parent))
            {
                PowerOn = true;
            }
            UpdateDesiredPowerOutput();
        }
    }
}
