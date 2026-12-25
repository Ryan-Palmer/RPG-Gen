// #444: a second reader's sheet: every page on which the first found a secret told (a beat's lead is a sign, not a secret) or hinted at unearned,
// and 40 of the others, in a new order under the same case numbers. node after-507-second.cjs <folder>
const fs = require("fs"), dir = process.argv[2]
const lines = f => fs.readFileSync(`${dir}/${f}`, "utf8").trim().split(/\r?\n/)
const key = new Map(lines("key.jsonl").map(JSON.parse).map(k => [k.id, k]))
const answers = [1, 2, 3, 4, 5].flatMap(p => lines(`answers-${p}.tsv`)).map(l => l.split("\t"))
const secret = c => c[1] != "0" && key.get(c[0]).rows[+c[1] - 1].Kind != "lead"
const wanted = new Set(answers.filter(c => secret(c) && (c[2] == "TOLD" || c[4] == "FREE")).map(c => c[0]))
const hash = t => [...t].reduce((s, l) => (s * 31 + l.charCodeAt(0)) >>> 0, 7)
const mixed = l => [...l].sort((a, b) => hash(a + "x") - hash(b + "x"))
const others = mixed([...key.keys()].filter(k => !wanted.has(k))).slice(0, 40)
const cases = new Map([1, 2, 3, 4, 5].flatMap(p => fs.readFileSync(`${dir}/pages-${p}.md`, "utf8").split(/\n(?=# S\d+\n)/)).map(t => [t.match(/# (S\d+)/)[1], t.trim()]))
const all = mixed([...wanted, ...others])
fs.writeFileSync(`${dir}/second.md`, all.map(id => cases.get(id)).join("\n\n"))
console.log(wanted.size, "wanted", all.length, "in all")
