using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ProjectManhattan
{
    public class CompCauseHediffSeverity_AoE : ThingComp
    {
        public float range;
        public float severityStart;
        public float severityIncrement;
        private Sustainer activeSustainer;
        private bool lastIntervalActive;

        public CompProperties_CompCauseHediffSeverity_AoE Props => (CompProperties_CompCauseHediffSeverity_AoE)props;
        private CompPowerTrader PowerTrader => parent.TryGetComp<CompPowerTrader>();

        private static Room tempWorkingRoom;

        private bool IsPawnAffected(Pawn target)
        {
            try
            {
                if (PowerTrader != null && !PowerTrader.PowerOn)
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

                return IsPositionInRange(target.PositionHeld, true);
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

        private bool IsPositionInRange(IntVec3 position, bool cacheRoom)
        {
            try
            {
                if (Props.range > 0f && (float)position.DistanceToSquared(parent.PositionHeld) > Props.range * Props.range)
                    return false;

                if (!Props.sameRoomOnly)
                    return true;

                if (cacheRoom)
                    return position.GetRoom(parent.MapHeld) == (tempWorkingRoom ?? (tempWorkingRoom = parent.GetRoom()));
                return position.GetRoom(parent.MapHeld) == (tempWorkingRoom ?? parent.GetRoom());
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in IsPositionInRange for position {position} : {ex}");
                return false;
            }
        }

        public override void PostPostMake()
        {
            try
            {
                base.PostPostMake();
                range = Props.range;
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in PostPostMake : {ex}");
            }
        }

        public override void PostExposeData()
        {
            try
            {
                base.PostExposeData();
                Scribe_Values.Look(ref range, "range", 0f);
                if (Scribe.mode == LoadSaveMode.PostLoadInit && range <= 0f)
                {
                    range = Props.range;
                }
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in PostExposeData : {ex}");
            }
        }

        public override void CompTick()
        {
            try
            {
                MaintainSustainer();
                if (!parent.IsHashIntervalTick(Props.checkInterval))
                    return;

                CompPowerTrader compPowerTrader = parent.TryGetComp<CompPowerTrader>();
                if (compPowerTrader != null && !compPowerTrader.PowerOn)
                    return;

                lastIntervalActive = false;
                if (!parent.SpawnedOrAnyParentSpawned)
                    return;

                foreach (Pawn pawn in parent.MapHeld.mapPawns.AllPawnsSpawned)
                {
                    try
                    {
                        if (IsPawnAffected(pawn))
                        {
                            GiveOrUpdateHediff(pawn);
                        }

                        if (pawn.carryTracker.CarriedThing is Pawn target && IsPawnAffected(target))
                        {
                            GiveOrUpdateHediff(target);
                        }
                    }
                    catch (System.Exception ex)
                    {
                        Log.Error($"[CompRadioactive] Error processing pawn {pawn?.LabelShort ?? "null"} : {ex}");
                    }
                }
                tempWorkingRoom = null;
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in CompTick : {ex}");
            }
        }

        private void GiveOrUpdateHediff(Pawn target)
        {
            try
            {
                Hediff hediff = target.health.hediffSet.GetFirstHediffOfDef(Props.hediff);
                float maxSeverity = Props.hediff.maxSeverity;

                // Find the target body part if specified
                BodyPartRecord targetBodyPart = null;
                if (Props.part != null)
                {
                    targetBodyPart = target.RaceProps.body.AllParts.Find(p => p.def == Props.part);
                }

                if (hediff == null)
                {
                    hediff = target.health.AddHediff(Props.hediff, targetBodyPart);
                    hediff.Severity = Mathf.Min(Props.severityStart, maxSeverity);
                    HediffComp_Link hediffComp_Link = hediff.TryGetComp<HediffComp_Link>();
                    if (hediffComp_Link != null)
                    {
                        hediffComp_Link.drawConnection = false;
                        hediffComp_Link.other = parent;
                    }
                }
                else
                {
                    hediff.Severity = Mathf.Min(hediff.Severity + Props.severityIncrement, maxSeverity);
                }

                lastIntervalActive = true;
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in GiveOrUpdateHediff for {target?.LabelShort ?? "null"} : {ex}");
            }
        }

        // Sound management
        private void MaintainSustainer()
        {
            try
            {
                if (lastIntervalActive && Props.activeSound != null)
                {
                    if (activeSustainer == null || activeSustainer.Ended)
                    {
                        activeSustainer = Props.activeSound.TrySpawnSustainer(SoundInfo.InMap(new TargetInfo(parent)));
                    }

                    activeSustainer.Maintain();
                }
                else if (activeSustainer != null)
                {
                    activeSustainer.End();
                    activeSustainer = null;
                }
            }
            catch (System.Exception ex)
            {
                Log.Error($"[CompRadioactive] Error in MaintainSustainer : {ex}");
            }
        }
    }
}