// The book's map (#340) behind the Places ribbon, against the fake engine: what is drawn, a place's slip, and setting out.
import path from "node:path";
import { fileURLToPath } from "node:url";
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";

const story = "silver-compass";
const screens = process.env.RPGGEN_SCREENS === "1" ? path.join(path.dirname(fileURLToPath(import.meta.url)), "screens") : "";
const panel = (page: BrowserPage) => page.locator("#panel");

async function openMap(page: BrowserPage, id: string) {
  await page.goto(`/#/${id}`);
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await page.getByRole("button", { name: "Places" }).click();
  await expect(panel(page).locator(".map-sheet")).toBeVisible();
}

/** No two names touch, and the party's figures stand on none. */
async function clear(page: BrowserPage) {
  const touching = await panel(page).evaluate((element) => {
    const boxes = [...element.querySelectorAll(".map-label:not([font-size]), .map-party")].map((one) => one.getBoundingClientRect());
    return boxes.flatMap((one, index) =>
      boxes.slice(index + 1).filter((other) => one.left < other.right && other.left < one.right && one.top < other.bottom && other.top < one.bottom),
    ).length;
  });
  expect(touching).toBe(0);
}

test("the map shows where the party has been, and a slip tells of a place", async ({ page }) => {
  await openMap(page, story);
  const map = panel(page);
  await expect(map.locator(".map-title")).toHaveText("The Silver Compass");
  await expect(map.locator(".map-spot")).toHaveCount(2);
  await expect(map.locator(".map-spot.here")).toHaveCount(1);
  await expect(map.locator(".map-road.walked")).toHaveCount(1);
  await expect(map.locator(".map-party")).toHaveCount(1);
  await clear(page);

  const slip = map.locator(".map-slip");
  await expect(slip).toBeHidden();
  await map.locator(".map-spot:not(.here)").click();
  await expect(slip.locator(".map-slip-name")).toBeVisible();
  await expect(slip.locator(".map-when")).toContainText("We were here on page");
  await expect(slip.locator(".map-ways li")).not.toHaveCount(0);
  await expect(slip.locator(".map-go")).toHaveText("Go back there");

  // The place the party is at offers no way to itself.
  await map.locator(".map-spot.here").click();
  await expect(slip.locator(".map-when")).toContainText("We are here");
  await expect(slip.locator(".map-go")).toHaveCount(0);

  // A page number opens that page.
  await slip.locator(".map-page").first().click();
  await expect(map).toBeHidden();
});

test("the map by keyboard: Enter opens a slip, Escape puts it away, then the map", async ({ page }) => {
  await openMap(page, story);
  const other = panel(page).locator(".map-spot:not(.here)");
  await other.focus();
  await page.keyboard.press("Enter");
  await expect(panel(page).locator(".map-go")).toBeFocused();
  await page.keyboard.press("Escape");
  await expect(panel(page).locator(".map-slip")).toBeHidden();
  await expect(other).toBeFocused();
  await page.keyboard.press("Escape");
  await expect(panel(page)).toBeHidden();
});

test("Go back there takes a turn", async ({ page, request }) => {
  const made = await request.post("/api/stories", { data: { Tale: "canned" } });
  await made.body();
  const id = made.headers()["x-story-id"]!;
  await (await request.post(`/api/stories/${id}/turns`, { data: { Input: "We walk along the shore to the old ferry landing." } })).body();

  await openMap(page, id);
  await panel(page).locator(".map-spot.visited:not(.here)").click();
  const name = await panel(page).locator(".map-slip-name").textContent();
  await panel(page).locator(".map-go").click();
  await expect(panel(page)).toBeHidden();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2", { timeout: 20_000 });
  await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
  const view = (await (await request.get(`/api/stories/${id}`)).json()) as { Pages: { Input: string }[] };
  expect(view.Pages.at(-1)!.Input).toBe(`We go back to ${name}.`);
});

test("what the party believes: the journal's top line, the red ring, and both crossed out when they know better (#337)", async ({ page, request }) => {
  const made = await request.post("/api/stories", { data: { Tale: "canned" } });
  await made.body();
  const id = made.headers()["x-story-id"]!;
  const turn = async (words: string) => (await request.post(`/api/stories/${id}/turns`, { data: { Input: words } })).body();
  const journal = async () => {
    await page.goto(`/#/${id}`);
    await page.reload();
    await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
    await page.getByRole("button", { name: "Journal" }).click();
  };
  await journal();
  await expect(panel(page).locator(".belief")).toHaveCount(0);

  await turn("We ask about the prophecy.");
  await journal();
  const first = "We think we must get the lamp oil back from the ferrymen, at The Ferry House.";
  await expect(panel(page).locator(".belief-now")).toHaveText(first);
  await expect(panel(page).locator(".belief-told")).toHaveText("We worked it out.");
  if (screens) await panel(page).screenshot({ path: `${screens}/belief-journal.png` });
  await page.keyboard.press("Escape");
  await page.getByRole("button", { name: "Places" }).click();
  const ferry = panel(page).locator(".map-spot.heard");
  await expect(ferry.locator(".map-chalk:not(.old)")).toHaveCount(1);
  await expect(panel(page).locator(".map-chalk")).toHaveCount(1);
  await clear(page);
  await ferry.click();
  await expect(panel(page).locator(".map-belief")).toHaveText(first);
  if (screens) await panel(page).screenshot({ path: `${screens}/belief-map.png` });

  await turn("We see that we were mistaken.");
  await journal();
  await expect(panel(page).locator(".belief-now")).toHaveText("We think we must find out who is burning the oil, somewhere we have not been.");
  await expect(panel(page).locator(".belief-told")).toHaveText("We saw it at The Ferry House.");
  await expect(panel(page).locator(".belief-before s")).toHaveText(first);
  if (screens) await panel(page).screenshot({ path: `${screens}/belief-journal-turned.png` });
  await page.keyboard.press("Escape");
  await page.getByRole("button", { name: "Places" }).click();
  await expect(panel(page).locator(".map-chalk.old")).toHaveCount(1);
  await expect(panel(page).locator(".map-chalk")).toHaveCount(1);
  if (screens) await panel(page).screenshot({ path: `${screens}/belief-map-turned.png` });
});

test("on a phone the sheet slides, with the slip under it", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await openMap(page, story);
  const map = panel(page);
  await expect(map.locator(".map-slip .map-when")).toContainText("We are here");
  await expect(map.locator(".map-spot.here")).toBeInViewport();
  const [pane, slip] = await Promise.all([map.locator(".map-pane").boundingBox(), map.locator(".map-slip").boundingBox()]);
  expect(slip!.y).toBeGreaterThanOrEqual(pane!.y + pane!.height - 1);
  await clear(page);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
});

test("a map of two sheets: the reader turns between them, and a way leads from one to the other", async ({ page }) => {
  // The fake story knows two places: the server's answer is changed so that the other one stands on a second sheet.
  await page.route(`**/api/stories/${story}`, async (route) => {
    const response = await route.fetch();
    const view = await response.json();
    view.Map.Places.find((place: { Here: boolean }) => !place.Here).At.Sheet = 2;
    view.Map.Roads = [];
    await route.fulfill({ response, json: view });
  });
  await openMap(page, story);
  const map = panel(page);
  await expect(map.locator(".map-which")).toHaveText("Sheet 1 of 2");
  await expect(map.locator(".map-spot")).toHaveCount(1);
  await expect(map.locator(".map-party")).toHaveCount(1);
  await expect(map.locator(".map-turn.back")).toBeHidden();

  await map.locator(".map-turn.on").click();
  await expect(map.locator(".map-which")).toHaveText("Sheet 2 of 2");
  await expect(map.locator(".map-spot:not(.here)")).toHaveCount(1);
  await expect(map.locator(".map-party")).toHaveCount(0);
  await expect(map.locator(".map-turn.on")).toBeHidden();
  await expect(map.locator(".map-turn.back")).toBeFocused();

  // The end of a way on a slip opens that place, on its own sheet.
  await map.locator(".map-spot").click();
  await map.locator(".map-ways .map-page").first().click();
  await expect(map.locator(".map-which")).toHaveText("Sheet 1 of 2");
  await expect(map.locator(".map-slip .map-when")).toContainText("We are here");
});
