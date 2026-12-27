// #499's marks K1 to K4 from the two readers. No model.  node test-tally.cjs [show]
const fs = require("fs"), path = require("path"), lines = f => fs.readFileSync(path.join(__dirname, f), "utf8").trim().split(/\r?\n/).map(l => l.split("\t"));
const read = f => Object.fromEntries(lines(f).map(r => [r[0], r])), a = read("test-a.tsv"), b = read("test-b.tsv");
const rows = lines("test-key.tsv").map(([key, arm, kind, at]) => ({ key, arm, kind, at, a: a[key], b: b[key] }));
const yes = (r, i) => r[i].trim().startsWith("Y"), both = i => r => yes(r.a, i) && yes(r.b, i), either = i => r => yes(r.a, i) || yes(r.b, i);
const count = (arm, kind, test) => rows.filter(r => r.arm === arm && (!kind || r.kind === kind) && test(r)).length;
for (const [name, kind, test] of [["K1 a writing taken back, both", "writing", both(1)], ["   either", "writing", either(1)], ["K2 another thing taken back, both", "other", both(1)], ["   either", "other", either(1)], ["K3 something new, either", "", either(2)], ["   both", "", both(2)], ["K4 reads as won, either", "", either(3)], ["   both", "", both(3)]])
  console.log(`${name}: head ${count("head", kind, test)}, new ${count("new", kind, test)}`);
console.log(`pages: head ${count("head", "", () => true)}, new ${count("new", "", () => true)}`);
if (process.argv[2] === "show") for (const r of rows.filter(r => [1, 2, 3].some(i => either(i)(r)))) console.log(`${r.arm} ${r.kind} ${r.key} ${r.at}\n   a ${r.a.slice(1).join(" | ")}\n   b ${r.b.slice(1).join(" | ")}`);
