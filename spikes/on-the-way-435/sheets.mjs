// #435: the written pages as arm-blind sheets, mixed, in halves; all versions of one page go to the same reader. key.json says which is which.
// node spikes/on-the-way-435/sheets.mjs <run folder> <moves.json> <sheet folder>
import fs from 'fs'
const [run, movesFile, out] = process.argv.slice(2)
let seed = 4350
const random = () => { seed = (seed * 1103515245 + 12345) % 2147483648; return seed / 2147483648 }
const shuffle = list => { const a = [...list]; for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(random() * (i + 1)); [a[i], a[j]] = [a[j], a[i]] } return a }
const moves = Object.fromEntries(JSON.parse(fs.readFileSync(movesFile, 'utf8')).map(m => [m.Id, m]))
const rows = fs.readFileSync(`${run}/pages.jsonl`, 'utf8').trim().split('\n').map(JSON.parse)
const pages = shuffle([...new Set(rows.map(r => r.Id))]), half = Object.fromEntries(pages.map((id, i) => [id, i % 2 + 1]))
const places = Object.fromEntries(pages.map(id => [id, shuffle([...new Set([rows.find(r => r.Id === id).Place, ...moves[id].Others, ...moves[id].Made])]).join('; ')]))
const key = {}
fs.mkdirSync(out, { recursive: true })
for (const [prefix, name, body] of [
  ['n', 'where', r => [`HEROES: ${r.Party.join(', ')}`, `BEFORE: ${r.Here}. ${r.HereIs}`, `PLACES: ${places[r.Id]}`, `PLAYER: ${r.Input}`, `TEXT: ${r.Text}`]],
  ['x', 'added', r => [`PLAYER: ${r.Input}`, `BEAT: ${r.Beat}`, `FACTS:\n${r.Facts.map(f => `- ${f}`).join('\n')}`, `PAGE: ${r.Text}`]]]) {
  const mixed = shuffle(rows.filter(r => r.Text)).map((r, i) => [`${prefix}${String(i + 1).padStart(3, '0')}`, r])
  for (const [id, r] of mixed) key[id] = { Id: r.Id, Seed: r.Seed, Arm: r.Arm }
  for (const h of [1, 2]) {
    const mine = mixed.filter(([, r]) => half[r.Id] === h)
    fs.writeFileSync(`${out}/${name}-${h}.md`, mine.map(([id, r]) => [`## ${id}`, ...body(r)].join('\n')).join('\n\n'))
    console.log(name, h, mine.length)
  }
}
fs.writeFileSync(`${out}/key.json`, JSON.stringify(key))
