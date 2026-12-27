// #555: on how many one-sided pages does an event beside the coin already say why it moves? Raw JSON, heroes by their sheets.
// 9 pages of 334-reports2 are printed as "another gains | a quest ends" and are the party's: those pages do not say who the heroes are.
//   node spikes/coin-555/why.mjs <runs folder>
import fs from "fs"
const R = process.argv[2].replace(/\/?$/, "/"), seen = new Set(), tally = {}
for (const d of fs.readdirSync(R).sort()) {
  const f = R + d + "/pages.jsonl"
  if (d < "20261223-13" || !fs.existsSync(f)) continue
  const text = fs.readFileSync(f, "utf8")
  if (/"(cp|Cp|priceCp|ValueCp)":/.test(text)) continue
  const heroes = {}, rows = text.trim().split("\n").filter(Boolean).map(l => JSON.parse(l)).filter(r => r.Page?.Events)
  const key = r => r.Key ?? r.Scenario + " s" + r.Seed
  for (const r of rows) for (const e of r.Page.Events) { const c = e.CharacterCreated?.Item ?? e.CharacterCreated; if (c?.Kind === "PlayerCharacter") (heroes[key(r)] ??= new Set()).add(c.Id) }
  for (const r of rows) for (const a of r.Page.Actions ?? []) if (r.Page.Round == null) (heroes[key(r)] ??= new Set()).add(a.Actor)
  for (const r of rows) {
    const p = r.Page
    if (seen.has(p.Narration)) continue
    seen.add(p.Narration)
    const events = [...p.Events, ...(p.Arced ?? [])], ours = who => heroes[key(r)]?.has(who)
    const gold = events.filter(e => e.GoldChanged?.gold).map(e => e.GoldChanged)
    const has = (mine, up) => gold.some(g => !!ours(g.who) === mine && (up ? g.gold > 0 : g.gold < 0))
    const kind = !gold.length ? null : has(true, true) && !has(true, false) && !has(false, false) && !has(false, true) ? "party gains" : has(true, false) && !has(true, true) && !has(false, true) ? "party pays" : has(false, true) && !has(true, false) && !has(false, false) ? "another gains" : "two sides or other"
    if (!kind) continue
    const names = events.map(e => typeof e === "string" ? e : Object.keys(e)[0])
    const why = names.some(n => /^Promise(Paid|Kept)$/.test(n)) ? "a promise paid" : names.includes("QuestEnded") ? "a quest ends" : "nothing says why"
    tally[kind + " | " + why] = (tally[kind + " | " + why] ?? 0) + 1
  }
}
console.log(tally)
