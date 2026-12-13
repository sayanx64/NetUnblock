/* ===== photo -> anime background engine v2 =====
   A real photo is repainted like anime background art (flattened into painted colour areas, recoloured onto
   a hand-picked palette, rim light on silhouettes, glow on highlights), then brought to life like a live wallpaper.
   One wind blows left to right in every scene and everything follows it: trees, grass, petals, clouds, mist, embers. */
const PHOTO={ember:'__EMBER__',dusk:'__DUSK__',night:'__NIGHT__',redmoon:'__REDMOON__',peaks:'__PEAKS__',river:'__RIVER__'};
const LW=370,LH=580;
const sm=(a,b,v)=>{const t=Math.min(1,Math.max(0,(v-a)/(b-a)));return t*t*(3-2*t)};
const mixc=(a,b,f)=>[a[0]+(b[0]-a[0])*f,a[1]+(b[1]-a[1])*f,a[2]+(b[2]-a[2])*f];
function mk(w,h){const c=document.createElement('canvas');c.width=Math.max(1,w);c.height=Math.max(1,h);return [c,c.getContext('2d')]}
const IMG={};function loadImg(k){return IMG[k]||(IMG[k]=new Promise((r,no)=>{const i=new Image();i.onload=()=>r(i);i.onerror=()=>{delete IMG[k];no(new Error('image '+k))};i.src=PHOTO[k]}))}
function lut(stops){const L=new Uint8ClampedArray(768);const s=stops.map(([p,h])=>[p,hex(h)]);
  for(let i=0;i<256;i++){const v=i/255;let k=0;while(k<s.length-2&&v>s[k+1][0])k++;const [p0,c0]=s[k],[p1,c1]=s[k+1];const f=Math.min(1,Math.max(0,(v-p0)/(p1-p0)));for(let j=0;j<3;j++)L[i*3+j]=c0[j]+(c1[j]-c0[j])*f}return L}
function kuwa(d,w,h,r){const W1=w+1,N=W1*(h+1);const SR=new Float64Array(N),SG=new Float64Array(N),SB=new Float64Array(N),SQ=new Float64Array(N);
  for(let y=0;y<h;y++){let ar=0,ag=0,ab=0,aq=0;for(let x=0;x<w;x++){const i=(y*w+x)*4,a=d[i],b=d[i+1],c=d[i+2];ar+=a;ag+=b;ab+=c;aq+=a*a+b*b+c*c;const o=(y+1)*W1+x+1,u=y*W1+x+1;SR[o]=SR[u]+ar;SG[o]=SG[u]+ag;SB[o]=SB[u]+ab;SQ[o]=SQ[u]+aq}}
  const out=new Uint8ClampedArray(d.length);
  for(let y=0;y<h;y++){const ya=Math.max(0,y-r),yb=Math.min(h,y+r+1);for(let x=0;x<w;x++){const xa=Math.max(0,x-r),xb=Math.min(w,x+r+1);let best=1e18,br=0,bg=0,bb=0;
    for(let q=0;q<4;q++){const x0=q&1?x:xa,x1=q&1?xb:x+1,y0=q&2?y:ya,y1=q&2?yb:y+1;const n=(x1-x0)*(y1-y0);const A=y1*W1+x1,B=y0*W1+x1,C=y1*W1+x0,D=y0*W1+x0;
      const mr=(SR[A]-SR[B]-SR[C]+SR[D])/n,mg=(SG[A]-SG[B]-SG[C]+SG[D])/n,mb=(SB[A]-SB[B]-SB[C]+SB[D])/n,v=(SQ[A]-SQ[B]-SQ[C]+SQ[D])/n-(mr*mr+mg*mg+mb*mb);
      if(v<best){best=v;br=mr;bg=mg;bb=mb}}
    const i=(y*w+x)*4;out[i]=br;out[i+1]=bg;out[i+2]=bb;out[i+3]=255}}
  return out}
function inpaint(d,m,w,h){const o=new Uint8ClampedArray(d);const L=new Int32Array(w),Rt=new Int32Array(w);
  for(let y=0;y<h;y++){const row=y*w;let last=-1;for(let x=0;x<w;x++){if(m[row+x]<.3)last=x;L[x]=last}last=-1;for(let x=w-1;x>=0;x--){if(m[row+x]<.3)last=x;Rt[x]=last}
    for(let x=0;x<w;x++){const a=Math.min(1,m[row+x]*1.6);if(a<.01)continue;const l=L[x],r=Rt[x];if(l<0&&r<0)continue;const f=l<0?1:r<0?0:(x-l)/(r-l);const il=(row+(l<0?r:l))*4,ir=(row+(r<0?l:r))*4,io=(row+x)*4;
      for(let j=0;j<3;j++){const v=d[il+j]+(d[ir+j]-d[il+j])*f;o[io+j]=d[io+j]*(1-a)+v*a}}}
  return o}
function layer(d,w,h,alpha){const [c,x]=mk(w,h);const im=x.createImageData(w,h);im.data.set(d);if(alpha)for(let p=0;p<w*h;p++)im.data[p*4+3]=alpha[p]*255;x.putImageData(im,0,0);return c}
function maskLayer(a,w,h){const [c,x]=mk(w,h);const im=x.createImageData(w,h);for(let p=0;p<w*h;p++){im.data[p*4]=im.data[p*4+1]=im.data[p*4+2]=255;im.data[p*4+3]=a[p]*255}x.putImageData(im,0,0);return c}
function blurMask(a,w,h,r){const t=new Float32Array(a),o=new Float32Array(w*h);const n=(2*r+1);
  for(let y=0;y<h;y++){let s=0;for(let x=-r;x<=r;x++)s+=t[y*w+Math.min(w-1,Math.max(0,x))];for(let x=0;x<w;x++){o[y*w+x]=s/n;s+=t[y*w+Math.min(w-1,x+r+1)]-t[y*w+Math.max(0,x-r)]}}
  for(let x=0;x<w;x++){let s=0;for(let y=-r;y<=r;y++)s+=o[Math.min(h-1,Math.max(0,y))*w+x];for(let y=0;y<h;y++){t[y*w+x]=s/n;s+=o[Math.min(h-1,y+r+1)*w+x]-o[Math.max(0,y-r)*w+x]}}
  return t}

/* value noise + fbm, optionally tileable in x */
function makeNoise(sd){seed=sd;const a=[...Array(256).keys()];for(let i=255;i>0;i--){const j=Math.floor(rnd()*(i+1));[a[i],a[j]]=[a[j],a[i]]}const p=new Uint8Array(512);for(let i=0;i<512;i++)p[i]=a[i&255];const g=new Float32Array(256);for(let i=0;i<256;i++)g[i]=rnd();
  const v=(ix,iy)=>g[p[(ix&255)+p[iy&255]]];
  return (x,y,per)=>{const x0=Math.floor(x),y0=Math.floor(y),fx=x-x0,fy=y-y0,u=fx*fx*(3-2*fx),w=fy*fy*(3-2*fy);let xa=x0,xb=x0+1;if(per){xa=((xa%per)+per)%per;xb=((xb%per)+per)%per}
    const A=v(xa,y0),B=v(xb,y0),C=v(xa,y0+1),D=v(xb,y0+1);return A+(B-A)*u+(C-A)*w+(A-B-C+D)*u*w}}
function fbm(N,x,y,oct,per){let s=0,a=.5,f=1,n=0;for(let o=0;o<oct;o++){s+=N(x*f,y*f,per?per*f:0)*a;n+=a;a*=.5;f*=2}return s/n}

/* anime cloud: soft volumes from noise, shaded by how much cloud lies between each point and the light,
   then banded into shadow / mid / lit / rim like cel-painted background clouds */
function animeCloud(cw,ch,P,kind,sd,ldx,ldy){const w=Math.round(cw*2),h=Math.round(ch*2),st=kind==='stratus';seed=sd;const N=makeNoise(sd+1);const pf=[];
  // billows blended like metaballs so they merge into one soft body: piled on a flat base (cumulus) or strung out in a long streak (stratus)
  if(st){const n=Math.round(w/(h*.45))+2;for(let i=0;i<n;i++){const f=i/(n-1);pf.push([w*(.06+f*.88)+R(-h*.2,h*.2),h*.55+R(-h*.08,h*.08),h*R(.42,.62)*(1-Math.abs(f-.5)*.8)])}}
  else{const n=10;for(let i=0;i<n;i++){const f=i/(n-1),r=h*(R(.22,.3)*(1-Math.abs(f-.5)*.9)+.1);pf.push([w*(.12+f*.76)+R(-w*.02,w*.02),h*.82-r*R(.25,.55),r])}
    for(let i=0;i<6;i++){const f=R(.25,.75);pf.push([w*f,h*R(.28,.5)+Math.abs(f-.5)*h*.4,h*R(.2,.3)*(1.2-Math.abs(f-.5))])}}
  const F=new Float32Array(w*h),sq=st?2.2:1;
  for(let y=0;y<h;y++)for(let x=0;x<w;x++){let s=0;for(const [px,py,r] of pf){const dx=x-px,dy=(y-py)*sq,q=1-(dx*dx+dy*dy)/(r*r);if(q>0)s+=r*q*q}
    if(!st&&y>h*.82)s*=Math.max(0,1-(y-h*.82)/(h*.05));s+=(fbm(N,x/(h*.28),y/(h*.28),4)-.5)*h*.09;F[y*w+x]=s}
  const [c,cx]=mk(w,h);const im=cx.createImageData(w,h);const cs=[P.cloudShadow,P.cloudMid,P.cloudLit,P.cloudRim].map(hex);
  let lx=ldx,ly=ldy,lz=.55;const ll=Math.hypot(lx,ly,lz);lx/=ll;ly/=ll;lz/=ll;const t0=h*.07,t1=h*.13;
  for(let y=1;y<h-1;y++)for(let x=1;x<w-1;x++){const p=y*w+x,v=F[p];if(v<=t0)continue;const a=sm(t0,t1,v);
    let nx=-(F[p+1]-F[p-1])*.9,ny=-(F[p+w]-F[p-w])*.9,nz=1;const nl=Math.hypot(nx,ny,nz);nx/=nl;ny/=nl;nz/=nl;const lam=Math.max(0,nx*lx+ny*ly+nz*lz);
    const vert=ly>0?y/h:1-y/h;const t=Math.min(1,.3+lam*.55+vert*.2);let col=cs[0];col=mixc(col,cs[1],sm(.3,.45,t));col=mixc(col,cs[2],sm(.6,.72,t));col=mixc(col,cs[3],sm(.86,.94,t)*(v<t1*1.6?1:.45));
    const i=p*4;im.data[i]=col[0];im.data[i+1]=col[1];im.data[i+2]=col[2];im.data[i+3]=a*255*(P.cloudOpacity||.92)}
  cx.putImageData(im,0,0);const [c2,x2]=mk(w,h);x2.filter='blur(0.6px)';x2.drawImage(c,0,0);return c2}
/* mist bank: a puffy rolling top edge (lit), a soft body that fades downward, tileable in x */
function mistTex(m,sd,fq){const w=LW*2*2,h=Math.round(m.h*2);const N=makeNoise(sd),N2=makeNoise(sd+3);const [c,x]=mk(w,h);const im=x.createImageData(w,h);const col=hex(m.col),top=mixc(col,[255,246,250],.55);
  const edge=new Float32Array(w);for(let xx=0;xx<w;xx++){const e=fbm(N,xx/(w/fq),.5,4,fq);edge[xx]=h*(.12+.5*Math.pow(1-e,1.4))}
  for(let y=0;y<h;y++)for(let xx=0;xx<w;xx++){const e=edge[xx],i=(y*w+xx)*4;const body=sm(e-3,e+9,y)*(1-sm(h*.55,h,y));const n=fbm(N2,xx/(w/(fq*2.2)),y/(h/2.2),4,fq*2.2);
    const lit=1-sm(e,e+14,y);const cc=mixc(col,top,lit*.9);im.data[i]=cc[0];im.data[i+1]=cc[1];im.data[i+2]=cc[2];im.data[i+3]=body*(.55+.45*n)*255}
  x.putImageData(im,0,0);const [c2,x2]=mk(w,h);x2.filter='blur(1.4px)';x2.drawImage(c,0,0);return c2}
/* thin streaks for moving water, tileable in x */
function streakTex(th,col,sd,density){const w=LW*2*2,h=Math.round(th*2);const N=makeNoise(sd);const [c,x]=mk(w,h);const im=x.createImageData(w,h);const cc=hex(col);
  for(let y=0;y<h;y++)for(let xx=0;xx<w;xx++){const n=fbm(N,xx/(w/7),y/(density||3),4,7);const i=(y*w+xx)*4;im.data[i]=cc[0];im.data[i+1]=cc[1];im.data[i+2]=cc[2];im.data[i+3]=sm(.6,.84,n)*200}
  x.putImageData(im,0,0);return c}
/* wind: a steady breeze that breathes, plus gusts every few seconds that swell and die away,
   like the gusts in anime that bend the trees and send a shower of leaves */
function makeWind(P){const g=P.gust||{every:[7000,12000],dur:[2000,3000],amp:.6};let next=null,t0=-1e9,dur=1,amp=0;
  return tv=>{if(next===null)next=tv+R(1200,3500);if(tv>next){t0=tv;dur=R(g.dur[0],g.dur[1]);amp=g.amp*R(.75,1.15);next=tv+dur+R(g.every[0],g.every[1])}
    const p=(tv-t0)/dur,gu=p>0&&p<1?Math.pow(Math.sin(Math.PI*Math.pow(p,.6)),2)*amp:0;
    return {wind:P.wind*(.88+.12*Math.sin(tv/3700)+.06*Math.sin(tv/1300+1)+gu),gust:gu/g.amp}}}

/* ---------- heavy per-theme processing, cached by size, run one at a time ---------- */
const CACHE={};let QUEUE=Promise.resolve();
function processTheme(key,w,h){const id=key+'@'+w;if(CACHE[id])return CACHE[id];
  return CACHE[id]=QUEUE=QUEUE.then(()=>new Promise(r=>setTimeout(r,15))).then(async()=>{const P=THEMES[key];const img=await loadImg(P.photo);
  const [sc,sx]=mk(w,h);const dy=Math.round((P.dy||0)*h/LH);
  if(dy>0)sx.drawImage(img,0,0,img.width,2,0,0,w,dy+2);if(dy<0)sx.drawImage(img,0,img.height-3,img.width,3,0,h+dy-3,w,-dy+3);sx.drawImage(img,0,dy,w,h);
  const S=w/740,kr=Math.max(2,Math.round((P.kr||4)*S));
  const k=kuwa(kuwa(sx.getImageData(0,0,w,h).data,w,h,kr),w,h,2);
  const [,ox]=mk(w,h);ox.filter=`blur(${.7*S}px)`;ox.drawImage(sc,0,0);const o=ox.getImageData(0,0,w,h).data;
  const lumOf=d=>{const l=new Float32Array(w*h);for(let p=0;p<w*h;p++)l[p]=(d[p*4]*.299+d[p*4+1]*.587+d[p*4+2]*.114)/255;return l};const lum=lumOf(k),lumO=lumOf(o);
  const L=lut(P.grade);
  const grade=(d,lm)=>{const g=new Uint8ClampedArray(d.length);for(let p=0;p<w*h;p++){const y=p/w|0,i=p*4;let l=Math.pow(lm[p],P.gamma||1);if(P.topDark)l*=1-P.topDark*Math.pow(1-y/h,2);const li=Math.min(255,l*255|0)*3;
    let a=P.amt;if(P.keep)a*=P.keep(d[i],d[i+1],d[i+2]);for(let j=0;j<3;j++)g[i+j]=d[i+j]*(1-a)+L[li+j]*a;g[i+3]=255}return g};
  const g=grade(k,lum),go=grade(o,lumO);
  const M=P.masks(k,lum,w,h,o,lumO,dy);
  if(M.sway&&P.swayDark)for(let p=0;p<w*h;p++)for(let j=0;j<3;j++)go[p*4+j]*=P.swayDark;
  if(M.sway&&P.rim){const rc=hex(P.rim),lx=P.light[0]*w/LW,ly=P.light[1]*h/LH,RS=new Float32Array(w*h),st=Math.max(1,2*S);
    for(let y=6;y<h-6;y++)for(let xx=6;xx<w-6;xx++){const p=y*w+xx;if(M.sway[p]<.5)continue;let vx=lx-xx,vy=ly-y;const d=Math.hypot(vx,vy)||1;vx/=d;vy/=d;let op=0;
      for(let r=st;r<=st*2.6;r+=st*.8){const q=Math.round(y+vy*r)*w+Math.round(xx+vx*r);op=Math.max(op,1-M.sway[q])}if(op<.2)continue;RS[p]=op*P.rimAmt*Math.max(.25,1-d/((P.rimFall||900)*S))}
    for(let y=1;y<h-1;y++)for(let xx=1;xx<w-1;xx++){const p=y*w+xx;if(M.sway[p]<.5)continue;const f=Math.min(1,(RS[p]*4+RS[p-1]+RS[p+1]+RS[p-w]+RS[p+w])/8*1.3);if(f<.01)continue;const i=p*4;for(let j=0;j<3;j++)go[i+j]=go[i+j]*(1-f)+rc[j]*f}}
  let skyD=null,R_pieces=null,R_core=null;if(P.paintSky){const [pc,px]=mk(w,h);px.setTransform(w/LW,0,0,h/LH,0,0);P.paintSky(px);const gd=skyD=px.getImageData(0,0,w,h).data;for(let p=0;p<w*h;p++){const f=(M.sway?1-Math.min(1,M.sway[p]*3):1)*(1-sm(.72,.88,lumO[p]));for(let j=0;j<3;j++)g[p*4+j]=g[p*4+j]*(1-f)+gd[p*4+j]*f}}
  if(P.skyBlur){const t=layer(g,w,h);const [,bx]=mk(w,h);bx.filter=`blur(${P.skyBlur*S}px)`;bx.drawImage(t,0,0);const bd=bx.getImageData(0,0,w,h).data;for(let p=0;p<w*h;p++){const f=M.sway?1-Math.min(1,M.sway[p]*3):1;for(let j=0;j<3;j++)g[p*4+j]=g[p*4+j]*(1-f)+bd[p*4+j]*f}}
  if(M.sway&&P.pieces){R_pieces=leafPieces(go,M.sway,w,h,P);const e=blurMask(M.sway,w,h,Math.max(2,Math.round(3*S)));const core=new Float32Array(w*h);for(let p=0;p<w*h;p++)core[p]=sm(.82,.97,e[p])*M.sway[p];R_core=layer(go,w,h,core)}
  // behind swaying foliage: the repainted sky if there is one (clean), otherwise a horizontal fill
  let base;if(M.sway&&skyD){base=new Uint8ClampedArray(g);for(let p=0;p<w*h;p++){const f=Math.min(1,M.sway[p]*2);if(f>0)for(let j=0;j<3;j++)base[p*4+j]=g[p*4+j]*(1-f)+skyD[p*4+j]*f}}else base=M.sway&&!P.noInpaint?inpaint(g,M.sway,w,h):g;
  const R_={baseC:layer(base,w,h),occC:M.occ?layer(base,w,h,M.occ):null,waterC:M.water?layer(base,w,h,M.water):null,waterMask:M.water?maskLayer(M.water,w,h):null,swayC:M.sway&&!P.pieces?layer(go,w,h,M.sway):null,pieces:R_pieces,coreC:R_core,sy0:LH,sy1:0};
  if(M.sway&&P.leafSpawn){R_.leafPts=[];const st=Math.max(2,Math.round(5*S));for(let y=0;y<h;y+=st)for(let xx=0;xx<w;xx+=st)if(M.sway[y*w+xx]>.7&&M.sway[Math.max(0,y-st)*w+xx]<.6||M.sway[y*w+xx]>.7&&Math.random()<.08)R_.leafPts.push({x:xx*LW/w,y:y*LH/h})}
  if(P.river&&M.water){const f=new Float32Array(w*h);for(let p=0;p<w*h;p++)f[p]=(p/w|0)>h*.4?1-M.water[p]:0;R_.waterFullC=layer(inpaint(base,f,w,h),w,h);
    R_.waterPts=[];const st=Math.max(2,Math.round(4*S));for(let y=0;y<h;y+=st)for(let xx=0;xx<w;xx+=st)if(M.water[y*w+xx]>.8)R_.waterPts.push({x:xx*LW/w,y:y*LH/h})}
  if(M.sway){const step=Math.max(1,Math.round(3*S));for(let y=0;y<h;y++){for(let xx=0;xx<w;xx+=step)if(M.sway[y*w+xx]>.05){const ly=Math.floor(y*LH/h);R_.sy0=Math.min(R_.sy0,ly);R_.sy1=Math.max(R_.sy1,ly);break}}}
  {const b=new Uint8ClampedArray(g);for(let p=0;p<w*h;p++){const l=(g[p*4]*.299+g[p*4+1]*.587+g[p*4+2]*.114)/255,f=sm(P.bloomAt||.6,1,l);for(let j=0;j<3;j++)b[p*4+j]=g[p*4+j]*f}
    const t=layer(b,w,h);const [bl,bx]=mk(w,h);bx.filter=`blur(${14*S}px)`;bx.drawImage(t,0,0);bx.filter=`blur(${4*S}px)`;bx.globalAlpha=.6;bx.drawImage(t,0,0);R_.bloomC=bl}
  {const [vg,vx]=mk(w,h);vx.setTransform(w/LW,0,0,h/LH,0,0);const r=vx.createRadialGradient(LW/2,LH*.5,0,LW/2,LH*.5,LH*.72);r.addColorStop(0,'rgba(0,0,0,0)');r.addColorStop(.42,'rgba(0,0,0,0)');r.addColorStop(1,'rgba(4,1,4,.62)');vx.fillStyle=r;vx.fillRect(0,0,LW,LH);
    const tg=vx.createLinearGradient(0,0,0,LH*.3);tg.addColorStop(0,`rgba(4,1,6,${P.topShade||.35})`);tg.addColorStop(1,'rgba(4,1,6,0)');vx.fillStyle=tg;vx.fillRect(0,0,LW,LH*.3);R_.vgC=vg}
  return R_})}
/* cut foliage into pieces: separate leaves (connected blobs) stay whole; big connected masses are cut into cells.
   Each piece swings on its own pivot; a slightly shrunk copy of the foliage stays still underneath so no gaps open up. */
function leafPieces(go,s,w,h,P){const S=w/LW,N=w*h,TH=.4;const lab=new Int32Array(N).fill(-1),st=new Int32Array(N);const comps=[];
  for(let p0=0;p0<N;p0++){if(s[p0]<TH||lab[p0]>=0)continue;const id=comps.length;let sp=0,area=0,x0=w,y0=h,x1=0,y1=0;st[sp++]=p0;lab[p0]=id;
    while(sp){const p=st[--sp];area++;const x=p%w,y=p/w|0;if(x<x0)x0=x;if(x>x1)x1=x;if(y<y0)y0=y;if(y>y1)y1=y;
      if(x>0&&lab[p-1]<0&&s[p-1]>=TH){lab[p-1]=id;st[sp++]=p-1}if(x<w-1&&lab[p+1]<0&&s[p+1]>=TH){lab[p+1]=id;st[sp++]=p+1}
      if(y>0&&lab[p-w]<0&&s[p-w]>=TH){lab[p-w]=id;st[sp++]=p-w}if(y<h-1&&lab[p+w]<0&&s[p+w]>=TH){lab[p+w]=id;st[sp++]=p+w}}
    comps.push({area,x0,y0,x1,y1})}
  const G=Math.round(26*S),pid=new Int32Array(N).fill(-1),km=new Map(),info=[];
  for(let p=0;p<N;p++){const c=lab[p];if(c<0)continue;const C=comps[c];const small=C.x1-C.x0<G*1.8&&C.y1-C.y0<G*1.8;const x=p%w,y=p/w|0;
    const key=small?-(c+1):c*1e6+((x/G)|0)*1000+((y/G)|0);let id=km.get(key);if(id===undefined){id=info.length;km.set(key,id);info.push({small,x0:w,y0:h,x1:0,y1:0})}pid[p]=id}
  // soft edge pixels join their neighbour's piece
  for(let it=0;it<3;it++)for(let p=w;p<N-w;p++){if(pid[p]>=0||s[p]<.02)continue;const q=pid[p-1]>=0?pid[p-1]:pid[p+1]>=0?pid[p+1]:pid[p-w]>=0?pid[p-w]:pid[p+w];if(q>=0)pid[p]=q}
  for(let p=0;p<N;p++){const id=pid[p];if(id<0)continue;const I=info[id],x=p%w,y=p/w|0;if(x<I.x0)I.x0=x;if(x>I.x1)I.x1=x;if(y<I.y0)I.y0=y;if(y>I.y1)I.y1=y}
  const out=[];seed=91;
  info.forEach((I,id)=>{const bw=I.x1-I.x0+1,bh=I.y1-I.y0+1;if(bw*bh<9)return;const [c,cx]=mk(bw,bh);const im=cx.createImageData(bw,bh);
    for(let y=0;y<bh;y++)for(let x=0;x<bw;x++){const p=(y+I.y0)*w+x+I.x0;if(pid[p]!==id)continue;const i=(y*bw+x)*4,j=p*4;im.data[i]=go[j];im.data[i+1]=go[j+1];im.data[i+2]=go[j+2];im.data[i+3]=s[p]*255}
    cx.putImageData(im,0,0);const X=I.x0/S,Y=I.y0/S,W_=bw/S,H_=bh/S,ccx=X+W_/2,ccy=Y+H_/2;const top=ccy<LH*.2&&ccx<LW*.62;
    const d=top?Math.min(1,Math.max(.15,ccy/90)):Math.min(1,Math.max(.05,(LW+10-ccx)/230));
    out.push({c,x:X,y:Y,w:W_,h:H_,px:top?ccx:X+W_*.85,py:Y+(top?0:H_*.15),d,small:I.small,
      amp:I.small?R(.07,.16):.03,f:I.small?1/R(330,620):1/1050,ph:I.small?R(0,6.3):ccx*.025+ccy*.04,f2:1/R(150,240)})});
  return out}
/* textures shared by every canvas showing a theme */
const TEX={};function themeTex(key){if(TEX[key])return TEX[key];const P=THEMES[key];const T={};
  T.clouds=P.clouds.map((c,i)=>{const ldx=Math.max(-.6,Math.min(.6,(P.light[0]-LW/2)/LW*1.4)),ldy=P.light[1]>c.y+c.h/2?1:-1;return animeCloud(c.w,c.h,P,c.k,300+i*17+key.length,ldx,ldy)});
  if(P.mist)T.mist=[mistTex(P.mist,505,6),mistTex(P.mist,611,4)];
  if(P.lake)T.flow=streakTex(P.lake.y1-P.lake.y0,P.lake.flowCol,707,3);
  return TEX[key]=T}

/* ---------- one live scene on one canvas ---------- */
async function photoScene(c,key,api){
  const w=Math.round(c.clientWidth*2),h=Math.round(c.clientHeight*2);if(w<2||h<2)throw new Error('not laid out yet');
  let L;try{L=await processTheme(key,w,h)}catch(e){delete CACHE[key+'@'+w];throw e}const P=THEMES[key],T=themeTex(key);
  c.width=w;c.height=h;const x=c.getContext('2d');const SET=()=>x.setTransform(w/LW,0,0,h/LH,0,0);SET();const rh=h/LH;
  seed=21;const clouds=P.clouds.map((cl,i)=>({img:T.clouds[i],x:R(-cl.w*.4,LW-cl.w*.6),y:cl.y,w:cl.w,h:cl.h,v:cl.v,b:R(0,6)}));
  seed=31;const stars=P.stars?[...Array(P.stars)].map(()=>({x:R(0,LW),y:R(0,P.starMaxY),r:R(.4,1.2),p:R(0,6),s:R(.6,2)})).filter(s=>Math.hypot(s.x-P.light[0],s.y-P.light[1])>(P.moonR||30)+10):[];
  seed=41;const refl=P.lake?[...Array(Math.round((P.lake.y1-P.lake.y0)/2.4))].map((_,i)=>({y:P.lake.y0+4+i*2.4,ph:R(0,6),w:R(.6,1.3)})):[];
  const shoot={next:R(1500,4000),s:null};
  const grass=P.grass?makeGrass(P):null,parts=P.parts?P.parts(LW,LH,L,P):null;
  const wb=(P.lake||P.river)?mk(w,h):null;const dir=P.dir||1,wst=makeWind(P);
  const mpos=(P.mist?P.mist.layers:[]).map(()=>[R(0,LW*2),R(0,LW*2)]);
  // trees: a damped spring pulled by the wind; the canopy follows the trunk a moment later, so motion travels up the tree
  let lean=0,lv=0;const HN=64,hist=new Float32Array(HN);let hi=0;const rowDx=new Float32Array(LH+2);
  seed=55;const glints=[];
  let tv=R(0,9000),spd=1,frozen=false;
  const draw=(tv,dt)=>{SET();const WS=wst(tv),wind=WS.wind,wn=wind/P.wind,gust=WS.gust;
    {const tgt=(wn-.85)*1.5+gust*(P.gustLean||1.2),K=P.stiff||1.6e-5,C=P.damp||.0024;let n=Math.ceil(dt/17)||0;const h_=dt/(n||1);for(let i=0;i<n;i++){lv+=(K*(tgt-lean)-C*lv)*h_;lean+=lv*h_}hi=(hi+1)%HN;hist[hi]=lean}
    x.drawImage(L.baseC,0,0,LW,LH);
    stars.forEach(s=>{x.globalAlpha=.25+.6*(.5+.5*Math.sin(tv/1000*s.s+s.p));x.fillStyle='#ffe9f0';x.fillRect(s.x,s.y,s.r,s.r)});x.globalAlpha=1;
    if(P.shooting){if(!shoot.s&&tv>shoot.next){const dir=Math.random()<.7?-1:1,a=R(.25,.55);shoot.s={x:R(60,LW-60),y:R(8,P.shooting*.6),dx:Math.cos(a)*dir,dy:Math.sin(a),tr:R(110,180),len:R(50,95),dur:R(650,1000),t0:tv}}
      const s=shoot.s;if(s){const p=(tv-s.t0)/s.dur;if(p>=1){shoot.s=null;shoot.next=tv+R(2500,7500)}else{const hx=s.x+s.dx*s.tr*p,hy=s.y+s.dy*s.tr*p,tl=s.len*Math.min(1,p*3),A=Math.sin(Math.PI*p);
        const g=x.createLinearGradient(hx,hy,hx-s.dx*tl,hy-s.dy*tl);g.addColorStop(0,`rgba(255,246,236,${A})`);g.addColorStop(1,'rgba(255,200,220,0)');x.save();x.globalCompositeOperation='lighter';x.strokeStyle=g;x.lineWidth=1.3;x.lineCap='round';
        x.beginPath();x.moveTo(hx,hy);x.lineTo(hx-s.dx*tl,hy-s.dy*tl);x.stroke();x.fillStyle=`rgba(255,240,230,${.5*A})`;x.beginPath();x.arc(hx,hy,2.2,0,7);x.fill();x.restore()}}}
    if(P.rays)rays(x,P.light[0],P.light[1],tv,P.rays,7,LH*0.85);
    x.globalAlpha=P.cloudAlpha||.9;clouds.forEach(cl=>{cl.x+=dt*.001*cl.v*wind*dir;if(dir>0&&cl.x>LW+10)cl.x=-cl.w-10;if(dir<0&&cl.x<-cl.w-10)cl.x=LW+10;x.drawImage(cl.img,cl.x,cl.y+Math.sin(tv/5000+cl.b)*1.2,cl.w,cl.h)});x.globalAlpha=1;
    if(L.occC)x.drawImage(L.occC,0,0,LW,LH);
    // mist banks roll slowly one way: positions are accumulated so they never run backwards; two banks at different speeds slide through each other, so the mist keeps changing shape
    if(P.mist)P.mist.layers.forEach((m,i)=>{const tw=LW*2,mp=mpos[i];mp[0]+=dt*.001*m.v*wind*dir;mp[1]+=dt*.001*m.v*1.6*wind*dir;
      [0,1].forEach(k=>{const o=((mp[k]%tw)+tw)%tw,hh=P.mist.h*(k?1.15:1),yy=m.y+(k?-hh*.25:0)+Math.sin(tv/6000+i*2+k*3)*2.5;x.globalAlpha=m.a*(k?.55+.3*Math.sin(tv/5300+i*1.7):.8+.2*Math.sin(tv/6100+i));
        x.drawImage(T.mist[k],o-tw,yy,tw,hh);x.drawImage(T.mist[k],o,yy,tw,hh)})});x.globalAlpha=1;
    if(L.waterC&&P.lake){const {y0,y1}=P.lake;for(let y=y0;y<y1;y++){const d=(y-y0)/(y1-y0);const dx=Math.sin(y*0.55+tv/520)*(.4+d*1.4)+Math.sin(y*0.13-tv/1300)*.6;x.drawImage(L.waterC,0,y*rh,w,rh,dx,y,LW,1)}}
    if(wb){const [bc,bx]=wb;bx.setTransform(1,0,0,1,0,0);bx.globalCompositeOperation='source-over';bx.clearRect(0,0,w,h);bx.setTransform(w/LW,0,0,h/LH,0,0);
      if(P.lake){const {y0,y1,v}=P.lake,tw=LW*2,bh=8;for(let y=y0;y<y1;y+=bh){const u=(y-y0)/(y1-y0),off=((tv*.001*v*(.35+u*1.3))%tw+tw)%tw;bx.globalAlpha=.35+u*.4;
          bx.drawImage(T.flow,0,(y-y0)*2,tw*2,bh*2,-off,y,tw,bh);bx.drawImage(T.flow,0,(y-y0)*2,tw*2,bh*2,tw-off,y,tw,bh)}bx.globalAlpha=1;
        // moonlight on the water: a column of broken, flickering strokes that widens towards the viewer
        const cx=P.light[0];const gl=bx.createLinearGradient(cx-30,0,cx+30,0);gl.addColorStop(0,'rgba(0,0,0,0)');gl.addColorStop(.5,P.lake.glowCol);gl.addColorStop(1,'rgba(0,0,0,0)');bx.fillStyle=gl;bx.fillRect(cx-30,y0,60,y1-y0);
        bx.fillStyle=P.lake.reflectCol;refl.forEach(r=>{const u=(r.y-y0)/(y1-y0),f=.5+.5*Math.sin(tv/380+r.ph*9);const wd=(5+u*34)*r.w*(.55+.45*Math.sin(tv/900+r.ph*3));bx.globalAlpha=.25+.6*f*(1-u*.5);
          bx.fillRect(cx-wd/2+Math.sin(tv/650+r.y*.3)*(1+u*3),r.y,wd,1+u*.6)});bx.globalAlpha=1}
      // river: the water layer is advected downstream with two phases cross-faded (flow-map technique), faster near the viewer
      if(P.river){const {y0,y1,v}=P.river,per=P.river.per||40,ph0=((tv*.001*v/per)%1+1)%1;for(let y=y0;y<y1;y+=2){const u=(y-y0)/(y1-y0),sp=.3+u*1.5,wg=Math.sin(tv/1100+y*.11)*(.3+u*.9);
          for(let k=0;k<2;k++){const ph=(ph0+k*.5)%1,sy=Math.max(0,y-ph*per*sp);bx.globalAlpha=k?1-Math.abs(2*ph-1):1;bx.drawImage(L.waterFullC,0,sy*rh,w,2*rh,wg,y,LW,2)}}bx.globalAlpha=1}
      bx.setTransform(1,0,0,1,0,0);bx.globalCompositeOperation='destination-in';bx.drawImage(L.waterMask,0,0);
      x.save();if(P.river){x.globalAlpha=.9;x.drawImage(bc,0,0,LW,LH)}else{x.globalCompositeOperation='screen';x.drawImage(bc,0,0,LW,LH)}x.restore();
      // glints riding the current
      if(P.river&&L.waterPts&&L.waterPts.length){if(glints.length<70&&Math.random()<dt*.012){const q=L.waterPts[Math.random()*L.waterPts.length|0];glints.push({x:q.x,y:q.y,t:0,d:R(500,1100),l:R(2,6)})}
        x.save();x.globalCompositeOperation='lighter';x.fillStyle=P.river.col;for(let i=glints.length-1;i>=0;i--){const g=glints[i];g.t+=dt;if(g.t>g.d){glints.splice(i,1);continue}const u=Math.max(0,(g.y-P.river.y0)/(P.river.y1-P.river.y0));g.y+=dt*.001*P.river.v*(.3+u*1.5)*.9;
          const a=Math.sin(Math.PI*g.t/g.d);x.globalAlpha=a*.7;x.fillRect(g.x-g.l*(.5+u)/2,g.y,g.l*(.5+u),.8+u*.5)}x.restore()}}
    if(L.pieces){x.drawImage(L.coreC,0,0,LW,LH);const fl0=.35+.45*wn+1.3*gust;
      for(const q of L.pieces){const lg=hist[(hi-Math.round(q.d*(P.lag||14))+HN)%HN];const fl=(q.small?1:.5)*fl0;
        const a=-dir*lg*.05*q.d+q.amp*fl*Math.sin(tv*q.f+q.ph)+q.amp*.45*gust*Math.sin(tv*q.f2+q.ph*2);const dx=dir*q.d*P.swayAmp*(lg+.25*Math.sin(tv/2300+q.py*.01));
        x.save();x.translate(q.px+dx,q.py);x.rotate(a);x.drawImage(q.c,q.x-q.px,q.y-q.py,q.w,q.h);x.restore()}}
    if(L.swayC){const sy0=L.sy0,sy1=L.sy1,an=P.anchor||LH;for(let y=sy0;y<=sy1;y++){const f=P.hang?Math.pow(Math.min(1,(y-sy0)/Math.max(1,sy1-sy0)),1.2):Math.pow(Math.max(0,Math.min(1,(an-y)/Math.max(1,an-sy0))),1.5);
        const lg=hist[(hi-Math.round(f*(P.lag||14))+HN)%HN];const dx=dir*f*P.swayAmp*(lg+.3*Math.sin(tv/2300+y*0.006)+(.12+.3*wn*wn+.5*gust)*(.6*Math.sin(tv/260+y*0.011)+.4*Math.sin(tv/170+y*0.017)));rowDx[y]=dx;x.drawImage(L.swayC,P.swayX0*w/LW,y*rh,(P.swayX1-P.swayX0)*w/LW,rh,P.swayX0+dx,y,P.swayX1-P.swayX0,1)}}
    if(grass)grass(x,tv,wn+gust*.6);
    if(parts)parts(x,tv,dt,wn,{gust,dir,rowDx});
    x.save();x.globalCompositeOperation='screen';x.globalAlpha=(P.bloom||.55)+.12*Math.sin(tv/2600);x.drawImage(L.bloomC,0,0,LW,LH);x.restore();
    x.drawImage(L.vgC,0,0,LW,LH)};
  // pressing Stop lets the whole scene slow down and come to rest; Start brings it back
  api.frames=0;api.step=dt=>{const cl=api.win&&api.win.classList;const target=cl&&(cl.contains('off')||cl.contains('noanim'))?0:1;spd+=(target-spd)*Math.min(1,dt/420);if(!target&&spd<.03){if(!frozen){draw(tv,0);frozen=true}return}frozen=false;const d=dt*spd;tv+=d;draw(tv,d);api.frames++};
  return api}

/* ---------- grass with depth: hazy short blades behind, tall dark blades in front, seed heads, rim light, all bent by the wind ---------- */
function makeGrass(P){seed=77;const G=P.grass,bl=[];G.layers.forEach(Ly=>{for(let i=0;i<Ly.n;i++)bl.push({x:R(-8,LW+8),y:R(Ly.y0,Ly.y1),h:R(Ly.h0,Ly.h1),w:R(Ly.w0,Ly.w1),c:Ly.col,rim:rnd()<Ly.rim,ph:R(0,6),cur:R(-.2,.3),head:rnd()<Ly.head,fl:rnd()<(Ly.fl||0)})});bl.sort((a,b)=>a.y-b.y);
  return (x,tv,wn)=>{bl.forEach(b=>{const flex=Math.min(1.3,b.h/38);const bend=(wn*.55+.22*Math.sin(tv/1100-b.x*.03+b.ph)+.08*Math.sin(tv/380+b.ph*3))*flex+b.cur;
    const tx=b.x+bend*b.h*.72,ty=b.y-b.h*(1-.16*bend*bend),cx=b.x+bend*b.h*.18,cy=b.y-b.h*.58;
    x.fillStyle=b.c;x.beginPath();x.moveTo(b.x-b.w/2,b.y+1);x.quadraticCurveTo(cx-b.w*.3,cy,tx,ty);x.quadraticCurveTo(cx+b.w*.3,cy,b.x+b.w/2,b.y+1);x.fill();
    if(b.rim){x.strokeStyle=G.rimCol;x.globalAlpha=.6;x.lineWidth=.55;x.beginPath();x.moveTo(cx+b.w*.2,cy+b.h*.12);x.quadraticCurveTo((cx+tx)/2+.6,(cy+ty)/2,tx,ty);x.stroke();x.globalAlpha=1}
    if(b.head){const ax=tx-cx,ay=ty-cy,an=Math.atan2(ay,ax);for(let k=0;k<5;k++){const f=.55+k*.11,px=cx+ax*f,py=cy+ay*f,s=k%2?1:-1;x.save();x.translate(px,py);x.rotate(an+s*.5);x.fillStyle=b.c;x.beginPath();x.ellipse(1.6,0,1.9,.8,0,0,7);x.fill();
        if(b.rim){x.fillStyle=G.rimCol;x.globalAlpha=.45;x.beginPath();x.ellipse(1.9,-.3,1.2,.35,0,0,7);x.fill();x.globalAlpha=1}x.restore()}}
    if(b.fl){x.fillStyle=G.flCol;x.beginPath();x.arc(tx,ty,1.3,0,7);x.fill()}})}}

/* ---------- particles (all ride the same wind) ---------- */
function drawPetal(x,l,w,back){const g=x.createLinearGradient(0,-l/2,0,l/2);g.addColorStop(0,back?'#f2a0ba':'#fff2f6');g.addColorStop(.55,back?'#e47a9e':'#ffc6d6');g.addColorStop(1,back?'#b84a72':'#ff8fb0');x.fillStyle=g;
  x.beginPath();x.moveTo(0,l/2);x.bezierCurveTo(w*.95,l*.22,w*.8,-l*.36,w*.3,-l/2);x.lineTo(0,-l*.34);x.lineTo(-w*.3,-l/2);x.bezierCurveTo(-w*.8,-l*.36,-w*.95,l*.22,0,l/2);x.fill();
  x.strokeStyle='rgba(225,90,140,.35)';x.lineWidth=.35;x.beginPath();x.moveTo(0,l/2);x.quadraticCurveTo(w*.08,0,0,-l*.25);x.stroke()}
function tumbler(W,H,n,mk1,drawFn){const ps=[...Array(n)].map(()=>mk1(true));
  return (x,tv,dt,wn)=>ps.forEach((p,i)=>{p.x+=(wn*p.vx*p.z+Math.sin(tv/800+p.fl)*.008)*dt;p.y+=(p.fall+Math.cos(tv/650+p.fl)*.006)*dt;p.rot+=(p.vr+wn*.0005)*dt;p.fl+=p.vf*dt;
    if(p.x>W+25||p.y>H+25){ps[i]=mk1(false);return}const s=Math.cos(p.fl);x.save();x.translate(p.x,p.y);x.rotate(p.rot);x.scale(Math.max(.12,Math.abs(s)),1);x.globalAlpha=Math.min(1,.45+.45*p.z);drawFn(x,p,s<0);x.restore()})}
const PARTS={
  embers:(W,H)=>{const e=[...Array(30)].map(()=>({x:R(0,W),y:R(H*.35,H),v:R(.012,.03),r:R(.5,1.5),ph:R(0,6),z:R(.5,1.2)}));const b=[...Array(4)].map(()=>({x:R(-30,W),y:R(60,170),v:R(.012,.02),p:R(0,6)}));
    return (x,tv,dt,wn)=>{e.forEach(p=>{p.y-=p.v*dt;p.x+=(wn*.014*p.z+Math.sin(tv/900+p.ph)*.004)*dt;if(p.y<H*.22||p.x>W+5){p.y=R(H*.6,H);p.x=R(-30,W*.7)}const f=.6+.4*Math.sin(tv/170+p.ph*5);
        x.fillStyle=`rgba(255,130,60,${.13*f})`;x.beginPath();x.arc(p.x,p.y,p.r*3.2,0,7);x.fill();x.fillStyle=`rgba(255,215,150,${f})`;x.beginPath();x.arc(p.x,p.y,p.r*.7,0,7);x.fill()});
      x.strokeStyle='#1a0508';x.lineWidth=1.3;b.forEach(q=>{q.x+=q.v*dt*(.7+.3*wn);if(q.x>W+20)q.x=-20;const f=Math.sin(tv/170+q.p)*3;x.beginPath();x.moveTo(q.x-6,q.y-f);x.quadraticCurveTo(q.x-3,q.y-1,q.x,q.y);x.quadraticCurveTo(q.x+3,q.y-1,q.x+6,q.y-f);x.stroke()})}},
  petals:(W,H)=>tumbler(W,H,38,init=>{const z=R(.45,1.3);return {x:init?R(0,W):R(-40,-5),y:init?R(-20,H):R(-30,H*.75),z,len:R(5,8)*z,wd:R(3.2,4.8)*z,rot:R(0,6),vr:R(-.003,.003),fl:R(0,6),vf:R(.002,.005),fall:R(.011,.022)*z,vx:.032,flower:rnd()<.1}},
    (x,p,back)=>{if(p.flower){for(let k=0;k<5;k++){x.save();x.rotate(k*1.2566);x.translate(0,-p.len*.42);drawPetal(x,p.len*.72,p.wd*.78,back);x.restore()}x.fillStyle='#ffd36e';x.beginPath();x.arc(0,0,p.len*.16,0,7);x.fill()}else drawPetal(x,p.len,p.wd,back)}),
  fireflies:(W,H)=>{const f=[...Array(26)].map(()=>({x:R(0,W),y:R(H*.4,H*.98),a:R(0,6),sp:R(.0002,.0006),r:R(1,2)}));
    return (x,tv,dt,wn)=>f.forEach(e=>{e.a+=e.sp*dt;e.x+=(Math.cos(e.a*1.3)*.035+wn*.006)*dt;e.y+=Math.sin(e.a)*.025*dt;if(e.x<-5)e.x=W;if(e.x>W+5)e.x=0;const g=.5+.5*Math.sin(tv/700+e.a*5);
      x.fillStyle=`rgba(255,190,120,${.12*g})`;x.beginPath();x.arc(e.x,e.y,e.r*5,0,7);x.fill();x.fillStyle=`rgba(255,228,170,${.95*g})`;x.beginPath();x.arc(e.x,e.y,e.r*.8,0,7);x.fill()})},
  leaves:(W,H)=>tumbler(W,H,12,init=>{const z=R(.6,1.3);return {x:init?R(0,W):R(-40,-5),y:init?R(-20,H):R(-30,H*.6),z,len:R(9,14)*z,wd:R(4,6)*z,rot:R(0,6),vr:R(-.003,.003),fl:R(0,6),vf:R(.0015,.004),fall:R(.014,.026)*z,vx:.028}},
    (x,p,back)=>{x.fillStyle=back?'#1c0408':'#0a0204';x.beginPath();x.moveTo(0,p.len/2);x.bezierCurveTo(p.wd,p.len*.2,p.wd*.7,-p.len*.3,0,-p.len/2);x.bezierCurveTo(-p.wd*.7,-p.len*.3,-p.wd,p.len*.2,0,p.len/2);x.fill();
      x.strokeStyle='rgba(255,90,70,.35)';x.lineWidth=.5;x.beginPath();x.moveTo(0,p.len/2+2);x.lineTo(0,-p.len*.4);x.stroke()}),
  // leaves come off the tree itself (points on the edge of the foliage), drift free, then ride the wind; gusts tear off a shower
  leafFall:(W,H,L)=>{const pts=L.leafPts&&L.leafPts.length?L.leafPts:[{x:W,y:40}];const ps=[];let acc=0;
    const mk1=E=>{const q=pts[Math.random()*pts.length|0];const z=R(.55,1.25);return {x:q.x+(E?E.rowDx[q.y|0]||0:0),y:q.y,z,len:R(7,12)*z,wd:R(3.5,5.5)*z,rot:R(0,6),vr:R(-.004,.004),fl:R(0,6),vf:R(.002,.005),vx:0,vy:R(0,.008),c:rnd()<.3}};
    for(let i=0;i<10;i++){const p=mk1();p.x=R(0,W);p.y=R(0,H);p.vx=-.03;ps.push(p)}
    return (x,tv,dt,wn,E)=>{acc+=dt*(.0009+E.gust*E.gust*.02);while(acc>1){acc-=1;if(ps.length<110)ps.push(mk1(E))}
      for(let i=ps.length-1;i>=0;i--){const p=ps[i],k=Math.min(1,dt*.0022);p.vx+=(E.dir*wn*.055*p.z*(1+E.gust*.9)+Math.sin(tv/700+p.fl)*.012-p.vx)*k;p.vy+=(.02*p.z*(1-E.gust*.35)+Math.cos(tv/480+p.fl)*.014-p.vy)*k;
        p.x+=p.vx*dt;p.y+=p.vy*dt;p.rot+=(p.vr+E.dir*wn*.0012*(1+E.gust))*dt;p.fl+=p.vf*dt*(1+E.gust*1.5);if(p.x<-30||p.x>W+30||p.y>H+30){ps.splice(i,1);continue}
        const s=Math.cos(p.fl);x.save();x.translate(p.x,p.y);x.rotate(p.rot);x.scale(Math.max(.15,Math.abs(s)),1);x.globalAlpha=Math.min(1,.5+.45*p.z);
        x.fillStyle=s<0?'#2a060c':p.c?'#160307':'#080102';x.beginPath();x.moveTo(0,p.len/2);x.bezierCurveTo(p.wd,p.len*.2,p.wd*.7,-p.len*.3,0,-p.len/2);x.bezierCurveTo(-p.wd*.7,-p.len*.3,-p.wd,p.len*.2,0,p.len/2);x.fill();
        x.strokeStyle='rgba(255,96,70,.45)';x.lineWidth=.5;x.beginPath();x.moveTo(0,p.len/2+2);x.lineTo(0,-p.len*.4);x.stroke();x.restore()}}},
  snow:(W,H)=>{const s=[...Array(70)].map(()=>({x:R(0,W),y:R(0,H),z:R(.35,1.3),ph:R(0,6)}));
    return (x,tv,dt,wn)=>s.forEach(f=>{f.x+=(wn*.045*f.z+Math.sin(tv/700+f.ph)*.01)*dt;f.y+=(.016+.012*f.z)*f.z*dt;if(f.x>W+5){f.x=-5;f.y=R(-10,H)}if(f.y>H+5){f.y=-5;f.x=R(-20,W)}
      const r=.5+f.z*1.1;x.fillStyle=`rgba(255,238,250,${.25+.5*f.z/1.3})`;x.beginPath();x.arc(f.x,f.y,r,0,7);x.fill();if(f.z>1){x.fillStyle='rgba(255,220,245,.12)';x.beginPath();x.arc(f.x,f.y,r*3,0,7);x.fill()}})},
  motes:(W,H)=>{const m=[...Array(28)].map(()=>({x:R(0,W),y:R(H*.1,H*.75),z:R(.4,1.2),ph:R(0,6)}));
    return (x,tv,dt,wn)=>m.forEach(e=>{e.x+=(wn*.02*e.z)*dt;e.y+=Math.sin(tv/1300+e.ph)*.01*dt;if(e.x>W+5){e.x=-5;e.y=R(H*.1,H*.75)}const g=.5+.5*Math.sin(tv/900+e.ph*4);
      x.fillStyle=`rgba(255,200,230,${.1*g})`;x.beginPath();x.arc(e.x,e.y,3*e.z,0,7);x.fill();x.fillStyle=`rgba(255,235,245,${.8*g})`;x.beginPath();x.arc(e.x,e.y,.7*e.z,0,7);x.fill()})}};

/* ---------- themes ---------- */
const THEMES={
  ember:{name:'Ember Dusk',sw:['#ff8a3c','#6e1420'],photo:'ember',kr:4,amt:.82,gamma:1.05,wind:1,
    grade:[[0,'#040103'],[.12,'#12030a'],[.3,'#3a0814'],[.48,'#7a1420'],[.62,'#b8282a'],[.76,'#e8552f'],[.88,'#ff9a4c'],[1,'#ffd890']],
    masks:(k,lum,w,h,ko,lumO)=>{const s=new Float32Array(w*h);for(let p=0;p<w*h;p++)s[p]=1-sm(.07,.17,lumO[p]);return {sway:s}},
    swayX0:0,swayX1:370,swayAmp:1.8,anchor:548,rim:'#ff7a3a',rimAmt:.5,rimFall:700,swayDark:.45,
    light:[190,430],rays:'rgba(255,150,90,.12)',bloomAt:.58,bloom:.6,topShade:.45,
    cloudShadow:'#5a1620',cloudMid:'#9a3428',cloudLit:'#e8683c',cloudRim:'#ffbe80',cloudAlpha:.8,
    clouds:[{y:64,w:250,h:20,k:'stratus',v:4},{y:150,w:190,h:15,k:'stratus',v:6},{y:300,w:230,h:18,k:'stratus',v:5},{y:358,w:160,h:12,k:'stratus',v:7}],
    grass:{rimCol:'#ff8a4a',flCol:'#ff9a5a',layers:[{n:110,y0:530,y1:550,h0:7,h1:15,w0:1,w1:1.8,col:'#2a0710',rim:.1,head:.05},{n:95,y0:542,y1:568,h0:14,h1:28,w0:1.4,w1:2.6,col:'#140308',rim:.3,head:.16,fl:.04},{n:60,y0:562,y1:592,h0:26,h1:52,w0:2,w1:3.6,col:'#050103',rim:.35,head:.2}]},
    parts:PARTS.embers},
  dusk:{name:'Sakura Dusk',sw:['#ff9aa0','#3a1645'],photo:'dusk',kr:4,amt:.78,topDark:.55,wind:1,
    grade:[[0,'#05020a'],[.18,'#130822'],[.36,'#2e1240'],[.52,'#5c2156'],[.66,'#a3365f'],[.78,'#e0606a'],[.9,'#ffa98a'],[1,'#ffe0c4']],
    masks:(k,lum,w,h,ko,lumO)=>{const o=new Float32Array(w*h),s=new Float32Array(w*h);
      for(let x=0;x<w;x++){let stop=h;for(let y=Math.round(h*.04);y<h-10;y++)if(lum[y*w+x]-lum[Math.min(h-1,y+Math.round(h/145))*w+x]>.04){stop=y+Math.round(h/290);break}for(let y=Math.max(0,stop-6);y<h;y++)o[y*w+x]=sm(stop-6,stop+2,y)}
      for(let p=0;p<w*h;p++){const x=p%w,y=p/w|0;if(x<w*.44&&y>h*.38)s[p]=(1-sm(.07,.13,lumO[p]))*sm(w*.44,w*.3,x)}
      return {occ:o,sway:s}},
    swayX0:0,swayX1:172,swayAmp:2.3,anchor:575,rim:'#ff9aa8',rimAmt:.35,rimFall:600,swayDark:.7,
    light:[200,318],rays:'rgba(255,160,170,.1)',bloomAt:.62,bloom:.5,
    cloudShadow:'#4a2052',cloudMid:'#93467a',cloudLit:'#ffaab4',cloudRim:'#fff0e4',cloudAlpha:.92,
    clouds:[{y:22,w:270,h:84,k:'cumulus',v:3},{y:118,w:180,h:54,k:'cumulus',v:4.5},{y:262,w:210,h:16,k:'stratus',v:5},{y:292,w:150,h:12,k:'stratus',v:6}],
    mist:{h:58,col:'#d898c4',layers:[{y:330,v:5,a:.6},{y:380,v:7,a:.5},{y:432,v:9,a:.42}]},
    parts:PARTS.petals},
  night:{name:'Lantern Lake',sw:['#ffb27a','#0e1030'],photo:'night',kr:4,amt:.8,dy:-40,topDark:.3,wind:.6,
    grade:[[0,'#020107'],[.12,'#060718'],[.24,'#0e1030'],[.36,'#1d1544'],[.5,'#43204e'],[.64,'#8a2f55'],[.8,'#e0705c'],[1,'#ffd9a8']],
    keep:(r,g,b)=>r>g+30&&r>140?.15:1,
    masks:(k,lum,w,h,ko,lumO,dy)=>{const o=new Float32Array(w*h),wa=new Float32Array(w*h);
      const ri=(Math.round(h*.12)*w+(w>>1))*4,tr=k[ri],tg=k[ri+1],tb=k[ri+2];const mx=w*443/800,my=dy+h*476/1254,mr=w*62/800;
      for(let x=0;x<w;x++){let stop=h;for(let y=0;y<h;y++){const i=(y*w+x)*4;if(Math.hypot(x-mx,y-my)<mr)continue;if(Math.hypot(k[i]-tr,k[i+1]-tg,k[i+2]-tb)>42){stop=y;break}}for(let y=Math.max(0,stop-3);y<h;y++)o[y*w+x]=sm(stop-3,stop+2,y)}
      const wy=h*.605;for(let p=0;p<w*h;p++){const y=p/w|0,i=p*4;if(y<wy)continue;wa[p]=sm(28,62,k[i+2]-k[i])*sm(.1,.18,lum[p])}
      return {occ:o,water:blurMask(wa,w,h,Math.max(1,Math.round(w/250)))}},
    lake:{y0:351,y1:580,v:16,flowCol:'#93a4ff',reflectCol:'#ffb27a',glowCol:'rgba(255,150,100,.16)'},
    light:[205,180],moonR:26,starMaxY:165,stars:90,shooting:160,bloomAt:.5,bloom:.7,topShade:.25,
    cloudShadow:'#20203a',cloudMid:'#46405e',cloudLit:'#a898c4',cloudRim:'#ffe2d0',cloudAlpha:.8,
    clouds:[{y:166,w:180,h:20,k:'stratus',v:3},{y:96,w:130,h:36,k:'cumulus',v:2.4},{y:140,w:110,h:14,k:'stratus',v:4}],
    parts:PARTS.fireflies},
  redmoon:{name:'Red Moon',sw:['#fff2e2','#4e0a16'],photo:'redmoon',kr:3,dir:-1,leafSpawn:true,pieces:true,gust:{every:[6000,10000],dur:[2600,3600],amp:1.2},gustLean:1.5,
    // the photo's sky has a lens ring, so the sky is repainted as a smooth moon-glow wash; moon and leaves stay from the photo
    paintSky:x=>{const r=x.createRadialGradient(194,264,0,194,264,470);[[0,'#ffe6d2'],[.13,'#ffb08a'],[.17,'#e8603e'],[.26,'#a8222a'],[.4,'#5a0c18'],[.6,'#260510'],[1,'#080104']].forEach(([q,c])=>r.addColorStop(q,c));x.fillStyle=r;x.fillRect(0,0,LW,LH)},amt:.9,gamma:.8,topDark:.15,wind:.9,
    grade:[[0,'#050103'],[.15,'#16030a'],[.3,'#300712'],[.45,'#5a0e1a'],[.6,'#962022'],[.75,'#d8482e'],[.9,'#ff9a72'],[1,'#ffd8c4']],
    masks:(k,lum,w,h,ko,lumO)=>{const s=new Float32Array(w*h);for(let p=0;p<w*h;p++){const x=p%w,y=p/w|0;const reg=Math.max(sm(w*.5,w*.6,x)*sm(h*.8,h*.72,y),sm(h*.2,h*.14,y)*sm(w*.3,w*.4,x));s[p]=(1-sm(.03,.07,lumO[p]))*reg}return {sway:blurMask(s,w,h,1)}},
    swayX0:120,swayX1:370,swayAmp:2.8,hang:true,lag:18,rim:'#ff5a3a',rimAmt:.55,rimFall:420,swayDark:.6,
    light:[194,264],moonR:58,stars:70,starMaxY:560,shooting:300,bloomAt:.6,bloom:.8,topShade:.3,
    cloudShadow:'#2e0810',cloudMid:'#6a1620',cloudLit:'#d8503c',cloudRim:'#ffc8a0',cloudAlpha:.85,
    clouds:[{y:96,w:220,h:64,k:'cumulus',v:2.5},{y:318,w:200,h:30,k:'stratus',v:3}],
    parts:PARTS.leafFall},
  peaks:{name:'Violet Peaks',sw:['#ffb8c8','#26104a'],photo:'peaks',kr:4,amt:.72,wind:1.7,gust:{every:[3500,7000],dur:[1600,2600],amp:1},gustLean:1.4,stiff:2.4e-5,damp:.0028,lag:10,
    grade:[[0,'#040208'],[.15,'#120826'],[.3,'#26104a'],[.45,'#4a1a6a'],[.6,'#8a3a8a'],[.75,'#d0709e'],[.9,'#ffb8c8'],[1,'#fff0f4']],
    masks:(k,lum,w,h,ko,lumO)=>{const o=new Float32Array(w*h),s=new Float32Array(w*h);
      for(let x=0;x<w;x++){let stop=h;for(let y=Math.round(h*.3);y<h;y++){const l=lum[y*w+x];if(l>.45||l<.1){stop=y;break}}for(let y=Math.max(0,stop-4);y<h;y++)o[y*w+x]=sm(stop-4,stop+2,y)}
      for(let p=0;p<w*h;p++){const y=p/w|0;if(y>h*.72)s[p]=(1-sm(.12,.2,lumO[p]))*sm(h*.72,h*.76,y)}
      return {occ:o,sway:s}},
    swayX0:0,swayX1:370,swayAmp:3.4,anchor:600,rim:'#ffc8e0',rimAmt:.3,rimFall:600,
    light:[330,250],stars:40,starMaxY:220,shooting:200,bloomAt:.7,bloom:.45,topShade:.3,
    cloudShadow:'#3c2060',cloudMid:'#7a4a9a',cloudLit:'#e6a8d8',cloudRim:'#fff0fa',cloudAlpha:.9,
    clouds:[{y:200,w:220,h:66,k:'cumulus',v:4},{y:250,w:140,h:40,k:'cumulus',v:5.5},{y:80,w:230,h:16,k:'stratus',v:3}],
    mist:{h:54,col:'#d8b0ec',layers:[{y:276,v:8,a:.6},{y:322,v:11,a:.5}]},
    parts:PARTS.snow},
  river:{name:'Dusk River',sw:['#ffb6c4','#22163a'],photo:'river',kr:4,amt:.72,wind:.8,
    grade:[[0,'#030207'],[.15,'#0e0a1e'],[.3,'#22163a'],[.45,'#40204e'],[.6,'#7a3a66'],[.75,'#c46a8a'],[.9,'#ffb6c4'],[1,'#fff2f2']],
    masks:(k,lum,w,h,ko,lumO)=>{const o=new Float32Array(w*h),wa=new Float32Array(w*h),s=new Float32Array(w*h);
      for(let x=0;x<w;x++){let stop=h;for(let y=0;y<h;y++){const i=(y*w+x)*4;if(lum[y*w+x]<.35||k[i]-k[i+2]>60){stop=y;break}}for(let y=Math.max(0,stop-3);y<h;y++)o[y*w+x]=sm(stop-3,stop+2,y)}
      for(let p=0;p<w*h;p++){const y=p/w|0,i=p*4;const mx=Math.max(k[i],k[i+1],k[i+2]),mn=Math.min(k[i],k[i+1],k[i+2]);if(y>h*.43)wa[p]=sm(.28,.4,lum[p])*(1-sm(38,60,mx-mn))*(1-sm(10,40,k[i]-k[i+2]));if(y<h*.46)s[p]=(1-sm(.1,.17,lumO[p]))*sm(h*.46,h*.4,y)}
      return {occ:o,water:blurMask(wa,w,h,Math.max(1,Math.round(w/300))),sway:s}},
    river:{y0:250,y1:580,v:30,per:44,col:'#fff4fa'},
    swayX0:0,swayX1:370,swayAmp:1.6,anchor:262,rim:'#ffb0d0',rimAmt:.3,rimFall:600,
    light:[250,170],bloomAt:.7,bloom:.45,topShade:.35,
    cloudShadow:'#3a2050',cloudMid:'#8a4a80',cloudLit:'#ffb0d0',cloudRim:'#fff0f6',cloudAlpha:.85,
    clouds:[{y:70,w:230,h:20,k:'stratus',v:4},{y:140,w:160,h:14,k:'stratus',v:5},{y:30,w:150,h:40,k:'cumulus',v:3}],
    parts:PARTS.motes}
};

/* ---------- painted fire ----------
   A small heat field: heat is fed in along a source shape, carried by a velocity field (outward from the ring, then up),
   cooled by a scrolling noise map (that is what tears it into separate tongues that detach and flick upward),
   and drawn in a few flat colour bands, deep red at the tips to pale yellow at the core, like cel-painted anime fire. */
function fireSim(cv,o){const N=o.n,M=o.m,U=o.up||2,OW=N*U,OH=M*U;cv.width=OW;cv.height=OH;const x=cv.getContext('2d');const im=x.createImageData(OW,OH);let H=new Float32Array(N*M),H2=new Float32Array(N*M);
  const nz=makeNoise(o.seed||9),nz2=makeNoise((o.seed||9)+1);const S=new Float32Array(N*M),A=new Float32Array(N*M),VX=new Float32Array(N*M),VY=new Float32Array(N*M);
  for(let j=0;j<M;j++)for(let i=0;i<N;i++){const p=j*N+i;const r=o.src(i,j);S[p]=r.s;A[p]=r.a||0;const v=o.vel(i,j);VX[p]=v[0];VY[p]=v[1]}
  const B=o.bands||[[.15,[110,6,22]],[.28,[196,26,32]],[.46,[248,84,34]],[.66,[255,156,50]],[.84,[255,230,168]]];
  const LUTN=256,LC=new Uint8ClampedArray(LUTN*4);for(let q=0;q<LUTN;q++){const v=q/(LUTN-1)*1.2;let c=B[0][1],a=sm(B[0][0]-.025,B[0][0]+.025,v);for(let b=1;b<B.length;b++){const f=sm(B[b][0]-.015,B[b][0]+.015,v);if(f<=0)break;c=mixc(c,B[b][1],f)}LC.set([c[0],c[1],c[2],a*255],q*4)}
  let heat=o.start?1:0,t=R(0,5000);
  return {step(dt,on,wind){t+=dt;heat+=((on?1:0)-heat)*Math.min(1,dt/(on?450:(o.offT||650)));if(!on&&heat<.01){if(heat>=0){x.clearRect(0,0,OW,OH);H.fill(0);heat=-1}return}
    const k=dt/16,wx=(wind||0)*(o.windK||.25),cs=o.cs,ty=t*.06*o.rise;
    for(let j=0;j<M;j++)for(let i=0;i<N;i++){const p=j*N+i;const tu=(nz(i*.07,j*.05+t*.0018)-.5)*o.turb;
      let sx=i-(VX[p]+wx+tu)*k,sy=j-VY[p]*k;if(sx<0||sy<0||sx>N-1.01||sy>M-1.01){H2[p]=0;continue}const x0=sx|0,y0=sy|0,fx=sx-x0,fy=sy-y0,q=y0*N+x0;
      let v=H[q]*(1-fx)*(1-fy)+H[q+1]*fx*(1-fy)+H[q+N]*(1-fx)*fy+H[q+N+1]*fx*fy;
      const cl=nz2(i*cs,(j+ty)*cs*(o.an||.42));v-=o.cool*(.2+cl*cl*cl*2.6)*k;
      if(S[p]>0){const fl=.6+.6*nz(A[p]*o.freq,t*.0032);v=Math.max(v,S[p]*heat*fl)}H2[p]=v>0?v:0}
    const T_=H;H=H2;H2=T_;const d=im.data;
    for(let Y=0;Y<OH;Y++){const sy=Math.min(M-1.001,(Y+.5)/U-.5),y0=Math.max(0,sy|0),fy=sy-y0;for(let X=0;X<OW;X++){const sx=Math.min(N-1.001,(X+.5)/U-.5),x0=Math.max(0,sx|0),fx=sx-x0,q=y0*N+x0;
      const v=H[q]*(1-fx)*(1-fy)+H[q+1]*fx*(1-fy)+H[q+N]*(1-fx)*fy+H[q+N+1]*fx*fy;const i=(Y*OW+X)*4;if(v<.12){d[i+3]=0;continue}const li=Math.min(LUTN-1,v/1.2*(LUTN-1)|0)*4;d[i]=LC[li];d[i+1]=LC[li+1];d[i+2]=LC[li+2];d[i+3]=LC[li+3]}}
    x.putImageData(im,0,0)}}}
const FIRES=[];
// a ring of painted fire around each small Ignite ball: fed all round the ball, pushed outward, then rising and leaning with the wind
document.querySelectorAll('.ignite').forEach(ig=>{const cv=document.createElement('canvas');cv.className='fring';ig.insertBefore(cv,ig.querySelector('.stone'));const opt=ig.closest('.opt');
  const N=35,M=40,C=17.5,CY=26,Rr=5.6;
  FIRES.push({win:ig.closest('.win'),on:()=>opt.classList.contains('on'),wind:1,keep:true,sim:fireSim(cv,{n:N,m:M,up:4,seed:31+FIRES.length*7,start:opt.classList.contains('on'),turb:.7,rise:1,cool:.05,cs:.34,an:.35,freq:1.4,windK:.25,offT:220,
    src:(i,j)=>{const dx=i-C,dy=j-CY,d=Math.hypot(dx,dy)||1;const s=Math.max(0,1-Math.abs(d-Rr)/1.3);return {s:s*(.8+.2*(-dy/d)),a:(Math.atan2(dy,dx)+Math.PI)*Rr/2}},
    vel:(i,j)=>{const dx=i-C,dy=j-CY,d=Math.hypot(dx,dy)||1;const out=.75*Math.exp(-Math.max(0,d-Rr)/2.5);return [dx/d*out,dy/d*out-.8]}})})});

/* ---------- wiring: each window keeps its own scene ---------- */
const LOOPS=[];
const DEF={poster:'ember',pixelsea:'dusk',pixellake:'night'};
// a scene is only built when its window is first shown, and only drawn while it is on screen
const VIS=new IntersectionObserver(es=>es.forEach(e=>{const w=e.target;w._vis=e.isIntersecting;if(e.isIntersecting&&w._start&&!w._started)w._start()}));
document.querySelectorAll('canvas.bg[data-fx]').forEach(c=>{const ent={c,win:c.closest('.win'),api:null,bad:0};LOOPS.push(ent);ent.win._api=null;
  ent.win._start=()=>{ent.win._started=true;const api={win:ent.win};photoScene(c,DEF[c.dataset.fx]||c.dataset.fx,api).then(()=>{ent.api=api;ent.win._api=api;ent.bad=0;c.classList.add('ready')})
    // could not be built (window still hidden, image not decoded, out of memory): try again shortly
    .catch(e=>{ent.tries=(ent.tries||0)+1;setTimeout(()=>{ent.win._started=false;if(ent.win._vis)ent.win._start()},Math.min(5000,250*ent.tries))})};VIS.observe(ent.win)});
// window.NU_FPS caps the frame rate (the app uses 30, like anime's limited frame rate; halves the CPU)
let lastT=0,accT=0,lastF=performance.now();
// the next frame is booked first and every scene is guarded, so one error can never stop the animation for good
function frame(t){requestAnimationFrame(frame);lastF=performance.now();try{tick(t)}catch(e){}}
function tick(t){let dt=t-(lastT||t);lastT=t;if(window.NU_FPS){accT+=dt;if(accT<1000/window.NU_FPS-3)return;dt=accT;accT=0}dt=Math.min(50,dt);const asleep=w=>w.classList.contains('tray')||w._vis===false;
  // a window in the tray (or scrolled away) draws nothing at all, so it costs no CPU
  LOOPS.forEach(e=>{if(!e.api||asleep(e.win))return;
    try{e.api.step(dt);e.bad=0}catch(err){e.c.getContext('2d').restore();if(++e.bad>30){e.bad=0;e.api=null;e.win._started=false;e.win._start()}}});
  FIRES.forEach(F=>{if(asleep(F.win)||F.win.classList.contains('noanim'))return;const off=F.win.classList.contains('off');if(F.keep&&off)return;try{F.sim.step(dt,F.on()&&!(off&&!F.keep),F.wind)}catch(err){}})}
// asked by the app a few seconds after the window is shown: 'ok', or what is wrong (the app then reloads the page)
window.nuHealth=()=>{const e=LOOPS.find(e=>e.win._vis);if(performance.now()-lastF>2000)return 'loop';return e&&!e.api?'scene':'ok'};
requestAnimationFrame(frame);
