// A book can be deleted from the shelf, after a question; the open one is closed and not asked for again. The canned
// story is shared, so only other tellings of it are deleted here. With RPGGEN_SCREENS=1, the shelf on a wide screen and
// on a phone.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page } from "@playwright/test";
import { open, shot, story } from "./helpers.js";

async function tell(request: APIRequestContext): Promise<string> {
  const response = await request.post(`/api/stories/${story}/fork`, { data: { Page: 2 } });
  expect(response.status()).toBe(201);
  return ((await response.json()) as { Id: string }).Id;
}

async function toShelf(page: Page) {
  await page.getByRole("button", { name: "Library" }).click();
  await page.locator('[data-to="shelves"]').click();
}

/** Press Delete under the book and answer the question; the question's words. */
async function pressDelete(page: Page, id: string, yes: boolean): Promise<string> {
  let asked = "";
  page.once("dialog", (dialog) => {
    asked = dialog.message();
    void (yes ? dialog.accept() : dialog.dismiss());
  });
  await page.locator(`[data-delete="${id}"]`).click();
  return asked;
}

test("deleting a book asks first; the open one is closed and forgotten", async ({ page, request }) => {
  const id = await tell(request);
  await open(page, `/#/${id}/2`);
  await page.locator("#input").fill("Words never sent");
  await toShelf(page);
  const volume = page.locator(`.volume[data-story="${id}"]`);
  await expect(volume).toBeVisible();

  // No: nothing changes.
  const asked = await pressDelete(page, id, false);
  expect(asked).toContain('Delete "The Silver Compass, another telling"');
  expect(asked).toContain("pages, pictures and voices go too");
  expect(asked).toContain("cannot be brought back");
  await expect(volume).toBeVisible();
  await expect(page.locator("#story-title")).toHaveText("The Silver Compass, another telling");
  await shot(page, "shelf-delete", 500);

  // The page never asks the server for the deleted story again.
  const after: string[] = [];
  page.on("request", (sent) => sent.url().includes(id) && !sent.url().endsWith("/delete") && after.push(sent.url()));
  await pressDelete(page, id, true);
  await expect(volume).toHaveCount(0);
  await expect(page.locator(`.volume[data-story="${story}"]`)).toBeVisible();
  await expect(page.locator("#story-title")).toHaveText("RPGGen");
  await expect(page.locator("#book")).toHaveClass(/closed/);
  await expect(page.locator("#input")).toHaveValue("");
  expect(new URL(page.url()).hash).toBe("");
  expect((await request.get(`/api/stories/${id}`)).status()).toBe(404);

  await page.reload();
  await expect(page.locator("#panel")).toBeVisible();
  await expect(page.locator("#status")).not.toHaveClass(/error/);
  expect(after).toEqual([]);
});

test("another book is deleted while the open one stays, on a phone", async ({ page, request }) => {
  await page.setViewportSize({ width: 375, height: 812 });
  const id = await tell(request);
  await open(page, `/#/${story}/2`);
  await toShelf(page);

  const button = page.locator(`[data-delete="${id}"]`);
  await button.scrollIntoViewIfNeeded();
  const [box, book] = [await button.boundingBox(), await page.locator(`.volume[data-story="${id}"]`).boundingBox()];
  expect(box!.x).toBeGreaterThanOrEqual(0);
  expect(box!.x + box!.width).toBeLessThanOrEqual(375);
  expect(box!.y).toBeGreaterThanOrEqual(book!.y + book!.height);
  await shot(page, "shelf-delete-phone", 500);

  await pressDelete(page, id, true);
  await expect(button).toHaveCount(0);
  await expect(page.locator("#panel-note")).toContainText("is gone");
  await expect(page.locator("#story-title")).toHaveText("The Silver Compass");
  await expect(page).toHaveURL(new RegExp(`#/${story}/2$`));
});
