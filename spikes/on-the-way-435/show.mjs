// The tuning pages side by side, for my own reading: node show.mjs <run folder>
import fs from "fs";
const rows = fs.readFileSync(`${process.argv[2]}/pages.jsonl`, "utf8").trim().split("\n").map(JSON.parse);
const by = {};
rows.forEach((r) => (by[`${r.Group} ${r.Id} ${r.Seed}`] ??= []).push(r));
for (const [k, rs] of Object.entries(by).sort()) {
  console.log(`\n=== ${k} | to: ${rs[0].Place}\nINPUT ${rs[0].Input}\nBEAT ${rs[0].Beat}`);
  rs.sort((a, b) => (a.Arm < b.Arm ? 1 : -1)).forEach((r) => console.log(`--${r.Arm} (${(r.Text ?? "").split(/\s+/).length}w): ${r.Text}`));
}
