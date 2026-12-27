// #499: the two readers of the named looks, and code's own match. No model.  node named-tally.cjs [show <folder>]
const fs = require("fs"), path = require("path"), lines = f => fs.readFileSync(path.join(__dirname, f), "utf8").trim().split(/\r?\n/).map(l => l.split("\t"));
const read = f => Object.fromEntries(lines(f).map(r => [r[0], { at: r[1], wants: r[2], back: r[3].startsWith("Y"), said: r[3], which: r[4] }]));
const a = read("named-a.tsv"), b = read("named-b.tsv"), rows = lines("named-key.tsv").map(([key, things, others, at]) => ({ key, things, others, at, a: a[key], b: b[key] }));
const known = x => x.at !== "NEW", n = (list, test) => list.filter(test).length;
for (const [name, list] of [["code names a told thing", rows.filter(r => r.things)], ["code names none", rows.filter(r => !r.things)]])
  console.log(`${name}: ${list.length} | at a known thing or trace both ${n(list, r => known(r.a) && known(r.b))}, at a THING both ${n(list, r => r.a.at === "THING" && r.b.at === "THING")} | wants only the SAME both ${n(list, r => r.a.wants === "SAME" && r.b.wants === "SAME")}, either ${n(list, r => r.a.wants === "SAME" || r.b.wants === "SAME")} | taken back both ${n(list, r => r.a.back && r.b.back)}, either ${n(list, r => r.a.back || r.b.back)}, only a ${n(list, r => r.a.back && !r.b.back)}`);
if (process.argv[2] === "show") for (const r of rows.filter(r => r.a.back || r.b.back)) console.log(`${r.key} ${r.a.back && r.b.back ? "BOTH" : r.a.back ? "a" : "b"} | code: ${r.things || "-"} | ${r.a.at}/${r.b.at} ${r.a.wants}/${r.b.wants} | a: ${r.a.said} | b: ${r.b.said}`);
