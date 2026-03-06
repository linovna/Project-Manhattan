using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class GameConditionApplication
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
}
