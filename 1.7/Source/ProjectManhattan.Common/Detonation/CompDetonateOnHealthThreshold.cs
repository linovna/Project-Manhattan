using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace ProjectManhattan
{
    public class CompProperties_DetonateOnHealthThreshold : CompProperties
    {
        public float healthThresholdPercent = 0.5f;

        public ThingDef detonateProjectile;

        /// <summary>
        /// Once the health threshold is reached, delay before detonating <see cref="detonateProjectile"/>, during which
        /// the vanilla burning wick (overlay and hiss) is shown, like vanilla shells.
        /// </summary>
        public IntRange wickTicks = new IntRange(60, 120);

        /// <summary>
        /// Optional. When set, the player can arm the ammunition where it lies (gizmo): once the countdown ends,
        /// this projectile is detonated instead of <see cref="detonateProjectile"/>. Damage still triggers detonateProjectile.
        /// </summary>
        public ThingDef armedDetonateProjectile;

        /// <summary>Delay between arming and detonation, in ticks.</summary>
        public int armingCountdownTicks = 2500;

        public CompProperties_DetonateOnHealthThreshold()
        {
            compClass = typeof(CompDetonateOnHealthThreshold);
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
            {
                yield return error;
            }
            if (detonateProjectile == null)
            {
                yield return "detonateProjectile is null. Must reference a valid projectile ThingDef.";
            }
            else if (!detonateProjectile.HasModExtension<ModExtension_SequentialExplosions>())
            {
                Log.Warning($"{parentDef.defName}: detonateProjectile '{detonateProjectile.defName}' lacks ModExtension_SequentialExplosions. Only its default explosion will happen.");
            }
            if (healthThresholdPercent < 0f || healthThresholdPercent > 1f)
            {
                yield return $"healthThresholdPercent must be between 0.0 and 1.0, but is {healthThresholdPercent}.";
            }
            if (armedDetonateProjectile != null && armingCountdownTicks <= 0)
            {
                yield return $"armingCountdownTicks must be positive, but is {armingCountdownTicks}.";
            }
        }
    }

    /// <summary>
    /// Ammunition that detonates (as <see cref="CompProperties_DetonateOnHealthThreshold.detonateProjectile"/>)
    /// once damaged below a health threshold, or when destroyed outright.
    /// Damage below the threshold only sets a flag: the detonation happens on the next tick, outside of the damage
    /// processing. Destroyed outright, it detonates right away (Notify_Killed), like vanilla's CompExplosive.
    /// The way the projectile is launched depends on Combat Extended, so it is provided by the CE / non-CE assembly
    /// through <see cref="Launcher"/>.
    /// If <see cref="CompProperties_DetonateOnHealthThreshold.armedDetonateProjectile"/> is set, the player can also arm
    /// a single, unstacked piece of ammunition: like a light switch, the toggle calls a colonist who arms (or disarms) it.
    /// Once armed it is forbidden (so nobody hauls it) and detonates as that projectile when the countdown ends. Moving it (pick up, stack merge) disarms it; damage below the threshold still detonates
    /// it as <see cref="CompProperties_DetonateOnHealthThreshold.detonateProjectile"/>.
    /// </summary>
    public class CompDetonateOnHealthThreshold : ThingComp
    {
        /// <summary>
        /// Spawns and detonates a projectile at a cell, launched by the given ammunition (so the explosion and its
        /// fragments have an instigator for damage and combat logs). Set at startup by ProjectManhattan.CE or ProjectManhattan.NotCE.
        /// </summary>
        public static Action<Thing, ThingDef, IntVec3, Map> Launcher;

        private bool hasDetonated;
        private bool thresholdReached;
        private bool armed;
        private int ticksUntilArmedDetonation = -1;
        /// <summary>State requested by the player through the toggle; a colonist applies it (like a light switch).</summary>
        private bool wantArmed;
        /// <summary>Ticks left before the damage detonation; -1 while the wick is not lit.</summary>
        private int wickTicksLeft = -1;
        private Sustainer wickSustainer;
        private OverlayHandle? wickOverlay;

        private CompProperties_DetonateOnHealthThreshold Props => (CompProperties_DetonateOnHealthThreshold)props;

        private bool CanBeArmed => Props.armedDetonateProjectile != null;

        public bool Armed => armed;

        /// <summary>True when a colonist has to come and arm / disarm the ammunition.</summary>
        public bool WantsToggle => CanBeArmed && !hasDetonated && wantArmed != armed;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref hasDetonated, "hasDetonated", false);
            Scribe_Values.Look(ref thresholdReached, "thresholdReached", false);
            Scribe_Values.Look(ref armed, "armed", false);
            Scribe_Values.Look(ref ticksUntilArmedDetonation, "ticksUntilArmedDetonation", -1);
            Scribe_Values.Look(ref wantArmed, "wantArmed", armed);
            Scribe_Values.Look(ref wickTicksLeft, "wickTicksLeft", -1);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
            {
                yield return gizmo;
            }
            if (!CanBeArmed || !parent.Spawned || hasDetonated)
            {
                yield break;
            }

            string countdown = Props.armingCountdownTicks.ToStringSecondsFromTicks();
            Command_Toggle toggle = new Command_Toggle
            {
                defaultLabel = "ProjectManhattan.ArmWarheadLabel".Translate(),
                defaultDesc = "ProjectManhattan.ArmWarheadDesc".Translate(countdown),
                icon = parent.def.uiIcon,
                isActive = () => wantArmed,
                toggleAction = () =>
                {
                    if (wantArmed)
                    {
                        SetWantArmed(false);
                    }
                    else
                    {
                        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                            "ProjectManhattan.ArmWarheadConfirm".Translate(countdown), () => SetWantArmed(true), destructive: true));
                    }
                }
            };
            if (!wantArmed && parent.stackCount > 1)
            {
                toggle.Disable("ProjectManhattan.ArmWarheadStackDisabled".Translate());
            }
            yield return toggle;
        }

        /// <summary>Right-click with a selected colonist: that colonist is ordered to arm / disarm it right away.</summary>
        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption option in base.CompFloatMenuOptions(selPawn))
            {
                yield return option;
            }
            if (!CanBeArmed || !parent.Spawned || hasDetonated || selPawn == null || !selPawn.IsColonistPlayerControlled)
            {
                yield break;
            }

            bool arming = !armed;
            string label = (arming ? "ProjectManhattan.ArmWarheadFloatMenu" : "ProjectManhattan.DisarmWarheadFloatMenu")
                .Translate(parent.LabelShort);

            if (arming && parent.stackCount > 1)
            {
                yield return new FloatMenuOption(label + ": " + "ProjectManhattan.ArmWarheadStackDisabled".Translate(), null);
                yield break;
            }
            WorkTypeDef basicWork = DefDatabase<WorkTypeDef>.GetNamedSilentFail("BasicWorker");
            if (basicWork != null && selPawn.WorkTypeIsDisabled(basicWork))
            {
                yield return new FloatMenuOption(label + ": " + "CannotPrioritizeWorkTypeDisabled".Translate(basicWork.gerundLabel), null);
                yield break;
            }
            if (!selPawn.CanReach(parent, PathEndMode.Touch, Danger.Deadly))
            {
                yield return new FloatMenuOption(label + ": " + "NoPath".Translate().CapitalizeFirst(), null);
                yield break;
            }
            if (!selPawn.CanReserve(parent))
            {
                Pawn reserver = parent.Map.reservationManager.FirstRespectedReserver(parent, selPawn);
                string reason = reserver != null ? "ReservedBy".Translate(reserver.LabelShort, reserver).Resolve() : "Reserved".Translate().Resolve();
                yield return new FloatMenuOption(label + ": " + reason, null);
                yield break;
            }

            void Order()
            {
                if (!parent.Spawned || hasDetonated)
                {
                    return;
                }
                wantArmed = arming;
                UpdateDesignation();
                Job job = JobMaker.MakeJob(PM_DefOf.PM_ToggleWarheadArming, parent);
                job.playerForced = true;
                selPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            }

            Action action = Order;
            if (arming && !wantArmed)
            {
                string countdown = Props.armingCountdownTicks.ToStringSecondsFromTicks();
                action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "ProjectManhattan.ArmWarheadConfirm".Translate(countdown), Order, destructive: true));
            }
            yield return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label, action), selPawn, parent);
        }

        public override string CompInspectStringExtra()
        {
            List<string> lines = new List<string>();
            if (armed && ticksUntilArmedDetonation >= 0)
            {
                lines.Add("ProjectManhattan.WarheadArmedInspect".Translate(ticksUntilArmedDetonation.ToStringSecondsFromTicks()));
            }
            if (WantsToggle)
            {
                lines.Add((wantArmed ? "ProjectManhattan.WarheadAwaitingArming" : "ProjectManhattan.WarheadAwaitingDisarming").Translate());
            }
            return lines.Count > 0 ? string.Join("\n", lines) : base.CompInspectStringExtra();
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            // The overlay drawer already dropped this thing's overlays when it despawned: only forget the handle
            StopWickEffects(disableOverlay: false);
            // Picked up, merged into another stack, loaded... The countdown only makes sense where it was armed.
            wantArmed = false;
            if (armed && !hasDetonated)
            {
                // Message only when moved (picked up, merged: despawned with Vanish). Not when killed (it detonates)
                // nor when vaporized by a nuke.
                Disarm(showMessage: mode == DestroyMode.Vanish && !SequentialExplosionLogic.Vaporizing);
            }
        }

        private void SetWantArmed(bool value)
        {
            if (!parent.Spawned || hasDetonated)
            {
                return;
            }
            wantArmed = value;
            UpdateDesignation();
        }

        /// <summary>Adds the designation calling a colonist when the requested state differs from the actual one, removes it otherwise.</summary>
        private void UpdateDesignation()
        {
            if (!parent.Spawned)
            {
                return;
            }
            DesignationManager designations = parent.Map.designationManager;
            Designation designation = designations.DesignationOn(parent, PM_DefOf.PM_ArmingToggle);
            if (WantsToggle && designation == null)
            {
                designations.AddDesignation(new Designation(parent, PM_DefOf.PM_ArmingToggle));
            }
            else if (!WantsToggle && designation != null)
            {
                designation.Delete();
            }
        }

        /// <summary>Called by the colonist's job (JobDriver_ToggleWarheadArming) once at the ammunition.</summary>
        public void DoToggle(Pawn pawn)
        {
            if (WantsToggle)
            {
                if (wantArmed)
                {
                    Arm();
                }
                else
                {
                    Disarm(showMessage: true);
                    // Manual disarm: lift the forbiddance set when arming, so it can be hauled again.
                    if (parent.Spawned)
                    {
                        parent.SetForbidden(false, warnOnFail: false);
                    }
                }
            }
            UpdateDesignation();
        }

        private void Arm()
        {
            if (!parent.Spawned || hasDetonated || armed)
            {
                return;
            }
            if (parent.stackCount > 1)
            {
                // Merged with another warhead since the order was given
                wantArmed = false;
                Messages.Message("ProjectManhattan.ArmWarheadStackDisabled".Translate(), parent, MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            armed = true;
            ticksUntilArmedDetonation = Props.armingCountdownTicks;
            // Keeps haulers away: moving it would disarm it. The arming job ignores forbiddance, so it can still be disarmed.
            parent.SetForbidden(true, warnOnFail: false);
            Messages.Message("ProjectManhattan.WarheadArmedMessage".Translate(ticksUntilArmedDetonation.ToStringSecondsFromTicks()),
                parent, MessageTypeDefOf.ThreatBig, historical: false);
        }

        private void Disarm(bool showMessage)
        {
            armed = false;
            wantArmed = false;
            ticksUntilArmedDetonation = -1;
            if (!showMessage)
            {
                return;
            }
            if (parent.SpawnedOrAnyParentSpawned)
            {
                Messages.Message("ProjectManhattan.WarheadDisarmedMessage".Translate(), parent, MessageTypeDefOf.NeutralEvent, historical: false);
            }
            else
            {
                Messages.Message("ProjectManhattan.WarheadDisarmedMessage".Translate(), MessageTypeDefOf.NeutralEvent, historical: false);
            }
        }

        public override void PostPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.PostPostApplyDamage(dinfo, totalDamageDealt);
            if (!hasDetonated && !parent.Destroyed && parent.MaxHitPoints > 0
                && (float)parent.HitPoints / parent.MaxHitPoints <= Props.healthThresholdPercent)
            {
                thresholdReached = true;
            }
        }

        public override void CompTick()
        {
            base.CompTick();
            if (hasDetonated || !parent.Spawned)
            {
                return;
            }
            // Damage wins over arming: a damaged warhead fizzles, after the wick has burnt
            if (thresholdReached)
            {
                TickWick();
                if (wickTicksLeft > 0)
                {
                    return;
                }
                Map map = parent.Map;
                IntVec3 position = parent.Position;
                armed = false;
                StopWickEffects(disableOverlay: true);
                parent.Destroy(DestroyMode.KillFinalize);
                Detonate(map, position, Props.detonateProjectile);
                return;
            }
            if (armed && --ticksUntilArmedDetonation <= 0)
            {
                Map map = parent.Map;
                IntVec3 position = parent.Position;
                armed = false;
                parent.Destroy(DestroyMode.Vanish);
                Detonate(map, position, Props.armedDetonateProjectile);
            }
        }

        /// <summary>Burning wick, as vanilla's CompExplosive: metal hit when lit, then the wick overlay and its hiss.</summary>
        private void TickWick()
        {
            if (wickTicksLeft < 0)
            {
                wickTicksLeft = Math.Max(0, Props.wickTicks.RandomInRange);
                SoundDefOf.MetalHitImportant.PlayOneShot(new TargetInfo(parent.Position, parent.Map));
            }
            if (wickOverlay == null)
            {
                wickOverlay = parent.Map.overlayDrawer.Enable(parent, OverlayTypes.BurningWick);
            }
            if (wickSustainer == null || wickSustainer.Ended)
            {
                wickSustainer = SoundDefOf.HissSmall.TrySpawnSustainer(SoundInfo.InMap(parent, MaintenanceType.PerTick));
            }
            wickSustainer?.Maintain();
            wickTicksLeft--;
        }

        /// <param name="disableOverlay">Only while the thing is still spawned: OverlayDrawer.Disable throws once it has despawned.</param>
        private void StopWickEffects(bool disableOverlay)
        {
            if (wickOverlay != null && disableOverlay && parent.Spawned)
            {
                parent.Map.overlayDrawer.Disable(parent, ref wickOverlay);
            }
            wickOverlay = null;
            if (wickSustainer != null && !wickSustainer.Ended)
            {
                wickSustainer.End();
            }
            wickSustainer = null;
        }

        public override void Notify_Killed(Map prevMap, DamageInfo? dinfo = null)
        {
            base.Notify_Killed(prevMap, dinfo);
            if (prevMap != null)
            {
                Detonate(prevMap, parent.Position, Props.detonateProjectile);
            }
        }

        private void Detonate(Map map, IntVec3 position, ThingDef projectileDef)
        {
            if (hasDetonated)
            {
                return;
            }
            hasDetonated = true;
            thresholdReached = false;
            armed = false;

            if (projectileDef == null || !position.IsValid)
            {
                return;
            }
            if (Launcher == null)
            {
                Log.ErrorOnce("[Project Manhattan] No detonation launcher registered: the CE / non-CE assembly did not load.", 0x50AD7E);
                return;
            }
            Launcher(parent, projectileDef, position, map);
        }
    }
}
