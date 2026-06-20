# RiftRunner — Game Design Document

> **Tagline:** *Two worlds. One run. Don't blink.*
> **Genre:** Endless runner with a dimension-phase decision layer
> **Platform (now):** HTML5 Canvas, web-playable (desktop + mobile web)
> **Platform (target):** Unity 3D port → iOS / Android
> **Status:** Playable web prototype complete (`index.html` + `js/core.js` + modules)

---

## 1. Vision & Pillars

RiftRunner takes the proven, low-friction loop of the mobile endless runner and adds a single
mechanic that turns pure reflex into a *decision under pressure*: **the Rift**. At any moment the
player can phase between two parallel versions of the same track — **LUMEN** (bright) and **UMBRA**
(shadow). A wall in one world is open air in the other. The skill isn't only *dodging*; it's
*choosing which world to be in* the instant a hazard arrives.

**Design pillars** (every feature must serve at least one):

1. **The flip is the brand.** The instant, readable swap between two distinct visual worlds is the
   one thing players screenshot, describe, and remember. Protect its clarity above all else.
2. **Reflex + read.** Keep the twitch core of the genre, but every spawn should pose a micro-choice
   (stay or phase?). Depth comes from the *decision*, not from more buttons.
3. **Greed creates drama.** Combo multipliers and a finite Rift-energy meter make players push their
   luck. The tension between "score more" and "don't run dry" is the emotional engine.
4. **Fair by construction.** Free, fast, cosmetic-only. Respect the player's time, wallet, and (often
   young) age. No dark patterns.
5. **Built to port.** The web prototype proves the fun cheaply; the architecture and art language are
   chosen so a stylized low-poly 3D version is an upgrade, not a rewrite.

---

## 2. Core Loop

**Moment-to-moment (the run):**

```
spawn appears far ahead  →  read its lane + dimension  →  choose: move lane / jump / slide / RIFT
   →  resolve (dodge, phase-dodge, or collect)  →  combo + score update  →  speed ramps  →  repeat
```

**Session (one play):** Tap Play → run until crash → see Score / Best / Shards + daily-challenge
status → choose **Run Again** or **Spend Shards** (shop) → repeat.

**Meta (day to day):** Earn shards → bank them → open Rift Crates / buy cosmetics → complete the
**daily challenge** → keep the **login streak** → chase the **leaderboard / ghost rivals**.

The web prototype implements the moment-to-moment and session loops fully (`core.js` + `meta.js`);
the meta loop is partially in place (best, banked shards, daily challenge, local top-10) and expands
on the roadmap.

---

## 3. The Rift Mechanic (detailed)

### 3.1 Dimensions

The track exists simultaneously in two dimensions. The player is always in exactly one.

| | **LUMEN** (default) | **UMBRA** (phased) |
|---|---|---|
| Mood | Sun-drenched chrome city | Neon-noir synthwave glitch city |
| Palette | Gold `#ffcf5c`, sky-blue, cyan accents | Magenta `#ff36c8`, violet `#7a3cff`, cyan `#7cf7ff` |
| Shard | **Light shard** (gold) | **Void shard** (cyan) |
| Player state | Default | Glow ring around Echo signals "phased" |

A hazard or shard belongs to **one** dimension. While you are in its dimension it is **solid/real**;
while you are in the other dimension it renders **ghosted** (low alpha) and you pass straight through.

### 3.2 Charge / drain (the Rift-energy meter)

Phasing is a held action gated by a finite meter (`state.charge`, range `0..1`, starts full).

- **Hold Rift** (Space / touch-hold) → phase to **UMBRA**. While in Umbra, charge **drains at ~0.55/s**
  (roughly **1.8 s** of continuous phasing from full).
- **Release** → snap back to **LUMEN**. While in Lumen, charge **regenerates at ~0.38/s**
  (roughly **2.6 s** to refill from empty).
- **Run dry:** if charge hits 0 while phased, you are force-returned to Lumen and hit with a
  **0.7 s lockout** (`state.riftLock`) during which the Rift cannot be re-engaged. Running dry at the
  wrong moment is the primary skill-failure — it leaves you exposed in the world you didn't want.
- A small floor (`charge > 0.04`) prevents flicker-spamming the phase.

This asymmetry — Umbra is "expensive," Lumen is "home" — is deliberate. Umbra is a tool you *spend*,
not a place you *live*.

### 3.3 Phase-dodge

A **phase-dodge** is registered when a hazard occupies your lane but is in the **other** dimension at
the moment it reaches you — i.e. you correctly phased so the wall is a ghost. Each phase-dodge:

- increments the combo counter,
- (re)sets the combo window timer to **2.4 s**,
- fires a small accent particle burst as readable feedback.

Crucially, the dodge fires whether you phased *into* Umbra to slip a Lumen wall, or stayed in Lumen
to let an Umbra wall pass — both are "being in the right world." Plain lateral dodges (just changing
lanes) are good play but are *not* phase-dodges and do not build the multiplier.

### 3.4 Combo math

```
multiplier = (1 + min(combo, 60) × 0.08) × scoreMult
```

- Each chained phase-dodge adds **+0.08×** (so 5 dodges ≈ ×1.40, 10 ≈ ×1.80), soft-capped at
  combo 60 (≈ ×5.8 from skill alone).
- `scoreMult` is an external multiplier (default 1) that power-ups can raise (e.g. Score×2).
- The combo **resets to 0** if 2.4 s pass without a new phase-dodge — so the multiplier must be
  *actively maintained*, not banked.

**Score accrual** each frame: `score += speed × dt × 1.2 × multiplier`. Shards add a flat
`round(10 × multiplier)` on pickup. The multiplier therefore rewards *sustained, greedy* phasing far
more than cautious survival — which is exactly the behavior we want to incentivize.

---

## 4. Controls

| Action | Keyboard | Touch | Notes |
|---|---|---|---|
| Switch lane | ← → / A D | Swipe L/R | 3 lanes; lateral position eased toward target |
| Jump | ↑ / W | Swipe up | Clears **low** hazards; arc via integrated velocity |
| Slide | ↓ / S | Swipe down | Ducks **overhead** hazards; ~0.55 s |
| **RIFT** | **Hold Space** | **Touch-and-hold** | Phase to Umbra while held |
| Start / Retry | Enter | Tap | From menu / game-over |
| Pause | P | — | Prototype convenience |

Touch tuning: a hold is detected after ~130 ms (so a quick swipe never misfires the Rift); swipe
threshold scales with `RR.config.sens` for accessibility.

---

## 5. Obstacles & Collectibles per Dimension

### 5.1 Obstacle types (shared across both dimensions)

| Type | Avoid by | Visual |
|---|---|---|
| **Low** | Jump | Short block at lane floor |
| **Overhead** | Slide | Bar suspended above the lane |
| **Full** | **Phase** (or change lane) | Full-height wall — can't jump/slide it |

Each obstacle is tagged with a dimension. **Full** walls are the heart of the game: the *only* way
through a full wall in your current lane is to be in the other dimension when it arrives → a
phase-dodge. Low/overhead hazards layer the classic jump/slide reflexes on top so the run never
becomes "hold Rift forever."

### 5.2 Spawn fairness

Waves spawn 1–2 blocked lanes (more as difficulty rises) and the spawner **guarantees at least one
safe path** by scattering shards only on open lane/dimension combinations. The player should always
*lose to a misread, never to an impossible board.*

### 5.3 Collectibles

- **Light shards** (Lumen, gold) and **Void shards** (Umbra, cyan) — collected only while in their
  dimension and in their lane (or any lane while a **Magnet** power-up is active).
- Shards are both **score** (×multiplier on pickup) and the **soft currency** banked toward cosmetics.
- Shards deliberately appear in *both* worlds, so a runner who never phases leaves half the economy on
  the table — another nudge toward using the Rift.

---

## 6. Difficulty Curve

- **Speed** ramps continuously (`+0.45/s`), from a configurable `startSpeed` (default 9). Score and
  danger both scale with speed, so longer runs are exponentially more valuable and more tense.
- **Spawn cadence** tightens with speed: the gap between waves shrinks from ~14 units toward a floor
  of ~7, so the player gets less reaction time the further they go.
- **Wave complexity** scales with a normalized `diff` term: more multi-lane blocks and more
  Rift-dependent full walls appear as speed climbs.
- **No artificial difficulty:** the safe-path guarantee holds at every speed. Failure should always be
  traceable to a decision the player could have made differently.

**Tuning levers** (for live balancing): drain/regen rates, lockout length, combo window, combo step,
full-wall frequency vs. low/overhead mix, speed-ramp slope.

---

## 7. Progression & Meta

### 7.1 Daily challenges & login loop
A rotating daily objective (e.g. "score X," "collect N void shards," "land a 10-combo") shown on the
game-over screen, with a bonus-shard payout and a **login streak**. This is the primary D1→D7 return
hook and is already scaffolded in `meta.js`.

### 7.2 Runner roster (characters with passives)
Cosmetic-first, but each runner carries a *small, non-pay-to-win* passive that flavors play without
breaking balance. Earned/unlocked with shards, never required.

| Runner | Fantasy | Example passive (illustrative, to be balanced) |
|---|---|---|
| **Echo** *(default hero)* | A courier who exists in both dimensions | Slightly faster Rift regen — the "teach the mechanic" character |
| **Vane** | Umbra-born thrill-seeker | Combo window +0.3 s (rewards chaining) |
| **Sol** | Lumen chrome-city native | Starts each run with a one-time shield |
| **Mox** | Glitch trickster | +1 shard value when collected mid-phase |

Passives are deliberately *sideways* trade-offs (a little more of one thing), never raw power, so the
roster reads as expression and variety rather than a power ladder.

### 7.3 Board collection
Hoverboards are cosmetic (color/trail only in the prototype; modeled boards in the 3D port). They are
the second collectible axis (skins + trails + boards) that fills out Rift Crates and gives long-tail
collectors something to chase.

### 7.4 Season / battle pass (concept)
A seasonal track (free lane + optional premium lane) of cosmetic rewards earned through play during a
season. The premium lane is a one-time cosmetic purchase — **value, not gambling.** Each season also
reskins the daily-challenge themes and adds 1–2 limited cosmetic sets. (Roadmap: Season 1.)

---

## 8. Monetization (Ethical by Design)

**Principle: we sell time-savers and self-expression, never power.**

**What we will do:**
- **Rewarded video (opt-in):** a continue/**revive** offer after a crash, and an optional
  **double-shards** boost for a run. The player chooses to watch; it never interrupts.
- **Cosmetic IAP:** direct purchase of skins, trails, boards, and runner unlocks. What you see is what
  you buy — no randomness required to get a specific item.
- **Season pass:** one-time purchase unlocking a cosmetic reward track for the season.
- **Remove ads:** a one-time purchase that disables interstitials (rewarded video remains, since it's
  opt-in and player-positive).

**Rift Crates (the loot-box question, answered honestly):** Crates exist *only* as a fun way to spend
**earned** shards, and they roll **cosmetics only**. Drop odds are **shown on screen** before opening.
There is **no way to buy a crate or shards with real money.** This sidesteps the loot-box mechanic
entirely — it's a reward sink, not a gamble.

**What we will never do:**
- ❌ No pay-to-win. Nothing purchasable improves run performance beyond cosmetic flavor.
- ❌ No real-money loot boxes / randomized paid rewards.
- ❌ No hidden odds, no FOMO countdown manipulation aimed at minors, no energy-gate paywalls.

**Why this is non-negotiable:**
1. **The genre skews young.** Endless runners attract a large under-13 / teen audience. Predatory
   monetization aimed at that audience is unethical, full stop.
2. **Legal risk is real.** Paid loot boxes are restricted or banned in **Belgium and the Netherlands**
   and under active scrutiny across the **EU/UK**. Designing them out removes a market-access and
   regulatory liability before it ever exists.
3. **Brand & trust = retention.** "The fair runner" is a durable position. Trust compounds; players who
   feel respected stay, spend on cosmetics they actually want, and recommend the game.

---

## 9. Art Direction

**One track, two identities.** The flip must be *instantly* legible — a player should know which world
they're in within one frame, even peripherally.

- **LUMEN — Bright.** Sun-drenched chrome city. Warm gold + soft sky-blue, cyan rim-light, high key,
  optimistic. Clean reflective surfaces.
- **UMBRA — Shadow.** Neon-noir synthwave glitch city. Deep violet/black base, magenta + cyan neon,
  scanline/glitch texturing, low key, dangerous.
- **Shared cyan** is the *rift* color — the connective accent that belongs to neither world and signals
  phasing (Echo's glow ring, the energy meter, dodge bursts).
- **Readability rules:** solid hazards are bright and shadow-blurred in their own world; ghosted ones
  drop to low alpha with no glow. A **colorblind mode** (`RR.config.colorblind`) re-separates the two
  worlds toward a blue/orange axis instead of relying on magenta/gold alone.

**3D target: stylized low-poly + neon.** The future Unity port aims for clean low-poly geometry with
emissive neon edges and bloom — a look that is cheap to render on mobile, ages well, and keeps the
two-world contrast razor-sharp. The 2D prototype's flat palettes map directly onto emissive materials,
so the art language ports forward rather than being thrown away.

---

## 10. Audio Direction

**Synthwave, reactive to the Rift.** A driving ~120 BPM synth bed (analog-style bass arpeggio, gated
pads) sits under crisp, synthesized SFX. The key idea: **the music bends with the dimension.**

- **Lumen:** filter open, bright, major-leaning — forward motion, optimism.
- **Umbra:** lowpass clamps down, slight detune/wet — the world goes darker and tenser the instant you
  phase, reinforcing that Umbra is *spent time, not safe time.*
- SFX are diegetic to the mechanic: a phase "whoosh," a satisfying dodge chime that rises with combo,
  a shard "ting," and a low warning as the energy meter empties.

All audio in the prototype is **synthesized live via WebAudio** (no asset files), and respects the
browser's user-gesture requirement (the context is created lazily on first interaction).

---

## 11. KPIs & Retention

**North-star:** healthy **D1 / D7 / D30** retention with a self-reinforcing daily loop.

| Metric | Why it matters | Lever |
|---|---|---|
| **D1 retention** | Did the core loop hook them? | Tutorialized first run via Echo; instant load; "one more run" combo tension |
| **D7 retention** | Is the meta loop sticky? | Daily challenge + login streak; first cosmetic unlock within day 1–2 |
| **D30 retention** | Long-tail engagement | Roster + board collection; season pass; ghost rivals |
| **Avg session length / runs-per-session** | Loop strength | Fast retry; near-miss combos that beg a re-run |
| **Daily active / login-streak %** | Habit formation | Daily reward escalates with streak |
| **Leaderboard & ghost-rival engagement** | Social pull | Race a friend's ghost on the same seed → personal, blameless competition |
| **Conversion to cosmetic IAP / pass** | Revenue health | *Desire-driven* (want that skin), never *pressure-driven* |
| **Rewarded-video opt-in rate** | Non-intrusive revenue | Revive at the moment of loss; double-shards before a run |

The **leaderboard + ghost rivals** provide social pressure without toxicity: you're racing a *recording*
of a friend's run, so there's competition but no harassment surface and nothing to pay to win.

---

## 12. Roadmap (phased & honest about scope)

| Phase | Goal | Key work | What it proves |
|---|---|---|---|
| **0 — Web prototype** ✅ *(done)* | Is the Rift fun? | Canvas runner, the Rift + combo system, two-world art, audio, daily/meta scaffolding, cosmetics & shop, ethical economy | **Core-loop validation:** the flip-to-dodge decision is genuinely fun and readable — the highest-risk question, answered cheaply. |
| **1 — Polish & content** | Make it feel finished on web | Juice (screenshake, better particles, transitions), tutorial first-run, full daily-challenge content, runner roster + passives, board collection, leaderboard + ghost rivals, balance pass | **Retention signal:** can a polished build hold D1/D7 in a web soft-test and a small marketing test? |
| **2 — Unity 3D port** | Production rendering & platform reach | Rebuild the validated systems in Unity; stylized low-poly + neon/bloom; port mechanic constants 1:1; analytics, store/IAP, ads SDK, save sync | **Production-readiness:** the fun survives the visual upgrade and runs at 60 fps on mid-tier phones. |
| **3 — Soft launch** | De-risk on real users | Limited-geo store release; tune difficulty curve, economy, monetization on live KPIs; A/B the onboarding | **Economics:** D1/D7/D30 and cosmetic conversion clear the bar to fund a global push. |
| **4 — Global launch** | Scale | Worldwide release; live seasons (Season 1 pass, ghost rivals at scale); marketing; ongoing cosmetic + challenge cadence | **Sustainability:** a live-ops cosmetic-driven game that grows and retains *without* predatory monetization. |

**Scope honesty:** the prototype is intentionally a *vertical slice of the fun*, not a shippable game.
The roster passives, season pass, and ghost rivals are designed but not all implemented. The single
biggest assumption still to validate at scale is whether the daily/cosmetic meta loop is sticky enough
to retain a broad audience — Phases 1 and 3 exist specifically to test that before heavy investment.

---

*RiftRunner — Two worlds. One run. Don't blink.*
