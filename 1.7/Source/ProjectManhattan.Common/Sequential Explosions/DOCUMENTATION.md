# Sequential Explosions - Developer Reference

Diagrams (classes, sequences, scheduler, nuke timeline): see [DIAGRAMS.md](DIAGRAMS.md).

## Purpose

Data-driven, multi-stage effects triggered at a point of the map: a vaporization, then any number of explosions,
hediff applications, game conditions and letters, each with its own delay (`countdown`, in ticks).
Everything is configured on a projectile `ThingDef` through `ModExtension_SequentialExplosions`.

Users in the mod:

| Def | Triggered by | File |
|---|---|---|
| `PM_Bullet_TacticalNuke` | fired shell, or armed warhead (`armedDetonateProjectile`) | `1.7/Defs/ThingDefs_Items/PM_Ammunition.xml` |
| `PM_Bullet_NukeFizzle` | damaged warhead (`detonateProjectile`) | `1.7/Defs/ThingDefs_Items/PM_Ammunition.xml` |
| `PM_Explosion_Reactor` | reactor meltdown (`CompTriggerSwap.sequentialExplosionProjectileDef`), never spawned | `1.7/Defs/ThingDefs_Buildings/PM_Power.xml` |

CE damage values are patched in `ModPatches/Combat Extended/Patches/CE_Nuke.xml` and `CE_ReactorExplosion.xml`.

## Architecture

### Common assembly (`ProjectManhattan.Common`, this folder)

| File | Responsibility |
|---|---|
| `ModExtension_SequentialExplosions.cs` | XML configuration root, `ConfigErrors`, `ShouldImpactThickRoof` helper |
| `ExplosionApplication.cs` | one explosion step |
| `HediffApplication.cs` | one hediff application (radius, severity, falloff) |
| `GameConditionApplication.cs` | one game condition (duration range, chance) |
| `LetterApplication.cs` | one letter |
| `VaporizationApplication.cs` | the vaporization (single object, always immediate) |
| `FilthScatter.cs` | filth with a noisy, soft edge, scattered by an explosion step |
| `QueuedEffects.cs` | `QueuedEffect` (abstract, `IExposable`), `QueuedEffect<TApplication>` and the four concrete effects: `QueuedExplosion`, `QueuedHediffApplication`, `QueuedGameConditionApplication`, `QueuedLetterApplication` |
| `SequentialExplosionHelper.cs` | entry point `ProcessSequentialExplosions`: vaporizes, then executes or queues every effect |
| `SequentialExplosionScheduler.cs` | `MapComponent`: four saved queues, executes due effects every tick |
| `SequentialExplosionLogic.cs` | static `Execute...` methods that apply the effects; `Vaporizing` flag |

Related Common code:

- `Detonation/CompDetonateOnHealthThreshold.cs`: ammunition that detonates a projectile when damaged (after a burning
  wick) or killed (`detonateProjectile`), or when an armed countdown ends (`armedDetonateProjectile`). It calls the
  static `CompDetonateOnHealthThreshold.Launcher` delegate, registered by the CE or NotCE assembly.
- `Detonation/WarheadArmingJob.cs`: work giver and job driver that arm / disarm a warhead.
- `Building Transformation/CompTriggerSwap.cs`: reactor meltdown (damage or temperature threshold, death, or
  vaporization) calls `ProcessSequentialExplosions` with `sequentialExplosionProjectileDef`, then swaps the building.

### CE / NotCE assemblies (exactly one is loaded)

`LoadFolders.xml` loads `ModPatches/Combat Extended` when Combat Extended is active, `ModPatches/Combat Extended Not Loaded`
otherwise. Each folder holds one assembly (`Assemblies/ProjectManhattan.CE.dll` / `ProjectManhattan.NotCE.dll`, built
from `1.7/Source/ProjectManhattan.CE` / `ProjectManhattan.NotCE`) defining the same type names:

| Type | NotCE (vanilla) | CE |
|---|---|---|
| `ProjectManhattan.Projectile_SequentialExplosive` | extends `Projectile_Explosive`; overrides `Explode()` and `ImpactSomething()`; adds `ImpactInPlace(Thing)` | extends `ProjectileCE_Explosive`; overrides `Impact(Thing)` |
| `DetonationLauncher` (static, registers `CompDetonateOnHealthThreshold.Launcher`) | spawns the projectile and calls `ImpactInPlace(ammo)`; other projectile classes are launched onto their own cell | spawns a `ProjectileCE`, sets `launcher = ammo` and `ExactPosition`, calls `Impact(null)` |
| `ThickRoofImpact` (static) | not needed (handled in `ImpactSomething`) | registers a `BlockerRegistry` ImpactSomething callback |

## Lifecycle

1. **Trigger**
   - Vanilla projectile: `Projectile_Explosive.Impact` calls `Explode()` right away (`explosionDelay` is 0).
     The override runs `base.Explode()` (the projectile's own explosion) unless `suppressPrimaryExplosion`, in which case
     the projectile is destroyed (`Vanish`), then calls the helper.
   - CE projectile: `Impact()` override, same logic with `base.Impact()`.
   - Thick roof: a `flyOverhead` projectile hitting a thick roof is normally destroyed without any effect. With
     `explodesOnThickRoof` (default true) it impacts on the cell instead (vanilla: `ImpactSomething` override; CE:
     `ThickRoofImpact` callback sets `landed` and calls `Impact(null)`).
   - Ammunition detonation: `CompDetonateOnHealthThreshold.Detonate` → `Launcher(ammo, projectileDef, position, map)` →
     projectile impacts in place, the ammo being the launcher/instigator.
   - Reactor: `CompTriggerSwap.TriggerSwap` / `Notify_Killed` → `TriggerSequentialExplosion` → helper with
     `instigator = reactor`, `weapon = null`, `intended = null`. The `PM_Explosion_Reactor` def is only a configuration
     holder: it is never spawned.
2. **`SequentialExplosionHelper.ProcessSequentialExplosions(map, center, instigator, weapon, intended, projectileDef, extension)`**
   - `vaporization` (if any) is executed first, immediately.
   - Then, list by list in this order: `compositeExplosions`, `hediffApplications`, `gameConditionApplications`,
     `letterApplications`, each in XML order. Every non-null entry becomes a `QueuedEffect` holding the entry, its
     `index`, `center`, `instigator`, `projectileDef` (and `weapon` / `intended` for explosions).
   - `countdown == 0` → `effect.Execute(map)` now. `countdown > 0` → `triggerTick = TicksGame + countdown`,
     `SequentialExplosionScheduler.Queue(effect)`.
3. **`SequentialExplosionScheduler.MapComponentTick`** processes the queues in the order explosions, hediffs, game
   conditions, letters. Each queue is walked forward (queueing order, i.e. XML order for one trigger); every effect
   whose `triggerTick` is reached is removed, resolved (`TryResolve`) and executed. Effects queued during execution
   (e.g. a reactor caught in an explosion) are appended and stay valid.
4. **`SequentialExplosionLogic`** applies the effect (see below).

### Effects

- **Vaporization** (`ExecuteVaporization`): lists every thing in the radius first (things created during the
  vaporization, such as corpses or a reactor's wreck, are left alone), removing roofs on the way if `removeRoofs`
  (thick roofs included, no collapse). Then, with `Vaporizing == true`:
  - pawns are killed (`Bomb`, 9999 damage, instigator and projectile attributed), carried pawns too; with
    `destroyIndestructible` their corpse is destroyed as well, otherwise it is left to the following explosions;
  - non-destroyable things are skipped unless `destroyIndestructible`;
  - things with a `CompTriggerSwap` call `TryForceTrigger()` (reactor melts down, leaves its wreck) instead of vanishing;
  - other things: pawns they hold (containers, comps implementing `IThingHolder`, any depth) are killed, then the thing
    is destroyed with `DestroyMode.Vanish` (no `Notify_Killed`: vaporized warheads do not detonate).
  - `SequentialExplosionLogic.Vaporizing` is read by `CompDetonateOnHealthThreshold.PostDeSpawn` to skip the
    "warhead disarmed" message. The call is re-entrant (the flag and shared buffers are restored / cleared).
- **Explosion** (`ExecuteExplosionStep`): triggers `explosionEffect` (effecter, then cleaned up), spawns `cloudMote`
  directly at the center (an effecter's mote sprayer skips its mote when the map's mote counter is saturated, which a
  big explosion causes), spawns and starts a vanilla `Explosion` (`instigator`, `weapon`, `projectile`, `intendedTarget`
  set), then runs `filthScatter`.
- **Hediff** (`ExecuteHediffApplication`): targets are spawned pawns whose horizontal distance from the center to their
  position is ≤ `radius`, plus the pawn each one carries (at the carrier's distance). Pawns in containers are not
  affected. Dead pawns, pawns without health and, unless `affectsMechanoids`, mechanoids are skipped. Targets are listed
  before applying (applying can kill). Severity: fixed `severity`, or with falloff `maxSeverity` up to
  `minFullSeverityRadius`, then linear down to `minSeverity` at `radius`. With `useToxicResistance` it is multiplied by
  `RadiationUtility.ExposureFactor(pawn)` = (1 - ToxicResistance) × (1 - ToxicEnvironmentResistance), mechanoids always
  1. The result is capped at the hediff's `maxSeverity` and **added** with `HealthUtility.AdjustSeverity`.
- **Game condition** (`ExecuteGameConditionApplication`): rolls `chancePercent`, picks a duration in
  `[durationMin, durationMax]`. If the condition is already active, it is extended (only if not permanent and the new
  duration is longer than its `TicksLeft`) instead of being stacked. Otherwise it is registered without
  `conditionCauser`.
- **Letter** (`ExecuteLetterApplication`): `letterTitle` and `letterText` are translation keys (`Translate()`),
  targeting the center cell.

## Save / load

- `SequentialExplosionScheduler` is a `MapComponent` (created automatically for every map) saving four lists with
  `LookMode.Deep`: `queuedExplosions`, `queuedHediffApplications`, `queuedGameConditionApplications`,
  `queuedLetterApplications`.
- Saved per effect: `triggerTick`, `index`, `center`, `instigator` (reference), `projectileDef` (def);
  `QueuedExplosion` also `weapon` (def) and `intended` (reference). References to things destroyed by then (detonated
  ammo, vaporized target, swapped reactor) come back null: they only attribute damage.
- Not saved: `extension` and `application`. `TryResolve()` (called right before execution) finds them again:
  `projectileDef.GetModExtension<ModExtension_SequentialExplosions>()`, then entry `[index]` of the matching list. If
  that fails (def removed, list shorter), the effect is dropped with a warning.
- Vaporization is never queued, so never saved.

## XML reference

All fields are public fields of the C# classes. "Optional" (nullable in C#) means the default is computed at execution.

### `ModExtension_SequentialExplosions`

| Field | Type | Default | Meaning |
|---|---|---|---|
| `compositeExplosions` | list of `ExplosionApplication` | null | explosion steps |
| `hediffApplications` | list of `HediffApplication` | null | hediff applications |
| `gameConditionApplications` | list of `GameConditionApplication` | null | game conditions |
| `letterApplications` | list of `LetterApplication` | null | letters |
| `vaporization` | `VaporizationApplication` (single object, not a list) | null | executed immediately, before everything else |
| `suppressPrimaryExplosion` | bool | false | skip the projectile's own explosion (`base.Explode()` / `base.Impact()`); the projectile is just destroyed |
| `explodesOnThickRoof` | bool | true | `flyOverhead` projectile impacts on a thick roof instead of being destroyed without effect |

### `ExplosionApplication` (`compositeExplosions/li`)

| Field | Type | Default | Meaning |
|---|---|---|---|
| `countdown` | int | 0 | delay in ticks from the trigger |
| `radius` | float | -1 (invalid) | **required**, > 0 |
| `damageDef` | `DamageDef` | null | **required** |
| `damageAmount` | int, optional | `damageDef.defaultDamage` | clamped ≥ 0 |
| `armorPenetration` | float, optional | `damageDef.defaultArmorPenetration` (0 if negative) | clamped ≥ 0 |
| `damageFalloff` | bool, optional | false | vanilla explosion damage falloff |
| `chanceToStartFire` | float, optional | `damageDef.igniteCellChance` | clamped to 0..1 |
| `propagationSpeed` | float, optional | `damageDef.expolosionPropagationSpeed` (1 if ≤ 0) | clamped ≥ 0 |
| `screenShakeFactor` | float, optional | 1 | as `GenExplosion` |
| `doSoundEffects` | bool, optional | true | explosion's own sounds |
| `doVisualEffects` | bool, optional | true | explosion's own visuals |
| `explosionSound` | `SoundDef` | `damageDef.soundExplosion` | |
| `explosionEffect` | `EffecterDef` | null | triggered once at the center, then cleaned up |
| `cloudMote` | `ThingDef` (a `Mote`) | null | spawned directly at the center (mushroom cloud) |
| `preExplosionSpawnThingDef` | `ThingDef` | `Explosion` default | |
| `preExplosionSpawnChance` | float, optional | `Explosion` default | |
| `preExplosionSpawnThingCount` | int, optional | `Explosion` default | |
| `preExplosionSpawnSingleThingDef` | `ThingDef` | `Explosion` default | e.g. a crater at the center |
| `postExplosionSpawnThingDef` | `ThingDef` | `Explosion` default | covers the whole radius uniformly |
| `postExplosionSpawnChance` | float, optional | `Explosion` default | |
| `postExplosionSpawnThingCount` | int, optional | `Explosion` default | |
| `filthScatter` | `FilthScatter` | null | filth with a soft, irregular edge (may go beyond `radius`) |

### `FilthScatter` (`filthScatter`)

| Field | Type | Default | Meaning |
|---|---|---|---|
| `thingDef` | `ThingDef` | null | **required**, filth to spawn |
| `count` | int | 1 | filth count per spawn, ≥ 1 |
| `chance` | float | 0.45 | chance per cell within `fullRadius` |
| `fullRadius` | float | 0 | full chance up to this distance |
| `radius` | float | 0 | **required** > 0; chance smoothly reaches 0 here (before edge noise) |
| `edgeNoiseFrequency` | float | 0.06 | lower = larger bulges of the edge |
| `edgeNoiseStrength` | float | 0.5 | edge displacement, as a fraction of `radius - fullRadius` |
| `patchFrequency` | float | 0.2 | frequency of the patchiness noise |
| `patchStrength` | float | 0.35 | 0 = even cover, 1 = some patches empty, others doubled |

### `HediffApplication` (`hediffApplications/li`)

| Field | Type | Default | Meaning |
|---|---|---|---|
| `countdown` | int | 0 | delay in ticks |
| `radius` | float | -1 (invalid) | **required**, > 0 (the projectile's `explosionRadius` is only used by the targeting UI) |
| `hediffDef` | `HediffDef` | null | **required** |
| `severityFalloff` | bool, optional | **true** | severity drops with distance |
| `severity` | float, optional | none | fixed severity; required and only allowed when `severityFalloff` is false |
| `maxSeverity` | float, optional | none | required and only allowed when `severityFalloff` is true |
| `minSeverity` | float, optional | 0 | severity at `radius`; only with falloff |
| `minFullSeverityRadius` | float, optional | 0 | `maxSeverity` up to this distance |
| `useToxicResistance` | bool, optional | false | multiply by `RadiationUtility.ExposureFactor` (mechanoids: 1) |
| `affectsMechanoids` | bool, optional | false | include mechanoids |

### `GameConditionApplication` (`gameConditionApplications/li`)

| Field | Type | Default | Meaning |
|---|---|---|---|
| `countdown` | int | 0 | delay in ticks |
| `gameConditionDef` | `GameConditionDef` | null | **required** |
| `durationMin` | int | 0 | **required**, > 0, ticks |
| `durationMax` | int | 0 | **required**, ≥ `durationMin`, ticks |
| `chancePercent` | float, optional | 100 | 0..100 |

### `LetterApplication` (`letterApplications/li`)

| Field | Type | Default | Meaning |
|---|---|---|---|
| `countdown` | int | 0 | delay in ticks |
| `letterTitle` | string | null | **required**, translation key |
| `letterText` | string | null | **required**, translation key |
| `letterType` | `LetterDef` | `NeutralEvent` | |

### `VaporizationApplication` (`vaporization`)

| Field | Type | Default | Meaning |
|---|---|---|---|
| `radius` | float | 0 | **required**, > 0 |
| `destroyIndestructible` | bool | **true** | also destroy non-destroyable things and pawns' corpses |
| `removeRoofs` | bool | **true** | remove every roof in the radius, thick roofs included |

There is no `countdown`: vaporization always runs at the trigger. Fields such as `explosionEffectLifetimeTicks`,
`ignoreInstigator`, `gas`, `excludeRadius` or `applyDamageToNeighbors` no longer exist: RimWorld reports them as
unknown XML fields.

## Validation (`ConfigErrors`)

`ModExtension_SequentialExplosions.ConfigErrors` reports:

- no entry at all (all four lists empty and no `vaporization`) - then stops;
- the parent `ThingDef`'s `projectile.explosionDelay > 0` (every delay must be a `countdown`);
- `compositeExplosions[i]`: null entry; radius ≤ 0; radius above `GenRadial.MaxRadialPatternRadius` (the explosion
  would be cut down); negative `countdown`; missing `damageDef`; `filthScatter` errors (missing `thingDef`, not
  `0 ≤ fullRadius ≤ radius` with `radius > 0`, `count < 1`);
- `hediffApplications[i]`: null entry; `radius` ≤ 0; missing `hediffDef`; negative `countdown`;
  negative `minFullSeverityRadius` or greater than `radius`;
  with falloff: missing or negative `maxSeverity`, negative `minSeverity`, `minSeverity > maxSeverity`, `severity` set;
  without falloff: missing or ≤ 0 `severity`, `maxSeverity` or `minSeverity` set;
- `gameConditionApplications[i]`: null entry; missing `gameConditionDef`; negative `countdown`; `chancePercent`
  outside 0..100; `durationMin` ≤ 0; `durationMax < durationMin`;
- `letterApplications[i]`: null entry; missing `letterText` or `letterTitle`; negative `countdown`;
- `vaporization`: radius ≤ 0 or above `GenRadial.MaxRadialPatternRadius`.

Related checks elsewhere: `CompProperties_TriggerSwap` errors if `sequentialExplosionProjectileDef` has no extension;
`CompProperties_DetonateOnHealthThreshold` errors on a missing `detonateProjectile` and only warns if it has no extension.

## CE vs vanilla

| | Vanilla (NotCE) | Combat Extended |
|---|---|---|
| Hook | `Explode()` (called by `Impact` since `explosionDelay` is 0) | `Impact()` |
| Primary explosion | `base.Explode()` (vanilla `GenExplosion` with the projectile's props) | `base.Impact()` (CE explosion, fragments) |
| Thick roof | `ImpactSomething()` override | `ThickRoofImpact` callback (`BlockerRegistry`) |
| Detonated ammo | `ImpactInPlace(ammo)`; avoids the thick-roof stop and thin-roof collapse of a launch onto its own cell | `Impact(null)` with `launcher = ammo` (needed by CE bullet classes for combat log grammar) |
| Projectile def | `BaseBullet`, vanilla `projectile` | must be a `ProjectileCE` def: `CE_Nuke.xml` sets `ParentName`, graphic and `ProjectilePropertiesCE` |
| Values | as in the base XML | damage values and some radii patched by position (`CE_Nuke.xml`, `CE_ReactorExplosion.xml`) |

Timing is identical in both: `explosionDelay` is 0 and every delay is a `countdown` handled by the shared scheduler.

## Minimal example

Passes `ConfigErrors` (without CE; under CE the def must also be patched into a CE projectile, see `CE_Nuke.xml`).
`MyMod.BlastLetterLabel` / `MyMod.BlastLetterText` must exist in `Languages/*/Keyed`.

```xml
<ThingDef ParentName="BaseBullet">
  <defName>MyMod_Bullet_Sequential</defName>
  <label>sequential shell</label>
  <thingClass>ProjectManhattan.Projectile_SequentialExplosive</thingClass>
  <graphicData>
    <texPath>Things/Projectile/ShellHighExplosive</texPath>
    <graphicClass>Graphic_Single</graphicClass>
  </graphicData>
  <projectile>
    <damageDef>Bomb</damageDef>
    <explosionRadius>12</explosionRadius> <!-- targeting UI only, since the primary explosion is suppressed -->
    <explosionDelay>0</explosionDelay>    <!-- must be 0 -->
    <flyOverhead>true</flyOverhead>
    <speed>41</speed>
  </projectile>
  <modExtensions>
    <li Class="ProjectManhattan.ModExtension_SequentialExplosions">
      <suppressPrimaryExplosion>true</suppressPrimaryExplosion>
      <compositeExplosions>
        <li>
          <countdown>0</countdown>
          <radius>6</radius>
          <damageDef>Bomb</damageDef>
          <damageAmount>80</damageAmount>
        </li>
        <li>
          <countdown>60</countdown> <!-- 1 s later -->
          <radius>12</radius>
          <damageDef>Bomb</damageDef>
          <damageAmount>30</damageAmount>
          <damageFalloff>true</damageFalloff>
        </li>
      </compositeExplosions>
      <hediffApplications>
        <li>
          <radius>12</radius>
          <hediffDef>ToxicBuildup</hediffDef>
          <maxSeverity>0.4</maxSeverity>          <!-- severityFalloff defaults to true -->
          <minFullSeverityRadius>4</minFullSeverityRadius>
          <useToxicResistance>true</useToxicResistance>
        </li>
      </hediffApplications>
      <letterApplications>
        <li>
          <countdown>60</countdown>
          <letterTitle>MyMod.BlastLetterLabel</letterTitle>
          <letterText>MyMod.BlastLetterText</letterText>
        </li>
      </letterApplications>
    </li>
  </modExtensions>
</ThingDef>
```

## Pitfalls

- **Entry order is an API.** `CE_Nuke.xml` and `CE_ReactorExplosion.xml` patch entries by position
  (`compositeExplosions/li[n]`, `hediffApplications/li[2]`). Inserting, removing or reordering entries in
  `PM_Ammunition.xml` / `PM_Power.xml` silently patches the wrong entry: update the CE patches at the same time.
- **Saved effects are resolved by index.** Changing the order or number of entries also remaps the effects queued in
  existing saves (or drops them with a warning).
- **`explosionDelay` must be 0**; use `countdown`. A non-zero value is a config error.
- **`radius` is required on every hediff application**; the projectile's `explosionRadius` only drives the targeting
  circle (unless `suppressPrimaryExplosion` is false, in which case it is also the primary explosion's radius).
- **Hediffs are added, not set**: `AdjustSeverity` stacks with existing severity (two impacts = double dose).
- **`severityFalloff` defaults to true**: an entry with only `severity` fails validation unless
  `<severityFalloff>false</severityFalloff>`.
- **Same-tick ordering**: immediate effects run vaporization → explosions → hediffs → conditions → letters. Due
  scheduled effects run queue by queue in that same order. Hediff applications at `countdown` 0 therefore hit pawns
  after vaporization (vaporized pawns are already dead) but before explosions with a later countdown.
- **Vaporized things vanish** (`DestroyMode.Vanish`): no `Notify_Killed`, so vaporized warheads don't detonate; only
  `CompTriggerSwap` buildings react (meltdown). Use `SequentialExplosionLogic.Vaporizing` in comps that must tell a
  vaporization from a regular despawn.
- **`destroyIndestructible` also removes corpses**; the nuke sets it to false so bodies and gear are left to the blasts.
- **Mushroom cloud**: put the mote in `cloudMote`, not in the effecter, or it may not appear after a big explosion.
- **Game conditions don't stack**: a second fallout only lengthens the active one.
- **Radius limit**: radii above `GenRadial.MaxRadialPatternRadius` are reported; explosions would be cut down.
