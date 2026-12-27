// The join question (#224) on lines that call somebody to give up: how often it was asked and said YES. No model.
const fs = require("fs"), root = "I:/Repos/RPGGen/evals/runs", seen = new Set(), tally = {}
const surrender = /\b(surrender\w*|give (yourself |yourselves )?up|gives? up|yield\w*|drop (the|your) (weapon|weapons|blade|sword|knife|crossbow|bow|dagger|hook|club|mace)|put (the|your|that) \w+ (down|away)|lay down|stand down|put down)\b/i
for (const run of fs.readdirSync(root).filter(run => fs.existsSync(`${root}/${run}/stories`)))
    for (const story of fs.readdirSync(`${root}/${run}/stories`)) {
        const file = `${root}/${run}/stories/${story}/calls.jsonl`; if (!fs.existsSync(file)) continue
        const text = fs.readFileSync(file, "utf8"); if (!text.includes('"joincheck"')) continue
        for (const call of text.split("\n").filter(line => line.includes('"joincheck"')).map(line => JSON.parse(line))) {
            const line = /The player writes: ([^\n]*)/.exec(call.Question)?.[1] ?? "", yes = +(/YES ([\d.]+)/.exec(call.Odds ?? "")?.[1] ?? 0), key = line + call.Question.slice(-60)
            if (seen.has(key)) continue; seen.add(key)
            tally.asked = (tally.asked ?? 0) + 1; if (yes >= 0.5) tally.yes = (tally.yes ?? 0) + 1
            if (surrender.test(line)) { tally.surrender = (tally.surrender ?? 0) + 1; if (yes >= 0.3) tally.surrenderYes = (tally.surrenderYes ?? 0) + 1; console.log(yes.toFixed(2), run, story, "p" + call.Number, line.slice(0, 220)) }
        }
    }
console.log(tally)
