using Verse;

namespace ProjectManhattan
{
    public class CompProperties_CompCauseHediffSeverity_AoE : CompProperties
    {
        public HediffDef hediff;
        public BodyPartDef affectedBodyPart;

        public float range;
        public int checkInterval = 250;

        public float severityStart = 0.1f;
        public float severityIncrement = 0.01f;
        public bool useToxicResistance = false;

        public bool severityFalloff = false;
        public float minFullSeverityRadius = 0f;

        public bool worksOutside = true;
        public bool sameRoomOnly = false;
        public bool sameRoofedRoomOnly = false;

        public bool canTargetSelf = false;

        public bool allowHumanlike = true;
        public bool allowInsects = true;
        public bool allowAnimals = true;
        public bool allowDryads = false;
        public bool allowMechanoids = false;
        public bool allowEntities = false;

        public CompProperties_CompCauseHediffSeverity_AoE()
        {
            compClass = typeof(CompCauseHediffSeverity_AoE);
        }
    }
}
