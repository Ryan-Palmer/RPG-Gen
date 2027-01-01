// What a walk through the whole page found on 31 December (#582): words that stay on when they should not, and buttons
// and lines that something else covers.
import { expect, test } from "@playwright/test";
import { asTheyAre, fork, hold, newStory, open, still, turn, write } from "./helpers.js";

const status = "#status";

test("the DM's card lies beside the book, not over its Trade button", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "We go into Hesper Pell's shop", 1);
  const offer = page.locator(".trader-here button");
  await expect(offer).toBeVisible();
  await write(page, "/ask How far is the tower?");
  const card = page.locator("#table-talk");
  await expect(card.locator(".table-talk-item:not(.pending)")).toBeVisible();
  for (const [width, height] of [[1440, 900], [1280, 720], [1920, 1080]] as const) {
    await page.setViewportSize({ width, height });
    // Left of the book on a wide window, right of it on another.
    const clear = async () => {
      const [lies, left, right] = [(await card.boundingBox())!, (await page.locator("#left-page").boundingBox())!, (await page.locator("#right-page").boundingBox())!];
      return lies.x + lies.width <= left.x || lies.x >= right.x + right.width;
    };
    await expect.poll(clear).toBe(true);
    const box = (await card.boundingBox())!;
    expect(box.width).toBeGreaterThan(160);
    expect(box.x + box.width).toBeLessThanOrEqual(width);
  }
  await offer.click();
  await expect(page.locator("#trade")).toBeVisible();
});

test("a deal the trader cannot make: the button and the trader say so, and a note goes with its thing", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "We go into Hesper Pell's shop", 1);
  await page.locator(".trader-here button").click();
  const trade = page.locator("#trade");
  const about = trade.locator(".sheet.left .about");
  await trade.locator(".sheet.left .good", { hasText: "Pilot's Glass" }).click();
  await expect(about).toContainText("One lens is cracked");
  await expect(trade.locator(".act.offer")).toHaveText("Not enough gold");
  await trade.locator(".sheet.right .good.gear:not([disabled])").first().click(); // treasure is not sold for gear
  await expect(trade.locator("[data-part=verdict]")).toContainText("not for gear");
  await expect(trade.locator(".act.offer")).toHaveText("No deal");
  await expect(trade.locator(".sheet.left .speech")).not.toContainText("Shake on it");
  await expect(about).toContainText("One lens is cracked"); // it is on the counter still
  await trade.locator(".chip", { hasText: "Pilot's Glass" }).click();
  await expect(about).toContainText("Lay a thing in a double frame");
});

test("a deal is in view on the page when the counter is left", async ({ page, request }) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "We go into Hesper Pell's shop", 1);
  await page.locator(".trader-here button").click();
  await page.locator("#trade .good", { hasText: "Rope" }).first().click();
  await page.locator("#trade .act.offer").click();
  await expect(page.getByRole("button", { name: "Undo the last deal" })).toBeVisible();
  await page.locator("#trade .act.leave").click();
  await expect(page.locator("#right-page .ledger")).toBeInViewport({ ratio: 0.95 });
});

test("on a short phone a whole row of goods is in view with a thing on the counter", async ({ page, request }) => {
  await page.setViewportSize({ width: 390, height: 664 });
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "We go into Hesper Pell's shop", 1);
  await page.locator(".trader-here button").click();
  await page.locator("#trade .good", { hasText: "Rope" }).first().click();
  await expect(page.locator("#trade [data-part=verdict]")).toHaveText("A fair price");
  const [row, shelves] = [page.locator("#trade .sheet.left .good").first(), page.locator("#trade .sheet.left .goods")];
  expect((await shelves.boundingBox())!.height).toBeGreaterThan((await row.boundingBox())!.height);
});

test("words refused for another tab's page: it is said so, that page gets its picture, and a tear-out ends the notice", async ({ context, request }) => {
  const id = await fork(request, 0);
  const [first, second] = [await context.newPage(), await context.newPage()];
  for (const tab of [first, second]) await open(tab, `/#/${id}`, 0);
  // A page takes the real storyteller far longer than the first tab's look after the refusal.
  let written = false;
  await first.route(`**/api/stories/${id}`, async (route) => {
    const response = await route.fetch();
    const view = await response.json();
    if (!written) view.Pages.splice(1);
    await route.fulfill({ response, json: view });
  });
  // The server has taken it before the first tab writes: a tab sends its words only once the leaf has turned.
  const taken = second.waitForResponse((response) => response.url().endsWith("/turns"));
  await write(second, "page one, from the second tab");
  expect((await taken).status()).toBe(200);
  await write(first, "page one, from the first tab");
  await expect(first.locator("#input")).toBeEnabled();
  await expect(first.locator("#book")).toHaveAttribute("data-page", "0");
  written = true;
  await expect(first.locator(status)).toHaveText("The story has moved on in another tab. Your words are kept.");
  await still(first, 1);
  await expect(first.locator("#input")).toHaveValue("page one, from the first tab");
  await expect(first.locator("#left-page .plate-frame img")).toBeVisible();
  first.on("dialog", (dialog) => void dialog.accept());
  await first.locator("#undo").click();
  await still(first, 0);
  await expect(first.locator(status)).toHaveText("");
});

test("words refused because another tab's page ended the tale are shown: the quill has gone", async ({ context, request }) => {
  const id = await fork(request, 0);
  const [first, second] = [await context.newPage(), await context.newPage()];
  for (const tab of [first, second]) await open(tab, `/#/${id}`, 0);
  const taken = second.waitForResponse((response) => response.url().endsWith("/turns"));
  await write(second, "and they lived happily ever after");
  expect((await taken).status()).toBe(200);
  await write(first, "We look for the lost ring");
  await expect(first.locator(status)).toHaveText('The tale has ended in another tab. Your words were not used: "We look for the lost ring"');
});

test("a chosen tale has its own title while its opening is written", async ({ page }) => {
  await open(page);
  await page.click("#new-story");
  await page.locator('[data-to="lands"]').click();
  await page.locator(".tale", { hasText: "The Vale of Tamsin" }).getByRole("button").click();
  const opening = await hold(page, "**/api/stories");
  await asTheyAre(page);
  await expect(page.locator("#story-title")).toHaveText("The Vale of Tamsin");
  opening.release();
  await expect(page.locator("#input")).toBeEnabled();
});
