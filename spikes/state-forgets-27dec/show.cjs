// The sentences that may tell of a light going out, off fights and on them; one line for each page.
const fs = require("fs")
const rows = fs.readFileSync(".run/lights-495/rows.jsonl", "utf8").trim().split("\n").map(JSON.parse)
rows.filter(r => r.Out.length).forEach((r, i) =>
  console.log(`${i} ${r.Run.replace(/^202612/, "").slice(0, 26)}|${r.Story}|p${r.Page}${r.Round ? "R" : ""}| ${[...new Set(r.Out)].join(" // ").slice(0, 330)}`))
