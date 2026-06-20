# RIFTRUNNER

**Two worlds. One run. Don't blink.**

An endless runner whose signature is **the Rift**: hold to phase between two parallel
dimensions — **Lumen** (bright chrome city) and **Umbra** (neon-noir shadow city) — to
slip past hazards that exist in only one world. It keeps Subway Surfers' instant muscle
memory (3 lanes, jump, slide) and adds a *decision layer* on top of pure reflex.

This repo contains two things:

## 1. `riftrunner/` — Web prototype (playable now)
A complete, self-contained HTML5/Canvas build used to validate that the Rift hook is fun.
Open `riftrunner/riftrunner.standalone.html` in any browser (no server needed), or serve the
folder and open `index.html`. Modular JS: `core.js` spine + `audio / meta / powerups /
cosmetics / shop / settings` modules plugged in via an event bus. See `riftrunner/README.md`.

## 2. `RiftRunnerUnity/` — Unity port (the real game)
A **modular monolith** in C# (Unity 2022 LTS target). Boundaries are enforced by
namespaces + interfaces + a typed event bus, all defined in `Assets/RiftRunner/Core`.
Modules communicate only through `Core` interfaces and the bus — never directly.

| Module | Responsibility |
|---|---|
| **Core** | Event bus, service registry, interfaces, configs, collision rules, state machine, composition root (`GameBootstrap`) |
| **Player** | Lanes / jump / slide, input (touch + keyboard), animation driver |
| **World** | Track streaming, trains & obstacles, shards, powerups, difficulty, pooling |
| **Dimensions** | The Rift — charge/drain/lockout, dimension switching, visual flip |
| **Progression** | Score / combo, currency, daily challenges, leaderboard, save, audio |
| **Economy** | Ethical cosmetic crate (earned shards, odds shown), 14-character roster with fair Rift passives |
| **UI** | HUD, menu, game-over, shop (uGUI) |

**Architecture rules** are documented in `RiftRunnerUnity/CONTRACT.md`. Character roster +
art pipeline in `CHARACTERS.md`. Full animation/Mixamo mapping in `ANIMATIONS.md`. Design &
roadmap in `riftrunner/GDD.md`.

### Running the Unity project
1. Open `RiftRunnerUnity/` in Unity 2022 LTS (it generates `Library/` + `.meta` files on import).
2. Create the config assets (Assets ▸ Create ▸ RiftRunner ▸ Game/Rift/Difficulty Config) and assign them to `GameBootstrap`.
3. Build the scene per the setup notes in `CONTRACT.md` / each module's installer (one `GameBootstrap` + one installer per module + a Canvas).

### Validation
The entire C# codebase is type-checked headless against a UnityEngine shim (0 errors).
The web prototype is smoke-tested headless (boot + 400 frames + all module APIs).

## Monetization stance (deliberate)
Cosmetic-only crates, **earned currency only, odds always shown, no real-money loot boxes.**
This protects a young audience and avoids loot-box regulation (BE/NL/EU). Characters carry
small *fair sidegrade* passives unlocked by play — never sold for power.

---
*Prototype → Unity port → soft launch → global. The Rift is the wedge; meta + shareability win the war.*
