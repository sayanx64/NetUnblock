/* Animated 24-hour sky + "time machine" dial.
   Draws on canvas#sky, builds its own dial (DOM + <style>), sets --ac, --ac2, --scrim on <html>.
   API: window.SKY = { hour, setHour(h), play(), pause(), live(), isLive, playing, speed, aurora }
   Event: window 'skyhour' -> detail { hour, phase, live, night, nightness, playing } */
(() => {
'use strict';
const cv = document.getElementById('sky');
if (!cv || !cv.getContext) return;
const cx = cv.getContext('2d');
const rootEl = document.documentElement;
const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;

/* ---------- colour helpers ---------- */
const hex = h => [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];
// hour: [top, middle, horizon, accent, accent2]
const KEYS = [
  [0, '#02030b', '#060a20', '#121a3e', '#a78bfa', '#7dd3fc'],
  [4, '#03040e', '#0a0f2e', '#1e2552', '#a78bfa', '#7dd3fc'],
  [5.3, '#0b1033', '#2b2f6e', '#6d4f8f', '#c4a7ff', '#f0abfc'],
  [6.2, '#1d3a7a', '#c86f8f', '#ffb27a', '#ffb27a', '#ffd6a0'],
  [7.2, '#2f6fc4', '#86b9e8', '#ffd9a8', '#ffc078', '#7dd3fc'],
  [9, '#2a7ad8', '#79b4ee', '#cfe6fa', '#fbbf24', '#38bdf8'],
  [12.5, '#1c6ad4', '#58a3ee', '#bfe0fb', '#facc15', '#22d3ee'],
  [15.5, '#2873cf', '#6fadea', '#d9eaf8', '#fbbf24', '#38bdf8'],
  [17.2, '#3561b8', '#d9a173', '#ffcf8a', '#fb923c', '#fcd34d'],
  [18.2, '#28367f', '#d0607c', '#ff9c5c', '#fb7185', '#fdba74'],
  [19.1, '#141c4e', '#583a7d', '#bf5470', '#f472b6', '#c084fc'],
  [20.2, '#090f30', '#1c1f50', '#3a2f66', '#c084fc', '#818cf8'],
  [22, '#04061a', '#0a0f2f', '#191e46', '#a78bfa', '#7dd3fc'],
  [24, '#02030b', '#060a20', '#121a3e', '#a78bfa', '#7dd3fc']].map(k => [k[0], ...k.slice(1).map(hex)]);
const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
const rgb = (c, a = 1) => `rgba(${c[0] | 0},${c[1] | 0},${c[2] | 0},${a})`;
const toHex = c => '#' + c.map(v => Math.max(0, Math.min(255, v | 0)).toString(16).padStart(2, '0')).join('');
const qk = c => ((c[0] | 0) >> 3) + '.' + ((c[1] | 0) >> 3) + '.' + ((c[2] | 0) >> 3);
const mod24 = h => ((h % 24) + 24) % 24;
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
function palette(h) {
  h = mod24(h);
  let i = 0; while (i < KEYS.length - 2 && KEYS[i + 1][0] <= h) i++;
  const a = KEYS[i], b = KEYS[i + 1], t = (h - a[0]) / (b[0] - a[0]);
  const s = t * t * (3 - 2 * t);
  return [1, 2, 3, 4, 5].map(j => mix(a[j], b[j], s));
}
// 0 at full day, 1 at full night
const night = h => { const d = Math.cos((h - 12.5) / 24 * Math.PI * 2); return clamp((-d + .15) / .75, 0, 1); };
const golden = h => Math.max(0, 1 - Math.abs(h - 6.3) / 1.2) + Math.max(0, 1 - Math.abs(h - 18.3) / 1.3);
// share of "evening only" windows that are lit
const evening = h => h >= 17 ? 1 : h < 2 ? 1 - h / 2 * .85 : h < 5 ? .15 : h < 7 ? .15 + (h - 5) / 2 * .25 : .4;
const NAMES = [[0, 'Midnight'], [1, 'Night'], [3, 'Deep night'], [5, 'Before dawn'], [6, 'Sunrise'], [7.5, 'Morning'], [11, 'Midday'], [14, 'Afternoon'], [17, 'Golden hour'], [18, 'Sunset'], [19.2, 'Dusk'], [20.5, 'Evening'], [22.5, 'Night']];
const phaseName = h => { let r = NAMES[0][1]; for (const [k, v] of NAMES) if (k <= h) r = v; return r; };
const nowHour = () => { const d = new Date(); return d.getHours() + d.getMinutes() / 60 + d.getSeconds() / 3600; };
const fmt = h => { const m = Math.floor(mod24(h) * 60 + 1e-6) % 1440; return String(Math.floor(m / 60)).padStart(2, '0') + ':' + String(m % 60).padStart(2, '0'); };
function rnd(a, b) { return a + Math.random() * (b - a); }
function mulberry(a) { return () => { a |= 0; a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
const mkCanvas = (w, h) => { const c = document.createElement('canvas'); c.width = Math.max(1, Math.ceil(w)); c.height = Math.max(1, Math.ceil(h)); return c; };

/* ---------- sprite cache (glows, puffs, tails): no per-frame gradients ---------- */
const cache = new Map();
function spr(key, w, h, fn) {
  let c = cache.get(key); if (c) return c;
  if (cache.size > 90) cache.clear();
  c = mkCanvas(w, h); fn(c.getContext('2d'), w, h); cache.set(key, c); return c;
}
const glow = col => spr('g' + qk(col), 128, 128, (g) => {
  const r = g.createRadialGradient(64, 64, 0, 64, 64, 64);
  r.addColorStop(0, rgb(col, 1)); r.addColorStop(.18, rgb(col, .4)); r.addColorStop(.5, rgb(col, .09)); r.addColorStop(1, rgb(col, 0));
  g.fillStyle = r; g.fillRect(0, 0, 128, 128);
});
const puff = col => spr('p' + qk(col), 96, 96, (g) => {
  const r = g.createRadialGradient(48, 48, 0, 48, 48, 48);
  r.addColorStop(0, rgb(col, 1)); r.addColorStop(.55, rgb(col, .38)); r.addColorStop(1, rgb(col, 0));
  g.fillStyle = r; g.fillRect(0, 0, 96, 96);
});
const tail = col => spr('t' + qk(col), 48, 4, (g) => {
  const l = g.createLinearGradient(0, 0, 48, 0); l.addColorStop(0, rgb(col, 0)); l.addColorStop(1, rgb(col, 1));
  g.fillStyle = l; g.fillRect(0, 1, 48, 2);
});
const rays = () => spr('rays', 512, 512, (g) => {
  g.translate(256, 256);
  const r = g.createRadialGradient(0, 0, 0, 0, 0, 256);
  r.addColorStop(0, 'rgba(255,214,170,.9)'); r.addColorStop(.35, 'rgba(255,190,140,.35)'); r.addColorStop(1, 'rgba(255,170,120,0)');
  g.fillStyle = r;
  const rr = mulberry(7);
  for (let i = 0; i < 18; i++) {
    const a = i / 18 * Math.PI * 2 + rr() * .2, w = .03 + rr() * .07;
    g.beginPath(); g.moveTo(0, 0); g.arc(0, 0, 256 * (.6 + rr() * .4), a - w, a + w); g.closePath(); g.fill();
  }
});
function moonSprite(phase) {
  return spr('m' + Math.round(phase * 60), 96, 96, (g) => {
    const R = 40; g.translate(48, 48);
    g.fillStyle = 'rgba(190,200,240,.16)'; g.beginPath(); g.arc(0, 0, R, 0, 7); g.fill(); // earthshine
    let p = phase; if (p > .5) { g.scale(-1, 1); p = 1 - p; }
    const k = Math.cos(p * Math.PI * 2), lit = new Path2D();
    lit.arc(0, 0, R, -Math.PI / 2, Math.PI / 2, false);
    lit.ellipse(0, 0, Math.abs(k) * R, R, 0, Math.PI / 2, -Math.PI / 2, k > 0);
    g.fillStyle = '#eef2ff'; g.fill(lit);
    g.save(); g.clip(lit); g.fillStyle = 'rgba(150,160,200,.28)';
    for (const [x, y, r] of [[-12, -10, 8], [10, 8, 6], [-4, 16, 5], [16, -14, 4], [-20, 10, 4], [4, -22, 3]]) { g.beginPath(); g.arc(x, y, r, 0, 7); g.fill(); }
    g.restore();
  });
}
// days into the lunar cycle (0 new, .5 full)
const moonPhase = () => (((Date.now() - Date.UTC(2000, 0, 6, 18, 14)) / 864e5 / 29.530588853) % 1 + 1) % 1;

/* ---------- scene ---------- */
let W = 0, H = 0, DPR = 1, qualityCap = 2, ground = 0;
const BAND = 240;
let stars = [], clouds = [], mtn = [], ridge = [], cityPath = null, antennas = [], winA = null, winB = null;
let packets = [], sparks = [], shoot = null, flocks = [], flash = 0;
let aur = null, aurOn = false, aurI = .2, moonP = moonPhase();
let skyG = null, skyK = '', grG = null, grK = '';

function auroraSeed() {
  const d = new Date(Date.now() - 12 * 3600e3); // the night that started this evening
  const r = mulberry((d.getFullYear() * 10000 + (d.getMonth() + 1) * 100 + d.getDate()) * 2654435761 >>> 0);
  aurOn = r() < .4;
  aurI = .16 + r() * .1;
  return r;
}
function buildAurora() {
  aur = null; const r = auroraSeed(); if (!aurOn) return;
  const pink = r() < .3, w = Math.ceil(W / 2), h = Math.ceil(H * .2);
  const cA = pink ? [255, 110, 200] : [90, 255, 170], cB = pink ? [140, 110, 255] : [120, 120, 255];
  aur = mkCanvas(w, h); const g = aur.getContext('2d');
  const gr = g.createLinearGradient(0, 0, 0, -1);
  gr.addColorStop(0, rgb(cA, 0)); gr.addColorStop(.06, rgb(cA, 1)); gr.addColorStop(.45, rgb(mix(cA, cB, .5), .4)); gr.addColorStop(1, rgb(cB, 0));
  g.fillStyle = gr;
  const s = [r() * 6.28, r() * 6.28, r() * 6.28, r() * 6.28], f1 = 1 + r() * 1.5, f2 = 3 + r() * 3;
  for (let x = 0; x < w; x++) {
    const u = x / w;
    const y0 = h * (.86 - .2 * (Math.sin(u * 6.28 * f1 + s[0]) * .6 + Math.sin(u * 6.28 * f2 + s[1]) * .4 + 1) / 2);
    const len = h * (.35 + .4 * (.5 + .5 * Math.sin(u * 40 + s[2]) * Math.sin(u * 9 + s[3])));
    g.globalAlpha = clamp((.25 + .75 * Math.max(0, Math.sin(x * .13 + s[2]) * .5 + Math.sin(x * .029 + s[3]) * .5)) * Math.pow(Math.sin(Math.PI * u), .7), 0, 1);
    g.save(); g.translate(x, y0); g.scale(1, len); g.fillRect(0, -1, 1.3, 1); g.restore();
  }
}

function build() {
  DPR = Math.min(2, qualityCap, devicePixelRatio || 1);
  W = innerWidth; H = innerHeight;
  cv.width = Math.round(W * DPR); cv.height = Math.round(H * DPR);
  cx.setTransform(DPR, 0, 0, DPR, 0, 0);
  ground = Math.round(H * .78);
  cache.clear(); skyK = grK = '';
  stars = Array.from({ length: Math.min(520, Math.round(W * H / 5200)) }, () => ({ x: Math.random() * W, y: Math.random() * ground * .9, r: Math.random() ** 3 * 1.6 + .4, p: Math.random() * 6.28, s: rnd(.5, 2) }));
  clouds = Array.from({ length: 7 }, () => ({ x: Math.random() * W, y: rnd(.1, .46) * H, w: rnd(180, 420), sp: rnd(4, 12), seed: Math.random() * 100 }));
  // mountains (filled) + their ridge lines (stroked for a rim light)
  mtn = []; ridge = [];
  for (let layer = 0; layer < 2; layer++) {
    const fill = new Path2D(), rid = new Path2D(); let x = -20, first = true; const base = ground - (layer ? 40 : 110);
    fill.moveTo(-20, H + 10);
    while (x < W + 140) {
      const y = base - rnd(20, layer ? 70 : 150) * (0.6 + Math.sin(x / 300 + layer) * .4);
      fill.lineTo(x, y); first ? rid.moveTo(x, y) : rid.lineTo(x, y); first = false; x += rnd(60, 140);
    }
    fill.lineTo(W + 140, H + 10); fill.closePath(); mtn.push(fill); ridge.push(rid);
  }
  // city skyline: one path, windows pre-drawn into two band canvases
  cityPath = new Path2D(); antennas = [];
  const blds = []; let x = -20;
  while (x < W + 20) {
    const w = rnd(26, 70), h = rnd(40, 190) * (0.55 + 0.45 * Math.abs(Math.sin(x / 260)));
    cityPath.rect(x, ground - h, w, h + 4);
    if (Math.random() < .25 && h > 70) cityPath.rect(x + w * .25, ground - h - 10, w * .5, 12);
    if (Math.random() < .12) { cityPath.rect(x + w / 2 - 1, ground - h - 22, 2, 22); antennas.push({ x: x + w / 2, y: ground - h - 23, p: Math.random() * 6 }); }
    blds.push([x, w, h]); x += w + rnd(2, 10);
  }
  winA = mkCanvas(W * DPR, BAND * DPR); winB = mkCanvas(W * DPR, BAND * DPR);
  const ga = winA.getContext('2d'), gb = winB.getContext('2d');
  ga.setTransform(DPR, 0, 0, DPR, 0, 0); gb.setTransform(DPR, 0, 0, DPR, 0, 0);
  const top = ground - BAND;
  for (const [bx, bw, bh] of blds) for (let wy = ground - bh + 8; wy < ground - 6; wy += 9) for (let wx = bx + 5; wx < bx + bw - 5; wx += 7) {
    const r = Math.random(); if (r > .36) continue;
    const g = r < .14 ? ga : gb;
    g.fillStyle = Math.random() < .8 ? 'rgba(255,214,140,.9)' : 'rgba(150,200,255,.9)'; g.fillRect(wx, wy - top, 3, 4);
  }
  if (!packets.length) packets = Array.from({ length: 34 }, () => newPacket(true));
  else for (const p of packets) if (p.x > W + 50) Object.assign(p, newPacket(false));
  sparks = []; flocks = []; moonP = moonPhase();
  buildAurora();
}
function newPacket(any) { return { x: any ? Math.random() * W : -20 - Math.random() * 60, lane: Math.floor(Math.random() * 5), v: rnd(70, 150), ph: Math.random() * 6.28, passed: false }; }
const laneY = (p, t) => ground - 230 + p.lane * 22 + Math.sin(p.x / 140 + p.ph + t * .6) * 8;
function newFlock() {
  const dir = Math.random() < .5 ? 1 : -1, k = 4 + Math.floor(Math.random() * 6), birds = [];
  for (let j = 0; j < k; j++) { const s = j % 2 ? 1 : -1, r = Math.ceil(j / 2); birds.push({ dx: -r * 13 * dir, dy: s * r * 8, ph: Math.random() * 6 }); }
  return { x: dir > 0 ? -80 : W + 80, y: rnd(.42, .6) * H, vx: dir * rnd(26, 42), birds, s: rnd(.8, 1.15) };
}

let par = 0; // smoothed scroll for parallax
function draw(T, dt, h) {
  const [top, mid, hor, ac, ac2] = palette(h), n = night(h), g = golden(h), gg = Math.min(1, g);
  const off = k => -Math.min(par * k, H * .8 * k);

  // sky gradient (re-made only when the hour changes noticeably)
  const sk = Math.round(h * 120) + ':' + ground;
  if (sk !== skyK) { skyK = sk; skyG = cx.createLinearGradient(0, 0, 0, ground); skyG.addColorStop(0, rgb(top)); skyG.addColorStop(.55, rgb(mid)); skyG.addColorStop(1, rgb(hor)); }
  cx.globalAlpha = 1; cx.globalCompositeOperation = 'source-over';
  cx.fillStyle = skyG; cx.fillRect(0, 0, W, H);

  // stars, slowly wheeling with the hour
  if (n > .02) {
    const so = mod24(h + 12) / 24 * W * .25;
    cx.fillStyle = '#ebf0ff';
    for (const s of stars) {
      const a = n * (.45 + .55 * Math.sin(T * s.s + s.p)) * (1 - s.y / ground * .6);
      if (a < .02) continue;
      let x = s.x + so; if (x > W) x -= W;
      cx.globalAlpha = a; cx.fillRect(x, s.y, s.r, s.r);
    }
    cx.globalAlpha = 1;
  }
  // aurora on some nights (same for everyone on a given date)
  if (aur && n > .3) {
    const A = (n - .3) / .7 * aurI * (.85 + .15 * Math.sin(T * .8)), ay = H * .05 + off(.02);
    cx.globalCompositeOperation = 'lighter';
    cx.globalAlpha = A; cx.drawImage(aur, -W * .075 + Math.sin(T * .06) * W * .03, ay, W * 1.15, H * .4);
    cx.globalAlpha = A * .5; cx.drawImage(aur, -W * .1 + Math.cos(T * .045) * W * .05, ay - 10 + Math.sin(T * .25) * 8, W * 1.2, H * .44);
    cx.globalAlpha = 1; cx.globalCompositeOperation = 'source-over';
  }
  // shooting stars
  if (!reduce && dt > 0 && n > .7) {
    if (!shoot && Math.random() < .004) shoot = { x: rnd(W * .2, W), y: rnd(20, H * .3), l: 0 };
    if (shoot) {
      shoot.l += dt * 60; const L = shoot.l, x = shoot.x - L * 9, y = shoot.y + L * 4, al = Math.max(0, 1 - L / 45);
      const sg = cx.createLinearGradient(x, y, x + 90, y - 40); sg.addColorStop(0, `rgba(255,255,255,${al})`); sg.addColorStop(1, 'rgba(255,255,255,0)');
      cx.strokeStyle = sg; cx.lineWidth = 1.6; cx.beginPath(); cx.moveTo(x, y); cx.lineTo(x + 90, y - 40); cx.stroke();
      if (L > 45) shoot = null;
    }
  }

  // sun and moon on arcs
  const so = off(.03), arc = p => ({ x: W * (.08 + .84 * p), y: ground - Math.sin(p * Math.PI) * ground * .78 + so });
  let body = null;
  if (h > 5.6 && h < 18.9) {
    const p = (h - 5.6) / 13.3, s = arc(p), warm = Math.min(1, g * 1.2);
    const r = 32 + warm * 10, col = mix([255, 244, 214], [255, 150, 90], warm);
    cx.globalCompositeOperation = 'lighter';
    if (g > .03) { // horizon glow + light rays at sunrise / sunset
      cx.globalAlpha = gg * .38; cx.drawImage(glow([255, 130, 90]), s.x - W * .45, ground - 170 + off(.08), W * .9, 340);
      cx.save(); cx.globalAlpha = gg * .2; cx.translate(s.x, s.y); cx.rotate(T * .015); const R = r * 15; cx.drawImage(rays(), -R, -R, R * 2, R * 2); cx.restore();
    }
    cx.globalAlpha = .55 - (1 - warm) * .15; cx.drawImage(glow(col), s.x - r * 6, s.y - r * 6, r * 12, r * 12);
    cx.globalAlpha = 1; cx.globalCompositeOperation = 'source-over';
    cx.fillStyle = rgb(mix(col, [255, 255, 255], .5)); cx.beginPath(); cx.arc(s.x, s.y, r, 0, 7); cx.fill();
    body = { x: s.x, col: mix(col, [255, 230, 190], .3), a: (1 - n) * .55 + warm * .3 };
  }
  if (h > 17.8 || h < 6.4) {
    const p = ((h < 12 ? h + 24 : h) - 17.8) / 12.6, m = arc(p), a = Math.min(1, n * 1.3);
    if (a > .01) {
      const lit = .35 + .65 * Math.sin(moonP * Math.PI);
      cx.globalCompositeOperation = 'lighter'; cx.globalAlpha = .4 * a * lit; cx.drawImage(glow([170, 190, 255]), m.x - 150, m.y - 150, 300, 300);
      cx.globalCompositeOperation = 'source-over'; cx.globalAlpha = a; cx.drawImage(moonSprite(moonP), m.x - 26, m.y - 26, 52, 52); cx.globalAlpha = 1;
      if (!body || a > .5) body = { x: m.x, col: [205, 218, 255], a: a * .45 * lit };
    }
  }

  // magnetic field lines between two poles on the horizon, flux flowing along them
  {
    const fo = off(.06), a = .045 + n * .12, fc = mix([190, 242, 100], ac, .3);
    const P1 = W * .1, P2 = W * .9, Py = ground - 14 + fo, path = new Path2D();
    for (let i = 0; i < 7; i++) {
      const t = (i + 1) / 7, hg = ground * (.06 + .34 * t) * (1 + .03 * Math.sin(T * .6 + i * 1.3)) * 1.33;
      path.moveTo(P1, Py); path.bezierCurveTo(P1 + W * .12 * t, Py - hg, P2 - W * .12 * t, Py - hg, P2, Py);
    }
    for (let i = 0; i < 3; i++) { // outer loops closing off-screen
      const t = (i + 1) / 3, hg = ground * (.1 + .16 * t);
      path.moveTo(P1, Py); path.bezierCurveTo(P1 - W * .02, Py - hg, -W * .05 * t, Py - hg * .7, -W * .12 * t, Py);
      path.moveTo(P2, Py); path.bezierCurveTo(P2 + W * .02, Py - hg, W + W * .05 * t, Py - hg * .7, W + W * .12 * t, Py);
    }
    cx.save();
    cx.lineWidth = 1; cx.strokeStyle = rgb(fc, a); cx.stroke(path);
    cx.globalCompositeOperation = 'lighter';
    cx.setLineDash([3, 22]); cx.lineDashOffset = -T * 26; cx.lineWidth = 1.8; cx.strokeStyle = rgb(fc, Math.min(1, a * 2.4)); cx.stroke(path);
    cx.setLineDash([]);
    const pg = glow(fc), pa = (.22 + n * .35) * (.85 + .15 * Math.sin(T * 2));
    cx.globalAlpha = pa; cx.drawImage(pg, P1 - 50, Py - 50, 100, 100); cx.drawImage(pg, P2 - 50, Py - 50, 100, 100);
    cx.restore();
  }

  // clouds: white by day, pink at golden hour, faint blue at night
  {
    const cc = mix(mix([255, 255, 255], [255, 170, 160], gg), [70, 80, 140], n), pf = puff(cc), co = off(.05);
    cx.globalAlpha = .42 - n * .28;
    for (const c of clouds) {
      c.x += c.sp * dt; if (c.x - c.w > W) c.x = -c.w;
      for (let i = 0; i < 5; i++) {
        const bx = c.x + i * c.w / 5, by = c.y + Math.sin(c.seed + i) * 10 + co, br = c.w / 4 * (0.7 + .3 * Math.sin(c.seed * 3 + i));
        cx.drawImage(pf, bx - br, by - br, br * 2, br * 2);
      }
    }
    cx.globalAlpha = 1;
  }

  // birds by day
  if (!reduce && dt > 0 && n < .35 && flocks.length < 2 && Math.random() < dt / 9) flocks.push(newFlock());
  if (flocks.length) {
    const ba = clamp(1 - n / .5, 0, 1) * .55;
    cx.strokeStyle = `rgba(18,22,40,${ba})`; cx.lineWidth = 1.4; cx.lineCap = 'round';
    for (let i = flocks.length - 1; i >= 0; i--) {
      const f = flocks[i]; f.x += f.vx * dt;
      if (f.x < -260 || f.x > W + 260) { flocks.splice(i, 1); continue; }
      if (ba <= 0) continue;
      cx.beginPath();
      for (const b of f.birds) {
        const x = f.x + b.dx, y = f.y + b.dy + Math.sin(T * 1.3 + b.ph) * 2, w = 6 * f.s, fl = Math.sin(T * 9 + b.ph) * 3.5 * f.s;
        cx.moveTo(x - w, y - fl); cx.quadraticCurveTo(x - w * .4, y - 2, x, y); cx.quadraticCurveTo(x + w * .4, y - 2, x + w, y - fl);
      }
      cx.stroke();
    }
    cx.lineCap = 'butt';
  }

  // mountains, tinted by the horizon, with a faint accent rim light
  for (let i = 0; i < 2; i++) {
    cx.save(); cx.translate(0, off(i ? .11 : .08));
    cx.fillStyle = rgb(mix(hor, [8, 10, 30], .55 + i * .2 + n * .2)); cx.fill(mtn[i]);
    cx.strokeStyle = rgb(mix(i ? ac : hor, [255, 255, 255], .25), (i ? .1 : .06) + g * .22 + n * .04); cx.lineWidth = 1; cx.stroke(ridge[i]);
    cx.restore();
  }

  // the filter wall and the packets that get through it
  const oc = off(.15);
  {
    const wx = W * .62, wy = ground - 270 + oc, wh = 160, wallA = .18 + n * .25 + flash * .35;
    flash = Math.max(0, flash - dt * 2.5);
    cx.fillStyle = `rgba(255,80,110,${wallA * .35})`; cx.fillRect(wx - 2, wy, 4, wh);
    if (flash > .02) { cx.globalCompositeOperation = 'lighter'; cx.globalAlpha = flash * .5; cx.drawImage(glow([255, 80, 110]), wx - 40, wy - 10, 80, wh + 20); cx.globalAlpha = 1; cx.globalCompositeOperation = 'source-over'; }
    for (let y = wy; y < wy + wh; y += 10) { cx.fillStyle = `rgba(255,90,120,${(wallA * (0.4 + 0.6 * Math.abs(Math.sin(y * .1 + T * 2)))).toFixed(3)})`; cx.fillRect(wx - 7, y, 14, 2); }
    const ta = tail(ac), tb = tail(ac2), pa = .55 + n * .4, ha = mix(ac, [255, 255, 255], .5), hb = mix(ac2, [255, 255, 255], .5);
    for (const p of packets) {
      p.x += p.v * dt; const y = laneY(p, T) + oc;
      if (!p.passed && p.x > wx) { p.passed = true; flash = Math.min(1, flash + .3); if (!reduce) for (let k = 0; k < 6; k++) sparks.push({ x: wx, y, vx: rnd(-60, 120), vy: rnd(-80, 80), l: 1, red: k < 2 }); }
      cx.globalAlpha = pa; cx.drawImage(p.passed ? tb : ta, p.x - 46, y - 2, 46, 4);
      cx.fillStyle = rgb(p.passed ? hb : ha); cx.fillRect(p.x - 2, y - 2, 4, 4);
      if (p.x > W + 50) Object.assign(p, newPacket(false));
    }
    cx.globalAlpha = 1;
    for (let i = sparks.length - 1; i >= 0; i--) {
      const s = sparks[i]; s.x += s.vx * dt; s.y += s.vy * dt; s.l -= dt * 1.8;
      if (s.l <= 0) { sparks.splice(i, 1); continue; }
      cx.fillStyle = s.red ? `rgba(255,90,110,${s.l.toFixed(3)})` : rgb(ac2, s.l.toFixed(3)); cx.fillRect(s.x, s.y, 2.5, 2.5);
    }
  }

  // city
  const G = ground + oc, eve = n * evening(h);
  cx.save(); cx.translate(0, oc);
  cx.fillStyle = rgb(mix(hor, [5, 6, 18], .82 + n * .1)); cx.fill(cityPath);
  if (n > .05) { cx.globalAlpha = Math.min(1, n * 1.2); cx.drawImage(winA, 0, ground - BAND, W, BAND); }
  if (eve > .03) { cx.globalAlpha = Math.min(1, eve * 1.2); cx.drawImage(winB, 0, ground - BAND, W, BAND); }
  cx.globalAlpha = 1;
  for (const a of antennas) if (Math.sin(T * 3 + a.x) > 0) { cx.fillStyle = `rgba(255,60,80,${(.4 + n * .6).toFixed(3)})`; cx.beginPath(); cx.arc(a.x, a.y, 2.2, 0, 7); cx.fill(); }
  cx.restore();

  // ground (calm water): reflections and the glow line
  const gk = Math.round(h * 60) + ':' + H;
  if (gk !== grK) { grK = gk; grG = cx.createLinearGradient(0, 0, 0, H - ground); grG.addColorStop(0, rgb(mix(hor, [3, 4, 12], .86))); grG.addColorStop(1, '#030409'); }
  cx.save(); cx.translate(0, G); cx.fillStyle = grG; cx.fillRect(0, 0, W, H - G + 1); cx.restore();
  if (n > .1) {
    cx.save(); cx.globalAlpha = n * .2; cx.translate(0, G); cx.scale(1, -.5);
    cx.drawImage(winA, 0, -BAND, W, BAND); if (eve > .03) { cx.globalAlpha = eve * .2; cx.drawImage(winB, 0, -BAND, W, BAND); }
    cx.restore();
  }
  if (body && body.a > .04) {
    cx.fillStyle = rgb(body.col);
    for (let k = 0; k < 11; k++) {
      const yy = G + 5 + k * k * 1.7; if (yy > H) break;
      const w = (40 - k * 3) * (.5 + .5 * Math.sin(T * 2.3 + k * 1.7));
      cx.globalAlpha = body.a * .4 * (1 - k / 11); cx.fillRect(body.x - w / 2 + Math.sin(T + k) * 3, yy, w, 1.6);
    }
    cx.globalAlpha = 1;
  }
  cx.fillStyle = rgb(ac, .05 + n * .05); cx.fillRect(0, G + 1, W, 14);
  cx.fillStyle = rgb(ac, .08 + n * .06); cx.fillRect(0, G + 1, W, 4);
  cx.fillStyle = rgb(ac, .35 + n * .3); cx.fillRect(0, G, W, 1);
}

/* ---------- the time machine dial ---------- */
const CSS = `
.skd{position:fixed;left:18px;bottom:18px;z-index:30;width:min(548px,calc(100vw - 36px));box-sizing:border-box;padding:10px 12px 7px;border-radius:16px;background:rgba(6,8,24,.75);border:1px solid rgba(255,255,255,.12);backdrop-filter:blur(12px) saturate(1.2);-webkit-backdrop-filter:blur(12px) saturate(1.2);box-shadow:0 14px 36px rgba(0,0,0,.45),inset 0 1px 0 rgba(255,255,255,.06);color:#eef1ff;font-family:inherit;font-size:13px;line-height:1.2;user-select:none;-webkit-user-select:none;-webkit-tap-highlight-color:transparent}
.skd *{box-sizing:border-box}
.skd-r1{display:flex;align-items:center;gap:7px;min-width:0}
.skd button{appearance:none;-webkit-appearance:none;margin:0;background:rgba(255,255,255,.05);border:1px solid rgba(255,255,255,.12);color:rgba(232,236,255,.8);border-radius:8px;height:26px;padding:0 8px;font:inherit;font-size:11.5px;cursor:pointer;display:inline-flex;align-items:center;justify-content:center;gap:5px;white-space:nowrap;transition:background .2s,border-color .2s,color .2s,box-shadow .2s}
.skd button:hover{border-color:var(--ac);color:#fff;background:rgba(255,255,255,.09)}
.skd button:focus-visible,.skd-strip:focus-visible{outline:2px solid var(--ac);outline-offset:2px}
.skd button.skd-play{width:28px;height:28px;padding:0;border-radius:50%;background:var(--ac);border-color:var(--ac);color:#0a0b1e;box-shadow:0 0 14px -3px var(--ac)}
.skd button.skd-play:hover{color:#0a0b1e;background:var(--ac);filter:brightness(1.12)}
.skd button.skd-speed{width:34px;padding:0;font-family:var(--mono,ui-monospace,Consolas,monospace);font-size:11px}
.skd-time{font-family:var(--mono,ui-monospace,Consolas,monospace);font-size:17px;font-weight:600;letter-spacing:.5px;min-width:52px;color:#fff;font-variant-numeric:tabular-nums}
.skd-phase{color:rgba(232,236,255,.74);font-size:12px;min-width:78px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;display:inline-flex;align-items:center;gap:6px}
.skd-phase::before{content:"";width:6px;height:6px;border-radius:50%;background:var(--ac);box-shadow:0 0 8px var(--ac);flex:none}
.skd-chips{display:flex;gap:4px;margin-left:auto}
.skd .skd-chips button{height:22px;padding:0 8px;border-radius:99px;font-size:11px}
.skd button.skd-live{font-family:var(--mono,ui-monospace,Consolas,monospace);font-size:10.5px;font-weight:700;letter-spacing:1px;padding:0 8px}
.skd button.skd-live::before{content:"";width:6px;height:6px;border-radius:50%;background:currentColor;opacity:.6}
.skd button.skd-live.on{background:var(--ac);border-color:var(--ac);color:#0b0b1e;box-shadow:0 0 14px -2px var(--ac)}
.skd button.skd-live.on::before{opacity:1;animation:skdPulse 1.6s ease-in-out infinite}
@keyframes skdPulse{50%{opacity:.25}}
.skd button.skd-min{width:24px;padding:0}
.skd-min svg{transition:transform .25s}
.skd.min .skd-min svg{transform:rotate(180deg)}
.skd-r2{position:relative;margin-top:9px}
.skd-strip{position:relative;height:16px;border-radius:6px;cursor:pointer;touch-action:none}
.skd-strip canvas{position:absolute;inset:0;width:100%;height:100%;border-radius:6px;display:block}
.skd-strip::after{content:"";position:absolute;inset:0;border-radius:6px;box-shadow:inset 0 0 0 1px rgba(255,255,255,.14);pointer-events:none}
.skd-head{position:absolute;top:-4px;bottom:-4px;width:2px;margin-left:-1px;background:#fff;border-radius:2px;box-shadow:0 0 8px var(--ac),0 0 2px #000;pointer-events:none;z-index:2}
.skd-head::before{content:"";position:absolute;left:50%;top:-5px;width:11px;height:11px;margin-left:-5.5px;border-radius:50%;background:var(--ac);border:2px solid #fff;box-sizing:border-box;box-shadow:0 0 10px var(--ac)}
.skd-now{position:absolute;bottom:2px;width:5px;height:5px;margin-left:-2.5px;border-radius:50%;background:#fff;box-shadow:0 0 0 1.5px rgba(0,0,0,.5);pointer-events:none;z-index:1}
.skd-hov{position:absolute;bottom:calc(100% + 12px);transform:translateX(-50%);padding:2px 7px;border-radius:6px;background:rgba(0,0,0,.78);border:1px solid rgba(255,255,255,.12);font-family:var(--mono,ui-monospace,Consolas,monospace);font-size:11px;color:#fff;opacity:0;transition:opacity .15s;pointer-events:none;white-space:nowrap;z-index:3}
.skd-strip:hover .skd-hov{opacity:1}
.skd-lbl{position:relative;height:12px;margin-top:4px;font-family:var(--mono,ui-monospace,Consolas,monospace);font-size:9.5px;color:rgba(232,236,255,.5)}
.skd-lbl span{position:absolute;top:0;transform:translateX(-50%)}
.skd-lbl span:first-child{transform:none}.skd-lbl span:last-child{transform:translateX(-100%)}
.skd.min{width:auto;padding:7px 9px}
.skd.min .skd-r2,.skd.min .skd-chips{display:none}
@media (max-width:640px){.skd-chips{display:none}}
@media (max-width:560px){.skd{left:10px;right:10px;bottom:10px;width:auto;padding:8px 10px 6px;border-radius:14px}.skd.min{right:auto}.skd-time{font-size:15px;min-width:46px}.skd-phase{min-width:0;flex:1}.skd.min .skd-phase{flex:none;max-width:110px}}
@media (prefers-reduced-motion:reduce){.skd *,.skd *::before{transition:none!important;animation:none!important}}
`;
const IC_PLAY = '<svg viewBox="0 0 12 12" width="11" height="11" aria-hidden="true"><path d="M3.2 1.6v8.8l7.2-4.4z" fill="currentColor"/></svg>';
const IC_PAUSE = '<svg viewBox="0 0 12 12" width="11" height="11" aria-hidden="true"><path d="M2.6 1.6h2.6v8.8H2.6zM6.8 1.6h2.6v8.8H6.8z" fill="currentColor"/></svg>';
const IC_CHEV = '<svg viewBox="0 0 12 12" width="11" height="11" aria-hidden="true"><path d="M2.5 4.2 6 7.8l3.5-3.6" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg>';
const CHIPS = [['Sunrise', 6.3], ['Noon', 12.5], ['Sunset', 18.3], ['Night', 23]];

const style = document.createElement('style'); style.id = 'skd-style'; style.textContent = CSS; // time-machine panel removed: the sky simply follows the visitor's clock
const dial = document.createElement('div');
dial.className = 'skd'; dial.setAttribute('role', 'group'); dial.setAttribute('aria-label', 'Sky time machine');
dial.innerHTML =
  `<div class="skd-r1">
    <button class="skd-play" data-magnet title="Play the whole day (P)" aria-label="Play the day as a time-lapse">${IC_PLAY}</button>
    <button class="skd-speed" data-magnet title="Time-lapse speed">1×</button>
    <span class="skd-time" aria-live="off">--:--</span>
    <span class="skd-phase"></span>
    <span class="skd-chips">${CHIPS.map(([l, h]) => `<button data-magnet data-h="${h}" title="Jump to ${l.toLowerCase()}">${l}</button>`).join('')}</span>
    <button class="skd-live on" data-magnet title="Back to your real time (L)">LIVE</button>
    <button class="skd-min" data-magnet title="Show / hide the timeline" aria-label="Show or hide the timeline">${IC_CHEV}</button>
  </div>
  <div class="skd-r2">
    <div class="skd-strip" role="slider" tabindex="0" aria-label="Time of day" aria-valuemin="0" aria-valuemax="24" title="Drag to any hour  ·  [ and ] step one hour">
      <canvas></canvas><i class="skd-now"></i><i class="skd-head"></i><span class="skd-hov"></span>
    </div>
    <div class="skd-lbl"><span style="left:0">00</span><span style="left:25%">06</span><span style="left:50%">12</span><span style="left:75%">18</span><span style="left:100%">24</span></div>
  </div>`;
/* panel not attached */
const $ = s => dial.querySelector(s);
const elPlay = $('.skd-play'), elSpeed = $('.skd-speed'), elTime = $('.skd-time'), elPhase = $('.skd-phase'), elLive = $('.skd-live'), elMin = $('.skd-min');
const strip = $('.skd-strip'), stripCv = $('.skd-strip canvas'), elHead = $('.skd-head'), elNow = $('.skd-now'), elHov = $('.skd-hov');

let minPref = null; try { minPref = localStorage.getItem('skdMin'); } catch (e) { /* storage blocked */ }
if (minPref === '1' || (minPref === null && matchMedia('(max-width:560px)').matches)) dial.classList.add('min');
elMin.addEventListener('click', () => {
  const m = dial.classList.toggle('min');
  try { localStorage.setItem('skdMin', m ? '1' : '0'); } catch (e) { /* ignore */ }
  if (!m) drawStrip();
});

// the whole day at a glance, painted with the sky's own colours
function drawStrip() {
  const w = strip.clientWidth, h = strip.clientHeight; if (!w || !h) return;
  const d = Math.min(2, devicePixelRatio || 1), cw = Math.round(w * d), ch = Math.round(h * d);
  stripCv.width = cw; stripCv.height = ch;
  const g = stripCv.getContext('2d'), r = mulberry(11);
  for (let x = 0; x < cw; x++) {
    const hr = (x + .5) / cw * 24, [t, m, ho] = palette(hr), gr = g.createLinearGradient(0, 0, 0, ch);
    gr.addColorStop(0, rgb(t)); gr.addColorStop(.5, rgb(m)); gr.addColorStop(1, rgb(ho));
    g.fillStyle = gr; g.fillRect(x, 0, 1, ch);
    const n = night(hr); if (n > .5 && r() < .12) { g.fillStyle = `rgba(255,255,255,${(n * .8).toFixed(2)})`; g.fillRect(x, r() * ch * .6, d, d); }
  }
  for (let k = 1; k < 24; k++) { const x = Math.round(k / 24 * cw); g.fillStyle = k % 6 ? 'rgba(0,0,0,.28)' : 'rgba(0,0,0,.45)'; g.fillRect(x, k % 6 ? ch * .62 : 0, d, k % 6 ? ch * .38 : ch); }
}

/* ---------- state ---------- */
let live = true, playing = false, speedI = 0, dragging = false, wrapGlide = true;
const SPEEDS = [1, 4]; // hours per second (1x = a whole day in 24 s)
let target = nowHour(), shown = target;
{
  const q = new URLSearchParams(location.search).get('h');
  if (q !== null && q.trim() !== '' && isFinite(+q)) { live = false; target = shown = mod24(+q); }
}
function syncButtons() {
  elLive.classList.toggle('on', live); elLive.setAttribute('aria-pressed', live);
  elPlay.innerHTML = playing ? IC_PAUSE : IC_PLAY; elPlay.setAttribute('aria-pressed', playing);
  elPlay.title = playing ? 'Pause (P)' : 'Play the whole day (P)';
  elSpeed.textContent = SPEEDS[speedI] + '×';
  lastUi = -1; // let the next frame refresh labels, variables and the event
}
function setHour(h, linear) { live = false; playing = false; wrapGlide = !linear; target = Math.min(23.999, mod24(+h || 0)); syncButtons(); kick(); }
function play() { if (!playing) { live = false; playing = true; target = shown; syncButtons(); kick(); } }
function pause() { if (playing) { playing = false; target = shown; syncButtons(); kick(); } }
function goLive() { live = true; playing = false; wrapGlide = true; syncButtons(); kick(); }
function stepHour(d) { const h = playing ? shown : target; setHour(d > 0 ? Math.floor(h + 1e-6) + 1 : Math.ceil(h - 1e-6) - 1); }

elPlay.addEventListener('click', () => playing ? pause() : play());
elSpeed.addEventListener('click', () => { speedI = (speedI + 1) % SPEEDS.length; syncButtons(); });
elLive.addEventListener('click', goLive);
dial.querySelectorAll('.skd-chips button').forEach(b => b.addEventListener('click', () => setHour(+b.dataset.h)));

const stripHour = e => { const r = strip.getBoundingClientRect(); return clamp((e.clientX - r.left) / r.width, 0, .99996) * 24; };
strip.addEventListener('pointerdown', e => {
  if (e.button) return; dragging = true; try { strip.setPointerCapture(e.pointerId); } catch (x) { /* ignore */ }
  setHour(stripHour(e), true); e.preventDefault();
});
strip.addEventListener('pointermove', e => {
  const h = stripHour(e); elHov.textContent = fmt(h) + ' · ' + phaseName(h); elHov.style.left = (h / 24 * 100) + '%';
  if (dragging) setHour(h, true);
});
const endDrag = () => { if (dragging) { dragging = false; kick(); } };
strip.addEventListener('pointerup', endDrag); strip.addEventListener('pointercancel', endDrag); strip.addEventListener('lostpointercapture', endDrag);
strip.addEventListener('keydown', e => {
  const k = e.key, h = playing ? shown : target, m = { ArrowLeft: -.25, ArrowDown: -.25, ArrowRight: .25, ArrowUp: .25, PageDown: -1, PageUp: 1 };
  if (k in m) setHour(h + m[k]); else if (k === 'Home') setHour(0, true); else if (k === 'End') setHour(23.99, true); else return;
  e.preventDefault(); e.stopPropagation();
});
if (false) addEventListener('keydown', e => {
  if (e.ctrlKey || e.metaKey || e.altKey || e.defaultPrevented) return;
  const t = e.target; if (t && (t.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(t.tagName))) return;
  const k = e.key;
  if (k === '[') stepHour(-1); else if (k === ']') stepHour(1);
  else if (k === 'p' || k === 'P') playing ? pause() : play();
  else if (k === 'l' || k === 'L') goLive();
  else return;
  e.preventDefault();
});

/* ---------- UI + CSS variables + event ---------- */
let lastUi = -1, lastVarT = 0, lastVars = '', lastEvt = { h: -9, live: null, phase: '', playing: null }, lastNowT = 0;
function ui(h, nowMs, force) {
  if (!force && Math.abs(h - lastUi) < .004) return; lastUi = h;
  const n = night(h), ph = phaseName(h);
  if (force || nowMs - lastVarT > (playing || dragging ? 90 : 0)) {
    lastVarT = nowMs;
    const [, , , ac, ac2] = palette(h), v = toHex(ac) + toHex(ac2) + (.25 + (1 - n) * .5).toFixed(3);
    if (v !== lastVars) {
      lastVars = v; const st = rootEl.style;
      st.setProperty('--ac', v.slice(0, 7)); st.setProperty('--ac2', v.slice(7, 14)); st.setProperty('--scrim', v.slice(14));
    }
  }
  const t = fmt(h); if (elTime.textContent !== t) elTime.textContent = t;
  if (elPhase.textContent !== ph) elPhase.textContent = ph;
  elHead.style.left = (h / 24 * 100).toFixed(3) + '%';
  strip.setAttribute('aria-valuenow', h.toFixed(2)); strip.setAttribute('aria-valuetext', t + ' ' + ph);
  if (force || Math.abs(h - lastEvt.h) > .05 || live !== lastEvt.live || ph !== lastEvt.phase || playing !== lastEvt.playing) {
    lastEvt = { h, live, phase: ph, playing };
    dispatchEvent(new CustomEvent('skyhour', { detail: { hour: +h.toFixed(3), phase: ph, live, night: n > .5, nightness: +n.toFixed(3), playing } }));
  }
}
function uiNow(nowMs) { if (nowMs - lastNowT > 1000) { lastNowT = nowMs; elNow.style.left = (nowHour() / 24 * 100).toFixed(3) + '%'; } }

/* ---------- loop ---------- */
let running = false, last = performance.now(), pAcc = 0, pN = 0, pT0 = performance.now();
const needAnim = () => !reduce || playing || dragging;
function frame(now) {
  const raw = Math.max(0, (now - last) / 1000), dt = Math.min(.05, raw); last = now;
  if (live) target = nowHour();
  if (playing) { target = mod24(target + dt * SPEEDS[speedI]); shown = target; }
  else if (reduce) shown = target;
  else {
    let d = target - shown; if (wrapGlide) { if (d > 12) d -= 24; if (d < -12) d += 24; }
    shown = Math.abs(d) < 1e-4 ? target : mod24(shown + d * Math.min(1, dt * (dragging ? 14 : 4.5)));
  }
  if (!reduce) par += (scrollY - par) * Math.min(1, dt * 8);
  draw(now / 1000, reduce ? 0 : dt, shown);
  ui(shown, now); uiNow(now);
  // drop to 1x resolution once if a weak GPU can't keep up
  if (!reduce && now - pT0 > 4000) { pAcc += raw; pN++; if (pAcc > 3) { if (pAcc / pN > 1 / 42 && DPR > 1) { qualityCap = 1; build(); } pAcc = pN = 0; } }
  if (!document.hidden && needAnim()) requestAnimationFrame(frame); else running = false;
}
function kick() { if (!running && !document.hidden) { running = true; last = performance.now(); requestAnimationFrame(frame); } }
document.addEventListener('visibilitychange', () => { if (!document.hidden) { pAcc = pN = 0; pT0 = performance.now(); moonP = moonPhase(); kick(); } });
addEventListener('resize', () => { clearTimeout(build.t); build.t = setTimeout(() => { build(); drawStrip(); kick(); }, 150); });
if (reduce) setInterval(() => { moonP = moonPhase(); kick(); }, 60000);
else setInterval(() => { moonP = moonPhase(); const was = aurOn; auroraSeed(); if (was !== aurOn) buildAurora(); }, 600000);

window.SKY = {
  get hour() { return shown; },
  setHour(h) { setHour(h); },
  play, pause,
  live: goLive,
  get isLive() { return live; },
  get playing() { return playing; },
  get speed() { return SPEEDS[speedI]; },
  set speed(v) { const i = SPEEDS.indexOf(+v); if (i >= 0) { speedI = i; syncButtons(); } },
  get aurora() { return aurOn; }
};

build(); drawStrip(); syncButtons();
ui(shown, performance.now(), true); uiNow(performance.now() + 2000);
kick();
})();
