using System.Collections.Generic;
using Verse;

namespace ProjectManhattan
{
    public class ModExtension_SequentialExplosions : DefModExtension
    {
        public List<SequentialExplosionStep> compositeExplosions;

        public bool suppressPrimaryExplosion;

        public bool ignoreInstigatorByDefault = true;

        private ThingDef cachedParentThingDef;

        public override void ResolveReferences(Def def)
        {
            base.ResolveReferences(def);
            cachedParentThingDef = def as ThingDef;
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }

            if (compositeExplosions.NullOrEmpty())
            {
                yield return "requires at least one composite explosion entry.";
                yield break;
            }

            ThingDef thingDef = cachedParentThingDef;
            ProjectileProperties props = thingDef?.projectile;

            for (int i = 0; i < compositeExplosions.Count; i++)
            {
                SequentialExplosionStep step = compositeExplosions[i];
                if (step == null)
                {
                    yield return $"compositeExplosions[{i}] is null.";
                    continue;
                }

                if (step.ResolvedDamageDef == null && props?.damageDef == null)
                {
                    yield return $"compositeExplosions[{i}] is missing a damageDef.";
                }

                float resolvedRadius = step.radius > 0f ? step.radius : props?.explosionRadius ?? 0f;
                if (resolvedRadius <= 0f)
                {
                    yield return $"compositeExplosions[{i}] has no valid radius.";
                }
            }
        }
    }

    public class SequentialExplosionStep
    {
        public int countdown;

        public bool reloadMap = false;

        public float radius = -1f;

        public DamageDef damageDef;

        public DamageDef damamgeDef;

        public int? amount;

        public float? armorPenetration;

        public bool? damageFalloff;

        public float? chanceToStartFire;

        public bool? applyDamageToNeighbors;

        public ThingDef preExplosionSpawnThingDef;

        public float? preExplosionSpawnChance;

        public int? preExplosionSpawnThingCount;

        public ThingDef preExplosionSpawnSingleThingDef;

        public ThingDef postExplosionSpawnThingDef;

        public ThingDef postExplosionSpawnThingDefWater;

        public float? postExplosionSpawnChance;

        public int? postExplosionSpawnThingCount;

        public ThingDef postExplosionSpawnSingleThingDef;

        public GasType? postExplosionGasType;

        public int? postExplosionGasAmount;

        public float? postExplosionGasRadiusOverride;

        public SoundDef explosionSound;

        public float? screenShakeFactor;

        public bool? doSoundEffects;

        public bool? doVisualEffects;

        public float? propagationSpeed;

        public float? excludeRadius;

        public bool? ignoreInstigator;

        public DamageDef ResolvedDamageDef => damageDef ?? damamgeDef;

        public float ResolveRadius(ProjectileProperties props)
        {
            if (radius > 0f)
            {
                return radius;
            }

            return props?.explosionRadius ?? 0f;
        }
    }
}
