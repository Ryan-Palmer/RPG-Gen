// What the browser tests share: the canned story, new stories, writing a turn, and the pictures taken for review.
import { expect } from "@playwright/test";
import type { APIRequestContext, Page } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

/** The canned story every test may open. Other tests write pages into it: count them from the API. */
export const story = "silver-compass";

/** Screenshots for review go to tests/e2e/screens/ (not committed), only with RPGGEN_SCREENS=1. */
export const takeScreens = process.env.RPGGEN_SCREENS === "1";
export const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");

/** A screenshot for review, when asked for; `settle`: milliseconds for a panel to finish fading in. */
export async function shot(page: Page, name: string, settle = 0) {
  if (!takeScreens) return;
  await page.waitForTimeout(settle);
  await page.screenshot({ path: path.join(screens, `${name}.png`) });
}

/** A small whole PNG, for a portrait. */
export const face = Buffer.from(
  "iVBORw0KGgoAAAANSUhEUgAAACAAAAAYCAIAAAAUMWhjAAAAW0lEQVR42mOIcdC4d3oZMglBmGzy1DBQ3UQ0NgPVTUQjGWgUMnA2A41CBosPaOQPBprGMBYfUN0fDDSNYSz5gOr+YKBpDOPMB1S0lWG0LBoti0bLotGyaBCURQBh8GJMs4QhfgAAAABJRU5ErkJggg==",
  "base64",
);

/** The story as the page gets it; `View`: the parts a test reads. */
export async function viewOf<View = { Pages: unknown[] }>(request: APIRequestContext, id = story): Promise<View> {
  const response = await request.get(`/api/stories/${id}`);
  expect(response.ok()).toBeTruthy();
  return (await response.json()) as View;
}

/** The page gets the canned story with what `change` does to it: for what the fake engine never tells. */
export const changeStory = (page: Page, change: (view: any) => void) =>
  page.route(`**/api/stories/${story}`, async (route) => {
    try {
      const response = await route.fetch();
      const view = await response.json();
      change(view);
      await route.fulfill({ response, json: view });
    } catch (error) {
      // The page may ask once more just as its test ends: that answer is for nobody.
      if (!/disposed|has been closed|Test ended/.test(String(error))) throw error;
    }
  });

export const pageCount = async (request: APIRequestContext) => (await viewOf(request)).Pages.length;

/** A new story, once its opening is stored and its events have all come. Its opening is the canned story's (Mira and Bram
 *  at the cliff foot), or the first tale's with `data` {}. */
export async function newStory(request: APIRequestContext, data: { Tale?: string } = { Tale: "canned" }): Promise<string> {
  const response = await request.post("/api/stories", { data });
  expect(response.ok()).toBeTruthy();
  await response.body();
  const id = response.headers()["x-story-id"];
  expect(id).toBeTruthy();
  return id!;
}

/** The story told another way from `page`: a story of the test's own. */
export async function fork(request: APIRequestContext, page: number, id = story): Promise<string> {
  const response = await request.post(`/api/stories/${id}/fork`, { data: { Page: page } });
  expect(response.status()).toBe(201);
  return ((await response.json()) as { Id: string }).Id;
}

export const book = (page: Page) => page.locator("#book");
export const quill = (page: Page) => page.locator("#input");

/** No leaf is turning, and the book shows `number` if one is given. */
export async function still(page: Page, number?: number) {
  if (number !== undefined) await expect(book(page)).toHaveAttribute("data-page", String(number));
  await expect(book(page)).toHaveAttribute("data-state", "still");
}

/** No leaf is turning, and both sides of the book show page `number`. */
export async function settledOn(page: Page, number: number) {
  await still(page, number);
  for (const side of ["#right-page", "#left-page"])
    await expect(page.locator(`${side} .page-content`)).toHaveAttribute("data-number", String(number));
}

/** Hold what the page asks of `url` until `release` is called; `asked` counts it. */
export async function hold(page: Page, url: string) {
  const held = { asked: 0, release: () => {} };
  const released = new Promise<void>((resolve) => (held.release = resolve));
  await page.route(url, async (route) => {
    held.asked++;
    await released;
    await route.fallback().catch(() => undefined); // the page may have been left meanwhile
  });
  return held;
}

/** A ready-made tale is chosen: begin it with the heroes who come with it (#577). */
export const asTheyAre = (page: Page) => page.locator("form.tale-heroes button[type=submit]").click();

/** Open the form for a world of the reader's own. */
export async function writeOwn(page: Page) {
  await page.click("#new-story");
  await page.click("[data-own]");
  await expect(page.locator("form.wizard")).toBeVisible();
}

/** Fill in what the form's world must have. */
export async function fillWorld(page: Page) {
  const world = {
    title: "The Lantern Road",
    genre: "low fantasy on a cold coast",
    place: "Mill Ford",
    "place-description": "A ford by a ruined mill.",
    "place-looks": "a river crossing by a ruined stone watermill",
  };
  for (const [name, words] of Object.entries(world)) await page.locator(`form.wizard [name=${name}]`).fill(words);
}

/** Somebody made up, as the character library's files hold them. */
export const tamsin = {
  Hero: {
    Name: "Tamsin Reed",
    Pronouns: "She",
    Concept: "a ferrywoman who lost her boat in a wager",
    Looks: "a broad woman in her fifties, grey plait, oilskin coat",
    Class: "fighter",
    Array: { Str: 15, Dex: 14, Con: 13, Int: 8, Wis: 10, Cha: 12 },
    Plus2: "Strength",
    Plus1: "Constitution",
    Skills: ["Athletics", "Perception"],
    Expertise: [],
  },
  Talk: "Calls everyone 'passenger'.",
};

/** Open an address and wait for the book to lie still. */
export async function open(page: Page, address = `/#/${story}`, number?: number) {
  await page.goto(address);
  await still(page, number);
}

/** Write a turn in the quill and send it. */
export async function write(page: Page, words: string) {
  await quill(page).fill(words);
  await quill(page).press("Enter");
}

/** Write a turn and wait for its page, `number`, to settle. */
export async function turn(page: Page, words: string, number: number) {
  await expect(quill(page)).toBeEnabled();
  await write(page, words);
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await still(page, number);
}
