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

        private static Room tempWorkingRoom;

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

                // First, collect affected pawns in a temporary list
                var pawnsToAffect = new List<(Pawn pawn, float distance)>();

                foreach (Pawn pawn in parent.MapHeld.mapPawns.AllPawnsSpawned)
                {
                    if (pawn == null || pawn.health == null)
                        continue;

                    if (IsPawnAffected(pawn))
                    {
                        float distance = GetPositionRange(pawn.PositionHeld, true);
                        if (distance != -1f)
                            pawnsToAffect.Add((pawn, distance));
                    }
                    if (pawn.carryTracker != null && pawn.carryTracker.CarriedThing is Pawn carriedPawn && carriedPawn.health != null && IsPawnAffected(carriedPawn))
                    {
                        float distance = GetPositionRange(pawn.PositionHeld, true);
                        if (distance != -1f)
                            pawnsToAffect.Add((carriedPawn, distance));
                    }
                }

                // Then, apply the hediffs after the iteration to avoid modifying collections during enumeration (eg. Pawn death)
                foreach (var (pawn, distance) in pawnsToAffect)
                {
                    GiveOrUpdateHediff(pawn, distance);
                }

                tempWorkingRoom = null;
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in CompTick : {ex}");
            }
        }

        private bool IsPawnAffected(Pawn target)
        {
            try
            {
                if (powerTrader != null && !powerTrader.PowerOn)
                    return false;

                if (target.Dead || target.health == null)
                    return false;

                if (target == parent && !Props.canTargetSelf)
                    return false;

                if (!IsAllowedPawnType(target))
                    return false;

                // Room/indoor/outdoor checks
                if (!Props.worksInside)
                {
                    if (!Props.worksOutside)
                        return false;

                    tempWorkingRoom = parent.GetRoom();
                    Room room = tempWorkingRoom;
                    if (room != null && !room.PsychologicallyOutdoors)
                        return false;
                }
                else if (!Props.worksOutside)
                {
                    tempWorkingRoom = parent.GetRoom();
                    if (tempWorkingRoom == null || tempWorkingRoom.PsychologicallyOutdoors)
                        return false;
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

        private float GetPositionRange(IntVec3 position, bool cacheRoom)
        {
            try
            {
                float distance = (float)position.DistanceTo(parent.PositionHeld);

                if (range > 0f && distance > range)
                    return -1f;

                if (!Props.sameRoomOnly)
                    return distance;

                Room currentRoom = position.GetRoom(parent.MapHeld);
                Room parentRoom = cacheRoom
                    ? (tempWorkingRoom ?? (tempWorkingRoom = parent.GetRoom()))
                    : (tempWorkingRoom ?? parent.GetRoom());

                if (currentRoom == parentRoom)
                    return distance;
                else
                    return -1f;
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in GetPositionRange for position {position} : {ex}");
                return -1f;
            }
        }

        private float CalculateSeverityFactor(Pawn target, float distance)
        {
            if (!Props.rangeAffectsSeverity)
            {
                return 1f;
            }

            float minFull = Mathf.Clamp(Props.minFullSeverityRadius, 0f, range);

            if (range <= minFull || distance <= minFull)
            {
                return 1f;
            }

            float t = Mathf.InverseLerp(minFull, range, distance);
            return Mathf.Lerp(1f, 0.1f, t);
        }

        private void GiveOrUpdateHediff(Pawn target, float distance)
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
                    float startSeverity = Props.severityStart * severityFactor;
                    if (Props.useToxicResistance)
                    {
                        startSeverity *= Mathf.Max(1f - target.GetStatValue(StatDefOf.ToxicResistance), 0f);
                        startSeverity *= Mathf.Max(1f - target.GetStatValue(StatDefOf.ToxicEnvironmentResistance), 0f);
                    }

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
                    float severityToApply = Props.severityIncrement * severityFactor;
                    if (Props.useToxicResistance)
                    {
                        severityToApply *= Mathf.Max(1f - target.GetStatValue(StatDefOf.ToxicResistance), 0f);
                        severityToApply *= Mathf.Max(1f - target.GetStatValue(StatDefOf.ToxicEnvironmentResistance), 0f);
                    }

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