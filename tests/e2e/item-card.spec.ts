// What a thing in a pack is and does (#648), against the fake engine.
import { expect, test } from "@playwright/test";
import { changeStory, shot, still } from "./helpers.js";

test("a thing in the pack tells what it is, by pointer and by keyboard, and a pack what it holds", async ({ page }) => {
  await changeStory(page, (view) => {
    const rope = view.Party[0].Items.find((item: { Name: string }) => item.Name === "Rope");
    view.Party[0].Items.push({ ...rope, Id: "pack", Name: "Scholar's Pack", Holds: ["ink", "parchment (10 sheets)"] });
  });
  await page.goto("/#/silver-compass");
  await still(page);
  await page.locator('.ribbon[data-panel="party"]').click();
  const mira = page.locator('.member[data-id="mira"]');
  const card = page.locator(".item-about");
  await mira.locator(".item", { hasText: "Shortsword" }).hover();
  // Its picture is painted, and the file is there (#649).
  await expect.poll(() => card.locator("img.item-picture").evaluate((img: HTMLImageElement) => img.naturalWidth)).toBe(288);
  await expect(card).toContainText(/\+\d+ to hit, 1d6\+\d+ piercing damage/);
  await mira.locator(".item", { hasText: "Scholar's Pack" }).focus();
  await page.keyboard.press("Shift+Tab");
  await page.keyboard.press("Tab");
  await expect(card).toContainText("parchment (10 sheets)");
  await expect(card).toHaveCount(1);
  await shot(page, "item-card");
  const [box, size] = [(await card.boundingBox())!, page.viewportSize()!];
  expect(box.x).toBeGreaterThanOrEqual(0);
  expect(box.y + box.height).toBeLessThanOrEqual(size.height);
  await page.locator(".panel-title").first().click();
  await expect(card).toHaveCount(0);
});

test("a hero who is in the character library already is not offered to it again", async ({ page }) => {
  await page.route("**/api/characters", (route) => route.fulfill({ json: { Characters: [{ Id: "mira", Hero: { Name: "Mira" }, Meet: false, ClassName: "Rogue", Problems: [] }], Unread: [] } }));
  await page.goto("/#/silver-compass");
  await still(page);
  await page.locator('.ribbon[data-panel="party"]').click();
  await expect(page.locator('.member[data-id="mira"] .member-keep')).toHaveCount(0);
  await expect(page.locator('.member[data-id="bram"] .member-keep')).toBeVisible();
});
