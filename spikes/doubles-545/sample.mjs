// #545: a sample of one shape to read. node sample.mjs <shapes.jsonl> <shape part> <count> [skip]
import fs from "node:fs"
const [file, part, count, skip = "0"] = process.argv.slice(2), seen = new Set()
const rows = fs.readFileSync(file, "utf8").trim().split("\n").map(line => JSON.parse(line)).filter(row => row.Shape.includes(part))
    .filter(row => { const key = [row.Story.split("/")[0], row.Page, row.Thing].join(); return !seen.has(key) && seen.add(key) })
let seed = 545; const next = () => (seed = (seed * 1103515245 + 12345) % 2147483648) / 2147483648
const picked = rows.map(row => [next(), row]).sort((a, b) => a[0] - b[0]).map(pair => pair[1]).slice(+skip, +skip + +count)
const word = row => row.Thing.split(" IN ")[0].toLowerCase().replace(/[^a-z]+/g, " ").trim().split(" ").at(-1)
for (const row of picked) {
    console.log(`## ${row.Run} ${row.Story} p${row.Page} [${row.Shape}] ${row.Thing}`)
    console.log("> " + row.Input.slice(0, 160))
    for (const op of row.Ops) { const o = JSON.parse(op), c = o.CreateCharacter, i = o.CreateItem
        console.log(c ? `  PERSON ${c.Name} (${c.StatBlock}) carries ${JSON.stringify(c.Carrying)}` : i ? `  ITEM ${i.Name} x${i.Quantity} ${i.Category} -> ${i.Destination} | ${i.Description}` : "  " + op) }
    for (const sentence of (row.Beat + " || " + row.Narration).split(/(?<=[.!?”"]) +|\n+/)) if (sentence.toLowerCase().includes(word(row).slice(0, 5))) console.log("   - " + sentence.slice(0, 220))
}
