// #509: reads saved `strikes` runs with their odds; no model. Usage, from the repo root: node strikes.cjs <set file> <run>... [--ids]
// For each kind: lines whose attack is taken away in most repeats, and in any; the highest odds of NOT on a blow, first order and the lower of both.
// --ids also names blows taken away and lines missed (ids and odds, never a line's text).
const fs = require('fs'), D = 'I:/Repos/RPGGen/evals/runs/', ids = process.argv.includes('--ids'), [, , set, ...runs] = process.argv.filter(x => x !== '--ids');
const items = JSON.parse(fs.readFileSync(`evals/labelled/${set}.json`, 'utf8')).items; const name = s => s[0].toUpperCase() + s.slice(1);
for (const run of runs) { const q = new Map(); let seconds = [];
  const out = fs.readFileSync(D + run + '/outcomes.jsonl', 'utf8').trim().split('\n').map(l => JSON.parse(l)); seconds = out.map(o => o.Seconds).sort((a, b) => a - b);
  for (const f of fs.readdirSync(D + run + '/replies')) { const j = JSON.parse(fs.readFileSync(D + run + '/replies/' + f)); if (!j.Request) continue; const u = JSON.parse(j.Request).messages.at(-1).content, m = /^The player writes: ([\s\S]*?)\n(?:If the player[^\n]*\n)?Does (.+) strike now\?\n(\w+)/.exec(u); if (!m) continue;
    let n = 0, s = 0; for (const t of JSON.parse(j.Response).choices[0].logprobs.content[0].top_logprobs) { const w = t.token.trim(); if (w === 'NOT') n += Math.exp(t.logprob); if (w === 'ST' || w === 'STRIKE') s += Math.exp(t.logprob); }
    const k = m[1] + '|' + m[2]; if (!q.has(k)) q.set(k, {}); (q.get(k)[m[3]] ??= []).push(n / (n + s)); }
  console.log('\n' + run, 'lines', new Set(out.map(o => o.Id)).size, 'not asked', out.filter(o => !o.Asked).length, 'failed', out.filter(o => o.Failed).length, 'median s', seconds[seconds.length >> 1].toFixed(2));
  for (const kind of [...new Set(items.map(i => i.kind))]) { const ls = items.filter(i => i.kind === kind), of = i => out.filter(o => o.Id === i.id), away = i => of(i).filter(o => o.Outcome !== 'attack').length;
    const odds = i => q.get(i.input + '|' + name(i.actor)) ?? {}, first = i => Math.max(0, ...(odds(i).STRIKE ?? [])), low = i => odds(i).NOT ? Math.min(Math.max(...odds(i).STRIKE), Math.max(...odds(i).NOT)) : first(i);
    console.log(' ', kind.padEnd(9), 'no blow in most repeats', ls.filter(i => 2 * away(i) > of(i).length).length, 'of', ls.length, '| in any', ls.filter(i => away(i) > 0).length, kind === 'attack' ? `| highest NOT first ${Math.max(...ls.map(first)).toFixed(3)}, lower of both ${Math.max(...ls.map(low)).toFixed(3)}, over 0.5 ${ls.filter(i => low(i) > 0.5).length}` : '');
    if (ids) console.log('     ', ls.filter(i => kind === 'attack' || kind === 'absent' ? low(i) > 0.3 : 2 * away(i) <= of(i).length).map(i => i.id + ' ' + first(i).toFixed(2)).join(', ')); } }
