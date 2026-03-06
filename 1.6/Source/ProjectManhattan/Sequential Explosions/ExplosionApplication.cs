using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class ExplosionApplication
    {
        public int countdown;

        public float radius = -1f;

        public DamageDef damageDef;

        public EffecterDef explosionEffect;

        public int explosionEffectLifetimeTicks;

        public int? damageAmount;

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

        public float ResolveRadius()
        {
            if (radius > 0f)
            {
                return radius;
            }

            return 0f;
        }
    }
}
