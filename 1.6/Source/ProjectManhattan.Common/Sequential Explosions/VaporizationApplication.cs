using Verse;

namespace ProjectManhattan
{
    public class VaporizationApplication
    {
        public float radius;

        public bool destroyIndestructible = true;

        public float ResolveRadius()
        {
            return radius > 0f ? radius : 0f;
        }
    }
}
