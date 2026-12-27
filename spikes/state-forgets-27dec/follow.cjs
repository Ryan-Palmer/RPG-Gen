// From the page where a hero's light goes out to the end of its story: each sentence that names the light, with the state's word for the place.
const fs = require("fs")
const read = f => fs.readFileSync(`.run/lights-495/${f}.jsonl`, "utf8").trim().split("\n").map(JSON.parse)
const rows = read("rows").filter(r => r.Out.length), all = read("all")
const word = /\b(torch\w*|lantern\w*|lamp\w*|flames?|wick|flint|their light|her light|his light|dim light)\b/i
const lines = t => t.split(/(?<=[.!?][”"]?)\s+/).filter(s => word.test(s))
const done = new Set()
for (const i of process.argv[2].split(",").map(Number)) {
  const r = rows[i], key = r.Run + r.Story
  if (done.has(key)) continue
  done.add(key)
  console.log(`\n=== ${i} ${r.Run} ${r.Story} out p${r.Page}`)
  for (const n of all.filter(x => x.Run === r.Run && x.Story === r.Story && x.Page >= r.Page && x.Page <= r.Page + 14)) {
    const dark = n.Here.split(",").filter(t => /dark|black|lit|light/.test(t))
    const asks = /torch|light|lantern|flint/i.test(n.Input) ? ` "${n.Input.slice(0, 150)}"` : ""
    console.log(` p${n.Page}${n.Round ? "R" : ""} <${dark}>${asks}`)
    for (const [k, t] of [["B", n.Beat], ["N", n.Narration]]) for (const s of lines(t).slice(0, 3)) console.log(`   ${k}: ${s.slice(0, 190)}`)
  }
}
