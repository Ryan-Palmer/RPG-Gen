// Marks 5 to 7 of docs/design/portraits.md, from the page readers' marks (pages.jsonl) and the key: `node score.mjs`.
// Written before any marks were read. A page's value is both readers' marks added; the sign test is one-sided, for "new is worse".
import { readFileSync } from 'node:fs'
const at = name => new URL(name, import.meta.url)
const key = JSON.parse(readFileSync(at('key.json'), 'utf8'))
const marks = readFileSync(at('pages.jsonl'), 'utf8').trim().split('\n').map(line => JSON.parse(line))
const of = (row, arm) => marks.filter(mark => mark.Id === row.Id && mark.Picture === (row.One === arm ? 1 : 2))
for (const row of key) for (const arm of ['head', 'new']) if (of(row, arm).length !== 2) throw new Error(`page ${row.Id} ${arm}`)
const sum = (row, arm, field) => of(row, arm).reduce((total, mark) => total + mark[field], 0)
const choose = (n, k) => (k === 0 ? 1 : (choose(n, k - 1) * (n - k + 1)) / k)
const tail = (worse, better) => { const n = worse + better; let p = 0; for (let k = worse; k <= n; k++) p += choose(n, k); return p / 2 ** n }
console.log('field      head new | new worse, better | p')
for (const field of ['missing', 'extra', 'likeness', 'moment', 'anatomy', 'held', 'state', 'place', 'light', 'style', 'text', 'dull', 'good']) {
  const sign = field === 'good' ? -1 : 1
  const gaps = key.map(row => sign * (sum(row, 'new', field) - sum(row, 'head', field)))
  const worse = gaps.filter(gap => gap > 0).length, better = gaps.filter(gap => gap < 0).length
  const total = arm => key.reduce((all, row) => all + sum(row, arm, field), 0)
  console.log(field.padEnd(10), String(total('head')).padStart(4), String(total('new')).padStart(3), '|', worse, better, '|', tail(worse, better).toFixed(3))
}
const twos = arm => key.flatMap(row => of(row, arm)).filter(mark => mark.held === 2).length
console.log('held marked 2: head', twos('head'), 'new', twos('new'))
// Mark 6: a pair counts when both readers name the same two heroes, once each, in both arms, in the same order as each other.
const heroes = row => row.Cast.filter(id => row.Heroes.includes(id))
if (process.argv.includes('--pages')) for (const row of key) console.log(row.Id, row.Scenario, row.Page, ['head', 'new'].map(arm => arm + ' ' + of(row, arm).map(mark => mark.order.join('-') + ' g' + mark.good + ' ' + mark.note).join(' / ')).join(' || '))
const order = (row, arm) => { const seen = of(row, arm).map(mark => mark.order.map(name => name.toLowerCase()).filter(name => row.Heroes.includes(name)).join()); return seen[0] === seen[1] && seen[0].split(',').length === 2 && new Set(seen[0].split(',')).size === 2 ? seen[0] : null }
const two = key.filter(row => heroes(row).length === 2)
const shown = two.filter(row => order(row, 'head') && order(row, 'new'))
const turned = shown.filter(row => order(row, 'head') === order(row, 'new').split(',').reverse().join())
console.log(`mark 6: ${key.length} pages, ${two.length} give two heroes, ${shown.length} show both in both arms (readers agree), ${turned.length} of them the other way round`)
