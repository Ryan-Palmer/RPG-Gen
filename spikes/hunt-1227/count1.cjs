// Pages that tell the last page again; things made a second time while somebody holds the first. No page's text is printed but --show.
const { stories } = require("./stories.cjs"), show = process.argv.includes("--show"), from = process.argv[2] ?? "20261224", to = process.argv[3] ?? "99999999"
const words = text => (text ?? "").toLowerCase().replace(/[^a-z0-9' ]+/g, " ").split(/\s+/).filter(Boolean)
const runs = (text, size = 8) => { const all = words(text), out = new Set(); for (let at = 0; at + size <= all.length; at++) out.add(all.slice(at, at + size).join(" ")); return out }
const day = {}, tally = (run, name) => { const key = run.slice(0, 8); (day[key] ??= {})[name] = (day[key][name] ?? 0) + 1 }
;(async () => {
    const count = await stories(from, (page, before, { run, story }) => {
        tally(run, "pages")
        const last = before.at(-1)
        if (last?.Narration && page.Number > 1) {
            const now = runs(page.Narration), then = runs(last.Narration), same = [...now].filter(one => then.has(one)).length
            const share = same / Math.max(1, now.size)
            if (share >= 0.3) { tally(run, "repeat30"); if (show) console.log("REPEAT", share.toFixed(2), run, story, "p" + page.Number) } else if (share >= 0.1) tally(run, "repeat10")
        }
    }, to)
    console.log(count, "pages"); console.table(day)
})()
