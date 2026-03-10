using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Logs confirmation that CE-specific features are loaded.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class CEIntegrationStartup
    {
        static CEIntegrationStartup()
        {
            Log.Message("[Project Manhattan] CE integration loaded.");
        }
    }
}
