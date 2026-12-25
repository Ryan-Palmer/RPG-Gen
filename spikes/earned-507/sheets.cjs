// node spikes/earned-507/sheets.cjs <earned.jsonl> <out folder> : the sample as four files for blind readers, and its key.
// Every secret of a build where people answer aloud (#379), and every nth of the older ones. Turn pages from the earning page on, five at most.
const fs = require("fs"), [, , from, out] = process.argv;
const turns = r => r.Pages.filter(p => p.Number >= r.Earned && !p.Round).slice(0, 5);
const all = fs.readFileSync(from, "utf8").trim().split("\n").map(JSON.parse).filter(r => !r.Lead && r.Pages.some(p => p.Shown && !p.Round));
const answers = r => r.Pages.some(p => p.Shown && p.Answers);
const older = all.filter(r => !answers(r)), step = older.length / 51;
const sample = [...all.filter(answers), ...Array.from({ length: 51 }, (_, i) => older[Math.floor(i * step)])];
// Order by a hash of the truth, so that no file is one kind of build.
const hash = s => [...s].reduce((h, c) => (h * 31 + c.charCodeAt(0)) >>> 0, 7);
sample.sort((a, b) => hash(a.Truth) - hash(b.Truth));
fs.mkdirSync(out, { recursive: true });
const files = ["", "", "", ""];
sample.forEach((r, i) => {
  files[i % 4] += `# Case s${i + 1}\nTRUTH: ${r.Truth}\n\n` + turns(r).map(p => `## Page ${p.Number}\nPlayer: ${p.Input}\n\n${p.Page.trim()}\n\n`).join("");
});
files.forEach((text, i) => fs.writeFileSync(`${out}/pages-${i + 1}.md`, text));
fs.writeFileSync(`${out}/key.jsonl`, sample.map((r, i) => JSON.stringify({ Case: `s${i + 1}`, Answers: answers(r), ...r, Pages: turns(r) })).join("\n"));
console.log(sample.length, "cases", files.map(t => t.length), "pages", sample.reduce((n, r) => n + turns(r).length, 0));
