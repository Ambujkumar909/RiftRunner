/* ============================================================================
 * RIFTRUNNER — core.js
 * The game spine: state, game loop, input, perspective projection, the Rift,
 * obstacle/shard spawning, collision, scoring, rendering, particles, HUD.
 *
 * This file is SELF-SUFFICIENT. The game is fully playable with ONLY core.js.
 * Optional modules (audio, meta, shop, powerups, settings, cosmetics) enhance
 * it through documented extension points and degrade gracefully if absent.
 *
 * ---- EXTENSION CONTRACT (read this if you are an agent building a module) ---
 *
 *   Global namespace:  window.RR
 *
 *   Event bus:
 *     RR.on(name, fn)            subscribe; returns an unsubscribe function
 *     RR.emit(name, payload)     fire an event
 *   Core events (payloads in parens):
 *     'ready'      ()                       core constructed, DOM ready
 *     'start'      ()                       a run begins
 *     'rift'       ({dim})                   player phased to dim ('umbra'|'lumen')
 *     'dodge'      ({combo,multiplier})      rift-dodge registered
 *     'shard'      ({dim, value, total})     shard collected (total = run total)
 *     'jump'  'slide'  'lane' ({lane})       movement actions
 *     'powerup'    ({type})                  a powerup was granted
 *     'crash'      ({score})                 fatal collision
 *     'gameover'   ({score, best, shards})   run ended (after meta update)
 *     'tick'       ({dt, state})             every frame (update phase)
 *
 *   Per-frame hooks (arrays; push your fn):
 *     RR.updateHooks  fn(dt, state)                 runs each update
 *     RR.renderHooks  fn(g, state, cam)             runs each frame AFTER core
 *        - g   : CanvasRenderingContext2D
 *        - cam : { proj(z)->{scale,y}, laneX(lane,scale)->x, palette }
 *
 *   Cosmetics (read by renderer; mutate freely):
 *     RR.cosmetics = { playerColor, trailColor, boardColor }
 *
 *   Config (read by core; mutate freely):
 *     RR.config = { colorblind:bool, masterVolume:0..1, startSpeed, sens }
 *
 *   State flags core honors if a module sets them on RR.state:
 *     state.shield   (bool)   absorbs one crash, then clears
 *     state.magnet   (bool)   collects active-dim shards in any lane
 *     state.scoreMult(number) extra score multiplier (default 1)
 *     state.jetpack  (number) seconds of auto-fly (ignores obstacles)
 *
 *   Persistence override (optional): provide RR.meta with:
 *     getBest()->n  setBest(n)  addShards(n)  getBankShards()->n
 *   If absent, core uses a built-in localStorage fallback.
 * ========================================================================== */

(function () {
  'use strict';

  // ----- namespace + event bus ---------------------------------------------
  var RR = window.RR = window.RR || {};
  var listeners = {};
  RR.on = function (name, fn) {
    (listeners[name] = listeners[name] || []).push(fn);
    return function () {
      listeners[name] = (listeners[name] || []).filter(function (f) { return f !== fn; });
    };
  };
  RR.emit = function (name, payload) {
    (listeners[name] || []).forEach(function (fn) {
      try { fn(payload); } catch (e) { console.warn('[RR] handler error for', name, e); }
    });
  };

  RR.updateHooks = RR.updateHooks || [];
  RR.renderHooks = RR.renderHooks || [];
  RR.cosmetics = RR.cosmetics || { playerColor: null, trailColor: null, boardColor: null };
  RR.config = RR.config || { colorblind: false, masterVolume: 0.8, startSpeed: 9, sens: 1 };

  // ----- built-in persistence fallback -------------------------------------
  var LS = {
    get: function (k, d) { try { var v = localStorage.getItem('rr_' + k); return v == null ? d : JSON.parse(v); } catch (e) { return d; } },
    set: function (k, v) { try { localStorage.setItem('rr_' + k, JSON.stringify(v)); } catch (e) {} }
  };
  function meta() { return RR.meta || null; }
  function getBest() { return meta() && meta().getBest ? meta().getBest() : LS.get('best', 0); }
  function setBest(n) { if (meta() && meta().setBest) meta().setBest(n); else LS.set('best', n); }
  function addBankShards(n) { if (meta() && meta().addShards) meta().addShards(n); else LS.set('bank', LS.get('bank', 0) + n); }

  // ----- palettes -----------------------------------------------------------
  // Two visual identities for the same track. The instant flip is the brand.
  var PAL = {
    lumen: {
      skyTop: '#bfe9ff', skyBot: '#ffe7b3', horizon: '#fff4d6',
      road: '#3a4a66', roadEdge: '#9fd0ff', grid: 'rgba(255,255,255,0.35)',
      accent: '#ffcf5c', glow: '#fff1bd', text: '#0d1b2a',
      obstacle: '#1b3a5b', obstacleEdge: '#7fd3ff', shard: '#ffd24a'
    },
    umbra: {
      skyTop: '#160a2e', skyBot: '#3a0a4a', horizon: '#5a1170',
      road: '#0f0820', roadEdge: '#7a3cff', grid: 'rgba(124,247,255,0.30)',
      accent: '#ff36c8', glow: '#7cf7ff', text: '#eafcff',
      obstacle: '#1a0b33', obstacleEdge: '#ff36c8', shard: '#7cf7ff'
    }
  };
  // colorblind-safe variant nudges hues toward blue/orange separation
  function palette() {
    var p = PAL[RR.state.dimension];
    if (RR.config.colorblind) {
      p = Object.assign({}, p, RR.state.dimension === 'umbra'
        ? { obstacleEdge: '#ffae34', shard: '#34a0ff', accent: '#ffae34' }
        : { obstacleEdge: '#0072ff', shard: '#ff8a00', accent: '#0072ff' });
    }
    return p;
  }

  // ----- canvas / projection ------------------------------------------------
  var cv, g, W = 0, H = 0, DPR = 1;
  var LANES = 3;
  function laneOffset() { return Math.min(W * 0.17, 150); } // half-spacing near camera

  // Perspective: z is distance ahead (0 = at player, large = far/horizon).
  function proj(z) {
    var scale = 1 / (1 + z * 0.055);             // 1 near -> ~0 far
    var horizonY = H * 0.34;
    var baseY = H * 0.84;
    return { scale: scale, y: horizonY + (baseY - horizonY) * scale };
  }
  function laneX(lane, scale) {
    return W / 2 + (lane - 1) * laneOffset() * scale;
  }
  var cam = { proj: proj, laneX: laneX, get palette() { return palette(); } };
  RR.cam = cam;
  RR.proj = proj;
  RR.laneX = laneX;

  // ----- state --------------------------------------------------------------
  var S;
  function freshState() {
    return {
      phase: 'menu',          // 'menu' | 'play' | 'over'
      t: 0, dt: 0,
      speed: RR.config.startSpeed,
      distance: 0, score: 0,
      dimension: 'lumen',
      charge: 1,              // 0..1 rift energy
      riftHeld: false,
      riftLock: 0,            // lockout seconds after draining empty
      combo: 0, comboTimer: 0, multiplier: 1,
      scoreMult: 1,           // external (powerups)
      shield: false, magnet: false, jetpack: 0,
      player: { lane: 1, x: 0, vis: 1, jump: 0, jumpVy: 0, slide: 0, dead: false },
      obstacles: [], shards: [], particles: [],
      shardsRun: 0,
      spawnZ: 0, nextSpawn: 14,
      best: getBest(),
      W: 0, H: 0
    };
  }
  RR.state = S = freshState();

  // ----- input --------------------------------------------------------------
  var keys = {};
  function setLane(dir) {
    if (S.phase !== 'play') return;
    var n = Math.max(0, Math.min(LANES - 1, S.player.lane + dir));
    if (n !== S.player.lane) { S.player.lane = n; RR.emit('lane', { lane: n }); }
  }
  function doJump() {
    if (S.phase !== 'play') return;
    if (S.player.jump <= 0 && S.player.slide <= 0) {
      S.player.jumpVy = 13.5; S.player.jump = 0.001; RR.emit('jump', {});
    }
  }
  function doSlide() {
    if (S.phase !== 'play') return;
    if (S.player.jump <= 0 && S.player.slide <= 0) { S.player.slide = 0.55; RR.emit('slide', {}); }
  }
  function riftDown() { S.riftHeld = true; }
  function riftUp() { S.riftHeld = false; }

  window.addEventListener('keydown', function (e) {
    if (keys[e.code]) return; keys[e.code] = true;
    switch (e.code) {
      case 'ArrowLeft': case 'KeyA': setLane(-1); break;
      case 'ArrowRight': case 'KeyD': setLane(1); break;
      case 'ArrowUp': case 'KeyW': doJump(); break;
      case 'ArrowDown': case 'KeyS': doSlide(); break;
      case 'Space': e.preventDefault(); riftDown(); break;
      case 'Enter': if (S.phase !== 'play') startRun(); break;
      case 'KeyP': if (S.phase === 'play') S.paused = !S.paused; break;
    }
  });
  window.addEventListener('keyup', function (e) {
    keys[e.code] = false;
    if (e.code === 'Space') riftUp();
  });

  // touch: swipe l/r/u/d, touch-hold = rift
  var tx = 0, ty = 0, tt = 0, holdTimer = null, swiped = false;
  function bindTouch(el) {
    el.addEventListener('touchstart', function (e) {
      var t = e.changedTouches[0]; tx = t.clientX; ty = t.clientY; tt = S.t; swiped = false;
      holdTimer = setTimeout(function () { if (!swiped) riftDown(); }, 130);
    }, { passive: true });
    el.addEventListener('touchend', function (e) {
      clearTimeout(holdTimer); riftUp();
      var t = e.changedTouches[0], dx = t.clientX - tx, dy = t.clientY - ty;
      var ax = Math.abs(dx), ay = Math.abs(dy), TH = 26 * RR.config.sens;
      if (ax < TH && ay < TH) { if (S.phase !== 'play') startRun(); return; }
      swiped = true;
      if (ax > ay) setLane(dx > 0 ? 1 : -1);
      else if (dy < 0) doJump(); else doSlide();
    }, { passive: true });
  }

  // ----- run lifecycle ------------------------------------------------------
  function startRun() {
    var best = S.best;
    RR.state = S = freshState();
    S.best = best; S.phase = 'play';
    S.W = W; S.H = H;
    RR.emit('start', {});
  }
  RR.start = startRun;

  function gameOver() {
    S.phase = 'over';
    S.player.dead = true;
    var sc = Math.floor(S.score);
    if (sc > S.best) { S.best = sc; setBest(sc); }
    addBankShards(S.shardsRun);
    RR.emit('crash', { score: sc });
    RR.emit('gameover', { score: sc, best: S.best, shards: S.shardsRun });
  }

  // ----- spawning -----------------------------------------------------------
  var OTYPES = ['low', 'overhead', 'full'];
  function rnd(a, b) { return a + Math.random() * (b - a); }
  function pick(a) { return a[(Math.random() * a.length) | 0]; }

  function spawnWave() {
    var Z = 60;
    // Difficulty: more lanes blocked & rift-dependent walls as speed climbs.
    var diff = Math.min(1, (S.speed - RR.config.startSpeed) / 22);
    var blocked = {}; // lane -> true means a SOLID-in-current-considered-dim obstacle
    var nLanes = 1 + (Math.random() < (0.25 + diff * 0.5) ? 1 : 0);
    var lanesPicked = [];
    while (lanesPicked.length < nLanes) {
      var l = (Math.random() * LANES) | 0;
      if (lanesPicked.indexOf(l) === -1) lanesPicked.push(l);
    }
    lanesPicked.forEach(function (lane) {
      var dim = Math.random() < 0.5 ? 'lumen' : 'umbra';
      var type = pick(OTYPES);
      S.obstacles.push({ lane: lane, z: Z + rnd(-2, 2), type: type, dim: dim, passed: false, hit: false, id: Math.random() });
      blocked[lane + ':' + dim] = true;
    });
    // guarantee at least one safe path: scatter a few shards on open lanes
    for (var lane = 0; lane < LANES; lane++) {
      if (Math.random() < 0.55) {
        var dim2 = Math.random() < 0.5 ? 'lumen' : 'umbra';
        if (!blocked[lane + ':' + dim2]) {
          S.shards.push({ lane: lane, z: Z + rnd(-3, 3), dim: dim2, got: false, id: Math.random() });
        }
      }
    }
  }

  // ----- update -------------------------------------------------------------
  function update(dt) {
    S.t += dt; S.dt = dt;
    if (S.phase !== 'play' || S.paused) { stepParticles(dt); return; }

    // speed ramps with distance
    S.speed += dt * 0.45;
    S.distance += S.speed * dt;

    // ---- Rift / charge ----
    var wantPhase = S.riftHeld && S.riftLock <= 0 && S.charge > 0.04;
    var targetDim = wantPhase ? 'umbra' : 'lumen';
    if (S.riftLock > 0) S.riftLock -= dt;
    if (targetDim !== S.dimension) {
      S.dimension = targetDim;
      RR.emit('rift', { dim: targetDim });
      burst(W / 2, H * 0.72, palette().glow, 26);
    }
    if (S.dimension === 'umbra') {
      S.charge -= dt * 0.55;
      if (S.charge <= 0) { S.charge = 0; S.dimension = 'lumen'; S.riftHeld = false; S.riftLock = 0.7; RR.emit('rift', { dim: 'lumen' }); }
    } else {
      S.charge = Math.min(1, S.charge + dt * 0.38);
    }

    // ---- player vertical (jump/slide) ----
    // Single gravity integration: jumpVy is set on takeoff, height integrates
    // up then back to the ground; p.jump stays >0 as an "airborne" flag.
    var p = S.player;
    if (p.jumpVy !== 0 || p.jumpH > 0) {
      p.jumpH = (p.jumpH || 0) + p.jumpVy * dt;
      p.jumpVy -= 34 * dt;
      if (p.jumpH <= 0) { p.jumpH = 0; p.jumpVy = 0; p.jump = 0; }
    }
    if (p.slide > 0) p.slide -= dt;
    if (S.jetpack > 0) { S.jetpack -= dt; p.jumpH = Math.max(p.jumpH || 0, 3.2); }
    // smooth lateral position toward target lane
    var targetX = (p.lane - 1);
    p.x += (targetX - p.x) * Math.min(1, dt * 14);

    // ---- combo decay ----
    if (S.combo > 0) { S.comboTimer -= dt; if (S.comboTimer <= 0) { S.combo = 0; } }
    S.multiplier = (1 + Math.min(S.combo, 60) * 0.08) * (S.scoreMult || 1);

    // ---- score accrual ----
    S.score += S.speed * dt * 1.2 * S.multiplier;

    // ---- move + resolve obstacles ----
    var dz = S.speed * dt;
    for (var i = S.obstacles.length - 1; i >= 0; i--) {
      var o = S.obstacles[i];
      o.z -= dz;
      var solid = o.dim === S.dimension;
      // collision window around the player (z ~ 0)
      if (!o.passed && o.z < 0.6 && o.z > -1.2) {
        if (o.lane === p.lane) {
          if (solid) {
            var avoided =
              (o.type === 'low' && (p.jumpH || 0) > 1.0) ||
              (o.type === 'overhead' && p.slide > 0) ||
              S.jetpack > 0;
            if (!avoided) {
              o.passed = true;
              if (S.shield) { S.shield = false; burst(laneX(p.lane, 1), H * 0.78, '#8effd1', 24); RR.emit('powerup', { type: 'shield-pop' }); }
              else { return void gameOver(); }
            }
          } else {
            // ghost in our lane = a rift-dodge (we phased past a hazard)
            if (!o.passed) {
              o.passed = true;
              S.combo++; S.comboTimer = 2.4;
              RR.emit('dodge', { combo: S.combo, multiplier: S.multiplier });
              burst(laneX(p.lane, 1), H * 0.6, palette().accent, 10);
            }
          }
        }
      }
      if (o.z < -3) S.obstacles.splice(i, 1);
    }

    // ---- move + collect shards ----
    for (var j = S.shards.length - 1; j >= 0; j--) {
      var s = S.shards[j];
      s.z -= dz;
      if (!s.got && s.z < 0.6 && s.z > -1.0 && s.dim === S.dimension) {
        if (s.lane === p.lane || (S.magnet && Math.abs(s.lane - p.lane) <= 2)) {
          s.got = true; S.shardsRun++;
          var val = Math.round(10 * S.multiplier);
          S.score += val;
          RR.emit('shard', { dim: s.dim, value: val, total: S.shardsRun });
          burst(laneX(s.lane, 1), proj(0).y - 30, palette().shard, 8);
        }
      }
      if (s.z < -3) S.shards.splice(j, 1);
    }

    // ---- spawn cadence ----
    S.spawnZ += dz;
    if (S.spawnZ >= S.nextSpawn) {
      S.spawnZ = 0;
      S.nextSpawn = Math.max(7, 14 - (S.speed - RR.config.startSpeed) * 0.25);
      spawnWave();
    }

    stepParticles(dt);
    RR.emit('tick', { dt: dt, state: S });
    for (var k = 0; k < RR.updateHooks.length; k++) {
      try { RR.updateHooks[k](dt, S); } catch (e) {}
    }
  }

  // ----- particles ----------------------------------------------------------
  function burst(x, y, color, n) {
    for (var i = 0; i < n; i++) {
      S.particles.push({
        x: x, y: y, vx: rnd(-160, 160), vy: rnd(-220, 40),
        life: rnd(0.3, 0.8), max: 0.8, color: color, r: rnd(2, 5)
      });
    }
  }
  function stepParticles(dt) {
    for (var i = S.particles.length - 1; i >= 0; i--) {
      var p = S.particles[i];
      p.life -= dt; if (p.life <= 0) { S.particles.splice(i, 1); continue; }
      p.vy += 380 * dt; p.x += p.vx * dt; p.y += p.vy * dt;
    }
  }

  // ----- render -------------------------------------------------------------
  function clearSky() {
    var pal = palette();
    var grd = g.createLinearGradient(0, 0, 0, H);
    grd.addColorStop(0, pal.skyTop); grd.addColorStop(0.55, pal.skyBot); grd.addColorStop(1, pal.horizon);
    g.fillStyle = grd; g.fillRect(0, 0, W, H);
    // distant skyline silhouette
    g.fillStyle = RR.state.dimension === 'umbra' ? 'rgba(10,4,30,0.7)' : 'rgba(40,60,100,0.18)';
    var hY = H * 0.34, bw = W / 14;
    for (var i = 0; i < 15; i++) {
      var bh = (Math.sin(i * 12.9 + 4.3) * 0.5 + 0.5) * H * 0.16 + 18;
      g.fillRect(i * bw, hY - bh, bw - 3, bh);
    }
  }

  function drawRoad() {
    var pal = palette();
    var near = proj(0), far = proj(60);
    // road body
    g.fillStyle = pal.road;
    g.beginPath();
    g.moveTo(laneX(-0.6, near.scale), near.y + 60);
    g.lineTo(laneX(2.6, near.scale), near.y + 60);
    g.lineTo(laneX(2.6, far.scale), far.y);
    g.lineTo(laneX(-0.6, far.scale), far.y);
    g.closePath(); g.fill();
    // lane dividers
    g.strokeStyle = pal.grid; g.lineWidth = 2;
    for (var l = -0.5; l <= 2.5; l += 1) {
      g.beginPath();
      g.moveTo(laneX(l, near.scale), near.y + 60);
      g.lineTo(laneX(l, far.scale), far.y);
      g.stroke();
    }
    // moving rungs for speed sense
    g.strokeStyle = pal.roadEdge; g.lineWidth = 2;
    var off = (S.distance * 0.6) % 4;
    for (var z = 60; z > 0; z -= 4) {
      var zz = z - off; if (zz <= 0) continue;
      var pr = proj(zz);
      g.globalAlpha = pr.scale;
      g.beginPath();
      g.moveTo(laneX(-0.5, pr.scale), pr.y);
      g.lineTo(laneX(2.5, pr.scale), pr.y);
      g.stroke();
    }
    g.globalAlpha = 1;
  }

  function drawObstacle(o) {
    var pal = palette();
    var pr = proj(o.z); if (pr.scale <= 0.02) return;
    var ghost = o.dim !== S.dimension;
    var x = laneX(o.lane, pr.scale);
    var w = laneOffset() * pr.scale * 1.05;
    var fullH = 80 * pr.scale;
    var y = pr.y;
    var top, h;
    if (o.type === 'low') { h = fullH * 0.5; top = y - h; }
    else if (o.type === 'overhead') { h = fullH * 0.5; top = y - fullH * 1.4; }
    else { h = fullH * 1.2; top = y - h; }
    g.save();
    g.globalAlpha = ghost ? 0.18 : 1;
    g.fillStyle = ghost ? pal.obstacle : pal.obstacle;
    g.strokeStyle = (o.dim === 'umbra') ? PAL.umbra.obstacleEdge : PAL.lumen.obstacleEdge;
    if (RR.config.colorblind) g.strokeStyle = pal.obstacleEdge;
    g.lineWidth = Math.max(1.5, 3 * pr.scale);
    g.shadowColor = g.strokeStyle; g.shadowBlur = ghost ? 0 : 16 * pr.scale;
    roundRect(x - w / 2, top, w, h, 4 * pr.scale);
    g.fill(); g.stroke();
    g.restore();
  }

  function drawShard(s) {
    var pal = palette();
    var pr = proj(s.z); if (pr.scale <= 0.02 || s.got) return;
    var ghost = s.dim !== S.dimension;
    var x = laneX(s.lane, pr.scale);
    var y = pr.y - 34 * pr.scale - Math.sin(S.t * 4 + s.id * 9) * 5 * pr.scale;
    var r = 9 * pr.scale;
    g.save();
    g.globalAlpha = ghost ? 0.16 : 1;
    g.translate(x, y); g.rotate(S.t * 2);
    g.fillStyle = s.dim === 'umbra' ? PAL.umbra.shard : PAL.lumen.shard;
    if (RR.config.colorblind) g.fillStyle = pal.shard;
    g.shadowColor = g.fillStyle; g.shadowBlur = ghost ? 0 : 14 * pr.scale;
    g.beginPath();
    g.moveTo(0, -r); g.lineTo(r * 0.7, 0); g.lineTo(0, r); g.lineTo(-r * 0.7, 0);
    g.closePath(); g.fill();
    g.restore();
  }

  function drawPlayer() {
    var pal = palette();
    var p = S.player;
    var pr = proj(0);
    var x = W / 2 + p.x * laneOffset();
    var jh = (p.jumpH || 0) * 9;
    var baseY = pr.y - 6;
    var bodyH = p.slide > 0 ? 34 : 58;
    var bodyW = 30;
    var y = baseY - jh;
    var col = RR.cosmetics.playerColor || pal.accent;
    var trail = RR.cosmetics.trailColor || pal.glow;
    // trail
    g.save();
    g.globalAlpha = 0.5;
    for (var i = 1; i <= 5; i++) {
      g.fillStyle = trail; g.globalAlpha = 0.10 * (6 - i);
      g.beginPath();
      g.ellipse(x, y + bodyH * 0.3 + i * 6, bodyW * 0.5 * (1 - i * 0.08), 7, 0, 0, Math.PI * 2);
      g.fill();
    }
    g.restore();
    // body
    g.save();
    g.fillStyle = col;
    g.shadowColor = col; g.shadowBlur = 18;
    roundRect(x - bodyW / 2, y - bodyH, bodyW, bodyH, 7);
    g.fill();
    // dimension glow ring when phased
    if (S.dimension === 'umbra') {
      g.strokeStyle = pal.glow; g.lineWidth = 3; g.globalAlpha = 0.8;
      g.beginPath(); g.arc(x, y - bodyH * 0.5, bodyW, 0, Math.PI * 2); g.stroke();
    }
    // shield bubble
    if (S.shield) {
      g.strokeStyle = '#8effd1'; g.lineWidth = 3; g.globalAlpha = 0.7;
      g.beginPath(); g.arc(x, y - bodyH * 0.5, bodyW * 1.15, 0, Math.PI * 2); g.stroke();
    }
    g.restore();
  }

  function drawParticles() {
    for (var i = 0; i < S.particles.length; i++) {
      var p = S.particles[i];
      g.globalAlpha = Math.max(0, p.life / p.max);
      g.fillStyle = p.color;
      g.beginPath(); g.arc(p.x, p.y, p.r, 0, Math.PI * 2); g.fill();
    }
    g.globalAlpha = 1;
  }

  function render() {
    clearSky();
    drawRoad();
    // sort far->near
    var ents = [];
    S.obstacles.forEach(function (o) { ents.push({ z: o.z, kind: 'o', e: o }); });
    S.shards.forEach(function (s) { ents.push({ z: s.z, kind: 's', e: s }); });
    ents.sort(function (a, b) { return b.z - a.z; });
    ents.forEach(function (it) { it.kind === 'o' ? drawObstacle(it.e) : drawShard(it.e); });
    drawPlayer();
    drawParticles();
    // module render hooks (powerups, etc.)
    for (var i = 0; i < RR.renderHooks.length; i++) {
      try { RR.renderHooks[i](g, S, cam); } catch (e) {}
    }
    drawHUD();
  }

  function drawHUD() {
    var pal = palette();
    g.save();
    g.textBaseline = 'top';
    // score
    g.fillStyle = pal.text; g.font = '700 clamp(20px,5vw,34px) system-ui, sans-serif';
    g.fillText(Math.floor(S.score).toLocaleString(), 18, 16);
    g.font = '600 13px system-ui, sans-serif'; g.globalAlpha = 0.7;
    g.fillText('BEST ' + S.best.toLocaleString(), 18, 56); g.globalAlpha = 1;
    // shards (run)
    g.textAlign = 'right';
    g.font = '700 clamp(16px,4vw,24px) system-ui, sans-serif';
    g.fillStyle = pal.shard; g.shadowColor = pal.shard; g.shadowBlur = 10;
    g.fillText('◆ ' + S.shardsRun, W - 18, 18); g.shadowBlur = 0;
    g.textAlign = 'left';
    // combo
    if (S.combo > 1) {
      g.textAlign = 'center';
      g.fillStyle = pal.accent;
      g.font = '800 clamp(22px,6vw,40px) system-ui, sans-serif';
      g.globalAlpha = Math.min(1, S.comboTimer);
      g.fillText('x' + S.multiplier.toFixed(1) + '  COMBO ' + S.combo, W / 2, 22);
      g.globalAlpha = 1; g.textAlign = 'left';
    }
    // charge meter
    var cw = Math.min(W - 36, 320), cx = (W - cw) / 2, cy = H - 30;
    g.fillStyle = 'rgba(0,0,0,0.25)'; roundRect(cx, cy, cw, 12, 6); g.fill();
    var cg = g.createLinearGradient(cx, 0, cx + cw, 0);
    cg.addColorStop(0, pal.glow); cg.addColorStop(1, pal.accent);
    g.fillStyle = cg; roundRect(cx, cy, cw * S.charge, 12, 6); g.fill();
    if (S.riftLock > 0) { g.fillStyle = 'rgba(255,60,60,0.5)'; roundRect(cx, cy, cw, 12, 6); g.fill(); }
    g.fillStyle = pal.text; g.globalAlpha = 0.65; g.font = '600 11px system-ui';
    g.textAlign = 'center'; g.fillText('RIFT ENERGY — hold SPACE / touch-hold', W / 2, cy - 16);
    g.globalAlpha = 1; g.restore();
  }

  function roundRect(x, y, w, h, r) {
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

  // ----- main loop ----------------------------------------------------------
  var last = 0;
  function frame(ts) {
    var dt = last ? Math.min(0.05, (ts - last) / 1000) : 0.016;
    last = ts;
    update(dt);
    render();
    requestAnimationFrame(frame);
  }

  // ----- bootstrap ----------------------------------------------------------
  function resize() {
    DPR = Math.min(2, window.devicePixelRatio || 1);
    W = cv.clientWidth; H = cv.clientHeight;
    cv.width = W * DPR; cv.height = H * DPR;
    g.setTransform(DPR, 0, 0, DPR, 0, 0);
    S.W = W; S.H = H;
  }

  RR.boot = function () {
    cv = document.getElementById('game');
    g = cv.getContext('2d');
    RR.ctx = g; RR.canvas = cv;
    resize();
    window.addEventListener('resize', resize);
    bindTouch(cv);
    RR.emit('ready', {});
    requestAnimationFrame(frame);
  };

  RR.LANES = LANES;
  RR.getBest = getBest;
  RR.getBankShards = function () { return meta() && meta().getBankShards ? meta().getBankShards() : LS.get('bank', 0); };

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', RR.boot);
  } else { RR.boot(); }
})();
