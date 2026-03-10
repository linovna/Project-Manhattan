using HarmonyLib;
using Verse;

namespace ProjectManhattan
{
    /// <summary>
    /// Mod initialization for Project Manhattan CE version.
    /// Applies Harmony patches to integrate sequential explosions with CE's ammo detonation system.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class ProjectManhattanCE_Mod
    {
        static ProjectManhattanCE_Mod()
        {
            var harmony = new Harmony("ProjectManhattan.CE");
            harmony.PatchAll();
            Log.Message("[Project Manhattan] CE integration patches applied.");
        }
    }
}
