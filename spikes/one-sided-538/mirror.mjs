// #538: pages where the party pays exactly what it was paid on one of the three pages before, member by member, and nobody
// gets it. All runs, old money too.   node spikes/one-sided-538/mirror.mjs <runs folder>
import fs from "fs"
const R = process.argv[2].replace(/\/?$/, "/"), seen = new Set()
let pays = 0, single = 0
for (const d of fs.readdirSync(R).sort()) {
  const f = R + d + "/pages.jsonl"
  if (!fs.existsSync(f)) continue
  const stories = {}
  for (const l of fs.readFileSync(f, "utf8").split("\n")) {
    if (!l.trim()) continue
    let r; try { r = JSON.parse(l) } catch { continue }
    if (r.Page?.Events) (stories[(r.Key ?? r.Scenario + " s" + r.Seed) + "/" + (r.Repeat ?? "")] ??= []).push(r.Page)
  }
  for (const [key, pages] of Object.entries(stories)) {
    pages.sort((a, b) => a.Number - b.Number)
    const heroes = new Set(pages.filter(p => p.Round == null).flatMap(p => (p.Actions ?? []).map(a => a.Actor)))
    const net = p => { const m = {}; for (const e of [...p.Events, ...(p.Arced ?? [])]) if (e.GoldChanged) { const g = e.GoldChanged; m[g.who] = (m[g.who] ?? 0) + (g.gold ?? g.cp) } ; return Object.fromEntries(Object.entries(m).filter(x => x[1])) }
    pages.forEach((p, i) => {
      const now = net(p), who = Object.keys(now)
      if (!who.length || !who.every(w => heroes.has(w) && now[w] < 0) || seen.has(p.Narration)) return
      seen.add(p.Narration); pays++
      const back = pages.slice(Math.max(0, i - 3), i).find(q => { const n = net(q); return who.every(w => n[w] === -now[w]) && Object.keys(n).filter(w => heroes.has(w)).length === who.length })
      if (back) { if (who.length === 1) single++; console.log(d, key, "p" + back.Number, "->", "p" + p.Number, JSON.stringify(now), "|", p.Input.slice(0, 170), "| OPS", JSON.stringify((p.Requested ?? []).filter(o => o.TransferItem || o.CreateItem)).slice(0, 160)) }
    })
  }
}
console.log(pays, "pages where only heroes pay;", single, "of the mirrored ones by one hero alone")
