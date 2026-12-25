// #444: what a won roll gives today, by both readers. node pressed-count.cjs <folder>
const fs = require("fs"), dir = process.argv[2]
const L = f => fs.readFileSync(`${dir}/${f}`, "utf8").trim().split(/\r?\n/).map(l => l.split("\t"))
const A = new Map(L("pressed-A.tsv").map(c => [c[0], c])), B = new Map(L("pressed-B.tsv").map(c => [c[0], c]))
const cases = fs.readFileSync(`${dir}/pressed.md`, "utf8").split(/\n(?=# w\d+ )/).map(t => ({ id: t.match(/# (w\d+)/)[1], run: t.match(/\((\S+)/)[1], who: t.split("\n")[1], truth: /\nTRUTH/.test(t), t }))
const t = {}, add = k => t[k] = (t[k] || 0) + 1
let same = 0
const asked = []
for (const c of cases) { const a = A.get(c.id), b = B.get(c.id); if (a[1] == b[1] && a[2] == b[2]) same++
  if (a[2] == "NONE" || b[2] == "NONE") { add("nothing to hide, a reader says"); continue }
  const both = a[1] == b[1] ? (a[1] == "YES" ? "asked" : "not asked") : "asked?"
  const got = a[2] == b[2] ? a[2] : [a[2], b[2]].sort().join("/"); add(`${both}: ${got}`)
  if (both == "asked") asked.push({ ...c, got }) }
console.log("same in both parts", same, "of", cases.length); console.log(t)
const g = {}; for (const c of asked) (g[c.who] ??= []).push(c.got)
console.log("people asked", Object.keys(g).length); for (const [w, l] of Object.entries(g).sort((x, y) => y[1].length - x[1].length)) console.log(l.length, l.join(","), "|", w.slice(0, 130))
