// #526: the blind readers' sheets, and the count after them. No model.
// node sheets.cjs make <targets.jsonl> <folder>: sheet-1..4.md and key.json. node sheets.cjs count <folder>: after r1-<n>.txt and r2-<n>.txt.
// Read: every different blow outside a fight whose target the game kept and with somebody besides the party there; in a fight with two or more
// others there, every one where the words name somebody else and not the one struck, and 150 of the rest by hash.
const fs = require("fs"), crypto = require("crypto")
const [mode, a, b] = process.argv.slice(2)
const hash = text => crypto.createHash("md5").update("526" + text).digest("hex")
const letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ"
const nameOf = one => one.replace(/ \[.*$/, "")
const plain = one => one.replace(/; (Hostile|Unfriendly|Indifferent|Friendly|Helpful|Neutral)\]$/, "]")

if (mode === "make") {
    const rows = fs.readFileSync(a, "utf8").trim().split("\n").map(line => JSON.parse(line)).filter(row => row.struckId && row.count > 0 && row.here.includes(row.struck))
    // Two with one name and one look are one letter: a reader cannot tell them apart.
    const people = row => [...new Map(row.here.split(/(?<=\]), /).map(one => [plain(one), one])).values()]
    const at = (row, who) => letters[people(row).findIndex(one => plain(one) === plain(who))] ?? "?"
    const isNamed = (row, name) => row.input.toLowerCase().includes(name.replace(/^(the|an?) /i, "").toLowerCase())
    const distinct = [...new Map(rows.map(row => [row.hero + row.input + row.here + row.struckId, row])).values()].sort((x, y) => hash(x.input + x.hero) < hash(y.input + y.hero) ? -1 : 1)
    const outside = distinct.filter(row => !row.fight)
    const inside = distinct.filter(row => row.fight && row.count > 1)
    const odd = inside.filter(row => !isNamed(row, nameOf(row.struck)) && people(row).some(one => nameOf(one) !== nameOf(row.struck) && isNamed(row, nameOf(one))))
    const rest = inside.filter(row => !odd.includes(row)).slice(0, 150)
    const why = row => !row.fight ? "outside" : odd.includes(row) ? "odd" : "sample"
    const read = [...outside, ...odd, ...rest].sort((x, y) => hash(y.input + y.hero) < hash(x.input + x.hero) ? -1 : 1)
    fs.mkdirSync(b, { recursive: true })
    const size = Math.ceil(read.length / 4)
    for (let part = 0; part < 4; part++)
        fs.writeFileSync(`${b}/sheet-${part + 1}.md`, read.slice(part * size, (part + 1) * size).map((row, index) =>
            `T${part * size + index + 1}\nThe page before ends: ${row.before.split(/\s+/).slice(-60).join(" ")}\nThe player writes: ${row.input}\nHERO: ${row.hero}\nHERE: ${people(row).map((one, index) => `${letters[index]} ${plain(one)}`).join("; ")}\n`).join("\n"))
    fs.writeFileSync(`${b}/key.json`, JSON.stringify(read.map((row, index) => ({ ...row, id: `T${index + 1}`, why: why(row), letter: at(row, row.struck), plannedLetter: at(row, row.planned) }))))
    console.log("outside", outside.length, "in a fight with two or more", inside.length, "odd", odd.length, "sample", rest.length, "read", read.length)
} else {
    const key = JSON.parse(fs.readFileSync(`${a}/key.json`, "utf8"))
    const answers = reader => Object.fromEntries([1, 2, 3, 4].flatMap(part => fs.readFileSync(`${a}/r${reader}-${part}.txt`, "utf8").trim().split(/\r?\n/)).map(line => line.trim().split(/\s+/)).map(([id, aim, keep]) => [id, { aim, keep }]))
    const [one, two] = [answers(1), answers(2)]
    const missing = key.filter(row => !one[row.id] || !two[row.id])
    const wrong = [one, two].flatMap(all => Object.entries(all).filter(([, answer]) => !/^([A-Z]+)$/.test(answer.aim ?? "") || !/^([A-Z]+|-)$/.test(answer.keep ?? "")).map(([id]) => id))
    if (wrong.length) throw new Error("unreadable " + wrong.join())
    if (missing.length) throw new Error("missing " + missing.map(row => row.id).join())
    // Another than the one meant: the words mean somebody who is there, and it is not the one struck.
    const isOther = (row, answer) => !/[XN]/.test(answer.aim) && !answer.aim.includes(row.letter)
    const isKept = (row, answer) => answer.keep.includes(row.letter) && !answer.aim.includes(row.letter)
    for (const why of ["outside", "odd", "sample"]) {
        const rows = key.filter(row => row.why === why)
        const both = test => rows.filter(row => test(row, one[row.id]) && test(row, two[row.id]))
        const either = test => rows.filter(row => test(row, one[row.id]) || test(row, two[row.id]))
        console.log(`\n${why}: ${rows.length} read; the same aim from both ${rows.filter(row => one[row.id].aim === two[row.id].aim).length}`)
        const split = found => `${found.length} (refused ${found.filter(row => row.refused).length})`
        console.log("  nobody struck in the words, both:", split(both((_, answer) => answer.aim === "N")), "| meant for somebody not listed, both:", split(both((_, answer) => answer.aim === "X")))
        console.log("  another than the one meant, both:", both(isOther).length, "either:", either(isOther).length, "| one whom the words protect, both:", both(isKept).length, "either:", either(isKept).length)
        for (const row of either((row, answer) => isOther(row, answer) || isKept(row, answer))) {
            const [x, y] = [one[row.id], two[row.id]]
            const step = row.fight ? "orders" : row.letter === row.plannedLetter ? "plan" : [x, y].every(answer => answer.aim.includes(row.plannedLetter)) ? "attack question" : "both steps"
            console.log(`  ${row.id} ${row.run === "PLAY" ? "PLAY" : row.run + " " + row.story} p${row.page} ${step} | ${x.aim}/${x.keep} ${y.aim}/${y.keep} | struck ${row.letter} planned ${row.plannedLetter} | ${row.refused ? "refused" : row.dead ? "DEAD" : row.hurt ? "hurt" : "missed"}`)
        }
    }
}

// Added after the answers were read: how often a real blow lands where it is meant, and how often the rule on people who are not hostile refuses one.
if (mode === "count") {
    const key = JSON.parse(fs.readFileSync(`${a}/key.json`, "utf8"))
    const answers = [1, 2].map(reader => Object.fromEntries([1, 2, 3, 4].flatMap(part => fs.readFileSync(`${a}/r${reader}-${part}.txt`, "utf8").trim().split(/\r?\n/)).map(line => line.trim().split(/\s+/)).map(([id, aim, keep]) => [id, { aim, keep }])))
    const all = test => row => answers.every(one => test(one[row.id], row))
    const real = key.filter(all(answer => !/[NX]/.test(answer.aim)))
    const right = all((answer, row) => answer.aim.includes(row.letter))
    const calm = row => !/Hostile\]$/.test(row.struck)
    for (const [name, rows] of [["outside a fight", real.filter(row => !row.fight)], ["in a fight", real.filter(row => row.fight)]])
        console.log(`\n${name}: a blow at somebody listed ${rows.length}, struck as meant ${rows.filter(right).length}; with two or more others there ${rows.filter(row => row.count > 1).length}`)
    const outside = real.filter(row => !row.fight)
    const meant = outside.filter(row => calm(row) && right(row))
    console.log("meant for somebody not hostile:", meant.length, "refused for that:", meant.filter(row => /not hostile/.test(row.refused)).map(row => row.id).join())
    const guarded = key.filter(row => !row.fight).filter(all(answer => answer.keep !== "-"))
    console.log("outside, words protect somebody there:", guarded.length, "with a blow by this hero:", guarded.filter(row => outside.includes(row)).length)
    console.log("no blow by this hero, outside:", key.filter(row => !row.fight).filter(all(answer => answer.aim === "N")).length)
}
