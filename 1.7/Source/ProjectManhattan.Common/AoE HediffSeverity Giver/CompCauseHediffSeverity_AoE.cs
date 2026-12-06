using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Gives (then strengthens) a hediff to every eligible pawn around the parent, optionally limited to its room,
    /// reduced with distance and by the pawn's toxic resistance. Used by radioactive items, craters and reactor wrecks.
    ///
    /// checkInterval counts calls of the parent's own ticker: with tickerType Rare, 4 means every 4 rare ticks (1000 ticks).
    /// </summary>
    public class CompCauseHediffSeverity_AoE : ThingComp
    {
        private float Range => Props.range;

        private CompPowerTrader powerTrader;
        private int ticksUntilNextCheck = -1;

        // Context of the current check (valid only inside DoCheck).
        private Map checkMap;
        private IntVec3 checkCenter;
        private Room checkRoom;
        private bool checkRoomIsRoofed;

        // Shared by all instances: checks never overlap (single-threaded, no re-entry).
        private static readonly List<(Pawn pawn, float distance, float exposure)> affectedBuffer = new List<(Pawn, float, float)>();

        public CompProperties_CompCauseHediffSeverity_AoE Props => (CompProperties_CompCauseHediffSeverity_AoE)props;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            powerTrader = parent.TryGetComp<CompPowerTrader>();
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref ticksUntilNextCheck, "ticksUntilNextCheck", -1);
        }

        public override void CompTick() => OnTickerCall();

        public override void CompTickRare() => OnTickerCall();

        public override void CompTickLong() => OnTickerCall();

        private void OnTickerCall()
        {
            if (ticksUntilNextCheck < 0)
            {
                // Spread instances over the interval so they don't all check on the same tick.
                ticksUntilNextCheck = Mathf.Abs(Gen.HashCombineInt(parent.thingIDNumber, 61543)) % Mathf.Max(1, Props.checkInterval);
            }
            if (ticksUntilNextCheck > 0)
            {
                ticksUntilNextCheck--;
                return;
            }
            ticksUntilNextCheck = Mathf.Max(1, Props.checkInterval) - 1;

            if ((powerTrader != null && !powerTrader.PowerOn) || !parent.SpawnedOrAnyParentSpawned)
            {
                return;
            }
            DoCheck();
        }

        /// <summary>
        /// Whether a pawn standing in <paramref name="pawnRoom"/> can be reached by a source standing in <paramref name="sourceRoom"/>.
        /// A room is "roofed" when it doesn't use the outdoor temperature (enclosed and mostly roofed).
        /// - sameRoomOnly: only the source's room, roofed or not.
        /// - sameRoofedRoomOnly: only the source's room, but only while it is roofed (an outdoor source reaches everyone).
        /// - blockedByOtherRoofedRooms: pawns in another roofed room are shielded.
        /// </summary>
        public static bool RoomAllows(CompProperties_CompCauseHediffSeverity_AoE props, Room sourceRoom, bool sourceRoomIsRoofed, Room pawnRoom)
        {
            if (pawnRoom == sourceRoom)
            {
                return true;
            }
            if (sourceRoom != null && (props.sameRoofedRoomOnly ? sourceRoomIsRoofed : props.sameRoomOnly))
            {
                return false;
            }
            return !props.blockedByOtherRoofedRooms || pawnRoom == null || pawnRoom.UsesOutdoorTemperature;
        }

        private void DoCheck()
        {
            checkMap = parent.MapHeld;
            if (checkMap == null)
            {
                return;
            }
            checkCenter = parent.PositionHeld;
            checkRoom = checkCenter.GetRoom(checkMap);
            checkRoomIsRoofed = checkRoom != null && !checkRoom.UsesOutdoorTemperature;

            if (!Props.worksOutside && !checkRoomIsRoofed)
            {
                return;
            }

            try
            {
                // Pawns only: far fewer than the cells of a large radius.
                IReadOnlyList<Pawn> pawns = checkMap.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    Consider(pawns[i]);
                }

                // Applying hediffs can kill pawns and change the map's pawn lists: do it after the scan.
                for (int i = 0; i < affectedBuffer.Count; i++)
                {
                    var (pawn, distance, exposure) = affectedBuffer[i];
                    if (!pawn.Dead)
                    {
                        GiveOrStrengthenHediff(pawn, distance, exposure);
                    }
                }
            }
            finally
            {
                affectedBuffer.Clear();
                checkMap = null;
                checkRoom = null;
            }
        }

        /// <summary>Adds the pawn, and the pawn it carries, if they are in range and affected.</summary>
        private void Consider(Pawn pawn)
        {
            if (pawn?.health == null)
            {
                return;
            }
            float distance = DistanceIfInArea(pawn.Position);
            if (distance < 0f)
            {
                return;
            }
            TryAdd(pawn, distance);
            if (pawn.carryTracker?.CarriedThing is Pawn carried)
            {
                TryAdd(carried, distance);
            }
        }

        private void TryAdd(Pawn pawn, float distance)
        {
            if (pawn.Dead || pawn.health == null || (pawn == parent && !Props.canTargetSelf) || !IsAllowedPawnType(pawn))
            {
                return;
            }
            float exposure = 1f;
            if (Props.useToxicResistance)
            {
                exposure = RadiationUtility.ExposureFactor(pawn);
                if (exposure <= 0f)
                {
                    return;
                }
            }
            affectedBuffer.Add((pawn, distance, exposure));
        }

        private bool IsAllowedPawnType(Pawn pawn)
        {
            RaceProperties race = pawn.RaceProps;
            if (race.Humanlike) return Props.allowHumanlike;
            if (race.Dryad) return Props.allowDryads;
            if (race.Insect) return Props.allowInsects;
            if (race.Animal) return Props.allowAnimals;
            if (race.IsMechanoid) return Props.allowMechanoids;
            if (race.IsAnomalyEntity) return Props.allowEntities;
            return false;
        }

        /// <summary>Distance to the source, or -1 when out of range or shielded by the room rules.</summary>
        private float DistanceIfInArea(IntVec3 position)
        {
            float range = Range;
            float distanceSquared = (position - checkCenter).LengthHorizontalSquared;
            if (range > 0f && distanceSquared > range * range)
            {
                return -1f;
            }
            if (!RoomAllows(Props, checkRoom, checkRoomIsRoofed, position.GetRoom(checkMap)))
            {
                return -1f;
            }
            return Mathf.Sqrt(distanceSquared);
        }

        private float SeverityFactor(float distance)
        {
            if (!Props.severityFalloff)
            {
                return 1f;
            }
            float minFull = Mathf.Clamp(Props.minFullSeverityRadius, 0f, Range);
            if (Range <= minFull || distance <= minFull)
            {
                return 1f;
            }
            return Mathf.Lerp(1f, 0.2f, Mathf.InverseLerp(minFull, Range, distance));
        }

        private void GiveOrStrengthenHediff(Pawn target, float distance, float exposure)
        {
            HediffDef hediffDef = Props.hediff;
            float factor = SeverityFactor(distance) * exposure;
            if (Props.scaleWithStackCount)
            {
                factor *= parent.stackCount;
            }
            Hediff hediff = target.health.hediffSet.GetFirstHediffOfDef(hediffDef);
            if (hediff != null)
            {
                hediff.Severity = Mathf.Min(hediff.Severity + Props.severityIncrement * factor, hediffDef.maxSeverity);
                return;
            }

            // Created at its final severity: adding it first would briefly apply the def's initialSeverity.
            hediff = HediffMaker.MakeHediff(hediffDef, target, FindPart(target));
            hediff.Severity = Mathf.Min(Props.severityStart * factor, hediffDef.maxSeverity);
            HediffComp_Link link = hediff.TryGetComp<HediffComp_Link>();
            if (link != null)
            {
                link.drawConnection = false;
                link.other = parent;
            }
            target.health.AddHediff(hediff);
        }

        private BodyPartRecord FindPart(Pawn target)
        {
            BodyPartDef partDef = Props.affectedBodyPart;
            if (partDef == null)
            {
                return null;
            }
            List<BodyPartRecord> parts = target.RaceProps.body.AllParts;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].def == partDef)
                {
                    return parts[i];
                }
            }
            return null;
        }
    }
}
