// Code's notes to the storyteller stand in no caption and in no entry of the Journal (docs/design/book-notes.md). They are written
// into a story on the disk, as the engine writes them, and the DM screen has them still.
import { expect, test } from "@playwright/test";
import { readFileSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { fork, open, shot } from "./helpers.js";

const run = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..", ".run");
const storiesFolder = path.join(run, `e2e-stories-${process.env.RPGGEN_E2E_PORT ?? "5081"}`);

test("the plate and the Journal keep the news and leave the notes", async ({ page, request }) => {
  const id = await fork(request, 3);
  const file = path.join(storiesFolder, id, "pages.jsonl");
  const lines = readFileSync(file, "utf8").trimEnd().split("\n");
  const own = "Mira talks to Old Tam about the boat.";
  for (const number of [2, 3]) {
    const written = JSON.parse(lines[number]);
    written.Summary = `${own} Nothing is bought yet: no coin is paid, and nothing changes hands. In plain view there: A net hangs by the door. But nobody gets a night's sleep: it is too soon after the last one.`;
    lines[number] = JSON.stringify(written);
  }
  writeFileSync(file, lines.join("\n") + "\n");
  const kept = `${own} A net hangs by the door. Nobody gets a night's sleep.`;

  await open(page, `/#/${id}`);
  await expect(page.locator("#spread, main").first()).toContainText(kept);
  await shot(page, "book-notes-plate", 400);
  await page.getByRole("button", { name: "Journal" }).click();
  await expect(page.locator("#panel .entry-summary").filter({ hasText: kept })).toHaveCount(2);
  await shot(page, "book-notes-journal", 400);
  expect(await page.content()).not.toMatch(/bought yet|In plain view|too soon after/);
  expect(await (await request.get(`/api/stories/${id}`)).text()).not.toMatch(/bought yet|In plain view|too soon after/);
  expect(await (await request.get(`/api/stories/${id}/screen`)).text()).toContain("Nothing is bought yet");
});
