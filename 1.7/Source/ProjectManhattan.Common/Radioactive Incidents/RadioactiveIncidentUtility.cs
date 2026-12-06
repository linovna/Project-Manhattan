using System.Collections.Generic;
using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public static class RadioactiveLeakIncidentUtility
    {
        /// <summary>Pawns within this distance of a radioactive building are the leak's preferred victims.</summary>
        private const float LeakRadius = 12f;

        /// <summary>
        /// Pawns protected above this share (toxic resistance and hazmat gear, see <see cref="RadiationUtility.ExposureFactor"/>)
        /// can't be the leak's victim. With no possible victim on the map, the incident can't fire and the storyteller
        /// picks another one.
        /// </summary>
        private const float MaxVictimProtection = 0.7f;

        /// <summary>Severity of radiation sickness given to an unprotected victim; scaled down by the victim's protection.</summary>
        private static readonly FloatRange SeverityRange = new FloatRange(0.3f, 0.5f);

        private static readonly List<Pawn> tmpCandidates = new List<Pawn>();
        private static readonly List<Pawn> tmpNearSource = new List<Pawn>();

        /// <summary>Tale recorded on the leak's victim (Tale_SinglePawn).</summary>
        private const string VictimTaleDefName = "PM_RadiationBuildup";

        /// <summary>Buildings a leak can come from.</summary>
        private static IEnumerable<ThingDef> SourceDefs
        {
            get
            {
                yield return PM_DefOf.PM_RTG;
                yield return PM_DefOf.PM_Reactor;
                yield return PM_DefOf.PM_DamagedReactor;
            }
        }

        /// <summary>
        /// Whether the map has an active radioactive building: a working RTG or reactor (not broken down, switched on and,
        /// for the reactor, fueled), or a reactor wreck (always active).
        /// </summary>
        public static bool HasRadioactiveBuilding(Map map)
        {
            foreach (ThingDef def in SourceDefs)
            {
                List<Thing> buildings = map.listerThings.ThingsOfDef(def);
                for (int i = 0; i < buildings.Count; i++)
                {
                    if (IsActive(buildings[i]))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>The wreck has no breakdown, switch or fuel: active as long as it is spawned.</summary>
        private static bool IsActive(Thing building)
        {
            if (!building.Spawned || building.IsBrokenDown() || !FlickUtility.WantsToBeOn(building))
            {
                return false;
            }
            CompRefuelable refuelable = building.TryGetComp<CompRefuelable>();
            return refuelable == null || refuelable.HasFuel;
        }

        /// <summary>Colonists, slaves and prisoners that are humanlike and not too well protected.</summary>
        public static bool HasPotentialVictim(Map map)
        {
            foreach (Pawn pawn in map.mapPawns.FreeColonistsAndPrisonersSpawned)
            {
                if (IsPotentialVictim(pawn))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsPotentialVictim(Pawn pawn)
        {
            return pawn.RaceProps.Humanlike && !pawn.Dead && 1f - RadiationUtility.ExposureFactor(pawn) <= MaxVictimProtection;
        }

        /// <summary>
        /// Irradiates one of the player's pawns, preferably one near an active radioactive building, and sends a letter.
        /// </summary>
        public static bool TriggerRadioactiveIncident(Map map)
        {
            Pawn victim = ChooseVictim(map);
            if (victim == null)
            {
                return false;
            }

            Hediff hediff = HediffMaker.MakeHediff(PM_DefOf.PM_RadiationExposure, victim);
            hediff.Severity = SeverityRange.RandomInRange * RadiationUtility.ExposureFactor(victim);
            victim.health.AddHediff(hediff);

            TaleDef tale = DefDatabase<TaleDef>.GetNamedSilentFail(VictimTaleDefName);
            if (tale != null)
            {
                TaleRecorder.RecordTale(tale, victim);
            }

            string textKey = Rand.Bool ? "ProjectManhattan.RadioactiveIncident_One" : "ProjectManhattan.RadioactiveIncident_Two";
            Find.LetterStack.ReceiveLetter(
                "ProjectManhattan.LetterLabelRadioactiveIncident".Translate(victim.LabelShortCap),
                textKey.Translate(victim.LabelShortCap),
                LetterDefOf.NegativeEvent,
                victim);
            return true;
        }

        private static Pawn ChooseVictim(Map map)
        {
            tmpCandidates.Clear();
            tmpNearSource.Clear();
            try
            {
                foreach (Pawn pawn in map.mapPawns.FreeColonistsAndPrisonersSpawned)
                {
                    if (IsPotentialVictim(pawn))
                    {
                        tmpCandidates.Add(pawn);
                        if (IsNearRadioactiveBuilding(pawn, map))
                        {
                            tmpNearSource.Add(pawn);
                        }
                    }
                }
                List<Pawn> pool = tmpNearSource.Count > 0 ? tmpNearSource : tmpCandidates;
                return pool.Count > 0 ? pool.RandomElement() : null;
            }
            finally
            {
                tmpCandidates.Clear();
                tmpNearSource.Clear();
            }
        }

        private static bool IsNearRadioactiveBuilding(Pawn pawn, Map map)
        {
            foreach (ThingDef def in SourceDefs)
            {
                List<Thing> sources = map.listerThings.ThingsOfDef(def);
                for (int i = 0; i < sources.Count; i++)
                {
                    if (IsActive(sources[i]) && pawn.Position.InHorDistOf(sources[i].Position, LeakRadius))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
