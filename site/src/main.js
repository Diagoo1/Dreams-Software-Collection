// The 3D scenes. boot.js says when to play which part of the timeline. Pictures are pieces of the real program; see pieces.js.
import {Scene,PerspectiveCamera,WebGLRenderer,ShaderMaterial,BufferGeometry,BufferAttribute,InstancedBufferGeometry,InstancedBufferAttribute,Mesh,Group,Texture,CanvasTexture,Color,Vector3,LinearFilter,LinearMipmapLinearFilter,LinearSRGBColorSpace,ColorManagement,DoubleSide,CustomBlending,OneFactor,OneMinusSrcAlphaFactor} from 'three';
import gsap from 'gsap';
import {few,sea} from './tiles.js';
import {K} from './times.json';
ColorManagement.enabled=false;
const D=window.DATA,{map,pos}=D,rtl=D.l==='ar',dir=rtl?-1:1,q=new URLSearchParams(location.search),root=document.documentElement;
const $=s=>document.querySelector(s),$$=s=>[...document.querySelectorAll(s)];
const clamp=(x,a,b)=>Math.max(a,Math.min(b,x));
export function start({slow,failed,still,less}){
const renderer=new WebGLRenderer({canvas:$('#c'),alpha:false,antialias:true,stencil:false,powerPreference:'high-performance'});let started,over=false;const begun=new Promise(r=>{started=r});
const giveUp=()=>{if(over)return;over=true;renderer.setAnimationLoop(null);const t=tl?tl.time():0;slow(t);setTimeout(()=>{renderer.dispose();renderer.forceContextLoss()},900)};
const weak=q.has('weak')||(navigator.deviceMemory||8)<=3||(navigator.hardwareConcurrency||8)<=4;
renderer.outputColorSpace=LinearSRGBColorSpace;renderer.setClearColor(0,0);
const phone=matchMedia('(pointer:coarse)').matches&&Math.min(window.screen.width,window.screen.height)<600;
const scene=new Scene,cam=new PerspectiveCamera(30,1,1,400);
const st={dirty:true,idle:!weak&&!less,scale:1,min:phone?.5:.6,base:1,time:0};
// the light of the room: two colours that every surface shares
const TA={value:new Color('#5cc4f5')},TB={value:new Color('#6f7fe8')};
const own={blending:CustomBlending,blendSrc:OneFactor,blendDst:OneMinusSrcAlphaFactor};

/* ---------- pictures ---------- */
const tex={};let waiting=4;
for(const k of ['A','B','C','D']){const i=new Image;i.onerror=failed;i.onload=()=>{let src=i;if((navigator.deviceMemory||8)<=2){src=document.createElement('canvas');src.width=src.height=1024;src.getContext('2d').drawImage(i,0,0,1024,1024)}
 const t=tex[k];t.image=src;t.needsUpdate=true;if(!--waiting)try{ready()}catch(e){console.error(e);failed()}};
 const t=tex[k]=new Texture;t.flipY=false;t.premultiplyAlpha=k==='D';t.minFilter=LinearMipmapLinearFilter;t.magFilter=LinearFilter;t.anisotropy=weak?2:Math.min(8,renderer.capabilities.getMaxAnisotropy());i.src=D[k]}
const mesh=(g,m,p)=>{const o=new Mesh(g,m);o.frustumCulled=false;if(p)p.add(o);return o};
const geo=(o,ix)=>{const g=new BufferGeometry;for(const k in o)g.setAttribute(k,new BufferAttribute(new Float32Array(o[k][0]),o[k][1]));if(ix)g.setIndex(ix);return g};
const rim=(w,h,r,n=8)=>{const o=[];for(let c=0;c<4;c++){const x=(c===0||c===3?1:-1)*(w/2-r),y=(c<2?1:-1)*(h/2-r);for(let i=0;i<n;i++){const t=(c+i/(n-1))*Math.PI/2;o.push([x,y,Math.cos(t),Math.sin(t)])}}return o};

/* ---------- a thin glassy plate with a picture on it ---------- */
const plateMat=k=>new ShaderMaterial({premultipliedAlpha:true,uniforms:{t:{value:tex[k]},o:{value:1},l:{value:1},ta:TA,tb:TB},
 vertexShader:'attribute float a;varying vec2 v;varying float s;varying vec3 e,m;void main(){v=uv;s=a;vec4 p=modelViewMatrix*vec4(position,1.);m=normalize(mat3(modelViewMatrix)*vec3(0.,0.,1.));e=p.xyz;gl_Position=projectionMatrix*p;}',
 fragmentShader:'uniform sampler2D t;uniform float o,l;uniform vec3 ta,tb;varying vec2 v;varying float s;varying vec3 e,m;void main(){vec3 c;if(s<.5){c=texture2D(t,v).rgb*l;vec3 r=reflect(normalize(e),m);float g=r.x*.9+r.y*1.1,h=smoothstep(.05,.35,g)*smoothstep(.75,.4,g);c+=h*.05*l;}else{float k=s-1.;c=mix(tb*.35,ta*1.15+.12,k*k);c*=.35+.65*l;}gl_FragColor=vec4(c,1.)*o;}'});
function plateGeo(u,w,h,r,d){const p=[],uv=[],a=[],ix=[],R=rim(w,h,r),N=R.length;const put=(x,y,z,e)=>{p.push(x,y,z);uv.push((u[0]+(x/w+.5)*u[2])/2048,(u[1]+(.5-y/h)*u[3])/2048);a.push(e);return a.length-1};
 const P=R.map(([x,y,c,s])=>[x+c*r,y+s*r]),c=put(0,0,0,0),f=P.map(([x,y])=>put(x,y,0,0));for(let i=0;i<N;i++)ix.push(c,f[i],f[(i+1)%N]);
 const A=P.map(([x,y])=>put(x,y,0,1+Math.max(0,Math.min(1,.5+.5*y/h+.5*x/w)))),B=P.map(([x,y])=>put(x,y,-d,1));for(let i=0;i<N;i++){const j=(i+1)%N;ix.push(A[i],B[i],A[j],A[j],B[i],B[j])}
 return geo({position:[p,3],uv:[uv,2],a:[a,1]},ix)}
const P={},stage=new Group,desk=new Group;scene.add(stage);
function piece(n,key,w,r,d,parent,crop){const u=crop||map[key].u,h=w*u[3]/u[2],o=mesh(plateGeo(u,w,h,r,d),plateMat(map[key].a),parent);o.matrixAutoUpdate=false;return P[n]={m:o,w,h,s:{x:0,y:0,z:0,rx:0,ry:0,rz:0,k:1,o:0,l:1}}}
const U=.01,home={},cards=['store','clean','tweaks','network','memory','disk','load','chip','board'];for(const n of ['base',...cards]){const[x,y,w,h]=pos[n];piece(n,n,w*U,(n==='base'?10:16)*U,.13,desk);home[n]={x:(x+w/2-590)*U,y:(410-y-h/2)*U}}
for(const n of ['clean','tweaks','history','dns'])piece('v_'+n,'win_'+n,12.6,.12,.2,stage);
piece('c_changes','changes',6.4,.18,.24,stage);
for(let i=0;i<4;i++)piece('w_'+i,'look'+i,12.8,.12,.2,stage);
const names=Object.keys(P);

/* ---------- the laptop ---------- */
const metal=new ShaderMaterial({side:DoubleSide,uniforms:{ta:TA,tb:TB,glow:{value:0}},
 vertexShader:'varying vec3 n,p;void main(){vec4 q=modelViewMatrix*vec4(position,1.);p=q.xyz;n=normalize(mat3(modelViewMatrix)*normal);gl_Position=projectionMatrix*q;}',
 fragmentShader:'uniform vec3 ta,tb;varying vec3 n,p;void main(){vec3 N=normalize(n),V=normalize(p);if(dot(N,V)>0.)N=-N;vec3 r=reflect(V,N);float top=smoothstep(.15,.95,r.y),strip=smoothstep(.5,.62,r.x*.55+r.y*.75)*smoothstep(.98,.8,r.x*.55+r.y*.75),f=pow(1.-max(0.,dot(N,-V)),3.);vec3 c=vec3(.04,.048,.06)+(vec3(.075,.088,.105)*top+vec3(.15,.17,.19)*strip)*(.35+.65*smoothstep(-9.,9.,p.x*.8+p.y));c+=ta*smoothstep(.35,1.,-r.x)*.38+tb*smoothstep(.35,1.,r.x)*.38+mix(ta,tb,.5+.5*N.x)*f*.3;gl_FragColor=vec4(c,1.);}'});
function slab(w,h,t,r,b){const p=[],nn=[],ix=[],K=5,R=rim(w,h,r,10),N=R.length;for(let k=0;k<K*2;k++){const top=k>=K,a=((top?k-K:k)/(K-1))*Math.PI/2+(top?0:-Math.PI/2),e=b*(1-Math.cos(a)),z=(top?t/2-b:-t/2+b)+Math.sin(a)*b;for(const[x,y,c,s]of R){p.push(x+c*(r-e),y+s*(r-e),z);nn.push(c*Math.cos(a),s*Math.cos(a),Math.sin(a))}}
 for(let k=0;k<K*2-1;k++)for(let i=0;i<N;i++){const j=(i+1)%N,A=k*N+i,B=k*N+j;ix.push(A,B,A+N,B,B+N,A+N)}
 for(const z of [-1,1]){const c=p.length/3;p.push(0,0,z*t/2);nn.push(0,0,z);const o=z<0?0:(K*2-1)*N;for(let i=0;i<N;i++)ix.push(c,o+i,o+(i+1)%N)}return geo({position:[p,3],normal:[nn,3]},ix)}
const lap=new Group,lid=new Group;scene.add(lap);
const body=mesh(slab(16.2,11,.46,.75,.12),metal,lap);body.rotation.x=-Math.PI/2;body.position.y=.23;
{ // keyboard, its light and the touch pad: one mesh
 const p=[],k=[],ix=[];const quad=(a,b,c,d,v)=>{const i=k.length;p.push(...a,...b,...c,...d);k.push(...v);ix.push(i,i+1,i+2,i,i+2,i+3)};
 const Y=.466;quad([-7.35,Y,-4.55],[7.35,Y,-4.55],[7.35,Y,.95],[-7.35,Y,.95],[2,2,2,2]);
 quad([-2.6,Y,1.5],[2.6,Y,1.5],[2.6,Y,4.9],[-2.6,Y,4.9],[3,3,3.4,3.4]);
 const key=(x,z,w,d)=>{const t=Y+.09,i=.07,a=x-w/2,b=x+w/2,c=z-d/2,e=z+d/2;const T=[[a+i,t,c+i],[b-i,t,c+i],[b-i,t,e-i],[a+i,t,e-i]],B=[[a,Y+.01,c],[b,Y+.01,c],[b,Y+.01,e],[a,Y+.01,e]];quad(...T,[0,0,.06,.06]);for(let n=0;n<4;n++){const m=(n+1)%4;quad(T[n],T[m],B[m],B[n],[.35,.35,1,1])}};
 for(let r=0;r<5;r++){const n=[14,14,13,12,14][r],w=14.4/n;for(let c=0;c<n;c++)key(-7.2+w*(c+.5),-4.1+r*.92,w-.13,.79)}
 [[-6.6,1.2],[-5.25,1.2],[-3.9,1.2],[0,6.2],[3.9,1.2],[5.25,1.2],[6.6,1.2]].forEach(([x,w])=>key(x,.5,w-.0,.79));
 var deck=mesh(geo({position:[p,3],k:[k,1]},ix),new ShaderMaterial({side:DoubleSide,uniforms:{ta:TA,glow:{value:0}},vertexShader:'attribute float k;varying float v;void main(){v=k;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',fragmentShader:'uniform vec3 ta;uniform float glow;varying float v;void main(){vec3 c=v>2.5?vec3(.085,.1,.118)+(v-3.)*.05:v>1.5?vec3(.012,.016,.02)+ta*.2*glow:mix(vec3(.05,.058,.068),ta*.42*glow+.02,v);gl_FragColor=vec4(c,1.);}'}),lap)}
lid.position.set(0,.5,-5.45);lap.add(lid);
{const s=mesh(slab(16.2,10.6,.24,.7,.09),metal,lid);s.position.set(0,5.3,0)}
const flatMat=(u,f)=>new ShaderMaterial({premultipliedAlpha:true,uniforms:u,vertexShader:'varying vec2 v;void main(){v=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',fragmentShader:f});
const rect=(w,h)=>geo({position:[[-w/2,-h/2,0,w/2,-h/2,0,w/2,h/2,0,-w/2,h/2,0],3],uv:[[0,0,1,0,1,1,0,1],2]},[0,1,2,0,2,3]);
const bez=mesh(plateGeo([0,0,1,1],15.9,10.3,.6,.01),flatMat({},'void main(){gl_FragColor=vec4(.012,.014,.018,1.);}'),lid);bez.position.set(0,5.3,.126);

const screenU={l:{value:0},ta:TA,tb:TB},screen=mesh(rect(15.3,9.56),flatMat(screenU,`uniform float l;varying vec2 v;float box(vec2 p,vec2 c,vec2 h,float r){vec2 q=abs(p-c)-h+r;return length(max(q,0.))+min(max(q.x,q.y),0.)-r;}
 void main(){vec2 p=vec2(v.x*1.6,v.y);vec3 c=mix(vec3(.03,.07,.15),vec3(.05,.26,.46),smoothstep(0.,1.2,v.y+v.x*.3));for(int i=0;i<5;i++){float f=float(i),y=.12+f*.15+.09*sin(p.x*2.3+f*1.2)+.04*sin(p.x*4.6-f);c=mix(c,mix(vec3(.05,.20,.42),vec3(.13,.55,.86),f*.24),smoothstep(.0,.32,y-v.y)*.30);}
 float a=fwidth(p.y);c=mix(c,vec3(.045,.06,.085),step(v.y,.062)*.86);for(int i=0;i<5;i++){float f=float(i),z=box(p,vec2(.8+(f-2.)*.052,.031),vec2(.015),.005);vec3 g=i==0?vec3(.36,.72,1.):i==1?vec3(1.,.78,.35):i==2?vec3(.95):i==3?vec3(.45,.85,.70):vec3(.70,.55,1.);c=mix(c,g,smoothstep(a,0.,z)*.9);}
 gl_FragColor=vec4(c*l,1.);}`),lid);screen.position.set(0,5.32,.14);
desk.position.set(0,5.58,.17);desk.scale.setScalar(1.05);lid.add(desk);
deck.renderOrder=-1;screen.renderOrder=1;bez.renderOrder=2;for(const o of [body,lid.children[0]])o.renderOrder=3; // front to back
const lg=map.logo.u,badge=mesh(plateGeo([lg[0]+8,lg[1]+8,lg[2]-16,lg[3]-16],3.1,3.1,1.55,.05),plateMat('C'),lid);badge.position.set(0,5.3,-.15);badge.rotation.y=Math.PI;
/* ---------- light: all added on top, no real blur anywhere ---------- */
const add=(g,u,v,f,p=scene)=>{const m=mesh(g,new ShaderMaterial({...own,transparent:true,depthWrite:false,side:DoubleSide,uniforms:{ta:TA,tb:TB,...u},vertexShader:v,fragmentShader:f}),p);m.visible=false;return m};
const haloU={o:{value:0},s:{value:20},p:{value:new Vector3}};
const halo=add(rect(2,2),haloU,'uniform vec3 p;uniform float s;varying vec2 v;void main(){v=position.xy;vec4 q=viewMatrix*vec4(p,1.);q.xy+=position.xy*s;gl_Position=projectionMatrix*q;gl_Position.z=gl_Position.w*.99999;}','uniform vec3 ta,tb;uniform float o;varying vec2 v;void main(){float d=max(0.,1.-length(v));gl_FragColor=vec4(mix(tb,ta,d)*d*d*o,0.);}');halo.renderOrder=-2;
// dust in the air
const dustU={t:{value:0},s:{value:1}};{const N=weak?40:120,p=[],c=[],ix=[];let s=99;const rnd=()=>(s=(s*16807)%2147483647)/2147483647;for(let n=0;n<N;n++){const x=(rnd()-.5)*70,y=rnd()*34-10,z=rnd()*50-32,r=.03+rnd()*.07;for(const[a,b]of[[-1,-1],[1,-1],[1,1],[-1,1]]){p.push(x,y,z);c.push(a*r,b*r)}const b=n*4;ix.push(b,b+1,b+2,b,b+2,b+3)}
 var dust=add(geo({position:[p,3],c:[c,2]},ix),dustU,'attribute vec2 c;uniform float t;varying vec2 v;varying float k;void main(){vec3 p=position;p.y=mod(p.y+10.+t*.25,34.)-10.;p.x+=sin(t*.2+position.z)*.6;vec4 q=viewMatrix*vec4(p,1.);v=sign(c);k=.35+.65*fract(position.x*7.3);q.xy+=c;gl_Position=projectionMatrix*q;}','uniform vec3 ta;varying vec2 v;varying float k;void main(){float d=max(0.,1.-length(v));gl_FragColor=vec4((ta*.6+.3)*d*k*.6,0.);}');dust.visible=true}
const logoU={o:{value:0}},logoGlow=add(rect(11,9.4),logoU,'varying vec2 v;void main(){v=uv*2.-1.;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}','uniform vec3 ta;uniform float o;varying vec2 v;void main(){float d=max(0.,1.-length(v));gl_FragColor=vec4(ta*d*d*o,0.);}',lid);logoGlow.position.set(0,5.3,-.135);

/* ---------- the apps ---------- */
const IC=128/2048,cell=i=>[(i%16)*IC+.0006,(i/16|0)*IC+.0006,IC-.0012,IC-.0012],app=n=>{const i=D.icons.indexOf(n);if(i<0)throw Error('icon '+n);return cell(i)};
const FU={d:{value:tex.D},ta:TA,tb:TB};
// the icons every tile goes through, one after the other; a whole number is one of them, and in between it turns over
const seq=[['Firefox','PC'],['VLC','Router'],['Steam','Globe'],['Discord','Dns'],['Blender','Page'],['Code'],['OBS'],['Spotify']].map(q=>q.map(app));
const NF=seq.length,crowd=few(NF,FU),crowdM=mesh(crowd.g,crowd.m,scene),H=seq.map(()=>({x:0,y:0,z:0,rx:0,ry:0,rz:0,k:0,l:1,m:0,g:0}));
const ocean=sea(weak?17:27,weak?10:19,cell,D.count,FU,dir),seaM=mesh(ocean.g,ocean.m,scene);seaM.visible=false;
function tiles(t){let any=false;const A=crowd.a;H.forEach((h,i)=>{const q=seq[i],j=clamp(Math.floor(h.m),0,q.length-1),n=Math.min(j+1,q.length-1),f=clamp(h.m-j,0,1),e=f*f*(3-2*f),bob=Math.sin(t*.9+i*1.7);
  if(h.k>.002)any=true;A.iP.array.set([h.x,h.y+bob*.13,h.z,h.k*1.5*(1+.12*Math.sin(e*Math.PI))],i*4);A.iR.array.set([h.rx,h.ry+e*Math.PI*2*dir+Math.sin(t*.6+i)*.07,h.rz+bob*.012,h.l],i*4);A.iS.array.set(e>.5?q[n]:q[j],i*4);A.iT.array.set([.16,.72,.42,h.g*.8],i*4)});for(const k in A)A[k].needsUpdate=true;crowdM.visible=any}
// words on glass: the names of the folders and the sizes of an icon
const words=(text,h,wide_=6,start)=>{const cv=document.createElement('canvas'),c=cv.getContext('2d'),W=128*wide_;cv.width=W;cv.height=128;const tx=new CanvasTexture(cv),draw=()=>{c.clearRect(0,0,W,128);c.font='700 74px SP,Segoe UI,sans-serif';c.textAlign=start?'left':'center';c.textBaseline='middle';c.direction=/[\u0600-\u06ff]/.test(text)?'rtl':'ltr';c.fillStyle='#fff';if(start&&rtl)c.textAlign='right';c.fillText(text,start?(rtl?W-6:6):W/2,66);tx.needsUpdate=true;st.dirty=true};draw();document.fonts.load('700 74px SP','Aا').then(draw,()=>{});
 const o=mesh(rect(h*wide_,h),new ShaderMaterial({...own,transparent:true,depthWrite:false,uniforms:{m:{value:tx},o:{value:0}},vertexShader:'varying vec2 v;void main(){v=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',fragmentShader:'uniform sampler2D m;uniform float o;varying vec2 v;void main(){gl_FragColor=texture2D(m,v)*o;}'}),scene);o.renderOrder=6;o.visible=false;o.userData.write=s=>{text=s;draw()};return o};
const row=['Firefox','VLC','Steam','Discord','Blender'].map(n=>words(n,1.05,5,true)),nums=[1,2,3,4,5].map(n=>words(String(n),.95,2)),steps=(rtl?['جهازك','الراوتر','الإنترنت','DNS','المواقع']:['This PC','Router','Internet','DNS','Websites']).map(n=>words(n,.95,5)),names5=['Cloudflare','Google','OpenDNS','AdGuard','Quad9'].map(n=>words(n,.92,6,true)),much=words('3.1 GB',1.7,5);
const say=(o,s)=>{if(o.userData.s===s)return;o.userData.s=s;o.userData.write(s)};
// what is to be cleaned: small sheets that gather in a ring, and go
const ringU={ta:TA,tb:TB,r:{value:0},g:{value:0},t:{value:0},o:{value:0}};{const N=weak?260:620,g=new InstancedBufferGeometry;g.setIndex([0,1,2,0,2,3]);g.setAttribute('position',new BufferAttribute(new Float32Array([-1,-1,0,1,-1,0,1,1,0,-1,1,0]),3));const A=[],B=[];const h=n=>Math.abs(Math.sin(n)*43758.5)%1;for(let i=0;i<N;i++){A.push(h(i*1.7+.3),h(i*3.1+.7),h(i*5.3+.1),h(i*7.9+.9));B.push((h(i*2.3)-.5)*34,(h(i*4.1)-.5)*22,(h(i*6.7)-.5)*22,h(i*9.1))}
 g.setAttribute('A',new InstancedBufferAttribute(new Float32Array(A),4));g.setAttribute('B',new InstancedBufferAttribute(new Float32Array(B),4));g.instanceCount=N;
 var doneU={ta:TA,tb:TB,p:{value:0},o:{value:0}};var done=mesh(rect(12,12),new ShaderMaterial({...own,transparent:true,depthWrite:false,uniforms:doneU,vertexShader:'varying vec2 v;void main(){v=position.xy;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',fragmentShader:`uniform vec3 ta,tb;uniform float p,o;varying vec2 v;void main(){float l=length(v),a=atan(v.x*${dir}.,v.y)/6.28318;a=a<0.?a+1.:a;float e=abs(l-4.1)-.24,f=fwidth(l),r=smoothstep(f*.5,-f*.5,e),on=smoothstep(p+.002,p-.002,a)*step(.001,p);vec3 c=mix(tb,ta,.5+v.y*.12+v.x*.06);float glow=exp(-max(e,0.)*2.4)*.30*on;gl_FragColor=(vec4(mix(vec3(.14,.17,.22),c*(.9+.2*on),on),1.)*r*mix(.55,1.,on)+vec4(c*glow*(1.-r),0.))*o;}`}),scene);done.position.set(0,5.2,-.2);done.visible=false;var sheets=mesh(g,new ShaderMaterial({...own,transparent:true,depthWrite:false,side:DoubleSide,uniforms:ringU,vertexShader:`attribute vec4 A,B;uniform float r,g,t;varying vec2 v;varying vec4 k;void main(){float e=clamp(r*1.7-A.y*.7,0.,1.);e=e*e*(3.-2.*e);float a=A.x*6.28318+t*.12+(1.-e)*3.,out_=clamp(g*1.5-(1.-A.x)*.5,0.,1.);out_=out_*out_;float R=4.55+(A.z-.5)*.95;R*=1.-out_*.98;a+=out_*2.6;
  vec3 p=mix(B.xyz,vec3(cos(a)*R,sin(a)*R,(A.w-.5)*.9),e);vec2 q=position.xy*vec2(.105,.135)*(.8+A.w*.7)*(1.-out_*.8);float w=a*1.0+B.w*6.+t*(.3+A.w*.5);q=mat2(cos(w),sin(w),-sin(w),cos(w))*q;float f=cos(t*(.4+A.z)+A.y*9.)*.75;p+=vec3(q.x*(.55+.45*abs(f)),q.y,q.x*f);v=position.xy;k=vec4(A.x,A.z,A.w,(1.-smoothstep(.75,1.,out_))*smoothstep(0.,.12,r));gl_Position=projectionMatrix*modelViewMatrix*vec4(p,1.);}`,
  fragmentShader:'uniform vec3 ta,tb;uniform float o;varying vec2 v;varying vec4 k;void main(){vec2 q=abs(v)-.72;float d=length(max(q,0.))+min(max(q.x,q.y),0.)-.28,f=fwidth(d),a=smoothstep(f*.5,-f*.5,d);vec3 c=mix(tb,ta,k.x)*(.45+.65*k.y)+k.z*.18;float line=step(.2,v.x*.5+.5)*step(v.x,.55)*(step(abs(v.y-.35),.09)+step(abs(v.y+.05),.09));c+=line*.16;a*=k.w*o*(.55+.45*k.z);gl_FragColor=vec4(c*a,a);}'}),scene);sheets.position.set(0,5.2,0);sheets.visible=false}
// a wall of switches, bent around the visitor; a wave turns them on
const wallU={s:{value:0},r:{value:0},o:{value:0},ta:TA,tb:TB};{const R=weak?5:8,N=weak?16:26,g=new InstancedBufferGeometry;g.setIndex([0,1,2,0,2,3]);g.setAttribute('position',new BufferAttribute(new Float32Array([-1,-1,0,1,-1,0,1,1,0,-1,1,0]),3));const A=[];for(let r=0;r<R;r++)for(let i=0;i<N;i++)A.push(i,r-(R-1)/2,Math.abs(Math.sin(i*91.7+r*47.3)*4375.5)%1,r%2?-1:1);
 g.setAttribute('A',new InstancedBufferAttribute(new Float32Array(A),4));g.instanceCount=R*N;
 var wall=add(g,wallU,`attribute vec4 A;uniform float s,r;varying vec2 p;varying float k,on;void main(){float N=${N}.,a=(fract((A.x+A.w*.25+A.y*.02)/N+.5)-.5)*6.2832*.66,R=24.;float h=A.z,e=clamp(r*2.2-h*1.1,0.,1.);e=1.-pow(1.-e,3.);p=position.xy*vec2(1.78,1.);vec3 q=vec3(p*.80,0.);on=clamp(s*1.6-(a*${dir}.+1.6)*.22-h*.35,0.,1.);on=on*on*(3.-2.*on);float w=(1.-e)*(3.+h*4.)+sin(on*3.14159)*.9;q.yz=mat2(cos(w),sin(w),-sin(w),cos(w))*q.yz;q.y+=A.y*2.25;q.z+=sin(on*3.14159)*1.6-(1.-e)*46.;q.y+=(1.-e)*(h-.5)*40.;float c=cos(a),d=sin(a);vec3 b=vec3(q.x*c+(R-q.z)*d,q.y,q.x*d-(R-q.z)*c+13.);b.y+=5.;k=e*smoothstep(2.0,1.2,abs(a));gl_Position=projectionMatrix*viewMatrix*vec4(b,1.);}`,
 `uniform vec3 ta,tb;uniform float o;varying vec2 p;varying float k,on;void main(){vec2 q=vec2(max(abs(p.x)-.80,0.),p.y);float e=length(q)-.92,f=fwidth(e),a=smoothstep(f*.5,-f*.5,e);float x=mix(-.80,.80,on)*${dir}.;float n=length(p-vec2(x,0.))-.60,b=smoothstep(f*.5,-f*.5,n);vec3 c=mix(vec3(.13,.145,.18),mix(tb,ta,clamp(p.x*.3+.5+p.y*.25,0.,1.))*.95,on);c+=(.10+.12*p.y)*smoothstep(-.10,-.02,e);c*=1.-.35*smoothstep(.22,0.,n)*(1.-b);c=mix(c,mix(vec3(.62,.66,.72),vec3(1.),on),b);a*=k*o;gl_FragColor=vec4(c*a,a);}`)}
// one large switch
const tog=new Group,togU={ta:TA,tb:TB,on:{value:0}};scene.add(tog);tog.visible=false;{const V_='varying vec3 n,p,q;void main(){q=position;vec4 e=modelViewMatrix*vec4(position,1.);p=e.xyz;n=normalize(mat3(modelViewMatrix)*normal);gl_Position=projectionMatrix*e;}',L_='vec3 N=normalize(n),V=normalize(p);if(dot(N,V)>0.)N=-N;vec3 r=reflect(V,N);float t=r.x*.5+r.y*.8,f=pow(1.-max(0.,dot(N,-V)),3.),df=dot(N,normalize(vec3(-.42,.62,.66)))*.5+.5;';
 mesh(slab(6.2,3.3,.8,1.64,.22),new ShaderMaterial({uniforms:togU,vertexShader:V_,fragmentShader:'uniform vec3 ta,tb;uniform float on;varying vec3 n,p,q;void main(){'+L_+'vec3 c=mix(vec3(.15,.17,.21),mix(tb,ta,clamp(.5+q.x*.13+q.y*.12,0.,1.)),on)*(.45+.65*df*df);c+=smoothstep(.45,.7,t)*smoothstep(1.02,.75,t)*.12+mix(tb,ta,.5+.5*N.x)*f*.55;gl_FragColor=vec4(c,1.);}'}),tog);
 var knob=mesh(slab(2.42,2.42,.62,1.2,.2),new ShaderMaterial({uniforms:togU,vertexShader:V_,fragmentShader:'uniform vec3 ta,tb;uniform float on;varying vec3 n,p,q;void main(){'+L_+'vec3 c=mix(vec3(.66,.70,.76),vec3(.97),on)*(.55+.5*df*df)+f*ta*.4+smoothstep(.45,.7,t)*smoothstep(1.02,.75,t)*.08;gl_FragColor=vec4(c,1.);}'}),tog)}
// the way of the connection, and bars that race
const pathU={ta:TA,p:{value:0},o:{value:0},t:{value:0}},path=mesh(rect(2,2),new ShaderMaterial({...own,transparent:true,depthWrite:false,uniforms:pathU,vertexShader:'varying vec2 v;void main(){v=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',fragmentShader:`uniform vec3 ta;uniform float p,o,t;varying vec2 v;void main(){float x=${dir}.>0.?v.x:1.-v.x,y=abs(v.y-.5)*2.,l=smoothstep(.16,.08,y),on=smoothstep(p+.004,p-.004,x);vec3 g=vec3(.18,.84,.50);float d=length(vec2((x-p)*34.,y*1.1)),run=smoothstep(.06,0.,abs(fract(x*4.-t*.7)-.5))*step(.999,p);vec3 c=mix(vec3(.16,.19,.25),g*(.75+run*.7),on)*l;float a=l*mix(.75,1.,on);float glow=exp(-d*2.2)*step(.002,p)*step(p,.998)+on*exp(-y*3.4)*.22;gl_FragColor=vec4(c+g*glow,a)*o;}`}),scene);path.visible=false;path.renderOrder=-1;
const speeds=[1,.82,.7,.58,.44],bars=speeds.map((s,i)=>{const U={ta:TA,tb:TB,w:{value:0},o:{value:0},b:{value:i?0:1}},m=mesh(rect(9,.62),new ShaderMaterial({...own,transparent:true,depthWrite:false,uniforms:U,vertexShader:'varying vec2 v;void main(){v=position.xy;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',fragmentShader:`uniform vec3 ta,tb;uniform float w,o,b;varying vec2 v;float cap(vec2 p,float h,float r){p.x-=clamp(p.x,-h,h);return length(p)-r;}void main(){vec2 p=v;p.x*=${dir}.;float e=cap(p,4.22,.24),f=fwidth(e),bg=smoothstep(f*.5,-f*.5,e);float L=8.44*w;float z=cap(p-vec2(-4.22+L*.5,0.),L*.5,.24),on=smoothstep(f*.5,-f*.5,z)*step(.001,w);vec3 c=mix(mix(tb,ta,(p.x+4.2)/8.4)*.75,mix(vec3(.13,.62,.40),vec3(.36,.95,.60),(p.x+4.2)/8.4),b);c+=.12*smoothstep(-.1,.24,p.y);float glow=exp(-max(z,0.)*9.)*(1.-on)*.25*step(.001,w);gl_FragColor=(vec4(mix(vec3(.12,.14,.18)*bg,c,on),max(bg*.85,on))+vec4(c*glow,0.))*o;}`}),scene);m.visible=false;m.renderOrder=5;return m});
// a USB stick
const usb=new Group;scene.add(usb);usb.visible=false;{mesh(slab(5.2,10.4,1.5,1.1,.3),new ShaderMaterial({uniforms:{ta:TA,tb:TB},vertexShader:metal.vertexShader,fragmentShader:metal.fragmentShader.replace('vec3(.04,.048,.06)','vec3(.085,.105,.19)')}),usb);const c=mesh(slab(3.5,3.0,.95,.16,.06),new ShaderMaterial({uniforms:{ta:TA,tb:TB},vertexShader:metal.vertexShader,fragmentShader:metal.fragmentShader.replace('vec3(.04,.048,.06)','vec3(.30,.33,.37)')}),usb);c.position.y=6.5;for(const x of[-.75,.75]){const q=mesh(slab(.72,.72,.98,.08,.02),flatMat({},'void main(){gl_FragColor=vec4(.02,.025,.03,1.);}'),usb);q.position.set(x,6.9,0)}
 const m=mesh(plateGeo([lg[0]+8,lg[1]+8,lg[2]-16,lg[3]-16],2.9,2.9,1.45,.05),plateMat('C'),usb);m.position.set(0,-1.2,.80)}

/* ---------- direction ---------- */
const C={x:0,y:0,z:0,tx:0,ty:0,tz:0,sx:0,sy:0,p:1},L={open:1,y:0,ry:0,on:1,rx:0},I={open:0,on:0},F0={halo:.5,hs:21,hy:5,look:0,logo:.25,rise:0,wave:0,num:0,usb:0,ring:0,gone:0,dn:0,gb:0,wall:0,ws:0,tog:0,on:0,path:0,po:0,bars:0,bw:0,fan:0,fs:0,flow:0},F={...F0},LEN=20.92;
// the light of the room in every scene
const tints=[['#5cc4f5','#6f7fe8'],['#5ccbea','#5f7df0'],['#5cc0ff','#7a78f5'],['#66c4ff','#6f7bf5'],['#8ea6ff','#5b6ce0'],['#58dfd0','#3f9be6'],['#b3a4ff','#6f7bf5'],['#8fb4ff','#6c74ea'],['#6cc8ff','#7f78f0'],['#5fe0b0','#2fa6cf'],['#5fdcc4','#35a0dc'],['#7cc4ff','#8a7cf5'],['#5cc4f5','#5f7df0']].map(t=>t.map(c=>new Color(c)));
let wide=true,tl,size=[1,1],far=1;
const spread=n=>{let h=7;for(const c of n)h=(h*31+c.charCodeAt(0))%997;return h/997};
const lift={base:.5,store:3.0,clean:3.6,tweaks:4.2,network:4.8,memory:2.2,disk:2.7,load:3.2,chip:1.5,board:2.0};
const inScreen=n=>({x:home[n].x,y:home[n].y,z:n==='base'?0:.05,rx:0,ry:0,rz:0,k:1,o:1});
const shots=()=>{const side=wide?.215*dir:0,up=wide?0:-.17,A={tz:0,p:1};return[
 {x:0,y:8.4,z:wide?37:38,tx:0,ty:5.0,sx:0,sy:wide?.155:.09},
 {x:-15*dir,y:11.5,z:27,tx:.6*dir,ty:5.8,sx:side*1.02,sy:up},
 {x:7*dir,y:wide?14.5:17,z:27,tx:-1.5*dir,ty:-.5,tz:-3,sx:side*.7,sy:wide?.05:-.04,p:.7},
 {x:-6*dir,y:7.5,z:31,tx:0,ty:5,sx:side,sy:up},
 {x:6*dir,y:6.5,z:30,tx:0,ty:5.4,sx:-side,sy:up},
 {x:-4*dir,y:6,z:29,tx:0,ty:5.2,sx:side,sy:up},
 {x:-5*dir,y:5.6,z:29,tx:0,ty:5,sx:side,sy:up},
 {x:-7*dir,y:6.5,z:28,tx:0,ty:5,sx:side,sy:up},
 {x:7*dir,y:6.5,z:29,tx:0,ty:5,sx:-side,sy:up},
 {x:0,y:8.5,z:31,tx:0,ty:4.8,sx:0,sy:wide?.08:.03},
 {x:-6*dir,y:6.5,z:29,tx:0,ty:5,sx:side,sy:up},
 {x:0,y:5.4,z:31,tx:0,ty:5,sx:0,sy:wide?.10:.02},
 {x:0,y:15,z:wide?52:49,tx:0,ty:4.6,sx:0,sy:wide?-.215:-.255}].map(o=>({...A,...o}))};
const trio=[{x:-9.6,y:7.4,z:3.2,rz:.10,k:1.0,ry:.34},{x:10.0,y:8.6,z:1.6,rz:-.09,k:.92,ry:-.36},{x:8.8,y:2.6,z:5.0,rz:-.05,k:.84,ry:-.30},{x:-8.8,y:2.4,z:5.4,rz:-.08,k:.72,ry:.30},{x:-13.6,y:4.6,z:-1,rz:.06,k:.80,ry:.38},{x:13.8,y:5.2,z:-1,rz:.08,k:.78,ry:-.40},{x:-12.4,y:10.6,z:-3,rz:-.06,k:.70,ry:.36},{x:13.0,y:11.4,z:-3,rz:.05,k:.66,ry:-.36}],trioTall=[{x:-4.3,y:11.2,z:2.6,rz:.08,k:.66,ry:.25},{x:4.2,y:12.6,z:.8,rz:-.08,k:.60,ry:-.28},{x:4.6,y:2.0,z:6,rz:-.05,k:.56,ry:-.25},{x:-4.6,y:1.6,z:6,rz:.06,k:.52,ry:.25},{x:-.6,y:13.6,z:-1,rz:-.04,k:.48,ry:.1},{x:0,y:-8,z:0,rz:0,k:0,ry:0},{x:0,y:-8,z:0,rz:0,k:0,ry:0},{x:0,y:-8,z:0,rz:0,k:0,ry:0}];
const hero=()=>wide?trio:trioTall;
function build(){const at=tl?.time()||0;tl?.kill();
 const S=shots();Object.assign(C,S[0]);Object.assign(L,{open:1,y:0,ry:0,on:1,rx:0});Object.assign(F,F0);
 for(const n of names)Object.assign(P[n].s,home[n]?inScreen(n):{x:0,y:-4,z:-10,rx:.8,ry:0,rz:0,k:.6,o:0,l:1});
 H.forEach((h,i)=>{Object.assign(h,{x:0,y:5,z:0,rx:0,ry:0,rz:0,k:0,l:1,m:0,g:0});const q=hero()[i];Object.assign(h,q,{x:q.x*dir,ry:q.ry*dir,rz:q.rz*dir})});
 tl=gsap.timeline({defaults:{ease:'power2.inOut',lazy:false},onUpdate(){st.dirty=true}});
 let X=0; // some scenes show several things one after the other: everything after them moves on by X
 const to=(o,v,t,d,e)=>tl.to(o,{...v,duration:d,...(e?{ease:e}:{})},t+X),set=(o,v,t)=>tl.set(o,v,t+X),cam_=(i,t,d)=>to(C,S[i],t,d),room=(v,t,d=.45)=>to(F,{look:v},t,d,'none');
 const away=(o,t,d=.34)=>to(o,{y:18,z:10,rx:-.7,o:0},t,d,'power2.in'),show=(o,v,t,d=.52)=>{set(o,{x:3*dir,y:3,z:-42,rx:0,ry:-.3*dir,rz:0,k:1,o:0,l:1},t);to(o,{o:1},t+.04,.14,'none');to(o,v,t+.02,d,'power3.out')};
 // 0 -> 1 the window leaves the screen in layers, and the apps fly on
 cam_(1,.05,.82);room(1,.1);to(F,{hs:26,halo:.6},.1,.6);to(L,{ry:.10*dir},.05,.8);
 H.forEach((h,i)=>to(h,{x:h.x*1.9,y:h.y+4,z:18,k:0,ry:h.ry+1.6*dir},.03+i*.02,.42,'power2.in'));
 for(const n in home){const s=P[n].s;to(s,{z:lift[n],x:home[n].x*1.07,y:home[n].y*1.08},.22+lift[n]*.03,.52,n==='base'?undefined:'back.out(1.3)')}
 // 1 -> 2 the layers fly past, the laptop goes, hundreds of apps rise; then one wave installs them
 cam_(2,1.04,.86);room(2,1.1);for(const n in home){const s=P[n].s,a=spread(n)*6.283;to(s,{z:22+spread(n)*12,x:home[n].x*1.6+Math.cos(a)*6,y:home[n].y*1.5+Math.sin(a)*5,rx:Math.sin(a)*.9,ry:Math.cos(a)*.9},1.02+spread(n)*.12,.44,'power2.in');to(s,{o:0},1.24+spread(n)*.10,.14,'none')}
 to(L,{y:-26,rx:.25},1.16,.46,'power2.in');to(F,{rise:1},1.22,.78,'none');to(F,{hs:34,halo:.5,hy:2},1.2,.6);
 to(F,{wave:1},1.98,.9,'none');X+=.9;
 // 2 -> 3 five of them stand in a row with their numbers; the fourth goes to the top
 to(F,{rise:0},2.02,.44,'none');cam_(3,2.06,.8);room(3,2.1);to(F,{hs:24,halo:.6,hy:5},2.1,.5);
 const rank=j=>({x:(wide?-1.6+j*.5:-2.6+j*.2)*dir,y:(wide?9.9:10.8)-j*(wide?2.42:2.75),z:1.6-j*.3,ry:.22*dir,k:wide?.70:.84});
 for(let i=0;i<5;i++){set(H[i],{x:-14*dir,y:rank(i).y-6,z:9,rx:.7,ry:-2*dir,rz:0,k:0,m:0,l:1,g:0},2.2);to(H[i],rank(i),2.26+i*.06,.42,'power3.out');to(H[i],{rx:0},2.26+i*.06,.42)}for(let i=5;i<8;i++)set(H[i],{k:0},2.2);to(F,{num:1},2.5,.3,'none');
 to(H[3],{z:5.2,k:wide?.86:.8,x:rank(1).x-1.1*dir},3.02,.2,'power2.out');to(H[3],{y:rank(0).y},3.16,.36,'power2.inOut');for(let i=0;i<3;i++)to(H[i],rank(i+1),3.24+i*.04,.3);to(H[3],rank(0),3.5,.26,'power2.inOut');X+=.8;
 // 3 -> 4 a stick arrives, and the apps go into it
 to(F,{num:0},3.02,.12,'none');cam_(4,3.05,.8);room(4,3.1);to(F,{usb:1},3.14,.52,'power3.out');
 const ring=(i,n=8)=>{const a=i/n*6.2832+.4;return{x:Math.cos(a)*(wide?6.4:4.7)*dir,y:(wide?5.4:6)+Math.sin(a)*(wide?4.3:4.4),z:2.5+Math.sin(a*2)*1.4,ry:-Math.cos(a)*.35*dir,rx:0,rz:0,k:wide?.66:.54}};
 H.forEach((h,i)=>{if(i>4)set(h,{x:16*dir,y:12,z:8,k:0,ry:2,m:0,l:1,g:0},3.1);to(h,ring(i),3.14+i*.03,.56,'power2.inOut')});
 H.forEach((h,i)=>{to(h,{x:-.6*dir,y:wide?11.6:12,z:.6,k:.30,ry:3*dir},4.0+i*.03,.2,'power2.inOut');to(h,{y:8.2,k:0},4.2+i*.03,.1,'power2.in');const g=ring(i);set(h,{x:-.6*dir,y:4.6,z:0,g:0},4.52);to(h,{...g,ry:g.ry+2*Math.PI*dir},4.54+i*.02,.32,'back.out(1.3)')});X+=1;
 // 4 -> 5 what can be cleaned gathers in a ring; then it goes
 to(F,{usb:2},4.02,.34,'power2.in');H.forEach((h,i)=>to(h,{x:h.x*2.4,y:h.y*1.5-1,z:14,k:0},4.0+i*.02,.32,'power2.in'));cam_(5,4.06,.78);room(5,4.1);to(F,{ring:1},4.12,.8,'none');to(F,{gb:1},4.5,.42,'power2.out');to(F,{hs:22,halo:.55},4.2,.4);show(P.v_clean.s,{x:1.6*dir,y:5.6,z:-11,ry:.14*dir,l:.30,k:1.3},4.14);
 to(F,{gone:1},5.0,.9,'none');to(F,{gb:2},5.05,.78,'power1.inOut');X+=.9;
 // 5 -> 6 a wall of switches, and a wave that turns them on
 set(F,{ring:0},5.0);away(P.v_clean.s,5.02);to(F,{gb:3},5.0,.12,'none');to(F,{dn:1},5.0,.14,'none');cam_(6,5.06,.8);room(6,5.1);to(F,{wall:1},5.10,.82,'none');to(F,{ws:.18},5.2,.7,'none');
 to(F,{ws:1},5.98,.8,'power1.inOut');X+=.8;
 // 6 -> 7 the page of the tweaks, and in front of it the list to agree to
 to(F,{wall:0},6.02,.46,'none');cam_(7,6.06,.76);room(7,6.1);to(F,{hs:26,halo:.65},6.1,.4);show(P.v_tweaks.s,{x:(wide?2.2:.6)*dir,y:wide?5.6:7.2,z:-4.5,ry:.10*dir,l:.55},6.12);show(P.c_changes.s,{x:(wide?-1.6:-.2)*dir,y:wide?4.6:3.4,z:4.4,ry:.16*dir,k:wide?1.18:1.0},6.30,.5);
 // 7 -> 8 the history, and a switch that goes on and back off
 away(P.c_changes.s,7.02);away(P.v_tweaks.s,7.06);cam_(8,7.05,.78);room(8,7.1);show(P.v_history.s,{x:(wide?-1.4:0)*dir,y:wide?6.0:7.2,z:-5,ry:-.12*dir,l:.62},7.12);to(F,{tog:1},7.2,.54,'power3.out');to(F,{on:1},7.62,.2,'power2.inOut');
 to(F,{on:0},8.34,.3,'power2.inOut');X+=.9;
 // 8 -> 9 five steps on the way to a website, checked one after the other
 away(P.v_history.s,8.02);to(F,{tog:2},8.02,.34,'power2.in');cam_(9,8.06,.78);room(9,8.1);const node=i=>({x:(i-2)*(wide?4.7:2.35)*dir,y:wide?4.8:6-(i%2)*2.2,z:0,rx:0,ry:0,rz:0,k:wide?.98:.60});
 for(let i=0;i<5;i++){set(H[i],{x:node(i).x*2.2,y:-7,z:6,rx:.8,ry:-1.2*dir,rz:0,k:0,m:1,l:1,g:0},8.1);to(H[i],node(i),8.2+i*.05,.44,'power3.out')}to(F,{po:1},8.6,.3,'none');
 to(H[0],{g:1},9.0,.1,'none');for(let i=1;i<5;i++){to(F,{path:i/4},9.0+(i-1)*.23,.2,'power1.inOut');to(H[i],{g:1},9.17+(i-1)*.23,.08,'none');to(H[i],{k:node(i).k*1.14},9.16+(i-1)*.23,.07,'power2.out');to(H[i],{k:node(i).k},9.23+(i-1)*.23,.12,'power2.inOut')}X+=1;
 // 9 -> 10 the servers race
 to(F,{po:0},9.02,.14,'none');for(let i=0;i<5;i++)to(H[i],{y:16,z:10,k:0,rx:-.8},9.02+i*.02,.32,'power2.in');cam_(10,9.05,.8);room(10,9.1);show(P.v_dns.s,{x:2.6*dir,y:6.2,z:-9,ry:.10*dir,l:.26,k:1.1},9.12);to(F,{bars:1},9.3,.4,'none');to(F,{bw:.35},9.4,.58,'power1.in');
 to(F,{bw:1},9.98,.5,'power3.out');X+=.5;
 // 10 -> 11 dark, light, and in your language
 to(F,{bars:0},10.02,.14,'none');away(P.v_dns.s,10.02);cam_(11,10.06,.7);room(11,10.1);to(F,{fan:1},10.26,.5,'power2.out');to(F,{hs:30,halo:.8},10.2,.3);
 for(let i=1;i<4;i++)to(F,{fs:i},11.1+(i-1)*.7,.5,'power2.inOut');X+=2.1;
 // 11 -> 12 the laptop again; it closes, and the apps gather around the mark on its lid
 for(const n in home)set(P[n].s,inScreen(n),11.0);set(L,{ry:.7*dir,rx:0,y:-24},11.1);to(F,{fan:0},11.12,.3,'power2.in');cam_(12,11.14,.72);room(12,11.2);to(L,{y:0,ry:Math.PI+.10*dir},11.2,.6,'power3.out');to(L,{on:0},11.5,.2,'none');to(F,{logo:1},11.6,.24,'power2.out');to(F,{hs:30,hy:7,halo:.8},11.4,.5);
 const last=wide?[[-12.5,6.9,1,1.0],[12.6,7.4,0,.96],[-9.6,1.9,6,.80],[9.8,2.1,6,.82],[-17.6,3.9,-3,.88],[17.8,4.2,-3,.86],[-17,10.4,-5,0],[17,10.6,-5,0]]:[[-5.9,9.6,9,.50],[5.7,1.9,11,.50],[-5.6,1.6,9,.44],[5.7,10,8,.46],[0,14.8,-3,0],[0,14.8,-3,0],[0,14.8,-3,0],[0,14.8,-3,0]];
 last.forEach(([x,y,z,k],i)=>{set(H[i],{x:x*dir*.4,y:-6,z:z-8,rx:.6,ry:1.6*dir,rz:0,k:0,l:1,m:0,g:0},11.3);to(H[i],{x:x*dir,y,z,rx:0,ry:-Math.sign(x)*.30*dir,rz:-Math.sign(x)*.07*dir,k},11.42+i*.03,.46,'back.out(1.1)')});
 tl.to({},{duration:.01},LEN-.01);
 st.dirty=true;tl.pause(at)}

function resize(){const w=innerWidth,h=$('#c').clientHeight||innerHeight;size=[w,h];cam.aspect=w/h;wide=w/h>1.05;far=wide?Math.max(1,1.55/cam.aspect):Math.min(2.6,.98/cam.aspect);st.base=Math.min(devicePixelRatio||1,weak?1.5:w<800?2:1.75);apply()}
function apply(){renderer.setPixelRatio(st.base*st.scale);renderer.setSize(size[0],size[1],false);st.dirty=true}
let lw=innerWidth,lh=innerHeight;addEventListener('resize',()=>{if(innerWidth===lw&&Math.abs(innerHeight-lh)<140)return;lw=innerWidth;lh=innerHeight;resize();build()});
/* ---------- drawing ---------- */
// the colours behind everything are drawn here too: moving layers of the page would cost a weak computer more than the scene itself
const room=D.room.map(r=>r.map(c=>new Color(c))),roomU={a:{value:new Color},b:{value:new Color}};{const o=mesh(rect(2,2),new ShaderMaterial({depthTest:false,depthWrite:false,uniforms:roomU,vertexShader:'varying vec2 v;void main(){v=vec2(position.x,-position.y)*.5+.5;gl_Position=vec4(position.xy,0.,1.);}',fragmentShader:'uniform vec3 a,b;varying vec2 v;void main(){vec3 c=vec3(.0275,.0275,.051);c=mix(c,b,max(0.,1.-length((v-vec2(.85,-.05))/vec2(.60,.50))));c=mix(c,a,max(0.,1.-length((v-vec2(.5,1.08))/vec2(.75,.60))));c+=(fract(52.9829*fract(dot(gl_FragCoord.xy,vec2(.06711,.00584))))-.5)/200.;gl_FragColor=vec4(c,1.);}'}),scene);o.renderOrder=-10;o.frustumCulled=false}
let mx=0,my=0,cx=0,cy=0,acc=[],last=0,good=0,wasLive=false,drawn=0,drawAt=0;
if(!weak&&!less&&matchMedia('(hover:hover)').matches)addEventListener('pointermove',e=>{mx=e.clientX/innerWidth-.5;my=e.clientY/innerHeight-.5},{passive:true});
const V=new Vector3,lookAll=tints.length-1;
function place(n,s){let x=s.x,y=s.y,z=s.z,rx=s.rx,ry=s.ry,rz=s.rz,kk=s.k,al=s.o,li=s.l;
 if(home[n])li=L.on*I.on;
 else if(n[0]==='w'&&n[1]==='_'){const i=+n[2],e=((i-F.fs+6)%4)-2,g=clamp(e,-1,1);al=clamp(F.fan*1.4-Math.abs(e)*.12,0,1)*clamp((1.9-Math.abs(e))*2,0,1);x=(e*(wide?9.4:8)-Math.sin(clamp(e,-1,1)*Math.PI)*1.2)*dir;y=(wide?4.5:5)-(1-F.fan)*9;z=-Math.abs(e)*6;rx=(1-F.fan)*.5;ry=-(g*.62+Math.sin(g*Math.PI)*.42)*dir;kk=wide?.95:.84;li=1-Math.min(.6,Math.abs(e)*.42)}
 return[x,y,z,rx,ry,rz,kk,al,li]}
function frame(time){const dt=last?time-last:16;last=time;const moving=Math.abs(mx-cx)+Math.abs(my-cy)>.002;
 if(!(st.dirty||st.idle||moving)||document.hidden){drawAt=0;return}if(!st.dirty&&!moving&&time-drawAt<(phone?30:14))return;const live=st.dirty; // between scrolls a phone rests at half the pace
 cx+=(mx-cx)*.05;cy+=(my-cy)*.05;if(st.idle)st.time+=Math.min(dt,50)/1000;const t=st.time;st.dirty=false;
 // room light
 const k=clamp(F.look,0,lookAll),a=Math.min(lookAll-1,k|0),m=k-a;TA.value.lerpColors(tints[a][0],tints[a+1][0],m);TB.value.lerpColors(tints[a][1],tints[a+1][1],m);
 roomU.a.value.lerpColors(room[a][0],room[a+1][0],m);roomU.b.value.lerpColors(room[a][1],room[a+1][1],m);
 // camera
 const f=far**C.p;V.set(C.x-C.tx,C.y-C.ty,C.z-C.tz).multiplyScalar(f);const st0=(1-I.open)*clamp(1-tl.time()*2.5,0,1);if(st0>0){V.x+=((wide?-9:-5)*dir-V.x)*st0;V.y+=((wide?-1.2:1)-V.y)*st0;V.z+=((wide?19:26)*f-V.z)*st0}const yaw=(cx*.16+Math.sin(t*.31)*.018)*(C.p<.8?.5:1),c=Math.cos(yaw),s=Math.sin(yaw);cam.position.set(C.tx+V.x*c+V.z*s,C.ty+V.y-cy*3*f*(C.p<.8?.25:1)+Math.sin(t*.43)*.16*(C.p<.8?.4:1),C.tz-V.x*s+V.z*c);cam.lookAt(C.tx,C.ty,C.tz);
 cam.setViewOffset(size[0],size[1],-C.sx*size[0],-C.sy*size[1],size[0],size[1]);
 // the laptop
 const open=L.open*I.open,on=L.on*I.on;lap.visible=L.y>-22;lap.position.y=L.y;lap.rotation.set(L.rx,L.ry,0);lid.rotation.x=(90-106*open)*Math.PI/180;screenU.l.value=on;deck.material.uniforms.glow.value=on;badge.material.uniforms.l.value=.3+F.logo*.8;
 for(const n of names){const p=P[n],o=p.m,[x,y,z,rx,ry,rz,kk,al,li]=place(n,p.s);
  o.visible=al>.01&&(!home[n]||lap.visible||p.s.z>1);if(!o.visible)continue;o.position.set(x,y,z);o.rotation.set(rx,ry,rz);o.scale.setScalar(kk);o.updateMatrix();const M=o.material,tr=al<.995;if(M.transparent!==tr){M.transparent=tr;M.depthWrite=!tr}M.uniforms.o.value=al;M.uniforms.l.value=li}
 // the apps around the laptop come out as its screen lights up
 {const w=clamp(1-tl.time()*3,0,1),e=I.on<1&&w?clamp((I.on-.35)*1.55,0,1):1;if(e<1){const b=e*(2-e),k0=H.map(h=>[h.x,h.y,h.z,h.k,h.ry]);H.forEach((h,i)=>{const s=clamp(b*1.7-i*.09,0,1),q=1-(1-s)**3;h.x*=q;h.y=5+(h.y-5)*q;h.z=-4+(h.z+4)*q;h.k*=q;h.ry+=(1-q)*3*dir});tiles(t);H.forEach((h,i)=>{[h.x,h.y,h.z,h.k,h.ry]=k0[i]})}else tiles(t)}
 seaM.visible=F.rise>.005;ocean.W.rise.value=F.rise;ocean.W.wave.value=F.wave;ocean.W.t.value=t;
 const word=(g,a,x,y,z,k=1)=>{g.visible=a>.01;if(!g.visible)return;g.material.uniforms.o.value=a;g.position.set(x,y,z);g.quaternion.copy(cam.quaternion);g.scale.setScalar(k)};
 {const order=[0,1,2,3,4].sort((a,b)=>H[b].y-H[a].y);nums.forEach((g,i)=>{const h=H[order[i]];word(g,clamp(F.num*2.2-i*.24,0,1),h.x-(wide?2.0:2.1)*dir,h.y,h.z+.2)});row.forEach((g,i)=>{const h=H[i];word(g,clamp(F.num*2.2-i*.24,0,1),h.x+(wide?4.1:4.35)*dir,h.y,h.z+.2)})}
 usb.visible=F.usb>.01&&F.usb<1.99;if(usb.visible){const e=Math.min(F.usb,1),u=Math.max(0,F.usb-1);usb.position.set((-.6+(1-e)*-14)*dir,(wide?4.6:5.2)+(1-e)*10+u*16,.4+u*8);usb.rotation.set(-.10+(1-e)*1.2-u*.8,(.30+(1-e)*2.4)*dir+Math.sin(t*.5)*.05,(.05+(1-e)*.6)*dir);usb.scale.setScalar(wide?.72:.66)}
 sheets.visible=F.ring>.01&&F.gone<.999;ringU.r.value=F.ring;ringU.g.value=F.gone;ringU.t.value=t;ringU.o.value=1;sheets.scale.setScalar(wide?1.05:.98);sheets.quaternion.copy(cam.quaternion);
 done.visible=F.gone>.01&&F.dn<.99;doneU.p.value=clamp(F.gone*1.14-.12,0,1.02);doneU.o.value=clamp(F.gone*4,0,1)*(1-F.dn);done.quaternion.copy(cam.quaternion);
 say(much,F.gb<=1?(3.1*F.gb).toFixed(1)+' GB':F.gb<1.985?(3.1*(2-F.gb)).toFixed(1)+' GB':'✓');word(much,F.gb<=0?0:F.gb<1?clamp(F.gb*3,0,1):clamp(3-F.gb,0,1),0,5.2,.6,F.gb>1.985?1.5:1);
 wall.visible=F.wall>.01;wallU.r.value=F.wall;wallU.o.value=clamp(F.wall*3,0,1);wallU.s.value=F.ws;
 tog.visible=F.tog>.01&&F.tog<1.99;if(tog.visible){const e=Math.min(F.tog,1),u=Math.max(0,F.tog-1);tog.position.set((wide?1.6:0)*dir,(wide?3.4:3.0)-(1-e)*12+u*16,4.6+u*6);tog.rotation.set(-.08+(1-e)*1.4-u*.9,(-.26+(F.on-.5)*.16)*dir+Math.sin(t*.5)*.04,.02);tog.scale.setScalar(wide?1.05:.95);togU.on.value=F.on;knob.position.set((F.on*2-1)*1.45*dir,0,.62)}
 steps.forEach((g,i)=>{const h=H[i];word(g,clamp(F.po*2-i*.2,0,1),h.x,h.y-(wide?2.35:1.55),h.z+.4,wide?1:.70)});
 path.visible=F.po>.01&&wide;pathU.o.value=F.po;pathU.p.value=F.path;pathU.t.value=t;path.position.set(0,4.8,-.1);path.scale.set(9.4,.7,1);
 bars.forEach((m,i)=>{const a=clamp(F.bars*2-i*.2,0,1),y=(wide?9.0:9.2)-i*(wide?1.85:1.9),wob=F.bw<1?(1+.18*Math.sin(F.bw*9+i*2.1)*(1-F.bw)):1;m.visible=a>.01;m.material.uniforms.o.value=a;m.material.uniforms.w.value=clamp(speeds[i]*F.bw*wob,0,1);m.position.set((wide?1.2:0)*dir,y-.72,2.4);m.rotation.y=.08*dir;m.scale.setScalar(wide?1.05:.92);const g=names5[i];word(g,a,0,0,0,.9);g.position.set(((wide?1.2:0)-(wide?4.4:3.9)+(rtl?0:0))*dir+(wide?2.35:2.4)*dir,y+.02,2.6)});
 // light
 logoU.o.value=F.logo*.5;logoGlow.visible=lap.visible&&F.logo>.3;haloU.o.value=F.halo*(.25+.75*I.on);haloU.s.value=F.hs;haloU.p.value.set(0,F.hy,-7);halo.visible=true;dustU.t.value=t+F.flow;
 renderer.render(scene,cam);drawn++;
 // the quality was chosen before the start; it drops while moving only if it must, and rises only at rest, where a change is not felt
 if(!live)acc.length=0;else if(wasLive&&dt<250){acc.push(dt);if(acc.length>=24){const m=[...acc].sort((x,y)=>x-y),avg=m.slice(0,20).reduce((x,y)=>x+y)/20;acc=[];st.fps=1000/avg;
  // a steady 30 a second while the drawing itself is quick is the browser saving the battery, not a slow device
  const saving=m[2]>30&&m[17]<37&&st.cost*(st.scale/.5)**2<16;
  if(saving)good=0;else if(avg>20){good=0;if(st.scale>st.min){st.scale=Math.max(st.min,st.scale*(avg>28?.68:.82));st.drops=(st.drops||0)+1;apply()}else if(!st.light){st.light=true;dust.visible=false;0}else return giveUp()}else if(avg<17.2)good++}}
 if(!live&&good>6&&st.scale<1&&!st.drops){good=0;st.scale=Math.min(1,st.scale*1.15);apply()}
 wasLive=live;
 drawAt=time}
// draws the two heaviest scenes out of sight and picks the resolution this device can hold
function tune(){const gl=renderer.getContext(),px=new Uint8Array(4),p0=tl.progress(),i0={...I};Object.assign(I,{open:1,on:1});let worst=0;st.scale=.5;apply(); // on a small picture, so that it is quick on a slow device
 for(const at of [1.9,2.6,9.4]){tl.progress(at/LEN);let best=1e3;for(let n=0;n<5;n++){st.dirty=true;const a=performance.now();frame(a);gl.readPixels(0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,px);if(n)best=Math.min(best,performance.now()-a);if(n&&best>40)break}worst=Math.max(worst,best)}
 st.cost=worst;tl.progress(p0,true);Object.assign(I,i0);const room=phone?10:12;st.scale=Math.max(st.min,Math.min(1,.5*Math.sqrt(room/worst)));apply();if(worst>(phone?14:12))return true;if(worst>8){st.light=true;dust.visible=false;0}
 last=0;drawAt=0;acc=[];good=0;wasLive=false;st.dirty=true}
function ready(){resize();build();
 // send everything to the graphics card now, not in the middle of the scroll
 renderer.initTexture(tex.A);renderer.initTexture(tex.B);renderer.initTexture(tex.C);renderer.initTexture(tex.D);scene.traverse(o=>{o.userData.v=o.visible;o.visible=true});renderer.compile(scene,cam);renderer.render(scene,cam);scene.traverse(o=>{o.visible=o.userData.v});
 if(tune()&&!q.has('3d'))return giveUp();renderer.setAnimationLoop(frame);started();const go=()=>{st.dirty=true};
 if(still||q.has('rec'))Object.assign(I,{open:1,on:1});else gsap.timeline({onUpdate:go}).to(I,{open:1,duration:2.3,ease:'power2.inOut'},.45).to(I,{on:1,duration:2.2,ease:'none'},.35)}
let mover;const view={time:()=>tl.time(),play(t,rate){mover?.kill();mover=gsap.to(tl,{time:t,duration:Math.abs(t-tl.time())*K*(t<tl.time()?.62:1)/rate,ease:'none'})},hurry(){mover?.timeScale(2)},set:async t=>{mover?.kill();tl.time(t);st.dirty=true}};
if(q.has('test')||q.has('info'))window.TM={frame,apply,rec(t,s){st.idle=false;st.time=s;tl.time(t);st.dirty=true;frame(performance.now())},tune,len:LEN,F,C,st,renderer,drawn:()=>drawn,tl:()=>tl,I};
return begun.then(()=>view)}