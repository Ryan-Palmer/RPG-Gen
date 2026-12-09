// "Tell it another way from here" (#36): the Journal forks the story at a page into a new volume, which opens there,
// and the library shows the fork beside its parent.
import { expect, test } from "@playwright/test";

const story = "silver-compass";

test("a Journal entry forks the story, the fork opens at that page and the library marks it", async ({ page, request }) => {
  await page.goto(`/#/${story}/5`);
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await page.getByRole("button", { name: "Journal" }).click();
  await page.locator('[data-fork="2"]').click();

  // The new story opens at the page forked from.
  await expect(page).toHaveURL(/#\/(?!silver-compass\/)[a-z0-9-]+\/2$/);
  const forkId = new URL(page.url()).hash.split("/")[1]!;
  await expect(page.locator("#story-title")).toHaveText("The Silver Compass, another telling");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(page.locator("#panel")).toBeHidden();

  // It holds pages 0..2 only, and links to its parent; the parent is untouched.
  const forked = (await (await request.get(`/api/stories/${forkId}`)).json()) as { Pages: unknown[]; Header: { Parent: { Story: string; Page: number } } };
  expect(forked.Pages).toHaveLength(3);
  expect(forked.Header.Parent).toEqual({ Story: story, Page: 2 });
  const parent = (await (await request.get(`/api/stories/${story}`)).json()) as { Pages: unknown[] };
  expect(parent.Pages.length).toBeGreaterThan(3);

  // The library shows the fork right after its parent, marked.
  await page.getByRole("button", { name: "Library" }).click();
  const volumes = page.locator(".volume");
  const ids = await volumes.evaluateAll((buttons) => buttons.map((button) => (button as HTMLElement).dataset.story));
  expect(ids.indexOf(forkId)).toBe(ids.indexOf(story) + 1);
  await expect(page.locator(`.volume.fork[data-story="${forkId}"] .volume-parent`)).toContainText("Another telling of The Silver Compass, from page 2");
});
