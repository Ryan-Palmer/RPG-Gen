// The pages after a light goes out: the player's line, the state and each sentence that names a light or the dark.
const fs = require("fs")
const read = f => fs.readFileSync(`.run/lights-495/${f}.jsonl`, "utf8").trim().split("\n").map(JSON.parse)
const rows = read("rows").filter(r => r.Out.length), all = read("all")
const out = process.argv[2].split(",").map(Number)
const word = /\b(torch\w*|lantern\w*|lamp\w*|candle\w*|flame\w*|light\w*|dark\w*|black\w*|blind\w*|flint|gloom)\b/i
const lines = t => t.split(/(?<=[.!?][”"]?)\s+/).filter(s => word.test(s))
for (const i of out) {
  const r = rows[i]
  console.log(`\n=== ${i} ${r.Run} ${r.Story} p${r.Page} held ${r.Held} tags ${r.Tags} marks ${r.Marks} here <${r.Here}>`)
  for (const n of all.filter(x => x.Run === r.Run && x.Story === r.Story && x.Page >= r.Page && x.Page <= r.Page + 4)) {
    if (n.Page > r.Page) console.log(` p${n.Page}${n.Round ? "R" : ""} "${n.Input.slice(0, 110)}" tags ${n.Tags} ${n.Marks} <${n.Here}>`)
    if (n.Page > r.Page) for (const [k, t] of [["B", n.Beat], ["N", n.Narration]]) for (const s of lines(t).slice(0, 4)) console.log(`   ${k}: ${s.slice(0, 210)}`)
  }
}
