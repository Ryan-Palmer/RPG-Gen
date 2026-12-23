// The same story open in two tabs (#324): the first still shows an old page once the second has played on. It must not
// tear out a page its reader never saw, nor write after one: it is told so, and shows the story as it is now.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, BrowserContext, Page } from "@playwright/test";

async function turn(page: Page, words: string, number: number) {
  await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  await page.locator("#input").fill(words);
  await page.locator("#input").press("Enter");
  await expect(page.locator("#input")).toHaveValue("", { timeout: 20_000 }); // the page is stored
  await expect(page.locator("#book")).toHaveAttribute("data-page", String(number), { timeout: 20_000 });
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still", { timeout: 20_000 });
}

/** A new story, and its first tab still showing page 1 after the second has written page 2. */
async function behind(context: BrowserContext, request: APIRequestContext) {
  const begun = await request.post("/api/stories", { data: { Tale: "canned" } });
  await begun.body(); // the stream ends once the opening is stored and its picture drawn
  const story = begun.headers()["x-story-id"]!;
  const [first, second] = [await context.newPage(), await context.newPage()];
  await first.goto(`/#/${story}`);
  await turn(first, "page one, from the first tab", 1);
  await second.goto(`/#/${story}`);
  await expect(second.locator("#book")).toHaveAttribute("data-page", "1");
  await turn(second, "page two, from the second tab", 2);
  const pages = async () => {
    const view = (await (await request.get(`/api/stories/${story}`)).json()) as { Pages: { Input: string }[] };
    return view.Pages.slice(1).map((page) => page.Input);
  };
  return { first, pages };
}

const played = ["page one, from the first tab", "page two, from the second tab"];

test("a page the tab never showed is not torn out from it", async ({ context, request }) => {
  const { first, pages } = await behind(context, request);
  first.on("dialog", (dialog) => void dialog.accept());
  await expect(first.locator("#undo")).toBeVisible({ timeout: 20_000 });
  await first.locator("#undo").click();
  await expect(first.locator("#status")).toContainText("moved on");
  await expect(first.locator("#book")).toHaveAttribute("data-page", "2");
  expect(await pages()).toEqual(played);
});

test("a turn from a tab that is behind is not taken, and its words are kept", async ({ context, request }) => {
  const { first, pages } = await behind(context, request);
  await expect(first.locator("#input")).toBeEnabled({ timeout: 20_000 });
  await first.locator("#input").fill("another page two");
  await first.locator("#input").press("Enter");
  await expect(first.locator("#status")).toContainText("moved on");
  await expect(first.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(first.locator("#input")).toHaveValue("another page two");
  expect(await pages()).toEqual(played);
  await turn(first, "page three, from the first tab", 3);
  expect(await pages()).toEqual([...played, "page three, from the first tab"]);
});
