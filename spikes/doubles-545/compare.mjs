// #545: the two builds' answers beside each other. node compare.mjs <old.jsonl> <new.jsonl> <out folder>
import fs from "node:fs"
import readline from "node:readline"
const [oldFile, newFile, out] = process.argv.slice(2)
const lines = file => readline.createInterface({ input: fs.createReadStream(file) })[Symbol.asyncIterator]()
const slug = text => text.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "")
const heroes = /^(fenn|ysolde|bram|mira|hilde|pip|wren)-|^(fenn|ysolde|bram|mira|hilde|pip|wren)$/
const count = {}, add = (name, by = 1) => count[name] = (count[name] ?? 0) + by
const before = lines(oldFile), after = lines(newFile), changed = [], odd = []
/// The answer's doubles: a thing made by itself and named in somebody's Carrying, still there more often than it has carriers or pieces need.
const doubles = row => {
    const ops = row.Ops.map(op => JSON.parse(op)), items = ops.map(op => op.CreateItem).filter(Boolean), people = ops.map(op => op.CreateCharacter).filter(Boolean)
    const carried = people.flatMap(one => one.Carrying.map(slug)), made = row.Made.map(line => slug(line.split(/ x\d+ /)[0]))
    return [...new Set(items.map(item => slug(item.Name)))].filter(name => carried.includes(name) && made.filter(one => one === name).length > Math.max(1, Math.min(carried.filter(one => one === name).length, items.filter(item => slug(item.Name) === name).reduce((sum, item) => sum + item.Quantity, 0)))) }
const ownTwice = row => { const own = {}; for (const line of row.Made) { const found = /^(.*) x\d+ \w+ with (.*?) \|/.exec(line); if (found) (own[slug(found[1]) + "|" + found[2]] ??= []).push(1) } return Object.values(own).filter(all => all.length > 1).length }
const kinds = {}
for (;;) {
    const [one, two] = [await before.next(), await after.next()]
    if (one.done || two.done) { if (one.done !== two.done) console.log("DIFFERENT NUMBER OF ANSWERS"); break }
    const old = JSON.parse(one.value), now = JSON.parse(two.value); add("answers")
    if (old.Run !== now.Run || old.Page !== now.Page || old.Which !== now.Which) throw new Error("out of step")
    for (const [name, row] of [["old", old], ["new", now]]) { if (doubles(row).length) add(`answers with a double, ${name}`); if (ownTwice(row)) add(`answers with one person holding the same thing twice, ${name}`)
        if (row.Made.some(line => / in (?!.* \|.* in )/.test(line)) && false) add("x") }
    if (JSON.stringify(old.Refused) !== JSON.stringify(now.Refused)) { add("refusals differ"); odd.push(["REFUSED", now, old.Refused, now.Refused]) }
    if (JSON.stringify(old.Idle) !== JSON.stringify(now.Idle)) { add("dropped ops differ"); odd.push(["IDLE", now, old.Idle, now.Idle]) }
    if (JSON.stringify(old.Events) === JSON.stringify(now.Events)) continue
    add("answers changed")
    const left = [...old.Held]; for (const thing of now.Held) { const at = left.indexOf(thing); if (at < 0) { add("a hero has more"); odd.push(["MORE", now, thing]) } else left.splice(at, 1) }
    if (left.length) { add("a hero has less"); odd.push(["LESS", now, left]) }
    const oldThings = new Set(old.Things.map(line => line.replace(/ x\d+$/, ""))), newThings = new Set(now.Things.map(line => line.replace(/ x\d+$/, "")))
    const lost = [...oldThings].filter(name => !newThings.has(name)); if (lost.length) { add("a thing is gone altogether"); odd.push(["GONE", now, lost]) }
    changed.push({ old, now })
}
fs.writeFileSync(`${out}/changed.jsonl`, changed.map(pair => JSON.stringify(pair)).join("\n")); fs.writeFileSync(`${out}/odd.txt`, odd.map(([kind, row, ...rest]) => `${kind} ${row.Run} ${row.Story} p${row.Page} ${row.Which}: ${JSON.stringify(rest)}\n   > ${row.Input.slice(0, 120)}`).join("\n"))
console.table(count)
