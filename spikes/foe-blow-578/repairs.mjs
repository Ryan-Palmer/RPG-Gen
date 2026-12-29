// #578: how many saved repairs the choice "a repair without a refused Damage is kept" could have changed. No model.
//   node repairs.mjs <runs folder>
// A saved page holds only the answer that was kept, so this is the most it can be: a page counts when its first answer had a
// Damage refused, and that first answer was kept. Whether the lost repair still had the Damage is not saved.
import fs from 'node:fs';
import path from 'node:path';
import readline from 'node:readline';
const root = process.argv[2];
const pages = new Map();
let repaired = 0;
const read = async folder => {
  const file = path.join(root, folder, 'pages.jsonl');
  if (!fs.existsSync(file)) return;
  for await (const line of readline.createInterface({ input: fs.createReadStream(file) })) {
    if (!line.includes('"Repaired":true')) continue;
    let page; try { const saved = JSON.parse(line); page = saved.Page ?? saved; } catch { continue; }
    const key = page.Input + '\n' + page.Narration;
    if (pages.has(key)) continue;
    const refused = (page.FirstRejected ?? []).filter(no => no.Op.Damage);
    const same = JSON.stringify(page.Rejected) === JSON.stringify(page.FirstRejected);
    pages.set(key, { folder, number: page.Number, round: page.Round != null, refused, keptFirst: same });
  }
};
const folders = fs.readdirSync(root);
for (let at = 0; at < folders.length; at += 16) await Promise.all(folders.slice(at, at + 16).map(read));
const why = no => no.Errors.join(' ').replace(/^.*?(was attacked this page|no fight is on|not found|does not exist|unknown|no character)/i, '$1').slice(0, 60);
const all = [...pages.values()], hurt = all.filter(p => p.refused.length);
const tally = list => list.reduce((sum, p) => { const k = why(p.refused[0]); sum[k] = (sum[k] ?? 0) + 1; return sum; }, {});
console.log('repaired pages', all.length, '| first had a Damage refused', hurt.length, tally(hurt));
const kept = hurt.filter(p => p.keptFirst);
console.log('first answer kept', kept.length, tally(kept), '| on a round page', kept.filter(p => p.round).length);
console.log('repair kept', hurt.length - kept.length);
