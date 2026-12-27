// Mixes the arms' pages into blind sheets. node sheets.cjs <people.jsonl> <out folder> <number of sheets> <run.jsonl>...
const fs = require("fs"), crypto = require("crypto"), path = require("path")
const [people, folder, count, ...runs] = process.argv.slice(2)
const lines = file => fs.readFileSync(file, "utf8").split("\n").filter(Boolean).map(line => JSON.parse(line))
const who = Object.fromEntries(lines(people).map(person => [person.id, person]))
const rows = runs.flatMap(lines).filter(row => row.Page)
const key = row => crypto.createHash("md5").update(`444-${row.Arm}-${row.Id}-${row.Kind}`).digest("hex")
const mixed = [...rows].sort((a, b) => key(a) < key(b) ? -1 : 1)
fs.mkdirSync(folder, { recursive: true })
fs.writeFileSync(path.join(folder, "key.json"), JSON.stringify(mixed.map((row, index) => ({ Case: index + 1, Arm: row.Arm, Id: row.Id, Kind: row.Kind }))))
const size = Math.ceil(mixed.length / count)
for (let sheet = 0; sheet < count; sheet++)
    fs.writeFileSync(path.join(folder, `cases-${sheet + 1}.md`), mixed.slice(sheet * size, (sheet + 1) * size).map((row, index) => {
        const person = who[row.Id]
        return `## Case ${sheet * size + index + 1}\n\n**PERSON**: ${person.name}\n**HIDDEN**: ${person.truth}\n**BEFORE**: ${person.before}\n**PLAYER**: ${row.Input}\n**PAGE**: ${row.Page.Narration}\n`
    }).join("\n"))
console.log(mixed.length, "cases")
