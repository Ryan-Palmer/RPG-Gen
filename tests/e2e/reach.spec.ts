// The book by keyboard, on a phone and for a screen reader (#363), against the fake engine.
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";
import { open, write } from "./helpers.js";

const phone = { width: 375, height: 812 };

const ribbon = (page: BrowserPage, name: string) => page.locator(`.ribbon[data-panel="${name}"]`);

/** Nothing in `part` reaches past the screen's sides. The panel lies askew, more so as it opens, which carries the rows far
 *  below the fold sideways: it is measured straight, all in one go so that nothing is drawn between. */
async function fits(page: BrowserPage, part: string) {
  const past = await page.locator("#panel").evaluate((panel: HTMLElement, part) => {
    for (const animation of panel.getAnimations()) animation.finish();
    panel.style.transform = "none";
    const past = [...document.querySelectorAll(part)]
      .filter((element) => element.getBoundingClientRect().right > document.documentElement.clientWidth + 1)
      .map((element) => element.className);
    panel.style.transform = "";
    return past;
  }, part);
  expect(past).toEqual([]);
}

test("an open panel scrolls by the keys at once, and Tab never goes under it", async ({ page }) => {
  await open(page);
  await ribbon(page, "journal").press("Enter");
  await expect(page.locator("#panel")).toBeFocused();
  await page.keyboard.press("End");
  await expect.poll(() => page.locator("#panel-body").evaluate((body) => body.scrollTop)).toBeGreaterThan(100);
  await page.keyboard.press("Home");
  await expect.poll(() => page.locator("#panel-body").evaluate((body) => body.scrollTop)).toBe(0);
  await expect(page.locator("#spread")).toHaveJSProperty("inert", true);
  await page.keyboard.press("Escape");
  await expect(ribbon(page, "journal")).toBeFocused();
  await expect(page.locator("#spread")).toHaveJSProperty("inert", false);

  // The map covers the quill as well, on any screen.
  await ribbon(page, "places").press("Enter");
  await expect(page.locator("#quill-row")).toHaveJSProperty("inert", true);
  await page.keyboard.press("Escape");
  await expect(page.locator("#quill-row")).toHaveJSProperty("inert", false);
});

test("on a phone Tab stays in the open panel, and its foot shows what the status line says", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page);
  await ribbon(page, "quests").press("Enter");
  await expect(page.locator("#panel")).toBeFocused();
  for (const covered of [".masthead", ".ribbons", "#quill-row"]) await expect(page.locator(covered)).toHaveJSProperty("inert", true);
  await expect(page.locator("#panel-note")).toBeEmpty();
  await page.keyboard.press("Escape");
  await expect(ribbon(page, "quests")).toBeFocused();

  await page.route("**/keep*", (route) => route.fulfill({ status: 500, body: "The library is shut." }));
  await ribbon(page, "party").press("Enter");
  await page.locator(".member-keep").first().click();
  await expect(page.locator("#panel-note")).toBeVisible();
  await expect(page.locator("#panel-note")).toHaveText((await page.locator("#status").textContent())!);
});

test("Escape puts away the settings alone, and Tab past them closes them", async ({ page }) => {
  await open(page);
  await ribbon(page, "party").click();
  await page.locator("#settings-button").click();
  await page.keyboard.press("Escape");
  await expect(page.locator(".settings-panel")).toBeHidden();
  await expect(page.locator("#panel")).toBeVisible();
  await page.locator("#settings-button").click();
  await page.locator("#new-story").focus();
  await expect(page.locator(".settings-panel")).toBeHidden();
});

test("the new-story form keeps the keyboard's place as its cards are drawn again", async ({ page }) => {
  await open(page);
  await page.locator("#new-story").click();
  await page.locator("[data-own]").click();
  const skill = page.locator(".skills-choice input").nth(1);
  await skill.focus();
  await page.keyboard.press("Space");
  await expect(skill).toBeChecked();
  await expect(skill).toBeFocused();
  const increase = page.locator('.abilities-table input[type="radio"]').nth(2);
  await increase.focus();
  await page.keyboard.press("Space");
  await expect(increase).toBeChecked();
  await expect(increase).toBeFocused();

  await page.getByRole("button", { name: "Add a character" }).press("Enter");
  const names = page.locator(".character-card [name=name]");
  await expect(names.nth(1)).toBeFocused();
  await page.keyboard.type("Wren");
  await page.getByRole("button", { name: "Remove Wren" }).press("Enter");
  await expect(names).toHaveCount(1);
  await expect(names.first()).toBeFocused();
});

test("the DM Screen's spoiler button keeps the focus, and its calls fit a phone", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page);
  await ribbon(page, "screen").click();
  await page.locator(".screen-spoilers").press("Enter");
  await expect(page.locator(".screen-spoilers")).toHaveAttribute("aria-pressed", "true");
  await expect(page.locator(".screen-spoilers")).toBeFocused();
  await expect(page.locator(".screen-beat").first()).toBeVisible(); // the arc is fetched after the press
  await fits(page, "#panel-body *");
});

test("a long name leaves the armour class on a phone's screen", async ({ page }) => {
  await page.route("**/api/stories/silver-compass", async (route) => {
    const reply = await route.fetch();
    await route.fulfill({ response: reply, body: (await reply.text()).replaceAll('"Name":"Mira"', '"Name":"Wilhelmina Thistlewood-Featherstonehaugh of Saltmarsh"') });
  });
  await page.setViewportSize(phone);
  await open(page);
  await ribbon(page, "party").click();
  await expect(page.locator(".member-name").first()).toContainText("Featherstonehaugh");
  await fits(page, ".member, .member *");
});

test("the counter tells a screen reader each verdict once, from a line that stays", async ({ page }) => {
  await open(page);
  await write(page, "We go into Hesper Pell's shop");
  await page.locator(".trader-here button").click();
  const told = page.locator("#trade [role=status]");
  await expect(told).toHaveCount(1);
  await expect(told).toContainText("Nothing on the scales yet");
  const line = await told.elementHandle();
  await page.locator("#trade .good", { hasText: "Rope" }).first().press("Enter");
  await expect(told).not.toContainText("Nothing on the scales yet");
  await expect(told).toContainText((await page.locator("#trade .verdict").textContent())!);
  expect(await line!.evaluate((element) => element.isConnected)).toBe(true);
});

test("only a plate that is still to be drawn says so", async ({ page }) => {
  // The canned pages have no pictures and their last steps are done: none will ever come.
  await open(page, "/#/silver-compass/3");
  await expect(page.locator("#left-page .plate-shot")).toBeVisible();
  await expect(page.locator("#left-page .plate-note")).toHaveCount(0);
  await ribbon(page, "gallery").click();
  await expect(page.locator(".gallery-empty").first()).toBeVisible();
  await expect(page.locator(".gallery-note")).toHaveCount(0);

  // A story the server stopped in before its last page's picture: that page's plate alone.
  await page.route("**/api/stories/cliff-climb", async (route) => {
    const response = await route.fetch();
    await route.fulfill({ response, json: { ...(await response.json()), PlateToCome: true } });
  });
  await open(page, "/#/cliff-climb");
  await expect(page.locator("#left-page .plate-note")).toHaveText("Plate to be drawn");
  await ribbon(page, "gallery").click();
  await expect(page.locator(".gallery-note")).toHaveCount(1);
});

test("the ribbons take two rows on a phone, each big enough to touch", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page);
  const boxes = await page.locator(".ribbon").evaluateAll((ribbons) => ribbons.map((one) => one.getBoundingClientRect()).map(({ top, height, width }) => ({ top, height, width })));
  expect(new Set(boxes.map((box) => Math.round(box.top))).size).toBe(2);
  for (const box of boxes) expect(Math.min(box.height, box.width)).toBeGreaterThanOrEqual(24); // WCAG 2.5.8
});

test("the Journal opens at the page being read", async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await open(page, "/#/silver-compass/7");
  await ribbon(page, "journal").click();
  await expect(page.locator(".entry.current [data-page]").first()).toHaveAttribute("data-page", "7");
  await expect(page.locator(".entry.current")).toBeInViewport({ ratio: 0.9 });
  expect(await page.locator("#panel-body").evaluate((body) => body.scrollTop)).toBeGreaterThan(100);
});

test("on a phone the status line's words never lie over the map's slip", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page);
  await page.route("**/turns*", () => undefined); // the page stays in the writing
  await page.locator("#input").fill("We look about us");
  await page.locator("#input").press("Enter");
  await ribbon(page, "places").click();
  await page.locator(".map-spot:not(.here)").press("Enter");
  const go = page.locator(".map-go");
  await go.click(); // refused, in words at the panel's foot
  const note = page.locator("#panel-note");
  await expect(note).toHaveText("Wait for the page being written to finish.");
  await go.scrollIntoViewIfNeeded();
  const [slip, button, foot] = [await page.locator(".map-slip").boundingBox(), await go.boundingBox(), await note.boundingBox()];
  expect(slip!.y + slip!.height).toBeLessThanOrEqual(foot!.y + 1);
  expect(button!.y + button!.height).toBeLessThanOrEqual(foot!.y + 1);
  // Every other panel ends above it too.
  await page.keyboard.press("Escape");
  await ribbon(page, "party").click();
  await page.locator("#panel-note").evaluate((line) => (line.textContent = "A line."));
  const body = await page.locator("#panel-body").boundingBox();
  expect(body!.y + body!.height).toBeLessThanOrEqual((await note.boundingBox())!.y + 1);
});

test("a panel's words are no larger than the page's on a large monitor, until the reader asks", async ({ page }) => {
  await page.setViewportSize({ width: 2560, height: 1440 });
  await open(page);
  const size = () => page.locator("#panel").evaluate((panel) => parseFloat(getComputedStyle(panel).fontSize));
  for (const name of ["party", "places"]) {
    await ribbon(page, name).click();
    await page.evaluate(() => delete document.documentElement.dataset.textSize);
    expect(await size(), name).toBe(18);
    await page.evaluate(() => (document.documentElement.dataset.textSize = "larger"));
    expect(await size(), name).toBeGreaterThan(22);
    await page.keyboard.press("Escape");
  }
});
