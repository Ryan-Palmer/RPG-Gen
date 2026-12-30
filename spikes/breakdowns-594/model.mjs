// What a turn tells when the model breaks at its n-th call: node model.mjs <mode,...> [after] [limit seconds]
import { mode, calls, begin, story, turn, shown } from "./drive.mjs";
const [modes = "drop", after = "0", limit = "700"] = process.argv.slice(2);
await mode({ mode: "ok" });
const { id, got } = await begin();
console.log("begun", id, "\n    " + shown(got));
await calls();
console.log("well\n    " + shown(await turn(id, "We look round the shore.")));
console.log("calls of a well turn:", (await calls()).map((c) => c.kind).join(" "));
for (const bad of modes.split(",")) {
  const before = (await story(id)).Pages.length;
  await mode({ mode: bad, after: Number(after) });
  console.log(`${bad} after ${after}\n    ` + shown(await turn(id, "We look round the shore again.", {}, undefined, Number(limit))));
  console.log("  stub:", (await calls()).map((c) => c.kind + ":" + c.bad).join(" ").slice(0, 700));
  await mode({ mode: "ok" });
  console.log(`  pages ${before} -> ${(await story(id)).Pages.length}; then well: ` + (await turn(id, "We wait.")).map((e) => e[0]).filter((n) => /Failed|PageReady|HTTP/.test(n)).join(","));
}
