/* ===================== page bits · "Magnet Type" behaviour ===================== */
const RM = matchMedia('(prefers-reduced-motion: reduce)').matches;
const FINE = matchMedia('(hover: hover) and (pointer: fine)').matches;
const $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];

// live app window: theme chips (each chip is a magnetic split-flap tile)
const THEMES = [['zt-5-magnet-type', 'Magnet Type', '#c8ff3c'], ['zt-1-neon-rain', 'Neon Rain', '#ff3d8b'], ['zt-2-packet-run', 'Packet Run', '#38e1ff'],
  ['zt-3-circuit-bloom', 'Circuit Bloom', '#5ef0c8'], ['zt-4-orbit-relay', 'Orbit Relay', '#8fb8ff'], ['zt-6-abyss-cable', 'Abyss Cable', '#3cf0ff']];
const chips = document.getElementById('chips'), app = document.getElementById('app');
chips.innerHTML = THEMES.map(([f, n, c], i) => `<span class="chip${i ? '' : ' on'}" data-f="${f}" data-magnet role="button" tabindex="0"><u style="background:${c}"></u>${n}</span>`).join('');
const pickChip = c => { chips.querySelectorAll('.chip').forEach(x => x.classList.toggle('on', x === c)); app.src = 'app/' + c.dataset.f + '.html?embed'; };
chips.onclick = e => { const c = e.target.closest('.chip'); if (c) pickChip(c); };
chips.onkeydown = e => { const c = e.target.closest('.chip'); if (c && (e.key === 'Enter' || e.key === ' ')) { e.preventDefault(); pickChip(c); } };

/* ---------- split-flap text: [data-flap] (on view + hover) / [data-flap="hover"] (hover only) ---------- */
const FLAP = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789#+';
function prepFlap(el) {
  const txt = el.textContent.trim(), tiles = el.classList.contains('tiles');
  const box = document.createElement('span'); box.className = 'fl'; box.setAttribute('aria-hidden', 'true');
  txt.split(/\s+/).forEach((w, wi) => {
    if (wi) box.appendChild(document.createTextNode(' '));
    const ws = document.createElement('span'); ws.className = 'w';
    for (const ch of w) { const c = document.createElement('span'); c.className = 'c'; c.textContent = ch; c._o = ch; ws.appendChild(c); }
    box.appendChild(ws);
  });
  const sr = document.createElement('span'); sr.className = 'vh'; sr.textContent = txt;
  el.textContent = ''; el.append(sr, box);
  el._chars = $$('.c', box);
  if (!tiles) el._lock = true;   // widths get locked (in em) so scrambled letters don't jiggle the line
}
function lockWidths(els) {
  const reads = els.map(el => { const fs = parseFloat(getComputedStyle(el).fontSize) || 16; return el._chars.map(c => c.getBoundingClientRect().width / fs); });
  els.forEach((el, i) => el._chars.forEach((c, j) => { c.style.width = reads[i][j].toFixed(3) + 'em'; }));
}
function flap(el) {
  if (RM || el._fl || !el._chars) return; el._fl = 1;
  const cs = el._chars, step = el.classList.contains('tiles') ? 70 : 26, t0 = performance.now();
  cs.forEach(c => c.classList.remove('f')); void el.offsetWidth;
  cs.forEach((c, i) => { c.style.animationDelay = (i * step) + 'ms'; c.classList.add('f'); });
  (function tick() {
    const u = (performance.now() - t0) / step; let done = true;
    cs.forEach((c, i) => {
      const o = c._o;
      if (u < i + 6 && /[A-Za-z0-9]/.test(o)) { done = false; if (u >= i - 1) { let r = FLAP[Math.random() * FLAP.length | 0]; if (o !== o.toUpperCase()) r = r.toLowerCase(); c.textContent = r; } }
      else if (c.textContent !== o) c.textContent = o;
    });
    if (done) { el._fl = 0; return; }
    setTimeout(tick, 40);
  })();
}
(() => {
  const els = $$('[data-flap]');
  els.forEach(prepFlap);
  lockWidths(els.filter(el => el._lock));
  els.forEach(el => el.addEventListener('pointerenter', () => flap(el)));
  const view = els.filter(el => el.dataset.flap !== 'hover');
  const fio = new IntersectionObserver(es => es.forEach(e => { if (e.isIntersecting) { fio.unobserve(e.target); setTimeout(() => flap(e.target), 180); } }), { threshold: .4 });
  view.forEach(el => fio.observe(el));
})();

/* ---------- snap-in reveal with a small stagger inside each group ---------- */
const io = new IntersectionObserver(es => es.forEach(e => { if (e.isIntersecting) { e.target.classList.add('in'); io.unobserve(e.target); } }), { threshold: .12 });
$$('.reveal').forEach(el => {
  const sibs = [...el.parentElement.children].filter(x => x.classList.contains('reveal'));
  el.style.setProperty('--d', Math.min(sibs.indexOf(el), 6) * 70 + 'ms');
  io.observe(el);
});

// card spotlight
$$('.card').forEach(c => c.addEventListener('pointermove', e => { const r = c.getBoundingClientRect(); c.style.setProperty('--mx', (e.clientX - r.left) + 'px'); c.style.setProperty('--my', (e.clientY - r.top) + 'px'); }));

/* ---------- field-line dividers: lines converge into a small N/S magnet ---------- */
(() => {
  const offs = [-26, -17, -9, -3, 3, 9, 17, 26];
  let p = '';
  offs.forEach(o => {
    p += `<path class="r" vector-effect="non-scaling-stroke" d="M0 ${32 + o}C300 ${32 + o} 440 32 575 32"/>`;
    p += `<path vector-effect="non-scaling-stroke" d="M625 32C760 32 900 ${32 + o} 1200 ${32 + o}"/>`;
  });
  const svg = `<svg viewBox="0 0 1200 64" preserveAspectRatio="none"><defs><linearGradient id="fg" x1="0" x2="1"><stop offset="0" style="stop-color:var(--ac);stop-opacity:0"/><stop offset=".5" style="stop-color:var(--ac)"/><stop offset="1" style="stop-color:var(--ac);stop-opacity:0"/></linearGradient></defs><path class="k" vector-effect="non-scaling-stroke" d="M0 32H1200"/>${p}</svg>`;
  const fio = new IntersectionObserver(es => es.forEach(e => e.target.classList.toggle('live', e.isIntersecting && !RM)));
  $$('main > section').forEach(s => {
    const d = document.createElement('div'); d.className = 'field'; d.setAttribute('aria-hidden', 'true');
    d.innerHTML = svg + '<span class="pole"><i>N</i><b></b><i>S</i></span>';
    s.prepend(d); fio.observe(d);
  });
})();

/* ---------- odometer stats: drums roll forward and land with a rebound ---------- */
(() => {
  const odos = $$('[data-odo]');
  odos.forEach(el => {
    const v = el.dataset.odo, pre = el.dataset.pre || '', suf = el.dataset.suf || '';
    const strip = '<span class="sp">' + Array.from({ length: 30 }, (_, k) => `<i>${k % 10}</i>`).join('') + '</span>';
    el.innerHTML = `<span class="vh">${pre}${v} ${suf}</span>` + (pre ? `<span class="px" aria-hidden="true">${pre}</span>` : '') +
      [...v].map(() => `<span class="dr" aria-hidden="true">${strip}</span>`).join('') + (suf ? `<span class="sx" aria-hidden="true">${suf}</span>` : '');
  });
  const roll = el => {
    const v = el.dataset.odo;
    $$('.sp', el).forEach((s, j) => {
      s.style.transitionDuration = RM ? '0s' : (1.1 + j * .35) + 's';
      s.style.transform = `translateY(${-(20 + +v[j]) * 1.2}em)`;
    });
    const bar = el.closest('.stat') && $('.bar', el.closest('.stat'));
    if (bar) bar.style.width = (bar.dataset.bar || 0) + '%';
  };
  const oio = new IntersectionObserver(es => es.forEach(e => { if (e.isIntersecting) { oio.unobserve(e.target); setTimeout(() => roll(e.target), 350); } }), { threshold: .5 });
  odos.forEach(el => oio.observe(el));
})();

/* ---------- magnetic pull: [data-magnet] leans toward the mouse, springs back with a rebound ----------
   Uses the CSS `translate` property only (so it stacks with transforms/animations); adds .pulled while in range. */
(() => {
  const ro = document.getElementById('ro');
  let mx = -1e4, my = -1e4, raf = 0, lastRo = '';
  const S = new WeakMap();
  const kick = () => { if (!raf) raf = requestAnimationFrame(tick); };
  function tick() {
    raf = 0; let moving = false, fieldT = 0;
    const H = innerHeight;
    for (const el of document.querySelectorAll('[data-magnet]')) {
      let s = S.get(el); if (!s) { s = { x: 0, y: 0, vx: 0, vy: 0, on: false }; S.set(el, s); }
      const r = el.getBoundingClientRect();
      if (!r.width || ((r.bottom < -40 || r.top > H + 40) && !s.x && !s.y)) continue;
      const cx = r.left + r.width / 2 - s.x, cy = r.top + r.height / 2 - s.y, dx = mx - cx, dy = my - cy;
      const R = Math.max(r.width, r.height) / 2 + 70, d = Math.hypot(dx, dy);
      let tx = 0, ty = 0; const inR = FINE && !RM && d < R;
      if (inR) {
        const k = 1 - d / R, str = parseFloat(el.dataset.magnet) || .32, cap = Math.min(16, r.height * .45 + 4);
        tx = Math.max(-cap, Math.min(cap, dx * k * str)); ty = Math.max(-cap, Math.min(cap, dy * k * str));
        fieldT = Math.max(fieldT, k);
      }
      if (inR !== s.on) { s.on = inR; el.classList.toggle('pulled', inR); }
      s.vx = (s.vx + (tx - s.x) * .2) * .7; s.vy = (s.vy + (ty - s.y) * .2) * .7;
      s.x += s.vx; s.y += s.vy;
      if (Math.abs(tx - s.x) < .05 && Math.abs(ty - s.y) < .05 && Math.abs(s.vx) < .05 && Math.abs(s.vy) < .05) { s.x = tx; s.y = ty; s.vx = s.vy = 0; }
      else moving = true;
      el.style.translate = (s.x || s.y) ? `${s.x.toFixed(2)}px ${s.y.toFixed(2)}px` : '';
    }
    if (ro && mx > -1e3) {
      const t = `x${String(Math.max(0, Math.round(mx))).padStart(4, '0')} y${String(Math.max(0, Math.round(my))).padStart(4, '0')} · ${fieldT.toFixed(2)}T`;
      if (t !== lastRo) { ro.textContent = t; lastRo = t; }
    }
    if (moving) kick();
  }
  addEventListener('pointermove', e => { if (e.pointerType !== 'mouse') return; mx = e.clientX; my = e.clientY; kick(); }, { passive: true });
  document.addEventListener('pointerout', e => { if (!e.relatedTarget) { mx = my = -1e4; kick(); } });
  addEventListener('blur', () => { mx = my = -1e4; kick(); });
  addEventListener('scroll', () => { if (mx > -1e3) kick(); }, { passive: true });
  // "clunk" when a magnetic piece is pressed
  document.addEventListener('pointerdown', e => {
    const m = e.target.closest && e.target.closest('[data-magnet]'); if (!m || RM) return;
    m.classList.remove('clk'); void m.offsetWidth; m.classList.add('clk');
  });
  document.addEventListener('animationend', e => { if (e.animationName === 'clk') e.target.classList.remove('clk'); });
})();

/* ---------- scroll progress in the nav ---------- */
(() => {
  const bar = document.getElementById('prog'); let pending = false;
  const upd = () => { pending = false; const h = document.documentElement.scrollHeight - innerHeight; bar.style.transform = `scaleX(${h > 0 ? Math.min(1, scrollY / h) : 0})`; };
  addEventListener('scroll', () => { if (!pending) { pending = true; requestAnimationFrame(upd); } }, { passive: true });
  addEventListener('resize', upd); upd();
})();

/* ---------- coffee: nav button highlights the section, UPI copy ---------- */
(() => {
  const cof = $('#coffee .cof');
  $$('a[href="#coffee"]').forEach(a => a.addEventListener('click', () => {
    if (!cof) return;
    setTimeout(() => { cof.classList.remove('ping'); void cof.offsetWidth; cof.classList.add('ping'); flap($('#coffee [data-flap]')); }, RM ? 0 : 650);
  }));
  const btn = document.getElementById('copyUpi'), id = document.getElementById('upiId');
  if (!btn || !id) return;
  let tm = 0;
  const done = ok => { btn.textContent = ok ? 'Copied!' : 'Select it'; btn.classList.toggle('copied', ok); clearTimeout(tm); tm = setTimeout(() => { btn.textContent = 'Copy'; btn.classList.remove('copied'); }, 1600); };
  const fallback = () => {
    const r = document.createRange(); r.selectNodeContents(id); const sel = getSelection(); sel.removeAllRanges(); sel.addRange(r);
    let ok = false; try { ok = document.execCommand('copy'); } catch (_) { }
    done(ok);
  };
  btn.addEventListener('click', () => {
    const v = id.textContent.trim();
    if (navigator.clipboard && window.isSecureContext) navigator.clipboard.writeText(v).then(() => done(true), fallback);
    else fallback();
  });
})();

/* ---------- Debug+ demo: runs when it scrolls into view, then repeats ---------- */
(() => {
  const S = [['Administrator rights', 'ok'], ['Engine files', 'ok'], ['Other bypass apps', 'ok'], ['Packet driver', 'ok'], ['Bypass engine', 'ok'], ['Local DNS fix', 'ok'],
    ['Wi-Fi DNS setting', 'fixed', 'pointed at the DNS fix'], ['Internet connection', 'ok'], ['Blocked sites', 'fixed', 'decoy distance 5 · 6 of 6 open'], ['Connection rescue', 'ok'], ['Proxy or VPN', 'ok']];
  const box = document.getElementById('steps'), sum = document.getElementById('sum');
  box.innerHTML = S.map(s => `<div class="st"><span class="d"></span>${s[0]}<em></em></div>`).join('');
  const rows = [...box.children]; let running = false;
  async function run() {
    if (running) return; running = true;
    rows.forEach(r => { r.className = 'st'; r.querySelector('em').textContent = ''; }); sum.textContent = 'Checking…';
    for (let i = 0; i < S.length; i++) {
      const r = rows[i]; r.className = 'st run'; await new Promise(x => setTimeout(x, 380));
      if (S[i][1] === 'fixed') { r.className = 'st fail'; r.querySelector('em').textContent = 'problem found'; await new Promise(x => setTimeout(x, 700)); r.querySelector('em').textContent = S[i][2]; }
      r.className = 'st done ' + S[i][1]; if (S[i][1] === 'ok') r.querySelector('em').textContent = 'ok';
    }
    sum.textContent = 'Fixed 2 problems. Everything works now.';
    setTimeout(() => { running = false; if (vis) run(); }, 6000);
  }
  let vis = false;
  new IntersectionObserver(es => { vis = es[0].isIntersecting; if (vis) run(); }, { threshold: .3 }).observe(box);
})();
