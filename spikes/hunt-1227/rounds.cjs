// Round pages: a won try to get out of a blow's way, and the blow lands in the same round; a blow made unarmed though the hero holds a weapon. No model.
const { stories } = require("./stories.cjs"), show = process.argv.includes("--show"), from = process.argv[2] ?? "20261222"
const away = /\b(dodg\w*|roll(s|ing)? (away|aside|clear|out)|evad\w*|duck\w*|sidestep\w*|avoid\w*|leap\w* (aside|clear|back)|div(e|es|ing) (away|aside|out|for))\b/i, days = {}
const add = (run, name) => { const day = (days[run.slice(0, 8)] ??= { rounds: 0 }); day[name] = (day[name] ?? 0) + 1 }
stories(from, (page, before, { run, story }) => {
    if (!page.Round) return
    add(run, "rounds")
    const heroes = [...new Set(before[0]?.Events.filter(event => event.CharacterCreated?.Kind === "PlayerCharacter").map(event => event.CharacterCreated.Id))]
    for (const act of page.Actions.filter(act => heroes.includes(act.Actor))) {
        const won = act.Kind.Check && away.test(act.Intent) && page.Rolls.some(roll => roll.Checked?.actor === act.Actor && roll.Checked.success && !roll.Checked.check.SavingThrow)
        if (won) { add(run, "wonAway"); const at = page.Rolls.findIndex(roll => roll.Checked?.actor === act.Actor && roll.Checked.success); if (page.Rolls.slice(at).some(roll => roll.Attacked?.target === act.Actor && roll.Attacked.hit)) { add(run, "wonAwayHit"); if (show) console.log("HIT", run, story, "p" + page.Number, act.Intent) } }
        const planned = page.Interpreted?.Answer.find(plan => plan.Actor === act.Actor && plan.Kind.Attack)
        if (act.Kind.Attack && !act.Kind.Attack.weapon && planned?.Kind.Attack.weapon) { add(run, "madeUnarmed"); if (show) console.log("UNARMED", run, story, "p" + page.Number, "|", page.Input, "|", planned.Kind.Attack.weapon) }
    }
}).then(count => { console.log(count, "pages"); console.table(days) })
