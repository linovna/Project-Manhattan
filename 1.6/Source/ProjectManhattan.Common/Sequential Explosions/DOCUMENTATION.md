# Sequential Explosions System - Documentation

## Overview

System for creating time-delayed, multi-stage effects (explosions, hediffs, weather conditions, letters) triggered by projectiles or buildings.

## Architecture

```
Configuration (XML) → Triggers (Projectile/Building) → Helper (Orchestrator)
                                                            ↓
                                       countdown = 0 ? ────-┴──────-
                                            ↓                       ↓
                                       Logic (Execute)       Scheduler (Queue)
                                            ↓                       ↓
                                       [Immediate]           [Delayed execution]
                                                                    ↓
                                                             Logic (Execute)
```

## Core Components

### 1. ModExtension_SequentialExplosions (Configuration)
- **Role**: XML configuration container
- **Contains**: `compositeExplosions`, `hediffApplications`, `gameConditionApplications`, `letterApplications`, `vaporization`

### 2. Triggers
- **Projectile_SequentialExplosive** (NotCE/CE): Fires on projectile impact
- **CompTriggerSwap**: Fires on building damage/temperature threshold

### 3. SequentialExplosionHelper (Orchestrator)
- **Role**: Decides immediate vs delayed execution
- **Logic**: 
  - `countdown = 0` → `SequentialExplosionLogic.Execute...()`
  - `countdown > 0` → `SequentialExplosionScheduler.Queue...()`

### 4. SequentialExplosionScheduler (Time Manager)
- **Type**: MapComponent
- **Role**: Manages delayed effects via 4 queues
- **Tick**: Checks `currentTick >= triggerTick`, then executes

### 5. SequentialExplosionLogic (Executor)
- **Role**: Applies effects to game world
- **Methods**: `ExecuteExplosionStep()`, `ExecuteHediffApplication()`, `ExecuteGameConditionApplication()`, `ExecuteLetterApplication()`, `ExecuteVaporization()`

## Execution Flow

### Immediate (countdown = 0)
```
Projectile impact → Helper.Process() → Logic.Execute() → [BOOM!]
```

### Delayed (countdown > 0)
```
Projectile impact → Helper.Process() → Scheduler.Queue()
    ↓
[Wait N ticks...]
    ↓
Scheduler.Tick() → currentTick >= triggerTick? → Logic.Execute() → [BOOM!]
```

## Scheduler Stop Mechanism

### Three Stop Points
1. **Early Return**: If all queues empty, returns in <1µs (zero CPU impact)
2. **Item Removal**: Effects removed immediately after execution
3. **Map Destruction**: Automatic cleanup on map unload

### State Machine
```
CREATED → ACTIVE (has items) → IDLE (empty, early return) → DESTROYED (GC)
           ↑________↓ (execute + remove)
```

**Performance**: ~0.001ms/tick when idle, negligible impact

## Persistence (Save/Load)

### Saved Data
- `triggerTick`, `stepIndex`, `center`, `instigator`, `weapon`, `projectileDef`

### Post-Load Resolution
```csharp
projectileDef.GetModExtension() → extension.compositeExplosions[stepIndex]
```

## Project Structure

### Common (shared logic)
All core classes: ModExtension, Helper, Scheduler, Logic, CompTriggerSwap, Applications

### NotCE/CE (wrappers)
`Projectile_SequentialExplosive` - Minimal wrapper calling Helper

## Configuration Example

```xml
<modExtensions>
  <li Class="ProjectManhattan.ModExtension_SequentialExplosions">
    <compositeExplosions>
      <li>
        <radius>10</radius>
        <countdown>0</countdown>      <!-- Immediate -->
      </li>
      <li>
        <radius>20</radius>
        <countdown>60</countdown>     <!-- 1 sec delay -->
      </li>
    </compositeExplosions>
    <hediffApplications>
      <li>
        <hediffDef>RadiationBurn</hediffDef>
        <radius>30</radius>
        <countdown>120</countdown>    <!-- 2 sec delay -->
      </li>
    </hediffApplications>
  </li>
</modExtensions>
```

## Timeline Example

```
T=0:   Impact + Explosion(countdown=0) [BOOM!]
       Queue: Explosion(T+60), Hediff(T+120)

T=60:  [BOOM!] Second explosion
       Queue: Hediff(T+120)

T=120: Apply radiation hediff
       Queue: [] ← Empty

T=121: Scheduler idle (early return) ✅
```

## Key Concepts

- **countdown**: Delay in ticks (60 ticks = 1 second)
- **triggerTick**: Absolute tick when effect should fire
- **stepIndex**: Identifies which effect in configuration array
- **Early return**: Optimization preventing CPU usage when idle

## Design Patterns

- **Strategy**: ModExtension (config) + Logic (execution)
- **Command**: QueuedExplosion encapsulates operation + data
- **Facade**: Helper simplifies complex subsystem
- **Static Factory**: Scheduler.GetOrCreate(map)

## Thread Safety

Not thread-safe (intentional) - all operations in main game thread, consistent with RimWorld architecture.

---

**Project Manhattan - Sequential Explosions with CE Support**
