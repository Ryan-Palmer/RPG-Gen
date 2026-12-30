// An opening whose model breaks: what is said, and whether a half story is left. node opening.mjs
import { app, mode, begin, shown } from "./drive.mjs";
const count = async () => (await (await fetch(app + "/api/stories")).json()).length;
for (const [bad, after] of [["drop", 0], ["garbage", 0], ["cut", 0], ["cut", 2], ["empty", 2]]) {
  const before = await count();
  await mode({ mode: bad, after });
  const { id, got } = await begin();
  await mode({ mode: "ok" });
  console.log(`${bad} after ${after}: ${before} -> ${await count()} stories, ${id}\n    ${shown(got.filter(([name]) => !/Stage/.test(name)))}`);
}
