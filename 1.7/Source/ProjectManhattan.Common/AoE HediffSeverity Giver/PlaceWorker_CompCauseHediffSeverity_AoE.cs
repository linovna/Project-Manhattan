using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Draws the area of <see cref="CompCauseHediffSeverity_AoE"/>, following its room rules.
    /// The room-filtered cells are cached and only recomputed when the ghost moves or every few frames (walls may change).
    /// </summary>
    public class PlaceWorker_CompCauseHediffSeverity_AoE : PlaceWorker
    {
        private const int RefreshIntervalFrames = 60;

        private static readonly List<IntVec3> cachedCells = new List<IntVec3>();
        private static ThingDef cachedDef;
        private static Map cachedMap;
        private static IntVec3 cachedCenter = IntVec3.Invalid;
        private static int cachedFrame = -1;
        private static bool cachedDraw;

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            var props = def.GetCompProperties<CompProperties_CompCauseHediffSeverity_AoE>();
            Map map = Find.CurrentMap;
            if (props == null || map == null || !center.InBounds(map))
            {
                return;
            }

            int frame = Time.frameCount;
            if (def != cachedDef || map != cachedMap || center != cachedCenter || frame - cachedFrame >= RefreshIntervalFrames || frame < cachedFrame)
            {
                cachedDef = def;
                cachedMap = map;
                cachedCenter = center;
                cachedFrame = frame;
                cachedDraw = Recompute(props, center, map);
            }

            if (!cachedDraw)
            {
                return;
            }
            if (cachedCells.Count > 0)
            {
                GenDraw.DrawFieldEdges(cachedCells, Color.white);
            }
            else
            {
                GenDraw.DrawRadiusRing(center, Mathf.Min(props.range, GenRadial.MaxRadialPatternRadius - 1f));
            }
        }

        /// <summary>
        /// Returns whether anything must be drawn. Fills <see cref="cachedCells"/> when the area is limited by rooms;
        /// leaves it empty when a plain ring of the comp's range is enough.
        /// </summary>
        private static bool Recompute(CompProperties_CompCauseHediffSeverity_AoE props, IntVec3 center, Map map)
        {
            cachedCells.Clear();

            Room room = center.GetRoom(map);
            bool roomIsRoofed = room != null && !room.UsesOutdoorTemperature;
            if (!props.worksOutside && !roomIsRoofed)
            {
                return false;
            }

            // A source room without passable cells (e.g. the ghost on a wall) doesn't limit the area.
            Room sourceRoom = room != null && room.AnyPassable ? room : null;
            bool limitedToRoom = sourceRoom != null && (props.sameRoofedRoomOnly ? roomIsRoofed : props.sameRoomOnly);
            bool roomFiltered = limitedToRoom || props.blockedByOtherRoofedRooms;

            if (!roomFiltered)
            {
                // Whole map and no room rule: nothing useful to draw.
                return props.range > 0f;
            }

            float maxRadius = GenRadial.MaxRadialPatternRadius - 1f;
            float radius = props.range > 0f ? Mathf.Min(props.range, maxRadius) : maxRadius;
            int numCells = GenRadial.NumCellsInRadius(radius);
            for (int i = 0; i < numCells; i++)
            {
                IntVec3 cell = center + GenRadial.RadialPattern[i];
                if (cell.InBounds(map) && CompCauseHediffSeverity_AoE.RoomAllows(props, sourceRoom, roomIsRoofed, cell.GetRoom(map)))
                {
                    cachedCells.Add(cell);
                }
            }
            return cachedCells.Count > 0;
        }
    }
}
