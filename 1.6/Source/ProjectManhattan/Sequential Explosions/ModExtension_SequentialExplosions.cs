using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class ModExtension_SequentialExplosions : DefModExtension
    {
        public List<SequentialExplosionStep> compositeExplosions;

        public List<SequentialHediffApplication> hediffApplications;

        public List<SequentialGameConditionApplication> gameConditionApplications;

        public List<SequentialLetterApplication> letterApplications;

        public bool suppressPrimaryExplosion;

        public bool ignoreInstigatorByDefault = true;

        private ThingDef cachedParentThingDef;

        public override void ResolveReferences(Def def)
        {
            base.ResolveReferences(def);
            cachedParentThingDef = def as ThingDef;
        }

        // Check for configuration errors
        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }

            bool hasCompositeExplosions = !compositeExplosions.NullOrEmpty();
            bool hasHediffApplications = !hediffApplications.NullOrEmpty();
            bool hasGameConditionApplications = !gameConditionApplications.NullOrEmpty();
            bool hasLetterApplications = !letterApplications.NullOrEmpty();

            if (!hasCompositeExplosions && !hasHediffApplications && !hasGameConditionApplications && !hasLetterApplications)
            {
                yield return "requires at least one composite explosion, hediff application, game condition application, or letter application entry.";
                yield break;
            }

            ThingDef thingDef = cachedParentThingDef;
            ProjectileProperties props = thingDef?.projectile;

            if (hasCompositeExplosions)
            {
                for (int i = 0; i < compositeExplosions.Count; i++)
                {
                    SequentialExplosionStep step = compositeExplosions[i];
                    if (step == null)
                    {
                        yield return $"compositeExplosions[{i}] is null.";
                        continue;
                    }

                    float resolvedRadius = step.ResolveRadius();
                    if (resolvedRadius <= 0f)
                    {
                        yield return $"compositeExplosions[{i}] has no valid radius.";
                    }

                    if (step.damageDef == null)
                    {
                        yield return $"compositeExplosions[{i}] is missing a damageDef.";
                    }
                }
            }

            if (hasHediffApplications)
            {
                for (int i = 0; i < hediffApplications.Count; i++)
                {
                    SequentialHediffApplication application = hediffApplications[i];
                    if (application == null)
                    {
                        yield return $"hediffApplications[{i}] is null.";
                        continue;
                    }

                    float resolvedRadius = application.ResolveRadius(props);
                    if (resolvedRadius <= 0f)
                    {
                        yield return $"hediffApplications[{i}] has no valid radius.";
                    }

                    if (application.hediffDef == null)
                    {
                        yield return $"hediffApplications[{i}] is missing <hediffDef>.";
                    }

                    bool useFalloff = application.SeverityFalloffEnabled;

                    if (useFalloff)
                    {
                        if (application.maxSeverity == null)
                        {
                            yield return $"hediffApplications[{i}] requires <maxSeverity> when <severityFalloff> is true.";
                        }
                        else if (application.maxSeverity.Value < 0f)
                        {
                            yield return $"hediffApplications[{i}] has a negative <maxSeverity>.";
                        }

                        float minSeverity = application.minSeverity ?? 0f;
                        if (minSeverity < 0f)
                        {
                            yield return $"hediffApplications[{i}] has a negative <minSeverity>.";
                        }

                        if (application.maxSeverity.HasValue && minSeverity > application.maxSeverity.Value)
                        {
                            yield return $"hediffApplications[{i}] has <minSeverity> greater than <maxSeverity>.";
                        }

                        if (application.severity.HasValue)
                        {
                            yield return $"hediffApplications[{i}] should not define <severity> when <severityFalloff> is true.";
                        }
                    }
                    else
                    {
                        if (!application.severity.HasValue)
                        {
                            yield return $"hediffApplications[{i}] requires <severity> when <severityFalloff> is false.";
                        }
                        else if (application.severity.Value <= 0f)
                        {
                            yield return $"hediffApplications[{i}] has a non-positive <severity>.";
                        }

                        if (application.maxSeverity.HasValue)
                        {
                            yield return $"hediffApplications[{i}] should not define <maxSeverity> when <severityFalloff> is false.";
                        }

                        if (application.minSeverity.HasValue)
                        {
                            yield return $"hediffApplications[{i}] should not define <minSeverity> when <severityFalloff> is false.";
                        }
                    }

                    float minFull = application.minFullSeverityRadius ?? 0f;
                    if (minFull < 0f)
                    {
                        yield return $"hediffApplications[{i}] has a negative <minFullSeverityRadius>.";
                    }
                    else if (resolvedRadius > 0f && minFull > resolvedRadius)
                    {
                        yield return $"hediffApplications[{i}] has <minFullSeverityRadius> greater than its radius.";
                    }
                }
            }

            if (hasGameConditionApplications)
            {
                for (int i = 0; i < gameConditionApplications.Count; i++)
                {
                    SequentialGameConditionApplication application = gameConditionApplications[i];
                    if (application == null)
                    {
                        yield return $"gameConditionApplications[{i}] is null.";
                        continue;
                    }

                    if (application.gameConditionDef == null)
                    {
                        yield return $"gameConditionApplications[{i}] is missing <gameConditionDef>.";
                    }

                    float chance = application.ChancePercentOrDefault;
                    if (chance < 0f)
                    {
                        yield return $"gameConditionApplications[{i}] has a negative <chancePercent>.";
                    }
                    else if (chance > 100f)
                    {
                        yield return $"gameConditionApplications[{i}] has <chancePercent> greater than 100.";
                    }

                    int minDuration = application.durationMin;
                    int maxDuration = application.durationMax;
                    if (minDuration <= 0)
                    {
                        yield return $"gameConditionApplications[{i}] has a non-positive <durationMin>.";
                    }
                    else if (maxDuration < minDuration)
                    {
                        Log.Warning($"[Project Manhattan] Sequential game condition duration invalid on {cachedParentThingDef?.defName ?? "unknown"}: durationMax ({maxDuration}) is less than durationMin ({minDuration}).");
                        yield return $"gameConditionApplications[{i}] has <durationMax> less than <durationMin>.";
                    }
                }
            }

            if (hasLetterApplications)
            {
                for (int i = 0; i < letterApplications.Count; i++)
                {
                    SequentialLetterApplication application = letterApplications[i];
                    if (application == null)
                    {
                        yield return $"letterApplications[{i}] is null.";
                        continue;
                    }

                    if (string.IsNullOrEmpty(application.letterText))
                    {
                        yield return $"letterApplications[{i}] is missing <letterText>.";
                    }

                    if (string.IsNullOrEmpty(application.letterTitle))
                    {
                        yield return $"letterApplications[{i}] is missing <letterTitle>.";
                    }

                    if (application.countdown < 0)
                    {
                        yield return $"letterApplications[{i}] has a negative <countdown>.";
                    }
                }
            }
        }
    }

    public class SequentialExplosionStep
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

    public class SequentialHediffApplication
    {
        public int countdown;

        public float radius = -1f;

        public HediffDef hediffDef;

        public bool? affectsMechanoids;

        public bool? severityFalloff;

        public float? severity;

        public float? maxSeverity;

        public float? minSeverity;

        public float? minFullSeverityRadius;

        public bool? ignoreInstigator;

        public bool? useToxicResistance;

        public float ResolveRadius(ProjectileProperties props)
        {
            if (radius > 0f)
            {
                return radius;
            }

            return props?.explosionRadius ?? 0f;
        }

        public bool AffectsMechanoids => affectsMechanoids ?? false;

        public bool SeverityFalloffEnabled => severityFalloff ?? true;
        
        public bool UseToxicResistance => useToxicResistance ?? false;

        public float SeverityOrDefault => severity ?? 0f;

        public float MaxSeverityOrDefault => maxSeverity ?? 0f;

        public float MinSeverityOrDefault => minSeverity ?? 0f;

        public float MinFullSeverityRadiusOrDefault => minFullSeverityRadius ?? 0f;
    }

    public class SequentialGameConditionApplication
    {
        public int countdown;

        public GameConditionDef gameConditionDef;

        public int durationMin;

        public int durationMax;

        public float? chancePercent;

        public float ChancePercentOrDefault => chancePercent ?? 100f;

        public float ChanceFraction
        {
            get
            {
                float value = ChancePercentOrDefault;
                if (value <= 0f)
                {
                    return 0f;
                }

                if (value >= 100f)
                {
                    return 1f;
                }

                return value / 100f;
            }
        }

        public int GetDurationTicks()
        {
            if (durationMax < durationMin || durationMin <= 0)
                return 0;
            if (durationMin == durationMax)
                return durationMin;
            return Rand.RangeInclusive(durationMin, durationMax);
        }
    }

    public class SequentialLetterApplication
    {
        public int countdown;

        public string letterText;

        public string letterTitle;

        public LetterDef letterType;

        public LetterDef LetterTypeOrDefault => letterType ?? LetterDefOf.NeutralEvent;
    }
}

