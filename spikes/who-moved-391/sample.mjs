// #384 and #391: draws the pages the blind readers label, from harvest.fsx's pages.json, and writes them in shuffled
// batches without a word of what the state did. node spikes/who-moved-391/sample.mjs <folder>
import fs from 'fs'
const root = process.argv[2]
const pages = JSON.parse(fs.readFileSync(`${root}/pages.json`, 'utf8'))
let seed = 391
const random = () => { seed = (seed * 1103515245 + 12345) % 2147483648; return seed / 2147483648 }
const shuffle = list => { const a = [...list]; for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(random() * (i + 1)); [a[i], a[j]] = [a[j], a[i]] } return a }
// The scenarios the gate set is drawn from: nobody tunes on them. The same scripted lines come back in every run of a scenario.
const gateScenarios = new Set(['bell-canals', 'compass-shore', 'greyhollow-descent', 'greyhollow-talk', 'bell-bandits', 'compass-chaotic', 'bell-cooperative', 'compass-adversarial', 'bell-long'])
const half = page => { const s = page.Story.split('/')[0]; const foe = s.match(/^foe-(\d+)/); return (foe ? foe[1] % 2 === 0 : gateScenarios.has(s)) ? 'gate' : 'tune' }
const pool = pages.filter(p => p.Party.length === 2 && p.Lying.length === 0)
const taken = new Set(), lines = {}
const chosen = []
const draw = (stratum, count, test) => {
  for (const which of ['tune', 'gate']) {
    let left = count / 2
    for (const page of shuffle(pool.filter(p => half(p) === which && test(p)))) {
      if (left === 0) break
      const line = page.Story.split('/')[0] + page.Input
      if (taken.has(page.Id) || (lines[line] ?? 0) >= 3) continue
      taken.add(page.Id); lines[line] = (lines[line] ?? 0) + 1
      chosen.push({ Id: page.Id, Stratum: stratum, Half: which }); left--
    }
    if (left) console.log(`${stratum} ${which}: ${left} short`)
  }
}
// "random" first, so that it is a fair draw of all the pages where the party did not move, whatever the other strata hold.
draw('random', 300, p => !p.MovedTo)
draw('moved', 220, p => p.MovedTo)
draw('still', 60, p => !p.MovedTo && p.Still.length)
draw('sign', 100, p => !p.MovedTo && (p.Made.length || p.Dropped || p.Asked))
// Only to find rare pages for the set; nothing in the game reads words like this.
const going = /\b(follow|descend|climb|enter|slips? (into|through|past)|steps? (into|through|onto)|push(es)? (into|through)|run|sprint|sweep|swept|drag|retreat|leave|vanish|disappear|reach|cross|head)/i
draw('words', 140, p => !p.MovedTo && going.test(p.Beat))
const byId = Object.fromEntries(pages.map(p => [p.Id, p]))
fs.writeFileSync(`${root}/chosen.json`, JSON.stringify(chosen))
const order = shuffle(chosen), size = Math.ceil(order.length / 8)
for (let b = 0; b < 8; b++) {
  const text = order.slice(b * size, (b + 1) * size).map(({ Id }) => {
    const p = byId[Id]
    const places = shuffle([...new Set([...p.Others, ...p.Made, ...(p.Entered ? [p.Entered] : [])])])
    return [`## ${Id}`, `HEROES: ${p.Party.join(', ')}`, `THEY ARE AT: ${p.Here}. ${p.HereIs}`, `WAYS OUT: ${p.Exits.join('; ') || 'none listed'}`,
      `OTHER PLACES: ${places.join('; ') || 'none'}`, `OTHER PEOPLE HERE: ${p.People.join(', ') || 'none'}`, `THE LAST PAGES: ${p.Earlier.join(' / ')}`,
      `PLAYER: ${p.Input}`, `WHAT HAPPENED: ${p.Beat}`].join('\n')
  }).join('\n\n')
  fs.writeFileSync(`${root}/batch-${b + 1}.md`, text)
}
console.log(chosen.length, size)
