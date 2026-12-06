# Sequential Explosions - Diagrams

Mermaid diagrams (rendered by GitHub and the VS Code markdown preview). Field reference and rules:
[DOCUMENTATION.md](DOCUMENTATION.md).

## 1. Configuration classes

`Nullable~T~` marks optional fields whose default is computed at execution (see the XML reference).

```mermaid
classDiagram
    direction LR
    class ModExtension_SequentialExplosions {
        +List~ExplosionApplication~ compositeExplosions
        +List~HediffApplication~ hediffApplications
        +List~GameConditionApplication~ gameConditionApplications
        +List~LetterApplication~ letterApplications
        +VaporizationApplication vaporization
        +bool suppressPrimaryExplosion
        +bool explodesOnThickRoof
        +ShouldImpactThickRoof(projectileDef, map, cell) bool
        +ConfigErrors() IEnumerable~string~
    }
    class ExplosionApplication {
        +int countdown
        +float radius
        +DamageDef damageDef
        +Nullable~int~ damageAmount
        +Nullable~float~ armorPenetration
        +Nullable~bool~ damageFalloff
        +Nullable~float~ chanceToStartFire
        +Nullable~float~ propagationSpeed
        +Nullable~float~ screenShakeFactor
        +Nullable~bool~ doSoundEffects
        +Nullable~bool~ doVisualEffects
        +SoundDef explosionSound
        +EffecterDef explosionEffect
        +ThingDef cloudMote
        +ThingDef preExplosionSpawnThingDef
        +Nullable~float~ preExplosionSpawnChance
        +Nullable~int~ preExplosionSpawnThingCount
        +ThingDef preExplosionSpawnSingleThingDef
        +ThingDef postExplosionSpawnThingDef
        +Nullable~float~ postExplosionSpawnChance
        +Nullable~int~ postExplosionSpawnThingCount
        +FilthScatter filthScatter
    }
    class FilthScatter {
        +ThingDef thingDef
        +int count
        +float chance
        +float fullRadius
        +float radius
        +float edgeNoiseFrequency
        +float edgeNoiseStrength
        +float patchFrequency
        +float patchStrength
        +Scatter(map, center)
    }
    class HediffApplication {
        +int countdown
        +float radius
        +HediffDef hediffDef
        +Nullable~bool~ severityFalloff
        +Nullable~float~ severity
        +Nullable~float~ maxSeverity
        +Nullable~float~ minSeverity
        +Nullable~float~ minFullSeverityRadius
        +Nullable~bool~ useToxicResistance
        +Nullable~bool~ affectsMechanoids
    }
    class GameConditionApplication {
        +int countdown
        +GameConditionDef gameConditionDef
        +int durationMin
        +int durationMax
        +Nullable~float~ chancePercent
    }
    class LetterApplication {
        +int countdown
        +string letterTitle
        +string letterText
        +LetterDef letterType
    }
    class VaporizationApplication {
        +float radius
        +bool destroyIndestructible
        +bool removeRoofs
    }
    ModExtension_SequentialExplosions "1" *-- "0..*" ExplosionApplication
    ModExtension_SequentialExplosions "1" *-- "0..*" HediffApplication
    ModExtension_SequentialExplosions "1" *-- "0..*" GameConditionApplication
    ModExtension_SequentialExplosions "1" *-- "0..*" LetterApplication
    ModExtension_SequentialExplosions "1" *-- "0..1" VaporizationApplication
    ExplosionApplication "1" *-- "0..1" FilthScatter
```

Runtime wrappers (saved by the scheduler; `application` and `extension` are resolved again after loading):

```mermaid
classDiagram
    direction LR
    class QueuedEffect {
        <<abstract>>
        +int triggerTick
        +int index
        +IntVec3 center
        +Thing instigator
        +ThingDef projectileDef
        +ModExtension_SequentialExplosions extension
        +TryResolve() bool
        +Execute(map)
        +ExposeData()
    }
    class QueuedEffect_TApplication {
        <<abstract>>
        +TApplication application
        #ApplicationsOf(ext) List
    }
    class QueuedExplosion {
        +ThingDef weapon
        +Thing intended
    }
    class SequentialExplosionScheduler {
        <<MapComponent>>
        -List queuedExplosions
        -List queuedHediffApplications
        -List queuedGameConditionApplications
        -List queuedLetterApplications
        +Queue(effect)
        +MapComponentTick()
    }
    QueuedEffect <|-- QueuedEffect_TApplication
    QueuedEffect_TApplication <|-- QueuedExplosion
    QueuedEffect_TApplication <|-- QueuedHediffApplication
    QueuedEffect_TApplication <|-- QueuedGameConditionApplication
    QueuedEffect_TApplication <|-- QueuedLetterApplication
    SequentialExplosionScheduler o-- QueuedEffect
```

`QueuedEffect_TApplication` stands for the generic `QueuedEffect<TApplication>`.

## 2. Nuke impact sequence

Vanilla and CE paths, ammunition detonation and reactor meltdown. Only one of the CE / NotCE assemblies is loaded.

```mermaid
sequenceDiagram
    autonumber
    participant Src as Trigger
    participant Proj as Projectile_SequentialExplosive
    participant Help as SequentialExplosionHelper
    participant Logic as SequentialExplosionLogic
    participant Sched as SequentialExplosionScheduler

    alt Vanilla - fired shell
        Src->>Proj: Impact, or ImpactSomething on a thick roof
        Proj->>Proj: Explode, explosionDelay is 0
        Proj->>Proj: base.Explode, or Destroy Vanish if suppressPrimaryExplosion
        Proj->>Help: ProcessSequentialExplosions with launcher, equipmentDef, intended
    else Vanilla - detonated ammunition
        Src->>Proj: DetonationLauncher spawns it, ImpactInPlace with the ammo
        Proj->>Proj: Impact then Explode, as above
        Proj->>Help: ProcessSequentialExplosions, instigator is the ammo
    else CE - fired shell or detonated ammunition
        Note over Src,Proj: ThickRoofImpact callback or CE DetonationLauncher calls Impact
        Src->>Proj: Impact
        Proj->>Proj: base.Impact, or Destroy Vanish if suppressPrimaryExplosion
        Proj->>Help: ProcessSequentialExplosions with launcher, equipmentDef, intended
    else Reactor meltdown
        Note over Src: CompTriggerSwap - damage or temperature threshold, death, or vaporization
        Src->>Help: ProcessSequentialExplosions with the reactor, PM_Explosion_Reactor
        Note over Src: then Notify_Swap or spawn the wreck, then the letter
    end

    opt vaporization is set
        Help->>Logic: ExecuteVaporization, Vaporizing is true meanwhile
        Logic-->>Src: CompTriggerSwap.TryForceTrigger on reactors in range, re-entrant call
    end
    loop explosions, then hediffs, conditions, letters, in XML order
        alt countdown is 0
            Help->>Logic: QueuedEffect.Execute now
        else countdown above 0
            Help->>Sched: Queue with triggerTick = now + countdown
        end
    end
    loop every tick
        Sched->>Sched: TryResolve the due effects
        Sched->>Logic: QueuedEffect.Execute
    end
```

## 3. Scheduler tick

```mermaid
flowchart TD
    A["MapComponentTick"] --> B["For each queue in order:<br/>explosions, hediffs, game conditions, letters"]
    B --> C{"Next effect in the queue?"}
    C -- "no" --> B2["Next queue, or end of tick"]
    C -- "yes" --> D{"triggerTick reached?"}
    D -- "no" --> C
    D -- "yes" --> E["Remove it from the queue"]
    E --> F{"TryResolve:<br/>projectileDef extension, list entry at index"}
    F -- "fails" --> G["Log.Warning, effect dropped"]
    G --> C
    F -- "ok" --> H["Execute on the map"]
    H --> I["Effects queued meanwhile are appended<br/>and checked later in the same walk"]
    I --> C
```

## 4. Tactical nuke timeline

From `PM_Bullet_TacticalNuke` in `1.7/Defs/ThingDefs_Items/PM_Ammunition.xml`; CE values from
`ModPatches/Combat Extended/Patches/CE_Nuke.xml`. Countdown in ticks after impact (60 ticks = 1 s at normal speed).
Effects due on the same tick run in the order of the table.

| Tick | Entry | Effect | Vanilla | CE |
|---|---|---|---|---|
| 0 | `vaporization` | everything killed or destroyed, roofs removed; `destroyIndestructible` false | radius 20 | same |
| 0 | `hediffApplications/li[1]` | `PM_FatalRadiationExposure`, max 1.0 within 15, min 0.1, mechanoids too | radius 45 | same |
| 0 | `hediffApplications/li[2]` | `PM_RadiationExposure`, max 0.8 within 45, min 0.1 | radius 70 | radius 68 |
| 2 | `compositeExplosions/li[1]` | main explosion 1, `PM_NukeExplosion` effecter, `PM_Mote_NukeCloud`, giant bomb sound | BombSuper 700, r27 | BombSuper 1600 |
| 20 | `compositeExplosions/li[2]` | main explosion 2, ash `filthScatter` 22 to 46 | Bomb 300, r34 | BombSuper 600 |
| 36 | `compositeExplosions/li[3]` | bruise, `PM_RadioactiveCraterHuge` at center | Bomb 40, r68 | Bomb 45 |
| 36 | `compositeExplosions/li[4]` | stun 1, fire chance 0.6 | Stun 50, r46 | Stun 16 |
| 40 | `compositeExplosions/li[5]` | stun 2, fire chance 0.2 | Stun 15, r68 | Stun 7 |
| 1400 | `gameConditionApplications/li[1]` | `PM_RadioactiveFallout`, 2.5 to 10 days | as described | same |
| 1400 | `letterApplications/li[1]` | fallout letter, ThreatSmall | as described | same |

First 41 ticks (the fallout and its letter, at tick 1400, are left out to keep the scale readable):

```mermaid
gantt
    title Tactical nuke - ticks after impact
    dateFormat X
    axisFormat %s
    section Immediate
    Vaporization r20               : 0, 1
    Fatal radiation r45            : 0, 1
    Radiation sickness r70         : 0, 1
    section Explosions
    Main explosion 1 r27 and cloud : 2, 3
    Main explosion 2 r34 and ash   : 20, 21
    Bruise r68 and crater          : 36, 37
    Stun 1 r46                     : 36, 37
    Stun 2 r68                     : 40, 41
```

The fizzle (`PM_Bullet_NukeFizzle`) follows the same pattern scaled down: no vaporization, explosions at 0, 18, 34,
34, 38 (small cloud and crater at 0), radiation at 0 (radius 27 and 42; CE 40.8), letter at 0, fallout at 1400
(1 to 4 days). The reactor (`PM_Explosion_Reactor`): explosions at 0 and 6, radiation at 0, fallout at 1400, no letter
(`CompTriggerSwap` sends its own).
