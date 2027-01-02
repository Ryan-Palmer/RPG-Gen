// How a roll was worked out (#666): the card of a dice badge, on a round of the fake engine's fight.
import { expect, test } from "@playwright/test";
import type { Locator, Page as BrowserPage } from "@playwright/test";
import { fork, settledOn, shot, turn } from "./helpers.js";

const card = (page: BrowserPage) => page.locator(".roll-card");

/** A fight's first round, and its leader's blow. */
async function fight(page: BrowserPage, id: string): Promise<Locator> {
  await page.goto(`/#/${id}`);
  await turn(page, "Wolves come out of the dusk: Mira draws her sword", 1);
  await settledOn(page, 1);
  return page.locator('#right-page .turn-group[data-turn="mira"] .badge');
}

/** The card is wholly in the window, and not on its badge. */
async function placed(page: BrowserPage, badge: Locator) {
  const [box, at, size] = [(await card(page).boundingBox())!, (await badge.boundingBox())!, page.viewportSize()!];
  expect(box.x).toBeGreaterThanOrEqual(0);
  expect(box.y).toBeGreaterThanOrEqual(0);
  expect(box.x + box.width).toBeLessThanOrEqual(size.width);
  expect(box.y + box.height).toBeLessThanOrEqual(size.height);
  expect(box.y >= at.y + at.height || box.y + box.height <= at.y).toBe(true);
}

test("the pointer and the keyboard open a roll's card, and a turn of the page closes it", async ({ page, request }) => {
  const badge = await fight(page, await fork(request, 0));
  await expect(badge).not.toHaveAttribute("title", /./);
  await expect(card(page)).toHaveCount(0);

  await badge.hover();
  await expect(card(page)).toContainText("To hit");
  await expect(card(page)).toContainText("Dexterity");
  await expect(card(page)).toContainText("Proficiency");
  await expect(card(page)).toContainText("against Armour Class");
  await placed(page, badge);
  await shot(page, "roll-card");
  await page.mouse.move(1, 1);
  await expect(card(page)).toHaveCount(0);

  // A screen reader has the same words from the badge.
  const told = page.locator(`[id="${await badge.getAttribute("aria-describedby")}"]`);
  await expect(told).toContainText("To hit. d20: 14.");
  await expect(told).toContainText("Proficiency: +2.");

  await badge.focus();
  await page.keyboard.press("Shift+Tab");
  await page.keyboard.press("Tab");
  await expect(badge).toBeFocused();
  await expect(card(page)).toHaveCount(1);
  await page.keyboard.press("Escape");
  await expect(card(page)).toHaveCount(0);

  await page.keyboard.press("Enter");
  await expect(card(page)).toHaveCount(1);
  await page.locator("#previous").click();
  await expect(card(page)).toHaveCount(0);
});

test.describe("by touch, on a narrow screen", () => {
  test.use({ hasTouch: true, viewport: { width: 400, height: 760 } });

  test("a tap opens a card, a second tap or one elsewhere closes it, and it stays on the screen", async ({ page, request }) => {
    const badge = await fight(page, await fork(request, 0));
    await badge.scrollIntoViewIfNeeded();

    await badge.tap();
    await expect(card(page)).toContainText("To hit");
    await placed(page, badge);
    await shot(page, "roll-card-narrow");
    await badge.tap();
    await expect(card(page)).toHaveCount(0);

    await badge.tap();
    await expect(card(page)).toHaveCount(1);
    await page.locator("#right-page .running-head").tap();
    await expect(card(page)).toHaveCount(0);

    // Every badge of the round.
    const badges = page.locator("#right-page .badge.told");
    for (let index = 0; index < (await badges.count()); index++) {
      await badges.nth(index).scrollIntoViewIfNeeded();
      await badges.nth(index).tap();
      await expect(card(page)).toHaveCount(1);
      await placed(page, badges.nth(index));
      await badges.nth(index).tap();
    }
  });
});
