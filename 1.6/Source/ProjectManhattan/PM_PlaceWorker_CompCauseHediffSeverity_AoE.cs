using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    public class PlaceWorker_CompCauseHediffSeverity_AoE : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            var compProperties = def.GetCompProperties<CompProperties_CompCauseHediffSeverity_AoE>();
            if (compProperties == null)
            {
                return;
            }

            Map map = Find.CurrentMap;
            Room room = RegionAndRoomQuery.RoomAt(center, map);
            if ((!compProperties.worksInside || !compProperties.worksOutside)
                && (!compProperties.worksInside || room == null || room.PsychologicallyOutdoors)
                && (!compProperties.worksOutside || (room != null && !room.PsychologicallyOutdoors)))
            {
                return;
            }

            float range = compProperties.range;
            bool sameRoomOnly = compProperties.sameRoomOnly;
            bool roomValid = room != null && room.AnyPassable;
            if (range > 0f)
            {
                if (sameRoomOnly && roomValid)
                {
                    GenDraw.DrawRadiusRing(center, range, Color.white, (IntVec3 cell) => room == cell.GetRoom(map));
                }
                else
                {
                    GenDraw.DrawRadiusRing(center, range);
                }
            }
            else if (sameRoomOnly && roomValid)
            {
                GenDraw.DrawRadiusRing(center, GenRadial.MaxRadialPatternRadius - 1f, Color.white, (IntVec3 cell) => room == cell.GetRoom(map));
            }
        }
    }
}
