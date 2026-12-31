// Pictures and voice broken: BASE=.. node after.mjs <comfy=mode,voice=mode> ... Each: a turn while it is broken, the next turn sent
// as soon as the page is there, then all well again.
import { begin, set, seen, story, turn, told, settled, held, wait } from "./drive.mjs";
for (const what of process.argv.slice(2)) {
  await set({ comfy: "ok", voice: "ok" });
  const { id } = await begin();
  await settled(id);
  await set(Object.fromEntries(what.split(",").map((one) => one.split("="))));
  await seen();
  const first = told(id, "We look round the shore.");
  while ((await story(id)).Pages.length < 2) await wait(100);
  const second = await told(id, "We wait a while.");
  const one = await first, asked = await seen();
  await set({ comfy: "ok", voice: "ok" });
  const third = await told(id, "We go on.");
  const { pages, last, purse } = await held(id);
  const view = await story(id);
  console.log(`\n${what}\n  broken, page 1: ${JSON.stringify(one)}\n  broken, page 2, sent at once: ${JSON.stringify(second)}\n  asked: ${asked.map((a) => a[2]).join(" ").slice(0, 300)}\n  well, page 3: ${JSON.stringify(third)}\n  pages ${pages.length} of 4, purse ${purse}; ${view.Pages.map((p) => `${p.Number}:${p.Image ? "P" : "-"}${p.Audio ? "V" : "-"}`).join(" ")}`);
}
