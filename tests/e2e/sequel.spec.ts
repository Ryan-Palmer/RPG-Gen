// The next book (#223), against the fake engine: "happily ever after" closes a book. The page then offers the next book
// in place of the quill, as the library does, and it opens with the same party, on the shelf after the first.
// With RPGGEN_SCREENS=1, screenshots go to tests/e2e/screens/.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Locator, Page as BrowserPage } from "@playwright/test";

const snap = async (page: BrowserPage, name: string) => {
  if (process.env.RPGGEN_SCREENS === "1") await page.screenshot({ path: `tests/e2e/screens/${name}.png` });
};

/** Bring part of the library into view; tried again if the shelf is redrawn meanwhile (it is, as the library loads). */
const scrollTo = (part: Locator) => expect(() => part.scrollIntoViewIfNeeded({ timeout: 1_000 })).toPass({ timeout: 10_000 });

async function newStory(request: APIRequestContext): Promise<string> {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  expect(response.ok()).toBeTruthy();
  await response.body(); // the opening's events, streamed to the end
  return response.headers()["x-story-id"]!;
}

interface View {
  Header: { Title: string; Follows?: { Story: string; Book: number }; MayFollow: boolean };
  Party: { Name: string; Pronouns?: string; Concept: string; Gold: number; Items: { Name: string }[] }[];
  Ended: boolean;
}

const viewOf = async (request: APIRequestContext, id: string) =>
  (await (await request.get(`/api/stories/${id}`)).json()) as View;

/** "They" for every hero the next book's form asks about. */
async function choosePronouns(page: BrowserPage): Promise<void> {
  const choices = page.locator(".next-book select");
  await expect(choices.first()).toBeVisible();
  for (const choice of await choices.all()) await choice.selectOption("They");
}

const storyIn = (page: BrowserPage) => new URL(page.url()).hash.split("/")[1]!;

test("a closed book offers the next one, which opens with the same party and its gear", async ({ page, request }) => {
  const first = await newStory(request);
  expect((await request.post(`/api/stories/${first}/sequel`, { data: {} })).status()).toBe(409);

  await page.goto(`/#/${first}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  await page.locator("#input").fill("They live happily ever after");
  await page.locator("#input").press("Enter");
  await expect(page.locator("#tale-end")).toBeVisible({ timeout: 20_000 });
  await expect(page.locator("#tale-end-note")).toContainText("The book has come to its end");
  await expect(page.locator("#quill-row")).toBeHidden();
  await expect(page.locator("#end-next")).toBeVisible();
  await expect(page.locator("#end-undo")).toBeVisible({ timeout: 20_000 });
  await snap(page, "sequel-closed-book");

  // The form before it: each hero's line, reworded where the player likes.
  await page.locator("#end-next").click();
  const lines = page.locator(".next-book textarea");
  await expect(lines).toHaveCount((await viewOf(request, first)).Party.length);
  await lines.first().fill("keeper of the light");
  // The canned story is older than #311, so nobody in it has pronouns: the book does not begin until each is chosen.
  await page.locator(".next-book .begin").click();
  expect(storyIn(page)).toBe(first);
  await expect(page.locator(".next-book select:invalid")).toHaveCount(await lines.count());
  await choosePronouns(page);
  await snap(page, "sequel-form");
  await page.locator(".next-book .begin").click();
  await expect.poll(() => storyIn(page), { timeout: 20_000 }).not.toBe(first);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await expect(page.locator("#story-title")).toHaveText(/, book 2$/);
  await expect(page.locator("#tale-end")).toBeHidden();
  await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  await expect(page.locator("#right-page")).toContainText("A week had gone by");
  await snap(page, "sequel-opening");

  const second = storyIn(page);
  const [before, after] = [await viewOf(request, first), await viewOf(request, second)];
  expect(after.Header.Follows).toEqual({ Story: first, Book: 2 });
  expect(before.Header.MayFollow).toBe(true);
  expect(after.Header.MayFollow).toBe(false);
  const carried = (view: View) => view.Party.map(({ Name, Gold, Items }) => ({ Name, Gold, Items: Items.map((item) => item.Name) }));
  expect(carried(after)).toEqual(carried(before));
  expect(after.Party.map((member) => member.Pronouns)).toEqual(after.Party.map(() => "they/them"));
  expect(after.Party.map((member) => member.Concept)).toEqual([
    "keeper of the light",
    ...before.Party.slice(1).map((member) => member.Concept),
  ]);

  // The sequel is played like any story.
  await page.locator("#input").fill("We look around");
  await page.locator("#input").press("Enter");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1", { timeout: 20_000 });
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
});

test("the library offers the next book under a closed volume only, and shelves it after the first", async ({ page, request }) => {
  const first = await newStory(request);
  await (await request.post(`/api/stories/${first}/turns`, { data: { Input: "Happily ever after" } })).body();

  await page.goto("/#/silver-compass");
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await page.getByRole("button", { name: "Library" }).click();
  await expect(page.locator('[data-next="silver-compass"]')).toHaveCount(0);
  const next = page.locator(`[data-next="${first}"]`);
  await scrollTo(next);
  await snap(page, "sequel-library-offer");
  await next.click();
  await choosePronouns(page);
  await page.locator(".next-book .begin").click();

  await expect(page.locator("#story-title")).toHaveText(/, book 2$/, { timeout: 20_000 });
  await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  const second = storyIn(page);
  await page.getByRole("button", { name: "Library" }).click();
  const volume = page.locator(`.volume[data-story="${second}"]`);
  await expect(volume.locator(".volume-parent")).toContainText("Goes on from");
  const ids = await page.locator(".volume").evaluateAll((all) => all.map((one) => (one as HTMLElement).dataset.story));
  expect(ids.indexOf(second)).toBe(ids.indexOf(first) + 1);
  await scrollTo(volume);
  await snap(page, "sequel-library-shelf");
});

test("a closed book offers another next book when one has been begun already", async ({ page, request }) => {
  const first = await newStory(request);
  await (await request.post(`/api/stories/${first}/turns`, { data: { Input: "Happily ever after" } })).body();
  const begun = await request.post(`/api/stories/${first}/sequel`, { data: {} });
  expect(begun.ok()).toBeTruthy();
  await begun.body();
  const second = begun.headers()["x-story-id"]!;

  await page.goto(`/#/${first}`);
  await expect(page.locator("#end-next")).toBeVisible({ timeout: 20_000 });
  await page.locator("#end-next").click();
  await choosePronouns(page);
  await page.locator(".next-book .begin").click();
  await expect(page.locator("#story-title")).toHaveText(/, book 2, tale 2$/, { timeout: 20_000 });
  const third = storyIn(page);
  expect([first, second]).not.toContain(third);
  const [one, other] = [await viewOf(request, second), await viewOf(request, third)];
  expect(other.Header.Follows).toEqual({ Story: first, Book: 2 });
  // The second was begun with nothing chosen (the plain request above), so only the third has pronouns.
  expect(other.Party.map((member) => ({ ...member, Pronouns: undefined }))).toEqual(one.Party.map((member) => ({ ...member, Pronouns: undefined })));

  // The library offers it still, and shelves both after it.
  await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  await page.getByRole("button", { name: "Library" }).click();
  await expect(page.locator(`[data-next="${first}"]`)).toHaveCount(1);
  await expect(page.locator(`.volume[data-story="${third}"]`)).toHaveCount(1);
  const ids = await page.locator(".volume").evaluateAll((all) => all.map((one) => (one as HTMLElement).dataset.story));
  const at = ids.indexOf(first);
  expect(ids.slice(at + 1, at + 3).sort()).toEqual([second, third].sort());
});

test("a dead party's tale offers no next book", async ({ page, request }) => {
  const id = await newStory(request);
  await (await request.post(`/api/stories/${id}/turns`, { data: { Input: "An avalanche thunders down the pass" } })).body();
  await page.goto(`/#/${id}`);
  await expect(page.locator("#tale-end")).toBeVisible();
  await expect(page.locator("#tale-end-note")).toContainText("Every one of the party is dead");
  await expect(page.locator("#end-next")).toBeHidden();
  expect((await request.post(`/api/stories/${id}/sequel`, { data: {} })).status()).toBe(409);
});
