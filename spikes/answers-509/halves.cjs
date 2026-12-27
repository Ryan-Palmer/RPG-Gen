// #509: splits the attack lines into a wording part and a gate part by scenario (a story without its seed), never by line:
// runs replay the same scenes. Every scenario of which I had printed a line, or that shares a line with one, goes to the wording part.
// Run from the repo root, after acts.fsx and the readers; paths are fixed to .run. Prints counts only.
const fs = require('fs'), crypto = require('crypto'), a = fs.readFileSync('.run/acts509.jsonl', 'utf8').trim().split('\n').map(l => JSON.parse(l)), k = JSON.parse(fs.readFileSync('.run/read509/key.json'));
const read = f => Object.fromEntries(fs.readFileSync('.run/read509/' + f, 'utf8').trim().split(/\r?\n/).map(l => l.trim().split(/\s+/))), r = read('blows-r1.txt'), s = read('blows-r2.txt');
const scene = x => x.story.replace(/\/\d+$/, ''), nb = ['READY', 'PREPARES', 'OTHER'], seen = new Set(), all = new Set(); let n = 0;
for (const i in k.attacks) { const rows = k.attacks[i].map(j => a[j]).filter(x => x.run !== 'PLAY'); rows.forEach(x => all.add(scene(x)));
  if (nb.includes(r[i]) && nb.includes(s[i]) && rows.some(x => x.fight && x.ended.startsWith('Attack')) && n++ % 3 === 0) rows.forEach(x => seen.add(scene(x)));
  if (rows.some(x => x.run.includes('317-dangers-new'))) rows.forEach(x => seen.add(scene(x))); }
const part = new Map([...all].map(x => [x, seen.has(x) || parseInt(crypto.createHash('md5').update('509' + x).digest('hex').slice(0, 2), 16) % 2 ? 'wording' : 'gate']));
for (let moved = true; moved;) { moved = false; for (const i in k.attacks) { const sc = k.attacks[i].map(j => a[j]).filter(x => x.run !== 'PLAY').map(scene); if (sc.some(x => part.get(x) === 'wording')) sc.forEach(x => { if (part.get(x) === 'gate') { part.set(x, 'wording'); moved = true; } }); } }
const T = {}; for (const i in k.attacks) { const x = k.attacks[i].map(j => a[j]).find(x => x.run !== 'PLAY'); if (!x) continue; const p = part.get(scene(x)), g = r[i] === s[i] ? r[i] : 'differ'; ((T[p] ??= {})[g] ??= { lines: 0, scenes: new Set() }).lines++; T[p][g].scenes.add(scene(x)); }
console.log('scenarios', all.size, 'seen', seen.size, 'gate', [...part.values()].filter(x => x === 'gate').length); for (const p in T) for (const g in T[p]) console.log(p, g, T[p][g].lines, 'lines from', T[p][g].scenes.size, 'scenarios');
const other = {}; a.filter(x => x.planned.startsWith('Attack') && x.fight && !/PLAY|317-dangers|-492-|-(400|398|297)-/.test(x.run)).forEach(x => { const g = x.run.replace(/^\d+-\d+-/, '').split('-')[0]; other[g] = (other[g] || 0) + 1; }); console.log('other runs (acts)', JSON.stringify(other));
