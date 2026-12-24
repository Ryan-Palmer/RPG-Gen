// #418: saved answers at other cut-offs: "for now" only when both orders give NOW at least this share (no model).
//   node spikes/lasting-418/cutoff.mjs <answers.jsonl>
import fs from 'node:fs'
const rows = fs.readFileSync(process.argv[2], 'utf8').trim().split('\n').map(line => JSON.parse(line))
const of = kind => rows.filter(row => row.a === kind && row.b === kind).map(row => Math.min(...row.odds.map(([l, n]) => n / (l + n || 1))))
const [lasting, now] = [of('lasting'), of('now')]
for (const cut of [0.05, 0.1, 0.2, 0.3, 0.5, 0.6, 0.7, 0.8, 0.9, 0.95, 0.98, 0.99, 0.995]) {
  const [lost, found] = [lasting, now].map(list => list.filter(odds => odds > cut).length)
  console.log(`${cut}  lasting lost ${lost}/${lasting.length} (${(100 * lost / lasting.length).toFixed(1)}%)  for now found ${found}/${now.length} (${(100 * found / now.length).toFixed(1)}%)`)
}
