// The same story open in two tabs (#324): the first still shows an old page once the second has played on. It must not
// tear out a page its reader never saw, nor write after one: it is told so, and shows the story as it is now.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, BrowserContext, Page } from "@playwright/test";
import { fork, still, viewOf, write } from "./helpers.js";

async function turn(page: Page, words: string, number: number) {
  await expect(page.locator("#input")).toBeEnabled();
  await write(page, words);
  await expect(page.locator("#input")).toHaveValue(""); // the page is stored
  await still(page, number);
}

/** A story of its own, and its first tab still showing page 1 after the second has written page 2. */
async function behind(context: BrowserContext, request: APIRequestContext) {
  const id = await fork(request, 0);
  const [first, second] = [await context.newPage(), await context.newPage()];
  await first.goto(`/#/${id}`);
  await turn(first, "page one, from the first tab", 1);
  await second.goto(`/#/${id}`);
  await expect(second.locator("#book")).toHaveAttribute("data-page", "1");
  await turn(second, "page two, from the second tab", 2);
  const pages = async () => (await viewOf<{ Pages: { Input: string }[] }>(request, id)).Pages.slice(1).map((page) => page.Input);
  return { first, pages };
}

const played = ["page one, from the first tab", "page two, from the second tab"];

test("a page the tab never showed is not torn out from it", async ({ context, request }) => {
  const { first, pages } = await behind(context, request);
  first.on("dialog", (dialog) => void dialog.accept());
  await expect(first.locator("#undo")).toBeVisible();
  await first.locator("#undo").click();
  await expect(first.locator("#status")).toContainText("moved on");
  await expect(first.locator("#book")).toHaveAttribute("data-page", "2");
  expect(await pages()).toEqual(played);
});

test("a turn from a tab that is behind is not taken, and its words are kept", async ({ context, request }) => {
  const { first, pages } = await behind(context, request);
  await expect(first.locator("#input")).toBeEnabled();
  await first.locator("#input").fill("another page two");
  await first.locator("#input").press("Enter");
  await expect(first.locator("#status")).toContainText("moved on");
  await expect(first.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(first.locator("#input")).toHaveValue("another page two");
  expect(await pages()).toEqual(played);
  await turn(first, "page three, from the first tab", 3);
  expect(await pages()).toEqual([...played, "page three, from the first tab"]);
});
