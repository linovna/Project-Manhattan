using Verse;

namespace ProjectManhattan
{
    public class ExplosionApplication
    {
        public int countdown;

        public float radius = -1f;

        public DamageDef damageDef;

        public EffecterDef explosionEffect;

        /// <summary>
        /// Mushroom cloud (or any mote) spawned at the center. Spawned directly rather than through the effecter:
        /// an effecter's sprayer skips its mote when the map's mote counter is saturated, which a big explosion causes.
        /// </summary>
        public ThingDef cloudMote;

        public int? damageAmount;

        public float? armorPenetration;

        public bool? damageFalloff;

        public float? chanceToStartFire;

        public ThingDef preExplosionSpawnThingDef;

        public float? preExplosionSpawnChance;

        public int? preExplosionSpawnThingCount;

        public ThingDef preExplosionSpawnSingleThingDef;

        public ThingDef postExplosionSpawnThingDef;

        public float? postExplosionSpawnChance;

        public int? postExplosionSpawnThingCount;

        /// <summary>Filth scattered with a soft, irregular edge (may reach beyond the explosion's radius).</summary>
        public FilthScatter filthScatter;

        public SoundDef explosionSound;

        /// <summary>Screen shake of the explosion; defaults to 1, like any vanilla explosion.</summary>
        public float? screenShakeFactor;

        public bool? doSoundEffects;

        public bool? doVisualEffects;

        public float? propagationSpeed;

        public float ResolveRadius()
        {
            return radius > 0f ? radius : 0f;
        }
    }
}
