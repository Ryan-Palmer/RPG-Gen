// A story with a damaged file (#599): it opens, the reader is told what is missing, and it goes on. The files are damaged on the
// disk, in the fake engine's own stories.
import { expect, test } from "@playwright/test";
import { readdirSync, readFileSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { fork, open, story, viewOf, write } from "./helpers.js";

const run = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..", ".run");
const storiesFolder = path.join(run, `e2e-stories-${process.env.RPGGEN_E2E_PORT ?? "5081"}`);

const right = "#right-page .narration";

test("a page damaged in the middle is shown as lost, and the story goes on", async ({ page, request }) => {
  const id = await fork(request, 3);
  const file = path.join(storiesFolder, id, "pages.jsonl");
  const lines = readFileSync(file, "utf8").split("\n");
  lines[2] = "\0".repeat(lines[2].length);
  writeFileSync(file, lines.join("\n"));

  await open(page, `/#/${id}`);
  await expect(page.locator("#status")).toContainText("Page 2 was damaged on the disk and is lost.");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "3");
  await page.evaluate((other) => void (location.hash = `#/${other}`), story);
  await expect(page.locator("#status")).not.toContainText("damaged"); // no word of it over a whole story
  await page.evaluate((other) => void (location.hash = `#/${other}`), id);
  await expect(page.locator("#status")).toContainText("Page 2 was damaged");
  // Words given back at a reload are told of beside it, not in its place.
  await page.evaluate((other) => sessionStorage.setItem("rpggen.sent", JSON.stringify({ storyId: other, number: 4, typed: "We wait" })), id);
  await page.reload();
  await expect(page.locator("#status")).toContainText("Your words are kept");
  await expect(page.locator("#status")).toContainText("Page 2 was damaged");
  // So are a button's words, when the quill has others of the reader's own.
  await page.locator("#input").fill("a long plan, half written");
  await page.evaluate((other) => sessionStorage.setItem("rpggen.sent", JSON.stringify({ storyId: other, number: 4, typed: "/recruit Old Tam" })), id);
  await page.reload();
  await expect(page.locator("#status")).toContainText("/recruit Old Tam");
  await expect(page.locator("#status")).toContainText("Page 2 was damaged");
  await expect(page.locator("#input")).toHaveValue("a long plan, half written");
  await page.locator("#input").fill("");
  await page.locator("#previous").click();
  await expect(page.locator(right)).toHaveText("This page was damaged on the disk, and its words are lost.");
  await page.locator("#next").click();
  await write(page, "We climb down to the shingle");
  await expect.poll(async () => (await viewOf(request, id)).Pages.length).toBe(5);
});

test("half a last page is left out and told of once; a copy of the file is kept", async ({ page, request }) => {
  const id = await fork(request, 3);
  const folder = path.join(storiesFolder, id);
  const file = path.join(folder, "pages.jsonl");
  const whole = readFileSync(file, "utf8");
  writeFileSync(file, whole.slice(0, -200));

  await open(page, `/#/${id}`);
  await expect(page.locator("#status")).toContainText("What came after page 2 was cut short or damaged");
  await write(page, "We climb down to the shingle");
  await expect.poll(async () => (await viewOf(request, id)).Pages.length).toBe(4);
  expect((await viewOf(request, id)).Missing).toEqual([]);
  const copy = readdirSync(folder).find((name) => name.startsWith("pages.jsonl.damaged-"));
  expect(readFileSync(path.join(folder, copy ?? ""), "utf8")).toBe(whole.slice(0, -200));
});
