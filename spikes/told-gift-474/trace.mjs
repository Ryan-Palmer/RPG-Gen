// #474, no model: on the asking lines of #449's and #379's turns, what the answers that make nothing do instead.
// node spikes/told-gift-474/trace.mjs <runs folder>   (docs/design/never-made-gift.md)
import { readdirSync, existsSync, readFileSync } from "node:fs";

const [runs] = process.argv.slice(2);
const own = /^(?:fenn|ysolde|mira|bram|hilde|pip)-/;
const count = {};
const add = (line, what) => ((count[line] ??= {})[what] = (count[line][what] ?? 0) + 1);

for (const run of readdirSync(runs).filter((name) => /^20261224-.*(449-turns|379-gifts)/.test(name))) {
  const file = `${runs}/${run}/outcomes.jsonl`;
  if (!existsSync(file)) continue;
  for (const { Item, Repeat, Page: page } of readFileSync(file, "utf8").split("\n").filter(Boolean).map((line) => JSON.parse(line))) {
    const line = ["heel of bread", "bit of cheese"].find((words) => page.Input.includes(words));
    if (!line) continue;
    const ops = page.Requested ?? [];
    const moves = ops.flatMap((op) => (op.TransferItem ? [op.TransferItem.item] : []));
    const what = ops.some((op) => op.CreateItem) ? "made"
      : moves.some((item) => own.test(item)) ? "a hero's own thing moved instead"
      : moves.length ? "another thing moved instead" : "nothing moved";
    add(line, what);
    if (what !== "made") console.log(`${line} | ${run.slice(16)} ${Item.Id} r${Repeat} | ${what} | ${moves} | ${page.Beat.slice(-200)}`);
  }
}
console.log(count);
