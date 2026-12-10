// "Previously..." (#49), against the fake engine: reopening a story lays a card over the book with the chapter and the
// last pages before the latest, written by code from the stored summaries. It lets clicks through, goes when a page is
// turned or the reader closes it, and is not shown for the opening alone, for an earlier page, or after a turn.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");
const takeScreens = process.env.RPGGEN_SCREENS === "1";
const story = "silver-compass";

interface View {
  Pages: { Number: number; Summary: string }[];
  Chapters: { Number: number; Title: string }[];
  Recap?: { Chapter: { Number: number; Title: string }; Pages: { Number: number; Summary: string }[] };
}

// Other tests write pages into the same story: read what it holds from the API.
async function view(request: APIRequestContext, id = story): Promise<View> {
  const response = await request.get(`/api/stories/${id}`);
  expect(response.ok()).toBeTruthy();
  return (await response.json()) as View;
}

const card = (page: BrowserPage) => page.locator("#previously");
const book = (page: BrowserPage) => page.locator("#book");

async function opened(page: BrowserPage, address: string, number?: number) {
  await page.goto(address);
  await expect(book(page)).toHaveAttribute("data-state", "still");
  if (number !== undefined) await expect(book(page)).toHaveAttribute("data-page", String(number));
}

test.describe("previously", () => {
  test("reopening a story shows the chapter and the last pages before the latest, from the stored summaries", async ({ page, request }) => {
    const canned = await view(request);
    const latest = canned.Pages.at(-1)!.Number;
    const recap = canned.Recap!;
    expect(recap.Pages.map((recalled) => recalled.Number)).toEqual([latest - 3, latest - 2, latest - 1]);

    await opened(page, `/#/${story}`, latest);
    await expect(card(page)).toBeVisible();
    await expect(card(page).locator(".previously-title")).toHaveText("Previously…");
    const chapter = recap.Chapter;
    await expect(card(page).locator(".previously-number")).toHaveText(`Chapter ${["I", "II", "III", "IV", "V"][chapter.Number - 1]}`);
    await expect(card(page).locator(".previously-name")).toHaveText(chapter.Title);
    await expect(card(page).locator(".previously-page")).toHaveText(recap.Pages.map((recalled) => `Page ${recalled.Number}`));
    await expect(card(page).locator(".previously-summary")).toHaveText(recap.Pages.map((recalled) => recalled.Summary));
    // What each line says is what the journal holds for that page: no model wrote it.
    for (const recalled of recap.Pages) expect(recalled.Summary).toBe(canned.Pages[recalled.Number].Summary.trim());
    if (takeScreens) await page.screenshot({ path: path.join(screens, "previously.png") });
  });

  test("the card lets clicks through to the book, and a page turned puts it away", async ({ page }) => {
    await opened(page, `/#/${story}`);
    await expect(card(page)).toBeVisible();
    await page.locator("#previous").click(); // not blocked by the card
    await expect(book(page)).toHaveAttribute("data-state", "still");
    await expect(card(page)).toBeHidden();
    await page.locator("#next").click();
    await expect(book(page)).toHaveAttribute("data-state", "still");
    await expect(card(page)).toBeHidden(); // it does not come back by itself
  });

  test("the close button and Escape put it away", async ({ page }) => {
    await opened(page, `/#/${story}`);
    await card(page).getByRole("button", { name: "Put the recap away" }).click();
    await expect(card(page)).toBeHidden();
    await page.reload();
    await expect(card(page)).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(card(page)).toBeHidden();
  });

  test("not shown when the story is opened on an earlier page", async ({ page }) => {
    await opened(page, `/#/${story}/2`, 2);
    await expect(card(page)).toBeHidden();
  });

  test("opening a story from the library shows it", async ({ page }) => {
    await opened(page, `/#/${story}`);
    await card(page).getByRole("button", { name: "Put the recap away" }).click();
    await page.getByRole("button", { name: "Library" }).click();
    await page.locator(`.volume[data-story="${story}"]`).click();
    await expect(card(page)).toBeVisible();
    await expect(card(page).locator(".previously-item")).toHaveCount(3);
  });

  test("a new story's opening has no recap; the next page, written, brings none either", async ({ page, request }) => {
    test.setTimeout(90_000);
    const response = await request.post("/api/stories", { data: { Tale: "canned" } });
    expect(response.ok()).toBeTruthy();
    await response.body();
    const id = response.headers()["x-story-id"]!;
    expect((await view(request, id)).Recap).toBeUndefined();

    await opened(page, `/#/${id}/0`, 0);
    await expect(card(page)).toBeHidden();
    await expect(page.locator("#input")).toBeEnabled({ timeout: 30_000 });
    await page.locator("#input").fill("We walk along the shore to the old ferry landing.");
    await page.locator("#input").press("Enter");
    await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 30_000 });
    await expect(book(page)).toHaveAttribute("data-page", "1");
    await expect(card(page)).toBeHidden();
    // The story now has something to recall: a reopening shows it (the page before the latest, the opening).
    expect((await view(request, id)).Recap?.Pages.map((recalled) => recalled.Number)).toEqual([0]);
    await page.reload();
    await expect(book(page)).toHaveAttribute("data-page", "1");
    await expect(card(page).locator(".previously-item")).toHaveCount(1);
    await expect(card(page).locator(".previously-page")).toHaveText("The opening");
  });
});
