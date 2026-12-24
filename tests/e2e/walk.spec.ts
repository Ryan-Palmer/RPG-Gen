// What the second walk as a new player found (#480): the keyboard's place, a world kept over a reload, and words that
// were not true.
import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import { changeStory, newStory, open, quill, still, turn, write } from "./helpers";

const writeOwn = async (page: Page) => {
  await page.click("#new-story");
  await page.click("[data-own]");
  await expect(page.locator("form.wizard")).toBeVisible();
};

/** Hold back what the page posts to `url` until the test lets it go. */
async function hold(page: Page, url: string) {
  let go = () => {};
  const gone = new Promise<void>((resolve) => (go = resolve));
  await page.route(url, async (route) => {
    await gone;
    await route.continue().catch(() => undefined);
  });
  return go;
}

test("a form that is refused keeps the keyboard's place, and says what it needs", async ({ page }) => {
  await open(page);
  await writeOwn(page);
  await expect(page.locator(".wizard-intro")).toContainText("only examples");
  const begin = page.locator("form.wizard button[type=submit]");
  await begin.focus();
  await page.keyboard.press("Enter");
  await expect(page.locator(".wizard-errors")).toContainText("the title is empty");
  await expect(begin).toBeFocused();

  await page.getByRole("button", { name: "Back to the library" }).click();
  // The panel is named at once, before the library is read.
  await page.click("[data-characters]");
  await expect(page.locator("#panel")).toHaveAttribute("aria-label", "The Characters");
  await page.getByRole("button", { name: "Make a character" }).click();
  const save = page.getByRole("button", { name: "Save" });
  await save.focus();
  await page.keyboard.press("Enter");
  await expect(page.locator(".characters .wizard-errors")).toContainText("name is empty");
  await expect(save).toBeFocused();
});

test("a hero kept in the character library leaves the focus on its button", async ({ page }) => {
  await open(page);
  let kept = 0;
  await page.route("**/keep", (route) => (kept++, route.fulfill({ json: {} })));
  await page.click("[data-panel=party]");
  const keep = page.locator(".member-keep").first();
  await keep.focus();
  await page.keyboard.press("Enter");
  await expect(keep).toHaveText("Kept in the character library");
  await expect(keep).toBeFocused();
  await page.keyboard.press("Enter"); // kept once
  expect(kept).toBe(1);
});

test("an offer that waits gives the focus back to the counter's button", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "We go into Hesper Pell's shop", 1);
  await page.locator(".trader-here button").click();
  await page.locator("#trade .good", { hasText: "Climber's Kit" }).first().click();
  await page.locator("#trade .good", { hasText: "Dagger" }).first().click();
  const go = await hold(page, "**/counter/offer");
  const offer = page.locator("#trade .act.offer");
  await page.locator("#trade [data-focus=slider]").focus();
  await page.keyboard.press("ArrowLeft");
  await expect(offer).toBeEnabled();
  await offer.focus();
  await page.keyboard.press("Enter");
  await expect(offer).toBeDisabled();
  await expect(page.locator("#trade")).toBeFocused();
  go();
  await expect(offer).not.toHaveText("Waiting…");
  // On the button if it can be pressed again, else on the screen: never lost behind it.
  await expect(page.locator("#trade:focus, #trade :focus")).toHaveCount(1);
});

test("a story begun, and a road taken from the map, leave the reader at the quill", async ({ page }) => {
  await open(page);
  await page.click("#new-story");
  await page.getByRole("button", { name: /^Begin this tale/ }).first().press("Enter");
  await expect(page).toHaveURL(/the-silver-compass\/0$/);
  await expect(quill(page)).toBeFocused();
  await turn(page, "We follow the milestones along the shore", 1);
  await page.locator("[data-panel=places]").press("Enter");
  await page.locator(".map-spot:not(.here)").first().press("Enter");
  // Page 0 is the opening everywhere else.
  await expect(page.locator(".map-when")).toHaveText("We were here from the opening to page 1");
  await page.locator(".map-go").press("Enter");
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await still(page, 2);
  await expect(quill(page)).toBeFocused();
});

test("a place seen from the opening on, and again later, says so", async ({ page }) => {
  await changeStory(page, (view) => {
    const away = view.Map.Places.find((place: { Here: boolean; State: string }) => !place.Here && place.State === "visited");
    away.Pages = [0, 1, 3];
  });
  await open(page);
  await page.click("[data-panel=places]");
  await page.locator(".map-spot.visited:not(.here)").first().press("Enter");
  await expect(page.locator(".map-when")).toHaveText("We were here from the opening to page 1 and on page 3");
});

test("a world written is kept over a reload, also while its opening is written", async ({ page }) => {
  await open(page);
  await writeOwn(page);
  await page.fill("[name=title]", "The Glass Orchard");
  await page.fill("form.wizard .character-card [name=name]", "Odo");
  await page.selectOption("form.wizard .character-card [name=class]", { index: 2 });
  const chosen = await page.inputValue("form.wizard .character-card [name=class]");
  await page.reload();
  await still(page);
  await writeOwn(page);
  await expect(page.locator("[name=title]")).toHaveValue("The Glass Orchard");
  await expect(page.locator(".character-card [name=name]")).toHaveValue("Odo");
  await expect(page.locator(".character-card [name=class]")).toHaveValue(chosen);
  await expect(page.locator(".surprise-status")).toHaveText("Your world is as you left it.");

  // Begun, and left before the opening came.
  await page.route("**/api/stories/check", (route) => route.fulfill({ json: [] }));
  await hold(page, "**/api/stories");
  await page.locator("form.wizard button[type=submit]").click();
  await expect(page.locator("#where")).toHaveText("Writing the next page…");
  await page.unroute("**/api/stories");
  await page.reload();
  await expect(page.locator("#status")).toHaveText("That tale's opening was not written. Your world is kept: begin it again.");
  await expect(page.locator("[name=title]")).toHaveValue("The Glass Orchard");
});

test("a tale left while its opening is written is told of once, and a story that began leaves nothing behind", async ({ page }) => {
  await open(page);
  await page.click("#new-story");
  const go = await hold(page, "**/api/stories");
  await page.getByRole("button", { name: /^Begin this tale/ }).first().click();
  await expect(page.locator("#where")).toHaveText("Writing the next page…");
  await page.unroute("**/api/stories");
  await page.reload();
  go();
  await expect(page.locator("#status")).toHaveText("That tale's opening was not written. Begin it again from the library.");
  await page.click("#new-story");
  await page.getByRole("button", { name: /^Begin this tale/ }).first().click();
  await expect(quill(page)).toBeEnabled();
  await expect(page).toHaveURL(/\/0$/);
  await page.reload();
  await still(page);
  await expect(page.locator("#status")).not.toContainText("was not written");
});

test("a tale left as its opening is written is told of truly: it opens if it was stored after all", async ({ page, request }) => {
  await open(page);
  // The server takes this one, and is left in the middle of it.
  await page.click("#new-story");
  const answered = page.waitForResponse((response) => response.request().method() === "POST" && response.url().endsWith("/api/stories"));
  await page.getByRole("button", { name: /^Begin this tale/ }).first().click();
  const left = (await answered).headers()["x-story-id"]!;
  await page.reload();
  await expect(page.locator("#status")).toHaveText("That tale's opening was not written. Begin it again from the library.");
  expect((await request.get(`/api/stories/${left}`)).ok()).toBeFalsy();

  // This one is stored, though the page was left before it heard so.
  const stored = await newStory(request);
  await page.evaluate((id) => sessionStorage.setItem("rpggen.beginning", JSON.stringify({ id, own: false })), stored);
  await page.reload();
  await expect(page).toHaveURL(new RegExp(`${stored}/0$`));
  await expect(page.locator("#status")).not.toContainText("was not written");
});

test("a story that cannot begin gives the focus back", async ({ page }) => {
  await open(page);
  await page.route("**/api/stories", (route) => (route.request().method() === "POST" ? route.abort() : route.continue()));
  await page.click("#new-story");
  await page.getByRole("button", { name: /^Begin this tale/ }).first().press("Enter");
  await expect(page.locator("#status")).toContainText("The story could not begin");
  await expect(quill(page)).toBeEnabled();
  await expect(quill(page)).toBeFocused();
});

test("the blow's cause is told in the Bestiary", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await write(page, "Wolves come out of the dusk: Mira draws her sword");
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await still(page, 1);
  await page.click("[data-panel=bestiary]");
  await expect(page.locator("#panel")).toContainText(/Took \d+ damage \(Mira's Shortsword\)/);
});

test("the DM screen does not call the DM's question a failure", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "Wolves come out of the dusk: Mira draws her sword", 1);
  await write(page, "keep fighting");
  await expect(page.locator("#table-talk")).toContainText("What do Mira and Bram do?");
  await page.click("[data-panel=screen]");
  await expect(page.locator("#panel")).toContainText("a run that left no page (it failed, it was left, the DM asked first, or the page was torn out)");
});
