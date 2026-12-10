// The tale ends when the whole party is dead (#126), against the fake engine: words about an avalanche kill every party
// member by Core's rules. The page closes the book under the last page and offers tear-out and fork in place of the
// quill; the server refuses a new turn; tear-out and fork still work, so the reader can go back.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";

/** A new story from the fake engine's tale (its opening is the canned story's: Mira and Bram at the cliff foot). */
async function newStory(request: APIRequestContext): Promise<string> {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  expect(response.ok()).toBeTruthy();
  await response.body(); // the opening's events, streamed to the end
  const id = response.headers()["x-story-id"];
  expect(id).toBeTruthy();
  return id!;
}

const right = (page: BrowserPage) => page.locator("#right-page");

/** Write a turn in the quill and wait for its page to settle. */
async function turn(page: BrowserPage, words: string, number: number) {
  await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  await page.locator("#input").fill(words);
  await page.locator("#input").press("Enter");
  await expect(right(page).locator(".live")).toHaveCount(0, { timeout: 20_000 });
  await expect(page.locator("#book")).toHaveAttribute("data-page", String(number));
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
}

test("the whole party dead ends the tale: a closing line, tear-out and fork in place of the quill, no new turn", async ({ page, request }) => {
  const id = await newStory(request);
  await page.goto(`/#/${id}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await expect(page.locator("#tale-end")).toBeHidden();
  await expect(right(page).locator(".tale-end-line")).toHaveCount(0);

  await turn(page, "We walk along the shore", 1);
  await expect(page.locator("#tale-end")).toBeHidden();
  await expect(page.locator("#input")).toBeVisible();

  // The avalanche kills Mira and Bram: the closing line is under the last page, and the quill has gone.
  await turn(page, "An avalanche thunders down the pass", 2);
  await expect(right(page).locator(".tale-end-line")).toHaveText("Here the tale ends.");
  await expect(page.locator("#tale-end")).toBeVisible();
  await expect(page.locator("#quill-row")).toBeHidden();
  await expect(page.locator("#input")).toBeHidden();
  await expect(page.locator("#where")).toHaveText("The tale has ended");
  await expect(page.locator("#end-undo")).toBeVisible();
  await expect(page.locator("#end-fork")).toBeVisible();

  const view = (await (await request.get(`/api/stories/${id}`)).json()) as { Ended: boolean; Party: { Life: string }[] };
  expect(view.Ended).toBe(true);
  expect(view.Party.map((member) => member.Life)).toEqual(["dead", "dead"]);

  // The server refuses a turn on it, with a clear message, and writes no page.
  const refused = await request.post(`/api/stories/${id}/turns`, { data: { Input: "Mira looks around" } });
  expect(refused.status()).toBe(409);
  expect(((await refused.json()) as { error: string }).error).toContain("the tale has ended");
  const after = (await (await request.get(`/api/stories/${id}`)).json()) as { Pages: unknown[] };
  expect(after.Pages).toHaveLength(3);

  // An earlier page is read with the usual quill line, and the closing line is only on the last page.
  await page.locator("#previous").click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await expect(page.locator("#tale-end")).toBeHidden();
  await expect(right(page).locator(".tale-end-line")).toHaveCount(0);
  await page.locator("#latest").click();
  await expect(page.locator("#tale-end")).toBeVisible();

  // Tear-out goes back a page: the party lives again and the quill returns.
  page.once("dialog", (dialog) => void dialog.accept());
  await page.locator("#end-undo").click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await expect(page.locator("#tale-end")).toBeHidden();
  await expect(page.locator("#input")).toBeEnabled();
  await expect(right(page).locator(".tale-end-line")).toHaveCount(0);

  // The avalanche again, then a fork from the page before the last: a new telling with the party alive.
  await turn(page, "Another avalanche", 2);
  await expect(page.locator("#tale-end")).toBeVisible();
  await page.locator("#end-fork").click();
  await expect(page).toHaveURL(new RegExp(`#/(?!${id}/)[a-z0-9-]+/1$`));
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await expect(page.locator("#tale-end")).toBeHidden();
  await expect(page.locator("#input")).toBeEnabled();
});

test("once the tale has ended the quill is disabled and no moves are asked for (#153)", async ({ page, request }) => {
  const id = await newStory(request);
  const fell = await request.post(`/api/stories/${id}/turns`, { data: { Input: "An avalanche thunders down the pass" } });
  expect(fell.ok()).toBeTruthy();
  await fell.body(); // the page, its picture
  const asked: string[] = [];
  page.on("request", (sent) => {
    if (sent.url().includes("/suggestions")) asked.push(sent.url());
  });

  await page.clock.install();
  await page.goto(`/#/${id}`);
  await expect(page.locator("#tale-end")).toBeVisible();
  await page.getByRole("button", { name: "Settings" }).click();
  await page.getByLabel("Offer three moves when I pause").check();
  await expect(page.locator("html")).toHaveAttribute("data-suggest", "on");
  await page.keyboard.press("Escape");

  await expect(page.locator("#input")).toBeDisabled();
  await page.clock.fastForward(20_000); // well past the pause the page waits before asking
  await page.waitForTimeout(300);
  expect(asked).toEqual([]);
});
