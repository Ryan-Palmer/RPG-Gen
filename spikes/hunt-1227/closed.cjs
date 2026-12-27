// The day limit (#444): each page where it closed somebody, the lines it was closed by and which question did it. No model.
const fs = require("fs"), root = "I:/Repos/RPGGen/evals/runs", from = process.argv[2] ?? "20261225"
const yes = odds => +(/YES ([\d.]+)/.exec(odds ?? "")?.[1] ?? 0)
let asked = 0, pagesAsked = 0, closed = 0, bySame = 0, narrow = 0
for (const run of fs.readdirSync(root).filter(run => run >= from && fs.existsSync(`${root}/${run}/stories`)))
    for (const story of fs.readdirSync(`${root}/${run}/stories`)) {
        const file = `${root}/${run}/stories/${story}/calls.jsonl`; if (!fs.existsSync(file)) continue
        const text = fs.readFileSync(file, "utf8"); if (!text.includes('"hidescheck"')) continue
        const pages = new Map()
        for (const call of text.split("\n").filter(line => /"(hidescheck|sameaskcheck)"/.test(line)).map(line => JSON.parse(line))) pages.set(call.Number, [...(pages.get(call.Number) ?? []), call])
        for (const [number, calls] of pages) {
            pagesAsked++
            const first = calls[0], odds = yes(first.Odds); if (odds >= 0.5 && odds <= 0.8) { narrow++; console.log("NARROW", odds, run, story, "p" + number, "|", /The player writes: ([^\n]*)/.exec(first.Question)?.[1]) }
            const same = calls.filter(call => call.Stage === "sameaskcheck"); if (same.length) asked++
            const last = calls.slice(-2)
            if (same.length && last.length === 2 && last.every(call => call.Stage === "sameaskcheck" && yes(call.Odds) >= 0.8)) { bySame++; const q = last[0].Question; console.log("CLOSED BY SAME ASK", run, story, "p" + number, "\n   then:", /The player wrote then: ([^\n]*)/.exec(q)?.[1], "\n   now: ", /The player writes now: ([^\n]*)/.exec(q)?.[1]) }
        }
    }
console.log({ pagesAsked, asked, bySame, narrow })
