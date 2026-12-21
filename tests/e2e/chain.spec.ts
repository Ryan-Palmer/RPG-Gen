// A plan of linked steps on the page (#262), against the fake engine: words about a commotion play a bump that works, a
// theft it makes easier, and a getaway that needed the theft. A mark between the seals says what each step did to the next.
import { expect, test } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");

test("linked steps: each roll, the link between them, and a step that is not tried", async ({ page, request }) => {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  expect(response.ok()).toBeTruthy();
  await response.body(); // the opening's events, streamed to the end
  await page.goto(`/#/${response.headers()["x-story-id"]}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");

  await page.locator("#input").fill("Mira makes a commotion so that Bram can pick a pocket and slip away");
  await page.locator("#input").press("Enter");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");

  const badges = page.locator("#right-page .dice-row .badge");
  await expect(badges).toHaveCount(4); // two rolls, two links; the last step has no roll
  await expect(badges.locator(".badge-verdict")).toHaveText(["Success", "Follows on", "Failure", "Not tried"]);
  await expect(badges.nth(1).locator(".badge-sum")).toHaveText("the step before worked, so this is easier");
  await expect(badges.nth(2).locator(".badge-faces span")).toHaveCount(2); // Advantage: two dice
  await expect(badges.nth(3).locator(".badge-sum")).toHaveText("the step before failed, so this is not tried");
  await expect(badges.nth(3).locator(".seal-number")).toHaveCount(0);
  if (process.env.RPGGEN_SCREENS === "1") await page.screenshot({ path: path.join(screens, "chain.png"), animations: "disabled" });
});
