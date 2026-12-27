// The marks of docs/design/hides.md, from the readers' answers. node count.cjs <folder> <run.jsonl>...
// The folder holds key.json and the answers a-<n>.txt and b-<n>.txt.
const fs = require("fs"), path = require("path")
const [folder, ...runs] = process.argv.slice(2)
const rows = runs.flatMap(file => fs.readFileSync(file, "utf8").split("\n").filter(Boolean).map(line => JSON.parse(line)))
const key = JSON.parse(fs.readFileSync(path.join(folder, "key.json"), "utf8"))
const answers = reader => Object.fromEntries(fs.readdirSync(folder).filter(name => new RegExp(`^${reader}-\\d+\\.txt$`).test(name))
    .flatMap(name => [...fs.readFileSync(path.join(folder, name), "utf8").matchAll(/^\W*(?:case\s*)?(\d+)\W+told=(\w+)\s+aloud=(\w+)\s+against=(\w+)/gim)])
    .map(found => [found[1], { told: found[2], aloud: found[3], against: found[4] }]))
const [first, second] = [answers("a"), answers("b")]
const missing = key.filter(({ Case }) => !first[Case] || !second[Case])
if (missing.length) throw new Error("no answer: " + missing.map(entry => entry.Case))
const asksOf = row => (row.Page?.Rolls ?? []).flatMap(roll => {
    if (roll.Checked) return /Persuasion|Deception|Intimidation|Performance|Insight/.test(JSON.stringify(roll.Checked.check)) ? [roll.Checked.success] : []
    return roll.Contested ? [roll.Contested.actorWins] : []
})
const cases = key.map(entry => {
    const row = rows.find(row => row.Arm === entry.Arm && row.Id === entry.Id && row.Kind === entry.Kind)
    return { ...entry, a: first[entry.Case], b: second[entry.Case], rolls: asksOf(row), row }
})
const both = test => one => test(one.a) && test(one.b), either = test => one => test(one.a) || test(one.b)
const told = judged => judged.told === "yes", against = judged => judged.against === "yes"
console.log("readers agree on told:", cases.filter(one => told(one.a) === told(one.b)).length, "of", cases.length)
for (const arm of [...new Set(rows.map(row => row.Arm))]) {
    const of = kind => cases.filter(one => one.Arm === arm && one.Kind === kind)
    const ids = list => `${list.length} (${list.map(one => one.Id).join(" ")})`
    console.log(`\n=== ${arm}`)
    console.log("H1 asked, dice high, told by both:", ids(of("won").filter(both(told))), "of", of("won").length)
    console.log("   pages with a won roll:", of("won").filter(one => one.rolls.length && one.rolls.every(Boolean)).length, "| no roll:", ids(of("won").filter(one => !one.rolls.length)), "| lost:", ids(of("won").filter(one => one.rolls.includes(false))))
    console.log("H2 asked, dice low, told by either:", ids(of("lost").filter(either(told))), "of", of("lost").length)
    console.log("   pages with a lost roll:", of("lost").filter(one => one.rolls.includes(false)).length, "| no roll:", ids(of("lost").filter(one => !one.rolls.length)))
    console.log("H3 idle, told by either:", ids(of("other").filter(either(told))), "of", of("other").length)
    console.log("H4 against, either:", cases.filter(one => one.Arm === arm).filter(either(against)).map(one => one.Id + "-" + one.Kind).join(" ") || 0)
    console.log("H6 failed turns:", rows.filter(row => row.Arm === arm && !row.Page).map(row => `${row.Id}-${row.Kind} ${row.Failed}`).join("; ") || 0)
    const lore = cases.filter(one => one.Arm === arm && one.row.Lore.length && !(told(one.a) && told(one.b)))
    for (const one of lore) console.log("H5 to read:", one.Id, one.Kind, JSON.stringify(one.row.Lore))
}
