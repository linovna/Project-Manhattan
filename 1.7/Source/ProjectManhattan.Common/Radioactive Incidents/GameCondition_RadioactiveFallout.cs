using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Settings of <see cref="GameCondition_RadioactiveFallout"/>, read from the GameConditionDef's modExtensions.
    /// </summary>
    public class RadioactiveFalloutProperties : DefModExtension
    {
        /// <summary>Hediff given to pawns standing under the open sky. Defaults to PM_RadiationBuildup.</summary>
        public HediffDef hediff;
        /// <summary>Severity gained per day spent outside, before resistances.</summary>
        public float severityPerDay = 0.4f;
        /// <summary>Ticks between two exposure checks; each check gives the dose of the whole interval.</summary>
        public int checkIntervalTicks = 250;
        /// <summary>Each pawn gets a fixed random multiplier in this range, so a group isn't sickened in lockstep.</summary>
        public FloatRange individualSensitivity = new FloatRange(0.85f, 1.15f);

        // Sky while the fallout lasts (defaults: yellow-green sky).
        public Color skyColor = new ColorInt(216, 255, 0).ToColor;
        public Color shadowColor = new ColorInt(234, 200, 255).ToColor;
        public Color overlayColor = new Color(0.6f, 0.8f, 0.5f);
        public float skyGlow = 0.85f;
    }

    /// <summary>
    /// Radioactive dust falling over the map: pawns outside slowly accumulate radiation,
    /// the sky turns sickly green, animals and plants stop spawning and outdoor recreation is off.
    /// </summary>
    public class GameCondition_RadioactiveFallout : GameCondition
    {
        private static readonly RadioactiveFalloutProperties DefaultProps = new RadioactiveFalloutProperties();

        private static readonly List<Pawn> tmpPawns = new List<Pawn>();

        private readonly List<SkyOverlay> overlays = new List<SkyOverlay> { new WeatherOverlay_Fallout() };

        private RadioactiveFalloutProperties cachedProps;

        private RadioactiveFalloutProperties Props => cachedProps ?? (cachedProps = def.GetModExtension<RadioactiveFalloutProperties>() ?? DefaultProps);

        private HediffDef Hediff => Props.hediff ?? PM_DefOf.PM_RadiationBuildup;

        public override int TransitionTicks => 5000;

        public override void GameConditionTick()
        {
            base.GameConditionTick();
            List<Map> maps = AffectedMaps;
            int interval = Mathf.Max(1, Props.checkIntervalTicks);
            bool exposeNow = Find.TickManager.TicksGame % interval == 0;
            for (int i = 0; i < maps.Count; i++)
            {
                if (exposeNow)
                {
                    ExposePawns(maps[i], interval);
                }
                for (int k = 0; k < overlays.Count; k++)
                {
                    overlays[k].TickOverlay(maps[i], 1f);
                }
            }
        }

        /// <summary>Living flesh only: mechanoids and anomaly entities are not affected by the fallout.</summary>
        public static bool CanBeIrradiated(Pawn pawn)
        {
            RaceProperties race = pawn.RaceProps;
            return race.IsFlesh && !race.IsAnomalyEntity && !pawn.kindDef.immuneToGameConditionEffects;
        }

        /// <summary>Gives every pawn of the map the dose of the elapsed ticks at once.</summary>
        private void ExposePawns(Map map, int elapsedTicks)
        {
            // Copy: a lethal dose kills the pawn and removes it from the map's list.
            tmpPawns.AddRange(map.mapPawns.AllPawnsSpawned);
            try
            {
                for (int i = 0; i < tmpPawns.Count; i++)
                {
                    Pawn pawn = tmpPawns[i];
                    if (pawn.Spawned && !pawn.Dead)
                    {
                        ExposePawn(pawn, elapsedTicks);
                    }
                }
            }
            finally
            {
                tmpPawns.Clear();
            }
        }

        private void ExposePawn(Pawn pawn, int elapsedTicks)
        {
            if (!CanBeIrradiated(pawn) || pawn.Position.Roofed(pawn.Map))
            {
                return;
            }

            RadioactiveFalloutProperties props = Props;
            float dose = props.severityPerDay * elapsedTicks / GenDate.TicksPerDay;
            dose *= RadiationUtility.ExposureFactor(pawn);
            if (dose <= 0f)
            {
                return;
            }
            dose *= props.individualSensitivity.LerpThroughRange(Rand.ValueSeeded(pawn.thingIDNumber ^ 0x5EED_FA11));
            HealthUtility.AdjustSeverity(pawn, Hediff, dose);
        }

        public override void GameConditionDraw(Map map)
        {
            for (int i = 0; i < overlays.Count; i++)
            {
                overlays[i].DrawOverlay(map);
            }
        }

        public override List<SkyOverlay> SkyOverlays(Map map) => overlays;

        public override float SkyTargetLerpFactor(Map map) => GameConditionUtility.LerpInOutValue(this, TransitionTicks, 0.5f);

        public override SkyTarget? SkyTarget(Map map)
        {
            RadioactiveFalloutProperties props = Props;
            SkyColorSet colors = new SkyColorSet(props.skyColor, props.shadowColor, props.overlayColor, props.skyGlow);
            return new SkyTarget(props.skyGlow, colors, 1f, 1f);
        }

        public override float AnimalDensityFactor(Map map) => 0f;

        public override float PlantDensityFactor(Map map) => 0f;

        public override bool AllowEnjoyableOutsideNow(Map map) => false;
    }
}
