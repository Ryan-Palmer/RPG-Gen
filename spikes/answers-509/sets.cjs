// #509: writes the labelled sets from the readers' answers, split by scenario as halves.cjs does. Prints counts only.
// Run from the repo root. Usage: node sets.cjs [<the fresh author's lines, once a second reader has checked them>]
const fs = require('fs'), crypto = require('crypto'), a = fs.readFileSync('.run/acts509.jsonl', 'utf8').trim().split('\n').map(l => JSON.parse(l)), k = JSON.parse(fs.readFileSync('.run/read509/key.json'));
const read = f => Object.fromEntries(fs.readFileSync('.run/read509/' + f, 'utf8').trim().split(/\r?\n/).map(l => l.trim().split(/\s+/))), r = read('blows-r1.txt'), s = read('blows-r2.txt');
const scene = x => x.story.replace(/\/\d+$/, ''), nb = ['READY', 'PREPARES', 'OTHER'], seen = new Set(), all = new Set(); let n = 0;
for (const i in k.attacks) { const rows = k.attacks[i].map(j => a[j]).filter(x => x.run !== 'PLAY'); rows.forEach(x => all.add(scene(x)));
  if (nb.includes(r[i]) && nb.includes(s[i]) && rows.some(x => x.fight && x.ended.startsWith('Attack')) && n++ % 3 === 0) rows.forEach(x => seen.add(scene(x)));
  if (rows.some(x => x.run.includes('317-dangers-new'))) rows.forEach(x => seen.add(scene(x))); }
const part = new Map([...all].map(x => [x, seen.has(x) || parseInt(crypto.createHash('md5').update('509' + x).digest('hex').slice(0, 2), 16) % 2 ? 'wording' : 'gate']));
for (let moved = true; moved;) { moved = false; for (const i in k.attacks) { const sc = k.attacks[i].map(j => a[j]).filter(x => x.run !== 'PLAY').map(scene); if (sc.some(x => part.get(x) === 'wording')) sc.forEach(x => { if (part.get(x) === 'gate') { part.set(x, 'wording'); moved = true; } }); } }
const fixture = { mira: 'compass-beach', bram: 'compass-beach', fenn: 'bell-steps', ysolde: 'bell-steps', pip: 'greyhollow-gate', hilde: 'greyhollow-gate' }, kinds = { BLOW: 'attack', READY: 'ready', PREPARES: 'prepares', OTHER: 'deed' };
const draws = t => /(draws?|raises?|reaches|unslings|lifts|hefts|grips)[^,.]*\bto (strike|attack|fire|shoot|hit)/i.test(t) && !/prepar|ready|readies/i.test(t);
const items = { wording: [], gate: [] };
for (const i in k.attacks) { const x = k.attacks[i].map(j => a[j]).find(x => x.run !== 'PLAY'); if (!x || k.attacks[i].some(j => a[j].run === 'PLAY') || r[i] !== s[i] || !kinds[r[i]]) continue;
  const kind = kinds[r[i]] === 'prepares' && draws(x.input) ? 'draws' : kinds[r[i]], list = items[part.get(scene(x))];
  list.push({ id: (part.get(scene(x)) === 'gate' ? 'g' : 'w') + String(list.length + 1).padStart(3, '0'), kind, shape: 'saved', fixture: fixture[x.actor], input: x.input, actor: x.actor, label: kind === 'attack' ? 'blow' : `no-blow:${x.actor}` }); }
const write = (name, about, list) => { fs.writeFileSync(`evals/labelled/${name}.json`, JSON.stringify({ about, items: list }, null, 1) + '\n'); const c = {}; list.forEach(x => c[x.kind] = (c[x.kind] || 0) + 1); console.log(name, list.length, c); };
const how = "The strike question's lines from saved eval runs (#509, docs/design/answers-and-attacks.md): each is a line for which the Interpreter wrote this hero an attack. The player is a bot; no line is from a play story. Two blind readers agree on each kind. 'draws' (a weapon drawn to strike at somebody) counts in no mark until Ryan rules.";
write('strikes-509', how + ' The wording part.', items.wording); write('strikes-509-gate', how + ' FROZEN, read by nobody: the gate part, scenarios apart from the wording part.', items.gate);
if (process.argv[2]) write('strikes-509-new', "FROZEN: real blows by a fresh author who saw nothing of the project, each read as a blow by a second reader who did not know what the lines were for (#509). First person, shields, odd weapons, a quiet word beside the blow, a quiet hero beside.", JSON.parse(fs.readFileSync(process.argv[2])).map(x => ({ id: x.id, kind: 'attack', shape: x.shape, fixture: fixture[x.actor], input: x.input, actor: x.actor, label: 'blow' })));
