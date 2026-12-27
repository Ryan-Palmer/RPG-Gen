// #545: the doubles where the thing goes to a hero or a hero's own thing, or where several carry or make it. node risky.mjs <shapes.jsonl> hero|several
import fs from "node:fs"
const [file, which] = process.argv.slice(2), seen = new Set()
const heroes = /^(fenn|ysolde|bram|mira|hilde|pip|wren)(-|$)/
for (const line of fs.readFileSync(file, "utf8").trim().split("\n")) {
    const row = JSON.parse(line); if (!row.Shape.startsWith("twice")) continue
    const items = row.Ops.map(op => JSON.parse(op).CreateItem).filter(Boolean), people = row.Ops.map(op => JSON.parse(op).CreateCharacter).filter(Boolean)
    const hero = items.length > 0 && people.length > 0 && items.some(item => heroes.test(item.Destination)), several = items.length > 0 && items.length + people.length > 2
    if (which === "hero" ? !hero : !several) continue
    const key = [row.Story.split("/")[0], row.Page, row.Thing].join(); if (seen.has(key)) continue; seen.add(key)
    console.log(`## ${row.Run} ${row.Story} p${row.Page} ${row.Thing}  > ${row.Input.slice(0, 110)}`)
    for (const item of items) console.log(`  ITEM ${item.Name} x${item.Quantity} ${item.Category} -> ${item.Destination}`)
    for (const one of people) console.log(`  PERSON ${one.Name} ${JSON.stringify(one.Carrying)}`)
    const word = row.Thing.split("-").at(-1).slice(0, 5), told = (row.Beat + " || " + row.Narration).split(/(?<=[.!?”"]) +|\n+/).filter(sentence => sentence.toLowerCase().includes(word))
    for (const sentence of told.slice(0, 4)) console.log("   - " + sentence.slice(0, 230))
}
