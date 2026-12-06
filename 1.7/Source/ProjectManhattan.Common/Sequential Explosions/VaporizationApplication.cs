using Verse;

namespace ProjectManhattan
{
    public class VaporizationApplication
    {
        public float radius;

        public bool destroyIndestructible = true;

        /// <summary>Removes every roof in the radius, mountain (thick) roofs included: nothing is left overhead.</summary>
        public bool removeRoofs = true;

        public float ResolveRadius()
        {
            return radius > 0f ? radius : 0f;
        }
    }
}
