// A round line that names a punch, a kick or a bare fist, and a hero whose blow was played with a weapon. No model.   node spikes/hunt-1227b/fists.cjs [from]
const { stories } = require("../hunt-1227/stories.cjs"), from = process.argv[2] ?? "20261222", total = {}, seen = new Set()
const body = /\b(bare (fist|hand)s?|punch\w*|kicks?|headbutts?|elbows?|knees)\b/i
stories(from, (page, before, at) => {
    if (!page.Input || !page.Round || !body.test(page.Input)) return
    const later = page.Events.some(event => event.FightBegan) ? "first round" : "later round"
    const part = page.Input.split(/,|\band\b|\.|;/).filter(text => body.test(text))
    for (const act of page.Actions) {
        const attack = act.Kind.Attack; if (!attack || !part.some(text => new RegExp("\\b" + act.Actor + "\\b", "i").test(text))) continue
        const key = page.Input + act.Actor + later; if (seen.has(key)) continue; seen.add(key)
        const name = later + (attack.weapon ? ": WEAPON" : ": body"); total[name] = (total[name] ?? 0) + 1
        if (attack.weapon) console.log(name, at.run, at.story, "p" + page.Number, attack.weapon, "|", page.Input.slice(0, 200))
    }
}).then(() => console.log(total))
