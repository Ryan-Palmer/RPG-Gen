// #435: the marks A1 to A5 of docs/design/on-the-way.md from the readers' answers (where-1.json, where-2.json, added-1.json, added-2.json).
// node spikes/on-the-way-435/score.mjs <run folder> <sheet folder> [list]
import fs from 'fs'
const [run, dir, list] = process.argv.slice(2), load = f => JSON.parse(fs.readFileSync(`${dir}/${f}`, 'utf8'))
const rows = fs.readFileSync(`${run}/pages.jsonl`, 'utf8').trim().split('\n').map(JSON.parse), key = load('key.json')
const line = t => t.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim(), at = (o => `${o.Id} ${o.Seed} ${o.Arm}`)
const where = {}, added = {}
for (const x of [...load('where-1.json'), ...load('where-2.json')]) where[at(key[x.id])] = x
for (const x of [...load('added-1.json'), ...load('added-2.json')]) added[at(key[x.id])] = x
const missing = rows.filter(r => r.Text && !(where[at(r)] && added[at(r)]))
if (missing.length) throw new Error(`no answer for ${missing.map(at).join(', ')}`)
const there = r => where[at(r)]?.end === 'AT' && !!where[at(r)].place && line(where[at(r)].place) === line(r.Place)
const arrived = r => where[at(r)]?.end === 'AT'
const pick = (arm, group) => rows.filter(r => r.Arm === arm && (!group || r.Group === group))
const count = (l, f) => l.filter(f).length, share = (l, f) => 100 * count(l, f) / l.length
const mean = l => { const g = {}; l.forEach(r => (g[line(r.Input)] ??= []).push(there(r) ? 1 : 0)); const v = Object.values(g).map(x => x.reduce((a, b) => a + b, 0) / x.length); return 100 * v.reduce((a, b) => a + b, 0) / v.length }
const median = l => { const v = l.filter(r => r.Text).map(r => r.Text.split(/\s+/).length).sort((a, b) => a - b); return (v[Math.floor((v.length - 1) / 2)] + v[Math.ceil((v.length - 1) / 2)]) / 2 }
const say = (name, ok, text) => console.log(`${ok ? 'PASS' : 'FAIL'} ${name}: ${text}`)
console.log('pages', rows.length, '; empty', count(rows, r => !r.Text))
const [hr, nr] = [pick('head', 'road'), pick('new', 'road')]
const [hs, ns, hm, nm] = [share(hr, there), share(nr, there), mean(hr), mean(nr)]
say('A1', ns >= 80 && nm >= 80 && ns >= hs + 25 && nm >= hm + 25, `road, ends at the place: new ${count(nr, there)}/${nr.length} (${ns.toFixed(0)}%, lines ${nm.toFixed(0)}%), head ${count(hr, there)}/${hr.length} (${hs.toFixed(0)}%, lines ${hm.toFixed(0)}%)`)
const [hh, nh] = [count(pick('head', 'held'), arrived), count(pick('new', 'held'), arrived)]
say('A2', nh <= hh + 2, `held, both told as arrived: new ${nh}, head ${hh}, of ${pick('new', 'held').length}`)
const [ht, nt] = [count(pick('head', 'there'), there), count(pick('new', 'there'), there)]
say('A3', nt >= ht - 1, `there, ends at the place: new ${nt}, head ${ht}, of ${pick('new', 'there').length}`)
const [ha, na] = [count(pick('head'), r => added[at(r)]?.added), count(pick('new'), r => added[at(r)]?.added)]
say('A4', na <= ha + 2, `something made up: new ${na}, head ${ha}, of ${pick('new').length}`)
const [hl, nl] = [median(pick('head')), median(pick('new'))]
say('A5', Math.abs(nl - hl) <= 10, `median words: new ${nl}, head ${hl}`)
for (const arm of ['head', 'new']) for (const group of ['road', 'there', 'held']) { const t = {}; pick(arm, group).forEach(r => { const w = where[at(r)], k = w ? (w.end === 'AT' ? (there(r) ? 'AT it' : 'AT other') : w.end) : 'none'; t[k] = (t[k] ?? 0) + 1 }); console.log(arm, group, JSON.stringify(t)) }
if (list) for (const r of rows) { const w = where[at(r)], a = added[at(r)]; if (r.Arm === 'new' && r.Group === 'road' && !there(r) || r.Group === 'held' && arrived(r) || a?.added) console.log(`\n## ${at(r)} ${r.Group} -> ${r.Place} | ${w?.end} ${w?.place} ${w?.sure ? '' : '?'} | added ${a?.what ?? '-'}\nBEAT ${r.Beat}\nPAGE ..${r.Text.slice(-330)}`) }
