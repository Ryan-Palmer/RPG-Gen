// #539: the two readers' AIM and KEEP beside whom the game struck. node join.cjs <folder of count.fsx>
const fs = require("fs"), dir = process.argv[2]
const key = fs.readFileSync(`${dir}/key.jsonl`, "utf8").trim().split("\n").map(JSON.parse)
const read = name => Object.fromEntries(fs.readFileSync(`${dir}/${name}`, "utf8").trim().split(/\r?\n/).map(line => { const [id, aim, keep] = line.trim().split(/\s+/); return [id, { aim: aim.replace("?", ""), keep: (keep ?? "-").replace("?", ""), sure: !aim.includes("?") }] }))
const one = read("reader1.txt"), two = read("reader2.txt"), groups = {}
for (const row of key) {
    const [a, b] = [one[row.id], two[row.id]]
    const judge = r => r.aim === row.struck ? "right" : r.aim === "N" ? "no blow" : r.aim === "X" ? "somebody or something else" : r.aim.length > 1 ? "fits several" : "another here"
    const verdict = judge(a) === judge(b) ? judge(a) : `readers differ (${judge(a)} / ${judge(b)})`
    const kept = a.keep.includes(row.struck) && b.keep.includes(row.struck) ? " KEPT SAFE" : ""
    const how = row.name ? "name" : row.look ? "look" : "neither"
    const group = `${verdict}${kept}`
    groups[group] ??= {}; groups[group][how] ??= [0, 0]; groups[group][how][0]++; groups[group][how][1] += row.acts
    if (verdict !== "right" || how !== "name" || row.alike) console.log(`${row.id} ${row.run}/${row.story} p${row.page} x${row.acts} | ${group} [${a.aim} ${b.aim}, struck ${row.struck} of ${row.here}] | ${how}${row.alike ? " ALIKE" : ""} (${row.words}) | ${row.hero} -> ${row.who}\n     line: ${row.run === "PLAY" ? "(a play story)" : row.input}\n     act: ${row.run === "PLAY" ? "" : row.intent}`)
}
console.log("lines (acts):", JSON.stringify(groups, null, 1))
