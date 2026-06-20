# RiftRunner — Character Roster

The roster is **14 playable runners**. Like cosmetics, runners are **color-driven**
today (a `RunnerInfo` carries `Primary`/`Secondary` neon colors), so the game ships
without bespoke art. Unlike cosmetics, a runner may carry **one** small gameplay
passive. The first runner, **Echo**, is the free default — owned and equipped at start.

## Roster

| # | Name | Rarity | Passive | Magnitude | Flavor |
|---|------|--------|---------|-----------|--------|
| 1 | Echo | Common | RiftRegen | +10% Lumen regen | First through the rift. Always finds the way back. |
| 2 | Sol | Common | LightShardValue | +15% Lumen shards | Chases the bright side of the break. |
| 3 | Vane | Rare | ComboWindow | +0.30s window | Never lets a chain go cold. |
| 4 | Mox | Rare | VoidShardValue | +20% Umbra shards | Trades in shadow and likes the rate. |
| 5 | Cinder | Epic | ShorterLockout | -0.25s lockout | Burns out, snaps back faster. |
| 6 | Halo | Epic | FirstCrashPhased | 1 phase / run | The first stumble simply phases through. |
| 7 | Drift | Legendary | StartCharge | +0.15 start charge | Already humming before the gate drops. |
| 8 | Nyx | Legendary | RiftRegen | +15% Lumen regen | Drinks the dark and refills on the run. |
| 9 | Pip | Common | None | — | No tricks. Just runs, and runs honest. |
| 10 | Juno | Rare | StartCharge | +0.10 start charge | Leaves the line already warm. |
| 11 | Vesta | Rare | LightShardValue | +10% Lumen shards | Hoards the glow others leave behind. |
| 12 | Onyx | Epic | VoidShardValue | +25% Umbra shards | Sees value where the light won't go. |
| 13 | Flux | Epic | ComboWindow | +0.40s window | Strings impossibilities into rhythm. |
| 14 | Zephyr | Legendary | ShorterLockout | -0.35s lockout | Faster than the rift can close on her. |

## Passive semantics

Passives are exposed by `ICharacterService` and folded into gameplay **branch-free**:
each query returns a neutral value (multiplier `1.0`, delta `0`) when the equipped
runner lacks that passive.

- **RiftRegen** — `RegenMultiplier = 1 + magnitude`. DimensionService multiplies Lumen
  regen by this.
- **ShorterLockout** — `LockoutDelta = magnitude` seconds subtracted from the
  post-depletion lockout (clamped at `0`).
- **ComboWindow** — `ComboWindowBonus = magnitude` seconds added to the dodge combo
  window in ProgressionService.
- **VoidShardValue / LightShardValue** — `ShardValueMultiplier(dim) = 1 + magnitude`
  for Umbra (void) / Lumen (light) respectively; `1.0` otherwise. ProgressionService
  scales shard value by this.
- **StartCharge** — `StartChargeBonus = magnitude` added to the starting rift charge on
  `ResetDimension`, clamped to at most `ChargeMax * 1.25`.
- **FirstCrashPhased** — `ConsumeFirstCrashPhase()` returns `true` at most once per run.
  Re-armed at `RunStartedEvent`.

## Fair-sidegrade philosophy

No runner is a strict upgrade over another. Every passive is a **small sidegrade**:
it tilts play toward a style (shadow farming, combo chaining, aggressive phasing,
fast recovery) without raising a raw power ceiling. Magnitudes are deliberately tiny
(10–40%, sub-half-second timing deltas, a single per-run safety net). Rarity drives
shop pricing and roster prestige, **not** passive strength — e.g. Common Echo and
Legendary Nyx share the same RiftRegen passive at comparable magnitude, and Pip
(Common) carries no passive at all as a pure cosmetic-style baseline. Currency is
**earned shards only**; runners are never sold for real money.

## Mixamo art pipeline

Runners are color-driven today; real meshes are assigned per `RunnerDefinition` later.
The planned art pipeline keeps all 14 runners cheap to produce:

1. **Source** — download a free humanoid character plus **run / jump / slide / idle**
   animation clips from [Mixamo](https://www.mixamo.com) (free with an Adobe account),
   exported as FBX with skin.
2. **One shared Humanoid avatar** — configure a single Unity **Humanoid** avatar rig.
   Because all clips retarget onto the Humanoid rig, **all 14 runners reuse the same
   `AnimatorController`** (the run-cycle / jump / slide / idle state machine). New
   runners do not need new animation work.
3. **Scale the roster by recolor + accessory-swap** — distinguish runners with material
   tints driven by `RunnerInfo.Primary` / `Secondary` (exactly the color-driven approach
   used today) plus optional swappable accessory meshes (helmets, packs, trails) parented
   to avatar bones. This is how the roster grows from 8 spec runners to 14 (and beyond)
   without bespoke per-character rigs.
4. **Rift-phase VFX hook** — when the player phases (`DimensionChangedEvent`, Lumen↔Umbra),
   the runner's shader/material swaps to the Umbra look and a phase particle burst plays.
   This VFX layer is **avatar-agnostic** — it keys off the equipped runner's colors and the
   dimension event, so it works identically for every runner and for the first-crash
   "phased" passive (Halo) visual.
5. **Per-runner mesh later** — `RunnerInfo` gains a mesh/prefab reference when real art
   lands; until then the procedural color-driven capsule stands in.
