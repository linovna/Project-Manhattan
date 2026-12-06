using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Noise;

namespace ProjectManhattan
{
    /// <summary>
    /// Filth (ash, debris...) scattered around an explosion with a soft, irregular edge, unlike the explosion's own
    /// postExplosionSpawnThingDef which covers its whole radius uniformly and stops dead at its edge.
    ///
    /// Chance per cell: <see cref="chance"/> up to <see cref="fullRadius"/>, then smoothly down to 0 at
    /// <see cref="radius"/>. A low-frequency noise pushes that fade in or out depending on the direction, so the edge
    /// isn't a circle, and a finer noise makes the cover patchy.
    /// </summary>
    public class FilthScatter
    {
        public ThingDef thingDef;
        public int count = 1;
        /// <summary>Chance per cell inside <see cref="fullRadius"/>.</summary>
        public float chance = 0.45f;
        public float fullRadius;
        /// <summary>Distance where the chance reaches 0 (before the edge noise).</summary>
        public float radius;

        /// <summary>Frequency of the edge noise (per cell): lower values give larger bulges.</summary>
        public float edgeNoiseFrequency = 0.06f;
        /// <summary>How far the edge noise moves the fade, as a fraction of its width (radius - fullRadius).</summary>
        public float edgeNoiseStrength = 0.5f;
        /// <summary>Frequency of the patchiness noise (per cell).</summary>
        public float patchFrequency = 0.2f;
        /// <summary>Strength of the patchiness: 0 = even cover, 1 = some patches empty, others doubled.</summary>
        public float patchStrength = 0.35f;

        public IEnumerable<string> ConfigErrors(string owner)
        {
            if (thingDef == null)
            {
                yield return $"{owner}.filthScatter is missing <thingDef>.";
            }
            if (radius <= 0f || fullRadius < 0f || fullRadius > radius)
            {
                yield return $"{owner}.filthScatter needs 0 <= fullRadius <= radius and radius > 0.";
            }
            if (count < 1)
            {
                yield return $"{owner}.filthScatter count must be at least 1.";
            }
        }

        public void Scatter(Map map, IntVec3 center)
        {
            if (map == null || thingDef == null || radius <= 0f)
            {
                return;
            }

            float fadeWidth = Mathf.Max(0.001f, radius - fullRadius);
            float maxRadius = radius + Mathf.Max(0f, edgeNoiseStrength) * fadeWidth;
            int seed = Rand.Int;
            Perlin edgeNoise = new Perlin(edgeNoiseFrequency, 2.0, 0.5, 3, seed, QualityMode.Medium);
            Perlin patchNoise = new Perlin(patchFrequency, 2.0, 0.5, 2, seed ^ 0x5A5A5A5A, QualityMode.Medium);

            CellRect rect = CellRect.CenteredOn(center, Mathf.CeilToInt(maxRadius)).ClipInsideMap(map);
            foreach (IntVec3 cell in rect)
            {
                float distance = (cell - center).LengthHorizontal;
                if (distance > maxRadius)
                {
                    continue;
                }

                // Edge noise is sampled on the direction only (unit circle scaled to the radius), so each direction
                // gets one consistent edge distance instead of noisy holes.
                float effectiveDistance = distance;
                if (distance > fullRadius * 0.5f && edgeNoiseStrength > 0f)
                {
                    float dx = (cell.x - center.x) / Mathf.Max(distance, 0.001f) * radius;
                    float dz = (cell.z - center.z) / Mathf.Max(distance, 0.001f) * radius;
                    float noise = Mathf.Clamp((float)edgeNoise.GetValue(dx, 0.0, dz), -1f, 1f);
                    effectiveDistance -= noise * edgeNoiseStrength * fadeWidth;
                }

                float cellChance = chance * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fullRadius, radius, effectiveDistance)));
                if (patchStrength > 0f)
                {
                    float patch = Mathf.Clamp((float)patchNoise.GetValue(cell.x, 0.0, cell.z), -1f, 1f);
                    cellChance *= 1f + patch * patchStrength;
                }

                if (cellChance > 0f && Rand.Chance(cellChance))
                {
                    FilthMaker.TryMakeFilth(cell, map, thingDef, count);
                }
            }
        }
    }
}
