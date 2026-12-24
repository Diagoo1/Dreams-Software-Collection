// Apps as solid glass tiles, each with its icon on the front. One drawing serves the few large ones and the sea of hundreds.
import {ShaderMaterial,InstancedBufferGeometry,InstancedBufferAttribute,BufferAttribute,DoubleSide,DynamicDrawUsage} from 'three';
function geometry(n,K){const p=[],nn=[],ix=[],r=.5,b=.12,t=.52,R=[];
 for(let c=0;c<4;c++){const x=(c===0||c===3?1:-1)*(1-r),y=(c<2?1:-1)*(1-r);for(let i=0;i<n;i++){const a=(c+i/(n-1))*Math.PI/2;R.push([x,y,Math.cos(a),Math.sin(a)])}}
 const N=R.length;for(let k=0;k<K*2;k++){const top=k>=K,a=((top?k-K:k)/(K-1))*Math.PI/2+(top?0:-Math.PI/2),e=b*(1-Math.cos(a)),z=(top?t/2-b:-t/2+b)+Math.sin(a)*b;for(const[x,y,c,s]of R){p.push(x+c*(r-e),y+s*(r-e),z);nn.push(c*Math.cos(a),s*Math.cos(a),Math.sin(a))}}
 for(let k=0;k<K*2-1;k++)for(let i=0;i<N;i++){const j=(i+1)%N,A=k*N+i,B=k*N+j;ix.push(A,B,A+N,B,B+N,A+N)}
 for(const z of[-1,1]){const c=p.length/3,o=z<0?0:(K*2-1)*N;p.push(0,0,z*t/2);nn.push(0,0,z);const cap=p.length/3;for(let i=0;i<N;i++){p.push(...p.slice((o+i)*3,(o+i)*3+3));nn.push(0,0,z)}for(let i=0;i<N;i++)ix.push(c,cap+i,cap+(i+1)%N)}
 const g=new InstancedBufferGeometry;g.setAttribute('position',new BufferAttribute(new Float32Array(p),3));g.setAttribute('normal',new BufferAttribute(new Float32Array(nn),3));g.setIndex(ix);return g}
const VS=`varying vec3 N,E;varying vec2 q;varying float fz;vec3 turn(vec3 v,vec3 r){float c=cos(r.x),s=sin(r.x);v.yz=vec2(v.y*c-v.z*s,v.y*s+v.z*c);c=cos(r.y);s=sin(r.y);v.xz=vec2(v.x*c+v.z*s,-v.x*s+v.z*c);c=cos(r.z);s=sin(r.z);v.xy=vec2(v.x*c-v.y*s,v.x*s+v.y*c);return v;}`;
const FS=`uniform sampler2D d;uniform vec3 ta,tb;varying vec3 N,E;varying vec2 q;varying float fz,li;varying vec4 S;varying vec4 T;
 void main(){vec3 n=normalize(N),v=normalize(E);if(dot(n,v)>0.)n=-n;float g=clamp(.5+q.x*.22+q.y*.34,0.,1.);
 vec3 c=mix(vec3(.055,.075,.115),vec3(.17,.215,.30),g*g);c=mix(c,mix(tb,ta,g)*.34,.30);c=mix(c,T.rgb*(.35+.35*g),T.a);
 float face=step(.95,fz);
 if(face>.5){vec2 u=q*.70+.5;vec2 k=step(vec2(0.),u)*step(u,vec2(1.));vec4 s=texture2D(d,S.xy+vec2(u.x,1.-u.y)*S.zw)*k.x*k.y;c=c*(1.-s.a)+s.rgb;}
 float df=dot(n,normalize(vec3(-.42,.62,.66)))*.5+.5;c*=.50+.62*df*df;
 vec3 r=reflect(v,n);float t=r.x*.55+r.y*.75;c+=smoothstep(.35,.60,t)*smoothstep(1.02,.72,t)*mix(.16,.07,face)*(.6+ta*.6);
 float f=pow(1.-max(0.,dot(n,-v)),3.);c+=mix(tb,ta,.5+.5*n.x)*f*.6+mix(tb,ta,.5+.5*n.y)*(1.-step(.95,abs(fz)))*smoothstep(-.2,.9,n.y)*.42;
 gl_FragColor=vec4(c*li,1.);}`;
const inst=(g,o,n)=>{const r={};for(const k in o){const a=new InstancedBufferAttribute(new Float32Array(n*o[k]),o[k]);a.setUsage(DynamicDrawUsage);g.setAttribute(k,a);r[k]=a}g.instanceCount=n;return r};
// the few large ones: each has a place of its own
export function few(n,U){const g=geometry(9,5),a=inst(g,{iP:4,iR:4,iS:4,iT:4},n);
 const m=new ShaderMaterial({side:DoubleSide,uniforms:U,vertexShader:VS+`attribute vec4 iP,iR,iS,iT;varying vec4 S,T;varying float li;void main(){q=position.xy;fz=normal.z;vec3 p=turn(position*iP.w,iR.xyz)+iP.xyz,n=turn(normal,iR.xyz);S=iS;T=iT;li=iR.w;vec4 e=viewMatrix*vec4(p,1.);E=e.xyz;N=mat3(viewMatrix)*n;gl_Position=projectionMatrix*e;}`,fragmentShader:FS});
 return{g,m,a}}
// the sea: hundreds in rows, which rise together; a wave runs over them, and behind it each one is installed
export function sea(cols,rows,cell,count,U,dir){const g=geometry(4,2),n=cols*rows,a=inst(g,{iP:4,iS:4},n);let i=0;
 for(let r=0;r<rows;r++)for(let c=0;c<cols;c++,i++){const h=Math.abs(Math.sin(i*91.7)*4375.5)%1;a.iP.array.set([(c-(cols-1)/2+(r%2)*.5)*2.55,11-r*2.75,h,c*1.7+r*.9],i*4);a.iS.array.set(cell((i*37)%count),i*4)}
 const W={...U,rise:{value:0},wave:{value:0},t:{value:0}};
 const m=new ShaderMaterial({side:DoubleSide,uniforms:W,vertexShader:VS+`attribute vec4 iP,iS;uniform float rise,wave,t;varying vec4 S,T;varying float li;
 void main(){q=position.xy;fz=normal.z;float D=length(vec2(iP.x+${(16*dir).toFixed(1)},(iP.y-11.)*.8))/52.;float e=clamp(rise*2.-D-iP.z*.15,0.,1.);e=1.-pow(1.-e,3.);float w=clamp((wave*1.35-D)*4.5-iP.z*.25,0.,1.);w=w*w*(3.-2.*w);float hop=sin(w*3.14159);
 vec3 r=vec3(-.62+hop*.35,w*6.28318+${(.16*dir).toFixed(2)}+.05*sin(t*.7+iP.w),0.);vec3 p=turn(position*.90,r),n=turn(normal,r);p+=vec3(iP.x,-1.1+hop*1.6+.16*sin(t*.9+iP.w)-(1.-e)*(16.+iP.z*6.),iP.y);
 S=iS;T=vec4(0.);li=mix(.34,1.08,step(.5,w))*mix(.45,1.,smoothstep(-44.,2.,iP.y))+hop*.35;vec4 E4=viewMatrix*vec4(p,1.);E=E4.xyz;N=mat3(viewMatrix)*n;gl_Position=projectionMatrix*E4;}`,fragmentShader:FS});
 return{g,m,W,n}}
