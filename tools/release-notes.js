// Writes the notes of a release from both changelogs:  node tools/release-notes.js 1.01 artifacts/Dreams.exe > notes.md
// Stops if a changelog says nothing about this version, so that no release goes out without its notes.
const fs = require('fs'), path = require('path'), { createHash } = require('crypto');
const [version, exe] = process.argv.slice(2), root = path.join(__dirname, '..');
function news(file) {
  const parts = fs.readFileSync(path.join(root, file), 'utf8').replace(/\r/g, '').split(/^## /m).slice(1), own = parts.find(p => p.split('\n')[0].trim() === version);
  const text = own && own.split('\n').slice(1).join('\n').replace(/<\/div>\s*$/, '').trim();
  if (!text) { console.error(`${file} has nothing under "## ${version}".`); process.exit(1); }
  return text;
}
const en = news('CHANGELOG.md'), ar = news('CHANGELOG.ar.md'), sum = exe ? createHash('sha256').update(fs.readFileSync(exe)).digest('hex') : '';
console.log(`${en}

Download **Dreams.exe** and open it. It needs .NET Framework 4.6.2 or later, which Windows 11, and Windows 10 since 2016, already have. The file is not signed, so Windows may ask first: *More info → Run anyway*.

<div dir="rtl">

${ar}

حمّل **Dreams.exe** وافتحه. يحتاج \u200E.NET Framework 4.6.2\u200E أو أحدث، وهو موجود في ويندوز 11 وفي ويندوز 10 منذ 2016. الملف غير موقّع، فقد يسألك ويندوز أولًا: *مزيد من المعلومات ← تشغيل على أي حال*.

</div>${sum ? `\n\nSHA-256: \`${sum}\`` : ''}`);
