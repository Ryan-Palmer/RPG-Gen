// #444: the readers' sheets of what after-507.fsx found. node after-507-sheets.cjs <folder> <parts>
// A page is read when it shares two words with anything hidden; 100 of the other pages are read too.
const fs = require("fs"), [, , dir, parts] = process.argv
const read = f => fs.readFileSync(`${dir}/${f}`, "utf8").trim().split("\n")
const people = read("people.jsonl").map(JSON.parse)
const says = f => new Map(read(f).map(l => l.split("\t")).map(c => [+c[0], c[1].trim()]))
const a = says("people-A.tsv"), b = says("people-B.tsv")
const key = r => [r.Kind, r.Who, r.Secret ?? r.Text].join("|")
const hides = new Map(people.map((r, i) => [key(r), [a.get(i + 1), b.get(i + 1)].filter(x => x == "YES").length]))
// Kept when either reader calls it hidden; the count says which had both.
const rows = read("rows.jsonl").map(JSON.parse).map(r => ({ ...r, hides: r.Kind == "truth" || r.Kind == "lead" ? 2 : hides.get(key(r)) })).filter(r => r.hides > 0)
const pages = new Map()
for (const r of rows) { const k = [r.Set, r.Arm, r.Case].join(" "); if (!pages.has(k)) pages.set(k, []); pages.get(k).push(r) }
let seed = 444; const rnd = () => (seed = (seed * 1103515245 + 12345) % 2147483648) / 2147483648
const mix = l => l.map(x => [rnd(), x]).sort((x, y) => x[0] - y[0]).map(x => x[1])
const all = [...pages.entries()], near = all.filter(([, r]) => r.some(x => x.Prose >= 2)), far = all.filter(([, r]) => !r.some(x => x.Prose >= 2))
const chosen = mix([...near, ...mix(far).slice(0, 100)])
const befores = JSON.parse(fs.readFileSync(`${dir}/before.json`, "utf8"))
fs.writeFileSync(`${dir}/key.jsonl`, chosen.map(([k, r], i) => JSON.stringify({ id: `S${i + 1}`, page: k, near: r.some(x => x.Prose >= 2), rows: r })).join("\n"))
const size = Math.ceil(chosen.length / parts)
for (let p = 0; p < parts; p++) fs.writeFileSync(`${dir}/pages-${p + 1}.md`, chosen.slice(p * size, (p + 1) * size).map(([k, r], i) =>
  `# S${p * size + i + 1}\nHIDDEN:\n` + r.map((x, n) => `${n + 1}. ${x.Kind == "wants" ? `${x.Who} is after this: ` : x.Kind == "truth" || x.Kind == "lead" ? "" : `${x.Who} is: `}${x.Secret}` +
    (x.Clues.length ? `\n   clues: ${x.Clues.join(" ; ")}` : "") + (x.Earlier.length ? `\n   earlier: ${x.Earlier.slice(0, 3).join(" ; ")}` : "")).join("\n") +
  `\nBEFORE: ${befores[k].replace(/\s+/g, " ")}\nPLAYER: ${r[0].Input}\nDICE: ${r[0].Rolls.join(" ; ") || "none"}\nPAGE: ${r[0].Narration.replace(/\s+/g, " ")}\n`).join("\n"))
console.log({ people: people.length, both: [...hides.values()].filter(x => x == 2).length, one: [...hides.values()].filter(x => x == 1).length, pages: all.length, near: near.length, far: far.length, chosen: chosen.length })
