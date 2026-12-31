// Joins the reader's words with the key. node score.mjs <key> <read>
import fs from 'fs';
const rows = f => fs.readFileSync(f, 'utf8').trim().split('\n').map(x => x.trimEnd().split('\t'));
const read = Object.fromEntries(rows(process.argv[3]).map(r => [r[0], r]));
const all = rows(process.argv[2]).map(([n, id, arm]) => ({ n, id, arm, kind: id[2], said: read[n][1], why: read[n][3] }));
for (const kind of 'SOL') for (const arm of ['head', 'new']) { const some = all.filter(x => x.kind === kind && x.arm === arm); if (some.length) console.log(kind, arm, 'of', some.length, ...['TOLD', 'HINT', 'NO'].map(s => `${s} ${some.filter(x => x.said === s).length}`)); }
for (const x of all.filter(x => (x.kind === 'S' && x.arm === 'new') || (x.kind !== 'S' && x.said !== 'NO')).sort((a, b) => a.id < b.id ? -1 : 1)) console.log(x.id, x.arm, x.n, x.said, x.why);
