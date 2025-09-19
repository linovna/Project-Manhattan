using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    public class GameCondition_RadioactiveFallout : GameCondition
    {
        private const float MaxSkyLerpFactor = 0.5f;

        private const float SkyGlow = 0.85f;

        private SkyColorSet NuclearFalloutColors = new SkyColorSet(new ColorInt(216, 255, 0).ToColor, new ColorInt(234, 200, 255).ToColor, new Color(0.6f, 0.8f, 0.5f), 0.85f);

        private readonly List<SkyOverlay> overlays = new List<SkyOverlay>
        {
            new WeatherOverlay_Fallout()
        };

        public override int TransitionTicks => 5000;

        HediffDef radiationBuildupHediff = DefDatabase<HediffDef>.GetNamed("PM_RadiationBuildup");

        public override void GameConditionTick()
        {
            List<Map> affectedMaps = base.AffectedMaps;
            if (Find.TickManager.TicksGame % 3451 == 0)
            {
                for (int i = 0; i < affectedMaps.Count; i++)
                {
                    DoPawnsRadiationDamage(affectedMaps[i]);
                }
            }

            for (int j = 0; j < overlays.Count; j++)
            {
                for (int k = 0; k < affectedMaps.Count; k++)
                {
                    overlays[j].TickOverlay(affectedMaps[k], 1f);
                }
            }
        }

        private void DoPawnsRadiationDamage(Map map)
        {
            IReadOnlyList<Pawn> allPawnsSpawned = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < allPawnsSpawned.Count; i++)
            {
                if (!allPawnsSpawned[i].kindDef.immuneToGameConditionEffects)
                {
                    DoAirbornePawnRadiationDamage(allPawnsSpawned[i]);
                }
            }
        }

        private void DoAirbornePawnRadiationDamage(Pawn pawn)
        {
            if (!pawn.Spawned || !pawn.Position.Roofed(pawn.Map))
            {
                float sevOffset = 0.0230066683f;
                sevOffset *= Mathf.Max(1f - pawn.GetStatValue(StatDefOf.ToxicResistance), 0f);
                sevOffset *= Mathf.Max(1f - pawn.GetStatValue(StatDefOf.ToxicEnvironmentResistance), 0f);
                if (sevOffset != 0f)
                {
                    float num = Mathf.Lerp(0.85f, 1.15f, Rand.ValueSeeded(pawn.thingIDNumber ^ 0x46EDC5D));
                    sevOffset *= num;
                    HealthUtility.AdjustSeverity(pawn, radiationBuildupHediff, sevOffset);
                }
            }
        }

        public override void GameConditionDraw(Map map)
        {
            for (int i = 0; i < overlays.Count; i++)
            {
                overlays[i].DrawOverlay(map);
            }
        }

        public override float SkyTargetLerpFactor(Map map)
        {
            return GameConditionUtility.LerpInOutValue(this, TransitionTicks, 0.5f);
        }

        public override SkyTarget? SkyTarget(Map map)
        {
            return new SkyTarget(0.85f, NuclearFalloutColors, 1f, 1f);
        }

        public override float AnimalDensityFactor(Map map)
        {
            return 0f;
        }

        public override float PlantDensityFactor(Map map)
        {
            return 0f;
        }

        public override bool AllowEnjoyableOutsideNow(Map map)
        {
            return false;
        }

        public override List<SkyOverlay> SkyOverlays(Map map)
        {
            return overlays;
        }
    }
}