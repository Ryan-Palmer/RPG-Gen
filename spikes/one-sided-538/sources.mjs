// #538: where the coin a hero gains may come from, as the ops beside it show. Gold-only logs, different pages.
//   node spikes/one-sided-538/sources.mjs <runs folder> [--list]
import fs from "fs"
const R = process.argv[2].replace(/\/?$/, "/"), list = process.argv.includes("--list"), seen = new Set()
const table = {}, open = { kept: 0, plain: 0, both: 0 }, openList = [], sample = []
let pagesN = 0, gains = 0, coinOps = 0, coinPages = 0, tokens = 0
for (const d of fs.readdirSync(R).sort()) {
  const m = d.match(/^(\d{8})-(\d{6})/), f = R + d + "/pages.jsonl"
  if (!m || m[1] + m[2] < "20261223130000" || !fs.existsSync(f)) continue
  const raw = fs.readFileSync(f, "utf8")
  if (/"(cp|Cp|priceCp|ValueCp)":/.test(raw)) continue
  const stories = {}
  for (const l of raw.split("\n")) {
    if (!l.trim()) continue
    let r; try { r = JSON.parse(l) } catch { continue }
    if (r.Page?.Events) (stories[(r.Key ?? r.Scenario + " s" + r.Seed) + "/" + (r.Repeat ?? "")] ??= []).push(r.Page)
  }
  for (const [key, pages] of Object.entries(stories)) {
    pages.sort((a, b) => a.Number - b.Number)
    const heroes = new Set(pages.filter(p => p.Round == null).flatMap(p => (p.Actions ?? []).map(a => a.Actor)))
    const owed = new Map()
    for (const p of pages) {
      const evs = [...p.Events, ...(p.Arced ?? [])], before = [...owed.values()]
      for (const e of evs) {
        if (e.PromiseMade) owed.set(e.PromiseMade.Id, e.PromiseMade)
        if (e.PromiseKept) owed.delete(e.PromiseKept.promise)
      }
      if (seen.has(p.Narration)) continue
      seen.add(p.Narration); pagesN++
      const req = p.Requested ?? []
      const written = req.filter(o => o.ChangeGold)
      if (written.length) { coinPages++; coinOps += written.length }
      const up = p.Events.filter(e => e.GoldChanged && e.GoldChanged.gold > 0 && heroes.has(e.GoldChanged.who))
      const kept = req.some(o => o.KeepPromise || o.PayPromise)
      const plain = written.some(o => o.ChangeGold.gold > 0 && heroes.has(o.ChangeGold.who))
      const sum = written.filter(o => o.ChangeGold.gold > 0 && heroes.has(o.ChangeGold.who)).reduce((a, o) => a + o.ChangeGold.gold, 0)
      if (before.length && (kept || plain)) {
        const k = kept && plain ? "both" : kept ? "kept" : "plain"
        open[k]++
        if (k !== "kept") openList.push(`${d} ${key} p${p.Number} ${k} wrote ${sum}; owed ${before.map(x => x.From + " " + x.Amount).join(", ")} | ${p.Input.slice(0, 120)}`)
      }
      if (!up.length) continue
      gains++
      const s = []
      if (p.Events.some(e => e.QuestEnded && e.QuestEnded.status?.Completed)) s.push("quest ends")
      if (p.Events.some(e => e.PromisePaid)) s.push("promise")
      if (p.Events.some(e => e.GoldChanged && e.GoldChanged.gold < 0 && !heroes.has(e.GoldChanged.who))) s.push("other purse")
      if (p.Events.some(e => e.GoldChanged && e.GoldChanged.gold < 0 && heroes.has(e.GoldChanged.who))) s.push("hero's purse")
      if (req.some(o => o.TransferItem && !heroes.has(o.TransferItem.toward) && /./.test(o.TransferItem.toward ?? "") && Object.values(p.Events).some(e => e.ItemTransferred?.item === o.TransferItem.item && e.ItemTransferred.toward?.HeldBy && !heroes.has(e.ItemTransferred.toward.HeldBy.Item)))) s.push("thing given")
      const k = s.join(" + ") || "nothing beside it"
      table[k] = (table[k] ?? 0) + 1
      sample.push(`${d} ${key} p${p.Number} [${k}] ${up.map(e => e.GoldChanged.who + " " + e.GoldChanged.gold).join(", ")} | ${p.Input.slice(0, 150)}`)
    }
  }
}
console.log({ pagesN, coinPages, coinOps, gains, open })
console.table(Object.entries(table).sort((a, b) => b[1] - a[1]))
if (list) { console.log(openList.join("\n")); console.log("\n" + sample.join("\n")) }
