// The blind reader's sheets: each page once, with its things, and nothing of what the log has. No model.
//   node sheet.mjs <folder with cases.jsonl> <parts>
import fs from "node:fs"
const [, , folder, parts] = process.argv
const cases = fs.readFileSync(`${folder}/cases.jsonl`, "utf8").split("\n").filter(Boolean).map(JSON.parse)
const pages = Map.groupBy(cases, one => `${one.Story} p${one.Number}`)
const texts = [...pages.values()].map(some =>
  [`=== PAGE`, `THE PLAYER WROTE: ${some[0].Input}`, `THE PAGE: ${some[0].Narration}`, `THINGS:`,
    ...some.map(one => `- ${one.Id} | ${one.Thing} (${one.About}) | before: ${one.Before === "not made" ? "new or not known" : one.Before}`)].join("\n"))
const size = Math.ceil(texts.length / parts)
for (let part = 0; part < parts; part++) fs.writeFileSync(`${folder}/sheet-${part + 1}.txt`, texts.slice(part * size, (part + 1) * size).join("\n\n"))
console.log(`${texts.length} pages, ${cases.length} things, ${parts} sheets`)
