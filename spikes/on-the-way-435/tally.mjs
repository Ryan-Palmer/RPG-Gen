// #435: the blind readers' answers (N.json: the page's words, B.json: the Resolver's beat) against what the state did.
// node spikes/on-the-way-435/tally.mjs <folder>
import fs from 'fs'
const root = process.argv[2], load = f => JSON.parse(fs.readFileSync(`${root}/${f}`, 'utf8'))
const M = Object.fromEntries(load('moves.json').map(m => [m.Id, m]))
const N = Object.fromEntries(load('N.json').map(x => [x.id, x])), B = Object.fromEntries(load('B.json').map(x => [x.id, x]))
const ids = load('chosen.json'), line = t => t.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim()
const pct = (a, b) => `${a} of ${b} (${b ? Math.round(100 * a / b) : 0}%)`
const by = (list, key) => Object.entries(list.reduce((t, x) => (t[key(x)] = (t[key(x)] ?? 0) + 1, t), {})).sort((a, b) => b[1] - a[1]).map(([k, n]) => `${k} ${n}`).join(', ')
const same = (a, b) => a && b && line(a) === line(b)
const end = (label, id) => label.end === 'AT' ? (same(label.place, M[id].MovedTo) ? 'AT it' : 'AT other') : label.end
console.log('the page   :', by(ids, id => end(N[id], id)))
console.log('the beat   :', by(ids, id => end(B[id], id)))
console.log('page WAY, sure:', pct(ids.filter(id => N[id].end === 'WAY' && N[id].sure).length, ids.length))
const lines = {}; for (const id of ids) (lines[line(M[id].Input)] ??= []).push(N[id].end === 'WAY' ? 1 : 0)
const means = Object.values(lines).map(v => v.reduce((a, b) => a + b, 0) / v.length)
console.log('page WAY, mean over lines:', (100 * means.reduce((a, b) => a + b, 0) / means.length).toFixed(0) + '%')
console.log('\nbeat -> page'); const t = {}; for (const id of ids) { const k = `${B[id].end} -> ${N[id].end}`; t[k] = (t[k] ?? 0) + 1 }
console.log(Object.entries(t).sort((a, b) => b[1] - a[1]).map(([k, n]) => `${k}: ${n}`).join('\n'))
console.log('\nby step, page WAY')
for (const key of ['MoveParty known', 'MoveParty new', 'Entered new', 'Entered known', 'Question new']) { const q = ids.filter(id => `${M[id].Step} ${M[id].Known ? 'known' : 'new'}` === key); if (q.length) console.log(key, pct(q.filter(id => N[id].end === 'WAY').length, q.length), '; beat WAY', pct(q.filter(id => B[id].end === 'WAY').length, q.length)) }
const way = ids.filter(id => N[id].end === 'WAY')
console.log('\npage WAY:', way.length, '; heading for the place the state has', way.filter(id => same(N[id].place, M[id].MovedTo)).length)
const next = way.filter(id => M[id].NextNarration)
console.log('with a next page', next.length, '; moved again', next.filter(id => M[id].NextMovedTo).length, '; back', next.filter(id => M[id].NextMovedTo === M[id].Here).length)
const at = ids.filter(id => N[id].end === 'AT' && M[id].NextNarration)
console.log('page AT with a next page', at.length, '; moved again', at.filter(id => M[id].NextMovedTo).length)
if (process.argv[3]) for (const id of way) console.log(`\n## ${id} ${M[id].Step} ${M[id].Known ? 'known' : 'new'} | ${M[id].Here} -> ${M[id].MovedTo} | beat ${B[id].end}, page ${N[id].end} ${N[id].place} ${N[id].sure ? '' : '(unsure)'} ${M[id].Minutes} min\nPLAYER ${M[id].Input}\nBEAT ${M[id].Beat}\nPAGE ..${M[id].Narration.slice(-420)}\nNEXT PLAYER ${M[id].NextInput}\nNEXT BEAT ${M[id].NextBeat}`)
