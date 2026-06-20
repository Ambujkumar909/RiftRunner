/* ============================================================================
 * RIFTRUNNER — shop.js
 * The SHOP overlay: the ethical "Rift Crate" gacha + the cosmetics store.
 *
 * Plugs into window.RR (created by core.js). Builds its own DOM overlay and a
 * scoped <style> block (prefix: rrshop-) so it never clashes with index.html.
 * Exposes RR.openShop() / RR.closeShop(); index.html calls RR.openShop().
 *
 * ETHICS (non-negotiable — this game skews young):
 *   - Currency is SHARDS only, earned by playing. No real money, no cash UI.
 *   - Crate odds are shown on screen, exactly, before the player spends.
 *   - Cosmetic only — purchases NEVER affect gameplay.
 *
 * Defensive throughout: every dependency is feature-detected, every storage
 * access is wrapped, and nothing here is allowed to throw. Vanilla JS, IIFE,
 * no libraries. This file is self-contained and edits no other file.
 * ========================================================================== */

(function () {
  'use strict';

  var RR = window.RR = window.RR || {};

  var CRATE_PRICE = 150;            // shards per Rift Crate
  var DUPE_REFUND_RATE = 0.30;      // duplicate pull refunds 30% of price
  var STYLE_ID = 'rrshop-style';
  var ROOT_ID = 'rrshop-root';

  // Per-rarity direct-buy prices (shards). Lets players target a cosmetic
  // without gambling — strictly an alternative to the crate, never required.
  var DIRECT_PRICE = { common: 120, rare: 300, epic: 700, legendary: 1500 };

  // Rarity accent colors (matches the game's neon palette).
  var RARITY_COLOR = {
    common: '#9fb0c9', rare: '#7cf7ff', epic: '#c08bff', legendary: '#ffcf5c'
  };
  var RARITY_ORDER = { common: 0, rare: 1, epic: 2, legendary: 3 };

  // --- defensive currency layer -------------------------------------------
  // Prefer RR.meta; otherwise manage an integer in localStorage 'rr_bank' so
  // we stay consistent with meta.js's key convention.
  function lsBankGet() {
    try {
      var v = localStorage.getItem('rr_bank');
      return v == null ? 0 : (parseInt(JSON.parse(v), 10) || 0);
    } catch (e) { return 0; }
  }
  function lsBankSet(n) {
    try { localStorage.setItem('rr_bank', JSON.stringify(Math.max(0, n | 0))); } catch (e) {}
  }
  function getBank() {
    try {
      if (RR.meta && typeof RR.meta.getBankShards === 'function') return +RR.meta.getBankShards() || 0;
    } catch (e) {}
    return lsBankGet();
  }
  function spend(n) {
    n = +n || 0;
    try {
      if (RR.meta && typeof RR.meta.spendShards === 'function') return !!RR.meta.spendShards(n);
    } catch (e) {}
    var b = lsBankGet();
    if (b < n) return false;
    lsBankSet(b - n);
    return true;
  }
  function add(n) {
    n = +n || 0;
    try {
      if (RR.meta && typeof RR.meta.addShards === 'function') { RR.meta.addShards(n); return; }
    } catch (e) {}
    lsBankSet(lsBankGet() + n);
  }

  // --- safe cosmetics accessors -------------------------------------------
  function catalog() {
    var c = RR.cosmeticsCatalog;
    return (c && c.length) ? c : null;
  }
  function cos() { return RR.cosmetics || null; }
  function isOwned(id) {
    var c = cos();
    try { if (c && typeof c.isOwned === 'function') return !!c.isOwned(id); } catch (e) {}
    try { if (c && c.owned && c.owned.indexOf) return c.owned.indexOf(id) !== -1; } catch (e) {}
    return false;
  }
  function ownItem(id) {
    var c = cos();
    try { if (c && typeof c.own === 'function') c.own(id); } catch (e) {}
  }
  function equipItem(id) {
    var c = cos();
    try { if (c && typeof c.equip === 'function') { c.equip(id); return true; } } catch (e) {}
    return false;
  }
  function equippedId() {
    var c = cos();
    try { return c ? c.equipped : null; } catch (e) { return null; }
  }
  function crateOdds() {
    var c = cos();
    var o = c && c.crateOdds;
    if (o && typeof o === 'object') return o;
    return { common: 0.60, rare: 0.27, epic: 0.10, legendary: 0.03 };
  }

  function emit(name, payload) {
    try { if (typeof RR.emit === 'function') RR.emit(name, payload); } catch (e) {}
  }

  // --- styles --------------------------------------------------------------
  function injectStyle() {
    if (document.getElementById(STYLE_ID)) return;
    var css =
      '.rrshop-back{position:fixed;inset:0;z-index:50;display:flex;flex-direction:column;' +
        'background:radial-gradient(130% 120% at 50% 0%,rgba(255,54,200,.10),rgba(5,3,15,.92) 60%);' +
        'backdrop-filter:blur(6px);font-family:"Segoe UI",system-ui,-apple-system,sans-serif;color:#fff;' +
        'opacity:0;transition:opacity .22s ease;}' +
      '.rrshop-back.rrshop-on{opacity:1;}' +
      '.rrshop-panel{margin:auto;width:min(960px,100%);max-height:100%;display:flex;flex-direction:column;' +
        'padding:14px clamp(12px,3vw,28px) 22px;overflow:hidden;}' +
      '.rrshop-head{display:flex;align-items:center;gap:12px;padding:6px 2px 10px;position:sticky;top:0;}' +
      '.rrshop-title{font-weight:900;letter-spacing:.04em;font-size:clamp(20px,5vw,30px);' +
        'background:linear-gradient(100deg,#ffcf5c,#fff 40%,#7cf7ff 65%,#ff36c8);' +
        '-webkit-background-clip:text;background-clip:text;color:transparent;}' +
      '.rrshop-bal{margin-left:auto;display:flex;align-items:center;gap:7px;font-weight:900;' +
        'font-size:clamp(16px,4.4vw,22px);color:#ffcf5c;padding:8px 16px;border-radius:999px;' +
        'background:rgba(255,207,92,.10);border:1px solid rgba(255,207,92,.35);}' +
      '.rrshop-x{width:42px;height:42px;flex:0 0 auto;border-radius:12px;cursor:pointer;font-size:18px;color:#fff;' +
        'border:1px solid rgba(255,255,255,.22);background:rgba(10,6,24,.55);}' +
      '.rrshop-x:hover{background:rgba(255,54,200,.22);}' +
      '.rrshop-scroll{overflow-y:auto;-webkit-overflow-scrolling:touch;padding:2px 2px 8px;}' +
      '.rrshop-ethic{font-size:11px;line-height:1.5;opacity:.62;margin:2px 0 14px;}' +
      '.rrshop-card{border-radius:18px;border:1px solid rgba(255,255,255,.12);' +
        'background:linear-gradient(180deg,rgba(20,12,40,.75),rgba(8,5,20,.75));padding:16px;margin-bottom:16px;}' +
      '.rrshop-crate{display:grid;grid-template-columns:1fr;gap:14px;}' +
      '@media(min-width:620px){.rrshop-crate{grid-template-columns:1.1fr 1fr;align-items:center;}}' +
      '.rrshop-sect{font-weight:800;letter-spacing:.18em;text-transform:uppercase;font-size:12px;opacity:.7;margin:4px 2px 10px;}' +
      '.rrshop-crate h3{font-size:clamp(20px,5vw,26px);font-weight:900;margin-bottom:6px;color:#ff36c8;letter-spacing:.02em;}' +
      '.rrshop-odds{width:100%;border-collapse:collapse;font-size:13px;margin-top:4px;}' +
      '.rrshop-odds th{text-align:left;font-size:10px;letter-spacing:.16em;text-transform:uppercase;opacity:.55;padding:3px 6px;}' +
      '.rrshop-odds td{padding:5px 6px;border-top:1px solid rgba(255,255,255,.08);font-weight:700;}' +
      '.rrshop-odds td .rrshop-dot{display:inline-block;width:9px;height:9px;border-radius:50%;margin-right:8px;vertical-align:middle;}' +
      '.rrshop-pct{text-align:right;font-variant-numeric:tabular-nums;}' +
      '.rrshop-btn{cursor:pointer;border:none;border-radius:999px;font-weight:800;letter-spacing:.03em;color:#0a0618;' +
        'font-size:15px;padding:13px 22px;background:linear-gradient(100deg,#ffcf5c,#7cf7ff);' +
        'box-shadow:0 8px 26px rgba(124,247,255,.35);transition:transform .12s ease,box-shadow .12s ease;}' +
      '.rrshop-btn:hover:not(:disabled){transform:translateY(-2px);}' +
      '.rrshop-btn:active:not(:disabled){transform:translateY(1px);}' +
      '.rrshop-btn:disabled{cursor:not-allowed;opacity:.4;filter:grayscale(.5);box-shadow:none;}' +
      '.rrshop-btn.rrshop-ghost{background:transparent;color:#fff;border:1.5px solid rgba(255,255,255,.32);box-shadow:none;}' +
      '.rrshop-msg{min-height:20px;margin-top:10px;font-size:13px;font-weight:700;}' +
      '.rrshop-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(150px,1fr));gap:12px;}' +
      '.rrshop-item{border-radius:16px;border:1px solid rgba(255,255,255,.12);background:rgba(12,8,28,.6);' +
        'padding:10px;display:flex;flex-direction:column;gap:8px;}' +
      '.rrshop-swatch{height:78px;border-radius:12px;border:1px solid rgba(255,255,255,.14);' +
        'box-shadow:inset 0 0 30px rgba(0,0,0,.4);}' +
      '.rrshop-iname{font-weight:800;font-size:14px;line-height:1.2;}' +
      '.rrshop-irar{font-size:10px;letter-spacing:.14em;text-transform:uppercase;font-weight:800;}' +
      '.rrshop-iact{margin-top:auto;}' +
      '.rrshop-iact .rrshop-btn{width:100%;padding:10px 8px;font-size:13px;}' +
      '.rrshop-state{text-align:center;font-weight:800;font-size:13px;padding:10px 8px;border-radius:999px;}' +
      '.rrshop-state.eq{color:#0a0618;background:linear-gradient(100deg,#8effd1,#7cf7ff);}' +
      '.rrshop-state.own{color:#9fffd0;border:1.5px solid rgba(142,255,209,.4);}' +
      '.rrshop-empty{text-align:center;opacity:.65;padding:40px 10px;font-size:15px;}' +
      '@keyframes rrshop-pop{0%{transform:scale(.4) rotate(-8deg);opacity:0;}' +
        '60%{transform:scale(1.12) rotate(2deg);opacity:1;}100%{transform:scale(1) rotate(0);}}' +
      '.rrshop-reveal{animation:rrshop-pop .55s cubic-bezier(.2,1.3,.4,1) both;}' +
      '@keyframes rrshop-glow{0%,100%{box-shadow:0 0 0 0 rgba(255,207,92,0);}50%{box-shadow:0 0 26px 4px rgba(255,207,92,.5);}}' +
      '.rrshop-flash{animation:rrshop-glow 1.1s ease 1;}';
    var s = document.createElement('style');
    s.id = STYLE_ID;
    s.textContent = css;
    (document.head || document.documentElement).appendChild(s);
  }

  // --- small DOM helpers ---------------------------------------------------
  function el(tag, cls, txt) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (txt != null) e.textContent = txt;
    return e;
  }
  function swatchStyle(item) {
    // Prefer an explicit preview (gradient/color string); else compose from
    // the item's color fields; else a neutral fallback.
    if (item && item.preview) return item.preview;
    var a = (item && (item.playerColor || item.boardColor)) || '#7cf7ff';
    var b = (item && (item.trailColor || item.boardColor)) || '#ff36c8';
    return 'linear-gradient(135deg,' + a + ',' + b + ')';
  }
  function pct(n) {
    var v = (+n || 0) * 100;
    // Trim trailing zeros but keep up to one decimal (3% not 3.0%, 2.5% kept).
    return (Math.round(v * 10) / 10) + '%';
  }

  // --- overlay element references (built once) -----------------------------
  var root = null, balEl = null, scrollEl = null, crateBtn = null, crateMsg = null;
  var bound = false;

  function rebuildBalance() {
    if (balEl) balEl.textContent = '◆ ' + getBank().toLocaleString();
    refreshCrateBtn();
  }
  function refreshCrateBtn() {
    if (!crateBtn) return;
    var ok = getBank() >= CRATE_PRICE && !!cos();
    crateBtn.disabled = !ok;
    crateBtn.textContent = 'OPEN CRATE — ' + CRATE_PRICE + ' ◆';
  }

  function buildOddsTable() {
    var o = crateOdds();
    var tbl = el('table', 'rrshop-odds');
    var thead = el('thead');
    var trh = el('tr');
    trh.appendChild(el('th', null, 'Rarity'));
    var thc = el('th', null, 'Chance'); thc.className = 'rrshop-pct'; trh.appendChild(thc);
    thead.appendChild(trh); tbl.appendChild(thead);
    var tbody = el('tbody');
    var keys = ['common', 'rare', 'epic', 'legendary'];
    // include any extra keys present in odds object too
    for (var k in o) { if (o.hasOwnProperty(k) && keys.indexOf(k) === -1) keys.push(k); }
    keys.forEach(function (k) {
      if (o[k] == null) return;
      var tr = el('tr');
      var name = el('td');
      var dot = el('span', 'rrshop-dot'); dot.style.background = RARITY_COLOR[k] || '#fff';
      name.appendChild(dot);
      name.appendChild(document.createTextNode(k.charAt(0).toUpperCase() + k.slice(1)));
      var val = el('td', 'rrshop-pct', pct(o[k]));
      val.style.color = RARITY_COLOR[k] || '#fff';
      tr.appendChild(name); tr.appendChild(val);
      tbody.appendChild(tr);
    });
    tbl.appendChild(tbody);
    return tbl;
  }

  function buildCratePanel() {
    var card = el('div', 'rrshop-card');
    var grid = el('div', 'rrshop-crate');

    var left = el('div');
    left.appendChild(el('h3', null, 'RIFT CRATE'));
    left.appendChild(el('div', null, 'Spend ' + CRATE_PRICE + ' earned shards for one random cosmetic.'));
    var sub = el('div'); sub.style.cssText = 'opacity:.6;font-size:12px;margin-top:6px;line-height:1.5;';
    sub.textContent = 'Duplicates refund ' + Math.round(DUPE_REFUND_RATE * 100) + '% (' +
      Math.round(CRATE_PRICE * DUPE_REFUND_RATE) + ' ◆).';
    left.appendChild(sub);

    crateBtn = el('button', 'rrshop-btn');
    crateBtn.style.marginTop = '14px';
    crateBtn.onclick = onOpenCrate;
    left.appendChild(crateBtn);

    crateMsg = el('div', 'rrshop-msg');
    left.appendChild(crateMsg);

    var right = el('div');
    var oh = el('div', 'rrshop-sect', 'Drop odds');
    right.appendChild(oh);
    right.appendChild(buildOddsTable());

    grid.appendChild(left); grid.appendChild(right);
    card.appendChild(grid);
    return card;
  }

  function onOpenCrate() {
    if (crateMsg) { crateMsg.textContent = ''; crateMsg.style.color = ''; }
    var c = cos();
    if (!c || typeof c.rollCrate !== 'function') {
      setMsg(crateMsg, 'Crate is loading — try again in a moment.', '#ffcf5c');
      return;
    }
    if (getBank() < CRATE_PRICE) {
      setMsg(crateMsg, 'Not enough shards. Play to earn more!', '#ff8fce');
      return;
    }
    if (!spend(CRATE_PRICE)) {
      setMsg(crateMsg, 'Could not spend shards. Try again.', '#ff8fce');
      return;
    }

    var item = null;
    try { item = c.rollCrate(); } catch (e) { item = null; }
    if (!item || typeof item !== 'object') {
      // Roll failed after spending — refund fully so the player is never robbed.
      add(CRATE_PRICE);
      rebuildBalance();
      setMsg(crateMsg, 'Crate jammed — shards refunded.', '#ffcf5c');
      return;
    }

    emit('crate-open', { item: item });

    var rar = item.rarity || 'common';
    var rc = RARITY_COLOR[rar] || '#fff';

    if (item.duplicate) {
      var refund = Math.round(CRATE_PRICE * DUPE_REFUND_RATE);
      add(refund);
      rebuildBalance();
      setMsg(crateMsg,
        'Duplicate ' + (item.name || 'cosmetic') + ' (' + rar + ') — refunded ' + refund + ' ◆',
        rc);
    } else {
      ownItem(item.id);
      rebuildBalance();
      renderGrid(); // reflect new ownership
      // Offer to equip via the message line button.
      crateMsg.textContent = '';
      crateMsg.style.color = rc;
      var won = el('span', 'rrshop-reveal');
      won.textContent = 'You won ' + (item.name || 'a cosmetic') + ' (' + rar + ')!  ';
      crateMsg.appendChild(won);
      var eq = el('button', 'rrshop-btn rrshop-ghost');
      eq.style.cssText = 'padding:6px 14px;font-size:12px;';
      eq.textContent = 'Equip now';
      eq.onclick = function () {
        if (equipItem(item.id)) { renderGrid(); setMsg(crateMsg, 'Equipped ' + (item.name || 'cosmetic') + '!', rc); }
      };
      crateMsg.appendChild(eq);
    }
    // brief celebratory flash on the balance chip
    if (balEl) { balEl.classList.remove('rrshop-flash'); void balEl.offsetWidth; balEl.classList.add('rrshop-flash'); }
  }

  function setMsg(node, txt, color) {
    if (!node) return;
    node.textContent = txt;
    node.style.color = color || '';
  }

  // --- cosmetics grid ------------------------------------------------------
  var gridHost = null;
  function buildCosmeticsSection() {
    var wrap = el('div');
    wrap.appendChild(el('div', 'rrshop-sect', 'Cosmetics'));
    gridHost = el('div');
    wrap.appendChild(gridHost);
    return wrap;
  }

  function renderGrid() {
    if (!gridHost) return;
    gridHost.textContent = '';
    var cat = catalog();
    if (!cat) {
      var msg = el('div', 'rrshop-empty', 'Cosmetics loading…');
      gridHost.appendChild(msg);
      return;
    }
    var sorted = cat.slice().sort(function (a, b) {
      return (RARITY_ORDER[a.rarity] || 0) - (RARITY_ORDER[b.rarity] || 0);
    });
    var grid = el('div', 'rrshop-grid');
    var eqId = equippedId();
    sorted.forEach(function (item) {
      if (!item || item.id == null) return;
      var card = el('div', 'rrshop-item');
      var sw = el('div', 'rrshop-swatch');
      sw.style.background = swatchStyle(item);
      card.appendChild(sw);

      var name = el('div', 'rrshop-iname', item.name || item.id);
      card.appendChild(name);

      var rar = item.rarity || 'common';
      var rEl = el('div', 'rrshop-irar', rar);
      rEl.style.color = RARITY_COLOR[rar] || '#fff';
      card.appendChild(rEl);

      var act = el('div', 'rrshop-iact');
      var owned = isOwned(item.id);
      var equipped = owned && eqId != null && String(eqId) === String(item.id);

      if (equipped) {
        act.appendChild(el('div', 'rrshop-state eq', 'Equipped ✓'));
      } else if (owned) {
        var eqBtn = el('button', 'rrshop-btn');
        eqBtn.textContent = 'EQUIP';
        eqBtn.onclick = function () {
          if (equipItem(item.id)) renderGrid();
        };
        act.appendChild(eqBtn);
      } else {
        var price = DIRECT_PRICE[rar] || 200;
        var buyBtn = el('button', 'rrshop-btn rrshop-ghost');
        buyBtn.textContent = 'BUY ' + price + ' ◆';
        buyBtn.disabled = getBank() < price;
        buyBtn.onclick = function () {
          if (getBank() < price) return;
          if (!spend(price)) return;
          ownItem(item.id);
          equipItem(item.id);
          emit('cosmetic-buy', { item: item });
          rebuildBalance();
          renderGrid();
        };
        act.appendChild(buyBtn);
      }
      card.appendChild(act);
      grid.appendChild(card);
    });
    gridHost.appendChild(grid);
  }

  // --- build / open / close ------------------------------------------------
  function build() {
    injectStyle();
    root = el('div', 'rrshop-back');
    root.id = ROOT_ID;

    var panel = el('div', 'rrshop-panel');

    var head = el('div', 'rrshop-head');
    head.appendChild(el('div', 'rrshop-title', 'SHOP'));
    balEl = el('div', 'rrshop-bal', '◆ 0');
    head.appendChild(balEl);
    var x = el('button', 'rrshop-x', '✕');
    x.title = 'Close';
    x.onclick = close;
    head.appendChild(x);
    panel.appendChild(head);

    var scroll = el('div', 'rrshop-scroll');
    scrollEl = scroll;

    var ethic = el('div', 'rrshop-ethic',
      'Cosmetic only — never affects gameplay. No real money. Earned shards only.');
    scroll.appendChild(ethic);

    scroll.appendChild(buildCratePanel());
    scroll.appendChild(buildCosmeticsSection());

    panel.appendChild(scroll);
    root.appendChild(panel);

    // Backdrop click closes (only when the click lands on the dim backdrop).
    root.addEventListener('click', function (ev) {
      if (ev.target === root) close();
    });

    (document.body || document.documentElement).appendChild(root);
  }

  function onKey(ev) {
    if (ev.key === 'Escape' || ev.keyCode === 27) close();
  }

  function open() {
    try {
      if (!root) build();
      if (crateMsg) setMsg(crateMsg, '', '');
      rebuildBalance();   // always rebuild balance on open
      renderGrid();       // reflect latest ownership/catalog (may have loaded late)
      refreshCrateBtn();
      root.style.display = 'flex';
      // force reflow then add the visible class for the fade-in transition
      void root.offsetWidth;
      root.classList.add('rrshop-on');
      if (!bound) { document.addEventListener('keydown', onKey, true); bound = true; }
      emit('shop-open', {});
    } catch (e) { /* never throw */ }
  }

  function close() {
    try {
      if (!root) return;
      root.classList.remove('rrshop-on');
      if (bound) { document.removeEventListener('keydown', onKey, true); bound = false; }
      // hide after the fade-out
      setTimeout(function () { if (root) root.style.display = 'none'; }, 220);
      emit('shop-close', {});
    } catch (e) {}
  }

  RR.openShop = open;
  RR.closeShop = close;
})();
