/* =====================================================================
 * RiftRunner — SETTINGS overlay
 * ---------------------------------------------------------------------
 * Self-contained module. Plugs into the global `window.RR`:
 *   - reads / mutates RR.config = { colorblind, masterVolume, startSpeed, sens }
 *   - exposes RR.openSettings() / RR.closeSettings()  (index.html calls open)
 *   - persists the keys we manage to localStorage ("rr_config", try/catch)
 *   - re-applies persisted config on load (merge — never clobber core keys)
 *
 * Vanilla JS, no libraries. Defensive throughout: never throws, feature-
 * detects RR.audio, all storage access wrapped. Creates its own DOM + CSS
 * (unique "rrset-" prefix) so it never clashes with index.html / shop.js.
 * ===================================================================== */
(function () {
  'use strict';

  var RR = (window.RR = window.RR || {});
  // Core normally sets this; guard in case settings.js loads first.
  RR.config = RR.config || { colorblind: false, masterVolume: 0.8, startSpeed: 9, sens: 1 };

  var STORE_KEY = 'rr_config';
  // Only these keys are owned by the settings UI; we never persist/override others.
  var OWNED = ['colorblind', 'masterVolume', 'startSpeed', 'sens'];
  var SPEEDS = { chill: 7, normal: 9, intense: 12 };

  var root = null; // the overlay element (built lazily)

  /* ---------- persistence -------------------------------------------- */

  function load() {
    // Read persisted config and merge ONLY the keys we manage.
    try {
      var raw = window.localStorage.getItem(STORE_KEY);
      if (!raw) return;
      var saved = JSON.parse(raw) || {};
      OWNED.forEach(function (k) {
        if (typeof saved[k] !== 'undefined') RR.config[k] = saved[k];
      });
    } catch (e) { /* storage unavailable / corrupt — ignore, use defaults */ }
  }

  function save() {
    try {
      var out = {};
      OWNED.forEach(function (k) { out[k] = RR.config[k]; });
      window.localStorage.setItem(STORE_KEY, JSON.stringify(out));
    } catch (e) { /* quota / private mode — silently skip */ }
  }

  function applyVolume() {
    // Push current volume into the audio engine if it is present.
    if (RR.audio && typeof RR.audio.setVolume === 'function') {
      try { RR.audio.setVolume(RR.config.masterVolume); } catch (e) {}
    }
  }

  /* ---------- styles -------------------------------------------------- */

  function injectStyle() {
    if (document.getElementById('rrset-style')) return;
    var css =
      '.rrset-backdrop{position:fixed;inset:0;z-index:9000;display:none;' +
      'background:rgba(4,4,12,.78);backdrop-filter:blur(3px);' +
      'align-items:flex-start;justify-content:center;overflow-y:auto;' +
      '-webkit-overflow-scrolling:touch;font-family:system-ui,Segoe UI,Roboto,sans-serif}' +
      '.rrset-backdrop.rrset-open{display:flex}' +
      '.rrset-panel{width:min(440px,94vw);margin:max(16px,4vh) 12px;box-sizing:border-box;' +
      'background:linear-gradient(160deg,#0b0b18,#070710);border:1px solid #2a2a44;' +
      'border-radius:16px;box-shadow:0 0 0 1px rgba(124,247,255,.08),0 18px 60px rgba(0,0,0,.6);' +
      'padding:18px 18px 22px;color:#e8e8f4}' +
      '.rrset-head{display:flex;align-items:center;justify-content:space-between;margin-bottom:6px}' +
      '.rrset-title{font-size:20px;font-weight:800;letter-spacing:.06em;' +
      'background:linear-gradient(90deg,#ffcf5c,#ff36c8,#7cf7ff);' +
      '-webkit-background-clip:text;background-clip:text;color:transparent}' +
      '.rrset-x{appearance:none;background:transparent;border:0;color:#9aa;font-size:22px;' +
      'cursor:pointer;line-height:1;padding:4px 8px;border-radius:8px}' +
      '.rrset-x:hover{color:#ff36c8;background:rgba(255,54,200,.08)}' +
      '.rrset-row{margin:16px 0}' +
      '.rrset-label{display:flex;justify-content:space-between;align-items:baseline;' +
      'font-size:13px;letter-spacing:.04em;color:#cfcfe6;margin-bottom:7px;text-transform:uppercase}' +
      '.rrset-val{color:#7cf7ff;font-weight:700;font-variant-numeric:tabular-nums}' +
      '.rrset-range{width:100%;-webkit-appearance:none;appearance:none;height:6px;border-radius:6px;' +
      'background:linear-gradient(90deg,#ff36c8,#7cf7ff);outline:none;cursor:pointer}' +
      '.rrset-range::-webkit-slider-thumb{-webkit-appearance:none;width:20px;height:20px;border-radius:50%;' +
      'background:#ffcf5c;border:2px solid #0b0b18;box-shadow:0 0 8px rgba(255,207,92,.7);cursor:pointer}' +
      '.rrset-range::-moz-range-thumb{width:20px;height:20px;border-radius:50%;background:#ffcf5c;' +
      'border:2px solid #0b0b18;box-shadow:0 0 8px rgba(255,207,92,.7);cursor:pointer}' +
      /* toggle */
      '.rrset-toggle{position:relative;width:52px;height:28px;border-radius:999px;border:1px solid #2a2a44;' +
      'background:#14141f;cursor:pointer;transition:.18s;flex:0 0 auto}' +
      '.rrset-toggle::after{content:"";position:absolute;top:2px;left:2px;width:22px;height:22px;border-radius:50%;' +
      'background:#9aa;transition:.18s}' +
      '.rrset-toggle.rrset-on{background:linear-gradient(90deg,#ff36c8,#7cf7ff);border-color:transparent}' +
      '.rrset-toggle.rrset-on::after{left:26px;background:#0b0b18}' +
      '.rrset-flex{display:flex;align-items:center;justify-content:space-between;gap:12px}' +
      /* segmented */
      '.rrset-seg{display:flex;gap:6px}' +
      '.rrset-seg button{flex:1;appearance:none;cursor:pointer;padding:9px 4px;border-radius:10px;' +
      'border:1px solid #2a2a44;background:#12121d;color:#bbc;font-weight:700;font-size:13px;transition:.15s}' +
      '.rrset-seg button.rrset-active{border-color:#ffcf5c;color:#0b0b18;' +
      'background:linear-gradient(180deg,#ffe39a,#ffcf5c);box-shadow:0 0 12px rgba(255,207,92,.45)}' +
      '.rrset-hint{font-size:11px;color:#7a7a94;margin-top:6px}' +
      /* legend / ethics / reset */
      '.rrset-card{margin-top:18px;padding:13px 14px;border:1px solid #23233a;border-radius:12px;background:#0a0a14}' +
      '.rrset-card h4{margin:0 0 8px;font-size:12px;letter-spacing:.08em;color:#ffcf5c;text-transform:uppercase}' +
      '.rrset-legend{font-size:13px;line-height:1.7;color:#c8c8dc}' +
      '.rrset-legend b{color:#7cf7ff}' +
      '.rrset-ethics{margin-top:14px;font-size:12px;line-height:1.5;color:#8f8fb0;text-align:center;font-style:italic}' +
      '.rrset-reset{margin-top:16px;width:100%;appearance:none;cursor:pointer;padding:11px;border-radius:10px;' +
      'border:1px solid #5a2a3a;background:transparent;color:#ff7aa8;font-weight:700;font-size:13px;letter-spacing:.04em}' +
      '.rrset-reset:hover{background:rgba(255,54,200,.1);border-color:#ff36c8}';
    var s = document.createElement('style');
    s.id = 'rrset-style';
    s.textContent = css;
    document.head.appendChild(s);
  }

  /* ---------- small DOM helpers -------------------------------------- */

  function el(tag, cls, html) {
    var n = document.createElement(tag);
    if (cls) n.className = cls;
    if (html != null) n.innerHTML = html;
    return n;
  }

  /* ---------- build the overlay (once) ------------------------------- */

  function build() {
    if (root) return root;
    injectStyle();

    root = el('div', 'rrset-backdrop');
    var panel = el('div', 'rrset-panel');
    root.appendChild(panel);

    // Header ----------------------------------------------------------
    var head = el('div', 'rrset-head');
    head.appendChild(el('div', 'rrset-title', 'SETTINGS'));
    var x = el('button', 'rrset-x', '&#10005;');
    x.setAttribute('aria-label', 'Close');
    x.onclick = close;
    head.appendChild(x);
    panel.appendChild(head);

    /* 1) Master Volume (0..100 -> 0..1) */
    var volRow = el('div', 'rrset-row');
    var volVal = el('span', 'rrset-val');
    var volLbl = el('div', 'rrset-label', 'Master Volume');
    volLbl.appendChild(volVal);
    var vol = el('input', 'rrset-range');
    vol.type = 'range'; vol.min = 0; vol.max = 100; vol.step = 1;
    function setVolLabel(p) { volVal.textContent = p + '%'; }
    vol.oninput = function () {
      var p = parseInt(vol.value, 10) || 0;
      RR.config.masterVolume = p / 100;
      setVolLabel(p);
      applyVolume();
      save();
    };
    volRow.appendChild(volLbl); volRow.appendChild(vol);
    panel.appendChild(volRow);

    /* 2) Colorblind toggle */
    var cbRow = el('div', 'rrset-row');
    var cbFlex = el('div', 'rrset-flex');
    cbFlex.appendChild(el('div', 'rrset-label', 'Colorblind Mode'));
    var cbT = el('div', 'rrset-toggle');
    cbT.setAttribute('role', 'switch');
    cbT.onclick = function () {
      RR.config.colorblind = !RR.config.colorblind;
      cbT.classList.toggle('rrset-on', RR.config.colorblind);
      save();
    };
    cbFlex.appendChild(cbT);
    cbRow.appendChild(cbFlex);
    cbRow.appendChild(el('div', 'rrset-hint', 'Blue / orange safe palette for obstacles & shards.'));
    panel.appendChild(cbRow);

    /* 3) Touch sensitivity (0.6 .. 1.6) */
    var senRow = el('div', 'rrset-row');
    var senVal = el('span', 'rrset-val');
    var senLbl = el('div', 'rrset-label', 'Touch Sensitivity');
    senLbl.appendChild(senVal);
    var sen = el('input', 'rrset-range');
    sen.type = 'range'; sen.min = 0.6; sen.max = 1.6; sen.step = 0.05;
    sen.oninput = function () {
      var v = parseFloat(sen.value) || 1;
      RR.config.sens = v;
      senVal.textContent = v.toFixed(2) + '×';
      save();
    };
    senRow.appendChild(senLbl); senRow.appendChild(sen);
    senRow.appendChild(el('div', 'rrset-hint', 'Lower = swipe further to change lane.'));
    panel.appendChild(senRow);

    /* 4) Difficulty / start speed — 3-way segmented */
    var difRow = el('div', 'rrset-row');
    difRow.appendChild(el('div', 'rrset-label', 'Difficulty'));
    var seg = el('div', 'rrset-seg');
    var segBtns = {};
    [['chill', 'Chill'], ['normal', 'Normal'], ['intense', 'Intense']].forEach(function (pair) {
      var key = pair[0];
      var b = el('button', null, pair[1]);
      b.onclick = function () {
        RR.config.startSpeed = SPEEDS[key];
        syncSeg();
        save();
      };
      segBtns[key] = b;
      seg.appendChild(b);
    });
    function syncSeg() {
      Object.keys(segBtns).forEach(function (k) {
        segBtns[k].classList.toggle('rrset-active', SPEEDS[k] === RR.config.startSpeed);
      });
    }
    difRow.appendChild(seg);
    difRow.appendChild(el('div', 'rrset-hint', 'Applies to your NEXT run.'));
    panel.appendChild(difRow);

    /* 5) How to play + ethics */
    var legend = el('div', 'rrset-card');
    legend.appendChild(el('h4', null, 'How to play'));
    legend.appendChild(el('div', 'rrset-legend',
      '<b>Swipe ← / →</b> change lanes<br>' +
      '<b>Swipe ↑</b> jump &nbsp;&middot;&nbsp; <b>Swipe ↓</b> slide<br>' +
      '<b>Hold</b> to charge the RIFT and phase through danger.'));
    panel.appendChild(legend);
    panel.appendChild(el('div', 'rrset-ethics',
      'Cosmetic-only crates. Earned currency. No real-money loot boxes.'));

    /* 6) Reset progress */
    var reset = el('button', 'rrset-reset', 'Reset progress');
    reset.onclick = resetProgress;
    panel.appendChild(reset);

    // Backdrop click closes (but clicks inside the panel do not).
    root.addEventListener('mousedown', function (ev) { if (ev.target === root) close(); });

    document.body.appendChild(root);

    // Expose refresh so open() can sync widgets to live config.
    root._rrSync = function () {
      var p = Math.round((RR.config.masterVolume || 0) * 100);
      vol.value = p; setVolLabel(p);
      cbT.classList.toggle('rrset-on', !!RR.config.colorblind);
      var s = typeof RR.config.sens === 'number' ? RR.config.sens : 1;
      sen.value = s; senVal.textContent = s.toFixed(2) + '×';
      syncSeg();
    };

    return root;
  }

  /* ---------- reset progress ----------------------------------------- */

  function resetProgress() {
    if (!window.confirm('Reset all RiftRunner progress? This cannot be undone.')) return;
    try {
      var kill = [];
      for (var i = 0; i < window.localStorage.length; i++) {
        var k = window.localStorage.key(i);
        if (k && k.indexOf('rr_') === 0) kill.push(k);
      }
      kill.forEach(function (k) {
        try { window.localStorage.removeItem(k); } catch (e) {}
      });
    } catch (e) { /* storage unavailable — nothing to clear */ }
    // Re-seed defaults so the live session stays valid.
    RR.config.colorblind = false;
    RR.config.masterVolume = 0.8;
    RR.config.startSpeed = 9;
    RR.config.sens = 1;
    applyVolume();
    save();
    if (root && root._rrSync) root._rrSync();
  }

  /* ---------- open / close / keyboard -------------------------------- */

  function onKey(ev) {
    if (ev.key === 'Escape' || ev.keyCode === 27) close();
  }

  function open() {
    try {
      build();
      if (root._rrSync) root._rrSync();
      root.classList.add('rrset-open');
      document.addEventListener('keydown', onKey);
    } catch (e) { /* never throw out of the public API */ }
  }

  function close() {
    try {
      if (root) root.classList.remove('rrset-open');
      document.removeEventListener('keydown', onKey);
      save();
    } catch (e) {}
  }

  /* ---------- boot ---------------------------------------------------- */

  load();        // merge persisted owned-keys into RR.config
  applyVolume(); // push volume to audio engine if it is already up

  RR.openSettings = open;
  RR.closeSettings = close;
})();
