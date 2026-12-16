/* Z shell: every feature of the app window, shared by all Z themes.
   A theme page sets window.ZTHEME = { id, setOn(on), setMode(n, name), setStats(s), setAnim(on) } before loading this file,
   marks its window with data-z-win, its title-bar button area with data-z-tb and its drag area with data-z-drag,
   and calls Z.toggle(), Z.open('modes'), Z.test() from its own controls. Clickable shell elements carry class "zc"
   (themes use it for their cursor hover look). Outside the app (a plain browser) a small mock answers instead. */
(() => {
const HOST = window.chrome && window.chrome.webview;
const T = window.ZTHEME || {};
if (HOST || /[?&]embed\b/.test(location.search)) document.documentElement.classList.add('zapp');
const W = document.querySelector('[data-z-win]') || document.body;
const MODES = [
  [1, 'Max', 'Strongest all-round. Start here.', 5, 4],
  [2, 'Light', 'Fewer decoys. Lightest on the CPU.', 3, 5],
  [3, 'Max + SYN data', 'An extra trick for stricter filters.', 5, 3],
  [4, 'Hostname disguise', 'Hides the site name between fakes.', 4, 3],
  [5, 'Custom', 'Your own options from custom.txt.', 0, 0]];
const THEMES = [['neon', 'zt-1-neon-rain.html', 'Neon rain city', '#ff3d8b'], ['packet', 'zt-2-packet-run.html', 'Packet run', '#38e1ff'],
  ['bloom', 'zt-3-circuit-bloom.html', 'Circuit bloom', '#5ef0c8'], ['orbit', 'zt-4-orbit-relay.html', 'Orbit relay', '#8fb8ff'],
  ['magnet', 'zt-5-magnet-type.html', 'Magnet type', '#c8ff3c'], ['abyss', 'zt-6-abyss-cable.html', 'Abyss cable', '#3cf0ff']];
let S = { on: false, mode: 1, auto: false, discord: false, riot: false, anim: true, theme: T.id || 'neon', ver: '', build: 'z' };
const esc = t => { const d = document.createElement('div'); d.textContent = t == null ? '' : t; return d.innerHTML; };
const call = (f, ...a) => { try { if (typeof T[f] === 'function') T[f](...a); } catch (e) { console.error(e); } };

/* ---------- host link (or a mock in a plain browser) ---------- */
const post = m => { if (HOST) HOST.postMessage(m); else mock(m); };
function mock(m) {
  const a = m.split(':'), later = (f, ms) => setTimeout(f, ms || 300);
  if (a[0] === 'toggle') later(() => { window.nuState({ on: !S.on }); window.nuLog((S.on ? 'Started: ' : 'Stopped. ') + 'Mode ' + S.mode); });
  else if (a[0] === 'mode') later(() => window.nuState({ mode: +a[1] }));
  else if (a[0] === 'opt') later(() => window.nuState({ [a[1]]: a[2] === '1' }));
  else if (a[0] === 'anim') later(() => window.nuState({ anim: a[1] === '1' }));
  else if (a[0] === 'theme') { const t = THEMES.find(x => x[0] === a[1]); if (t && t[0] !== S.theme) location.href = t[1] + location.search; }
  else if (a[0] === 'test') { window.nuLog('Testing sites...'); later(() => { window.nuLog('Opened 102 of 102 test sites.'); window.nuStats({ sites: [102, 102], games: [117, 120], ping: 38 }); }, 1500); }
  else if (a[0] === 'auto') { window.nuAuto({ running: true, text: 'Testing Mode 1 · Max...' }); later(() => { window.nuState({ mode: 1 }); window.nuAuto({ running: false, text: 'Picked Mode 1 · Max · opened 12 of 12 test sites' }); }, 2200); }
  else if (a[0] === 'net' && a[1] !== 'stop') later(() => window.nuNet({ phase: 'done', full: a[1] === 'full', ping: 38, jitter: 3, loss: 0, loaded: 52, down: a[1] === 'full' ? 41.2 : -1, up: a[1] === 'full' ? 18.7 : -1, bars: [36, 38, 41, 37, 39, 38, 44, 37], level: 0, verdict: 'Good for games and calls.' }), 900);
  else if (a[0] === 'regions') later(() => window.nuRegions([['Mumbai', 38], ['Singapore', 71], ['Frankfurt', 142], ['Virginia', 228], ['Tokyo', 116]]), 900);
  else if (a[0] === 'game') later(() => window.nuGame({ i: +a[1], done: true, on: S.on, rows: [{ name: 'Login', r: 'ok' }, { name: 'Store', r: 'ok' }, { name: 'Game servers', r: 'ok' }] }), 900);
  else if (a[0] === 'live' && a[1] === '1') { const v = []; clearInterval(mock.li); mock.li = setInterval(() => { v.push(30 + Math.random() * 15 | 0); if (v.length > 120) v.shift(); window.nuLive({ v, avg: 38, spikes: 0, loss: 0, usual: 38 }); }, 500); }
  else if (a[0] === 'live') clearInterval(mock.li);
  else if (a[0] === 'debug') mockDebug(a[1]);
  else if (a[0] === 'report') later(() => window.nuReport(true));
  else console.log('[host]', m);
}
function mockDebug(k) {
  const steps = [['admin', 'Administrator rights'], ['files', 'Engine files'], ['conflict', 'Other bypass apps'], ['driver', 'Packet driver'], ['engine', 'Bypass engine running'],
    ['dns', 'Local DNS fix'], ['adapter', 'Wi-Fi DNS setting'], ['upstream', 'Outside DNS servers'], ['internet', 'Internet connection'], ['blocked', 'Blocked sites get through'], ['rescue', 'Connection rescue'], ['proxy', 'Proxy or VPN']];
  if (k === 'logs') return setTimeout(() => window.nuDebugLogs('== Z-NetUnblock logs (demo) ==\n12:01:03 Ready.\n12:01:04 Started: Mode 1 · Max\n== engine ==\nengine: packet driver ready\n'), 400);
  if (k === 'save') return setTimeout(() => window.nuDebugSaved('C:\\Users\\you\\Desktop\\Z-NetUnblock-logs.txt'), 300);
  let i = 0; const out = steps.map(([id, name]) => ({ id, name, st: 'wait', detail: '' }));
  const tick = () => {
    if (i > 0) { const s = out[i - 1]; s.st = s.id === 'blocked' && k === 'run' ? 'fail' : 'ok'; s.detail = s.st === 'fail' ? 'discord.com: reset by the network (the filter saw the name)' : 'fine'; if (s.st === 'fail') s.fix = 'Debug+ will retune the decoy distance and pick the best mode.'; if (k === 'fix' && s.id === 'blocked') { s.st = 'fixed'; s.detail = 'Decoy distance 5 hops: all test sites open'; } }
    if (i < out.length) out[i].st = 'run';
    window.nuDebug({ running: i < out.length, fixing: k === 'fix', steps: out, summary: i < out.length ? 'Checking ' + out[i].name.toLowerCase() + '...' : k === 'fix' ? 'Fixed 1 problem. Everything works now.' : '1 problem found. Press Debug+ to fix it.' });
    if (i++ < out.length) setTimeout(tick, 220);
  };
  tick();
}

/* ---------- sheets ---------- */
let cur = null;
function sheet(id, title, html, tabs) {
  const d = document.createElement('div'); d.className = 'zsheet zskin zs-' + id; d.id = 'zs-' + id;
  d.innerHTML = `<div class="zh"><b>${title}</b><i class="zc zx">✕</i></div>${tabs || ''}<div class="zbody">${html}</div>`;
  d.querySelector('.zx').onclick = () => close();
  W.appendChild(d); return d;
}
function open(id) { if (cur && cur.id !== 'zs-' + id) close(); const d = document.getElementById('zs-' + id); if (!d) return; d.classList.add('open'); cur = d; call('onSheet', id, true);
  if (id === 'net') showTab(tab || 'test'); }
function close() { if (!cur) return; const id = cur.id.slice(3); cur.classList.remove('open'); if (id === 'net') showTab(''); cur = null; call('onSheet', id, false); }
document.addEventListener('keydown', e => { if (e.key === 'Escape') close(); });

/* modes */
const modes = sheet('modes', 'Mode', '<div class="zmode zauto zc" data-auto><div class="zn">A</div><div><div class="zt">Find the best mode</div><div class="zd">Tests the modes and picks the one that works here.</div></div><div></div></div>' +
  MODES.map(([n, name, d, p, s]) => `<div class="zmode zc" data-m="${n}"><div class="zn">${n}</div><div><div class="zt">${esc(name)}</div><div class="zd">${esc(d)}</div></div>` +
    (p ? `<div class="zmeter"><span>power ${'<u class="f"></u>'.repeat(p)}${'<u></u>'.repeat(5 - p)}</span><span>speed ${'<u class="f"></u>'.repeat(s)}${'<u></u>'.repeat(5 - s)}</span></div>` : '<div class="zmeter"><span>edit custom.txt</span></div>') + '</div>').join(''));
modes.querySelectorAll('[data-m]').forEach(e => e.onclick = () => { post('mode:' + e.dataset.m); setTimeout(close, 250); });
const autoRow = modes.querySelector('[data-auto]'); autoRow.onclick = () => post('auto');
window.nuAuto = r => { autoRow.classList.toggle('run', r.running); autoRow.querySelector('.zt').textContent = r.running ? 'Finding the best mode' : 'Find the best mode'; autoRow.querySelector('.zd').textContent = r.text; };
window.nuAutoOpen = () => open('modes');

/* menu */
const menu = sheet('menu', 'Menu',
  '<div class="zgroup">Options</div>' +
  [['auto', 'Start with Windows', 'The bypass runs at boot; the app waits in the tray.'], ['discord', 'Discord voice fix', 'Routes Discord voice servers through the DNS fix.'], ['riot', 'Riot / Valorant fix', 'Extra help for Riot logins.'], ['anim', 'Animations', 'Turn off to keep the scene still.']]
    .map(([k, t, s]) => `<div class="zrow zc" data-o="${k}"><div>${t}<small>${s}</small></div><div class="zsw"></div></div>`).join('') +
  '<div class="zgroup">Theme</div><div class="zthemes">' + THEMES.map(([k, , n, c]) => `<div class="zc" data-t="${k}"><u style="background:${c}"></u>${n}</div>`).join('') + '</div>' +
  '<div class="zgroup">Build</div><div class="zrow zc" data-build><div>Engine build: <b class="zbuild">Z</b><small>Switch between the Z build and the classic G build (old window).</small></div><div class="zbtn" style="flex:none">SWITCH</div></div>' +
  '<div class="zgroup">App</div><div class="zrow"><div>Version <span class="zver"></span><small class="zupt">Up to date</small></div><div class="zbtn zc" data-a="update" style="flex:none">CHECK</div></div>' +
  '<div class="zbtns"><div class="zbtn zc" data-a="log">Activity</div><div class="zbtn zc" data-a="guide">Guide</div><div class="zbtn zc" data-a="support">Support</div></div><div class="zbtns"><div class="zbtn alt zc" data-a="news">Update info</div></div>');
menu.querySelectorAll('[data-o]').forEach(e => e.onclick = () => { const k = e.dataset.o; if (k === 'anim') post('anim:' + (S.anim ? 0 : 1)); else post('opt:' + k + ':' + (S[k] ? 0 : 1)); });
menu.querySelectorAll('[data-t]').forEach(e => e.onclick = () => post('theme:' + e.dataset.t));
const bRow = menu.querySelector('[data-build]'), bBtn = bRow.querySelector('.zbtn');
bRow.onclick = () => { if (bRow.dataset.sure) { bBtn.textContent = '…'; post('build:' + (S.build === 'z' ? 'g' : 'z')); return; }
  bRow.dataset.sure = 1; bBtn.textContent = 'SURE?'; setTimeout(() => { delete bRow.dataset.sure; bBtn.textContent = 'SWITCH'; }, 3000); };
menu.querySelector('[data-a=update]').onclick = () => post('update');
menu.querySelector('[data-a=log]').onclick = () => open('log');
menu.querySelector('[data-a=guide]').onclick = () => post('guide');
menu.querySelector('[data-a=support]').onclick = () => post('support');
menu.querySelector('[data-a=news]').onclick = () => open('news');
window.nuUpdate = u => { const b = menu.querySelector('[data-a=update]'); b.textContent = u.busy ? '…' : u.ver ? 'UPDATE' : 'CHECK'; b.classList.toggle('busy', !!u.busy);
  menu.querySelector('.zupt').textContent = u.text || (u.ver ? 'Version ' + u.ver + ' is ready' : 'Up to date'); document.querySelectorAll('.ztb .zup').forEach(i => i.classList.toggle('on', !!u.ver)); };

/* activity */
const log = sheet('log', 'Activity', '<div class="zlog"></div>');
log.querySelector('.zbody').insertAdjacentHTML('afterend', '<div class="zbtns" style="padding:0 10px 10px"><div class="zbtn zc" data-a="test">Test sites</div><div class="zbtn zc" data-a="report">Copy report</div></div>');
const logLines = log.querySelector('.zlog'), logBody = log.querySelector('.zbody'), lines = [];
log.querySelector('[data-a=test]').onclick = () => Z.test();
const rep = log.querySelector('[data-a=report]'); rep.onclick = () => post('report');
window.nuReport = ok => { rep.textContent = ok ? 'Copied ✓' : 'Try again'; setTimeout(() => rep.textContent = 'Copy report', 2000); };
window.nuLog = line => { lines.push(line); if (lines.length > 300) lines.shift(); logLines.textContent = lines.join('\n'); logBody.scrollTop = 1e9; call('onLog', line); };

/* network: test, live, regions, games */
const net = sheet('net', 'Network',
  '<div class="zpane" data-p="test"><div class="zbig"><b data-n="ping">–</b><small>ms ping</small></div><div class="zbars"></div>' +
  '<div class="zgrid"><div><b data-n="jitter">–</b><small>jitter ms</small></div><div><b data-n="loss">–</b><small>loss %</small></div><div><b data-n="loaded">–</b><small>busy ping</small></div>' +
  '<div><b data-n="down">–</b><small>down Mbps</small></div><div><b data-n="up">–</b><small>up Mbps</small></div><div></div></div>' +
  '<div class="zverdict"></div><div class="zbtns"><div class="zbtn zc" data-a="full">Speed test</div><div class="zbtn alt zc" data-a="ping">Ping only</div></div><div class="zsub" style="margin-top:6px">The speed test uses up to 120 MB of data.</div></div>' +
  '<div class="zpane" data-p="live"><div class="zbig"><b class="lnow">–</b><small>ms right now</small></div><svg class="zgraph" viewBox="0 0 120 60" preserveAspectRatio="none"></svg><div class="zsub lspan">last minute</div>' +
  '<div class="zgrid" style="margin-top:6px"><div><b data-l="avg">–</b><small>average</small></div><div><b data-l="spikes">–</b><small>lag spikes</small></div><div><b data-l="loss">–</b><small>loss %</small></div></div>' +
  '<div class="zrow zc lover" style="margin-top:6px"><div>Show over games<small>Small graph in the top right corner (borderless or windowed games).</small></div><div class="zsw"></div></div></div>' +
  '<div class="zpane" data-p="regions"><div class="rlist"></div><div class="zsub" style="margin:6px 0">Ping to data centers in each city. Your game may use another one.</div><div class="zbtns"><div class="zbtn zc" data-a="regions">Test again</div></div></div>' +
  '<div class="zpane" data-p="games"><div class="glist"></div></div>',
  '<div class="ztabs"><span class="zc" data-t="test">TEST</span><span class="zc" data-t="live">LIVE</span><span class="zc" data-t="regions">REGIONS</span><span class="zc" data-t="games">GAMES</span></div>');
const nq = s => net.querySelector(s); let netBusy = false, tab = '', regionsAt = 0;
const netGo = k => { if (netBusy && !(k === 'full' && netBusy === 'ping')) return; netBusy = k; post('net:' + k); nq('.zverdict').textContent = k === 'full' ? 'Measuring speed…' : 'Measuring ping…'; };
nq('[data-a=full]').onclick = () => netGo('full'); nq('[data-a=ping]').onclick = () => netGo('ping');
function showTab(t) {
  if (tab === 'test' && t !== 'test') { netBusy = false; post('net:stop'); }
  if (tab === 'live' && t !== 'live') post('live:0');
  tab = t; net.querySelectorAll('[data-t]').forEach(e => e.classList.toggle('cur', e.dataset.t === t));
  if (t) net.querySelectorAll('.zpane').forEach(e => e.classList.toggle('cur', e.dataset.p === t));
  if (t === 'test') netGo('ping'); else if (t === 'live') post('live:1'); else if (t === 'regions' && Date.now() - regionsAt > 60000) goRegions();
}
net.querySelectorAll('[data-t]').forEach(e => e.onclick = () => { if (tab !== e.dataset.t) showTab(e.dataset.t); });
function goRegions() { regionsAt = Date.now(); post('regions'); }
nq('[data-a=regions]').onclick = goRegions;
const pc = v => v < 0 ? 'bad' : v <= 80 ? 'good' : v <= 150 ? 'mid' : 'bad';
window.nuRegions = rows => { const ok = rows.filter(r => r[1] >= 0).map(r => r[1]), top = Math.max(150, ...ok), best = Math.min(...ok);
  nq('.rlist').innerHTML = rows.map(([n, v]) => `<div class="zrr ${v === -2 ? 'wait' : pc(v)}${v === best ? ' best' : ''}"><span>${esc(n)}</span><i><u style="width:${v < 0 ? 0 : Math.max(3, v / top * 100)}%"></u></i><b>${v === -2 ? '…' : v < 0 ? '–' : Math.round(v) + ' ms'}</b></div>`).join(''); };
window.nuLive = r => { const v = r.v, now = v.length ? v[v.length - 1] : -1, e = nq('.lnow'); e.textContent = r.noserver ? '–' : now < 0 ? (v.length ? 'lost' : '…') : Math.round(now); e.className = 'lnow ' + (v.length ? pc(now) : '');
  const top = Math.max(100, ...v), spike = x => x > r.usual + 40 && x > r.usual * 1.5;
  nq('.zgraph').innerHTML = v.map((x, i) => { const h = x < 0 ? 60 : Math.max(1.5, x / top * 60); return `<rect x="${120 - v.length + i}" y="${60 - h}" width=".75" height="${h}" class="${x < 0 || spike(x) ? 's' : ''}"/>`; }).join('');
  nq('[data-l=avg]').textContent = r.avg < 0 ? '–' : Math.round(r.avg); nq('[data-l=spikes]').textContent = r.spikes; nq('[data-l=loss]').textContent = r.loss;
  nq('.lspan').textContent = r.noserver ? 'No answer. This network may block game traffic (UDP).' : 'last minute'; if (now > 0) setStats({ ping: Math.round(now) }); };
const lover = nq('.lover'); lover.onclick = () => post('overlay:' + (lover.classList.contains('on') ? 0 : 1));
window.nuOverlay = on => lover.classList.toggle('on', on);
const glist = nq('.glist'); let gopen = -1;
window.nuGames = names => { glist.innerHTML = names.map((n, i) => `<div class="zg" data-i="${i}"><div class="zgn zc"><span>${esc(n)}</span><em></em></div><div class="zgr"></div></div>`).join('');
  glist.querySelectorAll('.zgn').forEach(e => e.onclick = () => { const g = e.parentNode, i = +g.dataset.i;
    if (gopen === i) { g.classList.remove('open'); gopen = -1; return; }
    glist.querySelectorAll('.zg.open').forEach(x => x.classList.remove('open')); g.classList.add('open'); gopen = i; post('game:' + i); }); };
window.nuGame = r => { const g = glist.querySelector(`[data-i="${r.i}"]`); if (!g) return;
  const L = { '': ['wait', 'checking…'], ok: ['good', 'works'], blocked: ['bad', 'blocked'], noanswer: ['mid', 'no answer'] };
  const bad = r.rows.filter(x => x.r === 'blocked').length, no = r.rows.filter(x => x.r === 'noanswer').length;
  let tip = ''; if (r.done) tip = bad ? (r.on ? 'Something is still blocked. Open Debug and press Debug+.' : 'The bypass is off. Switch it on and check again.') : no ? 'A server did not answer. It may be down, or blocked by address.' : 'Logins, stores and servers get through.';
  const em = g.querySelector('em'); em.textContent = r.done ? (bad ? 'blocked' : no ? 'partly' : 'works') : ''; em.className = bad ? 'bad' : no ? 'mid' : 'good';
  g.querySelector('.zgr').innerHTML = r.rows.map(x => `<div class="${L[x.r][0]}"><span>${esc(x.name)}</span><b>${L[x.r][1]}</b></div>`).join('') + (tip ? `<p>${tip}</p>` : ''); };
window.nuNet = r => { const busy = r.phase !== 'done'; netBusy = busy ? (r.full ? 'full' : 'ping') : false;
  ['ping', 'jitter', 'loss', 'loaded', 'down', 'up'].forEach(k => { const v = r[k]; nq('[data-n=' + k + ']').textContent = v < 0 ? '–' : k === 'ping' || k === 'loaded' ? Math.round(v) : v; });
  const top = Math.max(60, ...r.bars); nq('.zbars').innerHTML = r.bars.map(v => v < 0 ? '<i class="lost"></i>' : '<i style="height:' + Math.max(4, v / top * 100) + '%"></i>').join('');
  const n = nq('.zverdict'); n.className = 'zverdict l' + r.level;
  n.textContent = busy ? { ping: 'Measuring ping…', down: 'Measuring download…', up: 'Measuring upload…' }[r.phase] : r.verdict;
  if (!busy && r.ping >= 0) setStats({ ping: Math.round(r.ping) }); };

/* update info: opens by itself once after an update, then from Menu > Update info */
const NEWS = [
  ['Two builds in one app', 'Z build: the new engine with animated themes. G build: the classic engine and window. Switch any time in Menu > Build.'],
  ['Smart mode picker', 'Tap the mode to pick one, with power and speed for each. Or let "Find the best mode" test them for you.'],
  ['Debug and Debug+', 'Debug checks every part, one by one, and shows where a problem comes from. Debug+ fixes what it can.'],
  ['Logs', 'Debug > Logs collects everything in one place. Save it to the Desktop or copy it to send.'],
  ['Six themes', 'Magnet type is the new default. Change it in Menu > Theme.'],
  ['Updating from NetUnblock', 'Your mode, Discord and Valorant fixes and auto-start carry over.']];
const news = sheet('news', 'Update info', '<div class="zsub" style="margin-bottom:8px">Version <b class="nver"></b> · what is new</div>' +
  NEWS.map(([t, d]) => `<div class="zstep ok"><div class="zi"></div><div>${esc(t)}<small>${esc(d)}</small></div></div>`).join('') +
  '<div class="zbtns" style="margin-top:10px"><div class="zbtn zc" data-a="ok">Got it</div></div>');
news.querySelector('[data-a=ok]').onclick = () => close();
let newsShown = false;
function showNews() { if (newsShown) return; newsShown = true; post('news:seen'); setTimeout(() => open('news'), 900); }

/* debug: find where a problem comes from; Debug+ also fixes what it can; logs */
const dbg = sheet('debug', 'Debug',
  '<div class="zsum">Debug checks every part of the bypass, one by one, and shows where a problem comes from. Debug+ also fixes what it finds.</div>' +
  '<div class="zbtns" style="margin:0 0 6px"><div class="zbtn zc" data-a="run">Debug</div><div class="zbtn alt zc" data-a="fix">Debug+ fix</div><div class="zbtn zc" data-a="logs">Logs</div></div>' +
  '<div class="zsteps"></div><div class="zlogs" style="display:none"><div class="zbtns" style="margin:4px 0"><div class="zbtn zc" data-a="save">Save to Desktop</div><div class="zbtn zc" data-a="copy">Copy</div><div class="zbtn zc" data-a="verbose">Engine log: off</div></div><div class="zlog zdl"></div></div>');
const dq = s => dbg.querySelector(s); let dbgLogs = '', verbose = false;
const dview = logs => { dq('.zsteps').style.display = logs ? 'none' : ''; dq('.zlogs').style.display = logs ? '' : 'none'; };
dq('[data-a=run]').onclick = () => { dview(false); post('debug:run'); };
dq('[data-a=fix]').onclick = () => { dview(false); post('debug:fix'); };
dq('[data-a=logs]').onclick = () => { dview(true); dq('.zdl').textContent = 'Collecting logs…'; post('debug:logs'); };
dq('[data-a=save]').onclick = () => post('debug:save');
dq('[data-a=copy]').onclick = () => { post('debug:copy'); const b = dq('[data-a=copy]'); b.textContent = 'Copied ✓'; setTimeout(() => b.textContent = 'Copy', 1500); };
dq('[data-a=verbose]').onclick = () => post('debug:verbose:' + (verbose ? 0 : 1));
window.nuDebug = r => { ['run', 'fix'].forEach(k => dq('[data-a=' + k + ']').classList.toggle('busy', !!r.running));
  dq('.zsum').textContent = r.summary || '';
  dq('.zsteps').innerHTML = r.steps.map(s => `<div class="zstep ${s.st}"><div class="zi"></div><div>${esc(s.name)}${s.detail ? `<small>${esc(s.detail)}</small>` : ''}${s.fix && s.st === 'fail' ? `<em>${esc(s.fix)}</em>` : ''}</div></div>`).join(''); };
window.nuDebugLogs = text => { dbgLogs = text; dq('.zdl').textContent = text; };
window.nuDebugSaved = path => { const b = dq('[data-a=save]'); b.textContent = path ? 'Saved ✓' : 'Could not save'; if (path) window.nuLog('Logs saved to ' + path); setTimeout(() => b.textContent = 'Save to Desktop', 2500); };
window.nuDebugVerbose = on => { verbose = on; dq('[data-a=verbose]').textContent = 'Engine log: ' + (on ? 'on' : 'off'); };

/* ---------- title bar: network, debug, menu, minimize, close ---------- */
document.querySelectorAll('[data-z-tb]').forEach(tb => {
  tb.classList.add('ztb');
  tb.innerHTML = '<i class="zc zup" title="Update available">⬆</i><i class="zc" data-s="net" title="Network and games"><svg viewBox="0 0 14 12" width="13" height="11"><path d="M1 12V8.5h2V12zM5 12V5.5h2V12zM9 12V1h2v11z" fill="currentColor"/></svg></i>' +
    '<i class="zc" data-s="debug" title="Debug">⚙</i><i class="zc" data-s="menu" title="Menu">≡</i><i class="zc" data-a="min" title="Minimize">–</i><i class="zc" data-a="close" title="Close to tray">✕</i>';
  tb.querySelectorAll('[data-s]').forEach(i => i.onclick = e => { e.stopPropagation(); const id = i.dataset.s; cur && cur.id === 'zs-' + id ? close() : open(id); });
  tb.querySelector('.zup').onclick = e => { e.stopPropagation(); open('menu'); };
  tb.querySelectorAll('[data-a]').forEach(i => i.onclick = e => { e.stopPropagation(); post(i.dataset.a); });
});
document.querySelectorAll('[data-z-drag]').forEach(d => d.addEventListener('mousedown', e => { if (e.button === 0 && !e.target.closest('.zc,[data-z-tb]')) post('drag'); }));

/* ---------- state ---------- */
let stats = { sites: null, games: null, ping: null };
function setStats(s) { stats = Object.assign({}, stats, s); call('setStats', stats); }
window.nuStats = setStats;
window.nuState = s => {
  const was = Object.assign({}, S); S = Object.assign(S, s);
  if (s.on !== undefined && s.on !== was.on) call('setOn', S.on);
  if (!nuState.done || (s.mode !== undefined && s.mode !== was.mode)) { const m = MODES[S.mode - 1] || MODES[0]; call('setMode', m[0], 'Mode ' + m[0] + ' · ' + m[1]); }
  if (s.anim !== undefined && s.anim !== was.anim) call('setAnim', S.anim);
  modes.querySelectorAll('[data-m]').forEach(e => e.classList.toggle('cur', +e.dataset.m === S.mode));
  menu.querySelectorAll('[data-o]').forEach(e => e.classList.toggle('on', !!S[e.dataset.o]));
  menu.querySelectorAll('[data-t]').forEach(e => e.classList.toggle('cur', e.dataset.t === S.theme));
  menu.querySelector('.zbuild').textContent = (S.build || 'z').toUpperCase();
  menu.querySelector('.zver').textContent = S.ver ? 'v' + S.ver : '';
  news.querySelector('.nver').textContent = S.ver || '2.0.0';
  if (s.news) showNews();
  nuState.done = true;
};
window.nuHealth = () => 'ok';

window.Z = {
  toggle: () => post('toggle'), open, close, test: () => { open('log'); post('test'); },
  mode: n => post('mode:' + n), get state() { return S; }, modes: MODES, themes: THEMES, post
};
window.nuState({});
call('setOn', S.on); call('setStats', stats);
post('ready');
})();
