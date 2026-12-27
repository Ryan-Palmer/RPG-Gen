// The pages where the player tries to light something: the check, its number and what became of it.
const fs = require("fs")
const want = process.argv.slice(2).map(a => a.split("|"))
for (const [run, story, page] of want) {
  const dir = fs.readdirSync("I:/Repos/RPGGen/evals/runs").find(d => d.includes(run))
  for (const line of fs.readFileSync(`I:/Repos/RPGGen/evals/runs/${dir}/pages.jsonl`, "utf8").split("\n").filter(Boolean)) {
    const row = JSON.parse(line)
    if (!row.Page || row.Page.Number !== +page || !`${row.Scenario || row.Key}/${row.Seed ?? ""}`.startsWith(story)) continue
    console.log(`--- ${dir} ${row.Scenario} s${row.Seed} p${page}: ${row.Page.Input.slice(0, 160)}\n  ACTIONS ${JSON.stringify(row.Page.Actions).slice(0, 900)}\n  ROLLS ${JSON.stringify(row.Page.Rolls).slice(0, 700)}`)
  }
}
