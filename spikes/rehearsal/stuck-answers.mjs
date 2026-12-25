// The readers' added questions, counted. node spikes/rehearsal/stuck-answers.mjs <folder with key.json and out/>
import fs from "node:fs"
const folder = process.argv[2]
const key = JSON.parse(fs.readFileSync(folder + "/key.json", "utf8"))
const rows = fs.readdirSync(folder + "/out").flatMap(file => fs.readFileSync(`${folder}/out/${file}`, "utf8").split("\n").filter(line => line.trim()).map(line => ({ Reader: file[0], ...JSON.parse(line) })))
for (const story of key) {
    console.log(`\n${story.Group} ${story.Scenario} ${story.Seed} (${story.Code})`)
    for (const row of rows.filter(row => row.Story === story.Code))
        console.log(`  ${row.Reader} read on ${row.ReadOn}, stuck from ${row.StuckFrom} ${row.StuckBy.join("+")} | ${row.StuckWhy}\n     standoffs: ${row.Standoffs.map(s => `${s.What} p${s.From}-${s.To}`).join("; ")}`)
}
