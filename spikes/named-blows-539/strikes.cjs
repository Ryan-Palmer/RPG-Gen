// #539: what #509's frozen strike question already answered, in its saved runs, on the lines of count.fsx; the striking hero only.
// node strikes.cjs <folder of count.fsx> <runs folder> <evals/labelled>
const fs = require("fs"), [dir, runs, sets] = process.argv.slice(2)
const lines = path => fs.readFileSync(path, "utf8").trim().split(/\r?\n/)
const aim = Object.fromEntries(lines(`${dir}/reader1.txt`).map(line => { const [id, word] = line.split(/\s+/); return [id, word.replace("?", "")] }))
const found = {}
for (const [run, set] of [["20261225-111914-509-tune-w3-509", "strikes-509"], ["20261225-114034-509-g-frozen-509-gate", "strikes-509-gate"]]) {
    const items = JSON.parse(fs.readFileSync(`${sets}/${set}.json`, "utf8")), all = items.items ?? items
    const outcomes = lines(`${runs}/${run}/outcomes.jsonl`).map(JSON.parse)
    for (const row of lines(`${dir}/key.jsonl`).map(JSON.parse))
        for (const item of all.filter(item => item.input === row.input && item.actor === row.hero.toLowerCase()))
            found[row.id] = { kind: aim[row.id] === "N" ? "no blow" : "a blow", said: outcomes.filter(one => one.Id === item.id).map(one => one.Outcome) }
}
for (const kind of ["no blow", "a blow"]) {
    const some = Object.entries(found).filter(([, one]) => one.kind === kind)
    const gone = some.filter(([, one]) => one.said.every(word => word === "no-blow"))
    console.log(`the line means ${kind}: asked ${some.length} (${some.map(([id]) => id).join(" ")}), taken away ${gone.length} (${gone.map(([id]) => id).join(" ")})`)
}
