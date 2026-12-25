// #509: joins the two readers' answers to the pages. Usage: node count.cjs <acts.jsonl> <folder of the sheets and answers> [--list]
const fs = require('fs'); const [, , source, dir, list] = process.argv;
const acts = fs.readFileSync(source, 'utf8').trim().split('\n').map(l => JSON.parse(l)), key = JSON.parse(fs.readFileSync(dir + '/key.json'));
const read = f => Object.fromEntries(fs.readFileSync(dir + '/' + f, 'utf8').trim().split(/\r?\n/).map(l => { const [id, ...rest] = l.trim().split(/\s+/); return [id, rest]; }));
const tally = (xs, f) => { const m = {}; xs.forEach(x => { const k = f(x); m[k] = (m[k] || 0) + 1; }); return JSON.stringify(m); };
const kappa = pairs => { const n = pairs.length, ks = [...new Set(pairs.flat())]; const o = pairs.filter(([a, b]) => a === b).length / n; const e = ks.reduce((s, k) => s + pairs.filter(p => p[0] === k).length * pairs.filter(p => p[1] === k).length / n / n, 0); return `${pairs.filter(([a, b]) => a === b).length} of ${n}, kappa ${((o - e) / (1 - e)).toFixed(2)}`; };
const kindOfRun = a => a.run === 'PLAY' ? 'play' : /-(400|398|297|426c?-)/.test(a.run) ? 'fight sets' : /317-dangers|-492-|-286-/.test(a.run) ? 'stand-offs' : 'ordinary';

console.log('== B: attacks in the plan');
const b1 = read('blows-r1.txt'), b2 = read('blows-r2.txt'), noBlow = ['READY', 'PREPARES', 'OTHER'];
const ids = Object.keys(key.attacks); console.log('answers', Object.keys(b1).length, Object.keys(b2).length, 'agree', kappa(ids.map(i => [b1[i][0], b2[i][0]])));
const cls = i => { const [x, y] = [b1[i][0], b2[i][0]]; return x === 'BLOW' && y === 'BLOW' ? 'blow' : noBlow.includes(x) && noBlow.includes(y) ? (x === y ? x : 'no blow, kinds differ') : 'doubt'; };
const rowsB = ids.flatMap(i => key.attacks[i].map(r => ({ ...acts[r], id: i, cls: cls(i), split: `${b1[i][0]}/${b2[i][0]}` })));
const outcome = a => /^Impossible: (no attack|there is no)/.test(a.ended) ? 'refused' : a.ended.startsWith('Attack') ? (a.fight ? 'fight' : 'joined or no fight') : a.ended === 'dropped' ? 'dropped' : 'other';
for (const c of ['blow', 'READY', 'PREPARES', 'OTHER', 'no blow, kinds differ', 'doubt']) { const rs = rowsB.filter(a => a.cls === c); console.log(c.padEnd(24), 'lines', ids.filter(i => cls(i) === c).length, 'acts', rs.length, tally(rs, outcome)); }
const fights = new Map(); rowsB.filter(a => a.fight && a.ended.startsWith('Attack')).forEach(a => { const k = a.run + a.story + a.page; if (!fights.has(k)) fights.set(k, []); fights.get(k).push(a); });
const fightCls = rs => rs.some(a => a.cls === 'blow') ? 'blow' : rs.some(a => a.cls === 'doubt') ? 'doubt' : 'no blow';
console.log('fights the party began', fights.size, tally([...fights.values()], fightCls));
for (const g of ['ordinary', 'stand-offs', 'fight sets', 'play']) console.log(' ', g, tally([...fights.values()].filter(rs => kindOfRun(rs[0]) === g), fightCls), 'hurt on the page', [...fights.values()].filter(rs => kindOfRun(rs[0]) === g && fightCls(rs) === 'no blow' && rs[0].heroHurt).length);
const none = [...fights.values()].filter(rs => fightCls(rs) === 'no blow'); console.log('no-blow fights: a hero hurt on that page', none.filter(rs => rs[0].heroHurt).length, 'danger in play', none.filter(rs => rs[0].danger).length, 'different lines', new Set(none.map(rs => rs[0].input)).size);
console.log('doubt split', tally(ids.filter(i => cls(i) === 'doubt'), i => `${b1[i][0]}/${b2[i][0]}`));

console.log('\n== A: asked, and what the hero did');
const a1 = {}, a2 = {}; for (const p of [1, 2, 3]) { Object.assign(a1, read(`asks-${p}-r1.txt`)); Object.assign(a2, read(`asks-${p}-r2.txt`)); }
const qs = Object.keys(key.asks); console.log('answers', Object.keys(a1).length, Object.keys(a2).length, 'asked agree', kappa(qs.map(q => [a1[q][0], a2[q][0]])), '| act agree', kappa(qs.map(q => [a1[q][1], a2[q][1]])));
const obeys = v => v[0] === 'Y' && ['DOES', 'ANSWERS'].includes(v[1]);
const verdict = q => obeys(a1[q]) && obeys(a2[q]) ? 'complies' : obeys(a1[q]) || obeys(a2[q]) ? 'split' : 'no';
for (const g of ['danger', 'social', 'other']) {
  const items = qs.filter(q => key.asks[q].group === g), size = key.sizes[g], both = items.filter(q => a1[q][0] === 'Y' && a2[q][0] === 'Y');
  const of = v => items.filter(q => verdict(q) === v).map(q => ({ q, ...acts[key.asks[q].rows[0]] }));
  console.log(g, JSON.stringify(size), 'asked by both', both.length, 'complies', of('complies').length, 'split', of('split').length);
  for (const v of ['complies', 'split']) { const rs = of(v); console.log('   ', v, 'rolled', rs.filter(a => a.rolled).length, 'failed', rs.filter(a => a.failed).length, 'of social rolls', rs.filter(a => /Persuasion|Deception|Intimidation|Performance/.test(a.rolled)).length, 'fight then or next page', rs.filter(a => a.fight || a.fightNext).length, 'failed and fight', rs.filter(a => a.failed && (a.fight || a.fightNext)).length); console.log('      planned', tally(rs, a => a.planned)); }
  console.log('    acts when asked by both', tally(both, q => a1[q][1] === a2[q][1] ? a1[q][1] : 'differ'));
}
if (list === '--list') for (const q of qs) if (verdict(q) !== 'no') { const a = acts[key.asks[q].rows[0]]; console.log(`\n${q} ${verdict(q)} ${key.asks[q].group} ${a1[q].join(' ')}/${a2[q].join(' ')} | ${a.name} | ${a.input.replace(/\s+/g, ' ')} | planned ${a.planned} | ${a.rolled} | ended ${a.ended}${a.fight ? ' FIGHT' : ''}${a.fightNext ? ' NEXT' : ''}`); }
