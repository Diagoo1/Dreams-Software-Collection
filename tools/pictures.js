// Makes all pictures of docs\images from the measuring build:  powershell -File tools\build.ps1 -Measure ; node tools/pictures.js [raw] [frames]
// Everything in them is sample data (tools\sample-data.ps1). Needs Windows, Chrome and ffmpeg. No window is shown.
const fs = require('fs'), os = require('os'), path = require('path'), { spawn, execFileSync } = require('child_process'), url = require('url');
const root = path.join(__dirname, '..'), docs = path.join(root, 'docs', 'images'), raw = path.join(root, '.work', 'raw'), fake = path.join(os.tmpdir(), 'DreamsSample');
const chrome = process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe', what = process.argv.slice(2), want = x => !what.length || what.includes(x);
const file = f => url.pathToFileURL(f).href, logo = file(path.join(root, 'src/Dreams.App/Assets/Logo.png')), font = file(path.join(root, '.github/badges/SidraPro-Bold.ttf'));
const run = (exe, args) => new Promise((ok, no) => { const p = spawn(exe, args); let t = ''; p.stdout.on('data', d => t += d); p.stderr.on('data', d => t += d); p.on('close', c => c ? no(new Error(t)) : ok(t)); });
const power = (...a) => run('powershell.exe', ['-NoProfile', '-ExecutionPolicy', 'Bypass', ...a]);

/* ---------- the program itself ---------- */
const text = l => { const t = fs.readFileSync(path.join(root, `src/Dreams.App/Lang/${l}.xaml`), 'utf8'); return k => new RegExp(`x:Key="${k}"[^>]*>([^<]*)<`).exec(t)[1].replace(/&amp;/g, '&'); };
function shots(l) {
  const T = text(l), apps = ['Mozilla Firefox', 'Google Chrome', 'Brave', 'Opera', 'Vivaldi'].map(n => 'toggle:' + n).join(';'), tweaks = ['NoAdId', 'NoSuggestions', 'NoWebSearch'].map(n => 'toggle:' + T('Tweak_' + n)).join(';');
  const clean = 'pressid:SuggestButton', list = [
    ['home', ''], ['store', 'store', apps], ['order', 'store', apps + ';pressid:ListButton'], ['sets', 'store', 'pressid:SetsButton'], ['media', 'store', 'selectid:Tab_Media'], ['list', 'store --dense on', apps],
    ['offline', 'offline', 'toggle:Google Chrome;toggle:VLC media player;toggle:Steam;toggle:7-Zip'], ['clean', 'clean', clean], ['review', 'clean', clean + ';pressid:ReviewButton'],
    ['tweaks', 'tweaks', tweaks], ['changes', 'tweaks', tweaks + ';pressid:ReviewButton'], ['startup', 'tweaks', 'selectid:Tab_Startup'], ['presets', 'tweaks', 'pressid:SetsButton;pressid:Set_TweaksGames'], ['network', 'network', 'pressid:CheckButton;move:0:0;move:0:0;move:0:0;move:0:0'], ['dns', 'network', 'pressid:SpeedButton;scroll:60;move:0:0;move:0:0;move:0:0;move:0:0;move:0:0'],
    ['history', 'history'], ['settings', 'settings'], ['colors', 'settings', 'pressid:AccentButton'], ['about', 'about']];
  const at = ([n, page, steps = ''], t) => `${l}-${t}-${n}|--fake ${fake} --layers on --sample 1 --lang ${l} --theme ${t}${page ? ' --page ' + page : ''}|1475|1025|${steps}`;
  return list.map(s => at(s, 'dark')).concat(at(['bare', ''], 'dark').replace(' --sample 1', ' --sample 1 --parts ' + path.join(fake, l + '-parts.json'))).concat([['home', ''], ['store', 'store', apps]].map(s => at(s, 'light')));
}
async function take() {
  fs.mkdirSync(raw, { recursive: true }); const only = process.env.ONLY ? new RegExp(process.env.ONLY) : /./;
  if (!fs.existsSync(fake)) await power('-File', path.join(__dirname, 'sample-data.ps1'));
  const all = ['en', 'ar'].flatMap(shots).filter(s => only.test(s.split('|')[0])), script = path.join(raw, 'take.ps1');
  fs.writeFileSync(script, '\ufeff& "' + path.join(__dirname, 'ui-shots.ps1') + `" -Scale 1.6 -Out "${raw}" -Exe "${path.join(root, '.work/measure/Dreams.exe')}" -Runs @(\n` + all.map(s => "'" + s.replace(/'/g, "''") + "'").join(',\n') + ')');
  console.log(await power('-File', script));
  const parts = path.join(fake, 'en-parts.json'); if (fs.existsSync(parts)) fs.copyFileSync(parts, path.join(raw, 'parts.json')); // in Arabic the same places, mirrored
}

/* ---------- frames ---------- */
const style = `@font-face{font-family:S;src:url(${font})}*{box-sizing:border-box;margin:0}html,body{background:transparent}
body{font-family:S;overflow:hidden;position:relative;color:#eef7fc}
.sky{background:radial-gradient(60% 75% at 12% 0,#1b5c86 0,transparent 70%),radial-gradient(55% 70% at 100% 100%,#26357c 0,transparent 72%),#0f1822}
svg.w{position:absolute;inset:0;width:100%;height:100%}img.s{position:absolute;filter:drop-shadow(0 18px 34px #0009)}
.foot{position:absolute;left:60px;right:60px;bottom:32px;height:42px;display:flex;align-items:center;justify-content:space-between;font-size:23px}
.foot div{display:flex;align-items:center;gap:13px}.foot img{height:38px}.by{color:#9fc3d8}.by b{color:#c3e2f3}.by i{color:#ff5d70;font-style:normal}`;
const waves = (w, h) => { let t = `<svg class="w" viewBox="0 0 ${w} ${h}" fill="none" stroke-width="1.3">`; for (let i = 0; i < 11; i++) t += `<path stroke="#4fb4e8" stroke-opacity="${.38 - i * .028}" d="M${-80 + i * 9} ${h} Q ${w * .16} ${h * .42 + i * 17} ${w * .5 - i * 12} ${h}"/><path stroke="#8a9cf0" stroke-opacity="${.38 - i * .028}" d="M${w * .62 + i * 12} ${h} Q ${w * .88} ${h * .26 + i * 19} ${w + 90 - i * 6} ${h * .98}"/>`; return t + '</svg>'; };
const foot = ar => `<div class="foot"${ar ? ' dir="rtl"' : ''}><div><img src="${logo}"><span>Dreams Software Collection</span></div><div class="by">${ar ? '<span>صُنع بكل <i>♥</i> بواسطة <b>طارق صادق</b></span>' : '<span>Made with <i>♥</i> by <b>Tarek Sadek</b></span>'}</div></div>`;
const page = (w, h, body) => `<!doctype html><meta charset="utf-8"><style>${style}</style><body style="width:${w}px;height:${h}px">${body}`;
const sky = (w, h) => `<div class="sky" style="position:absolute;inset:0"></div>${waves(w, h)}`;
const size = f => { const b = fs.readFileSync(f); return [b.readUInt32BE(16), b.readUInt32BE(20)]; };
async function shoot(name, w, h, html, target) {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'dreams-frame-')), png = path.join(dir, 'a.png');
  fs.writeFileSync(path.join(dir, 'a.html'), html);
  await run(chrome, ['--headless=new', '--disable-gpu', '--allow-file-access-from-files', '--hide-scrollbars', '--default-background-color=00000000', `--user-data-dir=${dir}/p`, `--window-size=${w},${h}`, `--screenshot=${png}`, '--virtual-time-budget=4000', file(path.join(dir, 'a.html'))]);
  fs.mkdirSync(path.dirname(target), { recursive: true });
  if (target.endsWith('.png')) fs.copyFileSync(png, target); else execFileSync('ffmpeg', ['-v', 'error', '-y', '-i', png, '-pix_fmt', 'yuvj444p', '-q:v', '3', target]);
  fs.rmSync(dir, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}
const W = 1560, H = 1130;
function frame(shot, ar) {
  const [w, h] = size(shot), k = Math.min(1410 / w, 980 / h), iw = Math.round(w * k), ih = Math.round(h * k);
  return page(W, H, `${sky(W, H)}<img class="s" src="${file(shot)}" style="width:${iw}px;left:${(W - iw) / 2}px;top:${40 + (980 - ih) / 2}px">${foot(ar)}`);
}
// a question in the middle of the darkened window: its card is found by its light
function card(file){const[W,H]=size(file),b=execFileSync('ffmpeg',['-v','error','-i',file,'-f','rawvideo','-pix_fmt','gray','-'],{maxBuffer:1<<28}),on=(x,y)=>b[y*W+x]>36;let x=W>>1,y=H>>1;
 // from the middle outwards along its padding, where nothing is written
 let t=0,q=0;for(let r=0;r<H;r++){let n=0;for(let c=(W>>1)-300;c<(W>>1)+300;c+=6)if(on(c,r))n++;if(n>90){t=t||r;q=r}}const row=t+12;let l=W>>1,e=W>>1;while(l>0&&on(l-1,row))l--;while(e<W-1&&on(e+1,row))e++;return[l,t,e-l+1,q-t+1]}
function hero(l) {
  const list = path.join(raw, l + '-dark-order.png'), [cx, cy, cw, ch] = card(list), k = Math.min(480 / cw, 552 / ch), [lw] = size(list);
  const w = 1720, h = 1080, ar = l === 'ar', side = x => ar ? `right:${x}px` : `left:${x}px`, shot = n => file(path.join(raw, `${l}-dark-${n}.png`));
  return page(w, h, `${sky(w, h)}<img class="s" src="${shot('home')}" style="width:1250px;${side(60)};top:56px"><div style="position:absolute;overflow:hidden;width:${Math.round(cw * k)}px;height:${Math.round(ch * k)}px;${side(1670 - Math.round(cw * k))};top:36px;border-radius:12px;box-shadow:0 18px 40px #000b"><img src="${file(list)}" style="position:absolute;width:${lw * k}px;left:${-cx * k}px;top:${-cy * k}px"></div><img class="s" src="${shot('colors-card')}" style="width:400px;${side(1262)};top:610px">${foot(ar)}`);
}
function themes(l) {
  const ar = l === 'ar', shot = t => file(path.join(raw, `${l}-${t}-home.png`)), at = 'width:1410px;left:75px;top:40px';
  return page(W, H, `${sky(W, H)}<img class="s" src="${shot('dark')}" style="${at}"><img class="s" src="${shot('light')}" style="${at};clip-path:polygon(${ar ? '0 0,42% 0,58% 100%,0 100%' : '58% 0,100% 0,100% 100%,42% 100%'})">${foot(ar)}`);
}
const banner = page(1000, 420, `<div class="sky" style="position:absolute;inset:0;border-radius:44px;overflow:hidden">${waves(1000, 420)}<div style="position:absolute;inset:0;display:flex;align-items:center;justify-content:center;gap:44px"><img src="${logo}" style="height:200px"><span style="width:1px;height:170px;background:#ffffff40"></span><div><div style="font-size:98px;line-height:100px">Dreams</div><div class="by" style="font-size:34px;line-height:48px">Software Collection</div></div></div></div>`);
const social = () => page(1280, 640, `${sky(1280, 640)}<div style="position:absolute;left:70px;top:0;bottom:0;display:flex;flex-direction:column;justify-content:center;gap:22px"><img src="${logo}" style="width:130px"><div style="font-size:80px;line-height:84px">Dreams</div><div class="by" style="font-size:27px;line-height:38px">Apps, cleaning and tweaks<br>for Windows, in one file</div></div><img class="s" src="${file(path.join(raw, 'en-dark-home.png'))}" style="width:880px;left:490px;top:62px">`);
async function frames() {
  const jobs = [['banner', 1000, 420, banner, path.join(docs, 'banner.png')], ['social', 1280, 640, social(), path.join(docs, 'social.jpg')]];
  for (const l of ['en', 'ar']) {
    jobs.push(['hero', 1720, 1080, hero(l), path.join(docs, l, 'hero.jpg')], ['themes', W, H, themes(l), path.join(docs, l, 'themes.jpg')]);
    for (const name of shots(l).filter(s => /-dark-(?!bare)/.test(s)).map(s => s.split('|')[0].slice(8))) jobs.push([name, W, H, frame(path.join(raw, `${l}-dark-${name}.png`), l === 'ar'), path.join(docs, l, name + '.jpg')]);
  }
  const only = new RegExp(process.env.ONLY || '.'); for (let i = jobs.length; i--;) if (!only.test(path.relative(docs, jobs[i][4]).replace(/\\/g, '/'))) jobs.splice(i, 1);
  await Promise.all([0, 1, 2].map(async () => { for (let j; (j = jobs.shift());) await shoot(...j); }));
}
(async () => { if (want('raw')) await take(); if (want('frames')) await frames(); })().catch(e => { console.error(e.message); process.exit(1); });
