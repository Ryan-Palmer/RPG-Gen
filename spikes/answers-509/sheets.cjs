// #509: the blind readers' sheets, drawn by a fixed order (a hash) from acts.fsx's output. Usage: node sheets.cjs <acts.jsonl> <folder>
// attacks.md: each different (hero, line) that the plan made an attack. asks-<n>.md: a sample of acts beside other people,
// with the page before; the sheet does not say what was planned or rolled. key.json joins them back.
const fs = require('fs'), crypto = require('crypto');
const [, , source, out] = process.argv;
const acts = fs.readFileSync(source, 'utf8').trim().split('\n').map(line => JSON.parse(line));
const hash = text => crypto.createHash('md5').update('509' + text).digest('hex');
const distinct = (rows, key) => { const seen = new Map(); rows.forEach(row => { const k = key(row); if (!seen.has(k)) seen.set(k, []); seen.get(k).push(row); }); return [...seen.entries()].sort((a, b) => hash(a[0]) < hash(b[0]) ? -1 : 1); };
const flat = text => text.replace(/\s+/g, ' ').trim();
const key = { attacks: {}, asks: {}, sizes: {} };

const attacks = distinct(acts.filter(act => act.planned.startsWith('Attack')), act => act.actor + '|' + act.input);
fs.writeFileSync(out + '/attacks.md', attacks.map(([k, rows], i) => { key.attacks['K' + (i + 1)] = rows.map(row => acts.indexOf(row)); return `K${i + 1} | ${rows[0].name} | ${flat(rows[0].input)}`; }).join('\n') + '\n');

const social = act => /Persuasion|Deception|Intimidation|Performance/.test(act.planned);
const beside = acts.filter(act => act.people && !act.planned.startsWith('Attack'));
const groups = { danger: [beside.filter(act => act.danger), 120], social: [beside.filter(act => !act.danger && social(act)), 240], other: [beside.filter(act => !act.danger && !social(act)), 120] };
let items = [];
for (const [name, [rows, take]] of Object.entries(groups)) {
  const all = distinct(rows, act => act.before + '|' + act.input + '|' + act.actor);
  key.sizes[name] = { acts: rows.length, different: all.length, drawn: Math.min(take, all.length) };
  all.slice(0, take).forEach(([k, rows]) => items.push([name, k, rows]));
}
items.sort((a, b) => hash('x' + a[1]) < hash('x' + b[1]) ? -1 : 1);
const parts = [[], [], []];
items.forEach(([name, , rows], i) => { const id = 'Q' + (i + 1); key.asks[id] = { group: name, rows: rows.map(row => acts.indexOf(row)) };
  parts[i % 3].push(`## ${id}\nPeople there: ${rows[0].people}\nPage before: ${flat(rows[0].before)}\nThe player wrote: ${flat(rows[0].input)}\nJudge the part of: ${rows[0].name}\n`); });
parts.forEach((part, i) => fs.writeFileSync(`${out}/asks-${i + 1}.md`, part.join('\n')));
fs.writeFileSync(out + '/key.json', JSON.stringify(key));
console.log(attacks.length, JSON.stringify(key.sizes), parts.map(part => part.join('\n').length));
