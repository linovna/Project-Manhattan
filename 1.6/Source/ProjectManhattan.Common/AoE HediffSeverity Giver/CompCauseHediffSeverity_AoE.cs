using RimWorld;
using UnityEngine;
using Verse;
using System.Collections.Generic;

namespace ProjectManhattan
{
    public class CompCauseHediffSeverity_AoE : ThingComp
    {
        public float range;
        public float severityStart;
        public float severityIncrement;

        public CompProperties_CompCauseHediffSeverity_AoE Props => (CompProperties_CompCauseHediffSeverity_AoE)props;

        private CompPowerTrader powerTrader;

        private readonly List<(Pawn pawn, float distance, float resistanceFactor)> pawnsInRangeBuffer = new List<(Pawn pawn, float distance, float resistanceFactor)>();
        private Map cachedParentMap;
        private Room cachedParentRoom;
        private bool cachedParentRoomOutdoors;
        private bool cachedParentUsesOutdoorTemp;
        private IntVec3 cachedParentPosition;

        private int ticksUntilNextCheck = -1;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            powerTrader = parent.TryGetComp<CompPowerTrader>();
        }

        public override void PostPostMake()
        {
            base.PostPostMake();
            range = Props.range;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref range, "range", 0f);
            Scribe_Values.Look(ref ticksUntilNextCheck, "ticksUntilNextCheck", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (range <= 0f)
                {
                    range = Props.range;
                }

                if (ticksUntilNextCheck < 0)
                {
                    ticksUntilNextCheck = GetInitialCountdownOffset();
                }
            }
        }

        private void CacheParentSpatialContext()
        {
            cachedParentMap = parent.MapHeld;
            cachedParentPosition = parent.PositionHeld;
            cachedParentRoom = parent.GetRoom();
            cachedParentRoomOutdoors = cachedParentRoom?.PsychologicallyOutdoors ?? true;
            cachedParentUsesOutdoorTemp = cachedParentRoom?.UsesOutdoorTemperature ?? true;
        }

        private bool ShouldProcessThisCall()
        {
            int interval = Mathf.Max(1, Props.checkInterval);

            if (ticksUntilNextCheck < 0)
            {
                ticksUntilNextCheck = GetInitialCountdownOffset();
            }

            if (ticksUntilNextCheck > 0)
            {
                ticksUntilNextCheck--;
                return false;
            }

            ticksUntilNextCheck = interval - 1;
            return true;
        }

        private int GetInitialCountdownOffset()
        {
            int interval = Mathf.Max(1, Props.checkInterval);
            if (interval <= 1)
            {
                return 0;
            }

            int hash = Gen.HashCombineInt(parent.thingIDNumber, 61543);
            return hash % interval;
        }

        public override void CompTick()
        {
            TickInterval();
        }

        public override void CompTickRare()
        {
            TickInterval();
        }

        public override void CompTickLong()
        {
            TickInterval();
        }

        public virtual void TickInterval()
        {
            try
            {
                if (!ShouldProcessThisCall())
                    return;

                if (powerTrader != null && !powerTrader.PowerOn)
                    return;

                if (!parent.SpawnedOrAnyParentSpawned)
                    return;

                CacheParentSpatialContext();

                if (cachedParentMap == null)
                    return;

                pawnsInRangeBuffer.Clear();

                // Use radial pattern if range is within limits
                bool usedRadialPattern = false;
                if (range > 0f && range <= GenRadial.MaxRadialPatternRadius)
                {
                    usedRadialPattern = true;
                    foreach (Thing thing in GenRadial.RadialDistinctThingsAround(cachedParentPosition, cachedParentMap, range, true))
                    {
                        if (thing is Pawn pawn)
                        {
                            EvaluatePawnCandidate(pawn);
                        }
                    }
                }

                // Fallback to checking all pawns if radial pattern was not used
                if (!usedRadialPattern)
                {
                    var allPawns = cachedParentMap.mapPawns?.AllPawnsSpawned;
                    if (allPawns == null || allPawns.Count == 0)
                        return;

                    foreach (Pawn pawn in allPawns)
                    {
                        EvaluatePawnCandidate(pawn);
                    }
                }

                for (int i = 0; i < pawnsInRangeBuffer.Count; i++)
                {
                    var (pawn, distance, resistanceFactor) = pawnsInRangeBuffer[i];
                    GiveOrUpdateHediff(pawn, distance, resistanceFactor);
                }
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in CompTick : {ex}");
            }
            finally
            {
                pawnsInRangeBuffer.Clear();
                cachedParentMap = null;
                cachedParentRoom = null;
            }
        }

        private void EvaluatePawnCandidate(Pawn pawn)
        {
            if (pawn == null || pawn.health == null)
                return;

            bool distanceComputed = false;
            float distance = -1f;

            if (IsPawnAffected(pawn, out float resistanceFactor))
            {
                distance = GetPositionRange(pawn.PositionHeld);
                distanceComputed = true;
                if (distance != -1f)
                {
                    pawnsInRangeBuffer.Add((pawn, distance, resistanceFactor));
                }
            }

            Pawn carriedPawn = pawn.carryTracker?.CarriedThing as Pawn;
            if (carriedPawn != null && carriedPawn.health != null && IsPawnAffected(carriedPawn, out float carriedResistanceFactor))
            {
                if (!distanceComputed)
                {
                    distance = GetPositionRange(pawn.PositionHeld);
                    distanceComputed = true;
                }

                if (distance != -1f)
                {
                    pawnsInRangeBuffer.Add((carriedPawn, distance, carriedResistanceFactor));
                }
            }
        }
        private bool IsPawnAffected(Pawn target, out float resistanceFactor)
        {
            resistanceFactor = 1f;
            try
            {
                if (target == null || target.Dead || target.health == null)
                    return false;

                if (target == parent && !Props.canTargetSelf)
                    return false;

                if (!IsAllowedPawnType(target))
                    return false;

                // Check worksOutside: only work if parent is in a roofed room when false
                if (!Props.worksOutside)
                {
                    bool parentIsInRoofedRoom = cachedParentRoom != null && !cachedParentUsesOutdoorTemp;
                    if (!parentIsInRoofedRoom)
                        return false;
                }

                if (Props.useToxicResistance)
                {
                    float toxicResistance = target.GetStatValue(StatDefOf.ToxicResistance);
                    float environmentResistance = target.GetStatValue(StatDefOf.ToxicEnvironmentResistance);

                    if (toxicResistance >= 1f || environmentResistance >= 1f)
                        return false;

                    resistanceFactor = Mathf.Max(1f - toxicResistance, 0f) * Mathf.Max(1f - environmentResistance, 0f);
                }

                return true;
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in IsPawnAffected for {target?.LabelShort ?? "null"} : {ex}");
                return false;
            }
        }

        private bool IsAllowedPawnType(Pawn target)
        {
            try
            {
                RaceProperties raceProps = target.RaceProps;
                if (raceProps.Humanlike)
                    return Props.allowHumanlike;
                if (raceProps.Dryad)
                    return Props.allowDryads;
                if (raceProps.Insect)
                    return Props.allowInsects;
                if (raceProps.Animal)
                    return Props.allowAnimals;
                if (raceProps.IsMechanoid)
                    return Props.allowMechanoids;
                if (raceProps.IsAnomalyEntity)
                    return Props.allowEntities;
                return false;
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in IsAllowedPawnType for {target?.LabelShort ?? "null"} : {ex}");
                return false;
            }
        }

        private float GetPositionRange(IntVec3 position)
        {
            try
            {
                float distance = position.DistanceTo(cachedParentPosition);

                if (range > 0f && distance > range)
                    return -1f;

                if (cachedParentMap == null)
                    return distance;

                // sameRoofedRoomOnly: if parent is in a roofed room, limit to that room only
                if (Props.sameRoofedRoomOnly)
                {
                    bool parentIsInRoofedRoom = cachedParentRoom != null && !cachedParentUsesOutdoorTemp;
                    if (parentIsInRoofedRoom)
                    {
                        Room currentRoom = position.GetRoom(cachedParentMap);
                        if (currentRoom != cachedParentRoom)
                            return -1f;
                    }
                    // If parent is NOT in a roofed room, no room limitation (full radius)
                }
                // sameRoomOnly: if parent is in any room (roofed or not), limit to that room
                else if (Props.sameRoomOnly)
                {
                    if (cachedParentRoom != null)
                    {
                        Room currentRoom = position.GetRoom(cachedParentMap);
                        if (currentRoom != cachedParentRoom)
                            return -1f;
                    }
                    // If parent is NOT in a room, no room limitation (full radius)
                }
                // If both are false, no room limitation at all

                return distance;
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in GetPositionRange for position {position} : {ex}");
                return -1f;
            }
        }

        private float CalculateSeverityFactor(Pawn target, float distance)
        {
            if (!Props.severityFalloff)
            {
                return 1f;
            }

            float minFull = Mathf.Clamp(Props.minFullSeverityRadius, 0f, range);

            if (range <= minFull || distance <= minFull)
            {
                return 1f;
            }

            float t = Mathf.InverseLerp(minFull, range, distance);
            return Mathf.Lerp(1f, 0.2f, t);
        }

        private void GiveOrUpdateHediff(Pawn target, float distance, float resistanceFactor)
        {
            try                                                   
            {
                Hediff hediff = target.health.hediffSet.GetFirstHediffOfDef(Props.hediff);
                float maxSeverity = Props.hediff.maxSeverity;
                float severityFactor = CalculateSeverityFactor(target, distance);

                // If specified, find the target body part
                BodyPartRecord targetBodyPart = null;
                if (Props.affectedBodyPart != null)
                {
                    targetBodyPart = target.RaceProps.body.AllParts.Find(p => p.def == Props.affectedBodyPart);
                }

                // Add hediff if not present
                if (hediff == null)
                {
                    // Calculate initial severity with resistance if specified
                    float startSeverity = Props.severityStart * severityFactor * resistanceFactor;

                    // Add Hediff with initial severity
                    hediff = target.health.AddHediff(Props.hediff, targetBodyPart);
                    hediff.Severity = Mathf.Min(startSeverity, maxSeverity);
                    HediffComp_Link hediffComp_Link = hediff.TryGetComp<HediffComp_Link>();
                    if (hediffComp_Link != null)
                    {
                        hediffComp_Link.drawConnection = false;
                        hediffComp_Link.other = parent;
                    }
                }
                // Increase severity if already present
                else
                {
                    // Calculate severity increment with resistance if specified
                    float severityToApply = Props.severityIncrement * severityFactor * resistanceFactor;

                    // Increase severity
                    hediff.Severity = Mathf.Min(hediff.Severity + severityToApply, maxSeverity);
                }
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in GiveOrUpdateHediff for {target?.LabelShort ?? "null"} : {ex}");
            }
        }
    }
}
