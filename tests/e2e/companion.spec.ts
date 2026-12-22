// A companion on the Party ribbon (#224), against the fake engine: words that say Wren joins bring her into the party,
// and words that say she parts send her off. Its own new story, so no other test's party changes.
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");
const takeScreens = process.env.RPGGEN_SCREENS === "1";

async function turn(page: BrowserPage, words: string, number: number) {
  await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  await page.locator("#input").fill(words);
  await page.locator("#input").press("Enter");
  await expect(page.locator("#book")).toHaveAttribute("data-page", String(number), { timeout: 20_000 });
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still", { timeout: 20_000 });
}

test("a companion joins the party on its ribbon, and is gone from it when they part", async ({ page, request }) => {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  await response.body(); // the opening's events, streamed to the end
  await page.goto(`/#/${response.headers()["x-story-id"]}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");

  const panel = page.locator("#panel");
  const ribbon = (name: string) => page.getByRole("button", { name });

  await turn(page, "Wren joins us on the shingle", 1);
  await ribbon("Party").click();
  await expect(panel.locator(".member")).toHaveCount(3);
  const wren = panel.locator(".member", { hasText: "Wren" });
  await expect(wren.locator(".member-class")).toHaveText("Ranger, level 1");
  await expect(wren.locator(".member-joined")).toHaveText(/^Companion, joined Day 1, /);
  await expect(panel.locator(".member-joined")).toHaveCount(1); // Mira and Bram are the story's own
  await expect(wren.locator(".item", { hasText: "Storm Lantern" })).toBeVisible();
  await expect(panel).not.toContainText("wrecker"); // her secret role (#238)
  await wren.scrollIntoViewIfNeeded();
  if (takeScreens) await page.screenshot({ path: path.join(screens, "party-companion.png") });
  await page.keyboard.press("Escape");

  await turn(page, "Wren parts from us at the headland", 2);
  await ribbon("Party").click();
  await expect(panel.locator(".member")).toHaveCount(2);
  await expect(panel.locator(".member", { hasText: "Wren" })).toHaveCount(0);
  await page.keyboard.press("Escape");

  // She is one of the people again.
  await ribbon("Bestiary").click();
  await expect(panel.locator(".person", { hasText: "Wren" })).toHaveCount(1);
});
