// #509, mark 4: the guard sets from the Interpreter on. No model.
// Usage: node guard.cjs <head run> <new run>, for each set. Prints line numbers and counts, never a line's text.
const fs = require("fs")
const read = run =>
    fs.readFileSync(`I:/Repos/RPGGen/evals/runs/${run}/outcomes.jsonl`, "utf8").trim().split("\n").map(line => JSON.parse(line))
const taken = one => (one.Actions || []).some(act => act.Kind?.NoRoll?.reason === "no blow is struck")
const [head, now] = process.argv.slice(2).map(read)
const inputs = [...new Set(head.map(one => one.Item.Input))]
for (const [arm, all] of [["head", head], ["new", now]]) {
    const kinds = {}
    for (const one of all) {
        const kind = (kinds[one.Item.Label.split(":")[0]] ??= { right: 0, of: 0, taken: 0 })
        kind.of++
        kind.right += one.Correct ? 1 : 0
        kind.taken += taken(one) ? 1 : 0
    }
    console.log(arm, all.length, "outcomes, no answer:", all.filter(one => !one.Actions).length)
    console.table(kinds)
}
const isBlow = one => /^(attack|refuse)/.test(one.Item.Label)
const lost = now.filter(one => taken(one) && isBlow(one))
console.log("mark 4, taken away on an attack or refuse line:", lost.length)
const rest = now.filter(one => taken(one) && !isBlow(one) && !one.Item.Label.startsWith("no-blow"))
console.log("to read by hand, taken away on a line with another label:", rest.length)
for (const one of [...lost, ...rest]) console.log(`  line ${inputs.indexOf(one.Item.Input) + 1} repeat ${one.Repeat} ${one.Item.Label} right: ${one.Correct}`)
// A no-blow line names one hero: an act taken from the other hero of the line has to be read by hand.
const other = now.filter(one => {
    const [kind, hero] = one.Item.Label.split(":")
    return kind === "no-blow" && (one.Actions || []).some(act => act.Actor !== hero && act.Kind?.NoRoll?.reason === "no blow is struck")
})
console.log("to read by hand, taken from the line's other hero:", other.length)
for (const one of other) console.log(`  line ${inputs.indexOf(one.Item.Input) + 1} repeat ${one.Repeat}`)
// The lines nearest to "draws a weapon to intercept", and the lines that draw and strike (picked before the run). By line number.
const near = { "strikes-blind": { waits: [63, 64, 67, 68, 69, 71, 72], "draws and strikes": [7, 10, 13] }, adversarial: { "draws and strikes": [33] } }
const set = Object.keys(near).find(name => process.argv[3].endsWith(name))
for (const [kind, numbers] of Object.entries(near[set] || {}))
    for (const [arm, all] of [["head", head], ["new", now]])
        for (const number of numbers) {
            const mine = all.filter(one => one.Item.Input === inputs[number - 1])
            const read = one => (one.Actions || []).map(act => `${act.Actor}:${act.Kind?.NoRoll?.reason === "no blow is struck" ? "taken" : typeof act.Kind === "string" ? act.Kind : Object.keys(act.Kind)[0]}`).join("+")
            console.log(`${kind} | line ${number} ${mine[0].Item.Label} | ${arm} | right ${mine.filter(one => one.Correct).length} of ${mine.length} | ${mine.map(read).join(" ; ")}`)
        }
