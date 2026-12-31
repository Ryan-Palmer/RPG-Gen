// A file of the story is held by another program while a page is written: BASE=.. STORIES=.. node lock.mjs <file,...> [Read|None]
// Read: others may read it (a copy program), None: nobody may (a virus scan). Held over one turn; the next turn finds it free.
import { spawn } from "node:child_process";
import { readFileSync, existsSync } from "node:fs";
import { resolve } from "node:path";
import { begin, set, story, told, settled, held, wait, mode } from "./drive.mjs";
const [files = "pages.jsonl", share = "Read"] = process.argv.slice(2);
const pay = { odds: { "without magic": "YES" }, Ops: [{ ChangeGold: { who: "bram", gold: -2 } }] };
const lines = (id, file) => { const path = `${process.env.STORIES}/${id}/${file}`; return existsSync(path) ? readFileSync(path, "utf8").trim().split("\n").filter(Boolean) : []; };
for (const file of files.split(",")) {
  await set({ comfy: "ok", voice: "ok" }); await mode({ mode: "ok", choose: pay });
  const { id } = await begin();
  await settled(id);
  const before = await held(id), path = resolve(`${process.env.STORIES}/${id}/${file}`);
  const holder = spawn("pwsh", ["-NoProfile", "-Command", `$f=[IO.File]::Open('${path}','OpenOrCreate','ReadWrite','${share}'); 'held'; [Console]::In.ReadLine() | Out-Null; $f.Dispose()`]);
  await new Promise((done) => holder.stdout.once("data", done));
  const refused = await import("node:fs/promises").then((fs) => fs.appendFile(path, "").then(() => "NOT HELD", (error) => error.code));
  const one = await told(id, "Bram pays the ferryman 2 gold.");
  await settled(id, 60);
  const between = share === "None" && file === "pages.jsonl" ? { pages: ["?"], purse: "?" } : await held(id);
  holder.stdin.end("\n"); await new Promise((done) => holder.once("exit", done));
  const lost = !one.page || one.failed;
  const next = await told(id, lost ? "Bram pays the ferryman 2 gold." : "We wait.");
  await settled(id, 60);
  const after = await held(id), view = await story(id);
  const counted = (name) => lines(id, name).map((line) => JSON.parse(line).Number ?? JSON.parse(line).number).join(",");
  console.log(`${file} (${share}, a write is ${refused}): page ${one.page}s end ${one.end.toFixed(1)}s ${one.failed ?? ""}\n    then: answered ${next.answered}s page ${next.page}s end ${next.end.toFixed(1)}s ${next.failed ?? ""}\n    purse ${before.purse} > ${between.purse} > ${after.purse}, pages ${before.pages?.length} > ${between.pages?.length} > ${after.pages?.length}; ${view.Pages.map((p) => `${p.Number}:${p.Image ? "P" : "-"}${p.Audio ? "V" : "-"}`).join(" ")}; notebook lines for ${counted("notebook.jsonl")}; pictures ${counted("pictures.jsonl")}; voice ${counted("voice.jsonl")}`);
}
