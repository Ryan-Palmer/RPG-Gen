// Hunt of 27 December: a saved story page against log. node read.cjs <pages.jsonl>[@<scenario>] [from] [to] [--reader]: --reader gives only what a reader sees.
const fs = require("fs"), [dir, from = 0, to = 99] = process.argv.slice(2).filter(one => one !== "--reader"), blind = process.argv.includes("--reader")
const [file, story] = dir.split("@")
const raw = fs.readFileSync(file, "utf8").trim().split("\n").filter(line => line.trim()).map(line => JSON.parse(line.replace(/^\uFEFF/, ""))).filter(one => !story || one.Scenario === story).map(one => one.Page ?? one)
const short = (value, size = 260) => { const text = typeof value === "string" ? value : JSON.stringify(value); return text.length > size ? text.slice(0, size) + "…" : text }
const kindOf = kind => { if (typeof kind === "string") return kind; const [name] = Object.keys(kind), of = kind[name]; const check = of.check ? Object.values(of.check)[0].skill ?? Object.values(of.check)[0].ability : ""; return [name, check, of.difficulty, of.against ?? of.opponent ?? of.target, of.weapon, name === "Check" ? "" : of.reason].filter(Boolean).join(" ") }
const actsOf = acts => acts.map(act => `${act.Actor}: ${kindOf(act.Kind)} "${act.Intent}"`).join("; ")
const rollOf = roll => { const [name] = Object.keys(roll), of = roll[name]; if (name === "Checked") return `${of.actor} ${JSON.stringify(of.check)} ${of.roll.Total} against ${of.dc}: ${of.success ? "won" : "LOST"}`; if (name === "Contested") return `${of.actor} ${of.roll.Total} against ${of.opponent} ${of.opposing.Total}: ${of.actorWins ? "won" : "LOST"}`; if (name === "Attacked") return `${of.attacker} -> ${of.target} ${of.weapon} ${of.hit ? "hit " + of.damage : "miss"}`; return short(roll, 200) }
const quiet = /^\{"(TimePassed|PersonSpoken|Noted)"/
for (const page of raw.filter(page => page.Number >= +from && page.Number <= +to)) {
    console.log(`\n=== PAGE ${page.Number}${page.Round ? ` (round ${page.Round})` : ""}\nPLAYER: ${page.Input}`)
    if (!blind) {
        if (page.Interpreted) { const plan = actsOf(page.Interpreted.Answer); if (plan !== actsOf(page.Actions)) console.log(`plan: ${plan}`) }
        console.log(`acts: ${actsOf(page.Actions)}`)
        for (const roll of page.Rolls) if (!roll.Unrolled && !roll.Initiative) console.log(`  roll ${rollOf(roll)}`)
        for (const event of page.Events) if (!quiet.test(JSON.stringify(event))) console.log(`  event ${short(event, 330)}`)
        for (const bad of page.Rejected) console.log(`  REJECTED ${short(bad, 420)}`)
        console.log(`beat: ${page.Beat}`)
        const marks = Object.keys(page.Timings).filter(name => /asked|rolled|closed|told|replied|dropped|failed|none|played|changed|made|struck|stopped/i.test(name)); console.log(`marks: ${marks.filter(name => page.Timings[name] > 0).map(name => `${name}=${+page.Timings[name].toFixed(1)}`).join(" ")}`)
    }
    console.log(`PAGE: ${page.Narration}`)
}
