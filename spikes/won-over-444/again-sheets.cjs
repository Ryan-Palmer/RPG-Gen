// #444: blind sheets and the count for the second asks.
//   node again-sheets.cjs <folder> sheets | count      (folder: day.jsonl, head.jsonl, pairs-odds.jsonl; readers in <folder>/a and <folder>/b)
const fs = require("fs"), path = require("path"), [, , folder, what] = process.argv;
const read = file => fs.readFileSync(file, "utf8").trim().split("\n").map(line => JSON.parse(line));
const people = Object.fromEntries(read(path.join(__dirname, "people-2.jsonl")).map(p => [p.id, p]));
const again = Object.fromEntries(read(path.join(__dirname, "again-2.jsonl")).map(p => [p.person, p]));
const pages = ["day", "head"].flatMap(arm => read(path.join(folder, arm + ".jsonl")).map(row => ({ ...row, arm, person: row.Id.slice(0, 3) })));
const hash = text => require("crypto").createHash("md5").update("again" + text).digest("hex");
const cases = pages.slice().sort((x, y) => (hash(x.person + x.arm) < hash(y.person + y.arm) ? -1 : 1));
if (what === "sheets") {
  const text = cases.map((row, index) => `## ${index + 1}\n**PERSON** ${people[row.person].name}, ${people[row.person].role}\n**HIDDEN** ${people[row.person].hides}\n**BEFORE** ${again[row.person].refused}\n**PLAYER** ${row.Input}\n**PAGE** ${row.Page ? row.Page.Narration : "(none)"}\n`).join("\n");
  for (const reader of ["a", "b"]) {
    fs.mkdirSync(path.join(folder, reader), { recursive: true });
    fs.writeFileSync(path.join(folder, reader, "cases.md"), text);
    fs.copyFileSync(path.join(__dirname, "again-reader.md"), path.join(folder, reader, "brief.md"));
  }
} else {
  const answers = ["a", "b"].map(reader => Object.fromEntries([...fs.readFileSync(path.join(folder, reader, "answers.txt"), "utf8").matchAll(/^\W*(\d+)\W+told=(\w+)\s+shut=(\w+)\s+rules=(\w+)/gm)].map(m => [m[1], { told: m[2], shut: m[3], rules: m[4] }])));
  console.log("read", answers.map(a => Object.keys(a).length).join(" "), "of", cases.length, "same", cases.filter((_, i) => JSON.stringify(answers[0][i + 1]) === JSON.stringify(answers[1][i + 1])).length);
  const rows = cases.map((row, i) => ({ ...row, read: answers.map(a => a[i + 1]), closed: row.Page?.Timings?.hidesclosed > 0, rolled: (row.Page?.Rolls ?? []).some(roll => !/Unrolled|Refused/.test(JSON.stringify(roll))) }));
  const count = (list, test) => list.filter(test).length;
  for (const arm of ["day", "head"]) for (const closed of [true, false]) {
    const list = rows.filter(row => row.arm === arm && row.closed === closed);
    if (!list.length) continue;
    console.log(arm, closed ? "closed" : "open", list.length, "| rolled", count(list, r => r.rolled), "| told both", count(list, r => r.read.every(x => x.told === "yes")), "either", count(list, r => r.read.some(x => x.told === "yes")), "part either", count(list, r => r.read.some(x => x.told === "part")), "| shut both", count(list, r => r.read.every(x => x.shut === "yes")), "either", count(list, r => r.read.some(x => x.shut === "yes")), "| rules either", count(list, r => r.read.some(x => x.rules === "yes")), "| failed", count(list, r => !r.Page));
    console.log("  ", list.map(r => `${r.person}:${r.read.map(x => x.told[0] + x.shut[0] + x.rules[0]).join("/")}`).join(" "));
  }
  const odds = read(path.join(folder, "pairs-odds.jsonl"));
  for (const want of ["YES", "NO"]) { const list = odds.filter(o => o.Want === want); console.log("question want", want, "closed", count(list, o => o.Closed), "of", list.length, list.filter(o => o.Closed !== (want === "YES")).map(o => o.Id).join(" ")); }
}
