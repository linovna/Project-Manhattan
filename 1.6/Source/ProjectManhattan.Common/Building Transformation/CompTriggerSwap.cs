using RimWorld;
using Verse;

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
    /// 
    /// TRIGGERS:
    /// - Damage trigger: When HitPoints <= threshold percentage
    /// - Temperature trigger: When AmbientTemperature >= threshold
    /// - Warning system: Sends letter before temperature threshold
    /// 
    /// WORKFLOW:
    /// 1. CompTick() / CompTickRare() monitors conditions
    /// 2. When threshold reached → TriggerSwap() is called
    /// 3. TriggerSequentialExplosion() creates explosions using Helper
    /// 4. Building is swapped to different def (e.g., reactor → molten wreck)
    /// </summary>
    public class CompTriggerSwap : ThingComp
    {
        private bool hasTriggered = false;
        private bool hasWarned = false;
        private int tickCounter = 0;
        private int rareTickCounter = 0;

        public CompProperties_TriggerSwap Props => (CompProperties_TriggerSwap)props;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);

            if (!Props.enableDamageTrigger && !Props.enableTemperatureTrigger)
            {
                Log.Error($"[Project Manhattan] CompTriggerSwap on {parent.def.defName}: Both enableDamageTrigger and enableTemperatureTrigger are false. At least one trigger must be enabled.");
            }
        }

        public override void CompTick()
        {
            base.CompTick();

            if (hasTriggered)
            {
                return;
            }

            if (Props.enableDamageTrigger)
            {
                float healthPercent = (float)parent.HitPoints / parent.MaxHitPoints;

                if (healthPercent <= Props.healthThresholdPercent)
                {
                    TriggerSwap("damage");
                    return;
                }
            }

            if (Props.enableTemperatureTrigger && Props.checkIntervalTicks > 0)
            {
                tickCounter++;
                if (tickCounter >= Props.checkIntervalTicks)
                {
                    tickCounter = 0;
                    CheckTemperature();
                }
            }
        }

        public override void CompTickRare()
        {
            base.CompTickRare();

            if (hasTriggered || !Props.enableTemperatureTrigger || Props.checkIntervalTicks > 0)
            {
                return;
            }

            rareTickCounter++;
            if (rareTickCounter >= Props.checkIntervalRareTicks)
            {
                rareTickCounter = 0;
                CheckTemperature();
            }
        }

        private void CheckTemperature()
        {
            float currentTemp = parent.AmbientTemperature;
            float warningThreshold = Props.temperatureThreshold - Props.temperatureWarningOffset;

            if (currentTemp >= Props.temperatureThreshold)
            {
                TriggerSwap("temperature");
            }
            else if (!hasWarned && currentTemp >= warningThreshold)
            {
                hasWarned = true;
                SendTemperatureWarning(currentTemp);
            }
            else if (hasWarned && currentTemp < warningThreshold - 20f)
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

            TaggedString letterLabel = Props.temperatureWarningLabelKey.Translate();
            TaggedString letterText = Props.temperatureWarningTextKey.Translate(
                parent.LabelCap,
                currentTemp.ToStringTemperature(),
                Props.temperatureThreshold.ToStringTemperature(),
                (Props.temperatureThreshold - currentTemp).ToStringTemperature()
            );

            LetterDef letterDef = Props.temperatureWarningLetterDef ?? LetterDefOf.ThreatBig;

            Find.LetterStack.ReceiveLetter(
                letterLabel,
                letterText,
                letterDef,
                new LookTargets(parent)
            );
        }

        private void TriggerSwap(string cause)
        {
            hasTriggered = true;

            if (Props.sequentialExplosionProjectileDef != null)
            {
                TriggerSequentialExplosion();
            }

            if (parent is VEF.Buildings.SwappableBuilding swappable)
            {
                swappable.Notify_Swap();
            }
            else
            {
                Log.Error($"CompTriggerSwap on {parent.def.defName} requires thingClass to be VEF.Buildings.SwappableBuilding");
            }

            if (cause == "temperature")
            {
                if (!Props.temperatureThresholdLabelKey.NullOrEmpty() && !Props.temperatureThresholdTextKey.NullOrEmpty())
                {
                    TaggedString letterLabel = Props.temperatureThresholdLabelKey.Translate();
                    TaggedString letterText = Props.temperatureThresholdTextKey.Translate(
                        parent.LabelCap,
                        parent.AmbientTemperature.ToStringTemperature()
                    );

                    LetterDef letterDef = Props.temperatureThresholdLetterDef ?? LetterDefOf.ThreatBig;

                    Find.LetterStack.ReceiveLetter(
                        letterLabel,
                        letterText,
                        letterDef,
                        new LookTargets(parent)
                    );
                }
            }
        }

        private void TriggerSequentialExplosion()
        {
            Map map = parent.Map;
            if (map == null)
            {
                return;
            }

            IntVec3 center = parent.Position;
            ThingDef projectileDef = Props.sequentialExplosionProjectileDef;
            ProjectileProperties props = projectileDef?.projectile;
            ModExtension_SequentialExplosions extension = projectileDef?.GetModExtension<ModExtension_SequentialExplosions>();

            if (extension == null)
            {
                Log.Warning($"[Project Manhattan] CompTriggerSwap: projectile {projectileDef?.defName ?? "null"} has no ModExtension_SequentialExplosions.");
                return;
            }

            int baseDelay = props?.explosionDelay ?? 0;
            Thing instigator = parent;
            SequentialExplosionScheduler scheduler = null;

            if (!extension.compositeExplosions.NullOrEmpty())
            {
                for (int i = 0; i < extension.compositeExplosions.Count; i++)
                {
                    ExplosionApplication step = extension.compositeExplosions[i];
                    if (step == null) continue;

                    int totalDelay = baseDelay + step.countdown;
                    if (totalDelay <= 0)
                    {
                        SequentialExplosionLogic.ExecuteExplosionStep(step, map, center, instigator, null, projectileDef, null, extension);
                    }
                    else
                    {
                        if (scheduler == null)
                        {
                            scheduler = SequentialExplosionScheduler.GetOrCreate(map);
                        }

                        if (scheduler != null)
                        {
                            int triggerTick = Find.TickManager.TicksGame + totalDelay;
                            scheduler.QueueExplosion(step, i, center, instigator, null, projectileDef, null, extension, triggerTick);
                        }
                    }
                }
            }

            if (!extension.hediffApplications.NullOrEmpty())
            {
                for (int i = 0; i < extension.hediffApplications.Count; i++)
                {
                    HediffApplication application = extension.hediffApplications[i];
                    if (application == null) continue;

                    int totalDelay = baseDelay + application.countdown;
                    if (totalDelay <= 0)
                    {
                        SequentialExplosionLogic.ExecuteHediffApplication(application, map, center, instigator, props, projectileDef, extension);
                    }
                    else
                    {
                        if (scheduler == null)
                        {
                            scheduler = SequentialExplosionScheduler.GetOrCreate(map);
                        }

                        if (scheduler != null)
                        {
                            int triggerTick = Find.TickManager.TicksGame + totalDelay;
                            scheduler.QueueHediffApplication(application, i, center, instigator, props, projectileDef, extension, triggerTick);
                        }
                    }
                }
            }

            if (!extension.gameConditionApplications.NullOrEmpty())
            {
                for (int i = 0; i < extension.gameConditionApplications.Count; i++)
                {
                    GameConditionApplication application = extension.gameConditionApplications[i];
                    if (application == null) continue;

                    int totalDelay = baseDelay + application.countdown;
                    if (totalDelay <= 0)
                    {
                        SequentialExplosionLogic.ExecuteGameConditionApplication(application, map, center, instigator, props, projectileDef);
                    }
                    else
                    {
                        if (scheduler == null)
                        {
                            scheduler = SequentialExplosionScheduler.GetOrCreate(map);
                        }

                        if (scheduler != null)
                        {
                            int triggerTick = Find.TickManager.TicksGame + totalDelay;
                            scheduler.QueueGameConditionApplication(application, i, center, instigator, props, projectileDef, extension, triggerTick);
                        }
                    }
                }
            }
        }

        public override string CompInspectStringExtra()
        {
            if (hasTriggered || !Props.enableTemperatureTrigger)
            {
                return null;
            }

            float currentTemp = parent.AmbientTemperature;
            return "ProjectManhattan.ReactorTemperatureStatus".Translate(
                currentTemp.ToStringTemperature(),
                Props.temperatureThreshold.ToStringTemperature()
            );
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref hasTriggered, "hasTriggered", false);
            Scribe_Values.Look(ref hasWarned, "hasWarned", false);
            Scribe_Values.Look(ref tickCounter, "tickCounter", 0);
            Scribe_Values.Look(ref rareTickCounter, "rareTickCounter", 0);
        }
    }
}
