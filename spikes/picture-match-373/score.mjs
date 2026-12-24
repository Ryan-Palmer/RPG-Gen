// The redraw's marks from the readers (docs/design/picture-match.md section 3): `node score.mjs <pack folder> [--pages]`.
// Written before any marks were read. `opensky` is the readers' own look at M2's second half, which Gemma's `inside` decides.
import { readFileSync } from 'node:fs'
const [folder, pagesToo] = process.argv.slice(2)
const lot = JSON.parse(readFileSync(new URL('redraw.json', import.meta.url)))
const marks = ['a1', 'a2', 'b1', 'b2'].flatMap(name =>
  JSON.parse(readFileSync(`${folder}/marks-${name}.json`, 'utf8')).map(mark => ({ ...mark, Reader: name[0] })))
const of = (arm, row) => marks.filter(mark => mark.Id === row.Id && mark.Picture === (row.One === arm ? 1 : 2))
for (const row of lot) for (const arm of ['head', 'new']) if (of(arm, row).length !== 2) throw new Error(`page ${row.Id} ${arm}: ${of(arm, row).length} marks`)
const all = (arm, rows) => rows.flatMap(row => of(arm, row))
const faults = (arm, rows, key, least) => all(arm, rows).filter(mark => mark[key] >= least).length
const mean = (arm, rows, key) => all(arm, rows).reduce((sum, mark) => sum + mark[key], 0) / (2 * rows.length)
const line = (title, test) => console.log(`${title}: head ${test('head')}, new ${test('new')}`)
const outdoor = lot.filter(row => row.UnderSky), covered = lot.filter(row => row.UnderSky === false)
const look = lot.filter(row => row.LosesLook), hero = lot.filter(row => row.LosesHero)
const pair = (rows, key) => arm => `${faults(arm, rows, key, 1)} (${faults(arm, rows, key, 2)} of 2)`
line(`M1 light, ${outdoor.length} outdoor pages, of ${2 * outdoor.length}`, pair(outdoor, 'light'))
line(`M2 place, ${look.length} pages that lose the look`, pair(look, 'place'))
line(`M2 open sky, ${covered.length} covered pages, both readers`, arm => covered.filter(row => of(arm, row).every(mark => mark.opensky)).map(row => row.Id).join(' ') || 'none')
line(`M3 a 2 for missing or extra, ${hero.length} pages that lose a hero`, arm => all(arm, hero).filter(mark => mark.missing === 2 || mark.extra === 2).length)
line('M3 missing / extra apart', arm => `${pair(hero, 'missing')(arm)} / ${pair(hero, 'extra')(arm)}`)
line('M3 missing 2 from both', arm => hero.filter(row => of(arm, row).every(mark => mark.missing === 2)).map(row => row.Id).join(' ') || 'none')
line('M4 likeness mean', arm => mean(arm, lot, 'likeness').toFixed(3))
line('M5 style 2s', arm => faults(arm, lot, 'style', 2))
line('M6 good mean', arm => mean(arm, lot, 'good').toFixed(3))
line('M6 moment 2s', arm => faults(arm, lot, 'moment', 2))
for (const key of ['light', 'place', 'missing', 'extra', 'moment', 'likeness', 'style']) line(`all pages, ${key}`, pair(lot, key))
for (const [title, rows] of [['outdoor', outdoor], ['covered', covered], ['loses look', look], ['loses hero', hero]]) line(`good, ${title}`, arm => mean(arm, rows, 'good').toFixed(2))
if (pagesToo) for (const row of lot) for (const arm of ['head', 'new']) console.log(row.Id, row.Scenario, row.Page, arm, of(arm, row).map(mark => `${mark.Reader}:${mark.good} ${mark.note}`).join(' | '))
