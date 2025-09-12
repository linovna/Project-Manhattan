using System.Collections.Generic;
using System.Linq;
using Verse;
using RimWorld;

namespace ProjectManhattan
{
    public static class PM_RadioactiveIncidentUtility
    {
        // Returns true if at least one PM_RTG or PM_Reactor is present on the map
        public static bool HasRadioactiveBuilding(Map map)
        {
            return map.listerThings.ThingsOfDef(ThingDef.Named("PM_RTG")).Any() ||
                   map.listerThings.ThingsOfDef(ThingDef.Named("PM_Reactor")).Any();
        }

        // Triggers the incident: selects a random pawn and applies PM_RadiationExposure
        public static void TriggerRadioactiveIncident(Map map)
        {
            if (!HasRadioactiveBuilding(map))
                return;

            List<Pawn> pawns = map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Humanlike && !p.Dead).ToList();
            if (pawns.Count == 0)
                return;

            Pawn selectedPawn = pawns.RandomElement();
            HediffDef hediffDef = HediffDef.Named("PM_RadiationExposure");
            selectedPawn.health.AddHediff(hediffDef);

            // Optional: send a letter to the player
            Find.LetterStack.ReceiveLetter(
                "Radioactive Exposure",
                $"{selectedPawn.LabelShortCap} has been exposed to radiation from a nearby reactor or RTG.",
                LetterDefOf.NegativeEvent,
                selectedPawn
            );
        }
    }
}