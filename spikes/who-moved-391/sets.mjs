// #384 and #391: writes the frozen sets evals/labelled/who-tune.json and who-gate.json from the readers' answers.
// node spikes/who-moved-391/sets.mjs <folder>. Left out: the pages that stayed UNCLEAR.
import fs from 'fs'
const root = process.argv[2]
const load = f => JSON.parse(fs.readFileSync(`${root}/${f}`, 'utf8'))
const pages = Object.fromEntries(load('pages.json').map(p => [p.Id, p]))
const A = {}, C = Object.fromEntries(load('C.json').map(r => [r.id, r]))
for (let b = 1; b <= 8; b++) for (const r of load(`A-${b}.json`)) A[r.id] = r
for (const half of ['tune', 'gate']) {
  const items = load('chosen.json').filter(c => c.Half === half).sort((a, b) => a.Id < b.Id ? -1 : 1).flatMap(({ Id, Stratum }) => {
    const p = pages[Id], l = C[Id] ?? A[Id]
    if (l.who === 'UNCLEAR') return []
    return [{ id: Id, stratum: Stratum, here: p.Here, hereIs: p.HereIs, exits: p.Exits, places: p.Others, party: p.Party, people: p.People, earlier: p.Earlier, input: p.Input, beat: p.Beat,
      made: p.Made, entered: p.Entered, movedTo: p.MovedTo, byQuestion: !!p.ByQuestion, still: p.Still, who: l.who, where: l.where ?? null, far: l.far ?? null, already: !!l.was, gone: l.gone, settled: Id in C }]
  })
  fs.writeFileSync(`evals/labelled/who-${half}.json`, `{"items":[\n${items.map(i => JSON.stringify(i)).join(',\n')}\n]}\n`)
  console.log(half, items.length)
}
