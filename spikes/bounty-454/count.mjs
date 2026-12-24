// #454, no model: treasures made "here" in the saved runs, and those the name rule would refuse.
// node spikes/bounty-454/count.mjs <runs folder> old|fresh   (docs/design/bounty-thing.md)
import { readdirSync, existsSync, readFileSync } from "node:fs";

const [runs, which] = process.argv.slice(2);
const cut = "20261224-141200";
const itself = /(?<!\bof )\b(?:bounty|bounties|promises?)\b(?=\W*$|:|\s+(?:of|for|on|from)\b)/i;

const lines = (file) => readFileSync(file, "utf8").split("\n").filter(Boolean).map((line) => JSON.parse(line));

const pagesOf = (run) => {
  const [story, set] = [`${runs}/${run}/pages.jsonl`, `${runs}/${run}/outcomes.jsonl`];
  if (existsSync(story)) return lines(story).map((row) => [`${row.Scenario} s${row.Seed} p${row.Page.Number}`, row.Page]);
  if (!existsSync(set)) return [];
  return lines(set).filter((row) => row.Page?.Narration).map((row) => [`${row.Item?.Id} r${row.Repeat}`, row.Page]);
};

const seen = new Set();
let pages = 0, treasures = 0, refused = 0;
for (const run of readdirSync(runs).filter((name) => /^202612\d\d-\d{6}/.test(name) && (name.slice(0, 15) >= cut) === (which === "fresh")).sort()) {
  let rows;
  try { rows = pagesOf(run); } catch (error) { console.error(`not read: ${run} (${error.message.slice(0, 80)})`); continue; }
  for (const [tag, page] of rows) {
    const key = (page.Narration ?? "").slice(0, 300);
    if (seen.has(key)) continue;
    seen.add(key);
    pages++;
    for (const op of page.Requested ?? []) {
      const thing = op.CreateItem;
      if (thing?.Destination !== "here" || thing.Category !== "Treasure") continue;
      treasures++;
      const refuse = itself.test(thing.Name);
      if (refuse) refused++;
      if (refuse || which === "fresh")
        console.log(`${refuse ? "REFUSED" : "stays"} | ${run.slice(9)} ${tag} | ${thing.Name} | ${thing.Description} | ${thing.Worth ?? thing.ValueCp}\n    > ${page.Input}\n    ${page.Beat}\n`);
    }
  }
}
console.log({ pages, treasures, refused });
