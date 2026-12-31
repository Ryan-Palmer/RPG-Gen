// The model breaks at one call of a page: BASE=.. STORIES=<its stories folder> node model.mjs <mode,...> <all|one> <call,... or "list"> [seconds a turn may take]
// Each case has a story of its own. The words pay 2 gold and call for a check. "one": that call alone is broken; "all": every call from
// it on, well again for the next turn. After a page that failed the same words are sent again: 2 gold must be gone, once.
import { readFileSync } from "node:fs";
import { begin, mode, calls, story, told, settled, held, set } from "./drive.mjs";
const [modes = "ok", span = "all", which = "list", limit = "200"] = process.argv.slice(2);
const words = "Bram pays the ferryman 2 gold, then searches the shingle for tracks.";
const choose = {
  odds: { "without magic": "YES" }, // else the check would be refused
  Actions: [{ Actor: "bram", Intent: "searches the shingle for tracks", Kind: { Check: { reason: "the tide has washed them", check: { SkillCheck: { skill: "Perception" } }, difficulty: "Medium", advantage: "Normal" } } }],
  Ops: [{ ChangeGold: { who: "bram", gold: -2 } }],
};
await set({ comfy: "off", voice: "off" });
const opened = async () => { await mode({ mode: "ok", choose }); const { id } = await begin(); await settled(id); await calls(); return id; };
/** What the log itself holds of each page after the opening: rolls and coin. */
const log = (id) => readFileSync(`${process.env.STORIES}/${id}/pages.jsonl`, "utf8").trim().split("\n").slice(1).map(JSON.parse).map((page) => `${page.Number}: ${page.Rolls.length} roll (${JSON.stringify(page.Rolls).match(/"(?:Total|total|Natural|natural|Dice|dice|Roll|roll)":\[?(\d+)/)?.[1] ?? "?"}), ${page.Events.filter((one) => one.GoldChanged).length} coin`).join("; ");
if (which === "list") {
  const id = await opened(), before = await held(id);
  const got = await told(id, words);
  await settled(id);
  const steps = await calls(), after = await held(id);
  console.log(`${steps.map((one, at) => `${at} ${one.kind} ${one.system.slice(0, 40)}`).join("\n")}\n${JSON.stringify(got)}\npurse ${before.purse} -> ${after.purse}, log ${log(id)}`);
} else
  for (const bad of modes.split(","))
    for (const at of which.split(",").map(Number)) {
      const id = await opened(), before = await held(id);
      await mode({ mode: bad, after: at, count: span === "one" ? 1 : undefined, choose });
      const one = await told(id, words, Number(limit));
      const broken = (await calls()).filter((call) => call.bad !== "ok");
      const between = await held(id);
      await mode({ mode: "ok", choose });
      const lost = between.pages.length === before.pages.length;
      const next = await told(id, lost ? words : "We wait.", Number(limit));
      const late = await settled(id, 300), after = await held(id);
      console.log(`${bad} ${span} at ${at} (${broken.length} broken, first ${broken[0]?.kind ?? "none"} ${broken[0]?.system.slice(0, 26) ?? ""}): ${one.page !== undefined ? `page ${one.page}s` : "NO PAGE"}, end ${one.end.toFixed(1)}s${one.failed ? `, ${one.failed.slice(0, 190)}` : ""}\n    purse ${before.purse} > ${between.purse} > ${after.purse}, log ${log(id)}; then: answered ${next.answered}s page ${next.page}s ${next.failed ?? ""}`);
    }
