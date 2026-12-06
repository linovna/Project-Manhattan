using System.Linq;
using RimWorld;
using Verse;
using Verse.Sound;

namespace ProjectManhattan
{
    /// <summary>
    /// Building component that triggers explosions and swaps building when conditions are met.
    ///
    /// ROLE IN ARCHITECTURE:
    /// - Monitors building health and/or temperature
    /// - Triggers sequential explosions when thresholds are reached
    /// - Swaps building using VEF SwappableBuilding system
    ///
    /// USED FOR:
    /// - Nuclear reactors that meltdown when overheating
    /// - Buildings that explode when destroyed
    /// - Any structure with damage or temperature-based triggers
    ///
    /// CALLS:
    /// - SequentialExplosionHelper: Delegates explosion orchestration
    /// - VEF.Buildings.SwappableBuilding: Performs building swap
    /// - ISwapTriggerSource (optional comp of the parent): temperature to monitor and whether a trigger can fire
    ///
    /// TRIGGERS:
    /// - Damage trigger: When HitPoints <= threshold percentage (checked on damage, applied on the next ticker call);
    ///   if destroyed outright, the explosions still happen and the building left by the swap is spawned in its place
    /// - Temperature trigger: When the monitored temperature >= threshold
    /// - Warning system: Sends letter before temperature threshold
    /// - None of them fires while the ISwapTriggerSource says it can't: the building is then damaged and destroyed as usual
    ///
    /// WORKFLOW:
    /// 1. The parent's ticker (Normal, Rare or Long, any of them works) monitors conditions
    /// 2. When threshold reached → the swap is scheduled on the map's TriggerSwapExecutor
    /// 3. Outside the things' ticks, ExecutePendingSwap() → TriggerSwap()
    /// 4. TriggerSequentialExplosion() runs the projectile's sequential explosions through SequentialExplosionHelper
    /// 5. Building is swapped to different def (e.g., reactor → molten wreck)
    ///
    /// The swap despawns the parent, so it is never done from the comp's tick: the comps ticked after this one (in any
    /// order, other mods can add comps) would run on a despawned thing.
    /// </summary>
    public class CompTriggerSwap : ThingComp
    {
        private enum SwapCause { None, Damage, Temperature }

        private bool hasTriggered = false;
        private bool hasWarned = false;
        private bool damageThresholdReached = false;
        /// <summary>Ticks elapsed since the last temperature check.</summary>
        private int tickCounter = 0;
        /// <summary>Swap decided during a tick, waiting for the TriggerSwapExecutor.</summary>
        private SwapCause pendingCause = SwapCause.None;

        private ISwapTriggerSource source;

        public CompProperties_TriggerSwap Props => (CompProperties_TriggerSwap)props;

        /// <summary>Temperature compared to the thresholds. Only valid while the parent is spawned.</summary>
        private float CurrentTemperature => source?.TriggerTemperature ?? parent.AmbientTemperature;

        private bool CanTrigger => source == null || source.CanTrigger;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            source = parent.AllComps.OfType<ISwapTriggerSource>().FirstOrDefault();
            if (pendingCause != SwapCause.None)
            {
                // Saved between the tick that decided it and the swap.
                parent.Map.GetComponent<TriggerSwapExecutor>().Register(this);
            }
        }

        public override void CompTick() => OnTickerCall(1);

        public override void CompTickRare() => OnTickerCall(GenTicks.TickRareInterval);

        public override void CompTickLong() => OnTickerCall(GenTicks.TickLongInterval);

        private void OnTickerCall(int elapsedTicks)
        {
            if (hasTriggered || pendingCause != SwapCause.None)
            {
                return;
            }

            // Set by PostPostApplyDamage; the swap is done here rather than in the middle of the damage processing.
            if (damageThresholdReached)
            {
                damageThresholdReached = false;
                if (CanTrigger)
                {
                    ScheduleSwap(SwapCause.Damage);
                    return;
                }
            }

            if (Props.enableTemperatureTrigger)
            {
                tickCounter += elapsedTicks;
                if (tickCounter >= Props.TemperatureCheckIntervalTicks)
                {
                    tickCounter = 0;
                    CheckTemperature();
                }
            }
        }

        public override void PostPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.PostPostApplyDamage(dinfo, totalDamageDealt);
            if (Props.enableDamageTrigger && !hasTriggered && !parent.Destroyed && parent.MaxHitPoints > 0
                && (float)parent.HitPoints / parent.MaxHitPoints <= Props.healthThresholdPercent)
            {
                damageThresholdReached = true;
            }
        }

        /// <summary>
        /// Destroyed in one blow, before reaching the threshold: it still explodes, and leaves the same building as the swap
        /// (a reactor must never disappear without leaving its radioactive wreck).
        /// </summary>
        public override void Notify_Killed(Map prevMap, DamageInfo? dinfo = null)
        {
            base.Notify_Killed(prevMap, dinfo);
            if (!Props.enableDamageTrigger || hasTriggered || prevMap == null || !CanTrigger)
            {
                return;
            }
            hasTriggered = true;
            SwapCause cause = pendingCause != SwapCause.None ? pendingCause : SwapCause.Damage;
            pendingCause = SwapCause.None;
            IntVec3 position = parent.Position;
            if (Props.sequentialExplosionProjectileDef != null)
            {
                TriggerSequentialExplosion(prevMap, position);
            }
            SpawnBuildingLeft(prevMap, position);
            SendTriggerLetter(cause, parent.LabelCap, 0f, prevMap, position);
        }

        /// <summary>Same as VEF's SwappableBuilding.Notify_Swap, for a parent that is no longer spawned.</summary>
        private void SpawnBuildingLeft(Map map, IntVec3 position)
        {
            VEF.Buildings.SwappableBuildingDetails details = parent.def.GetModExtension<VEF.Buildings.SwappableBuildingDetails>();
            if (details?.buildingLeft == null)
            {
                return;
            }
            Thing buildingLeft = ThingMaker.MakeThing(details.buildingLeft);
            // Items left on the footprint (debris, dropped gear) are moved aside rather than destroyed.
            GenSpawn.Spawn(buildingLeft, position, map, parent.Rotation, WipeMode.VanishOrMoveAside);
            if (buildingLeft.def.CanHaveFaction && parent.Faction != null)
            {
                buildingLeft.SetFaction(parent.Faction);
            }
            details.deconstructSound?.PlayOneShot(new TargetInfo(position, map));
        }

        /// <summary>
        /// Triggers the swap right now (explosion, then the building left), as a damage trigger would.
        /// Used when the building is caught in a nuclear vaporization: a reactor melts down instead of vanishing.
        /// </summary>
        /// <returns>False if it already triggered, isn't spawned or can't trigger (the caller then destroys it as usual).</returns>
        public bool TryForceTrigger()
        {
            if (hasTriggered || !parent.Spawned || !CanTrigger)
            {
                return false;
            }
            // Already scheduled: done now, with its own cause.
            TriggerSwap(pendingCause != SwapCause.None ? pendingCause : SwapCause.Damage);
            return true;
        }

        /// <summary>Called from a tick: the swap is left to the TriggerSwapExecutor, after the things' ticks.</summary>
        private void ScheduleSwap(SwapCause cause)
        {
            pendingCause = cause;
            parent.Map.GetComponent<TriggerSwapExecutor>().Register(this);
        }

        /// <summary>Called by the TriggerSwapExecutor: the swap scheduled by ScheduleSwap, if still due.</summary>
        public void ExecutePendingSwap()
        {
            if (pendingCause != SwapCause.None && !hasTriggered && parent.Spawned)
            {
                TriggerSwap(pendingCause);
            }
        }

        private void CheckTemperature()
        {
            if (!CanTrigger)
            {
                return;
            }

            float currentTemp = CurrentTemperature;
            float warningThreshold = Props.temperatureThreshold - Props.temperatureWarningOffset;

            if (currentTemp >= Props.temperatureThreshold)
            {
                ScheduleSwap(SwapCause.Temperature);
            }
            else if (!hasWarned && currentTemp >= warningThreshold)
            {
                hasWarned = true;
                SendTemperatureWarning(currentTemp);
            }
            else if (hasWarned && currentTemp < warningThreshold - Props.temperatureWarningResetMargin)
            {
                hasWarned = false;
            }
        }

        private void SendTemperatureWarning(float currentTemp)
        {
            if (Props.temperatureWarningLabelKey.NullOrEmpty() || Props.temperatureWarningTextKey.NullOrEmpty())
            {
                return;
            }

            Find.LetterStack.ReceiveLetter(
                Props.temperatureWarningLabelKey.Translate(),
                Props.temperatureWarningTextKey.Translate(
                    parent.LabelCap,
                    currentTemp.ToStringTemperature(),
                    Props.temperatureThreshold.ToStringTemperature(),
                    // A difference of temperatures: converted without the Fahrenheit offset.
                    (Props.temperatureThreshold - currentTemp).ToStringTemperatureOffset()),
                Props.temperatureWarningLetterDef ?? LetterDefOf.ThreatSmall,
                new LookTargets(parent));
        }

        private void TriggerSwap(SwapCause cause)
        {
            hasTriggered = true;
            damageThresholdReached = false;
            pendingCause = SwapCause.None;

            // Read before the swap despawns the parent.
            Map map = parent.Map;
            IntVec3 position = parent.Position;
            string label = parent.LabelCap;
            float temperature = CurrentTemperature;

            if (Props.sequentialExplosionProjectileDef != null && map != null)
            {
                TriggerSequentialExplosion(map, position);
            }

            if (parent is VEF.Buildings.SwappableBuilding swappable)
            {
                swappable.Notify_Swap();
            }
            else
            {
                Log.ErrorOnce($"[Project Manhattan] CompTriggerSwap on {parent.def.defName} requires thingClass to be VEF.Buildings.SwappableBuilding", parent.def.shortHash ^ 0x5A4B);
            }

            SendTriggerLetter(cause, label, temperature, map, position);
        }

        private void SendTriggerLetter(SwapCause cause, string label, float temperature, Map map, IntVec3 position)
        {
            string labelKey, textKey;
            LetterDef letterDef;
            TaggedString text;
            if (cause == SwapCause.Temperature)
            {
                labelKey = Props.temperatureThresholdLabelKey;
                textKey = Props.temperatureThresholdTextKey;
                letterDef = Props.temperatureThresholdLetterDef;
                if (labelKey.NullOrEmpty() || textKey.NullOrEmpty())
                {
                    return;
                }
                text = textKey.Translate(label, temperature.ToStringTemperature(), Props.temperatureThreshold.ToStringTemperature());
            }
            else
            {
                labelKey = Props.damageTriggerLabelKey;
                textKey = Props.damageTriggerTextKey;
                letterDef = Props.damageTriggerLetterDef;
                if (labelKey.NullOrEmpty() || textKey.NullOrEmpty())
                {
                    return;
                }
                text = textKey.Translate(label);
            }
            Find.LetterStack.ReceiveLetter(labelKey.Translate(), text, letterDef ?? LetterDefOf.ThreatBig, new TargetInfo(position, map));
        }

        private void TriggerSequentialExplosion(Map map, IntVec3 position)
        {
            ThingDef projectileDef = Props.sequentialExplosionProjectileDef;
            ModExtension_SequentialExplosions extension = projectileDef.GetModExtension<ModExtension_SequentialExplosions>();
            if (extension == null)
            {
                // Already reported by CompProperties_TriggerSwap.ConfigErrors.
                return;
            }
            // Same pipeline as a projectile impact: explosions, hediffs, game conditions, letters and vaporization.
            SequentialExplosionHelper.ProcessSequentialExplosions(map, position, parent, null, null, projectileDef, extension);
        }

        public override string CompInspectStringExtra()
        {
            if (hasTriggered || !parent.Spawned || !Props.enableTemperatureTrigger || Props.temperatureStatusKey.NullOrEmpty())
            {
                return null;
            }

            string text = Props.temperatureStatusKey.Translate(
                CurrentTemperature.ToStringTemperature(),
                Props.temperatureThreshold.ToStringTemperature()
            );
            if (source != null && !Props.temperatureRateKey.NullOrEmpty())
            {
                float rate = source.TriggerTemperatureRatePerHour;
                string rateText = (rate > 0f ? "+" : "") + rate.ToStringTemperatureOffset("F1");
                text += "\n" + Props.temperatureRateKey.Translate(rateText);
            }
            return text;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref hasTriggered, "hasTriggered", false);
            Scribe_Values.Look(ref hasWarned, "hasWarned", false);
            Scribe_Values.Look(ref damageThresholdReached, "damageThresholdReached", false);
            Scribe_Values.Look(ref tickCounter, "tickCounter", 0);
            Scribe_Values.Look(ref pendingCause, "pendingCause", SwapCause.None);
        }
    }
}
