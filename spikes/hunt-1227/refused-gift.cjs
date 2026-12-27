// A thing moved from a hero to somebody outside the party in the log, on a page whose words say they do not take it (candidates, to be read). No model.
const { stories } = require("./stories.cjs"), from = process.argv[2] ?? "20261220"
const no = /(did not|didn't|does not|doesn't|made no move to|without) (reach|take|taking|accept|touch|reaching|accepting|touching)|\bkeep your\b|pushe[sd] (it|the \w+) (back|away)|no use for (your|it|that|more)/i
let pages = 0, given = 0, told = 0, party = new Map()
stories(from, (page, before, { run, story }) => {
    pages++
    const heroes = new Set(page.Actions.map(act => act.Actor))
    const gifts = page.Events.filter(event => event.ItemTransferred?.toward?.HeldBy).filter(event => !heroes.has(event.ItemTransferred.toward.HeldBy.Item) && page.Actions.some(act => /\b(gives?|offers?|hands?|presents?)\b/i.test(act.Intent)))
    if (!gifts.length || page.Round) return
    given++
    if (no.test(page.Narration)) { told++; console.log(run, story, "p" + page.Number, gifts.map(event => event.ItemTransferred.item + ">" + event.ItemTransferred.toward.HeldBy.Item).join(","), "|", page.Input.slice(0, 150), "|", page.Narration.match(new RegExp(".{0,90}(?:" + no.source + ").{0,90}", "i"))?.[0]) }
}).then(() => console.log({ pages, given, told }))
