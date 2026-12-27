// #555: on every saved page in gold, somebody outside the party gains coin and nobody pays: did they ask for a job, or promise the party something? Raw JSON, so runs of other branches count too.
// The 9 rows of 334-reports2 are heroes: those pages hold no sheet or act that says so. 15 rows are left.
//   node spikes/coin-555/owers.mjs <runs folder>
import fs from "fs"
const R = process.argv[2].replace(/\/?$/, "/"), seen = new Set(), tally = {}
for (const d of fs.readdirSync(R).sort()) {
  const f = R + d + "/pages.jsonl"
  if (d < "20261223-13" || !fs.existsSync(f)) continue
  const text = fs.readFileSync(f, "utf8")
  if (/"(cp|Cp|priceCp|ValueCp)":/.test(text)) continue
  const stories = {}
  for (const l of text.trim().split("\n").filter(Boolean)) { const r = JSON.parse(l); if (r.Page?.Events) (stories[r.Key ?? r.Scenario + " s" + r.Seed] ??= []).push(r.Page) }
  for (const [key, pages] of Object.entries(stories)) {
    pages.sort((a, b) => a.Number - b.Number)
    const all = JSON.stringify(pages), heroes = new Set(), owes = new Set(), asks = {}
    const walk = (x, at) => { if (!x || typeof x !== "object") return
      if (x.PartyJoined) heroes.add(x.PartyJoined.who ?? x.PartyJoined)
      if (x.CharacterCreated) { const c = x.CharacterCreated.Item ?? x.CharacterCreated; if (c.Kind === "PlayerCharacter") heroes.add(c.Id) }
      if (x.ContactPerson) asks[typeof x.ContactPerson === "string" ? x.ContactPerson : Object.values(x.ContactPerson)[0]] ??= at
      if (x.PromiseMade) { const p = x.PromiseMade.Item ?? x.PromiseMade.promise ?? x.PromiseMade; owes.add(p.From) }
      for (const v of Object.values(x)) walk(v, at) }
    for (const p of pages) {
      for (const a of p.Actions ?? []) if (p.Round == null) heroes.add(a.Actor)
      walk(p.Events, p.Number); walk(p.Arced, p.Number)
      const g = [...p.Events, ...(p.Arced ?? [])].filter(e => e.GoldChanged).map(e => e.GoldChanged).filter(e => e.gold)
      const up = g.filter(x => x.gold > 0 && !heroes.has(x.who))
      if (!up.length || g.some(x => x.gold < 0) || seen.has(p.Narration)) continue
      seen.add(p.Narration)
      for (const x of up) {
        const kind = (asks[x.who] !== undefined ? "asker " : "") + (owes.has(x.who) ? "promised " : "") + (g.some(y => heroes.has(y.who) && y.gold > 0) ? "heroes-gain-too" : "")
        tally[kind] = (tally[kind] ?? 0) + 1
        console.log(`${d} ${key} p${p.Number} | ${x.who} +${x.gold} | ${kind || "neither"} | IN ${p.Input.slice(0, 90)}`)
      }
    }
  }
}
console.log(tally)
