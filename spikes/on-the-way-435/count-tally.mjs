// #435 section 8: the count from count-labels.json (one reader; the numbers are places in count.md). Whatever has no label is "there".
// node spikes/on-the-way-435/count-tally.mjs <folder> [next]
import fs from 'fs'
const root = process.argv[2], load = f => JSON.parse(fs.readFileSync(f, 'utf8'))
const M = Object.fromEntries(load(`${root}/moves.json`).map(m => [m.Id, m])), L = load('spikes/on-the-way-435/count-labels.json')
const rows = load(`${root}/count-ids.json`).map((id, i) => ({ n: i + 1, m: M[id], kind: Object.keys(L).find(k => L[k].includes(i + 1)) ?? 'there' }))
const kinds = ['there', ...Object.keys(L)]
const show = (name, list) => console.log(name.padEnd(18), String(list.length).padStart(3), kinds.map(k => `${k} ${list.filter(r => r.kind === k).length}`).join(', '))
show('all', rows)
for (const s of ['MoveParty', 'Entered', 'Question']) show(s, rows.filter(r => r.m.Step === s))
show('known place', rows.filter(r => r.m.Known)); show('new place', rows.filter(r => !r.m.Known))
const g = {}; rows.forEach(r => (g[r.m.Input] ??= []).push(r))
for (const k of kinds) console.log('mean over lines', k, (100 * Object.values(g).map(l => l.filter(r => r.kind === k).length / l.length).reduce((a, b) => a + b, 0) / Object.keys(g).length).toFixed(0) + '%')
if (process.argv[3]) for (const r of rows.filter(r => !['there', 'unclear'].includes(r.kind))) console.log(`\n${r.n} ${r.kind} | ${r.m.Here} -> ${r.m.MovedTo}${r.m.NextMovedTo ? ` | next moves to ${r.m.NextMovedTo}` : ''}\n  > ${r.m.NextInput}\n  ${r.m.NextBeat || 'no next page'}`)
