// Runs inside headless Chrome: draws every badge at twice its shown size.
// One dark base; the blue of the logo and a periwinkle take turns on the seals and names.
const BASE = {top: '#1b2630', bottom: '#131c25', edge: '#6cc4f54d', value: '#141e27', text: '#f3f9fc', muted: '#93b0bf'};
const CYAN = {...BASE, seal: ['#a3dcfb', '#3faaf0'], ink: '#0a2338', key: ['#b0e0fb', '#6cc0f3'], keyText: '#0a2338'};
const BLUE = {...BASE, seal: ['#c9d4f8', '#8fa5e6'], ink: '#151f3d', key: ['#d0daf9', '#a9baee'], keyText: '#151f3d'};
const ICONS = {
  windows: 'M4 4h7v7H4ZM13 4h7v7h-7ZM4 13h7v7H4ZM13 13h7v7h-7Z',
  languages: 'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0ZM3 12h18M12 3c3 3 3 15 0 18-3-3-3-15 0-18',
  license: 'M6 3h9l4 4v14H6ZM9 11h7M9 15h7',
  support: 'M5 8h12v6a5 5 0 0 1-5 5h-2a5 5 0 0 1-5-5ZM17 9h2a2 2 0 0 1 0 5h-2M8 5V3M12 5V3',
  release: 'M3 12V4h8l10 10-8 8ZM7.5 8.5h.01',
  downloads: 'M12 3v12M7 10l5 5 5-5M5 20h14',
  photos: 'M4 5h16v14H4ZM4 16l4.5-4.5 4 4 3-3L20 17M15.5 9.5h.01',
};
const GITHUB = 'M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38 0-.19-.01-.82-.01-1.49-2.01.37-2.53-.49-2.69-.94-.09-.23-.48-.94-.82-1.13-.28-.15-.68-.52-.01-.53.63-.01 1.08.58 1.23.82.72 1.21 1.87.87 2.33.66.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82.64-.18 1.32-.27 2-.27s1.36.09 2 .27c1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48 0 1.07-.01 1.93-.01 2.2 0 .21.15.46.55.38A8.013 8.013 0 0016 8c0-4.42-3.58-8-8-8z';
const WORDS = {
  en: {rtl: false, direct: 'Download', file: 'Dreams for Windows', windows: 'Windows', release: 'Release',
       downloads: 'Downloads', languages: 'Languages', license: 'License', support: 'Support on'},
  ar: {rtl: true, direct: 'تحميل مباشر', file: 'Dreams لويندوز', windows: 'ويندوز', release: 'الإصدار',
       downloads: 'التحميلات', languages: 'اللغات', license: 'الرخصة', support: 'ادعم المشروع على'},
};
let P = CYAN;
const SCALE = 2;
const probe = document.createElement('canvas').getContext('2d');

function measure(s, size) {
  probe.font = `700 ${size}px SidraPro`;
  return probe.measureText(s).width;
}
function canvas(w, h) {
  const c = document.createElement('canvas');
  c.width = w * SCALE;
  c.height = h * SCALE;
  const g = c.getContext('2d');
  g.scale(SCALE, SCALE);
  g.textBaseline = 'alphabetic';
  return [c, g];
}
function fade(g, h, colours) {
  const f = g.createLinearGradient(0, 0, 0, h);
  f.addColorStop(0, colours[0]);
  f.addColorStop(1, colours[1]);
  return f;
}
function write(g, s, x, y, size, colour, align, rtl) {
  g.font = `700 ${size}px SidraPro`;
  g.fillStyle = colour;
  g.textAlign = align;
  g.direction = rtl ? 'rtl' : 'ltr';
  g.fillText(s, x, y);
}
function icon(g, d, x, y, size, colour) {
  g.save();
  g.translate(x, y);
  g.scale(size / 24, size / 24);
  g.strokeStyle = colour;
  g.lineWidth = 2;
  g.lineCap = g.lineJoin = 'round';
  g.stroke(new Path2D(d));
  g.restore();
}

// a coloured name and a dark value, rounded outside and nearly square where they meet
function split(name, label, value, rtl) {
  const h = 32, r = 16, soft = 6, gap = 3, size = 13.5;
  const lw = Math.ceil(measure(label, size) + 16 + 8 + 28);
  const vw = Math.ceil(measure(value, size) + 28);
  const [c, g] = canvas(lw + gap + vw, h);
  const lx = rtl ? vw + gap : 0, vx = rtl ? 0 : lw + gap;
  const radii = left => left ? [r, soft, soft, r] : [soft, r, r, soft];
  g.beginPath();
  g.roundRect(lx, 0, lw, h, radii(!rtl));
  g.fillStyle = fade(g, h, P.key);
  g.fill();
  g.beginPath();
  g.roundRect(vx + .5, .5, vw - 1, h - 1, radii(rtl));
  g.fillStyle = P.value;
  g.fill();
  g.strokeStyle = P.edge;
  g.stroke();
  const ix = rtl ? lx + lw - 14 - 16 : lx + 14;
  icon(g, ICONS[name], ix, 8, 16, P.keyText);
  const middle = rtl ? lx + 14 + (lw - 28 - 24) / 2 : lx + 14 + 24 + (lw - 28 - 24) / 2;
  write(g, label, middle, 21, size, P.keyText, 'center', rtl);
  write(g, value, vx + vw / 2, 21, size, P.text, 'center', false);
  return c.toDataURL();
}

// a pill with a scalloped seal and two lines
function store(mark, small, big, rtl) {
  const h = 58;
  const w = Math.ceil(Math.max(measure(small, 12), measure(big, 18), 96) + 8 + 46 + 12 + 30);
  const [c, g] = canvas(w, h);
  g.beginPath();
  g.roundRect(.5, .5, w - 1, h - 1, 29);
  g.fillStyle = fade(g, h, [P.top, P.bottom]);
  g.fill();
  g.strokeStyle = P.edge;
  g.stroke();
  const cx = rtl ? w - 29 : 29, cy = 29;
  g.beginPath();
  for (let i = 0; i <= 144; i++) {
    const a = 2 * Math.PI * i / 144, rr = 21 + 1.5 * Math.cos(10 * a);
    g[i ? 'lineTo' : 'moveTo'](cx + rr * Math.cos(a), cy + rr * Math.sin(a));
  }
  g.fillStyle = fade(g, h, P.seal);
  g.fill();
  if (mark === 'github') {
    g.save();
    g.translate(cx - 11.2, cy - 11.2);
    g.scale(1.4, 1.4);
    g.fillStyle = P.ink;
    g.fill(new Path2D(GITHUB));
    g.restore();
  } else if (mark === 'heart') {
    g.save();
    g.translate(cx - 12, cy - 12);
    g.fillStyle = '#e8606f';
    g.fill(new Path2D('M12 20.5C5.5 16 2.8 12.6 2.8 8.9 2.8 6.2 4.900 4.2 7.500 4.200c1.800 0 3.500 1 4.500 2.600 1-1.600 2.700-2.600 4.500-2.600 2.600 0 4.700 2 4.700 4.700 0 3.700-2.700 7.100-9.200 11.600Z'));
    g.restore();
  } else {
    icon(g, ICONS[mark], cx - 12, cy - 12, 24, P.ink);
  }
  const x = rtl ? w - 62 : 62, align = rtl ? 'right' : 'left';
  write(g, small, x, 25, 12, P.muted, align, rtl);
  write(g, big, x, 45, 18, P.text, align, rtl);
  return c.toDataURL();
}

// one half of the language switch, shaped like the two halves of a split badge
function half(word, left, on) {
  const w = 104, h = 32, r = 16, soft = 6;
  const [c, g] = canvas(w, h);
  // the space between the halves is drawn into the pictures, as the links touch
  const x = left ? 0 : 2, hw = left ? w - 1 : w - 2;
  g.beginPath();
  g.roundRect(x + .5, .5, hw - 1, h - 1, left ? [r, soft, soft, r] : [soft, r, r, soft]);
  g.fillStyle = on ? fade(g, h, CYAN.key) : BASE.value;
  g.fill();
  if (!on) {
    g.strokeStyle = BASE.edge;
    g.stroke();
  }
  write(g, word, x + hw / 2, 21, 13.5, on ? CYAN.keyText : BASE.text, 'center', /[\u0600-\u06ff]/.test(word));
  return c.toDataURL();
}

document.fonts.load('700 14px SidraPro', 'ابجد Dreams').then(() => {
  const out = {};
  for (const [lang, t] of Object.entries(WORDS)) {
    const rtl = t.rtl;
    P = CYAN;
    out[`get-file-${lang}`] = store('downloads', t.direct, t.file, rtl);
    out[`windows-${lang}`] = split('windows', t.windows, '7 · 8.1 · 10 · 11', rtl);
    out[`downloads-${lang}`] = split('downloads', t.downloads, DATA.downloads, rtl);
    out[`license-${lang}`] = split('license', t.license, 'MIT', rtl);
    out[`paypal-${lang}`] = store('support', t.support, 'PayPal', rtl);
    P = BLUE;
    out[`release-${lang}`] = split('release', t.release, DATA.version, rtl);
    out[`languages-${lang}`] = split('languages', t.languages, '2', rtl);
    out[`kofi-${lang}`] = store('support', t.support, 'Ko-fi', rtl);
  }
  P = CYAN;
  out['signature-en'] = store('heart', 'Made with love by', 'Tarek Sadek', false);
  out['signature-ar'] = store('heart', 'صُنع بكل حب بواسطة', 'طارق صادق', true);
  P = BLUE;
  out['screens-en'] = store('photos', 'See', 'Every screen', false);
  out['screens-ar'] = store('photos', 'شاهد', 'كل الصور', true);
  for (const on of [true, false]) {
    const state = on ? 'on' : 'off';
    out[`lang-en-${state}`] = half('English', true, on);
    out[`lang-ar-${state}`] = half('العربية', false, on);
  }
  document.getElementById('out').textContent = JSON.stringify(out);
});
