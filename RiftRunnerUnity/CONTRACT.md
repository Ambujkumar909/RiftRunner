# RiftRunner — Module Contract (READ FIRST)

This is a **Unity 2022+ modular monolith** in C#. The `Core` module is already written
(`Assets/RiftRunner/Core/`). It defines the shared vocabulary, the event bus, the
service registry, the configs, the collision rules, and the composition root.
**Every other module plugs into Core and into each other ONLY through interfaces +
the event bus.** Follow this contract exactly or the project will not compile.

## Golden rules

1. **Single assembly.** Do NOT create `.asmdef` files. Everything lives in the default
   `Assembly-CSharp`. Modular boundaries are enforced by namespaces + folders + interfaces.
2. **Namespaces.** Use your module's namespace (e.g. `RiftRunner.Player`). Reference Core
   with `using RiftRunner.Core;`.
3. **Each module ships ONE installer** deriving from `RiftRunner.Core.ModuleInstaller`.
   In `InstallServices(ServiceRegistry registry, IEventBus bus)` you `new` your services
   and `registry.Register<IYourInterface>(impl)`. Installers run at execution order `-100`,
   after `GameBootstrap` (which is `-1000`) has created the registry and registered the
   three config assets.
4. **NEVER resolve another module's service inside a constructor or `Awake`/`InstallServices`**
   (install order between modules is unspecified). Resolve cross-module deps **lazily** on
   first use via `Game.Get<IFoo>()`. Resolving the **config ScriptableObjects**
   (`GameConfig`, `RiftConfig`, `DifficultyConfig`) in `InstallServices` IS safe — bootstrap
   registered them first. Get them with `registry.Get<GameConfig>()` etc.
5. **Notifications go through the bus** (`Game.Bus.Publish(new XEvent(...))` /
   `Subscribe`/`Unsubscribe`). Queries go through interfaces (`Game.Get<IPlayerService>()`).
6. **Collision logic MUST route through `CollisionRules`** (`IsSolid`, `IsAvoided`). Never
   re-implement "is it solid / did I dodge it".
7. **No Unity physics dependency for gameplay.** Movement and collision are **logical**:
   the world moves entities toward the player along `-Z`; when an entity crosses the player
   plane (`z ≈ 0`) you evaluate lane + `CollisionRules`. Colliders/Rigidbodies are optional
   (visual only). This keeps it deterministic and compile-simple.
8. Target **C# 9 / Unity 2022 LTS**, `UnityEngine`. UI uses **`UnityEngine.UI` (uGUI)** only
   — do NOT depend on TextMeshPro.
9. Write complete, compile-ready code. It will be compiled in the Editor later; there is no
   compiler here, so be meticulous about signatures matching `Core/Interfaces/Services.cs`.

## Core API you build against (already implemented)

- Enums: `Dimension{Lumen,Umbra}`, `Lane{Left=0,Center=1,Right=2}`, `ObstacleKind`,
  `SwipeDirection`, `GameStateId`, `PowerupType`, `Rarity`, `CosmeticType`, `ChallengeKind`.
- Data: `CosmeticItem`, `CrateOdds`, `DailyChallenge`, `SaveData`, `RunResult`.
- Events (structs, in `RiftRunner.Core`): `RunStartedEvent`, `GameStateChangedEvent`,
  `DimensionChangedEvent(To)`, `RiftDepletedEvent`, `LaneChangedEvent(Lane)`, `JumpedEvent`,
  `SlidEvent`, `ObstacleDodgedEvent(Combo,Multiplier)`, `ShardCollectedEvent(Dim,Value,RunTotal)`,
  `ScoreChangedEvent(Score,Multiplier,Combo)`, `PowerupGrantedEvent(Type,Duration)`,
  `PowerupExpiredEvent(Type)`, `CrashedEvent(Kind,Absorbed)`, `GameOverEvent(Result)`,
  `CrateOpenedEvent(Item,Duplicate,RefundShards)`, `CosmeticEquippedEvent(Item)`.
- `IEventBus Game.Bus`, `ServiceRegistry Game.Services`, `Game.Get<T>()`, `Game.IsReady`.
- `Constants` (LaneWidth, SpawnDistance, DespawnBehind, Sfx* ids, tags, crate consts).
- `CollisionRules.IsSolid(entityDim, currentDim)`, `CollisionRules.IsAvoided(kind, IPlayerService)`.
- Configs: `GameConfig`, `RiftConfig`, `DifficultyConfig` (ScriptableObjects, registered).
- `GameBootstrap.Instance` exposes `StartRun()`, `SetPaused(bool)`, `ReturnToMenu()`,
  `IsPaused`, `State` (`IGameStateMachine`).
- Bootstrap ticks these every frame while Playing, IN THIS ORDER:
  `IDimensionService` → `IWorldService` → `IPlayerService` → `IProgressionService`.
  `IInputService.Tick` is called every frame (even in menus).

## Interfaces and WHO implements them

| Interface | Owner module | Concrete class (use this exact name) |
|---|---|---|
| `IInputService` | Player | `RiftRunner.Player.InputService` (plain C#) |
| `IPlayerService` | Player | `RiftRunner.Player.PlayerController` (MonoBehaviour) |
| `IDimensionService` | Dimensions | `RiftRunner.Dimensions.DimensionService` (plain C#) |
| `IWorldService` | World | `RiftRunner.World.WorldService` (MonoBehaviour) |
| `IProgressionService` | Progression | `RiftRunner.Progression.ProgressionService` (plain C#) |
| `ICurrencyService` | Progression | `RiftRunner.Progression.CurrencyService` (plain C#) |
| `ISaveService` | Progression | `RiftRunner.Progression.SaveService` (plain C#) |
| `IDailyChallengeService` | Progression | `RiftRunner.Progression.DailyChallengeService` (plain C#) |
| `ILeaderboardService` | Progression | `RiftRunner.Progression.LeaderboardService` (plain C#) |
| `IAudioService` | Progression/Audio | `RiftRunner.Audio.AudioService` (MonoBehaviour) |
| `IEconomyService` | Economy | `RiftRunner.Economy.EconomyService` (plain C#) |

UI (`RiftRunner.UI`) implements no Core interface — it only consumes services + events.

## Run-end flow (already wired in Core — do not duplicate)

A non-absorbed `CrashedEvent` makes `GameBootstrap` call, in order:
`progression.BuildResult()` → `save.ApplyRunResult(result)` → `leaderboard.Submit(score)`
→ `daily.EvaluateOnRunEnd(result)` → `save.Save()` → publish `GameOverEvent`.
So: **`SaveService.ApplyRunResult` is the ONLY place that updates BestScore / lifetime
stats / banks run shards.** Currency reads its balance from `SaveData.ShardBank`.

## Folder layout

```
Assets/RiftRunner/
  Core/         (done)
  Player/       agent 1
  World/        agent 2
  Dimensions/   agent 3
  Progression/  agent 4   (+ Audio/ subfolder for AudioService)
  Economy/      agent 5
  UI/           agent 5
```
