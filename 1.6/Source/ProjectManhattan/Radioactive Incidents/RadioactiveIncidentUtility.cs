using System.Collections.Generic;
using System.Linq;
using Verse;
using RimWorld;

namespace ProjectManhattan
{
    public static class RadioactiveLeakIncidentUtility
    {
        // Returns true if at least one PM_RTG or PM_Reactor is present on the map
        public static bool HasRadioactiveBuilding(Map map)
        {
            return map.listerThings.ThingsOfDef(ThingDef.Named("PM_RTG")).Any() ||
                   map.listerThings.ThingsOfDef(ThingDef.Named("PM_Reactor")).Any();
        }

        // Triggers the incident: selects a random pawn and applies PM_RadiationExposure
        // Returns true if the incident was successfully triggered
        public static bool TriggerRadioactiveIncident(Map map)
        {
            if (!HasRadioactiveBuilding(map))
                return false;

            List<Pawn> pawns = map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Humanlike && !p.Dead).ToList();
            if (pawns.Count == 0)
                return false;

            Pawn selectedPawn = pawns.RandomElement();
            HediffDef hediffDef = HediffDef.Named("PM_RadiationExposure");
            selectedPawn.health.AddHediff(hediffDef);

            // Send a letter to the player
            string letterLabel = "ProjectManhattan.LetterLabelRadioactiveIncident";
            string text1 = "ProjectManhattan.RadioactiveIncident_One";
            string text2 = "ProjectManhattan.RadioactiveIncident_Two";
            string letterText = Rand.Value < 0.5f ? text1 : text2;

            Find.LetterStack.ReceiveLetter(
                letterLabel.Translate(selectedPawn.LabelShortCap),
                letterText.Translate(selectedPawn.LabelShortCap),
                LetterDefOf.NegativeEvent,
                selectedPawn
            );

            return true;
        }
    }
}