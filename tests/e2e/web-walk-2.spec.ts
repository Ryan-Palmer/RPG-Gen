// What the walk of 31 December left (#582): the phone's buttons and forms, and two scenes that the fake engine did not have.
import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import { changeStory, newStory, open, story, turn, write } from "./helpers.js";

const phone = { width: 390, height: 664 };
const box = async (page: Page, part: string) => (await page.locator(part).boundingBox())!;

test("on a phone the turn buttons lie in the page's margin, over no words", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page, "/#/silver-compass/5");
  const [words, previous, next] = [await box(page, "#right-page .narration"), await box(page, "#previous"), await box(page, "#next")];
  expect(previous.x + previous.width).toBeLessThanOrEqual(words.x);
  expect(next.x).toBeGreaterThanOrEqual(words.x + words.width);
  expect(previous.x).toBeGreaterThanOrEqual(0);
  expect(next.x + next.width).toBeLessThanOrEqual(phone.width);
});

test("the library's heroes are offered above the empty form", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page);
  await page.click("#new-story");
  await page.locator('[data-to="lands"]').click();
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
  await expect(page.locator(".live .stage").filter({ hasText: planning })).toHaveCount(0, { timeout: 15_000 });
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(status).toHaveText("", { timeout: 15_000 });
});

test("somebody whom no page has named is shown by their look until one does", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "A stranger arrives", 1);
  await page.getByRole("button", { name: "Bestiary" }).click();
  const panel = page.locator("#panel");
  await expect(panel).toContainText(/gaunt man/i);
  await expect(panel).not.toContainText("Tobias");
  await expect(panel.locator(".portrait-initial")).toHaveText("G"); // not the T of "The"
  await expect(panel.locator(".person-description")).toHaveCount(0); // the look is the name already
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
  await page.getByRole("button", { name: "Map", exact: true }).click();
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

test("a longer line about a hero is whole in the next book's form", async ({ page }) => {
  await page.setViewportSize(phone);
  await changeStory(page, (view) => {
    view.Ended = view.Header.MayFollow = true;
    view.Party[0].Concept = "a barbarian who hauls stone on the north ropes and was born on the ledge above them; ".repeat(3);
  });
  await open(page);
  await page.locator("#end-next").click();
  const line = page.locator(".next-book textarea").first();
  await expect(line).toHaveValue(/north ropes/);
  expect(await line.evaluate((words) => words.scrollHeight - words.clientHeight)).toBeLessThanOrEqual(1);
  // An empty box still has room for two lines.
  const full = (await line.boundingBox())!;
  await line.fill("");
  const empty = (await line.boundingBox())!;
  expect(empty.height).toBeLessThan(full.height);
  expect(empty.height).toBeGreaterThan(45);
});

test("on a phone a long word in the bound book's title is whole", async ({ page }) => {
  await page.setViewportSize(phone);
  await page.goto(`/api/stories/${story}/book`);
  const over = await page.locator(".book-title").evaluate((title) => {
    title.textContent = "The Ladders of Marrowmount";
    return [title.scrollWidth - title.clientWidth, document.documentElement.scrollWidth - innerWidth];
  });
  expect(Math.max(...over)).toBeLessThanOrEqual(0);
});

test("a hero kept in the library is told as kept still when the page is drawn anew", async ({ page, request }) => {
  await page.route("**/characters/*/keep", (route) => route.fulfill({ json: {} }));
  let painted = false;
  await changeStory(page, (view) => {
    if (painted) view.Party[0].Portrait = "portraits/new.png";
  });
  await open(page);
  await page.getByRole("button", { name: "Party" }).click();
  const keep = page.locator("#panel .member-keep").first();
  await keep.click();
  await expect(keep).toHaveText("Kept in the character library");
  await page.click("#panel-close");
  // To another tale and back: the story is read anew, now with the hero's portrait.
  painted = true;
  await page.goto(`/#/${await newStory(request)}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await page.goto("/#/silver-compass");
  await expect(page.locator("#book")).not.toHaveAttribute("data-page", "0");
  await page.getByRole("button", { name: "Party" }).click();
  await expect(keep).toHaveText("Kept in the character library");
});

test("on a phone a long title over the page breaks into two like lines", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page);
  const lines = await page.locator(".page.right .running-head").first().evaluate((head) => {
    head.textContent = "The Ladders of Marrowmount and Below, book 2";
    const words = document.createRange();
    words.selectNodeContents(head);
    return [...words.getClientRects()].map((line) => line.width);
  });
  expect(lines).toHaveLength(2);
  expect(Math.min(...lines) / Math.max(...lines)).toBeGreaterThan(0.6);
});
