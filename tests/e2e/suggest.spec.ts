// Suggested moves under the quill (#43) against the fake engine: off by default (no request at all), turned on in the
// reader settings, three chips after a pause, a chip filling the quill without sending it, and no request while a turn
// is being written. The page's clock is faked, so the pause is skipped rather than waited out.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

/** Screenshots for review in tests/e2e/screens/, only with RPGGEN_SCREENS=1 (as book.spec.ts). */
const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");
const takeScreens = process.env.RPGGEN_SCREENS === "1";

const story = "silver-compass";
/** web/src/suggest.ts `hesitation`, with room to spare. */
const pause = 7_000;

/** The fake engine's moves (FakeEngine.suggestions). */
const moves = {
  bold: "Climb down the cliff face to the ledge",
  careful: "Search the clifftop for tracks before moving on",
  strange: "Ask the wind where the compass went",
};

async function pageCount(request: APIRequestContext): Promise<number> {
  const response = await request.get(`/api/stories/${story}`);
  expect(response.ok()).toBeTruthy();
  return ((await response.json()) as { Pages: unknown[] }).Pages.length;
}

const quill = (page: BrowserPage) => page.locator("#input");
const chips = (page: BrowserPage) => page.locator("#quill-suggestions .suggestion-chip");

/** Every request for suggestions the page makes. */
function asked(page: BrowserPage): string[] {
  const urls: string[] = [];
  page.on("request", (request) => {
    if (request.url().includes("/suggestions")) urls.push(request.url());
  });
  return urls;
}

/** Open the story on its latest page with the quill free; the page's clock is faked from the start. */
async function open(page: BrowserPage, request: APIRequestContext) {
  const count = await pageCount(request);
  await page.clock.install();
  await page.goto(`/#/${story}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", String(count - 1));
  await expect(quill(page)).toBeEnabled();
  return count;
}

async function turnOn(page: BrowserPage) {
  await page.getByRole("button", { name: "Settings" }).click();
  await expect(page.getByRole("radio", { name: "Off", exact: true })).toBeChecked(); // off by default
  await page.getByLabel("Offer three moves when I pause").check();
  await expect(page.locator("html")).toHaveAttribute("data-suggest", "on");
  await page.keyboard.press("Escape");
}

test.describe("suggested moves under the quill", () => {
  test("off by default: no chips and no request, however long the reader pauses", async ({ page, request }) => {
    const urls = asked(page);
    await open(page, request);
    await expect(page.locator("html")).toHaveAttribute("data-suggest", "off");
    await page.clock.fastForward(pause * 3);
    await expect(page.locator("#quill-suggestions")).toBeHidden();
    expect(urls).toEqual([]);
  });

  test("turned on: three chips after a pause; a chip fills the quill and the reader still sends it", async ({ page, request }) => {
    const urls = asked(page);
    const count = await open(page, request);
    await turnOn(page);

    // Typing is not hesitating: no request while the quill holds words.
    await quill(page).fill("We wait");
    await page.clock.fastForward(pause);
    expect(urls).toEqual([]);
    await quill(page).fill("");

    await page.clock.fastForward(pause);
    await expect(chips(page)).toHaveCount(3);
    await expect(page.getByRole("group", { name: "Suggested moves" })).toBeVisible();
    await expect(chips(page).nth(0)).toContainText(moves.bold);
    await expect(chips(page).nth(1)).toContainText(moves.careful);
    await expect(chips(page).nth(2)).toContainText(moves.strange);
    await expect(chips(page).nth(0).locator(".suggestion-kind")).toHaveText("bold");
    if (takeScreens) await page.screenshot({ path: path.join(screens, "suggested-moves.png") });
    expect(urls).toHaveLength(1);

    // A chip fills the quill (replacing its words); nothing is sent.
    await quill(page).fill("half a thought");
    await chips(page).nth(1).click();
    await expect(quill(page)).toHaveValue(moves.careful);
    await expect(quill(page)).toBeFocused();
    expect(await pageCount(request)).toBe(count);

    // Another pause on the same page asks nothing more.
    await page.clock.fastForward(pause * 2);
    expect(urls).toHaveLength(1);

    // The reader sends it: the chips go, and no request goes out while the page is written.
    await quill(page).press("Enter");
    await expect(quill(page)).toBeDisabled();
    await expect(page.locator("#quill-suggestions")).toBeHidden();
    await page.clock.fastForward(pause * 2);
    expect(urls).toHaveLength(1);

    // The new page is written with the move as its words, never a suggestion of its own.
    await expect(page.locator("#book")).toHaveAttribute("data-page", String(count), { timeout: 20_000 });
    await expect(quill(page)).toBeEnabled({ timeout: 20_000 });
    const view = (await (await request.get(`/api/stories/${story}`)).json()) as { Pages: { Input: string }[] };
    expect(view.Pages.at(-1)?.Input).toBe(moves.careful);
    expect(JSON.stringify(view)).not.toContain(moves.bold);

    // A new page: after another pause, moves for it.
    await page.clock.fastForward(pause);
    await expect(chips(page)).toHaveCount(3);
    expect(urls).toHaveLength(2);
  });

  test("turned off again: the chips go and the choice survives a reload", async ({ page, request }) => {
    const urls = asked(page);
    await open(page, request);
    await turnOn(page);
    await page.clock.fastForward(pause);
    await expect(chips(page)).toHaveCount(3);

    await page.reload();
    await expect(quill(page)).toBeEnabled();
    await page.getByRole("button", { name: "Settings" }).click();
    await expect(page.getByLabel("Offer three moves when I pause")).toBeChecked();
    await page.getByRole("radio", { name: "Off", exact: true }).check();
    await expect(page.locator("html")).toHaveAttribute("data-suggest", "off");
    await page.keyboard.press("Escape");
    const before = urls.length;
    await page.clock.fastForward(pause * 2);
    await expect(page.locator("#quill-suggestions")).toBeHidden();
    expect(urls).toHaveLength(before);
  });
});
