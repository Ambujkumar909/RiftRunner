/* ============================================================================
 * RIFTRUNNER — meta.js
 * Persistence + progression module.
 *
 * Plugs into the existing window.RR namespace (created by core.js). Provides
 * RR.meta as the persistence override that core.js prefers over its built-in
 * localStorage fallback, plus a daily-challenge system and a local top-10
 * leaderboard.
 *
 * Design rules honored here:
 *   - Every localStorage access is wrapped in try/catch. We NEVER throw.
 *   - If storage is unavailable, all state lives in an in-memory mirror so the
 *     game still behaves correctly for the current session.
 *   - The sandbox may forbid Date.now() and even `new Date()`. We only ever
 *     touch dates inside try/catch and fall back to a stored day counter.
 *   - Storage keys reuse core's conventions: 'best' and 'bank' match the keys
 *     core's fallback writes, so progress is shared seamlessly. All keys are
 *     stored under the 'rr_' prefix by the LS helper below.
 *
 * Vanilla JS, ES5/ES2015, single IIFE. No script tags, no other files touched.
 * ========================================================================== */

(function () {
  'use strict';

  var RR = window.RR = window.RR || {};

  // ----- defensive localStorage helper + in-memory mirror ------------------
  // mem always holds the authoritative value for this session; LS is a
  // best-effort persistent backing store that may silently no-op.
  var mem = {};
  var LS = {
    get: function (k, d) {
      if (mem.hasOwnProperty(k)) return mem[k];
      try {
        var v = localStorage.getItem('rr_' + k);
        var parsed = v == null ? d : JSON.parse(v);
        mem[k] = parsed;
        return parsed;
      } catch (e) { return d; }
    },
    set: function (k, v) {
      mem[k] = v; // memory mirror first — this can never fail
      try { localStorage.setItem('rr_' + k, JSON.stringify(v)); } catch (e) {}
    }
  };

  // ----- daily-challenge definitions ---------------------------------------
  // A fixed rotating list. Each entry: kind drives which event advances it.
  //   track: 'rift' (umbra phases) | 'shard' | 'score' | 'combo'
  //   goal : target value;  reward: shards granted once when met.
  var CHALLENGES = [
    { id: 'phase',  track: 'rift',  goal: 50,    reward: 200, label: 'Phase {g} times' },
    { id: 'void',   track: 'shard', goal: 80,    reward: 250, label: 'Collect {g} void shards' },
    { id: 'score',  track: 'score', goal: 12000, reward: 300, label: 'Reach {g} score' },
    { id: 'combo',  track: 'combo', goal: 8,     reward: 220, label: 'Hit a x{g} combo' },
    { id: 'lumen',  track: 'shard', goal: 60,    reward: 240, label: 'Collect {g} void shards' }
  ];

  // ----- lifetime stats ----------------------------------------------------
  // { runs, totalShards, bestCombo, totalDistance }
  var stats = LS.get('stats', null);
  if (!stats || typeof stats !== 'object') {
    stats = { runs: 0, totalShards: 0, bestCombo: 0, totalDistance: 0 };
  }
  function saveStats() { LS.set('stats', stats); }

  // ----- daily state -------------------------------------------------------
  // Persisted shape:
  //   { stamp: <string>, index: <int>, progress: <int>, done: <bool>,
  //     bestComboToday: <int> }
  var daily = LS.get('daily', null);

  // Compute today's "stamp". Guarded because new Date()/toDateString() may be
  // forbidden in some sandboxes. On failure we return null and keep whatever
  // challenge is already active (no rotation that day).
  function todayStamp() {
    try { return new Date().toDateString(); } catch (e) { return null; }
  }

  // Pick / advance the daily challenge when the day changes.
  function ensureDaily() {
    if (!daily || typeof daily !== 'object') {
      // First ever run: start at challenge 0.
      daily = { stamp: null, index: 0, progress: 0, done: false, bestComboToday: 0 };
    }
    var stamp = todayStamp();
    if (stamp == null) {
      // Dates unavailable — keep current challenge, but make sure it's valid.
      if (daily.stamp == null) daily.stamp = LS.get('dayCounter', 'day0');
      return;
    }
    if (daily.stamp !== stamp) {
      // New day: rotate to the next challenge and reset progress.
      var nextIndex;
      if (daily.stamp == null) {
        nextIndex = daily.index || 0; // very first assignment keeps current pick
      } else {
        nextIndex = ((daily.index || 0) + 1) % CHALLENGES.length;
      }
      daily = {
        stamp: stamp,
        index: nextIndex,
        progress: 0,
        done: false,
        bestComboToday: 0
      };
      saveDaily();
    }
  }
  function saveDaily() { LS.set('daily', daily); }
  function currentChallenge() { return CHALLENGES[(daily && daily.index) || 0]; }

  ensureDaily();

  // Grant the reward exactly once when the goal is first reached.
  function maybeComplete() {
    if (daily.done) return;
    var c = currentChallenge();
    if (daily.progress >= c.goal) {
      daily.done = true;
      addShards(c.reward); // reward flows into the spendable bank
      saveDaily();
    }
  }

  // ----- core persistence overrides (RR.meta contract) ---------------------
  function getBest() { return LS.get('best', 0) || 0; }
  function setBest(n) { n = +n || 0; if (n > getBest()) LS.set('best', n); }

  function getBankShards() { return LS.get('bank', 0) || 0; }
  function addShards(n) {
    n = +n || 0;
    if (!n) return;
    LS.set('bank', Math.max(0, getBankShards() + n));
  }
  // Deduct from the bank if affordable; return whether the purchase succeeded.
  function spendShards(n) {
    n = +n || 0;
    if (n <= 0) return true;
    var bal = getBankShards();
    if (bal < n) return false;
    LS.set('bank', bal - n);
    return true;
  }

  function getStats() {
    return {
      runs: stats.runs,
      totalShards: stats.totalShards,
      bestCombo: stats.bestCombo,
      totalDistance: stats.totalDistance
    };
  }

  // Short human-readable progress string for the daily challenge.
  function getDailyText() {
    ensureDaily();
    var c = currentChallenge();
    var label = c.label.replace('{g}', c.goal);
    var shown = Math.min(daily.progress, c.goal);
    var tail = daily.done ? 'DONE ◆ +' + c.reward + ' earned'
                          : shown + '/' + c.goal + ' ◆ +' + c.reward + ' reward';
    return 'Daily: ' + label + ' — ' + tail;
  }

  // ----- local leaderboard (top 10) ----------------------------------------
  function getLeaderboard() {
    var lb = LS.get('leaderboard', []);
    return (lb && lb.length) ? lb.slice() : [];
  }
  function insertScore(score) {
    score = +score || 0;
    var lb = getLeaderboard();
    var dateStr;
    try { dateStr = new Date().toDateString(); } catch (e) { dateStr = ''; }
    lb.push({ score: score, date: dateStr });
    lb.sort(function (a, b) { return b.score - a.score; });
    if (lb.length > 10) lb = lb.slice(0, 10);
    LS.set('leaderboard', lb);
  }

  // ----- event wiring: advance daily progress + track stats ----------------
  // 'rift' — count phases INTO umbra only.
  RR.on('rift', function (p) {
    if (!p || p.dim !== 'umbra') return;
    ensureDaily();
    if (currentChallenge().track === 'rift' && !daily.done) {
      daily.progress++; saveDaily(); maybeComplete();
    }
  });

  // 'shard' — count collected shards (by dim; here all dims count toward goal).
  RR.on('shard', function (p) {
    if (!p) return;
    ensureDaily();
    if (currentChallenge().track === 'shard' && !daily.done) {
      daily.progress++; saveDaily(); maybeComplete();
    }
  });

  // 'dodge' — track best combo reached this run/day (and lifetime).
  RR.on('dodge', function (p) {
    if (!p) return;
    var combo = +p.combo || 0;
    ensureDaily();
    if (combo > daily.bestComboToday) {
      daily.bestComboToday = combo;
      if (currentChallenge().track === 'combo' && !daily.done) {
        daily.progress = combo; saveDaily(); maybeComplete();
      } else {
        saveDaily();
      }
    }
    if (combo > stats.bestCombo) { stats.bestCombo = combo; saveStats(); }
  });

  // 'gameover' — finalize the run: score goal check, leaderboard, stats.
  RR.on('gameover', function (p) {
    p = p || {};
    var score = +p.score || 0;
    var shards = +p.shards || 0;

    ensureDaily();
    // Score-based daily: take the best score seen.
    if (currentChallenge().track === 'score' && !daily.done) {
      if (score > daily.progress) { daily.progress = score; saveDaily(); }
      maybeComplete();
    }

    // Lifetime stats. totalDistance approximated from score (1 unit ≈ 1).
    stats.runs++;
    stats.totalShards += shards;
    stats.totalDistance += score;
    saveStats();

    // Best score (in case core didn't already persist it via setBest).
    if (score > getBest()) setBest(score);

    // Leaderboard insert.
    insertScore(score);
  });

  // ----- publish RR.meta ---------------------------------------------------
  RR.meta = {
    // core persistence override contract
    getBest: getBest,
    setBest: setBest,
    addShards: addShards,
    getBankShards: getBankShards,
    // shop / UI
    spendShards: spendShards,
    getStats: getStats,
    getDailyText: getDailyText,
    // leaderboard
    getLeaderboard: getLeaderboard
  };
})();
