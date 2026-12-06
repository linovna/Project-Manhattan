using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Nuclear mushroom cloud, based on the Rimatomics cloud (Dubwise): a column and a cap of smoke and fire glow puffs
    /// endlessly flowing outwards, rising and drifting with the wind, after a blinding flash.
    ///
    /// Rendering:
    /// - every puff gets its random parameters once, at spawn (the original drew ~28,000 random numbers per frame);
    /// - positions and colors are computed at most once per game tick (nothing to do while paused or at high FPS),
    ///   invisible puffs are skipped, and the whole cloud is skipped when it is off screen;
    /// - puffs are drawn with GPU instancing, in a few depth slices to keep the original layering:
    ///   about ten draw calls per frame instead of ~2,200;
    /// - zoomed out, only a fixed, nested subset of the puffs is drawn, scaled up to keep the same coverage.
    ///
    /// Additions to the original look (see <see cref="NukeCloudProperties"/>): white-hot fireball cooling down to
    /// embers, puffs burning out into smoke, fire-lit smoke, ground base surge, wind-driven drift.
    /// </summary>
    public class NukeCloud : Mote
    {
        private enum PuffKind : byte { Dust, Foot, Column, Cap, Core }

        private struct Puff
        {
            public PuffKind kind;
            public int slice;
            public float altitudeOffset;
            public float phase;        // offset in the outward flow cycle, [0, 1)
            public float dirX, dirZ;   // direction of the outward flow
            public float jitterX, jitterZ; // fixed offset breaking the perfect ring, in cells before scaling
            public float radiusFactor; // own multiplier of the flow radius
            public float angle;        // initial sprite rotation, degrees
            public float spin;         // sprite rotation, degrees per tick
            public float shade;        // smoke brightness, multiplied by the sky color
            public float height;       // column: position along the stem; dust and core: distance from the center; [0, 1]
            public float windage;      // drift (cells) at the end of the lifespan
            public float burnOut;      // life fraction when the puff stops glowing; negative: never glows
        }

        /// <summary>Instances of one material, kept between frames and drawn in chunks of 1023.</summary>
        private sealed class InstancedPass
        {
            private const int MaxPerBatch = 1023;

            private readonly List<Matrix4x4[]> matrices = new List<Matrix4x4[]>();
            private readonly List<Vector4[]> colors = new List<Vector4[]>();
            private readonly List<MaterialPropertyBlock> blocks = new List<MaterialPropertyBlock>();
            private int count;

            public bool IsEmpty => count == 0;

            public void Clear() => count = 0;

            public void Add(Matrix4x4 matrix, Color color)
            {
                int chunk = count / MaxPerBatch;
                int index = count % MaxPerBatch;
                if (chunk == matrices.Count)
                {
                    matrices.Add(new Matrix4x4[MaxPerBatch]);
                    colors.Add(new Vector4[MaxPerBatch]);
                    blocks.Add(new MaterialPropertyBlock());
                }
                matrices[chunk][index] = matrix;
                colors[chunk][index] = color;
                count++;
            }

            public void Draw(Mesh mesh, Material material, bool instanced)
            {
                for (int chunk = 0; chunk * MaxPerBatch < count; chunk++)
                {
                    int chunkCount = Mathf.Min(MaxPerBatch, count - chunk * MaxPerBatch);
                    Matrix4x4[] chunkMatrices = matrices[chunk];
                    Vector4[] chunkColors = colors[chunk];
                    if (instanced)
                    {
                        MaterialPropertyBlock block = blocks[chunk];
                        block.Clear();
                        block.SetVectorArray(ColorId, chunkColors);
                        Graphics.DrawMeshInstanced(mesh, 0, material, chunkMatrices, chunkCount, block, ShadowCastingMode.Off, false, 0);
                    }
                    else
                    {
                        for (int i = 0; i < chunkCount; i++)
                        {
                            sharedBlock.SetColor(ColorId, chunkColors[i]);
                            Graphics.DrawMesh(mesh, chunkMatrices[i], material, 0, null, 0, sharedBlock);
                        }
                    }
                }
            }
        }

        private sealed class CloudMaterials
        {
            public Material[] smoke;
            public Material[] glow;
            public Material flash;
            public Material shadow;
        }

        private static readonly NukeCloudProperties DefaultProps = new NukeCloudProperties();
        private static readonly Dictionary<NukeCloudProperties, CloudMaterials> materialsCache = new Dictionary<NukeCloudProperties, CloudMaterials>();
        private static readonly MaterialPropertyBlock sharedBlock = new MaterialPropertyBlock();
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        // Altitude spread of the puffs, as in the original (column below, cap above).
        private const float LayerAltitudeSpan = 3f / 70f;
        private const float MinVisibleAlpha = 1f / 255f;

        private NukeCloudProperties props;
        private Puff[] puffs;
        private InstancedPass[] smokePasses;
        private InstancedPass[] glowPasses;
        private CloudMaterials materials;
        private int builtForAgeTicks = -1;
        private bool hasPuffInstances;
        // Wind drift accumulated over the lifespan (wind x d(life^3)), so it never slides back when the wind drops.
        // Not saved: motes are not saveable.
        private float driftAccumulated;
        private float driftLifeCubed;

        private NukeCloudProperties Props => props ?? (props = def.GetModExtension<NukeCloudProperties>() ?? DefaultProps);

        private int Slices => Mathf.Clamp(Props.layerSlices, 1, 16);

        private float Life => Mathf.Clamp01(AgeSecs / Mathf.Max(0.01f, def.mote.Lifespan));

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            GeneratePuffs();
        }

        private void GeneratePuffs()
        {
            NukeCloudProperties p = Props;
            int slices = Slices;
            // Purely visual: a private generator, so the game's Rand state is never touched.
            System.Random random = new System.Random(thingIDNumber);
            float Next() => (float)random.NextDouble();
            float Range(FloatRange range) => Mathf.Lerp(range.min, range.max, Next());

            void RandomDirection(out float x, out float z, out float angle)
            {
                // Same convention as Vector2Utility.Moved, used by the original.
                angle = Next() * 360f;
                x = Mathf.Cos(angle * Mathf.Deg2Rad);
                z = -Mathf.Sin(angle * Mathf.Deg2Rad);
            }
            void RandomInDisc(float radius, out float x, out float z)
            {
                RandomDirection(out float dx, out float dz, out _);
                float r = radius * Mathf.Sqrt(Next());
                x = dx * r;
                z = dz * r;
            }

            List<Puff> list = new List<Puff>(Mathf.Max(0, p.surgePuffs) + Mathf.Max(0, p.footPuffs) + Mathf.Max(0, p.columnPuffs) + Mathf.Max(0, p.capPuffs) + Mathf.Max(0, p.corePuffs));

            // Ground dust, under everything. Linear distance distribution: denser at the foot of the stem.
            for (int i = 0; i < p.surgePuffs; i++)
            {
                RandomDirection(out float dirX, out float dirZ, out _);
                RandomInDisc(2f, out float jitterX, out float jitterZ);
                list.Add(new Puff
                {
                    kind = PuffKind.Dust,
                    dirX = dirX,
                    dirZ = dirZ,
                    jitterX = jitterX,
                    jitterZ = jitterZ,
                    angle = Next() * 360f,
                    spin = Mathf.Lerp(0.03f, 0.1f, Next()),
                    shade = Range(p.surgeShade),
                    height = Mathf.Lerp(0.08f, 1f, Mathf.Pow(Next(), 0.7f)),
                    windage = Next() * p.surgeWindage,
                    burnOut = -1f,
                    altitudeOffset = 0f
                });
            }

            // Dark heap at the foot of the stem, over the dust and under the stem. Denser towards the center.
            for (int i = 0; i < p.footPuffs; i++)
            {
                RandomDirection(out float dirX, out float dirZ, out _);
                list.Add(new Puff
                {
                    kind = PuffKind.Foot,
                    dirX = dirX,
                    dirZ = dirZ,
                    angle = Next() * 360f,
                    spin = Mathf.Lerp(0.03f, 0.1f, Next()),
                    shade = Range(p.footShade),
                    height = Next(),
                    windage = Next() * p.surgeWindage * 0.5f,
                    burnOut = -1f,
                    altitudeOffset = 0.0001f
                });
            }

            void AddFlow(PuffKind kind, int count, float radius, float layerMin, float layerMax, FloatRange spin, FloatRange shade, float windage)
            {
                for (int i = 0; i < count; i++)
                {
                    // As in the original, the flow direction and the initial sprite rotation share the same angle.
                    RandomDirection(out float dirX, out float dirZ, out float angle);
                    RandomInDisc(p.ringJitter * radius, out float jitterX, out float jitterZ);
                    bool glow = Next() < p.glowChance;
                    list.Add(new Puff
                    {
                        kind = kind,
                        phase = Next(),
                        dirX = dirX,
                        dirZ = dirZ,
                        jitterX = jitterX,
                        jitterZ = jitterZ,
                        radiusFactor = Range(p.ringRadiusVariation),
                        angle = angle,
                        spin = Range(spin),
                        shade = Range(shade),
                        height = kind == PuffKind.Column ? Next() : 1f,
                        windage = Next() * windage,
                        burnOut = glow ? Range(p.glowLifetime) : Range(p.fireballDuration),
                        altitudeOffset = Mathf.Lerp(layerMin, layerMax, Next())
                    });
                }
            }
            AddFlow(PuffKind.Column, Mathf.Max(0, p.columnPuffs), p.columnRadius, 0f, 0.5f, p.columnSpin, p.columnShade, p.columnWindage);
            AddFlow(PuffKind.Cap, Mathf.Max(0, p.capPuffs), p.capRadius, 0.5f, 1f, p.capSpin, p.capShade, p.capWindage);

            // Core: fills the middle of the cap while the ring forms, mixed within the cap's layers.
            for (int i = 0; i < p.corePuffs; i++)
            {
                RandomDirection(out float dirX, out float dirZ, out float angle);
                bool glow = Next() < p.glowChance;
                list.Add(new Puff
                {
                    kind = PuffKind.Core,
                    dirX = dirX,
                    dirZ = dirZ,
                    angle = angle,
                    spin = Range(p.capSpin),
                    shade = Range(p.capShade),
                    height = Mathf.Sqrt(Next()),
                    windage = Next() * p.capWindage,
                    burnOut = glow ? Range(p.glowLifetime) : Range(p.fireballDuration),
                    altitudeOffset = Mathf.Lerp(0.5f, 1f, Next())
                });
            }

            // Back to front, so each instanced pass draws its puffs in the right order.
            list.Sort((a, b) => a.altitudeOffset.CompareTo(b.altitudeOffset));
            puffs = list.ToArray();
            for (int i = 0; i < puffs.Length; i++)
            {
                float layer = puffs[i].altitudeOffset;
                puffs[i].slice = Mathf.Min(slices - 1, (int)(layer * slices));
                puffs[i].altitudeOffset = layer * LayerAltitudeSpan;
            }

            smokePasses = new InstancedPass[slices];
            glowPasses = new InstancedPass[slices];
            for (int i = 0; i < slices; i++)
            {
                smokePasses[i] = new InstancedPass();
                glowPasses[i] = new InstancedPass();
            }
            builtForAgeTicks = -1;
            hasPuffInstances = false;
            driftAccumulated = 0f;
            driftLifeCubed = 0f;
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            Map map = Map;
            if (puffs == null || map == null)
            {
                return;
            }
            NukeCloudProperties p = Props;
            if (!InViewRect(p))
            {
                return;
            }

            float life = Life;
            float alpha = Alpha;

            // Puffs: rebuilt at most once per tick. Same puffs at every zoom level: a zoom-based level of detail made
            // the cloud pop (puffs disappearing, the others growing) while zooming in and out.
            int ageTicks = Find.TickManager.TicksGame - spawnTick;
            if (ageTicks != builtForAgeTicks)
            {
                BuildPuffInstances(p, map, life, alpha, ageTicks);
                builtForAgeTicks = ageTicks;
            }

            float shadowAlpha = Mathf.Clamp01(p.shadowOpacity * alpha);
            float flash = FlashAlpha(p, life);
            if (!hasPuffInstances && shadowAlpha < MinVisibleAlpha && flash <= 0f)
            {
                return;
            }

            if (materials == null)
            {
                materials = GetMaterials(p, Slices);
            }
            Mesh mesh = MeshPool.plane10;
            float scale = p.TotalScale;
            Vector3 center = new Vector3(exactPosition.x, AltitudeLayer.Weather.AltitudeFor(), exactPosition.z);

            // Ground shadow.
            if (shadowAlpha >= MinVisibleAlpha)
            {
                float shadowSize = p.shadowSize * scale * Mathf.Lerp(0.5f, 1.5f, life);
                sharedBlock.SetColor(ColorId, new Color(0f, 0f, 0f, shadowAlpha));
                Graphics.DrawMesh(mesh, Matrix4x4.TRS(center, Quaternion.identity, new Vector3(shadowSize, 1f, shadowSize)), materials.shadow, 0, null, 0, sharedBlock);
            }

            // Initial flash.
            if (flash > 0f)
            {
                float flashSize = p.flashSize * scale * flash;
                sharedBlock.SetColor(ColorId, Color.white * flash);
                Graphics.DrawMesh(mesh, Matrix4x4.TRS(center, Quaternion.identity, new Vector3(flashSize, 1f, flashSize)), materials.flash, 0, null, 0, sharedBlock);
            }

            if (!hasPuffInstances)
            {
                return;
            }
            bool instanced = p.renderInstanced && SystemInfo.supportsInstancing;
            for (int i = 0; i < smokePasses.Length; i++)
            {
                if (!smokePasses[i].IsEmpty)
                {
                    smokePasses[i].Draw(mesh, materials.smoke[i], instanced);
                }
                if (!glowPasses[i].IsEmpty)
                {
                    glowPasses[i].Draw(mesh, materials.glow[i], instanced);
                }
            }
        }

        private void BuildPuffInstances(NukeCloudProperties p, Map map, float life, float moteAlpha, int ageTicks)
        {
            for (int i = 0; i < smokePasses.Length; i++)
            {
                smokePasses[i].Clear();
                glowPasses[i].Clear();
            }
            hasPuffInstances = false;

            // Wind drift, accumulated even while the puffs are invisible.
            float wind = p.windAffectsDrift ? Mathf.Clamp(map.windManager.WindSpeed, 0.3f, 2f) : 1f;
            float lifeCubed = life * life * life;
            if (lifeCubed > driftLifeCubed)
            {
                driftAccumulated += wind * (lifeCubed - driftLifeCubed);
                driftLifeCubed = lifeCubed;
            }

            // Own fade ins (the fire inside the flash, the smoke as it fades out), then the mote's fade out.
            float fadeOut = AgeSecs < def.mote.fadeInTime ? 1f : moteAlpha;
            float glowCap = fadeOut * FadeIn(p.fireFadeIn, life);
            float smokeCap = fadeOut * FadeIn(p.smokeFadeIn, life);
            if (smokeCap <= MinVisibleAlpha && glowCap <= MinVisibleAlpha)
            {
                return;
            }

            float scale = p.TotalScale;
            float drift = scale * driftAccumulated;
            float rise = p.riseHeight * scale * life;
            float columnRadius = p.columnRadius * scale;
            float capRadius = p.capRadius * scale;
            float puffSize = p.puffSize * scale;
            float cycle = Mathf.Max(1f, p.cycleTicks * scale);
            float cyclePosition = ageTicks % cycle / cycle;
            float spinTicks = ageTicks * scale;
            Color sky = map.skyManager.CurSky.colors.sky;

            // Fire glow: white-hot at first, then cooling down to dim embers.
            Color glowTint;
            float glowIntensity;
            if (life < p.hotDuration)
            {
                float hot = 1f - life / p.hotDuration;
                glowTint = new Color(1f, 1f + 0.5f * p.hotBoost * hot, 1f + p.hotBoost * hot);
                glowIntensity = 1f;
            }
            else
            {
                float cooling = Mathf.InverseLerp(p.hotDuration, Mathf.Max(p.hotDuration + 0.001f, p.coolingDuration), life);
                glowTint = Color.Lerp(Color.white, p.emberColor, cooling);
                glowIntensity = Mathf.Lerp(1f, p.emberIntensity, cooling);
            }
            float warmth = p.smokeWarmthDuration > 0f ? p.smokeWarmth * (1f - Mathf.Clamp01(life / p.smokeWarmthDuration)) : 0f;
            float burnOutFade = Mathf.Max(0.0001f, p.burnOutFade);

            // Ground dust: races outwards, then settles and slowly spreads.
            float surge = p.surgeDuration > 0f ? Mathf.Clamp01((life - p.surgeStart) / p.surgeDuration) : (life >= p.surgeStart ? 1f : 0f);
            float surgeEase = 1f - (1f - surge) * (1f - surge);
            float dustRadius = p.surgeRadius * scale * surgeEase * (1f + p.surgeCreep * life);
            float dustVisibility = p.surgeOpacity * Mathf.Lerp(1f, p.surgeLingerOpacity, surge);
            float dustSize = puffSize * p.surgePuffSize;
            Color dustTint = sky * p.dustColor;
            float footRadius = p.footRadius * scale * Mathf.Lerp(0.4f, 1f, surgeEase);
            float footSize = puffSize * p.footPuffSize;

            // Core: fills the middle of the cap at the start, then leaves the ring alone.
            float coreVisibility = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(p.coreFade.min, Mathf.Max(p.coreFade.min + 0.001f, p.coreFade.max), life));
            // Embers may show anywhere once the fireball is over.
            float emberSpread = p.emberSpreadDuration > 0f ? Mathf.Clamp01(life / p.emberSpreadDuration) : 1f;

            float coreRadius = capRadius * p.coreRadius * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(life / Mathf.Max(0.001f, p.coreFade.max)));

            float baseAltitude = AltitudeLayer.Weather.AltitudeFor();
            float centerX = exactPosition.x;
            float centerZ = exactPosition.z;

            for (int i = 0; i < puffs.Length; i++)
            {
                ref Puff puff = ref puffs[i];
                float x, z, visibility, size = puffSize, burning = 0f;
                Color smoke;

                switch (puff.kind)
                {
                    case PuffKind.Dust:
                    {
                        float radius = dustRadius * puff.height;
                        x = centerX + puff.dirX * radius + puff.jitterX * scale * surgeEase + puff.windage * drift;
                        z = centerZ + puff.dirZ * radius + puff.jitterZ * scale * surgeEase;
                        visibility = dustVisibility;
                        size = dustSize;
                        smoke = dustTint * puff.shade;
                        break;
                    }
                    case PuffKind.Foot:
                    {
                        float radius = footRadius * puff.height;
                        x = centerX + puff.dirX * radius + puff.windage * drift;
                        z = centerZ + puff.dirZ * radius;
                        visibility = p.footOpacity;
                        size = footSize;
                        smoke = dustTint * puff.shade;
                        break;
                    }
                    case PuffKind.Core:
                    {
                        if (coreVisibility <= MinVisibleAlpha)
                        {
                            continue;
                        }
                        float radius = coreRadius * puff.height;
                        x = centerX + puff.dirX * radius + puff.windage * drift;
                        z = centerZ + puff.dirZ * radius + rise;
                        visibility = coreVisibility;
                        smoke = sky * puff.shade;
                        burning = BurningFactor(p, puff, life, burnOutFade, puff.height * p.coreRadius, emberSpread);
                        break;
                    }
                    default:
                    {
                        // Original flow: each puff moves from the center to the edge, fading in then out on the way.
                        float flow = puff.phase + cyclePosition;
                        if (flow >= 1f)
                        {
                            flow -= 1f;
                        }
                        float envelope = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * flow);
                        visibility = envelope * envelope * envelope;
                        bool column = puff.kind == PuffKind.Column;
                        float distance = flow * puff.radiusFactor * (column ? columnRadius : capRadius);
                        x = centerX + puff.dirX * distance + puff.jitterX * scale + puff.windage * drift;
                        z = centerZ + puff.dirZ * distance + puff.jitterZ * scale + puff.height * rise;
                        smoke = sky * puff.shade;
                        if (column)
                        {
                            // The stem fades away from the bottom up.
                            float fade = Mathf.Max(0f, 1f - puff.height * life);
                            smoke.r *= fade;
                            smoke.g *= fade;
                            smoke.b *= fade;
                        }
                        burning = BurningFactor(p, puff, life, burnOutFade, flow * puff.radiusFactor, emberSpread);
                        break;
                    }
                }

                if (warmth > 0f)
                {
                    smoke = Color.Lerp(smoke, p.smokeWarmColor * puff.shade, warmth);
                }

                float y = baseAltitude + puff.altitudeOffset;
                if (burning > 0f)
                {
                    float glowAlpha = Mathf.Min(glowCap, visibility) * burning * glowIntensity;
                    if (glowAlpha > MinVisibleAlpha)
                    {
                        glowPasses[puff.slice].Add(
                            PuffMatrix(x, y, z, size, 1f, 0f),
                            new Color(glowTint.r * glowAlpha, glowTint.g * glowAlpha, glowTint.b * glowAlpha, glowAlpha));
                        hasPuffInstances = true;
                    }
                }
                if (burning < 1f)
                {
                    float smokeAlpha = Mathf.Min(smokeCap, visibility) * (1f - burning);
                    if (smokeAlpha > MinVisibleAlpha)
                    {
                        float rotation = (puff.angle + spinTicks * puff.spin) % 360f * Mathf.Deg2Rad;
                        smoke.a = smokeAlpha;
                        smokePasses[puff.slice].Add(PuffMatrix(x, y, z, size, Mathf.Cos(rotation), Mathf.Sin(rotation)), smoke);
                        hasPuffInstances = true;
                    }
                }
            }
        }

        /// <summary>
        /// 1 while the puff burns, 0 once it has turned to smoke (crossfading over <paramref name="fade"/>).
        /// The fireball only burns in the middle of the cloud: towards the edges (<paramref name="radial"/>, fraction of
        /// the radius), puffs are smoke. Embers (glow puffs) may also show at the edges once the fireball is over.
        /// </summary>
        private static float BurningFactor(NukeCloudProperties p, in Puff puff, float life, float fade, float radial, float emberSpread)
        {
            if (puff.burnOut < 0f)
            {
                return 0f;
            }
            float burning = 1f - Mathf.Clamp01((life - puff.burnOut) / fade);
            if (burning <= 0f)
            {
                return 0f;
            }
            float middle = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(p.fireballEdge.min, Mathf.Max(p.fireballEdge.min + 0.001f, p.fireballEdge.max), radial));
            bool ember = puff.burnOut > p.fireballDuration.max;
            return burning * (ember ? Mathf.Max(middle, emberSpread) : middle);
        }

        private static float FadeIn(FloatRange range, float life)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(range.min, Mathf.Max(range.min + 0.0001f, range.max), life));
        }

        private static float FlashAlpha(NukeCloudProperties p, float life)
        {
            return p.flashDuration > 0f ? Mathf.Clamp01(1f - life / p.flashDuration) : 0f;
        }

        /// <summary>Same as Matrix4x4.TRS(position, Quaternion.Euler(0, angle, 0), (size, 1, size)), without the quaternion.</summary>
        private static Matrix4x4 PuffMatrix(float x, float y, float z, float size, float cos, float sin)
        {
            Matrix4x4 matrix = default;
            matrix.m00 = cos * size;
            matrix.m02 = sin * size;
            matrix.m03 = x;
            matrix.m11 = 1f;
            matrix.m13 = y;
            matrix.m20 = -sin * size;
            matrix.m22 = cos * size;
            matrix.m23 = z;
            matrix.m33 = 1f;
            return matrix;
        }

        private bool InViewRect(NukeCloudProperties p)
        {
            float scale = p.TotalScale;
            float extent = Mathf.Max(Mathf.Max(p.capRadius * p.ringRadiusVariation.max * (1f + p.ringJitter), p.surgeRadius * (1f + p.surgeCreep)), 0.5f * Mathf.Max(p.flashSize, 1.5f * p.shadowSize)) * scale
                + p.puffSize * Mathf.Max(1f, p.surgePuffSize) * scale;
            float windExtent = Mathf.Max(p.columnWindage, p.capWindage) * scale * 2f;
            CellRect view = Find.CameraDriver.CurrentViewRect;
            return exactPosition.x + extent + windExtent >= view.minX
                && exactPosition.x - extent <= view.maxX + 1
                && exactPosition.z + extent + p.riseHeight * scale >= view.minZ
                && exactPosition.z - extent <= view.maxZ + 1;
        }

        /// <summary>
        /// One material per depth slice (smoke, then glow), on consecutive render queues ending at the vanilla tornado's,
        /// so the slices are always drawn back to front. The flash is just below, the shadow uses the default queue.
        /// </summary>
        private static CloudMaterials GetMaterials(NukeCloudProperties p, int slices)
        {
            if (materialsCache.TryGetValue(p, out CloudMaterials materials))
            {
                return materials;
            }
            int firstQueue = MapMaterialRenderQueues.Tornado - 2 * slices + 1;
            materials = new CloudMaterials
            {
                smoke = new Material[slices],
                glow = new Material[slices],
                flash = MaterialPool.MatFrom(p.flashTexPath, ShaderDatabase.MoteGlow, firstQueue - 1),
                shadow = MaterialPool.MatFrom(p.shadowTexPath, ShaderDatabase.Mote)
            };
            for (int i = 0; i < slices; i++)
            {
                // Mote instead of the original Transparent shader: same result (texture x color, alpha blended),
                // but it supports per-instance colors.
                materials.smoke[i] = MaterialPool.MatFrom(p.smokeTexPath, ShaderDatabase.Mote, firstQueue + 2 * i);
                materials.glow[i] = MaterialPool.MatFrom(p.glowTexPath, ShaderDatabase.MoteGlow, firstQueue + 2 * i + 1);
                if (p.renderInstanced)
                {
                    materials.smoke[i].enableInstancing = true;
                    materials.glow[i].enableInstancing = true;
                }
            }
            materialsCache[p] = materials;
            return materials;
        }
    }
}
