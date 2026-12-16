/* Z-NetUnblock site cursor: exact-position dot + magnetic ring that snaps onto controls.
   One fixed <canvas>, pointer-events:none. Fine pointers only. No external requests. */
(function () {
  'use strict';
  var mm = window.matchMedia;
  if (!mm || mm('(pointer: coarse)').matches || !mm('(hover: hover)').matches || !mm('(pointer: fine)').matches) return;
  var reduce = mm('(prefers-reduced-motion: reduce)').matches;
  try { mm('(prefers-reduced-motion: reduce)').addEventListener('change', function (e) { reduce = e.matches; }); } catch (_) {}

  var SEL = 'a,button,summary,input,label,select,textarea,[role=button],.chip,.card,.btn,[data-magnet]';
  var TXT = 'textarea,[contenteditable=""],[contenteditable="true"],input:not([type]),' +
    'input[type=text],input[type=search],input[type=email],input[type=url],input[type=password],input[type=number],input[type=tel]';
  var SMALL_W = 220, SMALL_H = 120, PAD = 6;

  var doc = document, root = doc.documentElement;
  var st = doc.createElement('style');
  st.textContent = 'html.cc,html.cc *{cursor:none!important}' +
    '#zcursor{position:fixed;left:0;top:0;width:100vw;height:100vh;pointer-events:none;z-index:2147483000;contain:strict}';
  (doc.head || root).appendChild(st);

  var cv = doc.createElement('canvas');
  cv.id = 'zcursor';
  cv.setAttribute('aria-hidden', 'true');
  var cx = cv.getContext('2d');
  var W = 0, H = 0, DPR = 1;
  function size() {
    DPR = Math.min(window.devicePixelRatio || 1, 3);
    W = window.innerWidth; H = window.innerHeight;
    cv.width = Math.round(W * DPR); cv.height = Math.round(H * DPR);
    rectDirty = true; wake();
  }

  /* ---- state ---- */
  var px = -100, py = -100, seen = false;           // exact pointer
  var hidden = true, alpha = 0;                     // visibility
  var down = false;
  var hoverEl = null, hoverR = null, hoverRad = 0, hoverSmall = false, rectDirty = false;
  var textMode = false;
  // ring springs: centre x/y, width, height, corner radius, squeeze scale, lock amount, ring alpha
  function S(v) { return { x: v, v: 0, t: v }; }
  var R = { x: S(-100), y: S(-100), w: S(30), h: S(30), r: S(15), s: S(1), lk: S(0), a: S(1), bar: S(0) };
  var pulses = [];
  var ac = '#c6ff3d', ac2 = '#5fe0ff', lastCol = -1e9;

  function readColors() {
    var cs = getComputedStyle(root);
    var a = cs.getPropertyValue('--ac').trim(), b = cs.getPropertyValue('--ac2').trim();
    if (a) ac = a;
    if (b) ac2 = b; else if (a) ac2 = a;
  }

  /* ---- hover tracking (rect read only on over / when dirty) ---- */
  function setHover(el) {
    if (el === hoverEl) return;
    hoverEl = el;
    if (el) {
      var r = parseFloat(getComputedStyle(el).borderTopLeftRadius) || 0;
      hoverRad = r;
      rectDirty = true;
    } else { hoverR = null; }
  }
  function refreshRect() {
    rectDirty = false;
    if (!hoverEl) return;
    if (!hoverEl.isConnected) { hoverEl = null; hoverR = null; return; }
    hoverR = hoverEl.getBoundingClientRect();
    hoverSmall = hoverR.width <= SMALL_W && hoverR.height <= SMALL_H && hoverR.width > 0;
  }

  function isFrame(t) { return t && t.tagName === 'IFRAME'; }

  function onOver(e) {
    var t = e.target;
    if (isFrame(t)) { hide(); return; }
    if (!t || !t.closest) return;
    textMode = !!t.closest(TXT);
    setHover(textMode ? null : t.closest(SEL));
    wake();
  }
  function onMove(e) {
    px = e.clientX; py = e.clientY;
    if (!seen) { seen = true; snapRing(); }
    if (isFrame(e.target)) { hide(); return; }
    if (hidden) show();
    wake();
  }
  function show() {
    if (!hidden) return;
    hidden = false;
    if (alpha < 0.05) snapRing();
    wake();
  }
  function hide() { if (!hidden) { hidden = true; wake(); } }
  function snapRing() {
    computeTargets();
    for (var k in R) { R[k].x = R[k].t; R[k].v = 0; }
  }

  /* ---- target computation ---- */
  function computeTargets() {
    var rest = textMode ? 0 : 1;
    R.bar.t = textMode ? 1 : 0;
    R.s.t = down ? 0.8 : 1;
    if (hoverEl && hoverR && hoverSmall) {
      var w = hoverR.width + PAD * 2, h = hoverR.height + PAD * 2;
      var ccx = hoverR.left + hoverR.width / 2, ccy = hoverR.top + hoverR.height / 2;
      // magnetic: centre pulled slightly toward the pointer
      R.x.t = ccx + (px - ccx) * 0.1; R.y.t = ccy + (py - ccy) * 0.1;
      R.w.t = w; R.h.t = h;
      R.r.t = Math.min(hoverRad + PAD, h / 2, w / 2);
      R.lk.t = 1; R.a.t = 1;
    } else if (hoverEl) {
      R.x.t = px; R.y.t = py; R.w.t = 48; R.h.t = 48; R.r.t = 24; R.lk.t = 0.55; R.a.t = 1;
    } else {
      R.x.t = px; R.y.t = py;
      R.w.t = textMode ? 10 : 30; R.h.t = textMode ? 10 : 30; R.r.t = textMode ? 5 : 15;
      R.lk.t = 0; R.a.t = rest;
    }
  }

  /* ---- springs ---- */
  function step(o, k, d, f) {
    if (reduce) { o.x = o.t; o.v = 0; return false; }
    o.v = o.v * Math.pow(d, f) + (o.t - o.x) * k * f;
    o.x += o.v * f;
    if (Math.abs(o.t - o.x) < 0.01 && Math.abs(o.v) < 0.01) { o.x = o.t; o.v = 0; return false; }
    return true;
  }

  /* ---- drawing ---- */
  function rrect(x, y, w, h, r) {
    r = Math.max(0, Math.min(r, w / 2, h / 2));
    cx.beginPath();
    cx.moveTo(x + r, y);
    cx.arcTo(x + w, y, x + w, y + h, r);
    cx.arcTo(x + w, y + h, x, y + h, r);
    cx.arcTo(x, y + h, x, y, r);
    cx.arcTo(x, y, x + w, y, r);
    cx.closePath();
  }

  function draw(now) {
    cx.setTransform(DPR, 0, 0, DPR, 0, 0);
    cx.clearRect(0, 0, W, H);
    if (alpha <= 0.003 || !seen) return;
    cx.globalAlpha = alpha;
    cx.lineCap = 'round';

    var s = R.s.x, lk = R.lk.x;
    var rw = R.w.x * s, rh = R.h.x * s, rr = R.r.x * s;
    var x0 = R.x.x - rw / 2, y0 = R.y.x - rh / 2;
    var ra = R.a.x;

    // ring
    if (ra > 0.01) {
      cx.save();
      cx.globalAlpha = alpha * ra;
      cx.shadowColor = ac;
      cx.shadowBlur = 4 + 10 * lk;
      cx.lineWidth = 1.4 + 0.4 * lk;
      cx.strokeStyle = ac;
      cx.globalAlpha = alpha * ra * (0.55 + 0.4 * lk);
      rrect(x0, y0, rw, rh, rr);
      cx.stroke();
      // faint inner fill when locked
      if (lk > 0.05) {
        cx.shadowBlur = 0;
        cx.globalAlpha = alpha * ra * 0.07 * lk;
        cx.fillStyle = ac;
        cx.fill();
      }
      cx.restore();

      // N / S pole notches on left and right edges, appear as it locks on
      if (lk > 0.05) {
        var ny = R.y.x, hl = Math.min(7, rh * 0.28) * lk;
        cx.save();
        cx.lineWidth = 2.4;
        cx.globalAlpha = alpha * ra * lk;
        cx.strokeStyle = ac;
        cx.beginPath(); cx.moveTo(x0, ny - hl); cx.lineTo(x0, ny + hl); cx.stroke();
        cx.strokeStyle = ac2;
        cx.beginPath(); cx.moveTo(x0 + rw, ny - hl); cx.lineTo(x0 + rw, ny + hl); cx.stroke();
        cx.restore();
      }
    }

    // pulses: two arcs (N up, S down) flaring out
    for (var i = pulses.length - 1; i >= 0; i--) {
      var p = pulses[i], q = (now - p.t) / 460;
      if (q >= 1) { pulses.splice(i, 1); continue; }
      var e = 1 - Math.pow(1 - q, 3);
      var rad = 9 + 30 * e, sp = 0.55 + 0.5 * e;
      cx.save();
      cx.globalAlpha = alpha * (1 - q);
      cx.lineWidth = 2.2 * (1 - q) + 0.4;
      cx.shadowBlur = 8; cx.shadowColor = ac;
      cx.strokeStyle = ac;
      cx.beginPath(); cx.arc(p.x, p.y, rad, -Math.PI / 2 - sp, -Math.PI / 2 + sp); cx.stroke();
      cx.shadowColor = ac2; cx.strokeStyle = ac2;
      cx.beginPath(); cx.arc(p.x, p.y, rad, Math.PI / 2 - sp, Math.PI / 2 + sp); cx.stroke();
      cx.restore();
    }

    // dot (exact pointer) / text bar
    var bar = R.bar.x;
    cx.save();
    cx.globalAlpha = alpha;
    cx.fillStyle = ac;
    cx.shadowColor = ac;
    cx.shadowBlur = 6;
    if (bar > 0.02) {
      var bh = 3.5 + 15 * bar, bw = 3.5 - 1.5 * bar;
      rrect(px - bw / 2, py - bh / 2, bw, bh, bw / 2);
      cx.fill();
    } else {
      var dr = (hoverEl ? 2.6 : 3.4) * (down ? 0.8 : 1);
      cx.beginPath(); cx.arc(px, py, dr, 0, Math.PI * 2); cx.fill();
      cx.shadowBlur = 0;
      cx.globalAlpha = alpha * 0.9;
      cx.fillStyle = '#0d0f0e';
      cx.beginPath(); cx.arc(px, py, dr * 0.35, 0, Math.PI * 2); cx.fill();
    }
    cx.restore();
  }

  /* ---- loop (sleeps when settled or tab hidden) ---- */
  var raf = 0, last = 0;
  function wake() { if (!raf && !doc.hidden) { last = 0; raf = requestAnimationFrame(frame); } }
  function frame(now) {
    raf = 0;
    var f = last ? Math.min((now - last) / 16.667, 4) : 1;
    last = now;
    if (now - lastCol > 200) { lastCol = now; readColors(); }
    if (rectDirty) refreshRect();
    computeTargets();

    var moving = false;
    moving = step(R.x, 0.26, 0.5, f) || moving;
    moving = step(R.y, 0.26, 0.5, f) || moving;
    moving = step(R.w, 0.2, 0.55, f) || moving;
    moving = step(R.h, 0.2, 0.55, f) || moving;
    moving = step(R.r, 0.2, 0.55, f) || moving;
    moving = step(R.s, 0.35, 0.45, f) || moving;
    moving = step(R.lk, 0.18, 0.5, f) || moving;
    moving = step(R.a, 0.25, 0.5, f) || moving;
    moving = step(R.bar, 0.3, 0.5, f) || moving;

    var ta = hidden ? 0 : 1;
    if (Math.abs(ta - alpha) > 0.004) { alpha += (ta - alpha) * Math.min(1, 0.3 * f); moving = true; }
    else alpha = ta;
    if (pulses.length) moving = true;

    draw(now);
    if (moving) raf = requestAnimationFrame(frame);
  }

  /* ---- events ---- */
  var opt = { passive: true, capture: true };
  window.addEventListener('pointermove', onMove, opt);
  if ('onpointerrawupdate' in window) {
    window.addEventListener('pointerrawupdate', function (e) {
      if (e.pointerType !== 'mouse' && e.pointerType !== 'pen') return;
      px = e.clientX; py = e.clientY; if (seen && !hidden) wake();
    }, opt);
  }
  doc.addEventListener('pointerover', onOver, opt);
  window.addEventListener('pointerdown', function (e) {
    if (e.pointerType === 'touch') return;
    down = true; px = e.clientX; py = e.clientY; wake();
  }, opt);
  window.addEventListener('pointerup', function () { down = false; wake(); }, opt);
  window.addEventListener('click', function (e) {
    if (!e.detail || reduce || hidden) return;   // ignore keyboard-generated clicks
    pulses.push({ x: e.clientX, y: e.clientY, t: performance.now() });
    if (pulses.length > 6) pulses.shift();
    wake();
  }, opt);
  root.addEventListener('mouseleave', hide, { passive: true });
  window.addEventListener('mouseout', function (e) { if (!e.relatedTarget) hide(); }, opt);
  window.addEventListener('blur', function () {
    setTimeout(function () { if (isFrame(doc.activeElement)) hide(); }, 0);
  });
  window.addEventListener('scroll', function () { if (hoverEl) { rectDirty = true; wake(); } }, opt);
  window.addEventListener('resize', size, { passive: true });
  doc.addEventListener('visibilitychange', function () {
    if (doc.hidden) { if (raf) { cancelAnimationFrame(raf); raf = 0; } }
    else wake();
  });

  function mount() {
    (doc.body || root).appendChild(cv);
    root.classList.add('cc');
    readColors();
    size();
  }
  if (doc.body) mount(); else doc.addEventListener('DOMContentLoaded', mount);
})();
