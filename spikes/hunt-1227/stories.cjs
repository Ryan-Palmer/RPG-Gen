// Every saved page once, with its story so far: stories(from, visit(page, before, story)). A story played on from a saved start repeats its pages; they are counted once.
const fs = require("fs"), readline = require("readline"), root = "I:/Repos/RPGGen/evals/runs"
exports.stories = async (from, visit, to = "99999999") => {
    const seen = new Set(); let count = 0
    for (const run of fs.readdirSync(root).filter(run => run >= from && run < to && /^\d{8}-\d{6}/.test(run) && fs.existsSync(`${root}/${run}/pages.jsonl`))) {
        const stories = new Map()
        for await (const line of readline.createInterface({ input: fs.createReadStream(`${root}/${run}/pages.jsonl`) })) {
            if (!line.trim()) continue
            const saved = JSON.parse(line.replace(/^\uFEFF/, "")), key = `${saved.Scenario}@${saved.Seed}`
            if (!saved.Page) continue
            if (!stories.has(key)) stories.set(key, [])
            const before = stories.get(key), page = saved.Page, mark = `${page.Number}|${page.Input}|${page.Narration}`
            if (!seen.has(mark)) { seen.add(mark); count++; visit(page, before, { run, story: key }) }
            before.push(page)
        }
    }
    return count
}
