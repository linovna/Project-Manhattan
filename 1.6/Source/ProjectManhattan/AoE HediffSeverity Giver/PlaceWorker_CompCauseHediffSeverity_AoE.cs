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
            bool roomIsRoofed = room != null && !room.UsesOutdoorTemperature;

            // Don't draw if worksOutside is false and parent is not in a roofed room
            if (!compProperties.worksOutside && !roomIsRoofed)
            {
                return;
            }

            float range = compProperties.range;
            bool sameRoomOnly = compProperties.sameRoomOnly;
            bool sameRoofedRoomOnly = compProperties.sameRoofedRoomOnly;
            bool roomValid = room != null && room.AnyPassable;

            if (range > 0f)
            {
                if (sameRoofedRoomOnly && roomIsRoofed && roomValid)
                {
                    GenDraw.DrawRadiusRing(center, range, Color.white, (IntVec3 cell) => room == cell.GetRoom(map));
                }
                else if (sameRoomOnly && roomValid)
                {
                    GenDraw.DrawRadiusRing(center, range, Color.white, (IntVec3 cell) => room == cell.GetRoom(map));
                }
                else
                {
                    GenDraw.DrawRadiusRing(center, range);
                }
            }
            else if ((sameRoofedRoomOnly && roomIsRoofed && roomValid) || (sameRoomOnly && roomValid))
            {
                GenDraw.DrawRadiusRing(center, GenRadial.MaxRadialPatternRadius - 1f, Color.white, (IntVec3 cell) => room == cell.GetRoom(map));
            }
        }
    }
}
