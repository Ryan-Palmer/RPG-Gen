// Gemma's part of the redraw's marks (docs/design/picture-match.md section 3): `node score-judge.mjs <runs folder> <head-a> <head-b> <new-a> <new-b>`.
// M2: covered pages Gemma calls OUTSIDE (`inside.jsonl`). M4: `images judge` Shown on pages, over the people both arms draw, yes at 0.5 as the eval counts it.
// Written before the new arm's answers were in.
import { readFileSync } from 'node:fs'
const [root, headA, headB, newA, newB] = process.argv.slice(2)
const lines = (run, file) => readFileSync(`${root}/${run}/${file}`, 'utf8').trim().split('\n').map(line => JSON.parse(line))
const runs = { head: [headA, headB], new: [newA, newB] }
const frozen = readFileSync(new URL('../../evals/images/setting.jsonl', import.meta.url), 'utf8').trim().split('\n').map(line => JSON.parse(line))
const key = row => `${row.Scenario}/${row.Page?.Number ?? row.Page}`
const covered = new Set(frozen.filter(row => row.Page.Setting?.UnderSky === false).map(key))
const inside = arm => new Map(lines(runs[arm][0], 'inside.jsonl').map(row => [key(row), row]))
const [headIn, newIn] = [inside('head'), inside('new')]
if (headIn.size !== newIn.size || [...headIn.keys()].some(page => !newIn.has(page))) throw new Error('the arms\' inside answers are not on the same pages')
const pages = [...headIn.keys()].filter(page => covered.has(page))
const unsure = [headIn, newIn].map(arm => pages.filter(page => arm.get(page).Mass < 0.5).length)
if (unsure.some(count => count > 0)) console.log(`   without a clear first word (Mass under 0.5): head ${unsure[0]}, new ${unsure[1]}`)
const open = arm => pages.filter(page => arm.get(page).Shares.OUTSIDE > 0.5)
const [headOpen, newOpen] = [open(headIn), open(newIn)]
console.log(`M2 open sky, ${pages.length} covered pages: head ${headOpen.length}, new ${newOpen.length} (${newOpen.join(' ') || 'none'})`)
console.log(`   in new and not in head: ${newOpen.filter(page => !headOpen.includes(page)).join(' ') || 'none'}`)
const cast = arm => new Map(runs[arm].flatMap(run => lines(run, 'drawn.jsonl')).map(row => [key(row), row.Cast]))
const [headCast, newCast] = [cast('head'), cast('new')]
const shown = arm => new Map(runs[arm].flatMap(run => lines(run, 'judged.jsonl')).filter(({ Question: q }) =>
  q.Kind === 'Shown' && !q.Control && q.Image.startsWith('pages/') && [headCast, newCast].every(casts => casts.get(key(q))?.includes(q.Character)))
  .map(row => [`${key(row.Question)}/${row.Question.Character}/${row.Question.Attribute}`, row.P]))
const [headShown, newShown] = [shown('head'), shown('new')]
const both = [...headShown.keys()].filter(item => newShown.has(item))
console.log(`M4 Shown: head ${headShown.size} items, new ${newShown.size}, in both ${both.length}; without an answer head ${both.filter(i => headShown.get(i) == null).length}, new ${both.filter(i => newShown.get(i) == null).length}`)
const rate = arm => 100 * both.filter(item => arm.get(item) >= 0.5).length / both.length
console.log(`M4 Shown yes: head ${rate(headShown).toFixed(1)}%, new ${rate(newShown).toFixed(1)}%, change ${(rate(newShown) - rate(headShown)).toFixed(1)} points (at most 3 down)`)
const moved = (from, to) => both.filter(item => from.get(item) >= 0.5 && to.get(item) < 0.5)
console.log(`   lost ${moved(headShown, newShown).length}, gained ${moved(newShown, headShown).length}`)
