// The answers in one shuffled file for the blind reader, and the key. node shuffle.mjs <lines.json> <answers.jsonl> <cases> <key>
import fs from 'fs';
const [, , l, answers, cases, key] = process.argv;
const lines = Object.fromEntries(JSON.parse(fs.readFileSync(l)).map(x => [x.id, x]));
let seed = 11; const next = () => (seed = (seed * 48271) % 2147483647);
const all = fs.readFileSync(answers, 'utf8').trim().split('\n').map(JSON.parse).map(x => [next(), x]).sort((a, b) => a[0] - b[0]).map(x => x[1]);
fs.writeFileSync(key, all.map((x, i) => `${i + 1}\t${x.Id}\tnew\t${x.Error ? 'ERROR' : ''}`).join('\n') + '\n');
fs.writeFileSync(cases, all.map((x, i) => { const line = lines[x.Id];
  return x.Error ? '' : `### ${i + 1}\nTHING: ${line.thing}\nLINE: ${line.input}\nRESULT: ${line.acts.map(a => `${a.intent}: ${a.won ? 'succeeds' : 'fails'}`).join('; ')}\nBEAT: ${x.Beat}\nSUMMARY: ${x.Summary}\n`; }).filter(Boolean).join('\n'));
