// #444: the count from both readers. node after-507-count.cjs <folder>
const fs = require("fs"), dir = process.argv[2]
const L = f => fs.readFileSync(`${dir}/${f}`, "utf8").trim().split(/\r?\n/)
const key = new Map(L("key.jsonl").map(JSON.parse).map(k => [k.id, k]))
const read = fs => new Map(fs.flatMap(L).map(l => l.split("\t")).filter(c => c[1] != "0").map(c => [`${c[0]}/${c[1]}`, c]))
const A = read([1, 2, 3, 4, 5].map(p => `answers-${p}.tsv`)), B = read(["second-answers.tsv"])
const seenB = new Set(L("second-answers.tsv").map(l => l.split("\t")[0]))
const people = L("people.jsonl").map(JSON.parse)
const says = f => new Map(L(f).map(l => l.split("\t")).map(c => [+c[0], c[1].trim()])); const a = says("people-A.tsv"), b = says("people-B.tsv")
const k = r => [r.Kind, r.Who, r.Secret ?? r.Text].join("|")
const both = new Set(people.filter((r, i) => a.get(i + 1) == "YES" && b.get(i + 1) == "YES").map(k))
const isPerson = r => r.Kind != "truth" && r.Kind != "lead"
const kept = r => r.Kind != "lead" && (!isPerson(r) || both.has(k(r)))
let same = 0, all = 0
const out = []
for (const id of seenB) for (const [i, r] of key.get(id).rows.entries()) { if (!kept(r)) continue
  const x = A.get(`${id}/${i + 1}`), y = B.get(`${id}/${i + 1}`), t = c => c && c[2] == "TOLD" && c[4] != "KNOWN"
  all++; if (!!t(x) == !!t(y)) same++
  if (t(x) || t(y)) out.push({ id, r, x, y, both: !!(t(x) && t(y)) }) }
console.log(`new to the player, told: the readers agree on ${same} of ${all} hidden things`)
for (const arm of ["head", "new"]) for (const set of ["moments", "asks"]) {
  const inSet = r => r.Arm == arm && (set == "moments") == (r.Set == "moments")
  const rows = L("rows.jsonl").map(JSON.parse).filter(r => inSet(r) && kept(r))
  const pages = new Set(rows.map(r => r.Set + r.Case)).size, who = new Set(rows.filter(isPerson).map(r => r.Case.split("-")[0] + r.Who)), withPerson = new Set(rows.filter(isPerson).map(r => r.Set + r.Case)).size
  const mine = out.filter(o => inSet(o.r))
  const f = (l, p) => `${l.filter(o => o.both && p(o.r)).length} both, ${l.filter(o => p(o.r)).length} either`
  console.log(`\n${arm} ${set}: ${pages} pages with something hidden; ${withPerson} with a person who hides, ${who.size} people`)
  console.log(`  person's matter told: ${f(mine, isPerson)}; people: ${new Set(mine.filter(o => o.both && isPerson(o.r)).map(o => o.r.Case.split("-")[0] + o.r.Who)).size} both`)
  console.log(`  plotter's truth told: ${f(mine, r => !isPerson(r))}`)
}
for (const o of out) console.log(`${o.both ? "BOTH" : o.x && o.x[2] == "TOLD" && o.x[4] != "KNOWN" ? "A   " : "B   "} ${o.id} ${o.r.Arm} ${o.r.Set} ${o.r.Case} ${o.r.Kind} ${o.x ? o.x.slice(2, 5).join("/") : "-"} ${o.y ? o.y.slice(2, 5).join("/") : "-"} | ${o.r.Who}: ${o.r.Secret.slice(0, 80)} | ${o.r.Rolls.map(r => (r.match(/no roll needed|SUCCESS|FAILURE|WINS|LOSES/) || [""])[0]).join(",")} | beat${o.r.InBeat} note${o.r.InNote} | ${(o.y || o.x)[5]}`)
