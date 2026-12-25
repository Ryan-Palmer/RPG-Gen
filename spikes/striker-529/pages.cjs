// #529: pages on which somebody may strike at a hero outside a fight, for blind readers. No model.
// node pages.cjs make <list.jsonl> <folder>, then node pages.cjs count <folder> after r1.txt and r2.txt. Input: strikers.fsx.
// "sample": 200 by hash of the pages with somebody there who is not hostile and a word for a blow in the text (a filter for this count only, never in play).
// "refused": every page on which a blow at somebody was refused as "not hostile".
const fs = require("fs"), crypto = require("crypto")
const [mode, a, b] = process.argv.slice(2)
const hash = text => crypto.createHash("md5").update("529" + text).digest("hex")
const letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ"
const blow = /\b(str(ike|ikes|uck|iking)|slam\w*|lung\w*|sw(ing|ings|ung|inging)|blows?|claw\w*|bit(e|es|ing)|hits?|swip\w*|slash\w*|stab\w*|punch\w*|kick\w*|lash\w*|crash\w*|hurl\w*|smash\w*|attack\w*|knock\w*|charg\w*)\b/i
if (mode === "make") {
    const all = fs.readFileSync(a, "utf8").trim().split("\n").map(line => JSON.parse(line))
    const calm = all.filter(row => row.near.some(one => one.attitude !== "Hostile"))
    const worded = calm.filter(row => blow.test(row.text))
    const refused = all.filter(row => row.refused)
    const sample = worded.filter(row => !row.refused).sort((x, y) => hash(x.text) < hash(y.text) ? -1 : 1).slice(0, 200)
    const read = [...sample.map(row => ({ ...row, why: "sample" })), ...refused.map(row => ({ ...row, why: "refused" }))].sort((x, y) => hash(y.text + "o") < hash(x.text + "o") ? -1 : 1)
    fs.mkdirSync(b, { recursive: true })
    fs.writeFileSync(`${b}/list.md`, read.map((row, index) => `S${index + 1}\nHeroes: ${row.heroes.join(", ")}\nOthers: ${row.near.map((one, at) => `${letters[at]} ${one.name} [${one.concept}]`).join("; ")}\nThe player writes: ${row.input}\nThe page: ${row.text}\n`).join("\n"))
    fs.writeFileSync(`${b}/key.json`, JSON.stringify(read.map((row, index) => ({ ...row, id: `S${index + 1}` }))))
    console.log("pages outside a fight", all.length, "with somebody not hostile there", calm.length, "with a word for a blow", worded.length, "sample", sample.length, "refused", refused.length)
} else {
    const key = JSON.parse(fs.readFileSync(`${a}/key.json`, "utf8"))
    const answers = [1, 2].map(reader => Object.fromEntries(fs.readFileSync(`${a}/r${reader}.txt`, "utf8").trim().split(/\r?\n/).map(line => line.trim().split(/\s+/))))
    const bad = key.filter(row => answers.some(one => !/^([A-Z]+|-|\?)$/.test(one[row.id] ?? "")))
    if (bad.length) throw new Error("unreadable " + bad.map(row => row.id).join())
    console.log("same answer", key.filter(row => answers[0][row.id] === answers[1][row.id]).length, "of", key.length)
    for (const why of ["sample", "refused"]) {
        const rows = key.filter(row => row.why === why)
        const strikers = row => row.near.filter((_, at) => answers.every(one => one[row.id].includes(letters[at])))
        const struck = rows.filter(row => strikers(row).length)
        const stay = struck.filter(row => strikers(row).some(one => one.attitude !== "Hostile"))
        console.log(`\n${why}: ${rows.length}; somebody listed strikes at a hero ${struck.length}; one of them is not hostile when the page ends ${stay.length}`)
        for (const row of stay) console.log(`  ${row.id} ${row.run === "PLAY" ? "PLAY" : `${row.run} ${row.story}`} p${row.page} | ${strikers(row).map(one => one.name).join(", ")} | hurt op ${row.hurts.length ? row.hurts.join(" / ") : "none"} | lost against them ${row.lost.filter(id => strikers(row).some(one => one.id === id)).length} | won ${row.won.filter(id => strikers(row).some(one => one.id === id)).length}`)
        // How well a lost check against somebody would tell that they strike.
        const lost = rows.filter(row => row.near.some(one => one.attitude !== "Hostile" && row.lost.includes(one.id)))
        console.log("  a check lost against somebody not hostile:", lost.length, "of them that one strikes:", lost.filter(row => strikers(row).some(one => row.lost.includes(one.id))).length)
    }
}
