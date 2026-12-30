// The server killed at each step of a page, and started again (#324): node killed.mjs <stories root>. APP's server must be mine.
import { execSync, spawn } from "node:child_process";
import fs from "node:fs";
import { app, mode, calls, begin, story, turn } from "./drive.mjs";
const root = process.argv[2], port = new URL(app).port;
const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const kill = () => { const line = execSync("netstat -ano").toString().split("\n").find((one) => one.includes(`127.0.0.1:${port} `) && one.includes("LISTENING")); execSync(`taskkill /F /PID ${line.trim().split(/\s+/).at(-1)}`); };
const start = async () => {
  spawn("dotnet", [".run/breakdowns/bin/RPGGen.Server.dll", "--urls", app, "--stories", root, "--characters", ".run/breakdowns/characters", "--comfy", "http://127.0.0.1:5596", "--voice", "http://127.0.0.1:5596", "--model", "http://127.0.0.1:5595/v1"], { stdio: ["ignore", fs.openSync(".run/breakdowns/server.log", "a"), fs.openSync(".run/breakdowns/server.log", "a")], detached: true, env: { ...process.env, OTEL_SDK_DISABLED: "true" } }).unref();
  for (let i = 0; i < 60; i++) { if (await fetch(app + "/api/stories").then((r) => r.ok, () => false)) return; await wait(500); }
  throw Error("not up");
};
const lines = (id, file) => { try { return fs.readFileSync(`${root}/${id}/${file}`, "utf8").split("\n").filter(Boolean).map((line) => { try { const one = JSON.parse(line); return one.Page ?? one.Number ?? "?"; } catch { return "BAD"; } }).join(","); } catch { return "-"; } };
const state = (id) => ["pages", "pictures", "voice", "chronicle", "notebook"].map((file) => `${file}[${lines(id, file + ".jsonl")}]`).join(" ");
const at = (stage) => (got) => got.some(([name, , what]) => name === stage || String(what).includes(`"${stage}"`));
for (const [name, until, set] of [
  ["while its text is written", at("narrating"), { mode: "slow", after: 2 }],
  ["as its page is stored", at("PageReady")],
  ["while its picture is drawn", at("illustrating")],
  ["between the picture and the plot step", at("undrawn")],
  ["in the plot step", at("undrawn"), { mode: "hang", after: 40 }],
  ["when all is done", () => false],
]) {
  await mode({ mode: "ok" });
  const { id } = await begin();
  if (set) await mode(set);
  let mid = false;
  await turn(id, "We look round the shore.", {}, (got) => (mid ||= until(got)));
  if (name === "in the plot step") await wait(2500);
  kill();
  await wait(500);
  console.log(`killed ${name}\n   left:  ${state(id)}`);
  await mode({ mode: "ok" });
  await calls();
  await start();
  const view = await story(id);
  const got = await turn(id, "We go on.");
  console.log(`   again: ${view.error ?? view.Pages.length + " pages"}; next turn ${got.filter(([one]) => /Failed|PageReady|HTTP|BROKE/.test(one)).map(([one, when, what]) => `${one} ${when.toFixed(1)}s ${what}`)}`);
  console.log(`   then:  ${state(id)}`);
}
