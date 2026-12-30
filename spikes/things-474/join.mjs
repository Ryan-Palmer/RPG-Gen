// The log beside the blind reader, for each thing. No model.
//   node join.mjs <folder> [--list]
import fs from "node:fs"
const folder = process.argv[2]
const lines = file => fs.readFileSync(`${folder}/${file}`, "utf8").split(/\r?\n/).filter(Boolean)
const cases = lines("cases.jsonl").map(JSON.parse)
const answers = new Map(fs.readdirSync(folder).filter(file => /^answers-\d+\.txt$/.test(file)).flatMap(lines)
  .map(line => line.replace(/^- /, "").split("|").map(part => part.trim())).map(([id, answer, asked, words]) => [id, { answer, asked, words }]))
const first = name => name.split(" ")[0].toLowerCase()
const verdict = one => {
  const read = answers.get(one.Id)
  if (!read) return "no answer"
  const { answer } = read
  const isHeld = one.Kind.startsWith("gained")
  if (answer.startsWith("hero")) {
    if (!isHeld) return "TOLD HELD, LOG LIES"
    return first(answer.slice(5).trim()) === first(one.Holder) ? "agree" : "other hero"
  }
  if (answer === "lies" || answer === "gone" || answer === "person") {
    if (isHeld) return `TOLD ${answer}, LOG HELD`
    return answer === "lies" ? "agree" : `told ${answer}, log lies`
  }
  return answer === "untold" && (one.Kind.endsWith("new")) ? `NEW ${isHeld ? "held" : "lies"}, UNTOLD` : answer
}
const table = Map.groupBy(cases, verdict)
for (const [name, some] of [...table].sort((a, b) => b[1].length - a[1].length))
  console.log(`${String(some.length).padStart(4)}  ${name}   (${Object.entries(Object.groupBy(some, one => one.Kind)).map(([kind, those]) => `${kind} ${those.length}`).join(", ")})`)
if (process.argv.includes("--list"))
  for (const [name, some] of table) if (name !== "agree" && name !== "untold" && name !== "unsure") {
    console.log(`\n## ${name}`)
    for (const one of some) console.log(`${one.Id} [${answers.get(one.Id)?.asked}]${one.IsRound ? " ROUND" : ""} ${answers.get(one.Id)?.answer} "${answers.get(one.Id)?.words}"\n     IN: ${one.Input.slice(0, 170)}`)
  }
