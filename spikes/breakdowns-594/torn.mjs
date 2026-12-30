// A half-written last line in each jsonl file of a story, and damaged ones: can it be opened and played on?
import { readdirSync, readFileSync, writeFileSync, cpSync, appendFileSync, existsSync, readFileSync as read } from "node:fs";
import { app, story, turn } from "./drive.mjs";
const root = process.argv[2], from = process.argv[3];
const files = readdirSync(`${root}/${from}`).filter((f) => f.endsWith(".jsonl"));
console.log(files.join(" "));
const copy = (name) => { cpSync(`${root}/${from}`, `${root}/${name}`, { recursive: true }); const header = JSON.parse(readFileSync(`${root}/${name}/story.json`, "utf8")); header.Id = name; writeFileSync(`${root}/${name}/story.json`, JSON.stringify(header)); };
let n = 0;
const kinds = {
  "half line": (path) => { const text = readFileSync(path, "utf8").trimEnd(); const last = text.split("\n").at(-1); writeFileSync(path, text + "\n" + last.slice(0, Math.floor(last.length / 2))); },
  "last line cut": (path) => { const text = readFileSync(path, "utf8").trimEnd(); writeFileSync(path, text.slice(0, -Math.floor(text.split("\n").at(-1).length / 2))); },
  "cut in a letter": (path) => { const bytes = Buffer.concat([readFileSync(path), Buffer.from('{"Number":1,"x":"\u2019').subarray(0, -1)]); writeFileSync(path, bytes); },
  "NULs at the end": (path) => { writeFileSync(path, Buffer.concat([readFileSync(path), Buffer.alloc(200)])); },
  "NULs for the last line": (path) => { const text = readFileSync(path, "utf8").trimEnd().split("\n"); writeFileSync(path, Buffer.concat([Buffer.from(text.slice(0, -1).join("\n") + "\n"), Buffer.alloc(text.at(-1).length)])); },
  "empty": (path) => writeFileSync(path, ""),
};
for (const file of files) for (const [kind, harm] of Object.entries(kinds)) {
  const name = `20261230-000000-torn-${++n}`;
  copy(name);
  harm(`${root}/${name}/${file}`);
  const before = await story(name);
  const got = before.error ? [] : await turn(name, "We wait a while.", {}, (g) => g.some((e) => e[0] === "PageReady" || e[0] === "Failed"));
  const after = await story(name);
  console.log(`${file} | ${kind}: opens ${before.error ?? before.Pages.length + " pages"}; turn ${got.map((e) => e[0] + (e[0] === "Failed" || /HTTP/.test(e[0]) ? " " + e[2] : "")).filter((x) => /Failed|PageReady|HTTP|BROKE/.test(x))}; then ${after.error ?? after.Pages.length}`);
}
