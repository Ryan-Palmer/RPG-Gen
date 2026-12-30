// A reader who reloads, goes back, sends twice and opens a second tab, against a running server (APP).
// node reader.mjs; prints one line for each case: pages before and after, what the quill holds, what is said.
import { chromium } from "@playwright/test";
const app = process.env.APP ?? "http://127.0.0.1:5598";
const words = "We climb down to the shingle";
const browser = await chromium.launch();
const view = async (id) => (await fetch(`${app}/api/stories/${id}`)).json();
const begin = async () => {
  const tales = await (await fetch(`${app}/api/tales`)).json();
  const response = await fetch(`${app}/api/stories`, { method: "POST", headers: { "Content-Type": "application/json", Origin: app }, body: JSON.stringify({ Tale: tales[0].Key }) });
  const id = response.headers.get("X-Story-Id");
  await response.text();
  return id;
};
const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const idle = (page) => page.waitForFunction(() => !document.querySelector("#input").disabled && document.querySelector("#book").dataset.state === "still", null, { timeout: 90_000 });
const openAt = async (context, id) => { const page = await context.newPage(); page.on("pageerror", (error) => console.log("   SCRIPT ERROR", error.message)); await page.goto(`${app}/#/${id}`); await idle(page); return page; };
const send = async (page, text) => { await page.fill("#input", text); await page.press("#input", "Enter"); };
const told = async (page) => JSON.stringify({ quill: await page.inputValue("#input"), said: await page.textContent("#status"), at: await page.getAttribute("#book", "data-page") });
const report = async (name, id, before, page) => {
  const pages = (await view(id)).Pages;
  console.log(`${name}: ${before} -> ${pages.length}`, await told(page), "actions:", JSON.stringify(pages.slice(before).map((one) => one.Action?.slice(0, 40))));
};
const only = process.argv[2];
const scene = async (name, run) => { if (only && !name.includes(only)) return; const context = await browser.newContext(); try { await run(context, await begin()); } catch (error) { console.log(`${name}: BROKE ${error.message.split("\n")[0]}`); } await context.close(); };

for (const fight of [false, true])
  for (const ms of [50, 400, 1200, 2500, 4500, 7000, 10000])
    await scene(`reload ${fight ? "in a fight" : "in a page"} after ${ms} ms`, async (context, id) => {
      const page = await openAt(context, id);
      if (fight) { await send(page, "We face the wolves"); await wait(300); await idle(page); }
      const before = (await view(id)).Pages.length;
      await send(page, fight ? "We strike at the nearest wolf" : words);
      await wait(ms);
      await page.reload();
      await idle(page);
      await report(`reload ${fight ? "in a fight" : "in a page"} after ${ms} ms`, id, before, page);
      if (await page.inputValue("#input")) { await page.press("#input", "Enter"); await wait(300); await idle(page); await report("   sent again", id, before, page); }
      else { await send(page, "And on we go"); await wait(300); await idle(page); await report("   the next", id, before, page); }
    });
for (const ms of [300, 2500])
  await scene(`back after ${ms} ms`, async (context, id) => {
    const other = await begin();
    const page = await openAt(context, other);
    await page.goto(`${app}/#/${id}`); await wait(500); await idle(page);
    const before = (await view(id)).Pages.length;
    await send(page, words);
    await wait(ms);
    await page.goBack();
    await wait(500);
    console.log("   just after back:", page.url().slice(-40), await told(page));
    await wait(1000);
    await idle(page);
    await report(`back after ${ms} ms`, id, before, page);
    console.log("   address", page.url().slice(-40), "of", id, "came from", other);
    await send(page, "And on we go"); await wait(300); await idle(page);
    console.log("   then this story", (await view(id)).Pages.length, "the other", (await view(other)).Pages.length);
  });
await scene("two quick sends", async (context, id) => {
  const page = await openAt(context, id);
  await page.fill("#input", words);
  await page.evaluate(() => { const form = document.querySelector("#input").closest("form"); form.requestSubmit(); form.requestSubmit(); });
  await page.keyboard.press("Enter");
  await wait(500); await idle(page);
  await report("two quick sends", id, 1, page);
});
await scene("two tabs", async (context, id) => {
  const [one, two] = [await openAt(context, id), await openAt(context, id)];
  await Promise.all([send(one, "We climb down"), send(two, "We go up")]);
  await wait(500); await Promise.all([idle(one), idle(two)]);
  await report("two tabs, one", id, 1, one);
  await report("two tabs, two", id, 1, two);
  const behind = (await told(one)).includes('"at":"1"') ? two : one;
  await behind.press("#input", "Enter"); await wait(500); await idle(behind);
  await report("   the one refused sends again", id, 1, behind);
});
await browser.close();
