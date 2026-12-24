// A sentence that changes when the page is finished (#400): the storyteller told a blow that nobody rolled, and the finished
// page tells the sentence otherwise. The reader has the page open meanwhile and keeps their place in it. The fake engine tells
// such a page for words that name a "misstep".
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";
import { fork, open, quill, still, viewOf, write } from "./helpers.js";

const told = "Bram swung his longsword at the dusk and struck nothing.";
const mended = "Bram stood with his shield raised and waited.";
const words = "Wolves come out of the dusk: Mira draws her sword at a misstep";

const narration = (page: BrowserPage) => page.locator("#right-page .narration");

/** Hold the story back once its turn is stored, so that the live page stays on show until `release`. */
async function holdFinished(page: BrowserPage, id: string) {
  const held = { asked: 0, release: () => {} };
  const released = new Promise<void>((resolve) => (held.release = resolve));
  await page.route(`**/api/stories/${id}`, async (route) => {
    held.asked++;
    await released;
    await route.fallback();
  });
  return held;
}

/** Where on the screen the last words are. */
const lastWords = (page: BrowserPage) => narration(page).evaluate((text) => text.getBoundingClientRect().bottom);

const scrolled = (page: BrowserPage) => page.locator("#right-page .text-scroll").evaluate((scroll) => scroll.scrollTop);

test("a sentence told again changes in its place, and the reader keeps theirs", async ({ page, request }) => {
  await page.setViewportSize({ width: 1100, height: 620 }); // the page is longer than its window
  const id = await fork(request, 0);
  await open(page, `/#/${id}`);
  const finished = await holdFinished(page, id);
  await write(page, words);
  await expect.poll(() => finished.asked).toBeGreaterThan(0);
  await expect(narration(page)).toContainText(told);

  // The reader goes back up to read.
  const foot = await scrolled(page);
  expect(foot).toBeGreaterThan(60);
  await page.locator("#right-page .text-scroll").hover();
  await page.mouse.wheel(0, -30);
  await expect.poll(() => scrolled(page)).toBeLessThan(foot);
  const before = await lastWords(page);

  finished.release();
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await still(page, 1);
  await expect(narration(page)).toContainText(mended);
  await expect(narration(page)).not.toContainText(told);
  expect(await scrolled(page)).toBeGreaterThan(0);
  // The new sentence may take a line less; the words around it do not move further than that.
  expect(Math.abs((await lastWords(page)) - before)).toBeLessThan(30);
  await expect(quill(page)).toBeEnabled();

  // What is stored, and what a reload shows, is the finished page.
  const view = await viewOf<{ Pages: { Narration: string }[] }>(request, id);
  expect(view.Pages[1]!.Narration).toContain(mended);
  expect(view.Pages[1]!.Narration).not.toContain(told);
  await page.reload();
  await still(page, 1);
  await expect(narration(page)).toContainText(mended);
  await expect(narration(page)).not.toContainText(told);
});

test("a reader who has not scrolled begins the finished page at its top", async ({ page, request }) => {
  await page.setViewportSize({ width: 1100, height: 620 });
  const id = await fork(request, 0);
  await open(page, `/#/${id}`);
  await write(page, words);
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await still(page, 1);
  expect(await scrolled(page)).toBe(0);
});
