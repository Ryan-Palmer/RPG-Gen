// Four packs of 14 pages: no reader sees a story twice, half of each pack is of each arm, every page is in two packs.
// node spikes/last-page-569/packs.mjs <today's pages> <new pages> <out>; the key goes to <out>/key.json, which no reader is given.
import fs from 'fs';import crypto from 'crypto';
const [head, fresh, out] = process.argv.slice(2);
const has = (d, n) => fs.existsSync(`${d}/${n}`);
const all = fs.readdirSync(head).filter(f => f.endsWith('.md') && has(fresh, f)).sort();
const key = {};
const hash = s => crypto.createHash('md5').update(s).digest('hex');
for (const reader of [1, 2, 3, 4]) {
  fs.mkdirSync(`${out}/reader-${reader}`, { recursive: true });
  // Readers 1 and 2 have opposite arms, and 3 and 4 too, by another split.
  const pages = all.map((f, i) => {
    const split = reader <= 2 ? i % 2 : Math.floor(i / 2) % 2;
    return { f, arm: (split + reader) % 2 ? 'new' : 'today' };
  }).sort((a, b) => hash(reader + a.f) < hash(reader + b.f) ? -1 : 1);
  pages.forEach((p, i) => {
    const name = `${String(i + 1).padStart(2, '0')}.md`;
    fs.copyFileSync(`${p.arm === 'new' ? fresh : head}/${p.f}`, `${out}/reader-${reader}/${name}`);
    key[`${reader}/${name}`] = { page: p.f.replace('.md', ''), arm: p.arm };
  });
}
fs.writeFileSync(`${out}/key.json`, JSON.stringify(key, null, 1));
console.log(all.length, 'stories');
