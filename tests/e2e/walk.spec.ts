// What the second walk as a new player found (#480): the keyboard's place, a world kept over a reload, and words that
// were not true.
import { expect, test } from "@playwright/test";
import { asTheyAre, changeStory, hold, newStory, open, quill, still, turn, write, writeOwn } from "./helpers.js";

test("a form that is refused keeps the keyboard's place, and says what it needs", async ({ page }) => {
  await open(page);
  await writeOwn(page);
  await expect(page.locator(".wizard-intro")).toContainText("only examples");
  const begin = page.locator("form.wizard button[type=submit]");
  await begin.focus();
  await page.keyboard.press("Enter");
  await expect(page.locator(".wizard-errors")).toContainText("the title is empty");
  await expect(begin).toBeFocused();

  await page.getByRole("button", { name: "Back to A New Tale" }).click();
  await page.getByRole("button", { name: "Back to The Library" }).click();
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
  const offered = await hold(page, "**/counter/offer");
  const offer = page.locator("#trade .act.offer");
  await page.locator("#trade [data-focus=slider]").focus();
  await page.keyboard.press("ArrowLeft");
  await expect(offer).toBeEnabled();
  await offer.focus();
  await page.keyboard.press("Enter");
  await expect(offer).toBeDisabled();
  await expect(page.locator("#trade")).toBeFocused();
  offered.release();
  await expect(offer).not.toHaveText("Waiting…");
  // On the button if it can be pressed again, else on the screen: never lost behind it.
  await expect(page.locator("#trade:focus, #trade :focus")).toHaveCount(1);
});

test("a story begun, and a road taken from the map, leave the reader at the quill", async ({ page }) => {
  await open(page);
  await page.click("#new-story");
  await page.locator('[data-to="ready-made"]').click();
  await page.getByRole("button", { name: /^Begin this tale/ }).first().press("Enter");
  await expect(page.locator("form.tale-heroes button[type=submit]")).toBeFocused(); // so Enter twice begins it
  await page.keyboard.press("Enter");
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
  await page.locator('[data-to="ready-made"]').click();
  const asked = await hold(page, "**/api/stories");
  await page.getByRole("button", { name: /^Begin this tale/ }).first().click();
  await asTheyAre(page);
  await expect(page.locator("#where")).toHaveText("Writing the next page…");
  await page.unroute("**/api/stories");
  await page.reload();
  asked.release();
  await expect(page.locator("#status")).toHaveText("That tale's opening was not written. Begin it again from the library.");
  await page.click("#new-story");
  await page.locator('[data-to="ready-made"]').click();
  await page.getByRole("button", { name: /^Begin this tale/ }).first().click();
  await asTheyAre(page);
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
  await page.locator('[data-to="ready-made"]').click();
  const answered = page.waitForResponse((response) => response.request().method() === "POST" && response.url().endsWith("/api/stories"));
  await page.getByRole("button", { name: /^Begin this tale/ }).first().click();
  await asTheyAre(page);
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
  await page.locator('[data-to="ready-made"]').click();
  await page.getByRole("button", { name: /^Begin this tale/ }).first().press("Enter");
  await expect(page.locator("form.tale-heroes button[type=submit]")).toBeFocused(); // so Enter twice begins it
  await page.keyboard.press("Enter");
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

// What the third walk found (#480): words out of sight on a phone, the keyboard's place again, and a form lost.
const phone = { width: 390, height: 844 };

test("on a phone, what the DM says in place of a page is shown", async ({ page, request }) => {
  await page.setViewportSize(phone);
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "We look for Hesper Pell", 1);
  await page.evaluate(() => window.scrollTo(0, 0));
  await write(page, "GM, add 200 gold to Mira");
  await expect(page.locator("#dm-asks-question")).toContainText("The sheets change only through the story");
  await expect(page.locator("#dm-asks-question")).toBeInViewport({ ratio: 1 });
  await expect(quill(page)).toBeFocused();
});

test("on a phone, words given back after a reload are shown", async ({ page, request }) => {
  await page.setViewportSize(phone);
  await open(page, `/#/${await newStory(request)}`);
  await hold(page, "**/turns");
  await write(page, "We look for Hesper Pell");
  await expect(page.locator("#where")).toHaveText("Writing the next page…");
  await page.reload();
  await expect(page.locator("#status")).toContainText("Your words are kept");
  await expect(page.locator("#status")).toBeInViewport({ ratio: 1 });
  await expect(quill(page)).toHaveValue("We look for Hesper Pell");
});

test("a phone held sideways shows one page above the other, wide enough to read", async ({ page }) => {
  await page.setViewportSize({ width: 844, height: 390 });
  await open(page);
  expect((await page.locator("#right-page").boundingBox())!.width).toBeGreaterThan(700);
});

test("a book that closes, and another telling of it, keep the keyboard's place", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "They live happily ever after", 1);
  await expect(page.locator("#end-next")).toBeFocused();
  const asked = await hold(page, "**/fork");
  await page.locator("#end-fork").press("Enter");
  await expect(page.locator("#status")).toHaveText("The other telling is being set down…");
  asked.release();
  await expect(page.locator("#tale-end")).toBeHidden();
  await expect(quill(page)).toBeFocused();
  await expect(page.locator("#status")).toBeEmpty();
});

test("the heroes' lines before the next book are kept when the form is left, and over a reload", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await turn(page, "They live happily ever after", 1);
  const next = page.locator("#end-next");
  await next.click();
  const line = page.locator(".next-book textarea").first();
  await line.fill("keeper of the light");
  await page.locator(".next-book select").first().selectOption("They");
  await page.keyboard.press("Escape");
  await next.click();
  await expect(line).toHaveValue("keeper of the light");
  await page.reload();
  await still(page);
  await next.click();
  await expect(line).toHaveValue("keeper of the light");
  await expect(page.locator(".next-book select").first()).toHaveValue("They");
});

test("one book's lines before its next book stay when another book's form is opened (#582)", async ({ page, request }) => {
  const ended = async () => {
    const id = await newStory(request);
    await (await request.post(`/api/stories/${id}/turns`, { data: { Input: "Happily ever after" } })).body();
    return id;
  };
  const first = await ended();
  const second = await ended();
  const line = page.locator(".next-book textarea").first();
  const ask = async (id: string) => {
    await page.getByRole("button", { name: "Library" }).click();
    await page.locator('[data-to="shelves"]').click();
    await page.locator(`[data-next="${id}"]`).click();
    await expect(line).toBeVisible();
  };
  await open(page, `/#/${first}`);
  await ask(first);
  await line.fill("keeper of the light");
  await ask(second);
  await expect(line).not.toHaveValue("keeper of the light");
  await ask(first);
  await expect(line).toHaveValue("keeper of the light");
});

test("music turned on does not move the settings from under the hand", async ({ page }) => {
  await open(page);
  await page.click("#settings-button");
  const slider = page.locator("#settings input[name=music]");
  const before = await slider.boundingBox();
  await slider.fill("12");
  await expect(page.locator(".another-tune")).toBeVisible();
  expect(await slider.boundingBox()).toEqual(before);
  await expect(page.locator(".music-level")).toHaveText("12");
  await page.reload();
  await expect(page.locator("html")).toHaveAttribute("data-music", "12");
});

test("the music's old settings keep their place on the slider, and its left end is no music", async ({ page }) => {
  await page.addInitScript(() => localStorage.getItem("rpggen.settings") ?? localStorage.setItem("rpggen.settings", JSON.stringify({ music: "soft" })));
  await open(page);
  await page.click("#settings-button");
  const slider = page.locator("#settings input[name=music]");
  await expect(slider).toHaveValue("49");
  await slider.fill("0");
  await expect(page.locator(".music-level")).toHaveText("Off");
  await expect(page.locator(".another-tune")).toBeHidden();
});

// The first walk before the play test (#594), in the window of a small laptop.
test.describe("in a low window", () => {
  test.use({ viewport: { width: 1280, height: 640 } });

  test("the reader's text size changes the page's text", async ({ page }) => {
    await open(page);
    const size = (chosen: string) =>
      page.evaluate((chosen) => {
        document.documentElement.dataset.textSize = chosen;
        return parseFloat(getComputedStyle(document.querySelector("#spread")!).fontSize);
      }, chosen);
    const normal = await size("normal");
    expect(await size("large")).toBeGreaterThan(normal * 1.1);
    expect(await size("larger")).toBeGreaterThan(normal * 1.3);
  });

  test("the shop shows a whole row of goods, and does not fade in again at each press", async ({ page, request }) => {
    await open(page, `/#/${await newStory(request)}`);
    await turn(page, "We go into Hesper Pell's shop", 1);
    await page.locator(".trader-here button").click();
    const shelf = page.locator("#trade .left .goods");
    const [card, view] = [await shelf.locator(".good").first().boundingBox(), await shelf.boundingBox()];
    expect(card!.y + card!.height).toBeLessThanOrEqual(view!.y + view!.height);
    // The screen has come in; nothing of its size comes in after that.
    await page.locator("#trade").evaluate(async (trade) => {
      await Promise.all(trade.getAnimations().map((animation) => animation.finished));
      trade.addEventListener("animationstart", (event) => /shop/.test(event.animationName) && (trade.dataset.again = "yes"));
    });
    await page.locator("#trade .good", { hasText: "Rope" }).first().click();
    await expect(page.locator('#trade [data-part="get"]')).toContainText("Rope");
    await page.waitForTimeout(200);
    await expect(page.locator("#trade")).not.toHaveAttribute("data-again", "yes");
  });

  test("a rolled world says so in view, and what is written is upright", async ({ page }) => {
    await open(page);
    await writeOwn(page);
    // Pressed where the line under it is out of view.
    await page.locator("form.wizard").getByRole("button", { name: "Surprise me" }).evaluate((button) => {
      button.scrollIntoView({ block: "end" });
      button.click();
    });
    await expect(page.locator(".surprise-status")).toContainText("Change anything");
    await expect(page.locator(".surprise-status")).toBeInViewport({ ratio: 0.9 });
    await expect(page.locator("form.wizard textarea").last()).toHaveCSS("font-style", "normal");
  });
});

test("the form for the next book goes when another story is opened", async ({ page, request }) => {
  const other = await newStory(request);
  const ended = await newStory(request);
  await (await request.post(`/api/stories/${ended}/turns`, { data: { Input: "Happily ever after" } })).body();
  await open(page, `/#/${ended}`);
  await page.locator("#end-next").click();
  await expect(page.locator(".next-book")).toBeVisible();
  await page.evaluate((other) => (location.hash = `#/${other}`), other);
  await expect(page).toHaveURL(new RegExp(`${other}/\\d+$`));
  await expect(page.locator("#panel")).toBeHidden();
  await expect(quill(page)).toBeFocused();
});
