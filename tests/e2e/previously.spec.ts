// "Previously..." (#49), against the fake engine: reopening a story lays a card over the book with the chapter and the
// last pages before the latest, written by code from the stored summaries. It lets clicks through, goes when a page is
// turned or the reader closes it, and is not shown for the opening alone, for an earlier page, or after a turn.
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";
import { book, newStory, open, shot, still, story, viewOf, write } from "./helpers.js";

interface View {
  Pages: { Number: number; Summary: string }[];
  Chapters: { Number: number; Title: string }[];
  Recap?: { Chapter: { Number: number; Title: string }; Pages: { Number: number; Summary: string }[] };
}

const card = (page: BrowserPage) => page.locator("#previously");

test.describe("previously", () => {
  test("reopening a story shows the chapter and the last pages before the latest, from the stored summaries", async ({ page, request }) => {
    const canned = await viewOf<View>(request);
    const latest = canned.Pages.at(-1)!.Number;
    const recap = canned.Recap!;
    expect(recap.Pages.map((recalled) => recalled.Number)).toEqual([latest - 3, latest - 2, latest - 1]);

    await open(page, `/#/${story}`, latest);
    await expect(card(page)).toBeVisible();
    await expect(card(page).locator(".previously-title")).toHaveText("Previously…");
    const chapter = recap.Chapter;
    await expect(card(page).locator(".previously-number")).toHaveText(`Chapter ${["I", "II", "III", "IV", "V"][chapter.Number - 1]}`);
    await expect(card(page).locator(".previously-name")).toHaveText(chapter.Title);
    await expect(card(page).locator(".previously-page")).toHaveText(recap.Pages.map((recalled) => `Page ${recalled.Number}`));
    await expect(card(page).locator(".previously-summary")).toHaveText(recap.Pages.map((recalled) => recalled.Summary));
    // What each line says is what the journal holds for that page: no model wrote it.
    for (const recalled of recap.Pages) expect(recalled.Summary).toBe(canned.Pages[recalled.Number].Summary.trim());
    await shot(page, "previously");
  });

  test("the card lets clicks through to the book, and a page turned puts it away", async ({ page }) => {
    await open(page);
    await expect(card(page)).toBeVisible();
    await page.locator("#previous").click(); // not blocked by the card
    await still(page);
    await expect(card(page)).toBeHidden();
    await page.locator("#next").click();
    await still(page);
    await expect(card(page)).toBeHidden(); // it does not come back by itself
  });

  test("the close button and Escape put it away", async ({ page }) => {
    await open(page);
    await card(page).getByRole("button", { name: "Put the recap away" }).click();
    await expect(card(page)).toBeHidden();
    await page.reload();
    await expect(card(page)).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(card(page)).toBeHidden();
  });

  test("not shown when the story is opened on an earlier page", async ({ page }) => {
    await open(page, `/#/${story}/2`, 2);
    await expect(card(page)).toBeHidden();
  });

  test("opening a story from the library shows it", async ({ page }) => {
    await open(page);
    await card(page).getByRole("button", { name: "Put the recap away" }).click();
    await page.getByRole("button", { name: "Library" }).click();
    await page.locator('[data-to="shelves"]').click();
    await page.locator(`.volume[data-story="${story}"]`).click();
    await expect(card(page)).toBeVisible();
    await expect(card(page).locator(".previously-item")).toHaveCount(3);
  });

  test("a new story's opening has no recap; the next page, written, brings none either", async ({ page, request }) => {
    const id = await newStory(request);
    expect((await viewOf<View>(request, id)).Recap).toBeUndefined();

    await open(page, `/#/${id}/0`, 0);
    await expect(card(page)).toBeHidden();
    await expect(page.locator("#input")).toBeEnabled();
    await write(page, "We walk along the shore to the old ferry landing.");
    await expect(page.locator("#right-page .live")).toHaveCount(0);
    await expect(book(page)).toHaveAttribute("data-page", "1");
    await expect(card(page)).toBeHidden();
    // The story now has something to recall: a reopening shows it (the page before the latest, the opening).
    expect((await viewOf<View>(request, id)).Recap?.Pages.map((recalled) => recalled.Number)).toEqual([0]);
    await page.reload();
    await expect(book(page)).toHaveAttribute("data-page", "1");
    await expect(card(page).locator(".previously-item")).toHaveCount(1);
    await expect(card(page).locator(".previously-page")).toHaveText("The opening");
  });
});
