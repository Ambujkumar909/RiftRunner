/* ============================================================================
 * RIFTRUNNER — audio.js
 * Fully self-contained WebAudio module. NO files, NO libraries, NO network.
 * Everything (music bed + SFX) is synthesized live: oscillators, noise buffers,
 * biquad filters and gain envelopes. Plugs into the window.RR event bus.
 *
 * Public API (also no-ops safely if WebAudio is unavailable):
 *   RR.audio.setVolume(v)   set master volume 0..1 (also writes RR.config)
 *   RR.audio.mute()         silence without losing the stored volume
 *   RR.audio.unmute()       restore stored volume
 *   RR.audio.isReady()      true once an AudioContext is live
 *
 * Design notes:
 *   - The AudioContext is created lazily (browsers require a user gesture), on
 *     the first 'start' event or the first window pointerdown/keydown.
 *   - Master volume is re-read from RR.config.masterVolume every time we touch
 *     the master gain, so runtime volume changes are always respected.
 *   - 'umbra' (Shadow) bends the music darker/wetter (lower filter, detune);
 *     'lumen' (Bright) opens it back up.
 * ========================================================================== */

(function () {
  'use strict';

  var RR = window.RR = window.RR || {};

  // ---- internal state -------------------------------------------------------
  var ctx = null;            // AudioContext (lazy)
  var master = null;         // master GainNode -> destination
  var musicGain = null;      // music bed sub-bus
  var musicFilter = null;    // shared lowpass that the rift bends
  var musicTimer = null;     // setInterval handle for the step sequencer
  var step = 0;              // sequencer position
  var muted = false;
  var lastVol = 0.8;         // remembered volume for mute/unmute
  var unavailable = false;   // set true if WebAudio init fails — everything no-ops

  // Synthwave-ish bass arpeggio (A minor-ish), in Hz. ~120 BPM, 8 steps/bar.
  var BPM = 120;
  var ARP = [110.0, 164.81, 220.0, 164.81, 130.81, 196.0, 261.63, 196.0]; // A2 E3 A3 E3 C3 G3 C4 G3
  var PAD = [220.0, 261.63, 329.63]; // A3 C4 E4 pad chord

  // ---- helpers --------------------------------------------------------------
  function now() { return ctx ? ctx.currentTime : 0; }

  function readVol() {
    var v = (RR.config && typeof RR.config.masterVolume === 'number') ? RR.config.masterVolume : 0.8;
    return Math.max(0, Math.min(1, v));
  }

  // Apply current config volume to the master gain (unless muted).
  function applyMasterVolume() {
    if (!master) return;
    var v = muted ? 0 : readVol();
    try { master.gain.setTargetAtTime(v, now(), 0.02); } catch (e) { master.gain.value = v; }
  }

  // Create a short white-noise buffer (reused for whooshes/impacts).
  var noiseBuf = null;
  function noise() {
    if (noiseBuf) return noiseBuf;
    var len = ctx.sampleRate * 1.0;
    noiseBuf = ctx.createBuffer(1, len, ctx.sampleRate);
    var d = noiseBuf.getChannelData(0);
    for (var i = 0; i < len; i++) d[i] = Math.random() * 2 - 1;
    return noiseBuf;
  }

  // ---- lazy context creation ------------------------------------------------
  function ensureCtx() {
    if (unavailable) return false;
    if (ctx) { if (ctx.state === 'suspended') { try { ctx.resume(); } catch (e) {} } return true; }
    try {
      var AC = window.AudioContext || window.webkitAudioContext;
      if (!AC) { unavailable = true; return false; }
      ctx = new AC();
      master = ctx.createGain();
      master.connect(ctx.destination);
      // music sub-bus: dedicated lowpass the rift can bend + gain for fades
      musicFilter = ctx.createBiquadFilter();
      musicFilter.type = 'lowpass';
      musicFilter.frequency.value = 1400;
      musicFilter.Q.value = 0.7;
      musicGain = ctx.createGain();
      musicGain.gain.value = 0; // raised when music starts
      musicFilter.connect(musicGain);
      musicGain.connect(master);
      applyMasterVolume();
      return true;
    } catch (e) {
      unavailable = true; ctx = null;
      return false;
    }
  }

  // ---- one quick voice (osc + gain envelope) --------------------------------
  function blip(opts) {
    if (!ensureCtx()) return;
    var t = now();
    var o = ctx.createOscillator();
    var gn = ctx.createGain();
    o.type = opts.type || 'sine';
    o.frequency.setValueAtTime(opts.f0, t);
    if (opts.f1 != null) o.frequency.exponentialRampToValueAtTime(Math.max(1, opts.f1), t + opts.dur);
    if (opts.detune) o.detune.value = opts.detune;
    var peak = opts.gain == null ? 0.3 : opts.gain;
    gn.gain.setValueAtTime(0.0001, t);
    gn.gain.exponentialRampToValueAtTime(peak, t + (opts.attack || 0.005));
    gn.gain.exponentialRampToValueAtTime(0.0001, t + opts.dur);
    var tail = gn;
    if (opts.filter) {
      var f = ctx.createBiquadFilter();
      f.type = opts.filter.type || 'lowpass';
      f.frequency.setValueAtTime(opts.filter.f0, t);
      if (opts.filter.f1 != null) f.frequency.exponentialRampToValueAtTime(Math.max(1, opts.filter.f1), t + opts.dur);
      o.connect(f); f.connect(gn);
    } else {
      o.connect(gn);
    }
    gn.connect(master);
    o.start(t); o.stop(t + opts.dur + 0.02);
  }

  // ---- noise whoosh (filtered sweep) ----------------------------------------
  function whoosh(opts) {
    if (!ensureCtx()) return;
    var t = now();
    var src = ctx.createBufferSource();
    src.buffer = noise();
    var f = ctx.createBiquadFilter();
    f.type = opts.type || 'bandpass';
    f.Q.value = opts.Q || 1.2;
    f.frequency.setValueAtTime(opts.f0, t);
    f.frequency.exponentialRampToValueAtTime(Math.max(40, opts.f1), t + opts.dur);
    var gn = ctx.createGain();
    var peak = opts.gain == null ? 0.25 : opts.gain;
    gn.gain.setValueAtTime(0.0001, t);
    gn.gain.exponentialRampToValueAtTime(peak, t + (opts.attack || 0.03));
    gn.gain.exponentialRampToValueAtTime(0.0001, t + opts.dur);
    src.connect(f); f.connect(gn); gn.connect(master);
    src.start(t); src.stop(t + opts.dur + 0.02);
  }

  // ---- music bed: layered bass arp + pad, driven by a step sequencer --------
  function musicTick() {
    if (!ctx) return;
    var t = now();
    var beat = 60 / BPM / 2; // eighth-note duration

    // Bass arp note routed through the bendable music filter.
    var bf = ARP[step % ARP.length];
    var o = ctx.createOscillator();
    var g = ctx.createGain();
    o.type = 'sawtooth';
    o.frequency.setValueAtTime(bf, t);
    g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(0.22, t + 0.01);
    g.gain.exponentialRampToValueAtTime(0.0001, t + beat * 0.9);
    o.connect(g); g.connect(musicFilter);
    o.start(t); o.stop(t + beat);

    // Soft pad chord swells once per bar (every 8 steps).
    if (step % 8 === 0) {
      for (var i = 0; i < PAD.length; i++) {
        var po = ctx.createOscillator();
        var pg = ctx.createGain();
        po.type = 'triangle';
        po.frequency.setValueAtTime(PAD[i], t);
        po.detune.value = (i - 1) * 4; // gentle chorus spread
        pg.gain.setValueAtTime(0.0001, t);
        pg.gain.exponentialRampToValueAtTime(0.05, t + beat * 2);
        pg.gain.exponentialRampToValueAtTime(0.0001, t + beat * 7);
        po.connect(pg); pg.connect(musicFilter);
        po.start(t); po.stop(t + beat * 8);
      }
    }

    // Light kick on the downbeats for drive.
    if (step % 4 === 0) {
      blip({ type: 'sine', f0: 120, f1: 45, dur: 0.16, gain: 0.4, attack: 0.004 });
    }
    step++;
  }

  function startMusic() {
    if (!ensureCtx()) return;
    step = 0;
    applyMasterVolume();
    // raise the music sub-bus smoothly
    try { musicGain.gain.cancelScheduledValues(now()); } catch (e) {}
    musicGain.gain.setTargetAtTime(0.5, now(), 0.4);
    if (musicTimer) clearInterval(musicTimer);
    var stepMs = (60 / BPM / 2) * 1000;
    musicTimer = setInterval(musicTick, stepMs);
    musicTick(); // play first step immediately
  }

  function stopMusic(fadeSec) {
    if (!ctx || !musicGain) return;
    var f = fadeSec == null ? 0.8 : fadeSec;
    try {
      musicGain.gain.cancelScheduledValues(now());
      musicGain.gain.setValueAtTime(musicGain.gain.value, now());
      musicGain.gain.setTargetAtTime(0.0001, now(), f / 3);
    } catch (e) {}
    if (musicTimer) {
      var handle = musicTimer; musicTimer = null;
      setTimeout(function () { clearInterval(handle); }, (f + 0.2) * 1000);
    }
  }

  // ---- rift: bend the music filter/detune per dimension ---------------------
  function applyDimension(dim) {
    if (!ctx || !musicFilter) return;
    var t = now();
    if (dim === 'umbra') {
      // darker + wetter: clamp highs down
      try { musicFilter.frequency.setTargetAtTime(520, t, 0.25); } catch (e) {}
      try { musicFilter.Q.setTargetAtTime(3.0, t, 0.25); } catch (e) {}
    } else {
      // bright + open
      try { musicFilter.frequency.setTargetAtTime(1600, t, 0.25); } catch (e) {}
      try { musicFilter.Q.setTargetAtTime(0.7, t, 0.25); } catch (e) {}
    }
  }

  // ---- event wiring ---------------------------------------------------------
  RR.on('ready', function () { /* defer context to first gesture/start */ });

  RR.on('start', function () {
    if (!ensureCtx()) return;
    applyDimension('lumen');
    startMusic();
  });

  RR.on('rift', function (d) {
    if (!ensureCtx()) return;
    var dim = d && d.dim === 'umbra' ? 'umbra' : 'lumen';
    // swooshy filter-sweep phase sound — direction depends on dimension
    if (dim === 'umbra') {
      whoosh({ type: 'lowpass', f0: 3200, f1: 220, Q: 1.0, dur: 0.5, gain: 0.3 });
      blip({ type: 'sawtooth', f0: 440, f1: 110, dur: 0.45, gain: 0.18, filter: { f0: 1800, f1: 300 } });
    } else {
      whoosh({ type: 'highpass', f0: 300, f1: 3600, Q: 1.0, dur: 0.45, gain: 0.28 });
      blip({ type: 'sawtooth', f0: 220, f1: 660, dur: 0.4, gain: 0.16, filter: { f0: 600, f1: 3200 } });
    }
    applyDimension(dim);
  });

  RR.on('dodge', function (d) {
    var combo = (d && d.combo) || 1;
    // pitch climbs with combo, capped so it never gets shrill
    var f = 520 + Math.min(combo, 40) * 38;
    blip({ type: 'square', f0: f, f1: f * 1.5, dur: 0.14, gain: 0.18, attack: 0.004 });
  });

  RR.on('shard', function (d) {
    var umbra = d && d.dim === 'umbra';
    // bright coin/chime: two stacked partials; umbra cooler, lumen warmer
    var base = umbra ? 1320 : 990;
    var type = umbra ? 'triangle' : 'sine';
    blip({ type: type, f0: base, dur: 0.18, gain: 0.22, attack: 0.003 });
    blip({ type: type, f0: base * 1.5, dur: 0.22, gain: 0.14, attack: 0.003 });
  });

  RR.on('jump', function () {
    whoosh({ type: 'bandpass', f0: 400, f1: 1700, Q: 1.4, dur: 0.22, gain: 0.18 });
  });

  RR.on('slide', function () {
    whoosh({ type: 'lowpass', f0: 900, f1: 180, Q: 1.0, dur: 0.3, gain: 0.22 });
  });

  RR.on('crash', function () {
    if (!ensureCtx()) return;
    // impact: noise burst + descending detuned tone
    whoosh({ type: 'lowpass', f0: 1800, f1: 60, Q: 0.8, dur: 0.5, gain: 0.5 });
    blip({ type: 'sawtooth', f0: 220, f1: 40, dur: 0.7, gain: 0.3, detune: 0 });
    blip({ type: 'sawtooth', f0: 220, f1: 40, dur: 0.7, gain: 0.25, detune: 18 });
  });

  RR.on('gameover', function () {
    stopMusic(1.0);
  });

  // ---- mobile/Safari: resume suspended context on first gesture -------------
  function resumeOnce() {
    ensureCtx();
    window.removeEventListener('pointerdown', resumeOnce);
    window.removeEventListener('keydown', resumeOnce);
    window.removeEventListener('touchstart', resumeOnce);
  }
  window.addEventListener('pointerdown', resumeOnce, { once: true });
  window.addEventListener('keydown', resumeOnce, { once: true });
  window.addEventListener('touchstart', resumeOnce, { once: true });

  // ---- public API -----------------------------------------------------------
  RR.audio = {
    setVolume: function (v) {
      if (typeof v === 'number' && isFinite(v)) {
        v = Math.max(0, Math.min(1, v));
        if (RR.config) RR.config.masterVolume = v;
        lastVol = v;
        if (v > 0) muted = false;
        applyMasterVolume();
      }
    },
    mute: function () {
      if (!muted) { lastVol = readVol(); muted = true; applyMasterVolume(); }
    },
    unmute: function () {
      muted = false;
      if (RR.config && readVol() === 0) RR.config.masterVolume = lastVol || 0.8;
      applyMasterVolume();
    },
    isReady: function () { return !!ctx && !unavailable; }
  };
})();
