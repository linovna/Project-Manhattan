using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Configuration extension for sequential explosions system.
    /// 
    /// ROLE IN ARCHITECTURE:
    /// - Defines the configuration for sequential explosions in XML defs
    /// - Contains lists of explosions, hediffs, game conditions, and letters to apply
    /// - Validates configuration at game load time
    /// 
    /// USED BY:
    /// - SequentialExplosionHelper: Reads configuration to schedule effects
    /// - SequentialExplosionScheduler: Uses configuration to restore queued effects after save/load
    /// - Projectile_SequentialExplosive: Retrieves extension from projectile def
    /// - CompTriggerSwap: Triggers explosions from buildings
    /// 
    /// WORKFLOW:
    /// 1. XML def is loaded with this extension
    /// 2. ConfigErrors() validates all configuration
    /// 3. At runtime, other classes read compositeExplosions, hediffApplications, etc.
    /// </summary>
    public class ModExtension_SequentialExplosions : DefModExtension
    {
        public List<ExplosionApplication> compositeExplosions;

        public List<HediffApplication> hediffApplications;

        public List<GameConditionApplication> gameConditionApplications;

        public List<LetterApplication> letterApplications;

        public List<VaporizationApplication> vaporization;

        public bool suppressPrimaryExplosion;

        public bool ignoreInstigatorByDefault = false;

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

            bool hasAnyConfiguration = HasAnyConfiguration();
            if (!hasAnyConfiguration)
            {
                yield return "requires at least one composite explosion, hediff application, game condition application, or letter application entry.";
                yield break;
            }

            ThingDef thingDef = cachedParentThingDef;
            ProjectileProperties props = thingDef?.projectile;

            foreach (string error in ValidateCompositeExplosions())
            {
                yield return error;
            }

            foreach (string error in ValidateHediffApplications(props))
            {
                yield return error;
            }

            foreach (string error in ValidateGameConditionApplications())
            {
                yield return error;
            }

            foreach (string error in ValidateLetterApplications())
            {
                yield return error;
            }

            foreach (string error in ValidateVaporizationApplications())
            {
                yield return error;
            }
        }

        private bool HasAnyConfiguration()
        {
            return !compositeExplosions.NullOrEmpty() ||
                   !hediffApplications.NullOrEmpty() ||
                   !gameConditionApplications.NullOrEmpty() ||
                   !letterApplications.NullOrEmpty() ||
                   !vaporization.NullOrEmpty();
        }

        private IEnumerable<string> ValidateCompositeExplosions()
        {
            if (compositeExplosions.NullOrEmpty())
            {
                yield break;
            }

            for (int i = 0; i < compositeExplosions.Count; i++)
            {
                ExplosionApplication step = compositeExplosions[i];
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

        private IEnumerable<string> ValidateHediffApplications(ProjectileProperties props)
        {
            if (hediffApplications.NullOrEmpty())
            {
                yield break;
            }

            for (int i = 0; i < hediffApplications.Count; i++)
            {
                HediffApplication application = hediffApplications[i];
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

                foreach (string error in ValidateHediffSeverityConfiguration(application, i, resolvedRadius))
                {
                    yield return error;
                }
            }
        }

        private IEnumerable<string> ValidateHediffSeverityConfiguration(HediffApplication application, int index, float resolvedRadius)
        {
            bool useFalloff = application.SeverityFalloffEnabled;

            if (useFalloff)
            {
                foreach (string error in ValidateFalloffConfiguration(application, index))
                {
                    yield return error;
                }
            }
            else
            {
                foreach (string error in ValidateNonFalloffConfiguration(application, index))
                {
                    yield return error;
                }
            }

            float minFull = application.minFullSeverityRadius ?? 0f;
            if (minFull < 0f)
            {
                yield return $"hediffApplications[{index}] has a negative <minFullSeverityRadius>.";
            }
            else if (resolvedRadius > 0f && minFull > resolvedRadius)
            {
                yield return $"hediffApplications[{index}] has <minFullSeverityRadius> greater than its radius.";
            }
        }

        private IEnumerable<string> ValidateFalloffConfiguration(HediffApplication application, int index)
        {
            if (application.maxSeverity == null)
            {
                yield return $"hediffApplications[{index}] requires <maxSeverity> when <severityFalloff> is true.";
            }
            else if (application.maxSeverity.Value < 0f)
            {
                yield return $"hediffApplications[{index}] has a negative <maxSeverity>.";
            }

            float minSeverity = application.minSeverity ?? 0f;
            if (minSeverity < 0f)
            {
                yield return $"hediffApplications[{index}] has a negative <minSeverity>.";
            }

            if (application.maxSeverity.HasValue && minSeverity > application.maxSeverity.Value)
            {
                yield return $"hediffApplications[{index}] has <minSeverity> greater than <maxSeverity>.";
            }

            if (application.severity.HasValue)
            {
                yield return $"hediffApplications[{index}] should not define <severity> when <severityFalloff> is true.";
            }
        }

        private IEnumerable<string> ValidateNonFalloffConfiguration(HediffApplication application, int index)
        {
            if (!application.severity.HasValue)
            {
                yield return $"hediffApplications[{index}] requires <severity> when <severityFalloff> is false.";
            }
            else if (application.severity.Value <= 0f)
            {
                yield return $"hediffApplications[{index}] has a non-positive <severity>.";
            }

            if (application.maxSeverity.HasValue)
            {
                yield return $"hediffApplications[{index}] should not define <maxSeverity> when <severityFalloff> is false.";
            }

            if (application.minSeverity.HasValue)
            {
                yield return $"hediffApplications[{index}] should not define <minSeverity> when <severityFalloff> is false.";
            }
        }

        private IEnumerable<string> ValidateGameConditionApplications()
        {
            if (gameConditionApplications.NullOrEmpty())
            {
                yield break;
            }

            for (int i = 0; i < gameConditionApplications.Count; i++)
            {
                GameConditionApplication application = gameConditionApplications[i];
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

        private IEnumerable<string> ValidateLetterApplications()
        {
            if (letterApplications.NullOrEmpty())
            {
                yield break;
            }

            for (int i = 0; i < letterApplications.Count; i++)
            {
                LetterApplication application = letterApplications[i];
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

        private IEnumerable<string> ValidateVaporizationApplications()
        {
            if (vaporization.NullOrEmpty())
            {
                yield break;
            }

            if (vaporization.Count > 1)
            {
                yield return "only one vaporization application is allowed per projectile.";
                yield break;
            }

            VaporizationApplication application = vaporization[0];
            if (application == null)
            {
                yield return "vaporizationApplications[0] is null.";
                yield break;
            }

            float resolvedRadius = application.ResolveRadius();
            if (resolvedRadius <= 0f)
            {
                yield return "vaporizationApplications[0] has no valid radius.";
            }
        }
    }
}

