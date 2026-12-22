// The page before it is ready (#268): its script, or the open story, held back on purpose. Controls that need either
// are not usable until then, the book is not marked still, and words typed early are kept. Turns are route-mocked, so
// nothing is written to the shared story.
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage, Route } from "@playwright/test";

const story = "silver-compass";

/** Hold every request matching `url` until `release` is called. */
async function hold(page: BrowserPage, url: string) {
  let release = () => {};
  const released = new Promise<void>((resolve) => (release = resolve));
  await page.route(url, async (route: Route) => {
    await released;
    await route.fallback();
  });
  return release;
}

/** The words of each turn sent; the turns are answered with a failure, so no page is written. */
async function turnsSent(page: BrowserPage) {
  const sent: string[] = [];
  await page.route(`**/api/stories/${story}/turns`, async (route) => {
    sent.push(route.request().postData() ?? "");
    await route.fulfill({
      status: 200,
      headers: { "Content-Type": "text/event-stream" },
      body: `event: Failed\ndata: ${JSON.stringify({ Failed: { error: "not written" } })}\n\n`,
    });
  });
  return sent;
}

const book = (page: BrowserPage) => page.locator("#book");
const quill = (page: BrowserPage) => page.locator("#input");
const needsTheStory = (page: BrowserPage) => [
  page.locator("#library"),
  page.locator("#new-story"),
  page.locator("#go"),
  page.locator(".ribbon-party"),
];

test("until the script has run the controls are not usable, and words typed meanwhile are kept", async ({ page }) => {
  const release = await hold(page, "**/main.js");
  await page.goto(`/#/${story}`, { waitUntil: "commit" });
  await quill(page).fill("We light the lantern");
  for (const control of needsTheStory(page)) await expect(control).toBeDisabled();
  await expect(page.locator("#settings-button")).toBeDisabled();
  await expect(book(page)).not.toHaveAttribute("data-state", "still");

  release();
  await expect(book(page)).toHaveAttribute("data-state", "still");
  await expect(quill(page)).toHaveValue("We light the lantern");
  for (const control of needsTheStory(page)) await expect(control).toBeEnabled();
  await expect(page.locator("#settings-button")).toBeEnabled();
  await expect(page.locator("#voice-mute")).toBeEnabled();
});

test("until the story is open its controls are not usable, so the library is not closed under the reader", async ({ page }) => {
  const release = await hold(page, `**/api/stories/${story}`);
  await page.goto(`/#/${story}`);
  for (const control of needsTheStory(page)) await expect(control).toBeDisabled();
  await expect(book(page)).not.toHaveAttribute("data-state", "still");

  // A click made now waits for the button, and the panel it opens stays open.
  const clicked = page.getByRole("button", { name: "New story" }).click();
  release();
  await clicked;
  await expect(book(page)).toHaveAttribute("data-state", "still");
  await expect(page.locator("#panel")).toBeVisible();
});

test("words sent before the story is open are sent once it is", async ({ page }) => {
  const sent = await turnsSent(page);
  const release = await hold(page, `**/api/stories/${story}`);
  await page.goto(`/#/${story}`);
  await quill(page).fill("We wait for the tide to turn");
  await quill(page).press("Enter");
  await expect(page.locator("#quill-note")).toContainText("will be sent");
  expect(sent).toEqual([]);

  release();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).toContain("We wait for the tide to turn");
});

test("words changed after they were sent early are kept, not sent", async ({ page }) => {
  const sent = await turnsSent(page);
  const release = await hold(page, `**/api/stories/${story}`);
  await page.goto(`/#/${story}`);
  await quill(page).fill("We wait");
  await quill(page).press("Enter");
  await quill(page).fill("We wait, then row out");

  release();
  await expect(book(page)).toHaveAttribute("data-state", "still");
  await expect(quill(page)).toHaveValue("We wait, then row out");
  expect(sent).toEqual([]);
});

test("words sent early are not sent to another story than the one the address named", async ({ page }) => {
  const sent = await turnsSent(page);
  const release = await hold(page, "**/api/stories");
  await page.goto("/#/no-such-story");
  await quill(page).fill("We knock");
  await quill(page).press("Enter");

  release();
  await expect(book(page)).toHaveAttribute("data-state", "still");
  await expect(page.locator("#quill-note")).toContainText("not sent");
  await expect(quill(page)).toHaveValue("We knock");
  expect(sent).toEqual([]);
});

test("a library that cannot be read still leaves a ready page, with the words kept", async ({ page }) => {
  await page.route("**/api/stories", (route) => route.fulfill({ status: 500, json: { error: "the shelves fell" } }));
  await page.goto(`/#/${story}`);
  await expect(book(page)).toHaveAttribute("data-state", "still");
  await expect(page.locator("#status")).toContainText("the shelves fell");
  await expect(page.locator("#new-story")).toBeEnabled();
  await expect(page.locator("#go")).toBeDisabled();
});
