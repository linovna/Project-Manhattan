using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    public class CompRefuelableScaledConsumption : CompRefuelable
    {
        protected float AdditionalConsumptionRatePerTick => (Mathf.Floor(base.Fuel) * Props.fuelConsumptionRate) / 60000f;

        private CompFlickable flickComp;

        public override void CompTick()
        {
            base.CompTick();
            // base.CoompTick() already consumes fuel
            CompPowerTrader comp = parent.GetComp<CompPowerTrader>();
            if (!Props.consumeFuelOnlyWhenUsed && (flickComp == null || flickComp.SwitchIsOn) && (!Props.consumeFuelOnlyWhenPowered || (comp != null && comp.PowerOn)) && !Props.externalTicking)
            {
                ConsumeFuel(AdditionalConsumptionRatePerTick);
            }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            flickComp = parent.GetComp<CompFlickable>();
        }

        public override string CompInspectStringExtra()
        {
            if (Props.fuelIsMortarBarrel && Find.Storyteller.difficulty.classicMortars)
            {
                return string.Empty;
            }

            string text = Props.FuelLabel + ": " + base.Fuel.ToStringDecimalIfSmall() + " / " + Props.fuelCapacity.ToStringDecimalIfSmall();
            if (!Props.consumeFuelOnlyWhenUsed && HasFuel)
            {
                int multiplier = Mathf.CeilToInt(base.Fuel);
                int numTicks = (int)(base.Fuel / (multiplier * Props.fuelConsumptionRate / 60000f));
                text = text + " [" + numTicks.ToStringTicksToPeriod() + " | " + multiplier.ToString() + "x rate]";
            }

            if (!HasFuel && !Props.outOfFuelMessage.NullOrEmpty())
            {
                string arg = ((parent.def.building != null && parent.def.building.IsTurret) ? ("CannotShoot".Translate() + ": " + Props.outOfFuelMessage).Resolve() : Props.outOfFuelMessage);
                text += $"\n{arg} ({GetFuelCountToFullyRefuel()}x {Props.fuelFilter.AnyAllowedDef.label})";
            }

            if (Props.targetFuelLevelConfigurable)
            {
                text += "\n" + "ConfiguredTargetFuelLevel".Translate(TargetFuelLevel.ToStringDecimalIfSmall());
            }

            return text;
        }
    }
}