// How often do plain words like the map button's ("We go to X.") move the party? Every saved eval run, no model.
//   node spikes/rehearsal/plain-go.mjs <runs folder>
// A row: an input that is only a going ("we go/walk/head/return ... to <place>", one clause, no second act), outside a fight.
import fs from "node:fs";
const root = process.argv[2];
const plain = /^(we|the party|let's|both of us)( all| both)? (go|walk|head|return|travel|move|set out|climb|ride|make our way)( back| on| over| down| up| out| off| straight)* (to|into|for|toward|towards|through) [^.,;]{3,50}\.?$/i;
const rows = [];
for (const run of fs.readdirSync(root)) {
  const file = `${root}/${run}/pages.jsonl`;
  if (!fs.existsSync(file) || Number(run.slice(0, 8)) < 20261222) continue;
  for (const line of fs.readFileSync(file, "utf8").split("\n")) {
    if (!line) continue;
    let row; try { row = JSON.parse(line); } catch { continue; }
    const page = row.Page;
    if (!page?.Input || !plain.test(page.Input.trim()) || / and /.test(page.Input)) continue;
    const events = JSON.stringify(page.Events);
    rows.push({ run, words: page.Input.trim(), moved: events.includes('"PartyMoved"'), fight: events.includes("FightBegan") || page.Rolls?.some?.((r) => r.Attacked) });
  }
}
console.log(`turns ${rows.length}, party moved ${rows.filter((r) => r.moved).length}, runs ${new Set(rows.map((r) => r.run)).size}`);
const by = Map.groupBy(rows, (r) => r.words);
for (const [words, all] of [...by].sort((a, b) => b[1].length - a[1].length).slice(0, 60)) console.log(`${all.filter((r) => r.moved).length} of ${all.length}  ${words}`);
