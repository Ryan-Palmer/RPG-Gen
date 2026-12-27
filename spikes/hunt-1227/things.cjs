// Things made inside a weapon or armour; one thing made twice on a page, once as what a new person carries and once by itself. No model.
const { stories } = require("./stories.cjs"), show = process.argv.includes("--show"), from = process.argv[2] ?? "20261201"
const slug = text => text.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, ""), days = {}
const add = (run, name) => { const day = (days[run.slice(0, 8)] ??= { pages: 0, stories: 0 }); day[name] = (day[name] ?? 0) + 1 }
;(async () => {
    const items = new Map()
    const total = await stories(from, (page, before, { run, story }) => {
        const kinds = new Map(); for (const one of [...before, page]) for (const event of one.Events) if (event.ItemCreated) kinds.set(event.ItemCreated.Id, event.ItemCreated)
        add(run, "pages"); if (page.Number === 0) return
        const made = page.Events.filter(event => event.ItemCreated).map(event => event.ItemCreated)
        const inside = made.filter(item => { const box = item.Holder.InContainer && kinds.get(item.Holder.InContainer.Item); return box && (box.Kind.Weapon || box.Kind.Armor) })
        const moved = page.Events.filter(event => event.ItemTransferred?.toward?.InContainer).map(event => kinds.get(event.ItemTransferred.toward.InContainer.Item)).filter(box => box && (box.Kind.Weapon || box.Kind.Armor))
        if (inside.length) add(run, "insideWeapon"); if (moved.length) add(run, "movedInto")
        for (const item of inside) if (show) console.log("INSIDE", run, story, "p" + page.Number, item.Name, "in", item.Holder.InContainer.Item, item.Kind.Treasure ? "worth " + item.Kind.Treasure.worth : "")
        const slugs = made.filter(item => /^[a-z0-9]+(-[a-z0-9]+)+$/.test(item.Name)); if (slugs.length) add(run, "slugName")
        const people = page.Events.filter(event => event.CharacterCreated).map(event => event.CharacterCreated.Id)
        const stock = item => item.Kind.Weapon || item.Kind.Armor
        const twice = made.filter(item => !stock(item) && item.Holder.HeldBy && people.includes(item.Holder.HeldBy.Item) && made.some(other => other !== item && !stock(other) && slug(other.Name) === slug(item.Name) && JSON.stringify(other.Holder) !== JSON.stringify(item.Holder)))
        if (twice.length) { add(run, "sameTwice"); if (show) console.log("TWICE", run, story, "p" + page.Number, twice.map(item => item.Name).join(", ")) }
    })
    console.log(total, "pages"); console.table(days)
})()
