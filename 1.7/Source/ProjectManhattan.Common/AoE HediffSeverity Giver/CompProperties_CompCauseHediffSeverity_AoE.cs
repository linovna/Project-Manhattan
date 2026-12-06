using Verse;

namespace ProjectManhattan
{
    public class CompProperties_CompCauseHediffSeverity_AoE : CompProperties
    {
        public HediffDef hediff;
        public BodyPartDef affectedBodyPart;

        /// <summary>Radius around the source. 0 or less: the whole map.</summary>
        public float range;
        public int checkInterval = 250;

        public float severityStart = 0.1f;
        public float severityIncrement = 0.01f;
        public bool useToxicResistance = false;
        /// <summary>Multiplies the dose by the parent's stack count (stacks of radioactive items).</summary>
        public bool scaleWithStackCount = false;

        public bool severityFalloff = false;
        public float minFullSeverityRadius = 0f;

        /// <summary>When false, the source does nothing unless it stands in a roofed room.</summary>
        public bool worksOutside = true;
        /// <summary>Only pawns in the source's room (roofed or not) are affected.</summary>
        public bool sameRoomOnly = false;
        /// <summary>Only pawns in the source's room are affected, but only while that room is roofed.</summary>
        public bool sameRoofedRoomOnly = false;
        /// <summary>Pawns standing in a roofed room other than the source's room are shielded.</summary>
        public bool blockedByOtherRoofedRooms = false;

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
