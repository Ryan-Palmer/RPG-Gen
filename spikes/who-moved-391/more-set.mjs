// #391: writes evals/labelled/who-gate-more.json, the pages of more.mjs that both blind readers labelled alike and clearly.
// node spikes/who-moved-391/more-set.mjs <folder>
import fs from 'fs'
const root = process.argv[2]
const load = f => JSON.parse(fs.readFileSync(`${root}/${f}`, 'utf8'))
const pages = Object.fromEntries(load('pages.json').map(p => [p.Id, p]))
const reader = r => Object.fromEntries([...load(`${r}-1.json`), ...load(`${r}-2.json`)].map(l => [l.id, l]))
const A = reader('MA'), B = reader('MB')
const items = load('more.json').sort().filter(id => A[id].who === B[id].who && A[id].who !== 'UNCLEAR').map(id => {
  const p = pages[id], l = A[id]
  return { id, stratum: 'moved', here: p.Here, hereIs: p.HereIs, exits: p.Exits, places: p.Others, party: p.Party, people: p.People, earlier: p.Earlier, input: p.Input, beat: p.Beat,
    made: p.Made, entered: p.Entered, movedTo: p.MovedTo, byQuestion: false, still: p.Still, who: l.who, where: l.where ?? null, far: l.far ?? null, already: !!l.was, gone: l.gone, settled: false }
})
fs.writeFileSync('evals/labelled/who-gate-more.json', `{"items":[\n${items.map(i => JSON.stringify(i)).join(',\n')}\n]}\n`)
const line = t => t.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim()
const kind = w => ['ALL', 'NOBODY'].includes(w) ? w : 'ONE'
const gate = JSON.parse(fs.readFileSync('evals/labelled/who-gate.json', 'utf8')).items.filter(i => i.movedTo && i.movedTo !== i.here && !i.byQuestion)
for (const [name, list] of [['gate', gate], ['more', items], ['together', [...gate, ...items]]])
  console.log(name, list.length, ['ALL', 'ONE', 'NOBODY'].map(w => { const q = list.filter(i => kind(i.who) === w); return `${w} ${q.length} (${new Set(q.map(i => line(i.input))).size} lines)` }).join(', '))
