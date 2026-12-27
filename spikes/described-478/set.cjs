// #478's sets, no model. Prints ids and counts only, never a line's text.
// node set.cjs sheet <draft.json> <folder>: the second reader's sheet (order by hash) and its key.
// node set.cjs freeze <draft.json> <folder> <out.json> <about> <all|marks>: drops each line on which the reader differs from the author or
// hesitates; "marks" keeps the numbers of the marks, picked by hash, "all" keeps every line left.
const fs = require("fs"), crypto = require("crypto")
const [mode, draftPath, folder, out, about, keep] = process.argv.slice(2)
const draft = JSON.parse(fs.readFileSync(draftPath, "utf8"))
const hash = text => crypto.createHash("md5").update("478" + text).digest("hex")
const byHash = (x, y) => hash(x.input) < hash(y.input) ? -1 : 1
const letters = "ABCD"
const sceneOf = item => draft.scenes.find(scene => scene.id === item.scene)
if (mode === "sheet") {
    const order = [...draft.items].sort(byHash)
    fs.mkdirSync(folder, { recursive: true })
    fs.writeFileSync(`${folder}/sheet.md`, order.map((item, index) => {
        const scene = sceneOf(item)
        return `K${index + 1}\nHero: ${item.actor}\nThere: ${scene.people.map((one, at) => `${letters[at]} ${one.name} [${one.concept}; ${one.look}]`).join("; ")}\nThe page: ${scene.page}\nThe player: ${item.input}\n`
    }).join("\n"))
    fs.writeFileSync(`${folder}/key.json`, JSON.stringify(order.map(item => item.id)))
    console.log(order.length, "items")
} else {
    const order = JSON.parse(fs.readFileSync(`${folder}/key.json`, "utf8"))
    const read = Object.fromEntries(fs.readFileSync(`${folder}/reader.txt`, "utf8").trim().split(/\r?\n/).map(line => { const [id, ...rest] = line.trim().split(/\s+/); return [order[+id.slice(1) - 1], rest] }))
    if (Object.keys(read).length !== order.length) throw new Error("answers missing")
    const agrees = item => {
        const [struck, near] = read[item.id]
        if (`${struck}${near}`.includes("?")) return false
        const who = letters[sceneOf(item).people.findIndex(one => one.name === item.who)]
        // A hero may strike something else (X) or nothing while guarding or talking, never somebody listed.
        return { struck: struck === who, unlisted: struck === "X", two: struck === "2", guarded: (struck === "-" || struck === "X") && near === who, talk: (struck === "-" || struck === "X") && near === who,
            // Nobody listed is struck; a swing at the air may be read as a strike at something or at nothing.
            nobody: struck === "X" || (item.shape === "air" && struck === "-") }[item.kind]
    }
    const good = draft.items.filter(agrees)
    const wanted = [["struck", "group", 8], ["struck", "plain", 16], ["unlisted", "sameword", 4], ["unlisted", "plain", 8], ["guarded", null, 10], ["talk", null, 10], ["two", null, 6], ["nobody", "absent", 16], ["nobody", "thing", 16], ["nobody", "air", 8]]
    const kept = wanted.flatMap(([kind, shape, number]) => {
        const fit = good.filter(item => item.kind === kind && (shape === null || item.shape === shape)).sort(byHash)
        console.log(kind, shape ?? "", "written", draft.items.filter(item => item.kind === kind && (shape === null || item.shape === shape)).length, "agreed", fit.length, "wanted", number)
        return keep === "all" ? fit : fit.slice(0, number)
    }).sort((x, y) => x.id < y.id ? -1 : 1)
    const scenes = draft.scenes.filter(scene => kept.some(item => item.scene === scene.id))
    fs.writeFileSync(out, JSON.stringify({ about, scenes, items: kept }, null, 1) + "\n")
    console.log("kept", kept.length, "lines,", scenes.length, "scenes; dropped as not agreed:", draft.items.filter(item => !good.includes(item)).map(item => item.id).join(" "))
}
