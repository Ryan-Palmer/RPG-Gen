// #545: the doubles (made in a place, and carried by a new person) whose page may show the thing out of their hands. node loose.mjs <shapes.jsonl>
import fs from "node:fs"
const seen = new Set(), loose = /\b(drop|fell|fall|tumbl|slip|slid|discard|abandon|lies|lay|lying|float|sink|half-buried|beside|beneath|rest(s|ed|ing)|sat|sits|toss|threw|throw|clatter|spill|snatch|grab|takes?|took|picks?|picked|hand(s|ed) (over|her|him|the|them)|gives?|gave|offers?|offered|retriev|find|found|left behind|on the (ground|floor|table|desk|counter)|from (his|her|their|its) (grip|grasp|hand))/i
let total = 0, hits = 0
for (const line of fs.readFileSync(process.argv[2], "utf8").trim().split("\n")) {
    const row = JSON.parse(line); if (!/^twice: [1-9]\d* CreateItem, [1-9]\d* carriers/.test(row.Shape)) continue
    const key = [row.Story.split("/")[0], row.Page, row.Thing, row.Beat].join(); if (seen.has(key)) continue; seen.add(key); total++
    const word = row.Thing.replace(/-?\d+$/, "").split("-").at(-1).slice(0, 5)
    const told = (row.Beat + " || " + row.Narration).split(/(?<=[.!?”"]) +|\n+/).filter(sentence => sentence.toLowerCase().includes(word) && loose.test(sentence))
    const item = row.Ops.map(op => JSON.parse(op).CreateItem).find(Boolean)
    if (!told.length && !loose.test(item.Description)) continue
    hits++; console.log(`## ${row.Run} ${row.Story} p${row.Page} ${row.Thing} -> ${item.Destination} | ${item.Description.slice(0, 90)}`); for (const sentence of told.slice(0, 3)) console.log("   - " + sentence.slice(0, 210))
}
console.log(total, "different answers,", hits, "shown")
