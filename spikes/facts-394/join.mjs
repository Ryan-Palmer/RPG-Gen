// #394: joins the readers' answers by the rule in readers.md and writes evals/facts/tune.json and gate.json. Prints counts only.
//   node spikes/facts-394/join.mjs .run/facts-394
import fs from 'fs'
const root = process.argv[2]
const read = f => JSON.parse(fs.readFileSync(f, 'utf8'))
const stories = fs.readFileSync('spikes/long-read-368/stories.txt', 'utf8').trim().split(/\r?\n/).map(l => l.trim().split(' '))
const sets = { tune: ['R01', 'R19', 'R24'], gate: ['R02', 'R03', 'R16', 'R20', 'R25', 'R04', 'R05', 'R06', 'R07', 'R08', 'R09', 'R10', 'R11', 'R12', 'R13', 'R14', 'R15', 'R17'] }
fs.mkdirSync('evals/facts', { recursive: true })
for (const [set, names] of Object.entries(sets)) {
  const all = names.map(name => {
    const lines = read(`${root}/${name}/lines.json`)
    const readers = ['A', 'B'].map(r => `${root}/${name}/reader-${r}.json`).filter(fs.existsSync).map(read)
    const [Run, Scenario, Seed] = stories[+name.slice(1) - 1]
    return { Story: name, Run, Scenario, Seed: +Seed, Lines: lines.map(line => {
      const said = readers.map(r => r.find(a => a.Id === line.Id))
      if (said.some(a => !a)) throw `${name} ${line.Id}`
      const ends = said.map(a => a.Ended ?? null)
      const never = ends.every(e => e === null), ended = ends.every(e => e !== null)
      const from = Math.min(...ends), to = Math.max(...ends)
      const scored = !said.some(a => a.Unsure) && (never || (ended && to - from <= 3))
      const out = { Fact: line.Fact ?? undefined, Text: line.Text, Told: line.Told, Replaced: line.Replaced ?? undefined, Scored: scored }
      return scored && ended ? { ...out, EndedFrom: from, EndedBy: to } : out
    }) }
  })
  fs.writeFileSync(`evals/facts/${set}.json`, JSON.stringify(all, null, 1) + '\n')
  for (const s of all) {
    const scored = s.Lines.filter(l => l.Scored)
    console.log(set, s.Story, 'lines', s.Lines.length, 'scored', scored.length, 'ended', scored.filter(l => l.EndedBy).length, 'never', scored.filter(l => !l.EndedBy).length)
  }
}
