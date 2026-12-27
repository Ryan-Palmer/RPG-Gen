// Three counts on the player's lines. No model.
//  JOIN: a call to give up that was played as an invitation to join. DEAD: a roll put to somebody dead. FLAT: a blow meant to spare that killed. AFTER: a line that walks and then acts, refused as "not here" while the party did walk.
const { stories } = require("./stories.cjs"), from = process.argv[2] ?? "20261201", total = {}
const add = name => total[name] = (total[name] ?? 0) + 1, tell = (name, at, page, more = "") => { add(name); console.log(name, at.run, at.story, "p" + page.Number, "|", page.Input.slice(0, 260), more) }
const surrender = /\b(surrender\w*|give (yourself )?up|gives? up|yield\w*|drop (the|your|his|her)|put (the|your|down)[^."]*(down|blade|weapon)|lay down|stand down)\b/i
const spare = /\b(flat of|knock(s|ing)? (him|her|them|it|the \w+)?\s*(out|unconscious|senseless)|pommel|not to kill|without killing|non-?lethal|alive|subdue\w*|hilt)\b/i
stories(from, (page, before, at) => {
    if (!page.Input) return; add("pages")
    const dead = new Set(); for (const one of before) for (const event of [...one.Events, ...(one.Arced ?? [])]) if (event.LifeChanged) event.LifeChanged.life === "Dead" ? dead.add(event.LifeChanged.who) : dead.delete(event.LifeChanged.who)
    const asked = page.Events.find(event => event.JoinRefused || event.CompanionJoined || event.PartyJoined)
    if (asked) { add("joinPages"); if (surrender.test(page.Input)) tell("JOIN", at, page) }
    const talk = page.Actions.find(act => dead.has(act.Kind.Check?.against ?? act.Kind.Contest?.opponent) && ["Persuasion", "Intimidation", "Deception", "Insight"].includes(act.Kind.Check?.check.SkillCheck?.skill ?? act.Kind.Contest?.check.SkillCheck?.skill))
    if (talk) tell("DEAD", at, page)
    if (page.Round && spare.test(page.Input)) { add("spareLines"); const kills = page.Events.filter(event => event.LifeChanged?.life === "Dead"); if (kills.length) tell("FLAT", at, page, "KILLED " + kills.map(event => event.LifeChanged.who)) }
    const moved = page.Events.find(event => event.PartyMoved)
    if (moved && !page.Round && page.Rolls.some(roll => /not here$|here to attack$/.test(roll.Refused?.reason ?? ""))) tell("AFTER", at, page)
}).then(() => console.log(total))
