# Sequential Explosions - Visual Diagrams

## System Architecture

```
┌─────────────────────────────────────┐
│       CONFIGURATION (XML)           │
│  ModExtension_SequentialExplosions  │
│  - compositeExplosions[]            │
│  - hediffApplications[]             │
│  - gameConditionApplications[]      │
│  - letterApplications[]             │
└────────────┬────────────────────────┘
             │
             ↓ (read by)
┌─────────────────────────────────────┐
│          TRIGGERS                   │
│  ┌─────────────────────────────┐    │
│  │ Projectile_Sequential       │    │
│  │ Explosive (NotCE/CE)        │    │
│  └──────────────┬──────────────┘    │
│                 │                   │
│  ┌──────────────┴──────────────┐    │
│  │ CompTriggerSwap (Building)  │    │
│  │ - Health / Temperature      │    │
│  └──────────────┬──────────────┘    │
└─────────────────┼───────────────────┘
                  │ (calls)
                  ↓
┌─────────────────────────────────────┐
│      ORCHESTRATION (Helper)         │
│  ProcessSequentialExplosions()      │
│                                     │
│     countdown = 0 ?                 │
│     ├─ YES → Execute (immediate)    │
│     └─ NO  → Queue (delayed)        │
└────────┬────────────────────┬───────┘
         │                    │
    [Immediate]          [Delayed]
         │                    │
         ↓                    ↓
┌──────────────────┐  ┌──────────────────┐
│ EXECUTION        │  │ SCHEDULING       │
│ (Logic)          │  │ (Scheduler)      │
│                  │  │                  │
│ Execute...()     │  │ Queue...()       │
│   ↓              │  │   ↓              │
│ [Apply effect]   │  │ [Wait...]        │
│   ↓              │  │   ↓              │
│ [BOOM!/Hediff/   │  │ MapComponentTick │
│  Letter/Cond]    │  │   ↓              │
└──────────────────┘  │ currentTick >=?  │
                      │   ↓              │
                      │ Execute...()     │
                      └────┬─────────────┘
                           ↓
                      [Apply effect]
```

## Execution Flow: Immediate vs Delayed

### Countdown = 0 (Immediate)
```
         START
           │
           ↓
┌───────────────────────┐
│ Projectile impacts    │
│ Explode() / Impact()  │
└──────────┬────────────┘
           │
           ↓
┌───────────────────────┐
│ Helper.Process()      │
│ countdown = 0 ?       │
└──────────┬────────────┘
           │ YES
           ↓
┌───────────────────────┐
│ Logic.Execute()       │
└──────────┬────────────┘
           │
           ↓
      [BOOM!] T=0
```

### Countdown > 0 (Delayed)
```
         START
           │
           ↓
┌───────────────────────┐
│ Projectile impacts    │
│ (T=0)                 │
└──────────┬────────────┘
           │
           ↓
┌───────────────────────┐
│ Helper.Process()      │
│ countdown = 300 ?     │
└──────────┬────────────┘
           │ YES
           ↓
┌───────────────────────┐
│ Scheduler.Queue()     │
│ triggerTick = T+300   │
└──────────┬────────────┘
           │
           ↓
    ┌──────────────┐
    │ [Waiting...] │
    │  T+1         │
    │  T+2         │
    │  ...         │
    │  T+299       │
    └──────┬───────┘
           │
           ↓ T+300
┌───────────────────────┐
│ Scheduler.Tick()      │
│ currentTick >= 300?   │
└──────────┬────────────┘
           │ YES
           ↓
┌───────────────────────┐
│ Logic.Execute()       │
└──────────┬────────────┘
           │
           ↓
      [BOOM!] T=300
```

## Scheduler State Machine

```
┌──────────────┐
│   CREATED    │
│  (empty)     │
└──────┬───────┘
       │ Effect queued
       ↓
┌──────────────┐
│   ACTIVE     │◄─────┐
│ (has items)  │      │
│              │      │ More effects
│ Tick() loops │      │ queued
└──────┬───────┘      │
       │ Execute      │
       │ RemoveAt(i) ─┘
       │
       │ Last item removed
       ↓
┌──────────────┐
│    IDLE      │◄─────┐
│  (empty)     │      │
│              │      │ Stay idle
│ Early return │      │ (no effects)
│  < 1µs/tick  │──────┘
└──────┬───────┘
       │ Effect queued
       │ (restart cycle)
       └──────┐
       │      │
       │ Map destroyed
       ↓
┌──────────────┐
│  DESTROYED   │
│  (GC cleanup)│
└──────────────┘
```

## Timeline Example: Nuclear Missile

```
T=0   ─────► Primary Explosion [BOOM!]
              (countdown=0)
              │
              ├─ Queue: Fireball(T+60)
              ├─ Queue: Letter(T+60)
              ├─ Queue: Radiation(T+120)
              ├─ Queue: Shockwave(T+180)
              └─ Queue: Fallout(T+240)

T=60  ─────► Fireball Explosion [BOOM!]
              Letter: "Nuclear Detonation"
              │
              └─ Queue: Radiation(T+120), Shockwave(T+180), Fallout(T+240)

T=120 ─────► Radiation Hediff Applied
              (All pawns in radius)
              │
              └─ Queue: Shockwave(T+180), Fallout(T+240)

T=180 ─────► Shockwave Explosion [BOOM!]
              │
              └─ Queue: Fallout(T+240)

T=240 ─────► Fallout Game Condition
              (Duration: 30 days)
              │
              └─ Queue: [] ← EMPTY

T=241 ─────► Scheduler IDLE
              (Early return, zero CPU)
```

## Class Interaction: Delayed Explosion

```
Projectile   Helper      Scheduler   [Time]     Logic      Map
    │            │            │          │          │         │
    │─Impact()──→│            │          │          │         │
    │            │            │          │          │         │
    │            ├─Process()─→│          │          │         │
    │            │            │          │          │         │
    │            │            ├─Queue()──→          │         │
    │            │            │ (+300)   │          │         │
    │            │            │          │          │         │
    X            │            │  [Wait]  │          │         │
                 │            │  T+1..   │          │         │
                 │            │  T+299   │          │         │
                 │            │          │          │         │
                 │            │  [T+300] │          │         │
                 │            │          │          │         │
                 │            ├─Tick()───→          │         │
                 │            │ Check    │          │         │
                 │            │ trigger  │          │         │
                 │            │          │          │         │
                 │            │          ├─Execute()────────→ │
                 │            │          │          │         │
                 │            │          │          │  [BOOM!]│
                 │            │          │          │         │
```

## Scheduler Stop Points

```
┌────────────────────────────────────────┐
│ STOP POINT 1: Early Return             │
│                                        │
│ MapComponentTick()                     │
│   if (all queues empty)                │
│     return; ← Zero CPU                 │
│                                        │
│ Cost: ~4 int comparisons (< 1µs)       │
└────────────────────────────────────────┘

┌────────────────────────────────────────┐
│ STOP POINT 2: Item Removal             │
│                                        │
│ foreach (queued in queue)              │
│   if (ready)                           │
│     Execute()                          │
│     RemoveAt(i) ← Item removed         │
│                                        │
│ Last item → Queue empty                │
│ Next tick → Stop Point 1               │
└────────────────────────────────────────┘

┌────────────────────────────────────────┐
│ STOP POINT 3: Map Destruction          │
│                                        │
│ MapRemoved()                           │
│   → MapComponent destroyed             │
│   → All queues GC'd                    │
│   → Complete cleanup                   │
└────────────────────────────────────────┘
```

## Save/Load Flow

```
SAVE:
┌─────────────────┐
│ QueuedExplosion │
│ - triggerTick   │✅ Saved
│ - stepIndex     │✅ Saved
│ - projectileDef │✅ Saved (DefRef)
│ - center        │✅ Saved
│ - instigator    │✅ Saved (ThingRef)
│ - step          │❌ NOT saved
└─────────────────┘

LOAD:
┌──────────────────────────────────┐
│ TryResolve()                     │
│   projectileDef                  │
│     ↓                            │
│   .GetModExtension()             │
│     ↓                            │
│   .compositeExplosions[stepIndex]│
│     ↓                            │
│   step ← Recreated!              │
└──────────────────────────────────┘
```

## Code Distribution

```
ProjectManhattan.Common/
├── ModExtension_SequentialExplosions.cs  ← Configuration
├── SequentialExplosionHelper.cs          ← Orchestrator
├── SequentialExplosionScheduler.cs       ← Time manager
├── SequentialExplosionLogic.cs           ← Executor
├── CompTriggerSwap.cs                    ← Building trigger
└── Applications/
    ├── ExplosionApplication.cs
    ├── HediffApplication.cs
    ├── GameConditionApplication.cs
    ├── LetterApplication.cs
    └── VaporizationApplication.cs

ProjectManhattan.NotCE/
└── Projectile_SequentialExplosive.cs     ← Vanilla wrapper

ProjectManhattan.CE/
└── Projectile_SequentialExplosive.cs     ← CE wrapper
```

---

**Project Manhattan - Sequential Explosions System**
