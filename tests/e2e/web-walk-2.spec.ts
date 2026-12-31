// What the walk of 31 December left (#582): the phone's buttons and forms, and two scenes that the fake engine did not have.
import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import { changeStory, newStory, open, turn, write } from "./helpers.js";

const phone = { width: 390, height: 664 };
const opacity = (page: Page, button: string) => page.locator(button).evaluate((element) => getComputedStyle(element).opacity);

test("on a phone the turn buttons are away while the page is read down, and lie over no words at its foot", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page, "/#/silver-compass/5");
  expect(await opacity(page, "#previous")).toBe("1");
  await page.mouse.wheel(0, 300);
  await expect.poll(() => opacity(page, "#previous")).toBe("0");
  await page.mouse.wheel(0, -100);
  await expect.poll(() => opacity(page, "#previous")).toBe("1");
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  await expect.poll(() => opacity(page, "#previous")).toBe("1");
  const [button, words] = [await page.locator("#previous").boundingBox(), await page.locator("#right-page .narration").boundingBox()];
  expect(button!.y).toBeGreaterThanOrEqual(words!.y + words!.height);
});

test("the library's heroes are offered above the empty form", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page);
  await page.click("#new-story");
  await page.locator(".tale", { hasText: "The Vale of Tamsin" }).getByRole("button").click();
  await page.getByLabel("Heroes of my own").check();
  const [bring, card] = [await page.getByRole("button", { name: "Bring one from the library" }).boundingBox(), await page.locator(".character-card").first().boundingBox()];
  expect(bring!.y + bring!.height).toBeLessThanOrEqual(card!.y);
});

test("older answers scroll in the DM's card, which stays off the ribbons", async ({ page, request }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await open(page, `/#/${await newStory(request)}`);
  const answers = page.locator("#table-talk .table-talk-item:not(.pending)");
  for (const [at, question] of ["How far is the tower?", "Who lives there?", "How dark is it?"].entries()) {
    await write(page, `/ask ${question}`);
    await expect(answers).toHaveCount(at + 1);
  }
  await turn(page, "We walk along the shore", 1);
  await write(page, "/ask is he lying?");
  await expect(page.locator("#table-talk [data-check]")).toBeVisible();
  await page.locator(".table-talk-earlier summary").click();
  await expect(answers.nth(1)).toBeVisible();
  const [card, ribbon] = [await page.locator("#table-talk").boundingBox(), await page.locator(".ribbon-screen").boundingBox()];
  expect(card!.y).toBeGreaterThan(ribbon!.y + ribbon!.height);
});

test("a turn sent while the next act is written: the reader is told what it waits for, and the line goes", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  const planning = /plans the next part of the tale/;
  const status = page.locator("#status");
  await write(page, "The curtain falls on the lamp's thief");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await write(page, "We walk along the shore");
  await expect(page.locator(".live .stage")).toHaveText(planning, { timeout: 15_000 });
  await expect(page.locator(".live .stage")).toHaveText("The scribe reads your words", { timeout: 15_000 });
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(status).toHaveText("", { timeout: 15_000 });
});

test("somebody whom no page has named is shown by their look until one does", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "A stranger arrives", 1);
  await page.getByRole("button", { name: "Bestiary" }).click();
  const panel = page.locator("#panel");
  await expect(panel).toContainText(/a gaunt man/i);
  await expect(panel).not.toContainText("Tobias");
  await page.click("#panel-close");
  await turn(page, "The stranger tells us his name", 2);
  await page.getByRole("button", { name: "Bestiary" }).click();
  await expect(panel).toContainText("Tobias Reed");
});

test("on a phone the map opens with no name cut at its edge", async ({ page }) => {
  await changeStory(page, (view) => {
    const here = view.Map.Places.find((place: { Here: boolean }) => place.Here);
    const other = view.Map.Places.find((place: { Here: boolean; At?: unknown }) => !place.Here && place.At);
    here.At = { ...here.At, X: 500 };
    other.At = { ...here.At, X: 500 + (165 * 1500) / 1080 };
  });
  await page.setViewportSize(phone);
  await open(page);
  await page.getByRole("button", { name: "Places" }).click();
  const cut = () =>
    page.evaluate(() => {
      const { left, right } = document.querySelector(".map-pane")!.getBoundingClientRect();
      return [...document.querySelectorAll(".map-spot .map-label")].filter((label) => {
        const name = label.getBoundingClientRect();
        return [left, right].some((edge) => name.left < edge && name.right > edge);
      }).length;
    });
  await expect(page.locator(".map-slip .map-when")).toContainText("We are here");
  await expect.poll(cut).toBe(0);
  await expect(page.locator(".map-spot.here")).toBeInViewport();
});
