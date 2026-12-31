// The answers of all arms in one shuffled file for the blind reader, and the key. node shuffle.mjs <lines.json> <new SO> <head SO> <new L> <cases> <key>
import fs from 'fs';
const [, , l, n, h, lost, cases, key] = process.argv;
const lines = Object.fromEntries(JSON.parse(fs.readFileSync(l)).map(x => [x.id, x]));
const read = (f, arm) => fs.readFileSync(f, 'utf8').trim().split('\n').map(JSON.parse).map(x => ({ ...x, arm }));
let seed = 7; const next = () => (seed = (seed * 48271) % 2147483647);
const all = [...read(n, 'new'), ...read(h, 'head'), ...read(lost, 'new')].map(x => [next(), x]).sort((a, b) => a[0] - b[0]).map(x => x[1]);
fs.writeFileSync(key, all.map((x, i) => `${i + 1}\t${x.Id}\t${x.arm}\t${x.Error ? 'ERROR' : ''}`).join('\n'));
fs.writeFileSync(cases, all.filter(x => !x.Error).map(x => { const line = lines[x.Id];
  return `### ${all.indexOf(x) + 1}\nTHING: ${line.thing}\nLINE: ${line.input}\nRESULT: ${line.acts.map(a => `${a.intent}: ${a.won ? 'succeeds' : 'fails'}`).join('; ')}\nBEAT: ${x.Beat}\nSUMMARY: ${x.Summary}\n`; }).join('\n'));
