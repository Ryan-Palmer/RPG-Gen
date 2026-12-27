// CAST: a spell that was cast and paid for, told as failed (candidates, to be read). EARNED: an answer code calls earned, and the page does not tell it. TWOROLLS: a plain walk that was made a roll. No model.
const { stories } = require("./stories.cjs"), fs = require("fs"), from = process.argv[2] ?? "20261224", total = {}, add = name => total[name] = (total[name] ?? 0) + 1
const fail = /\b(fail\w*|nothing (happens|comes|answers|but)|no (light|warmth|answer|glow|spark)|refus\w*|fizzl\w*|sputter\w*|unanswered|mute|remains? (dark|silent|cold)|only (cold|the))\b/i
const root = "I:/Repos/RPGGen/evals/runs", told = new Map()
stories(from, (page, before, { run, story }) => {
    add("pages")
    const cast = page.Actions.find(act => act.Kind.Cast), paid = page.Events.some(event => event.ResourceSet?.resource?.startsWith("spell-slots")), refused = page.Rolls.some(roll => roll.Refused?.actor === cast?.Actor)
    if (cast && paid && !refused && !page.Round) { add("castPaid"); const heal = page.Events.some(event => event.Healed); if (fail.test(page.Beat) && !heal) { add("castCandidate"); console.log("CAST", run, story, "p" + page.Number, "|", page.Input.slice(0, 160), "|", page.Beat.slice(0, 420)) } }
    if (page.Actions.some(act => act.Kind.NoRoll?.reason?.startsWith("they have earned this answer"))) {
        add("earned"); const [scenario, seed] = story.split("@"), file = `${root}/${run}/stories/${scenario}-s${seed}/calls.jsonl`
        if (!told.has(file)) told.set(file, fs.existsSync(file) ? fs.readFileSync(file, "utf8").split("\n").filter(line => line.includes('"toldcheck"')).map(line => JSON.parse(line)) : [])
        const odds = told.get(file).filter(call => call.Number === page.Number).map(call => +(/YES ([\d.]+)/.exec(call.Odds)?.[1] ?? 0)); if (odds.length) { add("earnedJudged"); if (!odds.some(one => one >= 0.8)) { add("earnedNotTold"); console.log("EARNED", run, story, "p" + page.Number, odds.join(" ")) } }
    }
}).then(() => console.log(total))
