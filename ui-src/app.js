/* ===== app bridge: the window talks to NetUnblock.exe through WebView2 messages ===== */
window.NU_FPS=30;
(()=>{
const HOST=window.chrome&&window.chrome.webview;
const post=m=>{if(HOST)HOST.postMessage(m);else console.log('[host]',m)};
const THEMES_UI=[['ember','w1','Ember Dusk'],['dusk','w2','Title Screen'],['night','w4','Lantern Night'],['redmoon','w5','Red Moon'],['peaks','w6','Violet Peaks']];
const ACC={w1:'#ff8a5a',w2:'#ffb3c8',w4:'#ffb08a',w5:'#ff6a56',w6:'#c58cff'};
let S={on:false,mode:5,auto:false,discord:false,riot:false,theme:'ember',anim:true};

// options: the three switches of every layout, in the same order
const OPT=['auto','discord','riot'];
[['#w1 .opt'],['#w2 .it:not([data-mode-open])'],['#w4 .hang'],['#w5 .ofuda'],['#w6 .irow']].forEach(([sel])=>{
  [...document.querySelectorAll(sel)].filter(e=>!/Animations/.test(e.textContent)).slice(0,3).forEach((e,i)=>e.dataset.opt=OPT[i])});
document.querySelectorAll('.jar').forEach(j=>j.setAttribute('onclick',"tog('w4')"));

// every control asks the app; the app answers with the new state and the page follows it
const _tog=tog,_flip=flip,_lan=lan,_setMode=setMode;
tog=()=>post('toggle');
flip=el=>{if(el.dataset.opt)post('opt:'+el.dataset.opt+':'+(el.classList.contains('on')?0:1));else _flip(el)};
lan=el=>{if(el.dataset.opt)post('opt:'+el.dataset.opt+':'+(el.classList.contains('on')?0:1));else _lan(el)};
setMode=(win,i)=>post('mode:'+MODES[i][0]);
animToggle=el=>post('anim:'+(el.classList.contains('on')?1:0));

window.nuState=s=>{S=Object.assign(S,s);if(s.news&&window.nuNewsCheck)nuNewsCheck();if(S.ver)document.querySelectorAll('.ver').forEach(e=>e.textContent='v'+S.ver);
  document.querySelectorAll('.win').forEach(w=>{
    _setMode(w,Math.max(0,MODES.findIndex(m=>+m[0]===S.mode)));
    if(w.classList.contains('off')===S.on)_tog(w.id);
    const jar=w.querySelector('.jar');if(jar)jar.classList.toggle('on',S.on);
    w.querySelectorAll('[data-opt]').forEach(el=>{const v=!!S[el.dataset.opt];if(el.classList.contains('on')!==v){el.classList.toggle('on',v);setTxt(el,!v)}});
    w.classList.toggle('noanim',!S.anim);
    w.querySelectorAll('.it').forEach(el=>{if(/Animations/.test(el.textContent)&&el.classList.contains('on')!==S.anim){el.classList.toggle('on',S.anim);setTxt(el,!S.anim)}})});
  showTheme(S.theme);arow.classList.toggle('on',S.anim)};
window.nuLog=line=>{const d=document.createElement('div');d.textContent=line;logLines.appendChild(d);while(logLines.children.length>300)logLines.firstChild.remove();logLines.scrollTop=1e9};

// title bar: theme, minimize, close (to tray); drag the window by the bar
document.querySelectorAll('.win').forEach(w=>{const tr=w.querySelector('.trayov');if(tr)tr.remove();
  const tb=w.querySelector('.tb');const b=tb.querySelector('span:last-child');
  b.innerHTML='<i class="up" title="Update available" style="display:none">⬆</i><i class="nt" title="Network and games"><svg viewBox="0 0 14 12" width="13" height="11"><path d="M1 12V8.5h2V12zM5 12V5.5h2V12zM9 12V1h2v11z" fill="currentColor"/></svg></i><i class="th" title="Theme">◐</i><i class="mn" title="Minimize">–</i><i class="cx" title="Close to tray">✕</i>';
  b.querySelector('.nt').onclick=e=>{e.stopPropagation();openNet()};
  b.querySelector('.up').onclick=e=>{e.stopPropagation();openThemes()};
  b.querySelector('.th').onclick=e=>{e.stopPropagation();openThemes()};
  b.querySelector('.mn').onclick=e=>{e.stopPropagation();post('min')};
  b.querySelector('.cx').onclick=e=>{e.stopPropagation();post('close')};
  tb.addEventListener('mousedown',e=>{if(e.button===0&&!e.target.closest('i'))post('drag')})});

// links that open app windows or run checks
document.querySelectorAll('.foot span, #w2 .menu > div').forEach(el=>{const t=el.textContent.trim().toLowerCase();
  if(t==='test sites')el.addEventListener('click',()=>{openSheet(logs);post('test')});
  else if(t==='read before use')el.addEventListener('click',()=>post('guide'));
  else if(t==='support')el.addEventListener('click',()=>post('support'))});

// Auto mode: first row of every layout's mode screen
document.querySelectorAll('.msheet').forEach(sh=>{const d=document.createElement('div');d.className='mauto';
  d.innerHTML='<b>A</b><div><span>Find the best mode</span><small>Tests the modes and picks the one that works here.</small></div>';
  d.onclick=()=>post('auto');sh.insertBefore(d,sh.querySelector('.mrow'))});
window.nuAuto=r=>document.querySelectorAll('.mauto').forEach(d=>{d.classList.toggle('run',r.running);d.querySelector('span').textContent=r.running?'Finding the best mode':'Find the best mode';d.querySelector('small').textContent=r.text});
window.nuAutoOpen=()=>document.querySelectorAll('.win').forEach(w=>w.classList.add('msel'));

// shared sheets
const mk=(id,html)=>{const d=document.createElement('div');d.className='appsheet';d.id=id;d.innerHTML=html;document.body.appendChild(d);d.querySelector('.mx').onclick=()=>d.classList.remove('open');return d};
const themes=mk('themes','<div class="mh"><span>Theme</span><i class="mx">✕</i></div><div class="tgrid"></div>'+
  '<div class="arow"><div>Animations<small>Turn off to keep the scene still</small></div><div class="sw2"></div></div>'+
  '<div class="aup"><span></span><b></b></div><div class="alink"><span data-a="log">ACTIVITY</span><span data-a="test">TEST SITES</span><span data-a="net">NETWORK</span><span data-a="guide">GUIDE</span><span data-a="news">UPDATE INFO</span><span data-a="zbuild">Z BUILD</span></div>');
const logs=mk('logs','<div class="mh"><span>Activity</span><i class="mx">✕</i></div><div class="lines"></div><div class="nbtns"><div class="lbtn" data-a="test">TEST SITES</div><div class="lbtn" data-a="report">COPY REPORT</div></div>');
const logLines=logs.querySelector('.lines'),arow=themes.querySelector('.arow');
logs.querySelector('[data-a=test]').onclick=()=>post('test');
const rep=logs.querySelector('[data-a=report]');rep.onclick=()=>post('report');
window.nuReport=ok=>{rep.textContent=ok?'COPIED ✓':'TRY AGAIN';setTimeout(()=>rep.textContent='COPY REPORT',2000)};
arow.onclick=()=>post('anim:'+(S.anim?0:1));
themes.querySelector('[data-a=log]').onclick=()=>{themes.classList.remove('open');openSheet(logs)};
themes.querySelector('[data-a=test]').onclick=()=>{themes.classList.remove('open');openSheet(logs);post('test')};
themes.querySelector('[data-a=net]').onclick=()=>{themes.classList.remove('open');openNet()};
themes.querySelector('[data-a=guide]').onclick=()=>post('guide');
// update info: opens by itself once after an update, then from Theme > UPDATE INFO
const news=mk('news','<div class="mh"><span>Update info</span><i class="mx">✕</i></div><div class="nlist">'+
  [['Two builds in one app','G build: this classic engine and window. Z build: the new engine with six animated themes. Switch any time (Theme sheet > Z BUILD).'],
   ['Debug and Debug+ (Z build)','Checks every part one by one, shows where a problem comes from, and fixes what it can. Logs can be saved to the Desktop.'],
   ['Smart mode picker (Z build)','Pick a mode in one tap, with power and speed shown for each.'],
   ['Updating from NetUnblock','Your mode, Discord and Valorant fixes and auto-start carry over.']]
  .map(([t,d])=>'<div class="nrow"><b>'+t+'</b><small>'+d+'</small></div>').join('')+'</div><div class="nbtns"><div class="lbtn" data-a="ok">GOT IT</div></div>');
news.querySelector('[data-a=ok]').onclick=()=>news.classList.remove('open');
themes.querySelector('[data-a=news]').onclick=()=>{themes.classList.remove('open');openSheet(news)};
let newsShown=false;
window.nuNewsCheck=()=>{if(S.news&&!newsShown){newsShown=true;post('news:seen');setTimeout(()=>openSheet(news),900)}};
// switch to the Z build (new themed window); the app restarts itself
themes.querySelector('[data-a=zbuild]').onclick=e=>{const b=e.target;if(b.dataset.sure){b.textContent='SWITCHING…';post('build:z')}else{b.dataset.sure=1;b.textContent='SWITCH TO Z? TAP AGAIN';setTimeout(()=>{delete b.dataset.sure;b.textContent='Z BUILD'},3000)}};
// network test: ping, jitter, loss and speed; the app measures, this only draws
const net=mk('net','<div class="mh"><span>Network</span><i class="mx">✕</i></div>'+
  '<div class="ntabs"><span data-t="test">TEST</span><span data-t="live">LIVE</span><span data-t="regions">REGIONS</span><span data-t="games">GAMES</span></div>'+
  '<div class="npane" data-p="test"><div class="nbig"><b data-n="ping">–</b><small>ms ping</small></div><div class="nbars"></div>'+
  '<div class="ngrid"><div><b data-n="jitter">–</b><small>jitter, ms</small></div><div><b data-n="loss">–</b><small>packet loss, %</small></div><div><b data-n="loaded">–</b><small>ping when busy, ms</small></div>'+
  '<div class="nw"><b data-n="down">–</b><small>download, Mbps</small></div><div class="nw"><b data-n="up">–</b><small>upload, Mbps</small></div></div>'+
  '<div class="nverdict"></div><div class="nbtns"><div class="lbtn" data-a="full">SPEED TEST</div><div class="lbtn" data-a="ping">PING ONLY</div></div><div class="nnote">The speed test uses up to 120 MB of data.</div></div>'+
  '<div class="npane" data-p="live"><div class="nbig"><b class="lnow">–</b><small>ms right now</small></div><svg class="lgraph" viewBox="0 0 120 60" preserveAspectRatio="none"></svg><div class="lspan"><span>1 min ago</span><span>now</span></div>'+
  '<div class="ngrid"><div><b data-l="avg">–</b><small>average, ms</small></div><div><b data-l="spikes">–</b><small>lag spikes</small></div><div><b data-l="loss">–</b><small>packet loss, %</small></div></div>'+
  '<div class="arow lover"><div>Show over games<small>Small graph in the top right corner. Needs the game in borderless or windowed mode.</small></div><div class="sw2"></div></div></div>'+
  '<div class="npane" data-p="regions"><div class="rlist"></div><div class="nnote">Ping to data centers in each city. Your game may use a different one.</div><div class="nbtns"><div class="lbtn" data-a="regions">TEST AGAIN</div></div></div>'+
  '<div class="npane" data-p="games"><div class="glist"></div></div>');
const nq=s=>net.querySelector(s);let netBusy=false;
// a speed test may replace the ping check that runs when the sheet opens
const netGo=k=>{if(netBusy&&!(k==='full'&&netBusy==='ping'))return;netBusy=k;net.classList.add('busy');net.classList.toggle('full',k==='full');post('net:'+k)};
nq('[data-a=full]').onclick=()=>netGo('full');nq('[data-a=ping]').onclick=()=>netGo('ping');
const esc=t=>{const d=document.createElement('div');d.textContent=t;return d.innerHTML};
// one page at a time; each starts its own check when opened, and live ping runs only while its page is open
let tab='',regionsAt=0;
function showTab(t){if(tab==='test'&&t!=='test'){netBusy=false;net.classList.remove('busy');post('net:stop')}
  if(tab==='live'&&t!=='live')post('live:0');
  tab=t;net.querySelectorAll('[data-t]').forEach(e=>e.classList.toggle('cur',e.dataset.t===t));
  if(t)net.querySelectorAll('.npane').forEach(e=>e.classList.toggle('cur',e.dataset.p===t));
  if(t==='test')netGo('ping');else if(t==='live')post('live:1');else if(t==='regions'&&Date.now()-regionsAt>60000)goRegions()}
net.querySelectorAll('[data-t]').forEach(e=>e.onclick=()=>{if(tab!==e.dataset.t)showTab(e.dataset.t)});
nq('.mx').onclick=()=>{net.classList.remove('open');showTab('')};
function openNet(t){openSheet(net);showTab(t||'test')}
// regions
function goRegions(){regionsAt=Date.now();post('regions')}
nq('[data-a=regions]').onclick=goRegions;
const pc=v=>v<0?'bad':v<=80?'good':v<=150?'mid':'bad';
window.nuRegions=rows=>{const ok=rows.filter(r=>r[1]>=0).map(r=>r[1]),top=Math.max(150,...ok),best=Math.min(...ok);
  nq('.rlist').innerHTML=rows.map(([n,v])=>`<div class="rrow ${v===-2?'wait':pc(v)}${v===best?' best':''}"><span>${esc(n)}</span><i><u style="width:${v<0?0:Math.max(3,v/top*100)}%"></u></i><b>${v===-2?'…':v<0?'–':Math.round(v)+' ms'}</b></div>`).join('')};
// live ping
window.nuLive=r=>{const v=r.v,now=v.length?v[v.length-1]:-1,e=nq('.lnow');e.textContent=r.noserver?'–':now<0?(v.length?'lost':'…'):Math.round(now);e.className='lnow '+(v.length?pc(now):'');
  const top=Math.max(100,...v),spike=x=>x>r.usual+40&&x>r.usual*1.5;
  nq('.lgraph').innerHTML=v.map((x,i)=>{const h=x<0?60:Math.max(1.5,x/top*60);return `<rect x="${120-v.length+i}" y="${60-h}" width=".75" height="${h}" class="${x<0||spike(x)?'s':''}"/>`}).join('');
  nq('[data-l=avg]').textContent=r.avg<0?'–':Math.round(r.avg);nq('[data-l=spikes]').textContent=r.spikes;nq('[data-l=loss]').textContent=r.loss;
  nq('.lspan span').textContent=r.noserver?'No answer. This network may block game traffic (UDP).':'1 min ago'};
const lover=nq('.lover');lover.onclick=()=>post('overlay:'+(lover.classList.contains('on')?0:1));
window.nuOverlay=on=>lover.classList.toggle('on',on);
// check my game
const glist=nq('.glist');let gopen=-1;
window.nuGames=names=>{glist.innerHTML=names.map((n,i)=>`<div class="grow" data-i="${i}"><div class="gname"><span>${esc(n)}</span><em></em></div><div class="gres"></div></div>`).join('');
  glist.querySelectorAll('.gname').forEach(e=>e.onclick=()=>{const g=e.parentNode,i=+g.dataset.i;
    if(gopen===i){g.classList.remove('open');gopen=-1;return}
    glist.querySelectorAll('.grow.open').forEach(x=>x.classList.remove('open'));g.classList.add('open');gopen=i;post('game:'+i)})};
window.nuGame=r=>{const g=glist.querySelector(`[data-i="${r.i}"]`);if(!g)return;
  const T={'':['wait','checking…'],ok:['good','works'],blocked:['bad','blocked'],noanswer:['mid','no answer']};
  const bad=r.rows.filter(x=>x.r==='blocked').length,no=r.rows.filter(x=>x.r==='noanswer').length;
  let tip='';if(r.done)tip=bad?(r.on?'Something is still blocked. Choose "Find the best mode" on the mode screen.':'NetUnblock is off. Switch it on and check again.'):no?'A server did not answer. It may be down, or blocked by address.':'Logins, stores and servers get through.';
  const em=g.querySelector('em');em.textContent=r.done?(bad?'blocked':no?'partly':'works'):'';em.className=bad?'bad':no?'mid':'good';
  g.querySelector('.gres').innerHTML=r.rows.map(x=>`<div class="${T[x.r][0]}"><span>${esc(x.name)}</span><b>${T[x.r][1]}</b></div>`).join('')+(tip?`<p>${tip}</p>`:'');
  if(g.classList.contains('open'))g.scrollIntoView({block:'nearest',behavior:'smooth'})};
window.nuNet=r=>{const busy=r.phase!=='done';netBusy=busy?(r.full?'full':'ping'):false;net.classList.toggle('busy',busy);
  ['ping','jitter','loss','loaded','down','up'].forEach(k=>{const v=r[k];nq('[data-n='+k+']').textContent=v<0?'–':k==='ping'||k==='loaded'?Math.round(v):v});
  const top=Math.max(60,...r.bars);nq('.nbars').innerHTML=r.bars.map(v=>v<0?'<i class="lost"></i>':'<i style="height:'+Math.max(4,v/top*100)+'%"></i>').join('');
  const n=nq('.nverdict');n.className='nverdict l'+r.level;
  n.textContent=busy?{ping:'Measuring ping…',down:'Measuring download…',up:'Measuring upload…'}[r.phase]:r.verdict};
function openSheet(d){d.classList.add('open')}
const grid=themes.querySelector('.tgrid');
THEMES_UI.forEach(([k,wid,name])=>{const c=document.createElement('div');c.className='tcard';c.dataset.k=k;
  c.innerHTML=`<div class="sw" style="background:radial-gradient(circle at 50% 35%,${THEMES[k].sw[0]},${THEMES[k].sw[1]} 75%)"></div><span>${name}</span>`;
  c.onclick=()=>{post('theme:'+k);showTheme(k)};grid.appendChild(c)});
// small live previews, drawn once and kept, so the picker shows the real scenes
let thumbsDone=false;
function openThemes(){openSheet(themes);if(thumbsDone)return;thumbsDone=true;
  grid.querySelectorAll('.tcard').forEach(card=>{const k=card.dataset.k,key='nu-thumb-'+k+'-v1',url=localStorage.getItem(key);
    const at=card.querySelector('span');if(url){const i=new Image();i.src=url;card.insertBefore(i,at);return}
    requestAnimationFrame(()=>{const cv=document.createElement('canvas');card.insertBefore(cv,at);const api={win:null};
      photoScene(cv,k,api).then(()=>{api.step(16);try{localStorage.setItem(key,cv.toDataURL('image/jpeg',.82))}catch(e){}})})})}
function showTheme(k){const t=THEMES_UI.find(x=>x[0]===k)||THEMES_UI[0];
  document.querySelectorAll('.card').forEach(c=>c.classList.toggle('cur',!!c.querySelector('#'+t[1])));
  grid.querySelectorAll('.tcard').forEach(c=>c.classList.toggle('cur',c.dataset.k===t[0]));
  document.body.style.setProperty('--ac',ACC[t[1]])}

// update: a button in the theme sheet, and an arrow in the title bar when there is a new version
const aup=themes.querySelector('.aup');aup.querySelector('b').onclick=()=>post('update');
window.nuUpdate=u=>{aup.classList.toggle('new',!!u.ver);aup.classList.toggle('busy',u.busy);
  aup.querySelector('span').textContent=u.text||(u.ver?'Version '+u.ver+' is ready':'Version '+(S.ver||''));aup.querySelector('b').textContent=u.busy?'…':u.ver?'UPDATE NOW':'CHECK FOR UPDATES';
  document.querySelectorAll('.tb i.up').forEach(i=>i.style.display=u.ver?'':'none')};

showTheme(S.theme);
post('ready');
})();
