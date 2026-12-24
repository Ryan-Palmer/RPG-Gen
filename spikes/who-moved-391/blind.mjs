// #391: writes evals/labelled/who-blind.json from the writer's labels, where a second reader who never saw them agrees.
// node spikes/who-moved-391/blind.mjs <folder>
import fs from 'fs'
const load = f => { const x = JSON.parse(fs.readFileSync(`${process.argv[2]}/${f}`, 'utf8')); return x.items ?? x }
const second = Object.fromEntries(load('blind-B.json').map(r => [r.id, r]))
const items = load('blind.json')
const kept = items.filter(i => second[i.id].who === i.who)
console.log('agreed on who', kept.length, 'of', items.length, '; where', kept.filter(i => (i.where ?? null) === (second[i.id].where ?? null)).length)
for (const i of kept) if ((i.where ?? null) !== (second[i.id].where ?? null)) console.log(' ', i.id, i.where, '|', second[i.id].where)
fs.writeFileSync('evals/labelled/who-blind.json', `{"items":[\n${kept.map(i => JSON.stringify(i)).join(',\n')}\n]}\n`)
