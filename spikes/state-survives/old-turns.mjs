// A real turn on each story of older builds, with spikes/breakdowns-594/stub.mjs for LM Studio (no GPU).
// node old-turns.mjs <the server's stories folder> <folder of copied stories> [drop: leave out each one's last page, which old-stories.fsx wrote]
import { cpSync, readdirSync, readFileSync, writeFileSync } from "node:fs";
import path from "node:path";
import { story, turn } from "../breakdowns-594/drive.mjs";
const [root, from, drop] = process.argv.slice(2);
const counts = {};
for (const [at, name] of readdirSync(from).sort().entries()) {
  const id = `20261231-000000-${drop ? "eval" : "shelf"}-${at}`, to = path.join(root, id);
  cpSync(path.join(from, name), to, { recursive: true, filter: (file) => !/\.(png|wav)$/.test(file) });
  const header = JSON.parse(readFileSync(path.join(to, "story.json"), "utf8"));
  writeFileSync(path.join(to, "story.json"), JSON.stringify({ ...header, Id: id }));
  const file = path.join(to, "pages.jsonl"), text = readFileSync(file, "utf8").trim();
  const before = (drop ? text.split("\n").slice(0, -1).join("\n") : text) + "\n";
  writeFileSync(file, before);
  const view = await story(id);
  const fighting = !view.error && view.Dice.at(-1).Round !== undefined;
  const words = fighting ? view.Party.filter((one) => one.Life === undefined || one.Life === "alive").map((one) => `${one.Name}: /dodge`).join("; ") || "We look round here." : "We look round here.";
  const first = view.error ? [["CLOSED", 0]] : await turn(id, words, {}, undefined, 120);
  // The fight ended on the last page.
  const got = first.some((event) => /no fight|outside a fight/.test(event[2] ?? "")) ? await turn(id, "We look round here.", {}, undefined, 120) : first;
  const end = got.find((event) => /CLOSED|Failed|HTTP|BROKE|GIVEN/.test(event[0]));
  const kept = readFileSync(file, "utf8").startsWith(before) ? "" : ", OLD LINES CHANGED";
  const what = `${fighting ? "fight" : "calm"}: ${end ? `${end[0]} ${end[2] ?? ""}`.trim() : got.some((event) => event[0] === "PageReady") ? "page" : "no page"}${kept}`;
  counts[what] = (counts[what] ?? 0) + 1;
}
console.log(counts);
