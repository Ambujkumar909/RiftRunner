/* ============================================================================
 * RIFTRUNNER — cosmetics.js
 * The COSMETIC CATALOG (runner skins, trails, hoverboards) as data, plus the
 * apply / ownership / equip / crate-roll logic.
 *
 * Consumed by: the shop module (reads catalog, calls equip/own/rollCrate)
 * Read by:     the renderer in core.js, which reads these live and mutable props
 *              to recolor the runner, its trail, and the hoverboard:
 *                  RR.cosmetics.playerColor   (CSS color | null = palette default)
 *                  RR.cosmetics.trailColor    (CSS color | null)
 *                  RR.cosmetics.boardColor    (CSS color | null)
 *
 * Public surface added to window.RR:
 *   RR.cosmeticsCatalog            array of item objects (see shape below)
 *   RR.cosmetics.owned             Set of owned item ids (persisted: rr_owned)
 *   RR.cosmetics.crateOdds         { common, rare, epic, legendary } — TRANSPARENT
 *   RR.cosmetics.equip(id)         equip item, set color, persist (rr_equipped)
 *   RR.cosmetics.own(id)           mark owned + persist
 *   RR.cosmetics.isOwned(id)       -> bool
 *   RR.cosmetics.rollCrate()       -> a catalog item (flagged .duplicate if owned)
 *
 * Item shape:
 *   { id, name, type:'skin'|'trail'|'board',
 *     rarity:'common'|'rare'|'epic'|'legendary',
 *     playerColor?, trailColor?, boardColor?,
 *     preview  (CSS gradient/color for UI swatches) }
 *
 * Everything is defensive: localStorage is always wrapped, nothing throws, and
 * if storage is unavailable the state simply lives in memory for the session.
 * ========================================================================== */

(function () {
  'use strict';

  var RR = window.RR = window.RR || {};
  // core may not have run yet; keep whatever colors are already set.
  RR.cosmetics = RR.cosmetics || { playerColor: null, trailColor: null, boardColor: null };

  // ----- neon palette language ---------------------------------------------
  // Brand anchors: lumen gold, umbra magenta, rift cyan — plus tasteful extras.
  var GOLD = '#ffcf5c', MAGENTA = '#ff36c8', CYAN = '#7cf7ff';
  var MINT = '#8effd1', VIOLET = '#9b6bff', EMBER = '#ff7a3c';
  var ICE = '#bfe9ff', LIME = '#b6ff5c', ROSE = '#ff6b9d', VOID = '#1a0b33';

  function grad(a, b) { return 'linear-gradient(135deg,' + a + ',' + b + ')'; }

  // ----- the catalog --------------------------------------------------------
  // `starter:true` items are free and owned by default; one per type is equipped
  // initially so the game looks intentional even with zero purchases.
  var CATALOG = [
    // ---- SKINS (runner body color) ----
    { id: 'skin_default',  name: 'Drifter',        type: 'skin', rarity: 'common',   starter: true, playerColor: null,    preview: grad(GOLD, MAGENTA) },
    { id: 'skin_lumen',    name: 'Lumen Knight',   type: 'skin', rarity: 'common',                  playerColor: GOLD,    preview: grad(GOLD, '#fff1bd') },
    { id: 'skin_umbra',    name: 'Umbra Phantom',  type: 'skin', rarity: 'rare',                    playerColor: MAGENTA, preview: grad(MAGENTA, VOID) },
    { id: 'skin_glacier',  name: 'Glacier',        type: 'skin', rarity: 'rare',                    playerColor: ICE,     preview: grad(ICE, CYAN) },
    { id: 'skin_prism',    name: 'Prism Walker',   type: 'skin', rarity: 'legendary',               playerColor: VIOLET,  preview: 'linear-gradient(135deg,' + GOLD + ',' + MAGENTA + ',' + CYAN + ')' },

    // ---- TRAILS (motion trail color) ----
    { id: 'trail_default', name: 'Vapor',          type: 'trail', rarity: 'common',   starter: true, trailColor: null,    preview: grad('#fff1bd', CYAN) },
    { id: 'trail_cyan',    name: 'Rift Wake',      type: 'trail', rarity: 'common',                  trailColor: CYAN,    preview: grad(CYAN, '#3aa0ff') },
    { id: 'trail_ember',   name: 'Ember Streak',   type: 'trail', rarity: 'rare',                    trailColor: EMBER,   preview: grad(EMBER, GOLD) },
    { id: 'trail_mint',    name: 'Aurora',         type: 'trail', rarity: 'epic',                    trailColor: MINT,    preview: grad(MINT, CYAN) },
    { id: 'trail_rose',    name: 'Stardust',       type: 'trail', rarity: 'legendary',               trailColor: ROSE,    preview: 'linear-gradient(135deg,' + ROSE + ',' + VIOLET + ',' + CYAN + ')' },

    // ---- BOARDS (hoverboard color) ----
    { id: 'board_default', name: 'Standard Issue', type: 'board', rarity: 'common',   starter: true, boardColor: null,    preview: grad('#3a4a66', CYAN) },
    { id: 'board_gold',    name: 'Sunforged',      type: 'board', rarity: 'rare',                    boardColor: GOLD,    preview: grad(GOLD, EMBER) },
    { id: 'board_lime',    name: 'Toxic Glide',    type: 'board', rarity: 'epic',                    boardColor: LIME,    preview: grad(LIME, MINT) },
    { id: 'board_void',    name: 'Voidrunner',     type: 'board', rarity: 'legendary',               boardColor: VIOLET,  preview: grad(VIOLET, MAGENTA) }
  ];
  RR.cosmeticsCatalog = CATALOG;

  function byId(id) {
    for (var i = 0; i < CATALOG.length; i++) if (CATALOG[i].id === id) return CATALOG[i];
    return null;
  }

  // ----- defensive persistence ---------------------------------------------
  // Never throws. Falls back to in-memory state if localStorage is unavailable.
  function lsGet(key) {
    try { return localStorage.getItem(key); } catch (e) { return null; }
  }
  function lsSet(key, value) {
    try { localStorage.setItem(key, value); } catch (e) { /* keep state in memory */ }
  }

  // ----- ownership ----------------------------------------------------------
  var owned = new Set();
  // starter items are ALWAYS owned, regardless of (or before) storage.
  CATALOG.forEach(function (it) { if (it.starter) owned.add(it.id); });

  function loadOwned() {
    var raw = lsGet('rr_owned');
    if (!raw) return;
    try {
      var arr = JSON.parse(raw);
      if (Array.isArray(arr)) arr.forEach(function (id) { if (byId(id)) owned.add(id); });
    } catch (e) { /* corrupt blob — ignore, starters still owned */ }
  }
  function saveOwned() {
    var arr = [];
    owned.forEach(function (id) { arr.push(id); });
    try { lsSet('rr_owned', JSON.stringify(arr)); } catch (e) {}
  }

  function isOwned(id) { return owned.has(id); }
  function own(id) {
    if (!byId(id)) return false;
    owned.add(id);
    saveOwned();
    return true;
  }

  // ----- equip --------------------------------------------------------------
  // equipped: one item id per type. Persisted as a small map in rr_equipped.
  var equipped = { skin: null, trail: null, board: null };

  function applyItem(item) {
    if (!item) return;
    // Only the property relevant to the type is touched; null restores default.
    if (item.type === 'skin')  RR.cosmetics.playerColor = item.playerColor != null ? item.playerColor : null;
    if (item.type === 'trail') RR.cosmetics.trailColor  = item.trailColor  != null ? item.trailColor  : null;
    if (item.type === 'board') RR.cosmetics.boardColor  = item.boardColor  != null ? item.boardColor  : null;
  }

  function equip(id) {
    var item = byId(id);
    if (!item) return false;
    // can't equip what you don't own (auto-grant starters as a courtesy).
    if (!owned.has(id)) { if (item.starter) owned.add(id); else return false; }
    equipped[item.type] = id;
    applyItem(item);
    saveEquipped();
    return true;
  }

  function saveEquipped() {
    try { lsSet('rr_equipped', JSON.stringify(equipped)); } catch (e) {}
  }
  function loadEquipped() {
    var raw = lsGet('rr_equipped');
    if (raw) {
      try {
        var m = JSON.parse(raw);
        if (m && typeof m === 'object') {
          ['skin', 'trail', 'board'].forEach(function (t) {
            if (m[t] && byId(m[t])) equipped[t] = m[t];
          });
        }
      } catch (e) { /* ignore corrupt blob */ }
    }
    // default any unset type to its starter so appearance is always defined.
    ['skin', 'trail', 'board'].forEach(function (t) {
      if (!equipped[t]) {
        for (var i = 0; i < CATALOG.length; i++) {
          if (CATALOG[i].type === t && CATALOG[i].starter) { equipped[t] = CATALOG[i].id; break; }
        }
      }
    });
  }

  // re-apply all equipped items to RR.cosmetics (used on load + 'ready' net).
  function applyEquipped() {
    ['skin', 'trail', 'board'].forEach(function (t) {
      if (equipped[t]) applyItem(byId(equipped[t]));
    });
  }

  // ----- crate roll ---------------------------------------------------------
  // TRANSPARENCY IS MANDATORY: these exact odds are exposed for the shop to
  // display to players. They sum to 1.00.
  var crateOdds = { common: 0.60, rare: 0.27, epic: 0.10, legendary: 0.03 };

  function pickRarity() {
    var r = Math.random();           // allowed; never Date.now()/new Date()
    var acc = 0;
    var order = ['common', 'rare', 'epic', 'legendary'];
    for (var i = 0; i < order.length; i++) {
      acc += crateOdds[order[i]];
      if (r < acc) return order[i];
    }
    return 'common'; // float-rounding safety net
  }

  function rollCrate() {
    var rarity = pickRarity();
    var pool = CATALOG.filter(function (it) { return it.rarity === rarity; });
    // fall back to the whole catalog if a tier somehow has no items.
    if (!pool.length) pool = CATALOG.slice();
    var item = pool[(Math.random() * pool.length) | 0];

    if (isOwned(item.id)) {
      // Dupe: do NOT re-add; flag so the shop converts it to a shard refund.
      // Return a shallow copy so the flag never leaks onto the catalog object.
      var copy = {};
      for (var k in item) if (item.hasOwnProperty(k)) copy[k] = item[k];
      copy.duplicate = true;
      return copy;
    }
    // New unlock: grant + persist before returning.
    own(item.id);
    return item;
  }

  // ----- wire up the public API --------------------------------------------
  RR.cosmetics.owned     = owned;
  RR.cosmetics.crateOdds = crateOdds;
  RR.cosmetics.equipped  = equipped;       // handy for shop "currently equipped" UI
  RR.cosmetics.isOwned   = isOwned;
  RR.cosmetics.own       = own;
  RR.cosmetics.equip     = equip;
  RR.cosmetics.rollCrate = rollCrate;

  // ----- boot ---------------------------------------------------------------
  // Load persisted state and apply equipped cosmetics immediately so they take
  // effect on script load (renderer reads RR.cosmetics live).
  loadOwned();
  loadEquipped();
  applyEquipped();

  // Safety net: if core constructs/resets RR.cosmetics after us, re-apply on
  // 'ready'. RR.on may not exist if cosmetics.js loads before core.js.
  if (typeof RR.on === 'function') {
    RR.on('ready', function () {
      // core's freshState doesn't touch RR.cosmetics, but be safe regardless.
      RR.cosmetics.owned     = owned;
      RR.cosmetics.crateOdds = crateOdds;
      RR.cosmetics.equipped  = equipped;
      RR.cosmetics.isOwned   = isOwned;
      RR.cosmetics.own       = own;
      RR.cosmetics.equip     = equip;
      RR.cosmetics.rollCrate = rollCrate;
      applyEquipped();
    });
  }
})();
