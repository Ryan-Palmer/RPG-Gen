// The one more check of #378 (docs/design/portraits.md section 2d): `node check.mjs [folder]` reads check-key.json and check.jsonl there (default: here).
// Written before any drawing. In check-key.json `Same` says that the two pictures of a page are the same to the pixel: such a page is left out.
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
const folder = process.argv[2] ?? import.meta.dirname
const key = JSON.parse(readFileSync(join(folder, 'check-key.json'), 'utf8'))
const marks = readFileSync(join(folder, 'check.jsonl'), 'utf8').trim().split('\n').map(line => JSON.parse(line))
const value = (row, arm, fields) => {
  const own = marks.filter(mark => mark.Id === row.Id && mark.Picture === (row.One === arm ? 1 : 2))
  if (own.length !== 2) throw new Error(`page ${row.Id} ${arm}: ${own.length} marks`)
  return own.reduce((sum, mark) => sum + fields.reduce((all, field) => { if (![0, 1, 2].includes(mark[field])) throw new Error(`page ${row.Id}: ${field}`); return all + mark[field] }, 0), 0)
}
if (key.some(row => typeof row.Same !== 'boolean')) throw new Error('Same is missing')
const pairs = key.filter(row => !row.Same)
const compare = fields => {
  const gaps = pairs.map(row => [row, value(row, 'new', fields) - value(row, 'head', fields)])
  return { worse: gaps.filter(([, gap]) => gap > 0).map(([row]) => row.Id), better: gaps.filter(([, gap]) => gap < 0).map(([row]) => row.Id) }
}
const both = compare(['moment', 'actor'])
console.log(`${key.length} pages, ${pairs.length} pairs differ`)
console.log(`moment + actor: worse ${both.worse.length} (${both.worse.join(' ')}), better ${both.better.length} (${both.better.join(' ')})`)
console.log(pairs.length < 12 ? 'TOO FEW PAIRS' : both.worse.length <= both.better.length + 1 ? 'PASS' : 'FAIL')
for (const field of ['moment', 'actor']) { const one = compare([field]); console.log(`  ${field} alone: worse ${one.worse.length}, better ${one.better.length}`) }
