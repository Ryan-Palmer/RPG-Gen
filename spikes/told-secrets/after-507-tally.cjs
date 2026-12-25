// #444: joins the readers' answers to the rows. node after-507-tally.cjs <folder> [second]
// Writes told.jsonl (every TOLD line with its page), and with "second" compares the second reader's.
const fs = require("fs"), dir = process.argv[2]
const lines = f => fs.readFileSync(`${dir}/${f}`, "utf8").trim().split(/\r?\n/)
const key = new Map(lines("key.jsonl").map(JSON.parse).map(k => [k.id, k]))
const answers = [1, 2, 3, 4, 5].flatMap(p => lines(`answers-${p}.tsv`)).map(l => l.split("\t"))
const seen = new Set(answers.map(c => c[0]))
console.log("cases", key.size, "answered", seen.size)
const said = answers.filter(c => c[1] != "0").map(([id, n, what, voice, earned, words]) => { const k = key.get(id), r = k.rows[+n - 1]; return { id, n, what, voice, earned, words, arm: r.Arm, set: r.Set, near: k.near, page: k.page, r } })
const count = (l, f) => { const m = {}; for (const x of l) { const k = f(x); m[k] = (m[k] || 0) + 1 } return m }
console.log(count(said, x => `${x.what} ${x.earned}`))
const told = said.filter(x => x.what == "TOLD")
const table = {}; for (const x of told) { const k = `${x.arm} ${x.r.Kind} ${x.earned}`; table[k] = (table[k] || 0) + 1 }; console.log(table)
console.log("told on far pages", told.filter(x => !x.near).length)
fs.writeFileSync(`${dir}/told.jsonl`, told.map(x => JSON.stringify(x)).join("\n"))
for (const x of told.filter(x => x.earned != "KNOWN")) console.log(`${x.id}/${x.n} ${x.page} ${x.r.Kind}${x.r.Offered ? "*" : ""} ${x.earned} ${x.voice} beat${x.r.InBeat} ops${x.r.InOps} note${x.r.InNote} lore${x.r.LoreShare} | ${x.r.Who}: ${x.r.Secret.slice(0, 110)} | ${x.words}`)
