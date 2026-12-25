// node spikes/earned-507/clues.cjs <earned.jsonl> <folder of sheets.cjs> : for the sample, each clue code marked as found, with the page it was found on.
const fs = require("fs"), [, , , dir] = process.argv;
const all = new Map(fs.readFileSync(process.argv[2], "utf8").trim().split("\n").map(JSON.parse).map(r => [r.Run + r.Story + r.Truth, r]));
const key = fs.readFileSync(`${dir}/key.jsonl`, "utf8").split("\n").map(JSON.parse);
let n = 0, out = "";
for (const k of key) { const r = all.get(k.Run + k.Story + k.Truth); if (!r) throw k.Case;
  for (const c of r.Clues) { const m = c.match(/^([\s\S]*) \(found: Some\((\d+)\)\)$/); if (!m || +m[2] > r.Earned) continue;
    const p = r.Pages.find(p => p.Number == +m[2]); if (!p) throw k.Case + m[2];
    out += `# ${k.Case}-${++n}\nCLUE: ${m[1]}\nPlayer: ${p.Input}\n\n${p.Page.trim()}\n\n`; } }
fs.writeFileSync(`${dir}/clues.md`, out); console.log(n, out.length);
