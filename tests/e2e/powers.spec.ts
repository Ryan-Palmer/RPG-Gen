// What a hero can do on the Party page, and what a level brought (#595).
import { expect, test } from "@playwright/test";
import { newStory, open, turn } from "./helpers.js";

test("the page tells what a level brought, and the Party page what is left before and after a rest", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "A hard-won lesson", 1);
  const lines = page.locator('.text-page[data-number="1"] .level-gained p');
  await expect(lines).not.toHaveCount(0);
  await expect(lines.first()).toContainText(/reaches level \d+: \d+ more hit points/);

  const uses = page.locator(".member .powers .power", { hasText: "Second Wind" }).first().locator(".uses");
  await turn(page, "We spend all we have", 2);
  await page.click("[data-panel=party]");
  await expect(uses).toContainText("0 of 2 left");
  await page.keyboard.press("Escape");
  await turn(page, "/rest long", 3);
  await page.click("[data-panel=party]");
  await expect(uses).toContainText("2 of 2 left");
});
