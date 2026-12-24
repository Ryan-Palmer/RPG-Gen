// #435, the count of section 8: draws 150 of the moves saved since 23 December (moves.json of harvest.fsx) for one reader, who sees the state's move.
// node spikes/on-the-way-435/count.mjs <folder>
import fs from 'fs'
const root = process.argv[2]
let seed = 1224
const random = () => { seed = (seed * 1103515245 + 12345) % 2147483648; return seed / 2147483648 }
const shuffle = list => { const a = [...list]; for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(random() * (i + 1)); [a[i], a[j]] = [a[j], a[i]] } return a }
const drawn = shuffle(JSON.parse(fs.readFileSync(`${root}/moves.json`, 'utf8'))).slice(0, 150)
fs.writeFileSync(`${root}/count.md`, drawn.map((m, i) => `${i + 1}. ${m.Id} ${m.Step}${m.Known ? '' : ' new'} | ${m.Here} -> ${m.MovedTo} | "${m.Input}"\n   ${m.Beat}`).join('\n'))
fs.writeFileSync(`${root}/count-ids.json`, JSON.stringify(drawn.map(m => m.Id)))
console.log(drawn.length, 'moves of', new Set(drawn.map(m => m.Input)).size, 'lines')
