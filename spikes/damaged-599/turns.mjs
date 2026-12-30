// #599: a real turn after a lost page, with spikes/breakdowns-594/stub.mjs for LM Studio (no GPU). For each copied story: one turn on
// it whole, then one on a copy without the line of a page (each page that made a place or a person, `most` of them).
// node turns.mjs <the server's stories folder> <most a story> <file with a story folder a line, or folder@n: its first n pages, as in a fight>
import { cpSync, existsSync, readFileSync, writeFileSync } from "node:fs";
import path from "node:path";
import { story, turn } from "../breakdowns-594/drive.mjs";
const [root, most, list] = process.argv.slice(2);
const folders = readFileSync(list, "utf8").trim().split("\n");
let copies = 0;
const copy = (from, count, lost, lostNotes) => {
  const id = `20261230-000000-lost-${++copies}`, to = path.join(root, id);
  cpSync(from, to, { recursive: true, filter: (file) => !/\.(png|wav)$/.test(file) });
  const header = JSON.parse(readFileSync(path.join(to, "story.json"), "utf8"));
  writeFileSync(path.join(to, "story.json"), JSON.stringify({ ...header, Id: id }));
  const file = path.join(to, "pages.jsonl"), lines = readFileSync(file, "utf8").trim().split("\n").slice(0, count);
  if (lost !== undefined) lines[lost] = "\0".repeat(lines[lost].length);
  writeFileSync(file, lines.join("\n") + "\n");
  if (lostNotes !== undefined) {
    const notes = path.join(to, "notebook.jsonl");
    writeFileSync(notes, readFileSync(notes, "utf8").split("\n").map((line) => (line && JSON.parse(line).Number === lostNotes ? "\0".repeat(line.length) : line)).join("\n"));
  }
  return id;
};
const play = async (id) => {
  const view = await story(id);
  if (view.error) return "DOES NOT OPEN " + view.error.slice(0, 160);
  const fighting = view.Dice.at(-1).Round !== undefined;
  const words = fighting ? view.Party.filter((one) => one.Life === undefined || one.Life === "alive").map((one) => `${one.Name}: /dodge`).join("; ") : "We look round here.";
  const got = await turn(id, words, {}, undefined, 120);
  const end = got.find((event) => /Failed|HTTP|BROKE|GIVEN/.test(event[0]));
  return end ? `${end[0]} ${end[2] ?? ""}`.trim() : got.some((event) => event[0] === "PageReady") ? "page" : "no page: " + got.map((event) => event[0]).join(",").slice(0, 120);
};
const counts = {};
for (const line of folders) {
  const [from, cut] = line.split("@");
  const pages = readFileSync(path.join(from, "pages.jsonl"), "utf8").trim().split("\n").map((line) => JSON.parse(line)).slice(0, cut ? Number(cut) : undefined);
  const fight = pages.at(-1).Round !== undefined ? "fight" : "calm", shop = existsSync(path.join(from, "counter.jsonl")) ? " deals" : "";
  const whole = await play(copy(from, pages.length));
  const makers = pages.filter((page, at) => at > 0 && at < pages.length - 1 && page.Events.some((event) => /^(LocationCreated|CharacterCreated)$/.test(Object.keys(event)[0])));
  // The lines of the notebook whose arc made a place or a person, in the same way.
  const notebook = path.join(from, "notebook.jsonl");
  const arcs = !cut && existsSync(notebook) ? readFileSync(notebook, "utf8").trim().split("\n").map((line) => JSON.parse(line)).filter((line) => line.Number < pages.length - 1 && (line.Arc ?? []).some((event) => /^(LocationCreated|CharacterCreated)$/.test(Object.keys(event)[0]))) : [];
  for (const line of arcs) {
    const after = await play(copy(from, pages.length, undefined, line.Number));
    const name = `notebook line: ${after === whole ? "as whole" : "ELSE"}${after === "page" ? " (page)" : ""}`;
    counts[name] = (counts[name] ?? 0) + 1;
    if (after !== "page") console.log(`${path.basename(from)} without the notes of ${line.Number} of ${pages.length}: whole: ${whole.slice(0, 150)} | lost: ${after.slice(0, 250)}`);
  }
  for (const page of makers.slice(-Number(most))) {
    const after = await play(copy(from, pages.length, page.Number));
    const same = after === whole ? "as whole" : "ELSE";
    counts[`${fight}${shop}: ${same}${after === "page" ? " (page)" : ""}`] = (counts[`${fight}${shop}: ${same}${after === "page" ? " (page)" : ""}`] ?? 0) + 1;
    if (after !== whole || after !== "page") console.log(`${path.basename(from)} without ${page.Number} of ${pages.length}: whole: ${whole.slice(0, 150)} | lost: ${after.slice(0, 250)}`);
  }
}
console.log(counts);
