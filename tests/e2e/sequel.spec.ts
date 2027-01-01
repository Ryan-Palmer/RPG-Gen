// The next book (#223), against the fake engine: "happily ever after" closes a book. The page then offers the next book
// in place of the quill, as the library does, and it opens with the same party, on the shelf after the first.
// With RPGGEN_SCREENS=1, screenshots go to tests/e2e/screens/.
import { expect, test } from "@playwright/test";
import type { Locator, Page as BrowserPage } from "@playwright/test";
import { fork, open, shot, viewOf, write } from "./helpers.js";

/** Bring part of the library into view; tried again if the shelf is redrawn meanwhile (it is, as the library loads). */
const scrollTo = (part: Locator) => expect(() => part.scrollIntoViewIfNeeded({ timeout: 1_000 })).toPass({ timeout: 10_000 });

interface View {
  Header: { Title: string; Follows?: { Story: string; Book: number }; MayFollow: boolean };
  Party: { Name: string; Pronouns?: string; Concept: string; Purse: number; Items: { Name: string }[] }[];
  Ended: boolean;
}

/** "They" for every hero the next book's form asks about. */
async function choosePronouns(page: BrowserPage): Promise<void> {
  const choices = page.locator(".next-book select");
  await expect(choices.first()).toBeVisible();
  for (const choice of await choices.all()) await choice.selectOption("They");
}

const storyIn = (page: BrowserPage) => new URL(page.url()).hash.split("/")[1]!;

test("a closed book offers the next one, which opens with the same party and its gear", async ({ page, request }) => {
  const first = await fork(request, 0);
  expect((await request.post(`/api/stories/${first}/sequel`, { data: {} })).status()).toBe(409);

  await page.goto(`/#/${first}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await expect(page.locator("#input")).toBeEnabled();
  await write(page, "They live happily ever after");
  await expect(page.locator("#tale-end")).toBeVisible();
  await expect(page.locator("#tale-end-note")).toContainText("The book has come to its end");
  await expect(page.locator("#quill-row")).toBeHidden();
  await expect(page.locator("#end-next")).toBeVisible();
  await expect(page.locator("#end-undo")).toBeVisible();
  await shot(page, "sequel-closed-book");

  // The form before it: each hero's line, reworded where the player likes.
  await page.locator("#end-next").click();
  const lines = page.locator(".next-book textarea");
  await expect(lines).toHaveCount((await viewOf<View>(request, first)).Party.length);
  await lines.first().fill("keeper of the light");
  // The canned story is older than #311, so nobody in it has pronouns: the book does not begin until each is chosen.
  await page.locator(".next-book .begin").click();
  expect(storyIn(page)).toBe(first);
  await expect(page.locator(".next-book select:invalid")).toHaveCount(await lines.count());
  await choosePronouns(page);
  await shot(page, "sequel-form");
  await page.locator(".next-book .begin").click();
  await expect.poll(() => storyIn(page)).not.toBe(first);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await expect(page.locator("#story-title")).toHaveText(/, book 2$/);
  await expect(page.locator("#tale-end")).toBeHidden();
  await expect(page.locator("#input")).toBeEnabled();
  await expect(page.locator("#right-page")).toContainText("A week had gone by");
  await shot(page, "sequel-opening");

  const second = storyIn(page);
  const [before, after] = [await viewOf<View>(request, first), await viewOf<View>(request, second)];
  expect(after.Header.Follows).toEqual({ Story: first, Book: 2 });
  expect(before.Header.MayFollow).toBe(true);
  expect(after.Header.MayFollow).toBe(false);
  const carried = (view: View) => view.Party.map(({ Name, Purse, Items }) => ({ Name, Purse, Items: Items.map((item) => item.Name) }));
  expect(carried(after)).toEqual(carried(before));
  expect(after.Party.map((member) => member.Pronouns)).toEqual(after.Party.map(() => "they/them"));
  expect(after.Party.map((member) => member.Concept)).toEqual([
    "keeper of the light",
    ...before.Party.slice(1).map((member) => member.Concept),
  ]);

  // The sequel is played like any story.
  await write(page, "We look around");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await expect(page.locator("#right-page .live")).toHaveCount(0);
});

test("the library offers the next book under a closed volume only, and shelves it after the first", async ({ page, request }) => {
  const first = await fork(request, 0);
  await (await request.post(`/api/stories/${first}/turns`, { data: { Input: "Happily ever after" } })).body();

  await open(page);
  await page.getByRole("button", { name: "Library" }).click();
  await page.locator('[data-to="shelves"]').click();
  await expect(page.locator('[data-next="silver-compass"]')).toHaveCount(0);
  const next = page.locator(`[data-next="${first}"]`);
  await scrollTo(next);
  await shot(page, "sequel-library-offer");
  await next.click();
  await choosePronouns(page);
  await page.locator(".next-book .begin").click();

  await expect(page.locator("#story-title")).toHaveText(/, book 2$/);
  await expect(page.locator("#input")).toBeEnabled();
  const second = storyIn(page);
  await page.getByRole("button", { name: "Library" }).click();
  await page.locator('[data-to="shelves"]').click();
  const volume = page.locator(`.volume[data-story="${second}"]`);
  await expect(volume.locator(".volume-parent")).toContainText("Goes on from");
  const ids = await page.locator(".volume").evaluateAll((all) => all.map((one) => (one as HTMLElement).dataset.story));
  expect(ids.indexOf(second)).toBe(ids.indexOf(first) + 1);
  await scrollTo(volume);
  await shot(page, "sequel-library-shelf");
});

test("a closed book offers another next book when one has been begun already", async ({ page, request }) => {
  const first = await fork(request, 0);
  await (await request.post(`/api/stories/${first}/turns`, { data: { Input: "Happily ever after" } })).body();
  const begun = await request.post(`/api/stories/${first}/sequel`, { data: {} });
  expect(begun.ok()).toBeTruthy();
  await begun.body();
  const second = begun.headers()["x-story-id"]!;

  await page.goto(`/#/${first}`);
  await expect(page.locator("#end-next")).toBeVisible();
  await page.locator("#end-next").click();
  await choosePronouns(page);
  await page.locator(".next-book .begin").click();
  await expect(page.locator("#story-title")).toHaveText(/, book 2, tale 2$/);
  const third = storyIn(page);
  expect([first, second]).not.toContain(third);
  const [one, other] = [await viewOf<View>(request, second), await viewOf<View>(request, third)];
  expect(other.Header.Follows).toEqual({ Story: first, Book: 2 });
  // The second was begun with nothing chosen (the plain request above), so only the third has pronouns.
  expect(other.Party.map((member) => ({ ...member, Pronouns: undefined }))).toEqual(one.Party.map((member) => ({ ...member, Pronouns: undefined })));

  // The library offers it still, and shelves both after it.
  await expect(page.locator("#input")).toBeEnabled();
  await page.getByRole("button", { name: "Library" }).click();
  await page.locator('[data-to="shelves"]').click();
  await expect(page.locator(`[data-next="${first}"]`)).toHaveCount(1);
  await expect(page.locator(`.volume[data-story="${third}"]`)).toHaveCount(1);
  const ids = await page.locator(".volume").evaluateAll((all) => all.map((one) => (one as HTMLElement).dataset.story));
  const at = ids.indexOf(first);
  expect(ids.slice(at + 1, at + 3).sort()).toEqual([second, third].sort());
});

test("a closed book says that what a dead hero held is buried", async ({ page, request }) => {
  const id = await fork(request, 0);
  await (await request.post(`/api/stories/${id}/turns`, { data: { Input: "Happily ever after" } })).body();
  // Nobody dies in the canned story, so the view is given a dead hero.
  await page.route(`**/api/stories/${id}`, async (route) => {
    const response = await route.fetch();
    const view = (await response.json()) as { Party: { Name: string; Life: string; Purse: number }[] };
    Object.assign(view.Party[0]!, { Name: "Aldith", Life: "dead", Purse: 5 });
    await route.fulfill({ response, json: view });
  });
  await page.goto(`/#/${id}`);
  await expect(page.locator("#tale-end-note")).toContainText("What Aldith still held is buried with them");
  await expect(page.locator("#end-next")).toBeVisible();
});

test("a dead party's tale offers no next book", async ({ page, request }) => {
  const id = await fork(request, 0);
  await (await request.post(`/api/stories/${id}/turns`, { data: { Input: "An avalanche thunders down the pass" } })).body();
  await page.goto(`/#/${id}`);
  await expect(page.locator("#tale-end")).toBeVisible();
  await expect(page.locator("#tale-end-note")).toContainText("Tear out the last page to play it again");
  await expect(page.locator("#end-next")).toBeHidden();
  expect((await request.post(`/api/stories/${id}/sequel`, { data: {} })).status()).toBe(409);
});
