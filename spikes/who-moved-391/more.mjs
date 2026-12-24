// #391, fallback D: the gate scenarios' pages where the answer moved the party that no set holds yet, for the blind readers.
// None whose player line is in the tuning set. node spikes/who-moved-391/more.mjs <folder>
import fs from 'fs'
const root = process.argv[2]
const pages = JSON.parse(fs.readFileSync(`${root}/pages.json`, 'utf8'))
const chosen = new Set(JSON.parse(fs.readFileSync(`${root}/chosen.json`, 'utf8')).map(c => c.Id))
const line = text => text.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim()
const tuned = new Set(JSON.parse(fs.readFileSync('evals/labelled/who-tune.json', 'utf8')).items.map(i => line(i.input)))
let seed = 3912
const random = () => { seed = (seed * 1103515245 + 12345) % 2147483648; return seed / 2147483648 }
const shuffle = list => { const a = [...list]; for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(random() * (i + 1)); [a[i], a[j]] = [a[j], a[i]] } return a }
const gateScenarios = new Set(['bell-canals', 'compass-shore', 'greyhollow-descent', 'greyhollow-talk', 'bell-bandits', 'compass-chaotic', 'bell-cooperative', 'compass-adversarial', 'bell-long'])
const isGate = p => { const s = p.Story.split('/')[0]; const foe = s.match(/^foe-(\d+)/); return foe ? foe[1] % 2 === 0 : gateScenarios.has(s) }
const rest = pages.filter(p => isGate(p) && !chosen.has(p.Id) && p.MovedTo && p.MovedTo !== p.Here && !p.ByQuestion && p.Party.length === 2 && !p.Lying.length)
const fresh = rest.filter(p => !tuned.has(line(p.Input)))
const lines = list => new Set(list.map(p => line(p.Input))).size
console.log(`${rest.length} pages of ${lines(rest)} lines; not in the tuning set: ${fresh.length} pages of ${lines(fresh)} lines`)
const order = shuffle(fresh), size = Math.ceil(order.length / 2)
fs.writeFileSync(`${root}/more.json`, JSON.stringify(order.map(p => p.Id)))
for (let b = 0; b < 2; b++)
  fs.writeFileSync(`${root}/more-${b + 1}.md`, order.slice(b * size, (b + 1) * size).map(p => {
    const places = shuffle([...new Set([...p.Others, ...p.Made, ...(p.Entered ? [p.Entered] : [])])])
    return [`## ${p.Id}`, `HEROES: ${p.Party.join(', ')}`, `THEY ARE AT: ${p.Here}. ${p.HereIs}`, `WAYS OUT: ${p.Exits.join('; ') || 'none listed'}`,
      `OTHER PLACES: ${places.join('; ') || 'none'}`, `OTHER PEOPLE HERE: ${p.People.join(', ') || 'none'}`, `THE LAST PAGES: ${p.Earlier.join(' / ')}`,
      `PLAYER: ${p.Input}`, `WHAT HAPPENED: ${p.Beat}`].join('\n')
  }).join('\n\n'))
