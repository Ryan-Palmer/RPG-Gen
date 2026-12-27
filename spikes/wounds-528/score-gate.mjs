// #528: the readers' answers beside the arms.
//   node spikes/wounds-528/score-gate.mjs <folder> <reader file> <reader file> [third reader file]
import fs from "fs";
const [dir, ...files] = process.argv.slice(2);
const rows = (file) => fs.readFileSync(`${dir}/${file}`, "utf8").trim().split(/\r?\n/).map((line) => line.split("\t"));
const key = rows("key.tsv").map(([id, told, kind, page]) => ({ id, arm: told.toLowerCase() === "true" ? "new" : "head", kind, page }));
const read = files.map((file) => new Map(rows(file).map(([id, told, words, harm, beat, quote]) => [id, { told, words, harm, beat, quote }])));
read.slice(0, 2).forEach((one, index) => key.forEach(({ id }) => { if (!one.has(id)) throw new Error(`${files[index]}: no ${id}`); }));

const marks = { old: (r) => r.told === "old", long: (r) => r.words === "long", harm: (r) => r.harm !== "no", lost: (r) => r.beat === "lost" };

// "old" needs both readers. A fault counts when both see it, or when one does and the third reader agrees.
const holds = (name, id) => {
  const [a, b] = read.slice(0, 2).map((one) => marks[name](one.get(id)));
  if (a === b) return a;
  if (name === "old") return false;
  return read[2]?.has(id) ? marks[name](read[2].get(id)) : undefined;
};

for (const arm of ["new", "head"]) for (const kind of ["later", "first"]) {
  const items = key.filter((item) => item.arm === arm && item.kind === kind);
  const count = (name) => items.filter((item) => holds(name, item.id)).length;
  console.log(arm, kind, `${items.length} pages: old ${count("old")}, long ${count("long")}, harm ${count("harm")}, lost ${count("lost")}`);
}
for (const name of ["long", "harm", "lost"]) for (const item of key) {
  const held = holds(name, item.id);
  if (held !== false)
    console.log(held ? "counts     " : "ASK A THIRD", name, item.id, item.arm, item.kind, read.map((one) => one.get(item.id)?.quote).join(" | "));
}
