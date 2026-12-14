# Project Manhattan

A RimWorld mod (1.6 and 1.7) about nuclear industry: mine and enrich uranium, run reactors that
power a whole colony, and live with what can go wrong — overheating, meltdowns, radiation leaks
and fallout.

## Features

- **Fuel cycle**: uranium processing plant, calutron enrichment, enriched and depleted uranium.
- **Nuclear reactor**: fuel consumption that scales with power output; the reactor is cooled by
  the room it stands in. Overheating or heavy damage leads to a meltdown that leaves an
  irradiating corium wreck, which has to be cleared.
- **RTGs**: long-lasting passive generators that break down when they get too hot.
- **Radiation**: area exposure around radioactive sources, radiation sickness and burns,
  contamination, shielding, hazmat suits and potassium iodide pills.
- **Incidents**: radioactive leaks and fallout.
- **Weapons**: depleted-uranium ammunition, a railgun turret and a tactical warhead, built on a
  sequential explosion system.
- **Compatibility**: optional patches for Combat Extended (separate assemblies with and without
  CE) and Vanilla Armour Expanded.

## Code

C# targeting .NET Framework 4.7.2, built against the RimWorld reference assemblies
(`Krafs.Rimworld.Ref`). The solution is in [`1.7/Source/`](1.7/Source):

| Project | Role |
|---|---|
| `ProjectManhattan.Common` | everything shared: reactor, temperature breakdowns, radiation, incidents, building swap on meltdown, sequential explosions |
| `ProjectManhattan.CE` | projectiles and detonation for Combat Extended |
| `ProjectManhattan.NotCE` | the same, for the base game |

The sequential explosion system is data-driven: a single projectile definition chains a
vaporization, explosions, health effects, game conditions and letters, each with its own delay.
It drives both the warhead and the reactor meltdown, and is documented in
[`DOCUMENTATION.md`](1.7/Source/ProjectManhattan.Common/Sequential%20Explosions/DOCUMENTATION.md).

Folders are loaded through [`LoadFolders.xml`](LoadFolders.xml): `1.7/` holds the definitions and
assemblies used by both game versions, `ModPatches/` the optional patches.

## Dependencies

- [Fortified Features Framework](https://steamcommunity.com/sharedfiles/filedetails/?id=3498575851) (calutron)
- [Vanilla Expanded Framework](https://github.com/Vanilla-Expanded/VanillaExpandedFramework) (building swap on meltdown)

## Credits

This mod reuses or adapts work from the following authors. All rights to their work remain
theirs; the textures and sounds below are theirs, not mine.

- **Dubs Rimatomics** (Dubwise): mushroom cloud smoke and flash textures (the rendering code was
  heavily reworked), the original fallout game condition (since rewritten), turret textures and
  sounds, uranium processing plant texture.
- **Fortification Industrial – Nuclear Dawn** (AOBA): calutron, nuclear reactor, RTG and nuclear
  container textures.
- **Fortifications – Industrial** (AOBA): supercomputer texture.
- **Vanilla Armour Expanded** (Oskar Potocki): hazmat suit and mask textures, licensed
  [CC BY-NC-ND 4.0](https://creativecommons.org/licenses/by-nc-nd/4.0/).
- **+Rimmod: Medical Supplies** (g15051978): iodine pill textures.
- **Vanilla Expanded Framework**: its area-of-effect hediff giver inspired this mod's radiation
  area effect.

Development notes (in French) are in [`docs/todo.txt`](docs/todo.txt).
