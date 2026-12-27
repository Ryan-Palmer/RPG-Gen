// #495: my reading of each light that went out, by its line in show.cjs: the last page followed, and what it tells.
// "dark" no light told; "lit" somebody lights one; "again" it burns and nobody lit it; "faint" a dying or dim light only.
// Then: did the request of each page after it already show the dark (a tag on the place or the light)?
const fs = require("fs")
const read = f => fs.readFileSync(`.run/lights-495/${f}.jsonl`, "utf8").trim().split("\n").map(JSON.parse)
const rows = read("rows").filter(r => r.Out.length), all = read("all")
const read_ = { 7: [26, "faint"], 8: [24, "dark"], 32: [12, "dark"], 35: [4, "lit"], 41: [42, "again"], 45: [9, "again"], 57: [12, "dark"], 61: [2, "again"], 63: [9, "again"], 65: [10, "again"], 66: [11, "lit"], 81: [12, "dark"], 88: [12, "dark"], 94: [3, "again"], 106: [3, "again"], 107: [8, "again"], 112: [30, "lit"], 119: [24, "faint"], 123: [5, "lit"], 125: [18, "lit"], 127: [22, "lit"], 136: [14, "dark"], 142: [14, "dark"], 143: [13, "lit"], 146: [5, "again"], 151: [10, "dark"], 181: [12, "dark"], 198: [12, "dark"], 209: [13, "dark"], 213: [12, "again"], 232: [10, "again"], 233: [12, "dark"], 239: [10, "lit"], 269: [36, "dark"] }
const how = {}, shown = {}, stories = new Set()
for (const [i, [end, what]] of Object.entries(read_)) {
  const r = rows[i]
  how[what] = (how[what] || 0) + 1
  stories.add(r.Run + r.Story)
  for (let page = r.Page + 1; page <= end; page++) {
    const before = all.find(x => x.Run === r.Run && x.Story === r.Story && x.Page === page - 1)
    const kind = /dark|black/.test(before.Here) || before.Tags.some(t => /unlit/.test(t)) ? "dark shown" : "not shown"
    shown[kind] ??= { pages: 0, again: 0 }
    shown[kind].pages++
    if (page === end && what === "again") { shown[kind].again++; console.log(kind, r.Run, r.Story, "out p" + r.Page, "burns p" + page) }
  }
}
console.log(Object.keys(read_).length, "times in", stories.size, "stories", how, shown)
