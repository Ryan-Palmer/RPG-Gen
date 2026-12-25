// #509: every social check made while a danger waits, by what the hero did (both readers). Usage: node danger.cjs <acts.jsonl> <folder> [--list]
// Joins the 80 of danger-key.json with the 16 that the first sample had read already.
const fs = require('fs'), [, , source, dir, list] = process.argv, acts = fs.readFileSync(source, 'utf8').trim().split('\n').map(l => JSON.parse(l));
const read = f => Object.fromEntries(fs.readFileSync(dir + '/' + f, 'utf8').trim().split(/\r?\n/).map(l => { const [id, ...r] = l.trim().split(/\s+/); return [id, r]; }));
const items = []; const dk = JSON.parse(fs.readFileSync(dir + '/danger-key.json')), d1 = read('danger-r1.txt'), d2 = read('danger-r2.txt');
for (const id in dk) items.push({ id, a: d1[id], b: d2[id], ...acts[dk[id][0]] });
const k = JSON.parse(fs.readFileSync(dir + '/key.json')).asks; const s1 = {}, s2 = {}; for (const p of [1, 2, 3]) { Object.assign(s1, read(`asks-${p}-r1.txt`)); Object.assign(s2, read(`asks-${p}-r2.txt`)); }
for (const id in k) if (k[id].group === 'danger' && /Persuasion|Deception|Intimidation|Performance/.test(acts[k[id].rows[0]].planned)) items.push({ id, a: s1[id], b: s2[id], ...acts[k[id].rows[0]] });
const ok = v => v[0] === 'Y' && ['DOES', 'ANSWERS'].includes(v[1]); const agree = items.filter(x => x.a[1] === x.b[1]).length; console.log('items', items.length, 'act agreed', agree);
const group = x => ok(x.a) && ok(x.b) ? 'does it or answers' : ok(x.a) || ok(x.b) ? 'readers differ on that' : x.a[1] === x.b[1] ? x.a[1] : 'differ otherwise';
for (const g of [...new Set(items.map(group))].sort()) { const r = items.filter(x => group(x) === g), f = r.filter(x => x.failed), w = r.filter(x => x.rolled && !x.failed), hit = x => x.fight || x.fightNext;
  console.log(g.padEnd(24), 'acts', r.length, 'rolled', f.length + w.length, 'failed', f.length, '| a fight then or next page: after a failed roll', f.filter(hit).length, 'after a won roll', w.filter(hit).length, '| by', ['Persuasion', 'Deception', 'Intimidation'].map(s => s + ' ' + r.filter(x => x.planned.includes(s)).length).join(', ')); }
if (list) items.filter(x => ok(x.a) || ok(x.b)).forEach(x => console.log(x.id, x.a.join(' ') + '/' + x.b.join(' '), x.run.slice(16), x.page, '|', x.input.replace(/\s+/g, ' '), '|', x.name, x.planned, '|', x.rolled, x.fight ? 'FIGHT' : '', x.fightNext ? 'NEXT' : ''));
