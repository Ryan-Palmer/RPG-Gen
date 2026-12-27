// #545: the things of the doubles made in a place, counted by name; and those whose beat or description says that they are out of the hands.
import fs from "node:fs"
const names = {}, seen = new Set(), out = /\b(drop(s|ped|ping)?|let(s|ting)? (go|fall)|falls?|fell|slip(s|ped)|tumbl\w+|discarded|abandoned|half-buried|spill\w*|left behind|at \w+ feet|on the (ground|floor|desk|table|counter)|lies|lay|lying)\b/i
const cues = []
for (const line of fs.readFileSync(process.argv[2], "utf8").trim().split("\n")) {
    const row = JSON.parse(line); if (!/^twice: [1-9]\d* CreateItem, [1-9]\d* carriers.*place/.test(row.Shape)) continue
    const key = [row.Story.split("/")[0], row.Page, row.Thing, row.Beat].join(); if (seen.has(key)) continue; seen.add(key)
    const last = row.Thing.replace(/-?\d+$/, "").split("-").at(-1); (names[last] ??= []).push(row.Thing)
    const item = row.Ops.map(op => JSON.parse(op).CreateItem).find(Boolean)
    const told = row.Beat.split(/(?<=[.!?”"]) +|\n+/).filter(sentence => sentence.toLowerCase().includes(last.slice(0, 5)) && out.test(sentence))
    if (told.length || out.test(item.Description)) cues.push(`${row.Run} ${row.Story} p${row.Page} ${row.Thing} | ${item.Description.slice(0, 80)} | ${told.join(" ").slice(0, 260)}`)
}
console.log(Object.entries(names).sort((a, b) => b[1].length - a[1].length).map(([name, all]) => `${name} ${all.length}`).join(", "))
console.log("\nBEAT OR DESCRIPTION:", cues.length); for (const cue of cues) console.log("- " + cue)
