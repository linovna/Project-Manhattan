using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Settings of a <see cref="NukeCloud"/>, read from the mote ThingDef's modExtensions (all optional).
    /// The "original cloud" defaults reproduce the Rimatomics cloud. Distances are in cells, "life" values are
    /// fractions of the mote lifespan (fadeIn + solid + fadeOut).
    /// </summary>
    public class NukeCloudProperties : DefModExtension
    {
        /// <summary>Global multiplier of every distance, puff size and animation period.</summary>
        public float scale = 1f;

        // ======== Original cloud ========
        public int columnPuffs = 600;
        public float columnRadius = 4f;
        public float columnWindage = 10f;
        public FloatRange columnSpin = new FloatRange(0.1f, 0.2f);
        public FloatRange columnShade = new FloatRange(0.22f, 0.6f);

        public int capPuffs = 1600;
        public float capRadius = 19f;
        public float capWindage = 15f;
        public FloatRange capSpin = new FloatRange(0.1f, 0.5f);
        public FloatRange capShade = new FloatRange(0.52f, 1f);

        /// <summary>Height reached by the cap at the end of the lifespan.</summary>
        public float riseHeight = 40f;
        public float puffSize = 6.8f;
        /// <summary>Ticks for a puff to travel from the center to the edge of the column or cap.</summary>
        public int cycleTicks = 1000;
        /// <summary>Share of the puffs drawn as fire glow instead of smoke.</summary>
        public float glowChance = 0.4f;

        public float flashSize = 140f;
        /// <summary>Life fraction of the initial flash. Smoke fades in as it fades out.</summary>
        public float flashDuration = 0.2f;
        public float shadowSize = 50f;
        /// <summary>Multiplied by the mote's alpha, then clamped to 1: above 1, the shadow stays opaque longer while the cloud fades out.</summary>
        public float shadowOpacity = 1.5f;

        // ======== Fire ========
        /// <summary>Life fractions between which the fire fades in: shortly after the explosion, inside the flash.</summary>
        public FloatRange fireFadeIn = new FloatRange(0.015f, 0.07f);
        /// <summary>
        /// Life fractions between which the smoke (and the ground dust) fades in: while the flash fades out
        /// (flashDuration). The mote's own fadeInTime is not used, it is too slow for an explosion.
        /// </summary>
        public FloatRange smokeFadeIn = new FloatRange(0.07f, 0.19f);
        /// <summary>
        /// The fireball burns in the middle of the cloud only: between these fractions of the column or cap radius, the
        /// fire gives way to smoke, so the edges stay smoky from the start.
        /// </summary>
        public FloatRange fireballEdge = new FloatRange(0.45f, 0.75f);
        /// <summary>Life fraction from which embers (glow puffs) may also show at the edges.</summary>
        public float emberSpreadDuration = 0.4f;
        /// <summary>The fireball: smoke puffs start burning, and each turns to smoke at a random time in this range.</summary>
        public FloatRange fireballDuration = new FloatRange(0.18f, 0.42f);
        /// <summary>Glow puffs burn out (turn to smoke) at a random time in this range. Above 1, they never do.</summary>
        public FloatRange glowLifetime = new FloatRange(0.5f, 1.5f);
        /// <summary>Life fraction over which a burning puff fades into smoke.</summary>
        public float burnOutFade = 0.05f;
        /// <summary>White-hot boost of the glow at the very start (0 = original color).</summary>
        public float hotBoost = 0.5f;
        public float hotDuration = 0.1f;
        /// <summary>Life fraction when the glow has cooled down to <see cref="emberColor"/>.</summary>
        public float coolingDuration = 0.6f;
        public Color emberColor = new Color(1f, 0.45f, 0.3f);
        public float emberIntensity = 0.7f;
        /// <summary>The fireball lights the smoke from inside: warm tint fading out over <see cref="smokeWarmthDuration"/>.</summary>
        public float smokeWarmth = 0.35f;
        public float smokeWarmthDuration = 0.4f;
        public Color smokeWarmColor = new Color(1f, 0.55f, 0.3f);

        // ======== Shape variations ========
        /// <summary>Random offset of each puff, as a fraction of the column or cap radius, to break the perfect ring.</summary>
        public float ringJitter = 0.15f;
        /// <summary>Each puff's own multiplier of the column or cap radius.</summary>
        public FloatRange ringRadiusVariation = new FloatRange(0.85f, 1.15f);
        /// <summary>Extra puffs filling the middle of the cap at the start, while the ring forms. 0 to disable.</summary>
        public int corePuffs = 250;
        /// <summary>Radius of the core, as a fraction of the cap radius.</summary>
        public float coreRadius = 0.55f;
        /// <summary>Life fractions between which the core fades out.</summary>
        public FloatRange coreFade = new FloatRange(0.15f, 0.45f);
        /// <summary>Drift multiplied by the map's wind speed (clamped to 0.3~2) instead of a constant drift.</summary>
        public bool windAffectsDrift = true;

        // ======== Ground dust ========
        /// <summary>
        /// Dust raised around ground zero: races outwards (base surge), then lingers until the end, a little denser at the foot
        /// of the stem. 0 puffs to disable.
        /// </summary>
        public int surgePuffs = 450;
        public float surgeRadius = 36f;
        /// <summary>
        /// Life fraction when the dust starts spreading.
        /// </summary>
        public float surgeStart = 0f;
        /// <summary>Life fraction, counted from <see cref="surgeStart"/>, to reach the full radius.</summary>
        public float surgeDuration = 0.18f;
        /// <summary>Slow spreading after the surge: extra radius fraction at the end of the lifespan.</summary>
        public float surgeCreep = 0.15f;
        public float surgeOpacity = 0.6f;
        /// <summary>Opacity multiplier once the surge has settled.</summary>
        public float surgeLingerOpacity = 0.7f;
        public float surgePuffSize = 1.4f;
        public float surgeWindage = 4f;
        public FloatRange surgeShade = new FloatRange(0.5f, 0.75f);
        public Color dustColor = new Color(0.9f, 0.82f, 0.68f);

        /// <summary>Small heap of darker, thicker dust right at the foot of the stem. 0 puffs to disable.</summary>
        public int footPuffs = 80;
        public float footRadius = 7f;
        public float footOpacity = 0.8f;
        public float footPuffSize = 1.2f;
        public FloatRange footShade = new FloatRange(0.25f, 0.4f);

        // ======== Rendering ========
        public string smokeTexPath = "ProjectManhattan/Mote/Tornado";
        public string glowTexPath = "Things/Mote/FireGlow";
        public string flashTexPath = "ProjectManhattan/Mote/Flash";
        public string shadowTexPath = "Things/Skyfaller/SkyfallerShadowCircle";
        /// <summary>GPU instancing: a few draw calls per frame instead of one per puff.</summary>
        public bool renderInstanced = true;
        /// <summary>
        /// Depth slices used to keep the original layering (dust under the stem, stem under the cap, glow mixed within
        /// the smoke). Each slice costs two draw calls.
        /// </summary>
        public int layerSlices = 4;

        public float TotalScale => Mathf.Max(0.01f, scale);

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }
            if (scale <= 0f)
            {
                yield return "NukeCloudProperties: scale must be positive.";
            }
            if (cycleTicks <= 0)
            {
                yield return "NukeCloudProperties: cycleTicks must be positive.";
            }
            if (layerSlices < 1 || layerSlices > 16)
            {
                yield return "NukeCloudProperties: layerSlices must be in [1, 16].";
            }
            if (smokeTexPath.NullOrEmpty() || glowTexPath.NullOrEmpty() || flashTexPath.NullOrEmpty() || shadowTexPath.NullOrEmpty())
            {
                yield return "NukeCloudProperties: every texture path must be set.";
            }
        }
    }
}
