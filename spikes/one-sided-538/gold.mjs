// #538: the same count on the logs written in gold (#329) alone, from the JSON, so that runs of other branches are read too.
//   node spikes/one-sided-538/gold.mjs <runs folder> > out.txt
import fs from "fs"
const R = process.argv[2].replace(/\/?$/, "/")
const seen = new Set(), count = {}, rows = []
let pages = 0, runs = 0, withGold = 0
for (const d of fs.readdirSync(R).sort()) {
  const f = R + d + "/pages.jsonl"
  if (d < "20261223-13" || !fs.existsSync(f)) continue
  const text = fs.readFileSync(f, "utf8")
  if (/"(cp|Cp|priceCp|ValueCp)":/.test(text)) continue
  const lines = text.trim().split("\n").filter(Boolean).map(l => JSON.parse(l)).filter(r => r.Page && r.Page.Events)
  if (!lines.length) continue
  runs++
  const key = r => r.Key ?? r.Scenario + " s" + r.Seed
  const heroes = {}
  const hero = (r, who) => (heroes[key(r)] ??= new Set()).add(who)
  // The heroes are those who act for the player: foes act on round pages only.
  for (const r of lines) for (const a of r.Page.Actions ?? []) if (r.Page.Round == null) hero(r, a.Actor)
  for (const r of lines) {
    const p = r.Page
    if (seen.has(p.Narration)) continue
    seen.add(p.Narration); pages++
    const g = [...p.Events, ...(p.Arced ?? [])].filter(e => e.GoldChanged).map(e => e.GoldChanged).filter(e => e.gold)
    if (!g.length) continue
    withGold++
    const H = heroes[key(r)] ?? new Set(), sum = t => g.filter(t).reduce((a, x) => a + Math.abs(x.gold), 0)
    const got = sum(x => x.gold > 0 && !H.has(x.who)), theirs = sum(x => x.gold < 0 && !H.has(x.who))
    const paid = sum(x => x.gold < 0 && H.has(x.who)), up = sum(x => x.gold > 0 && H.has(x.who))
    const k = got && !paid && !theirs ? "GETS, nobody pays" : paid && !got && !up ? "PARTY PAYS, nobody gets" : got && got === paid ? "both, same sum" : got ? "both, other sums" : up && !theirs && !paid ? "party gains alone" : "other"
    count[k] = (count[k] ?? 0) + 1
    if (/GETS|PAYS|other sums/.test(k)) rows.push({ k, d, key: key(r), n: p.Number, g, p })
  }
}
console.log(runs, "runs in gold,", pages, "different pages,", withGold, "with gold moved", count)
const ops = os => JSON.stringify((os ?? []).filter(o => /Gold|Transfer|CreateItem|Promise|Wound|Quest/.test(Object.keys(o)[0]))).slice(0, 700)
for (const { k, d, key, n, g, p } of rows)
  console.log(`\n## ${k} | ${d} ${key} p${n} | ${g.map(x => x.who + " " + x.gold).join("; ")}\nOPS ${ops(p.Requested)}\nREJ ${JSON.stringify((p.Rejected ?? []).map(x => [x.Op, x.Errors])).slice(0, 500)}\nFIRST ${ops(p.FirstOps)}\nIN ${p.Input.slice(0, 260)}\nBEAT ${p.Beat.slice(0, 480)}`)
