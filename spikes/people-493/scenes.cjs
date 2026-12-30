// #493: the reader's scenes: every one that the question moves, and as many that it does not, mixed; the key apart.
// node scenes.cjs <set.jsonl> <odds.jsonl> <out folder>
const fs = require('fs'), crypto = require('crypto');
const [set, odds, out] = process.argv.slice(2);
const read = f => fs.readFileSync(f, 'utf8').trim().split('\n').map(JSON.parse);
const by = Object.fromEntries(read(set).map(x => [x.Id, x]));
const hash = s => crypto.createHash('md5').update(s).digest('hex');
const all = read(odds).map(o => ({ ...by[o.Id], sure: o.Odds.length > 0 && o.Odds.every(m => m && m.With >= 0.95), odds: o.Odds }));
const moved = all.filter(x => x.sure), rest = all.filter(x => !x.sure).sort((a, b) => hash(a.Id) < hash(b.Id) ? -1 : 1).slice(0, Math.max(moved.length, 20));
const scenes = [...moved, ...rest].sort((a, b) => hash('s' + a.Id) < hash('s' + b.Id) ? -1 : 1);
fs.writeFileSync(out + '/scenes.md', scenes.map(x => `## ${x.Id}\nPERSON: ${x.Who}. HEROES: ${x.Heroes}\n[player] ${x.Input}\nTHE PAGE BEFORE: ${x.Before}\nTHE PLAN: ${x.Beat}\nTHE PAGE: ${x.Text}\n`).join('\n'));
fs.writeFileSync(out + '/key.tsv', scenes.map(x => [x.Id, x.Kind, x.sure ? 'MOVED' : 'not', x.Run, x.Story, x.Page, x.Who, x.odds.map(m => m ? m.With.toFixed(2) : '-').join('/')].join('\t')).join('\n'));
const n = k => `${moved.filter(x => x.Kind == k).length} of ${all.filter(x => x.Kind == k).length}`;
console.log('asked', all.length, 'moved SHORT', n('SHORT'), 'BEAT', n('BEAT'), 'scenes', scenes.length);
