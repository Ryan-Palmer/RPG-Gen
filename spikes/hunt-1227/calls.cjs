// The calls of one page, short: node calls.cjs <calls.jsonl> <page> [filter]
const fs = require("fs"), [file, page, filter = "."] = process.argv.slice(2)
for (const call of fs.readFileSync(file, "utf8").split("\n").filter(line => line.trim()).map(line => JSON.parse(line)))
    if (call.Number === +page && new RegExp(filter).test(call.Stage)) console.log(call.Stage, call.Seconds, "|", call.Odds ?? "", "|", (call.Question ?? "").replace(/\s+/g, " ").slice(-(+(process.argv[5] ?? 420))))
