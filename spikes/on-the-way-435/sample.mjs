// #435: draws at most two pages for each player line from harvest.fsx's moves.json and writes the blind reader's sheets: the page's
// words (narration.md) and, for another reader, the Resolver's beat of the same pages (beat.md). Neither says that the state moved.
// node spikes/on-the-way-435/sample.mjs <folder>
import fs from 'fs'
const root = process.argv[2]
let seed = 435
const random = () => { seed = (seed * 1103515245 + 12345) % 2147483648; return seed / 2147483648 }
const shuffle = list => { const a = [...list]; for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(random() * (i + 1)); [a[i], a[j]] = [a[j], a[i]] } return a }
const line = text => text.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim()
const taken = {}
const chosen = shuffle(JSON.parse(fs.readFileSync(`${root}/moves.json`, 'utf8'))).filter(m => m.Narration && (taken[line(m.Input)] = (taken[line(m.Input)] ?? 0) + 1) <= 2)
fs.writeFileSync(`${root}/chosen.json`, JSON.stringify(chosen.map(m => m.Id)))
const sheet = (list, words) => list.map(m => [`## ${m.Id}`, `HEROES: ${m.Party.join(', ')}`, `BEFORE: ${m.Here}. ${m.HereIs}`,
  `PLACES: ${shuffle([...new Set([m.MovedTo, ...m.Others, ...m.Made])]).join('; ')}`, `PLAYER: ${m.Input}`, `TEXT: ${m[words]}`].join('\n')).join('\n\n')
fs.writeFileSync(`${root}/narration.md`, sheet(chosen, 'Narration'))
fs.writeFileSync(`${root}/beat.md`, sheet(shuffle(chosen), 'Beat'))
console.log(chosen.length, 'pages of', new Set(chosen.map(m => line(m.Input))).size, 'lines')
