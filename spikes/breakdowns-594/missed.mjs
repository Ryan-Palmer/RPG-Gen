// Pages that lost their picture and reading (their lines cut from the side files), asked for again in a browser, with a turn
// sent meanwhile. Fake engine: APP=... node missed.mjs <its stories folder> [screenshot]
import { chromium } from "@playwright/test";
import fs from "node:fs";
import { app, begin, story, turn } from "./drive.mjs";
const [root, shot] = process.argv.slice(2);
const [tale] = await (await fetch(app + "/api/tales")).json();
const { id } = await begin({ Tale: tale.Key });
await turn(id, "We look at the boats"); await turn(id, "We go on");
const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
for (const file of ["pictures.jsonl", "voice.jsonl"]) {
  const path = `${root}/${id}/${file}`, lines = fs.readFileSync(path, "utf8").split("\n").filter(Boolean);
  fs.writeFileSync(path, lines.slice(0, 1).map((line) => line + "\n").join("")); // only the opening's
}
const has = async () => (await story(id)).Pages.map((page) => `${page.Number}:${page.Image ? "P" : "-"}${page.Audio ? "V" : "-"}`).join(" ");
console.log("missed", await has());
const browser = await chromium.launch(), page = await browser.newPage({ viewport: { width: 1300, height: 850 } });
page.on("pageerror", (error) => console.log("SCRIPT ERROR", error.message));
await page.goto(`${app}/#/${id}/1`); await wait(1500);
if (shot) await page.screenshot({ path: shot });
const now = async (what) => console.log(what, "|", await page.textContent("#status"), "| voice", await page.getAttribute("#voice", "data-state"), await page.textContent("#voice-replay span"), "| buttons", await page.locator(".plate-draw").count());
await page.click(".plate-draw"); await wait(800); await now("drawing 1"); await wait(6000); await now("drawn 1"); console.log(await has());
await page.click("#voice-replay"); await wait(1200); await now("reading 1"); await wait(6000); await now("read 1"); console.log(await has());
await page.click("#latest").catch(() => page.goto(`${app}/#/${id}/2`)); await wait(2000); await now("on 2");
await page.click(".plate-draw"); await wait(300);
await page.fill("#input", "And on we go"); await page.press("#input", "Enter"); await wait(700); await now("a turn sent while 2 is drawn");
await wait(14000); await now("after it"); console.log(await has());
await browser.close();
