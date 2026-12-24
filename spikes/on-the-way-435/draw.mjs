// #435: draws the pages to be written again (docs/design/on-the-way.md section 6), from harvest.fsx's moves.json and the blind labels of
// #391's beats. tune.json comes from the 170 pages that have been read; set.json from the others. Run once, before any run.
// node spikes/on-the-way-435/draw.mjs <folder>
import fs from 'fs'
const root = process.argv[2], load = f => JSON.parse(fs.readFileSync(`${root}/${f}`, 'utf8'))
let seed = 4350
const random = () => { seed = (seed * 1103515245 + 12345) % 2147483648; return seed / 2147483648 }
const shuffle = list => { const a = [...list]; for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(random() * (i + 1)); [a[i], a[j]] = [a[j], a[i]] } return a }
const line = t => t.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim()
const moves = load('moves.json'), read = new Set(load('chosen.json'))
const byWords = new Map(moves.map(m => [m.Input + '|' + m.Beat, m]))
const draw = (list, count, perLine) => { const taken = {}; return shuffle(list).filter(x => (taken[line(x.m.Input)] = (taken[line(x.m.Input)] ?? 0) + 1) <= perLine).slice(0, count) }
const free = ['who-tune', 'who-gate', 'who-gate-more'].flatMap(f => JSON.parse(fs.readFileSync(`evals/labelled/${f}.json`, 'utf8')).items)
  .filter(i => i.movedTo && i.movedTo !== i.here)
  .map(i => ({ m: byWords.get(i.input + '|' + i.beat), group: i.who === 'ALL' ? (i.where === 'ROAD' ? 'road' : 'there') : 'held' }))
  .filter(x => x.m && !read.has(x.m.Id))
const of = (list, group) => list.filter(x => x.group === group)
const set = [...draw(of(free, 'road'), 18, 2), ...draw(of(free, 'there'), 16, 1), ...draw(of(free, 'held'), 22, 1)]
const known = Object.fromEntries(moves.map(m => [m.Id, m]))
const labelled = load('B.json').map(l => ({ m: known[l.id], group: l.end === 'WAY' ? 'road' : l.end === 'AT' ? 'there' : l.end === 'UNCLEAR' ? 'none' : 'held' }))
const tune = [...draw(of(labelled, 'road'), 12, 1), ...draw(of(labelled, 'there'), 6, 1), ...draw(of(labelled, 'held'), 6, 1)]
for (const [name, list] of [['tune', tune], ['set', set]]) {
  const rows = list.map(({ m, group }) => ({ Id: m.Id, Run: m.Run, Story: m.Story, Page: m.Page, Group: group, Place: m.MovedTo }))
  fs.writeFileSync(`spikes/on-the-way-435/${name}.json`, `[\n${rows.map(r => JSON.stringify(r)).join(',\n')}\n]\n`)
  console.log(name, rows.length, ['road', 'there', 'held'].map(g => `${g} ${list.filter(x => x.group === g).length} of ${new Set(list.filter(x => x.group === g).map(x => line(x.m.Input))).size} lines`).join(', '))
}
