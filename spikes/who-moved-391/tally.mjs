// #384 and #391: the two readers against each other, what a third reader must settle, and the state against the labels.
// node spikes/who-moved-391/tally.mjs <folder>. Prints no page's words, so the gate half stays unread.
import fs from 'fs'
const root = process.argv[2]
const load = f => JSON.parse(fs.readFileSync(`${root}/${f}`, 'utf8'))
const pages = Object.fromEntries(load('pages.json').map(p => [p.Id, p]))
const A = {}, B = {}
for (let b = 1; b <= 8; b++) { for (const r of load(`A-${b}.json`)) A[r.id] = r; for (const r of load(`B-${b}.json`)) B[r.id] = r }
const chosen = load('chosen.json')
const settled = fs.existsSync(`${root}/C.json`) ? Object.fromEntries(load('C.json').map(r => [r.id, r])) : {}
const kind = w => w === 'ALL' || w === 'NOBODY' || w === 'UNCLEAR' ? w : 'ONE'
const cross = {}
let same = 0, goneSame = 0
const open = []
for (const { Id } of chosen) {
  const a = A[Id], b = B[Id]
  if (!a || !b) { console.log('missing', Id); continue }
  const k = `${kind(a.who)}/${kind(b.who)}`; cross[k] = (cross[k] ?? 0) + 1
  const names = r => [...r.gone].sort().join()
  if (a.who === b.who) same++
  if (names(a) === names(b)) goneSame++
  if (a.who !== b.who || a.who === 'UNCLEAR' || names(a) !== names(b)) open.push(Id)
}
console.log(cross); console.log(`who the same ${same} of ${chosen.length}; gone the same ${goneSame}; to settle ${open.length}`)
fs.writeFileSync(`${root}/open.json`, JSON.stringify(open))
const label = id => settled[id] ?? (open.includes(id) ? null : A[id])
const state = p => p.MovedTo ? 'moved' : 'not moved'
for (const stratum of ['random', 'moved', 'still', 'sign', 'words']) for (const half of ['tune', 'gate']) {
  const c = {}
  for (const { Id, Stratum, Half } of chosen) if (Stratum === stratum && Half === half) { const l = label(Id); const k = l ? kind(l.who) + (kind(l.who) === 'ONE' ? (l.far ? ' far' : ' near') : '') + (l.was ? ' was' : '') : 'open'; c[k] = (c[k] ?? 0) + 1 }
  console.log(stratum, half, JSON.stringify(c))
}
const people = {}
for (const { Id, Stratum } of chosen) { const l = label(Id), p = pages[Id]; if (l && p.People.length) for (const name of p.People) { const k = `${Stratum} | ${l.gone.includes(name) ? 'gone' : 'stays'} | op ${p.Still.includes(name) ? 'to where they are' : 'none or elsewhere'}`; people[k] = (people[k] ?? 0) + 1 } }
console.log(people)
