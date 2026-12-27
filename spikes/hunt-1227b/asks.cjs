// Side questions on saved pages: lines that joined or were refused a join (JOIN), blows taken away by the strike question (NONE),
// throws outside a fight that left the weapon on the ground (THROW). No model.
//   node spikes/hunt-1227b/asks.cjs [from]
const { stories } = require("../hunt-1227/stories.cjs"), from = process.argv[2] ?? "20261224", total = {}
const add = name => total[name] = (total[name] ?? 0) + 1
stories(from, (page, before, at) => {
    if (!page.Input) return; add("pages")
    const tell = (name, more = "") => { add(name); console.log(name, at.run, at.story, "p" + page.Number, "|", page.Input.slice(0, 230), more) }
    const joined = page.Events.filter(event => event.JoinRefused || event.CompanionJoined || event.PartyJoined)
    if (joined.length) tell("JOIN", "=> " + joined.map(event => Object.keys(event)[0] + " " + Object.values(event)[0].who))
    if (page.Actions.some(act => act.Kind.NoRoll && /no blow is struck/.test(act.Kind.NoRoll.reason ?? act.Kind.NoRoll))) tell("NONE")
    const ground = page.Events.filter(event => event.ItemTransferred?.toward.InLocation)
    if (!page.Round && /\b(throw|throws|hurl|hurls|fling|flings)\b/i.test(page.Input) && ground.length) tell("THROW", "=> " + ground.map(event => event.ItemTransferred.item) + " " + page.Rolls.map(roll => roll.Refused?.reason ?? "roll").join("; "))
}).then(() => console.log(total))
