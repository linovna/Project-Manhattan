using RimWorld;
using Verse;

namespace ProjectManhattan
{
    [DefOf]
    public static class PM_DefOf
    {
        public static HediffDef PM_RadiationBuildup;
        public static HediffDef PM_RadiationExposure;

        public static GameConditionDef PM_RadioactiveFallout;

        public static ThingDef PM_RTG;
        public static ThingDef PM_Reactor;
        public static ThingDef PM_DamagedReactor;

        public static DesignationDef PM_ArmingToggle;
        public static JobDef PM_ToggleWarheadArming;

        static PM_DefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(PM_DefOf));
        }
    }
}
