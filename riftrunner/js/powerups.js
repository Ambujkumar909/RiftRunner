/* ============================================================================
 * RIFTRUNNER — powerups.js  (optional module)
 *
 * Classic endless-runner power-ups that plug into the core (window.RR) through
 * the documented extension points. Never throws; degrades gracefully if the
 * core is missing or older. Self-contained: this module owns its own array of
 * floating pickups and never relies on the core to spawn them.
 *
 * Power-ups (all timed; we track the remaining seconds ourselves):
 *   - Shield   (8s)  -> state.shield = true  (core consumes it on a crash)
 *   - Magnet   (7s)  -> state.magnet = true  (core auto-collects nearby shards)
 *   - Score x2 (8s)  -> state.scoreMult = 2  (restored to prior value on expiry)
 *   - Jetpack  (4s)  -> state.jetpack = 4    (core decrements & auto-flies)
 *
 * Spawn cadence: one pickup roughly every 18-30s of run time, at a random lane
 * and a random dimension, entering at z ~ 60 and travelling toward the player
 * at the same speed as obstacles (z -= state.speed * dt). It is collected when
 * it reaches the player AND the lane matches AND its dimension matches the
 * active dimension. Pickups in the other dimension render ghosted (dim alpha).
 * ========================================================================== */

(function () {
  'use strict';

  // ----- guard: need a usable core -----------------------------------------
  var RR = window.RR;
  if (!RR || !RR.on || !RR.updateHooks || !RR.renderHooks) return;

  var LANES = RR.LANES || 3;

  // ----- power-up catalog ---------------------------------------------------
  // duration : seconds the effect stays active
  // apply()  : turn the flag on
  // clear()  : turn the flag off (called when the timer hits zero)
  // Shield is special: the core may consume it before the timer expires, and we
  // give it a generous fallback so it isn't held forever if unused.
  var TYPES = {
    shield: {
      label: 'SHIELD', icon: 'U', color: '#8effd1', duration: 8, maxHold: 12,
      apply: function (s) { s.shield = true; },
      clear: function (s) { s.shield = false; }
    },
    magnet: {
      label: 'MAGNET', icon: 'M', color: '#ff9d3c', duration: 7,
      apply: function (s) { s.magnet = true; },
      clear: function (s) { s.magnet = false; }
    },
    mult: {
      label: 'x2', icon: '2', color: '#ffe04a', duration: 8,
      // remember the multiplier we replaced so we don't stomp another module's
      apply: function (s) { mult.prev = (typeof s.scoreMult === 'number') ? s.scoreMult : 1; s.scoreMult = 2; },
      clear: function (s) { s.scoreMult = (typeof mult.prev === 'number') ? mult.prev : 1; }
    },
    jetpack: {
      label: 'JETPACK', icon: 'J', color: '#7cf7ff', duration: 4,
      // core owns the countdown; we just (re)arm it. Visual timer mirrors it.
      apply: function (s) { s.jetpack = 4; },
      clear: function (s) { /* core decrements s.jetpack to 0 on its own */ }
    }
  };
  var mult = TYPES.mult; // local handle for the prev-multiplier closure
  var KEYS = ['shield', 'magnet', 'mult', 'jetpack'];

  // ----- module state -------------------------------------------------------
  var pickups = [];          // floating, uncollected power-ups in the world
  var active = {};           // type -> remaining seconds of effect
  var spawnTimer = 0;        // counts down to next spawn
  var runTime = 0;           // seconds since this run started

  function rnd(a, b) { return a + Math.random() * (b - a); }
  function scheduleNext() { spawnTimer = rnd(18, 30); }

  function reset() {
    pickups.length = 0;
    active = {};
    runTime = 0;
    mult.prev = undefined;
    scheduleNext();
  }

  // reset all pickups/effects at the start of every run
  RR.on('start', reset);
  reset(); // also initialise immediately in case 'start' already fired

  // ----- spawning -----------------------------------------------------------
  function spawn(state) {
    var keys = KEYS;
    var type = keys[(Math.random() * keys.length) | 0];
    pickups.push({
      type: type,
      lane: (Math.random() * LANES) | 0,
      z: 60 + rnd(-2, 2),
      dim: Math.random() < 0.5 ? 'lumen' : 'umbra',
      got: false,
      id: Math.random()
    });
  }

  function grant(type, state) {
    var def = TYPES[type];
    if (!def) return;
    try { def.apply(state); } catch (e) {}
    // (re)start the visible/effect timer
    active[type] = def.duration;
    if (RR.emit) RR.emit('powerup', { type: type });
  }

  // ----- update hook --------------------------------------------------------
  // Runs every frame from inside the core's update phase.
  RR.updateHooks.push(function (dt, state) {
    if (!state || state.phase !== 'play' || state.paused) return;
    if (!(dt > 0)) return;

    runTime += dt;
    var dz = (state.speed || 0) * dt; // match obstacle/shard travel

    // --- spawn cadence ---
    spawnTimer -= dt;
    if (spawnTimer <= 0) { spawn(state); scheduleNext(); }

    // --- move pickups & collect ---
    for (var i = pickups.length - 1; i >= 0; i--) {
      var pu = pickups[i];
      pu.z -= dz;
      // collection window mirrors the core's obstacle/shard window
      if (!pu.got && pu.z < 0.6 && pu.z > -1 &&
          pu.lane === state.player.lane && pu.dim === state.dimension) {
        pu.got = true;
        grant(pu.type, state);
        pickups.splice(i, 1);
        continue;
      }
      if (pu.z < -3) pickups.splice(i, 1); // missed; cull behind player
    }

    // --- tick active effect timers, clear flags on expiry ---
    for (var k = 0; k < KEYS.length; k++) {
      var t = KEYS[k];
      if (active[t] == null) continue;

      if (t === 'jetpack') {
        // mirror the core-owned countdown so the HUD pip is honest
        active[t] = Math.max(0, state.jetpack || 0);
        if (active[t] <= 0) { delete active[t]; }
        continue;
      }

      active[t] -= dt;

      if (t === 'shield') {
        // core may consume the shield (clears state.shield) before time runs
        // out — drop the pip immediately when that happens.
        if (!state.shield) { delete active[t]; continue; }
        // unused shield: keep until maxHold, then retire it so it isn't forever
        if (active[t] <= TYPES.shield.duration - TYPES.shield.maxHold) {
          TYPES.shield.clear(state); delete active[t];
        }
        continue;
      }

      if (active[t] <= 0) {
        try { TYPES[t].clear(state); } catch (e) {}
        delete active[t];
      }
    }
  });

  // ----- render hook --------------------------------------------------------
  // Draw floating pickups (world) + active-effect HUD pips (screen).
  RR.renderHooks.push(function (g, state, cam) {
    if (!g || !state || !cam) return;
    var W = state.W || 0;

    // ---------- world: floating power-up pickups ----------
    // far -> near so nearer ones overdraw
    var sorted = pickups.slice().sort(function (a, b) { return b.z - a.z; });
    for (var i = 0; i < sorted.length; i++) {
      drawPickup(g, state, cam, sorted[i]);
    }

    // ---------- screen: active-effect timer pips ----------
    // Top-center-ish, left side around y=90 (score/best HUD owns top-left).
    var x = 18, y = 90, k, t, def, secs;
    g.save();
    g.textBaseline = 'middle';
    g.font = '700 12px system-ui, sans-serif';
    for (k = 0; k < KEYS.length; k++) {
      t = KEYS[k];
      if (active[t] == null) continue;
      def = TYPES[t];
      secs = Math.max(0, Math.ceil(active[t]));

      var pw = 86, ph = 22, r = 6;
      // pill background
      g.globalAlpha = 0.85;
      g.fillStyle = 'rgba(0,0,0,0.35)';
      roundRect(g, x, y, pw, ph, r); g.fill();
      // accent edge + glow
      g.globalAlpha = 1;
      g.strokeStyle = def.color; g.lineWidth = 1.5;
      g.shadowColor = def.color; g.shadowBlur = 8;
      roundRect(g, x, y, pw, ph, r); g.stroke();
      g.shadowBlur = 0;
      // icon chip
      g.fillStyle = def.color;
      g.beginPath(); g.arc(x + 13, y + ph / 2, 7, 0, Math.PI * 2); g.fill();
      g.fillStyle = '#05060a';
      g.textAlign = 'center';
      g.fillText(def.icon, x + 13, y + ph / 2 + 0.5);
      // label + remaining seconds
      g.fillStyle = '#fff'; g.textAlign = 'left';
      g.fillText(def.label + ' ' + secs + 's', x + 26, y + ph / 2 + 0.5);

      y += ph + 6;
    }
    g.restore();
  });

  // draw a single floating pickup using the core's camera helpers
  function drawPickup(g, state, cam, pu) {
    if (pu.got) return;
    var pr = cam.proj(pu.z);
    if (!pr || pr.scale <= 0.02) return;
    var def = TYPES[pu.type]; if (!def) return;

    var ghost = pu.dim !== state.dimension;
    var x = cam.laneX(pu.lane, pr.scale);
    // bob it above the road, like shards
    var y = pr.y - 40 * pr.scale - Math.sin((state.t || 0) * 3 + pu.id * 9) * 5 * pr.scale;
    var rad = 14 * pr.scale;

    g.save();
    g.globalAlpha = ghost ? 0.18 : 1;
    g.translate(x, y);

    // glowing orb
    g.fillStyle = def.color;
    g.shadowColor = def.color;
    g.shadowBlur = ghost ? 0 : 18 * pr.scale;
    g.beginPath(); g.arc(0, 0, rad, 0, Math.PI * 2); g.fill();
    // inner core for contrast
    g.shadowBlur = 0;
    g.globalAlpha *= 0.9;
    g.fillStyle = 'rgba(5,6,10,0.85)';
    g.beginPath(); g.arc(0, 0, rad * 0.62, 0, Math.PI * 2); g.fill();
    // icon glyph
    g.fillStyle = def.color;
    g.textAlign = 'center'; g.textBaseline = 'middle';
    g.font = '700 ' + Math.max(8, Math.round(rad * 1.1)) + 'px system-ui, sans-serif';
    g.fillText(def.icon, 0, 0.5);
    g.restore();

    // label beneath, only when reasonably close & in-dimension
    if (!ghost && pr.scale > 0.45) {
      g.save();
      g.globalAlpha = Math.min(1, (pr.scale - 0.45) * 3);
      g.fillStyle = (cam.palette && cam.palette.text) || '#fff';
      g.textAlign = 'center'; g.textBaseline = 'top';
      g.font = '700 ' + Math.max(9, Math.round(12 * pr.scale)) + 'px system-ui, sans-serif';
      g.fillText(def.label, x, y + rad + 3);
      g.restore();
    }
  }

  // local rounded-rect (core's is private to its IIFE)
  function roundRect(g, x, y, w, h, r) {
    if (w < 0) { x += w; w = -w; }
    r = Math.min(r, w / 2, h / 2);
    g.beginPath();
    g.moveTo(x + r, y);
    g.arcTo(x + w, y, x + w, y + h, r);
    g.arcTo(x + w, y + h, x, y + h, r);
    g.arcTo(x, y + h, x, y, r);
    g.arcTo(x, y, x + w, y, r);
    g.closePath();
  }
})();
