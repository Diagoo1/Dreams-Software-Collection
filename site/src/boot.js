// Runs the page: one scroll, swipe or key is one whole scene. The picture behind the words comes from main.js (3D) or,
// where the graphics are too slow for that, from a film of the same scenes. If neither works, a plain page with pictures is shown.
const D=window.DATA,q=new URLSearchParams(location.search),root=document.documentElement,$=s=>document.querySelector(s),$$=s=>[...document.querySelectorAll(s)];
// nothing big moves before the visitor scrolls, so the scenes move everywhere; a device that asks for less motion gets a button to stop them
let off=false;try{off=localStorage.motion==='0'}catch(e){}
const less=matchMedia('(prefers-reduced-motion: reduce)').matches,still=less&&off,{K,INTRO,B,E}=require('./times.json'),N=B.length-1;
const beats=$$('.beat'),dots=$$('.seg a'),now=$('#now'),playB=$('#play');
let view=null,at=0,shown=0,run=null,next=0,busy=false;
root.classList.toggle('less',less);root.classList.toggle('still',still);$('#motion').addEventListener('click',()=>{try{localStorage.motion=still?'1':'0'}catch(e){}location.reload()});
beats.forEach((b,n)=>{if(n)for(const h of b.querySelectorAll('h1,h2')){const w=h.textContent.split(' ');h.textContent='';w.forEach((x,i)=>{const s=document.createElement('span');s.textContent=x;s.style.setProperty('--i',i);h.append(s,i<w.length-1?' ':'')})}});

/* ---------- scenes ---------- */
const words=i=>{if(i===shown)return;beats[shown]?.classList.remove('live');beats[shown=i]?.classList.add('live')};
const mark=()=>{now&&dots.forEach((d,i)=>i===at?d.setAttribute('aria-current','true'):d.removeAttribute('aria-current'));dots.forEach((d,i)=>d.classList.toggle('done',i<at));now.textContent=dots[at].textContent;root.classList.toggle('begun',at>0)};
function tick(){if(!run)return;const t=view.time(),{to,fwd}=run;
 if(fwd?t>=B[at]-.12:t<=E[at]+.45){words(at);if(next&&(fwd?t>=B[at]+.12:true)){const n=next;next=0;run=null;return go(at+n)}}
 if(fwd?t>=to-.004:t<=to+.004){words(at);run=null;rest();return}requestAnimationFrame(tick)}
// the play button: the scenes follow one another by themselves until the last one, or until the visitor takes over
let auto=false,timer=0;const playLabel=playB.getAttribute('aria-label'),rest=()=>{clearTimeout(timer);if(!auto)return;if(at===N)return setAuto(false);timer=setTimeout(()=>{if(auto&&!document.hidden)go(at+1);else if(auto)rest()},2600)},setAuto=v=>{auto=v;clearTimeout(timer);root.classList.toggle('auto',v);playB.setAttribute('aria-label',v?playB.dataset.pause:playLabel);if(v)go(at===N?0:at+1)};
playB.addEventListener('click',()=>setAuto(!auto));const mine=()=>{if(auto)setAuto(false)};
function play(fwd){const had=run,late=fwd&&at&&E[at-1]-view.time()>.3;run={to:E[at],fwd};view.play(run.to,late?2.2:1);if(!had)requestAnimationFrame(tick)}
function go(i){clearTimeout(timer);i=Math.max(0,Math.min(N,i));if(busy||i===at)return;
 if(!view){at=i;mark();words(i);rest();return} // the picture is still on its way: the words do not wait for it
 if(run&&(run.fwd?view.time()<B[at]+.12:view.time()>E[at]+.45)&&Math.abs(i-at)===1){next=i-at;view.hurry();return} // still on its way: finish quicker, then go on
 const from=at,fwd=i>at;at=i;next=0;mark();words(-1);
 if(Math.abs(i-from)>1||still||(!fwd&&view.film)){busy=true;run=null;root.classList.add('jump');setTimeout(async()=>{const whole=!still&&i&&(fwd||Math.abs(i-from)>1);await view.set(whole?B[i]-.3:E[i]);root.classList.remove('jump');busy=false;if(whole)play(true);else{words(i);rest()}},still?0:230)}
 else play(fwd)}

/* ---------- wheel, finger, keys ---------- */
let lastWheel=0,lastSize=0,sum=0;const flatNow=()=>root.classList.contains('flat');
addEventListener('wheel',e=>{if(flatNow()||e.ctrlKey)return;e.preventDefault();const now=performance.now(),gap=now-lastWheel,size=Math.abs(e.deltaY)*(e.deltaMode?30:1);
 // a touch pad keeps sending after the fingers have left: only a pause or a new push counts as another scroll
 const notch=e.wheelDeltaY&&e.wheelDeltaY%120===0&&size>=60,fresh=gap>160||(notch?gap>45&&!run:size>lastSize*1.6&&size>12&&!run);lastWheel=now;lastSize=size;if(gap>160)sum=0;
 if(sum===null&&!fresh)return;if(fresh&&sum===null)sum=0;sum+=e.deltaY*(e.deltaMode?30:1);if(Math.abs(sum)>=12){const d=Math.sign(sum);sum=null;mine();go(at+d)}},{passive:false});
let y0=null,x0=0;addEventListener('touchstart',e=>{y0=e.touches.length===1?e.touches[0].clientY:null;x0=e.touches[0].clientX},{passive:true});
addEventListener('touchmove',e=>{if(flatNow()||e.touches.length>1)return;e.preventDefault();if(y0===null)return;const d=y0-e.touches[0].clientY;if(Math.abs(d)>26&&Math.abs(d)>Math.abs(x0-e.touches[0].clientX)){y0=null;mine();go(at+Math.sign(d))}},{passive:false});
addEventListener('keydown',e=>{if(flatNow()||e.ctrlKey||e.altKey||e.metaKey||(e.key===' '&&e.target.closest('a,button')))return;if(e.key===' '){e.preventDefault();if(!e.repeat)setAuto(!auto);return}const i={ArrowDown:at+1,PageDown:at+1,ArrowUp:at-1,PageUp:at-1,Home:0,End:N}[e.key];if(i===undefined)return;e.preventDefault();if(!e.repeat){mine();go(i)}});
dots.forEach((a,i)=>a.addEventListener('click',e=>{e.preventDefault();mine();go(i)}));
$('.logo').addEventListener('click',e=>{e.preventDefault();mine();flatNow()?scrollTo(0,0):go(0)});

/* ---------- the picture ---------- */
const on=v=>{view=v;root.classList.add('on');mark();if(run?.fwd){run=null;play(true)}else{run=null;words(at);if(at)v.set(E[at])}};
// a film of the scenes: INTRO seconds of the screen waking up, then K seconds for each step of the timeline
function film(t=0){if(flatNow())return;root.classList.add('film');root.classList.remove('on');const v=$('#v');let end=null,wide;const pick=()=>{const w=innerWidth/innerHeight>1.05;if(w===wide)return;const p=wide===undefined?null:v.currentTime;wide=w;v.src=D.films[w?0:1];if(p!==null){v.currentTime=p;end=null;wake()}};
 const time=()=>Math.max(0,(v.currentTime-INTRO)/K),stop=()=>{if(end===null)return;if(v.currentTime>=end-.02){v.pause();end=null}else(v.requestVideoFrameCallback?.bind(v)||requestAnimationFrame)(stop)};
 // some browsers (iPhone, data saving) load nothing until the film is played, and some of them play only after a touch
 let hand=0,asked=false;
 const touch=()=>{if(asked)return;asked=true;const on=['touchend','click','keydown'],ask=()=>v.play().then(()=>{for(const k of on)removeEventListener(k,ask);if(end===null&&view)v.pause()},()=>{});for(const k of on)addEventListener(k,ask)},wake=()=>v.play().then(()=>{if(end===null&&view)v.pause()},e=>{if(e.name!=='AbortError')touch()});
 // a phone that saves its battery may refuse to play: then the film is moved on by hand, until a touch allows it to play
 const byHand=()=>{const me=++hand;let p=v.currentTime,l=performance.now();(function f(){if(me!==hand||end===null||!v.paused)return;const n=performance.now();p+=Math.min(100,n-l)/1e3*v.playbackRate;l=n;if(p>=end){v.currentTime=end;end=null;return}if(!v.seeking)v.currentTime=p;requestAnimationFrame(f)})();touch()};
 const upTo=x=>{const idle=end===null;end=x;v.play().catch(()=>{if(end===x)byHand()});if(idle)stop()};
 const me={film:true,time:()=>end===null&&run?run.to:time(),play(to,rate){v.playbackRate=rate;upTo(INTRO+to*K)},hurry(){v.playbackRate=2},set:x=>new Promise(r=>{v.pause();end=null;v.playbackRate=1;const done=()=>{v.removeEventListener('seeked',done);clearTimeout(late);r()},late=setTimeout(done,2500);v.addEventListener('seeked',done);v.currentTime=INTRO+x*K+.001})};
 v.muted=true;v.onerror=()=>flat();v.addEventListener('loadeddata',async()=>{if(t||at||still)await me.set(run&&view?view.time():E[at]);else{v.pause();v.currentTime=0}on(me);if(!t&&!at&&!still)upTo(INTRO)},{once:true});addEventListener('resize',pick);pick();wake()}
function flat(){if(flatNow())return;view=null;root.classList.remove('on','film','jump');root.classList.add('flat');const {map}=D;
 const crop=(n,w)=>{const c=0,m={a:map[n].a,u:[map[n].u[0]+c,map[n].u[1]+c,map[n].u[2]-2*c,map[n].u[3]-2*c]},k=w/m.u[2],W=2048*k,d=document.createElement('div');d.style.cssText=`width:${w}px;height:${m.u[3]*k}px;border-radius:${12}px;background:url(${D[m.a]}) ${-m.u[0]*k}px ${-m.u[1]*k}px/${W}px ${W}px;margin:auto`;return d};
 const w=Math.min(innerWidth-40,640);['look3','','look0','order','','win_clean','','changes','win_history','','win_dns','look2',''].forEach((n,i)=>{if(map[n])beats[i].append(crop(n,Math.min(w,{order:380,changes:420}[n]||640)))})}
// without a graphics card the browser draws 3D on the processor; the oldest Intel ones are hardly better
function weakGraphics(){try{if(sessionStorage.film)return true}catch(e){}const c=document.createElement('canvas'),g=c.getContext('webgl2',{failIfMajorPerformanceCaveat:true});if(!g)return true;
 const x=g.getExtension('WEBGL_debug_renderer_info'),n=String(g.getParameter(x?x.UNMASKED_RENDERER_WEBGL:g.RENDERER));g.getExtension('WEBGL_lose_context')?.loseContext();
 return/swiftshader|llvmpipe|softpipe|basic render|software|\bwarp\b/i.test(n)||/intel.*\b(gma|hd graphics(?! ?\d| family)|hd graphics (family|[2-5]\d{3})\b)/i.test(n)}
let gave=false;const slow=t=>{if(gave)return;gave=true;try{sessionStorage.film=1}catch(e){}film(t)};
if(q.has('flat'))flat();else if(q.has('film')||(!q.has('3d')&&weakGraphics()))film();
else import(new URL(D.app,document.baseURI).href).then(m=>m.start({still,less,slow:q.has('3d')?()=>{}:slow,failed:()=>slow(0)})).then(v=>{if(v&&!gave)on(v)},e=>{console.error(e);slow(0)});
// ?info shows in a corner what this device got, for a photo of the screen
if(q.has('info')){const d=document.createElement('pre'),v=$('#v');d.style.cssText='position:fixed;z-index:9;left:8px;top:84px;max-width:94vw;white-space:pre-wrap;direction:ltr;text-align:left;font:13px/1.5 monospace;color:#fff;background:#000c;padding:8px 12px;border-radius:8px;pointer-events:none';document.body.append(d);
 const c=document.createElement('canvas').getContext('webgl2'),x=c?.getExtension('WEBGL_debug_renderer_info'),gpu=c?c.getParameter(x?x.UNMASKED_RENDERER_WEBGL:c.RENDERER):'no webgl2';c?.getExtension('WEBGL_lose_context')?.loseContext();
 setInterval(()=>{const s=window.TM?.st;d.textContent=`${flatNow()?'plain page':view?view.film?'film':'3D':'no picture yet'} | scene ${at+1}/${N+1}\nless motion ${less}, stopped ${still}\n${gpu}\ncost ${s?.cost?.toFixed(1)} fps ${s?.fps?.toFixed(0)} scale ${s?.scale?.toFixed(2)}\nfilm ready ${v.readyState} at ${v.currentTime.toFixed(1)} ${v.error?.message||''}\n${navigator.userAgent}`},400)}
if(q.has('test'))window.GO={go,at:()=>at,shown:()=>shown,view:()=>view,busy:()=>busy||!!run};
