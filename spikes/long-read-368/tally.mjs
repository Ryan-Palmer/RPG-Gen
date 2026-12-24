// #368: counts over the settled rows. node spikes/long-read-368/tally.mjs <digest folder>
import fs from 'fs'
const root = process.argv[2], stories = fs.readdirSync(root).filter(n => /^R\d\d$/.test(n)).sort()
const rows = [], pagesOf = {}
for (const s of stories) {
  pagesOf[s] = fs.readdirSync(`${root}/${s}/shown`).length
  if (!fs.existsSync(`${root}/${s}/settled.json`)) { console.log('missing', s); continue }
  for (const r of JSON.parse(fs.readFileSync(`${root}/${s}/settled.json`, 'utf8'))) rows.push({ s, ...r })
}
const kept = rows.filter(r => r.Kept), told = kept.filter(r => r.Type !== 'M'), P = kept.filter(r => r.Type === 'P')
const pct = (a, b) => b ? `${a}/${b} (${Math.round(100 * a / b)}%)` : '0/0'
const by = (list, key) => Object.entries(list.reduce((m, r) => (m[r[key]] = (m[r[key]] ?? 0) + 1, m), {})).sort((a, b) => b[1] - a[1]).map(([k, n]) => `${k} ${n}`).join(', ')
console.log(`${stories.length} stories, ${Object.values(pagesOf).reduce((a, b) => a + b, 0)} turn pages`)
console.log('rows', rows.length, 'kept', kept.length, '| both found, of all', pct(rows.filter(r => r.FoundBy === 'AB').length, rows.length), 'of kept', pct(kept.filter(r => r.FoundBy === 'AB').length, kept.length))
for (const w of [1, 2, 3]) console.log(` weight ${w} kept: both found`, pct(kept.filter(r => r.Weight === w && r.FoundBy === 'AB').length, kept.filter(r => r.Weight === w).length))
for (const x of ['A', 'B', 'AB']) console.log(` found by ${x}: kept`, pct(kept.filter(r => r.FoundBy === x).length, rows.filter(r => r.FoundBy === x).length))
console.log('type', by(kept, 'Type'), '| weight', by(kept, 'Weight'))
const bands = (list, only) => [0, 1, 2, 3, 4, 5].map(b => {
  const ss = stories.filter(only), n = ss.reduce((t, s) => t + Math.max(0, Math.min(10, pagesOf[s] - 10 * b)), 0)
  const h = list.filter(r => ss.includes(r.s) && Math.floor((Math.max(1, r.Page) - 1) / 10) === b).length
  return n ? `${(10 * h / n).toFixed(1)} (${h})` : '-'
}).join(' | ')
for (const [name, list] of [['P and W', told], ['P only', P], ['P and W, weight 2-3', told.filter(r => r.Weight > 1)], ['weight 3', told.filter(r => r.Weight > 2)]]) {
  console.log(`per ten pages, ${name}: all   ${bands(list, () => true)}`)
  console.log(`   the ${stories.filter(s => pagesOf[s] >= 59).length} stories of 60: ${bands(list, s => pagesOf[s] >= 59)}`)
}
for (const [name, list] of [['told (P, W)', told], ['told, weight 2-3', told.filter(r => r.Weight > 1)], ['P only', P], ['M', kept.filter(r => r.Type === 'M')]]) {
  console.log(`\n${name}: ${list.length}\n cause: ${by(list, 'Cause')}\n entered by: ${by(list, 'EnteredBy')}\n subject: ${by(list, 'Subject')}`)
  console.log(' the last page held it and it was not shown:', pct(list.filter(r => r.LastPage).length, list.length))
}
console.log('\nby story (told per ten pages):', stories.map(s => `${s} ${(10 * told.filter(r => r.s === s).length / pagesOf[s]).toFixed(1)}`).join(', '))
