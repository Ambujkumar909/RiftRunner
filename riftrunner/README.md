# RiftRunner

> *Two worlds. One run. Don't blink.*

A web-playable, HTML5 Canvas **endless runner** with a twist: hold the **Rift** to phase between two
parallel dimensions — **LUMEN** (bright chrome city) and **UMBRA** (neon-noir glitch city). A wall in
one world is a gap in the other. Each world has its own hazards and shards; chaining well-timed
"phase-dodges" builds a combo multiplier.

Zero build step, zero dependencies, zero network calls. The whole game is vanilla JS + Canvas, and the
audio is synthesized live with WebAudio (no asset files at all).

---

## Run it

It's a fully static site — no build, no npm, no bundler.

**Option A — open the file**
Just open `index.html` in a modern browser. Works for play; note the WebAudio caveat below.

**Option B — local server (recommended)**
Some browsers restrict things (and some `localStorage`/module behavior) under the `file://` protocol.
Serving over HTTP avoids all of that:

```bash
# from the riftrunner/ folder
python -m http.server 8000
# then visit:
#   http://localhost:8000/index.html   ← the game
#   http://localhost:8000/landing.html ← the marketing page
```

(Any static server works — `npx serve`, VS Code Live Server, etc.)

**WebAudio note:** browsers require a **user gesture** before audio can start. `audio.js` creates its
`AudioContext` lazily on the first run-start / first key or pointer press — so the first interaction is
silent by design, and sound kicks in once you start playing. This is expected, not a bug.

---

## Controls

| Action | Keyboard | Touch |
|---|---|---|
| Switch lane | ← → / A D | Swipe left / right |
| Jump | ↑ / W | Swipe up |
| Slide | ↓ / S | Swipe down |
| **RIFT (phase)** | **Hold Space** | **Touch-and-hold** |
| Start / Retry | Enter | Tap |
| Pause | P | — |

Hold the Rift to phase into UMBRA — solid hazards there become ghosts you run through. But UMBRA drains
your Rift-energy meter (~1.8 s from full); run it dry and you're locked out for ~0.7 s.

---

## Architecture

The codebase is a **spine + plug-in modules** design. `core.js` is fully playable on its own; every
other module is optional and enhances the game through documented extension points, degrading
gracefully (and silently) if absent. That's why `index.html` loads each module with an `onerror`
warning rather than failing.

```
index.html ──loads──► js/core.js        (the spine: REQUIRED, self-sufficient)
                      js/meta.js         persistence override, daily challenge, local leaderboard
                      js/audio.js        live-synthesized synthwave bed + SFX (WebAudio)
                      js/powerups.js     shield / magnet / score×2 / jetpack pickups
                      js/cosmetics.js    skin/trail/board catalog + ownership + crate odds
                      js/shop.js         crate-open + cosmetics UI (reads cosmetics.js)
                      js/settings.js     volume / colorblind / sensitivity UI (writes RR.config)
```

### The spine — `core.js`
Owns everything needed to play: game state, the fixed-timestep-ish `requestAnimationFrame` loop,
input (keyboard + touch), the perspective projection, the **Rift / charge / combo** systems,
obstacle & shard spawning (with a guaranteed safe path), collision, scoring, particles, rendering,
and the HUD. It exposes a single global, **`window.RR`**, and includes a built-in `localStorage`
fallback so best-score and banked shards persist even with no other module present.

### The extension contract
Every module attaches to `window.RR`. The full contract lives in the header comment of `core.js`;
here's the summary:

**Event bus** — subscribe/emit, fire-and-forget, handler errors are swallowed:
```js
const off = RR.on('dodge', ({combo, multiplier}) => { /* ... */ });  // returns an unsubscribe fn
RR.emit('shard', { dim, value, total });
```
Core events: `ready`, `start`, `rift({dim})`, `dodge({combo,multiplier})`, `shard({dim,value,total})`,
`jump` / `slide` / `lane({lane})`, `powerup({type})`, `crash({score})`,
`gameover({score,best,shards})`, and `tick({dt,state})` every frame.

**Per-frame hooks** — push your function onto an array:
```js
RR.updateHooks.push((dt, state) => { /* simulate */ });
RR.renderHooks.push((g, state, cam) => { /* draw AFTER core, before HUD */ });
//   g   = CanvasRenderingContext2D
//   cam = { proj(z)->{scale,y}, laneX(lane,scale)->x, palette }
```

**Cosmetics** — the renderer reads these live and mutable; set them to recolor the runner:
```js
RR.cosmetics = { playerColor, trailColor, boardColor };   // null = use the world's palette default
```

**Config** — core reads these live; UI modules write them:
```js
RR.config = { colorblind:false, masterVolume:0.8, startSpeed:9, sens:1 };
```

**State flags** — set these on `RR.state` and core honors them (this is how `powerups.js` works):
```js
state.shield     // bool   — absorbs one crash, then clears
state.magnet     // bool   — auto-collects active-dim shards in any lane
state.scoreMult  // number — extra score multiplier (default 1)
state.jetpack    // number — seconds of auto-fly (ignores obstacles)
```

**Persistence override** — provide `RR.meta` and core prefers it over its localStorage fallback:
```js
RR.meta = { getBest()->n, setBest(n), addShards(n), getBankShards()->n };  // meta.js does this
```

**Design rules every module follows:** never throw (wrap `localStorage`/`Date` in try/catch, fall back
to in-memory state), no external files or network, vanilla JS in a single IIFE, and guard against the
core being missing or older.

---

## File / folder layout

```
riftrunner/
├── index.html        # the game shell: canvas, menu/game-over overlays, module <script> tags, wiring
├── landing.html      # standalone marketing landing page (self-contained, links to index.html)
├── GDD.md            # Game Design Document
├── README.md         # you are here
└── js/
    ├── core.js       # the spine — fully playable alone; defines window.RR + the extension contract
    ├── meta.js       # persistence override, daily challenge, local top-10 leaderboard
    ├── audio.js      # WebAudio synthwave music bed + SFX, all synthesized (no files)
    ├── powerups.js   # shield / magnet / score×2 / jetpack pickups (own array + state flags)
    ├── cosmetics.js  # cosmetic catalog (skins/trails/boards), ownership, transparent crate odds
    └── shop.js       # crate-open + cosmetics shop UI            (referenced; may be added)
    └── settings.js   # settings UI → writes RR.config            (referenced; may be added)
```

> Note: `index.html` references `shop.js` and `settings.js`; if they are not present, the game still
> runs and the corresponding buttons show a "loading…" fallback (graceful degradation by design).

---

## Next steps / Unity port

The web build is a **vertical slice to validate the fun** — specifically, that the
flip-between-worlds-to-dodge decision is enjoyable and readable. The planned path forward:

1. **Polish on web** — juice, a tutorialized first run, full daily-challenge content, runner roster
   with passives, ghost rivals, and a balance pass.
2. **Unity 3D port** — rebuild the validated systems in Unity with a **stylized low-poly + neon/bloom**
   look. The mechanic constants (Rift drain ~0.55/s, regen ~0.38/s, lockout 0.7 s, combo window 2.4 s,
   combo step +0.08×, speed ramp +0.45/s) port over **1:1** — they're the tuned heart of the game.
3. **Soft launch → global launch** — analytics, store/IAP, opt-in rewarded video, save sync, live
   seasons.

The spine/module split maps cleanly onto a component architecture for the port: the **event bus**
becomes C# events/messages, **update/render hooks** become `MonoBehaviour` components, and
**`RR.config` / `RR.cosmetics` / `RR.state`** become ScriptableObjects / a game-state service.

**Monetization stays ethical at every stage:** cosmetic-only, earned currency, odds shown, no
real-money loot boxes, no pay-to-win. See `GDD.md` §8 for the full rationale (it's also a legal and
brand safeguard for a genre with a young audience). 
