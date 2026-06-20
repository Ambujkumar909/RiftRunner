# RiftRunner — Animation System Spec (ANIMATIONS.md)

This document is the authoritative spec for the RiftRunner player animation system.
It covers the **complete Subway-Surfers action set** plus RiftRunner's **Rift-phase**
additions, and it defines the exact `AnimatorController` parameter contract that
`Assets/RiftRunner/Player/PlayerAnimator.cs` reads/writes.

`PlayerAnimator` is a pure **view**: it never affects gameplay, never publishes
events, and is a silent no-op when no `Animator` is assigned. It is driven only by
the real Core event bus (`GameEvents.cs`) and read-only service queries
(`IPlayerService`, `IWorldService`, `IDimensionService`).

---

## 1. Full action inventory

### Subway-Surfers parity actions

| # | Action | Notes |
|---|--------|-------|
| 1 | **Idle** | Standing pose in menu / pre-run. |
| 2 | **Menu pose** | Cosmetic-friendly idle/show-off used on the character-select screen. |
| 3 | **Run** (locomotion) | Continuous loop, blends faster as world speed climbs. |
| 4 | **Run start** | Short burst transition into the run loop at the start of a run. |
| 5 | **Jump (up)** | Launch into the air. |
| 6 | **Land** | Touch-down recovery when returning to the ground. |
| 7 | **Roll / Duck / Slide** | Crouch-slide under high barriers. |
| 8 | **Lane dodge — left** | Side-step strafe to the left lane. |
| 9 | **Lane dodge — right** | Side-step strafe to the right lane. |
| 10 | **Stumble / near-miss recovery** | Brief trip-and-recover; also used for shield-absorbed hits. |
| 11 | **Crash — hit barrier (faceplant)** | Fatal trip into a low/high/full barrier. |
| 12 | **Crash — hit train** | Fatal impact with a static/moving train. |
| 13 | **Crash — fall** | Fatal fall (off ramp / gap). |
| 14 | **Hoverboard ride** | Board-equipped locomotion variant. *(future — see §4)* |
| 15 | **Hoverboard break** | Board shatter when it absorbs a crash. *(future — see §4)* |
| 16 | **Hoverboard jump trick** | Flip/grab on a board jump. *(future — see §4)* |
| 17 | **Jetpack fly pose** | Elevated flight pose while the jetpack drains. |
| 18 | **Super-sneaker high jump** | Exaggerated tall jump. *(reuses Jump trigger; see §4)* |
| 19 | **Coin / shard magnet** | VFX only — no body pose change (Magnet bool gates a VFX layer). |
| 20 | **2× score multiplier** | VFX only — no dedicated body pose. |
| 21 | **Guard + dog catch (game-over capture)** | Capture cutscene at run end. *(future — see §4)* |
| 22 | **Celebrate / win pose** | Victory flourish (also reused as the optional phase-flip flourish). |

### RiftRunner additions (Rift-phase)

| # | Action | Notes |
|---|--------|-------|
| 23 | **Phase-out → Umbra (ghosted)** | Translucent/ghosted state while in the Shadow dimension. |
| 24 | **Phase-in → Lumen** | Return to the solid bright-world pose. |
| 25 | **Ghosted/translucent run** | Same locomotion, driven through the `Phased` bool (a material/VFX layer dims the mesh). |
| 26 | **Rift-depleted snap-back** | Forced snap to Lumen when the rift meter empties. *(future dedicated cue — see §4)* |

---

## 2. State → parameter → driver → Mixamo clip mapping

All parameter names match `PlayerAnimator.cs` exactly. Drivers are **real** Core
events (`RiftRunner.Core`, see `GameEvents.cs`) or **real** service members
(`Services.cs`). VFX-only rows mean the bool gates a particle/material layer, not a
new body clip.

| Animation state | Animator parameter | Type | Driven by (event / service value) | Mixamo clip to download |
|---|---|---|---|---|
| Idle / Menu pose | `Speed` ≈ 0 | float | `IWorldService.Speed` (0 in menus) | **Idle** |
| Run loop | `Speed` (blend) | float | `IWorldService.Speed` (damped) | **Running** (in-place) |
| Run start | `RunStart` | trigger | `RunStartedEvent` | **Fast Run** / **Start Running** |
| Jump | `Jump` | trigger | `JumpedEvent` | **Jumping** (in-place) |
| Land | `Land` | trigger | air→ground edge of `IPlayerService.IsAirborne` | **Hard Landing** / **Landing** |
| Slide / roll / duck | `Sliding` | bool | `IPlayerService.IsSliding` each frame (+ `SlidEvent` for instant engage) | **Running Slide** / **Sliding** |
| Dodge left | `DodgeLeft` | trigger | `LaneChangedEvent` where `Lane < lastLane` | **Left Strafe** / **Left Strafe Walking** |
| Dodge right | `DodgeRight` | trigger | `LaneChangedEvent` where `Lane > lastLane` | **Right Strafe** / **Right Strafe Walking** |
| Stumble / near-miss | `Stumble` | trigger | `CrashedEvent` with `Absorbed == true` | **Stumble Backwards** |
| Crash (fatal) | `Crash` + `Dead` | trigger + bool | `CrashedEvent` with `Absorbed == false` | **Falling Back Death** / **Stunned** / **Hit Reaction** |
| Death hold | `Dead` | bool | `CrashedEvent(!Absorbed)` and `GameOverEvent` | (final pose of the crash clip) |
| Jetpack fly | `Jetpack` | bool | `PowerupGrantedEvent`/`PowerupExpiredEvent` (`PowerupType.Jetpack`) | **Flying** / **Hovering** |
| Shield active | `Shield` | bool | `PowerupGrantedEvent`/`PowerupExpiredEvent` (`PowerupType.Shield`) | VFX layer (no clip) |
| Magnet active | `Magnet` | bool | `PowerupGrantedEvent`/`PowerupExpiredEvent` (`PowerupType.Magnet`) | VFX layer (no clip) |
| Score 2× / RiftSurge | *(none)* | — | `PowerupType.ScoreMultiplier` / `RiftSurge` (VFX only) | VFX layer (no clip) |
| Grounded gate | `Grounded` | bool | `!IPlayerService.IsAirborne` each frame | (controls jump/land transitions) |
| Phased / ghosted (Umbra) | `Phased` | bool | `DimensionChangedEvent.To == Dimension.Umbra` | material/VFX layer over **Running** |
| Phase-flip flourish (opt.) | `Celebrate` | trigger | `DimensionChangedEvent` (when `flipOnDimensionChange`) | **Cheering** (short) |
| Rift charge level | `Charge` | float | `IDimensionService.Charge01` (damped) | VFX/meter hook (no body clip) |
| Celebrate / win | `Celebrate` | trigger | *(future win event)* / phase-flip option | **Victory** / **Cheering** |

**Full parameter contract (the AnimatorController MUST declare exactly these):**

- Floats: `Speed`, `Charge`
- Bools: `Grounded`, `Sliding`, `Phased`, `Jetpack`, `Shield`, `Magnet`, `Dead`
- Triggers: `Jump`, `Land`, `DodgeLeft`, `DodgeRight`, `Stumble`, `Crash`, `Celebrate`, `RunStart`

---

## 3. AnimatorController layout

```
Layer 0 — Base Locomotion (weight 1)
  └─ Blend Tree "Locomotion" (1D, parameter: Speed)
        0.0 → Idle
        0.2 → Run start blend-in
        1.0 → Running (full sprint loop)
     Transitions OUT (interrupt source = Locomotion):
        RunStart  trigger → (re-enter / RunStart flourish)
        Jump      trigger → Jump  (guarded by Grounded == true)
        DodgeLeft trigger → DodgeLeft  (additive feel; returns to Locomotion)
        DodgeRight trigger→ DodgeRight (returns to Locomotion)
        Stumble   trigger → Stumble (returns to Locomotion)
        Crash     trigger → Crash   (terminal; holds while Dead == true)

  One-shot states (auto-return to Locomotion on clip end):
        Jump → (on land) Land → Locomotion   [Land trigger fired by air→ground edge]
        DodgeLeft, DodgeRight, Stumble, RunStart, Celebrate

  Bool-driven sub-states:
        Sliding == true  → Slide pose (overrides locomotion lower body)
        Jetpack == true  → Fly pose (elevated, replaces locomotion)
        Dead    == true  → Death hold (no exit until RunStarted clears it)

Layer 1 — Rift / Powerup VFX overlay (additive or avatar-masked, weight as needed)
        Phased  bool → translucent/ghosted material + rift trail VFX
        Shield  bool → shield bubble VFX
        Magnet  bool → magnet aura VFX
        Charge  float→ rift-meter glow intensity
        (These never block locomotion; they layer on top.)
```

**Grounded / Sliding** are written every frame from `IPlayerService`, so transition
conditions can rely on them being current. **Speed** and **Charge** are written with
`SetFloat(..., dampTime, deltaTime)` for smooth blends.

### One shared avatar — the scaling trick

- Download every Mixamo clip with the **"In Place"** option checked (root motion off,
  so our logical/script-driven movement stays authoritative — the world scrolls, the
  player is fixed; see CONTRACT §7).
- Use a **single shared Humanoid rig/avatar**. Because all clips retarget onto the
  Humanoid avatar, **one AnimatorController is reused by all 14 runners** — runners
  differ only by mesh/material (cosmetics), not by controller. Assign the same
  controller + avatar to every runner prefab; `PlayerAnimator` just needs its
  `animator` field pointed at that `Animator`.

---

## 4. What still needs CODE later (no event exists yet)

These actions are intentionally **not** wired by `PlayerAnimator` today because there
is no real event/service value to drive them. They are honest future work — each needs
a new event in `GameEvents.cs` (or a new service member) before the view can react.
`PlayerAnimator` must not invent event types, so these stay parked:

- **Guard + dog capture sequence** — the Subway-Surfers game-over cutscene. Needs a
  dedicated `CaptureEvent` (or a `GameOverEvent` carrying a "caught" reason). Today a
  fatal `CrashedEvent` → `Crash` + `Dead` covers the failure, but not the cutscene.
- **Hoverboard as an entity** — ride / break / jump-trick (#14–16). Needs a board
  entity + a `BoardEquippedEvent` / `BoardBrokeEvent`. There is no board event in Core
  yet, so no `Board*` parameters are in the contract.
- **Super-sneaker high jump (#18)** — currently reuses the `Jump` trigger. A distinct
  pose needs the jump source/height surfaced (e.g. a `JumpedEvent` carrying height, or
  a `SuperJumpEvent`).
- **Crash variant discrimination** — `CrashedEvent.Kind` (`ObstacleKind`) is available
  and could later branch the single `Crash` trigger into faceplant vs. train vs. fall
  sub-states. The view collapses them to one `Crash` today for simplicity.
- **Rift-depleted snap-back cue (#26)** — `RiftDepletedEvent` exists in Core but is not
  yet consumed here; `Phased` already flips off via the follow-up
  `DimensionChangedEvent(Lumen)`. A dedicated snap-back flourish could subscribe to
  `RiftDepletedEvent` later (a one-line addition) without changing the contract.
- **Dedicated win/celebrate event** — `Celebrate` is in the contract but only fired by
  the optional phase-flip flourish today. A real `RunWonEvent` would drive the victory
  pose properly.
