// #368: places made with the name of a place already there, in every saved run since 16 Dec: how far the first one was
// from the party and from the place the copy was joined to. node spikes/long-read-368/doubles.mjs <runs folder>
import fs from 'fs'
const root = process.argv[2]
const norm = s => s.toLowerCase().replace(/[^a-z0-9]+/g, '-').split('-').filter(w => w && w !== 'the').join('-')
const steps = (ways, from, to) => {
  let ring = [from], seen = new Set(ring), n = 0
  while (ring.length) {
    if (ring.includes(to)) return n
    ring = [...new Set(ring.flatMap(p => [...(ways[p] ?? [])]))].filter(p => !seen.has(p)); ring.forEach(p => seen.add(p)); n++
  }
  return 'none'
}
const cases = []
for (const run of fs.readdirSync(root)) {
  if (run < '20261216' || !fs.existsSync(`${root}/${run}/pages.jsonl`)) continue
  const stories = {}
  for (const line of fs.readFileSync(`${root}/${run}/pages.jsonl`, 'utf8').split('\n')) {
    let o; try { o = JSON.parse(line) } catch { continue }
    if (!o.Scenario || !o.Page?.Events) continue
    const s = stories[o.Scenario + o.Seed] ??= { places: {}, ways: {}, at: null }
    const join = (a, b) => { (s.ways[a] ??= new Set).add(b) }
    const before = s.at, found = []
    // The world as it was before the page, plus what the page does before the copy.
    for (const e of o.Page.Events) {
      if (e.StoryBegan) s.at = e.StoryBegan.start
      if (e.PartyMoved) s.at = e.PartyMoved.toward ?? e.PartyMoved.location
      if (e.ExitAdded) join(e.ExitAdded.from ?? e.ExitAdded.location, (e.ExitAdded.exit ?? {}).To)
      const made = e.LocationCreated && (e.LocationCreated.location ?? e.LocationCreated)
      if (made) {
        for (const w of made.Exits ?? []) join(made.Id, w.To)
        const old = s.places[norm(made.Name)]
        if (old) {
          const joined = o.Page.Events.filter(x => x.ExitAdded && x.ExitAdded.exit?.To === made.Id).map(x => x.ExitAdded.from ?? x.ExitAdded.location)
          found.push({ run, story: o.Scenario + ' ' + o.Seed, page: o.Page.Number, name: made.Name, party: steps(s.ways, before, old.Id), joined: joined.length ? steps(s.ways, joined[0], old.Id) : '-', same: old.Description === made.Description, old: old.Description, now: made.Description, at: before })
        } else s.places[norm(made.Name)] = made
      }
    }
    cases.push(...found)
  }
}
const count = key => Object.entries(cases.reduce((m, c) => (m[c[key]] = (m[c[key]] ?? 0) + 1, m), {})).map(([k, n]) => `${k}: ${n}`).join(', ')
console.log(cases.length, '| same description', cases.filter(c => c.same).length, '\nsteps from the party:', count('party'), '\nsteps from where the copy is joined:', count('joined'))
for (const c of cases) if (!c.same || process.argv[3] === '--all') console.log(`\n${c.run.slice(6)} ${c.story} p${c.page} ${c.name} [party ${c.party}, joined ${c.joined}, at ${c.at}]\n  1: ${c.old}\n  2: ${c.now}`)
const far = cases.filter(c => c.same); console.log('\nsame words:', far.map(c => `${c.name} (${c.story} p${c.page}, party ${c.party}, joined ${c.joined})`).join('; '))
