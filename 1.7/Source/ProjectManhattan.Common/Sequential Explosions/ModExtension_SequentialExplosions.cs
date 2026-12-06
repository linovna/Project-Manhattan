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

        public VaporizationApplication vaporization;

        public bool suppressPrimaryExplosion;

        /// <summary>
        /// For flyOverhead projectiles: impact (and explode) on a thick roof instead of being stopped by it.
        /// Vanilla and CE destroy an overhead projectile hitting a thick roof without any impact.
        /// </summary>
        public bool explodesOnThickRoof = true;

        /// <summary>True if this flyOverhead projectile, about to hit a thick roof at <paramref name="cell"/>, must impact anyway.</summary>
        public static bool ShouldImpactThickRoof(ThingDef projectileDef, Map map, IntVec3 cell)
        {
            if (projectileDef?.projectile == null || !projectileDef.projectile.flyOverhead || map == null || !cell.InBounds(map))
            {
                return false;
            }
            ModExtension_SequentialExplosions extension = projectileDef.GetModExtension<ModExtension_SequentialExplosions>();
            return extension != null && extension.explodesOnThickRoof && map.roofGrid.RoofAt(cell)?.isThickRoof == true;
        }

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
                yield return "requires at least one composite explosion, hediff application, game condition application, letter application or vaporization entry.";
                yield break;
            }

            ProjectileProperties props = cachedParentThingDef?.projectile;
            if (props != null && props.explosionDelay > 0)
            {
                yield return "the projectile's explosionDelay must be 0: delay the effects with their <countdown> instead.";
            }

            foreach (string error in ValidateCompositeExplosions())
            {
                yield return error;
            }

            foreach (string error in ValidateHediffApplications())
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
                   vaporization != null;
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
                else if (resolvedRadius > GenRadial.MaxRadialPatternRadius)
                {
                    yield return $"compositeExplosions[{i}] has a radius ({resolvedRadius}) above the game's maximum ({GenRadial.MaxRadialPatternRadius:F1}): the explosion will be cut down.";
                }

                if (step.countdown < 0)
                {
                    yield return $"compositeExplosions[{i}] has a negative <countdown>.";
                }

                if (step.damageDef == null)
                {
                    yield return $"compositeExplosions[{i}] is missing a damageDef.";
                }

                if (step.filthScatter != null)
                {
                    foreach (string error in step.filthScatter.ConfigErrors($"compositeExplosions[{i}]"))
                    {
                        yield return error;
                    }
                }
            }
        }

        private IEnumerable<string> ValidateHediffApplications()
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

                float resolvedRadius = application.radius;
                if (resolvedRadius <= 0f)
                {
                    yield return $"hediffApplications[{i}] requires a positive <radius>.";
                }

                if (application.hediffDef == null)
                {
                    yield return $"hediffApplications[{i}] is missing <hediffDef>.";
                }

                if (application.countdown < 0)
                {
                    yield return $"hediffApplications[{i}] has a negative <countdown>.";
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

                if (application.countdown < 0)
                {
                    yield return $"gameConditionApplications[{i}] has a negative <countdown>.";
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
                    yield return $"gameConditionApplications[{i}] has <durationMax> ({maxDuration}) less than <durationMin> ({minDuration}).";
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
            if (vaporization == null)
            {
                yield break;
            }

            float resolvedRadius = vaporization.ResolveRadius();
            if (resolvedRadius <= 0f)
            {
                yield return "vaporization has no valid radius.";
            }
            else if (resolvedRadius > GenRadial.MaxRadialPatternRadius)
            {
                yield return $"vaporization has a radius ({resolvedRadius}) above the game's maximum ({GenRadial.MaxRadialPatternRadius:F1}).";
            }
        }
    }
}

