using Verse;

namespace ProjectManhattan
{
    public class HediffApplication
    {
        public int countdown;

        /// <summary>Required: the projectile's explosionRadius is only used by the targeting UI.</summary>
        public float radius = -1f;

        public HediffDef hediffDef;

        public bool? affectsMechanoids;

        public bool? severityFalloff;

        public float? severity;

        public float? maxSeverity;

        public float? minSeverity;

        public float? minFullSeverityRadius;

        public bool? useToxicResistance;

        public bool AffectsMechanoids => affectsMechanoids ?? false;

        public bool SeverityFalloffEnabled => severityFalloff ?? true;
        
        public bool UseToxicResistance => useToxicResistance ?? false;

        public float SeverityOrDefault => severity ?? 0f;

        public float MaxSeverityOrDefault => maxSeverity ?? 0f;

        public float MinSeverityOrDefault => minSeverity ?? 0f;

        public float MinFullSeverityRadiusOrDefault => minFullSeverityRadius ?? 0f;
    }
}
