// The storybook page against the fake engine: paging, turning, live turns, ribbons, the library.
// Screenshots for review go to tests/e2e/screens/, only when RPGGEN_SCREENS=1 (they are committed; a plain test
// run leaves them alone).
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");
const takeScreens = process.env.RPGGEN_SCREENS === "1";
const story = "silver-compass";

/** A screenshot for review, when asked for. */
async function shot(page: BrowserPage, name: string) {
  if (takeScreens) await page.screenshot({ path: path.join(screens, `${name}.png`) });
}

interface StoryPage {
  Number: number;
  Input: string;
  Narration: string;
}

async function pages(request: import("@playwright/test").APIRequestContext): Promise<StoryPage[]> {
  const response = await request.get(`/api/stories/${story}`);
  expect(response.ok()).toBeTruthy();
  return ((await response.json()) as { Pages: StoryPage[] }).Pages;
}

const book = (page: BrowserPage) => page.locator("#book");

/** A screenshot for review once the panel has finished sliding in. */
async function snap(page: BrowserPage, name: string) {
  await page.locator("#panel").evaluate((panel) => Promise.all(panel.getAnimations().map((animation) => animation.finished)));
  await shot(page, name);
}

/** Wait until no leaf is turning and the book shows `number`. */
async function settledOn(page: BrowserPage, number: number) {
  await expect(book(page)).toHaveAttribute("data-page", String(number));
  await expect(book(page)).toHaveAttribute("data-state", "still");
  await expect(page.locator("#right-page .page-content")).toHaveAttribute("data-number", String(number));
  await expect(page.locator("#left-page .page-content")).toHaveAttribute("data-number", String(number));
}

/** A small engraving-like picture, served for every story file a test pretends has been drawn. */
const engraving = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 300" width="400" height="300">
  <defs><pattern id="h" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)"><line x1="0" y1="0" x2="0" y2="6" stroke="#2b1d14" stroke-width="1.2"/></pattern></defs>
  <rect width="400" height="300" fill="#efe1bf"/><rect width="400" height="150" fill="url(#h)" opacity="0.5"/>
  <path d="M0 170 Q100 150 200 172 T400 165 V300 H0Z" fill="#c9b48a"/><path d="M0 200 Q120 185 240 205 T400 198" stroke="#2b1d14" fill="none"/>
  <path d="M230 140 h150 v10 h-150Z M250 150 v60 M290 150 v60 M330 150 v60 M370 150 v60" stroke="#2b1d14" stroke-width="4" fill="#5a2a1c"/>
  <circle cx="150" cy="150" r="14" fill="#2b1d14"/><path d="M135 230 L150 165 L165 230Z" fill="#2b1d14"/>
</svg>`;

type MockView = { Pages: { Image?: string; ImagePrompt?: string }[]; Party: { Portrait?: string; EarlierPortraits?: string[] }[]; People?: { Portrait?: string }[] };

/** Pretend some pictures have been drawn: change the story's view, and serve the engraving for every story file. */
async function withPictures(page: BrowserPage, change: (view: MockView) => void) {
  await page.route(`**/api/stories/${story}`, async (route) => {
    const response = await route.fetch();
    const view = (await response.json()) as MockView;
    change(view);
    await route.fulfill({ response, json: view });
  });
  await page.route(`**/story-files/${story}/**`, (route) => route.fulfill({ contentType: "image/svg+xml", body: engraving }));
}

test.describe("the book", () => {
  test("opens on the latest page with its action, dice and narration", async ({ page, request }) => {
    const all = await pages(request);
    const last = all[all.length - 1];
    await page.goto(`/#/${story}`);
    await settledOn(page, last.Number);
    await expect(page.locator("#right-page .action")).toHaveText(last.Input);
    await expect(page.locator("#right-page .narration p").first()).toContainText(last.Narration.slice(1, 40));
    await expect(page.locator("#left-page .plate-placeholder")).toBeVisible();
    await expect(page.locator("#input")).toBeEnabled();
    await expect(page.locator("#latest")).toBeHidden();
  });

  test("pages back with the arrow keys and the corners; old pages disable the quill", async ({ page, request }) => {
    const last = (await pages(request)).length - 1;
    await page.goto(`/#/${story}`);
    await settledOn(page, last);

    await page.locator("body").press("ArrowLeft");
    await expect(book(page)).toHaveAttribute("data-state", "turning");
    await expect(page.locator(".leaf.backward")).toBeVisible();
    await settledOn(page, last - 1);
    await expect(page.locator(".leaf")).toHaveCount(0);
    await expect(page.locator("#input")).toBeDisabled();
    await expect(page.locator("#go")).toBeDisabled();
    await expect(page.locator("#latest")).toBeVisible();
    await expect(page.locator("#where")).toContainText(`Reading page ${last - 1}`);

    await page.locator("#previous").click();
    await settledOn(page, last - 2);

    await page.locator("#next").click();
    await expect(page.locator(".leaf.forward")).toBeVisible();
    if (takeScreens) await page.waitForTimeout(330); // mid-turn, for the record
    await shot(page, "turning");
    await settledOn(page, last - 1);

    await page.locator("#latest").click();
    await settledOn(page, last);
    await expect(page.locator("#input")).toBeEnabled();
    await expect(page.locator("#latest")).toBeHidden();

    // Arrow keys do nothing while the player is writing.
    await page.locator("#input").focus();
    await page.keyboard.press("ArrowLeft");
    await expect(book(page)).toHaveAttribute("data-page", String(last));
  });

  test("the address remembers the page", async ({ page }) => {
    await page.goto(`/#/${story}/3`);
    await settledOn(page, 3);
    await expect(page).toHaveURL(new RegExp(`#/${story}/3$`));
    await page.locator("body").press("Home");
    await settledOn(page, 0);
    await expect(page.locator("#right-page .action.opening")).toContainText("Here begins");
    await expect(page.locator("#left-page .plate-caption")).toContainText("Frontispiece");
  });

  test("a spread with dice shows wax-seal badges", async ({ page }) => {
    await page.goto(`/#/${story}/6`);
    await settledOn(page, 6);
    const badges = page.locator("#right-page .badge");
    await expect(badges).toHaveCount(2);
    await expect(badges.nth(0)).toContainText("Mira");
    await expect(badges.nth(0)).toContainText("DC 15");
    await expect(badges.nth(0)).toHaveClass(/natural-20/);
    await expect(badges.nth(1)).toContainText("Hit, 7 damage");
    await shot(page, "spread");
  });

  test("a new turn turns the page, tumbles the dice and streams the narration", async ({ page, request }) => {
    const before = await pages(request);
    await page.goto(`/#/${story}`);
    await settledOn(page, before.length - 1);
    const typed = "We search the old pier for anything Old Tam left behind.";
    await page.locator("#input").fill(typed);
    await page.locator("#input").press("Enter");

    await expect(page.locator(".leaf.forward")).toBeVisible();
    await expect(page.locator("#right-page .page-content.live")).toBeVisible();
    await expect(page.locator("#right-page .action")).toHaveText(typed);
    await expect(page.locator("#input")).toBeDisabled();
    await expect(page.locator("#right-page .die.rolling")).toBeVisible();
    await shot(page, "turn-rolling");

    // Narration arrives in pieces: catch it part-written, then finished.
    await expect(page.locator("#right-page .live .narration p").first()).not.toBeEmpty();
    await shot(page, "turn-streaming");
    await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });

    const after = await pages(request);
    expect(after.length).toBe(before.length + 1);
    const written = after[after.length - 1];
    expect(written.Input).toBe(typed);
    await settledOn(page, written.Number);
    await expect(page.locator("#right-page .narration")).toContainText(written.Narration.split("\n")[0].slice(0, 60));
    await expect(page.locator("#input")).toBeEnabled();
    await expect(page.locator("#input")).toHaveValue("");
  });

  test("the page comes first, its plate after: the quill is free while the engraver works", async ({ page, request }) => {
    const before = await pages(request);
    await page.goto(`/#/${story}`);
    await settledOn(page, before.length - 1);
    await page.locator("#input").fill("We row out to the wreck at low tide.");
    await page.locator("#input").press("Enter");

    // The page is shown as soon as its text is written; the fake engraver takes a few seconds more.
    await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
    const number = before.length;
    await settledOn(page, number);
    const plate = page.locator("#left-page .plate-placeholder.engraving");
    await expect(plate).toBeVisible();
    await expect(plate.locator(".plate-note")).toHaveText("The illustrator is at work");
    await expect(page.locator("#status")).toHaveText("The illustrator draws the plate…");
    await expect(page.locator("#input")).toBeEnabled();
    await expect(page.locator("#undo")).toBeHidden();
    await shot(page, "plate-engraving");

    // The reader writes while the plate is cut; the words stay when the picture lands.
    const next = "Bram keeps watch on the cliff path.";
    await page.locator("#input").fill(next);
    const image = page.locator("#left-page img.plate-image");
    await expect(image).toHaveAttribute("src", new RegExp(`^/story-files/${story}/pages/${number}\\.png\\?v=[0-9a-z]+$`), {
      timeout: 15_000,
    });
    await expect(page.locator("#left-page .plate-placeholder")).toHaveCount(0);
    await expect(page.locator("#input")).toHaveValue(next);
    await expect(page.locator("#status")).toHaveText("");
    await expect(page.locator("#undo")).toBeVisible();
    await shot(page, "plate-arrived");

    // A reload finds the picture on its page (pictures.jsonl).
    await page.reload();
    await settledOn(page, number);
    await expect(image).toHaveAttribute("src", new RegExp(`/pages/${number}\\.png\\?v=`));
  });

  test("a turn sent while the plate is cut waits for the engraver, then is written", async ({ page, request }) => {
    const before = await pages(request);
    await page.goto(`/#/${story}`);
    await settledOn(page, before.length - 1);
    await page.locator("#input").fill("We follow the gulls along the strand.");
    await page.locator("#input").press("Enter");
    await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
    const pictured = before.length;
    await expect(page.locator("#left-page .plate-placeholder.engraving")).toBeVisible();

    // Answered at once: the server holds the turn until the plate is done, and the page says so.
    await page.locator("#input").fill("We climb to the lighthouse.");
    await page.locator("#input").press("Enter");
    await expect(page.locator("#right-page .live .stage")).toHaveText("The engraver finishes the last plate…");
    await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
    await settledOn(page, pictured + 1);
    expect((await pages(request)).length).toBe(before.length + 2);

    // The page before has its plate.
    await page.locator("#previous").click();
    await settledOn(page, pictured);
    await expect(page.locator("#left-page img.plate-image")).toHaveAttribute("src", new RegExp(`/pages/${pictured}\\.png\\?v=`));
  });

  test("the ribbons open Party, Quests, Places and Journal", async ({ page, request }) => {
    const all = await pages(request);
    await page.goto(`/#/${story}`);
    await settledOn(page, all.length - 1);

    await page.getByRole("button", { name: "Party" }).click();
    const panel = page.locator("#panel");
    await expect(panel).toBeVisible();
    await expect(panel.locator(".member")).toHaveCount(2);
    const mira = panel.locator(".member", { hasText: "Mira" });
    await expect(mira.locator(".member-class")).toHaveText(/Rogue, level 1/);
    await expect(mira.locator(".hp-text")).toHaveText("9 / 9");
    await expect(mira.locator(".ability")).toHaveCount(6);
    await expect(mira.locator(".item.equipped")).toHaveCount(2);
    await expect(mira.locator(".item", { hasText: "Dagger" })).not.toHaveClass(/equipped/);
    await expect(mira.locator(".purse")).toHaveText("8 gp");
    await expect(page.locator(".panel .bust").first()).toBeVisible();
    await snap(page, "party");

    await page.getByRole("button", { name: "Quests" }).click();
    await expect(panel.locator(".quest.status-completed")).toHaveCount(1);
    await expect(panel.locator(".quest-outcome")).not.toBeEmpty();
    await snap(page, "quests");

    await page.getByRole("button", { name: "Places" }).click();
    await expect(panel.locator(".place.here")).toHaveCount(1);
    await expect(panel.locator(".place")).toHaveCount(2);
    // the atlas: a dot per place, the party's place marked, a road, a compass; a click scrolls to the entry
    await expect(panel.locator(".atlas .map-place")).toHaveCount(2);
    await expect(panel.locator(".atlas .map-place.here")).toHaveCount(1);
    await expect(panel.locator(".atlas .map-road")).toHaveCount(1);
    await expect(panel.locator(".atlas .map-compass")).toHaveCount(1);
    const dot = panel.locator(".atlas .map-place:not(.here)");
    const target = await dot.getAttribute("data-place");
    await dot.click();
    await expect(panel.locator(`.place[data-place="${target}"]`)).toHaveClass(/flash/);
    await snap(page, "places");

    await page.getByRole("button", { name: "Journal" }).click();
    await expect(panel.locator(".entry")).toHaveCount(all.length);
    await snap(page, "journal");
    await panel.locator(".entry-button", { hasText: "Page 2" }).click();
    await expect(panel).toBeHidden();
    await settledOn(page, 2);

    // A ribbon toggles its panel; Escape closes it too.
    await page.getByRole("button", { name: "Places" }).click();
    await expect(panel).toBeVisible();
    await page.getByRole("button", { name: "Places" }).click();
    await expect(panel).toBeHidden();
    await page.getByRole("button", { name: "Quests" }).click();
    await page.keyboard.press("Escape");
    await expect(panel).toBeHidden();
  });

  test("a changed look: the cameo is the newest portrait, the earlier ones are on the sheet (#44)", async ({ page, request }) => {
    const all = await pages(request);
    await withPictures(page, (view) => {
      view.Party[0].Portrait = "portraits/mira/0123456789ab.png";
      view.Party[0].EarlierPortraits = ["portraits/mira.png"];
    });
    await page.goto(`/#/${story}`);
    await settledOn(page, all.length - 1);

    await page.getByRole("button", { name: "Party" }).click();
    const panel = page.locator("#panel");
    const mira = panel.locator('.member[data-id="mira"]');
    await expect(mira.locator(".member-head img.portrait-image")).toHaveAttribute("src", /portraits\/mira\/0123456789ab\.png\?v=/);
    await expect(mira.locator(".likenesses-label")).toHaveText("Earlier likeness");
    await expect(mira.locator(".likeness img.portrait-image")).toHaveAttribute("src", /portraits\/mira\.png\?v=/);
    await expect(panel.locator('.member[data-id="bram"] .likenesses')).toHaveCount(0);
    await snap(page, "party-likenesses");
  });

  test("the Gallery shows every plate, drawn or still to engrave, and the party; a plate opens its page", async ({ page, request }) => {
    const all = (await pages(request)) as (StoryPage & { Shot?: { Shot: string } })[];
    await withPictures(page, (view) => {
      view.Pages[2].Image = "pages/2.png";
      view.Pages[2].ImagePrompt = "A wide shot: Mira and Old Tam on the pier.";
      view.Party[0].Portrait = "portraits/mira.png";
    });
    await page.goto(`/#/${story}`);
    await settledOn(page, all.length - 1);

    await page.getByRole("button", { name: "Gallery" }).click();
    const panel = page.locator("#panel");
    await expect(panel.locator(".gallery-plate")).toHaveCount(all.length);
    // Earlier tests in the run may have engraved plates of their own (the fake engraver): count what is drawn.
    const engraved = await panel.locator(".gallery-plate.drawn").count();
    expect(engraved).toBeGreaterThanOrEqual(1);
    await expect(panel.locator(".panel-sub")).toHaveText(`${engraved} of ${all.length} plates engraved`);

    // A drawn plate shows its picture, versioned like the page's own plate.
    const drawn = panel.locator('.gallery-plate.drawn[data-number="2"]');
    await expect(drawn).toHaveCount(1);
    await expect(drawn.locator("img")).toHaveAttribute("src", new RegExp(`^/story-files/${story}/pages/2\\.png\\?v=[0-9a-z]+$`));
    await expect.poll(() => drawn.locator("img").evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);

    // A page with no picture shows its shot description on an empty plate, captioned with its number and action.
    const fourth = panel.locator('.gallery-plate[data-number="4"]');
    await expect(fourth.locator(".gallery-shot")).toHaveText(all[4].Shot!.Shot);
    await expect(fourth.locator(".gallery-number")).toHaveText("Plate IV · page 4");
    await expect(fourth.locator(".gallery-action")).toHaveText(all[4].Input);
    await expect(panel.locator('.gallery-plate[data-number="0"] .gallery-number')).toHaveText("Frontispiece");

    // The party's portraits: drawn, or the engraved bust until then.
    await expect(panel.locator(".gallery-sitter")).toHaveCount(2);
    await expect(panel.locator('.gallery-sitter[data-id="mira"] img.portrait-image')).toHaveAttribute("src", /portraits\/mira\.png\?v=/);
    await expect(panel.locator('.gallery-sitter[data-id="bram"] .bust')).toBeVisible();
    await snap(page, "gallery");

    await fourth.locator("button").click();
    await expect(panel).toBeHidden();
    await settledOn(page, 4);
  });

  test("the Bestiary lists everyone met, as last seen: attitude, fate, and what the party saw", async ({ page }) => {
    await withPictures(page, (view) => {
      view.People![0].Portrait = "portraits/old-tam.png";
    });
    await page.goto(`/#/${story}`);
    await expect(book(page)).toHaveAttribute("data-state", "still");

    await page.getByRole("button", { name: "Bestiary" }).click();
    const panel = page.locator("#panel");
    await expect(panel.locator(".person")).toHaveCount(1); // the canned story's only non-player character
    const tam = panel.locator('.person[data-id="old-tam"]');
    await expect(tam.locator(".person-name")).toHaveText("Old Tam");
    await expect(tam.locator(".tag.attitude")).toHaveText("Hostile");
    await expect(tam.locator(".tag.fate")).toHaveText("Slain · p. 6");
    await expect(tam.locator(".person-description")).toHaveText("a lifeless fisherman lying on the pier");
    await expect(tam.locator(".person-met")).toContainText("Met on page 2 at Old Ferry Landing");
    await expect(tam.locator(".person-notes li")).toContainText(["Took 7 damage (Bram's Longsword)", "Slain by Bram", "a lifeless fisherman"]);
    const cameo = tam.locator("img.portrait-image");
    await expect(cameo).toHaveAttribute("src", new RegExp(`^/story-files/${story}/portraits/old-tam\\.png\\?v=`));
    await expect.poll(() => cameo.evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);
    await snap(page, "bestiary");

    // A note's page reference opens that page.
    await tam.locator(".person-notes li", { hasText: "Slain by Bram" }).locator(".page-link").click();
    await expect(panel).toBeHidden();
    await settledOn(page, 6);

    // Seven ribbons (the DM screen, #212, last) still fit on a narrow screen.
    await page.setViewportSize({ width: 820, height: 1000 });
    await expect(page.locator(".ribbon")).toHaveCount(7);
    await shot(page, "ribbons-narrow");
  });

  test("the library lists stories and New story writes an opening", async ({ page }) => {
    await page.goto(`/#/${story}`);
    await expect(book(page)).toHaveAttribute("data-state", "still");
    await page.getByRole("button", { name: "New story" }).click(); // opens the library at its tales
    await expect(page.locator(".tale:not(.own-tale)")).toHaveCount(1); // the fake engine has one tale
    await expect(page.locator(".own-tale")).toHaveCount(1); // and the wizard's card
    await expect(page.locator(".tale-party")).toHaveText("with Mira and Bram");
    await expect(page.locator(".volume")).toHaveCount(2);
    await snap(page, "library");

    page.once("dialog", (dialog) => void dialog.accept());
    await page.locator("[data-tale]").click();
    await expect(page.locator("#right-page .live")).toBeVisible();
    await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
    await settledOn(page, 0);
    await expect(page).not.toHaveURL(new RegExp(`#/${story}/`));
    await expect(page.locator("#right-page .narration p").first()).not.toBeEmpty();

    await page.getByRole("button", { name: "Library" }).click();
    await expect(page.locator(".volume")).toHaveCount(3);
    await page.locator(`.volume[data-story="${story}"]`).click();
    await expect(page).toHaveURL(new RegExp(`#/${story}/`));
  });

  test("a hurt character shows her wounds and conditions", async ({ page }) => {
    await page.goto("/#/cliff-climb");
    await expect(book(page)).toHaveAttribute("data-state", "still");
    await page.getByRole("button", { name: "Party" }).click();
    const mira = page.locator("#panel .member", { hasText: "Mira" });
    await expect(mira.locator(".hp-text")).toHaveText("3 / 9");
    await expect(mira.locator(".hp")).toHaveClass(/hurt/); // a third of her hit points
    await expect(mira.locator(".tag.condition")).toHaveText(["Frightened", "Prone"]);
    await snap(page, "party-conditions");
  });

  test("Tear out removes the last page and shows the one before", async ({ page, request }) => {
    const before = await pages(request);
    await page.goto(`/#/${story}`);
    await settledOn(page, before.length - 1);
    page.once("dialog", (dialog) => void dialog.accept());
    await page.locator("#undo").click();
    await settledOn(page, before.length - 2);
    expect((await pages(request)).length).toBe(before.length - 1);
    await expect(page.locator("#input")).toBeEnabled();
  });

  test("a page with an image shows it in the plate frame (Phase 3 fills Page.Image)", async ({ page }) => {
    await page.route(`**/api/stories/${story}`, async (route) => {
      const response = await route.fetch();
      const view = (await response.json()) as { Pages: { Image?: string; ImagePrompt?: string }[] };
      view.Pages[2].Image = "images/page-2.png";
      view.Pages[2].ImagePrompt = "A wide shot: Mira at the gate.";
      await route.fulfill({ response, json: view });
    });
    await page.goto(`/#/${story}/2`);
    await settledOn(page, 2);
    // Versioned by what it was drawn from, so a page drawn again is never shown from the cache.
    await expect(page.locator("#left-page img.plate-image")).toHaveAttribute(
      "src",
      new RegExp(`^/story-files/${story}/images/page-2\\.png\\?v=[0-9a-z]+$`),
    );
    await expect(page.locator("#left-page .plate-placeholder")).toHaveCount(0);
  });

  test("the first run: an empty library, then New story opens the book", async ({ page }) => {
    let empty = true; // the library is empty until the first story is begun
    await page.route("**/api/stories", async (route) => {
      if (empty && route.request().method() === "GET") {
        await route.fulfill({ json: [] });
      } else {
        await route.fallback();
      }
    });
    await page.goto("/");
    await expect(book(page)).toHaveClass(/closed/);
    await expect(page.locator("#panel")).toBeVisible();
    await expect(page.locator(".panel-empty")).toHaveText("The shelves are bare.");
    await expect(page.locator("#input")).toBeDisabled();
    await snap(page, "first-run");

    empty = false;
    await page.locator("[data-tale]").click(); // no story open, so no confirmation
    await expect(book(page)).not.toHaveClass(/closed/);
    await expect(page.locator("#right-page .live")).toBeVisible();
    await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
    await settledOn(page, 0);
    await expect(page.locator("#input")).toBeEnabled();
  });

  test("story files never include the page log (it holds the DM's notebook) or the header (the dice seed)", async ({ request }) => {
    expect((await request.get(`/story-files/${story}/pages.jsonl`)).status()).toBe(404);
    expect((await request.get(`/story-files/${story}/story.json`)).status()).toBe(404);
  });

  test("the Phase 1 text page still works at /text.html", async ({ page }) => {
    await page.goto("/text.html");
    await expect(page.locator("#pages article.page").first()).toBeVisible();
    await expect(page.locator("#sheet-text")).toContainText("PARTY");
  });

  test("every request stays on 127.0.0.1 (no web fonts, no CDN)", async ({ page }) => {
    const elsewhere: string[] = [];
    page.on("request", (request) => {
      const url = request.url();
      if (!url.startsWith("http://127.0.0.1:") && !url.startsWith("data:")) elsewhere.push(url);
    });
    await page.goto(`/#/${story}/6`);
    await settledOn(page, 6);
    await page.getByRole("button", { name: "Party" }).click();
    await expect(page.locator("#panel .member")).toHaveCount(2);
    expect(elsewhere).toEqual([]);
  });
});

test.describe("with reduced motion", () => {
  test.use({ reducedMotion: "reduce" });

  test("pages change with no turning leaf", async ({ page, request }) => {
    const last = (await pages(request)).length - 1;
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    const leaves: number[] = [];
    await page.exposeFunction("countLeaf", (count: number) => leaves.push(count));
    await page.evaluate(() => {
      new MutationObserver(() => (window as unknown as { countLeaf: (n: number) => void }).countLeaf(document.querySelectorAll(".leaf").length)).observe(
        document.getElementById("spread")!,
        { childList: true },
      );
    });
    await page.locator("body").press("ArrowLeft");
    await settledOn(page, last - 1);
    await page.locator("body").press("ArrowRight");
    await settledOn(page, last);
    expect(leaves.filter((count) => count > 0)).toEqual([]);
  });
});

test.describe("the new-story wizard", () => {
  /** Open the wizard from the library. */
  async function openWizard(page: BrowserPage) {
    await page.goto(`/#/${story}`);
    await expect(book(page)).toHaveAttribute("data-state", "still");
    await page.getByRole("button", { name: "New story" }).click();
    await page.locator("[data-own]").click();
    await expect(page.locator("form.wizard")).toBeVisible();
  }

  const wizard = (page: BrowserPage) => page.locator("form.wizard");
  const card = (page: BrowserPage, index: number) => page.locator(".character-card").nth(index);

  test("Enter moves to the next field and begins the tale only from the last one (#153)", async ({ page }) => {
    await openWizard(page);
    await wizard(page).locator("[name=title]").fill("The Lantern Road");
    await wizard(page).locator("[name=title]").press("Enter");
    await expect(wizard(page)).toBeVisible();
    await expect(page.locator(".wizard-errors li")).toHaveCount(0);
    await expect(wizard(page).locator("[name=genre]")).toBeFocused();
  });

  test("offers Core's classes, keeps the array a permutation, and lists every reason it is refused", async ({ page }) => {
    await openWizard(page);
    await expect(card(page, 0).locator("select[name=class] option")).toHaveCount(12);
    // The art style presets (#10), the Phase 0 engraving first and chosen.
    await expect(wizard(page).locator("select[name=art-style] option")).toHaveText([
      "Woodcut engraving",
      "Watercolour",
      "Gouache",
      "Ink and wash",
      "Illuminated manuscript",
    ]);
    await expect(wizard(page).locator("select[name=art-style]")).toHaveValue("engraving");
    // The difficulties (#154), gentlest first; a new story starts on Normal.
    await expect(wizard(page).locator("select[name=difficulty] option")).toHaveText([/^Gentle: .*Low/, /^Normal: .*Moderate/, /^Hard: .*High/]);
    await expect(wizard(page).locator("select[name=difficulty]")).toHaveValue("Normal");

    // The rogue's suggested array; then Strength takes the 15 and Dexterity gets Strength's 12.
    await card(page, 0).locator("select[name=class]").selectOption("rogue");
    await expect(card(page, 0).locator("select[data-ability=Dexterity]")).toHaveValue("15");
    await card(page, 0).locator("select[data-ability=Strength]").selectOption("15");
    await expect(card(page, 0).locator("select[data-ability=Dexterity]")).toHaveValue("12");

    // Expertise is offered only among the skills ticked.
    await expect(card(page, 0).locator(".expertise-choice input")).toHaveCount(0);
    await card(page, 0).locator(".skills-choice input").first().check();
    await expect(card(page, 0).locator(".expertise-choice input")).toHaveCount(1);

    await wizard(page).locator("[name=title]").fill("The Lantern Road");
    await wizard(page).getByRole("button", { name: "Begin this tale" }).click();
    const reasons = page.locator(".wizard-errors li");
    await expect(reasons.first()).toBeVisible();
    await expect(reasons.filter({ hasText: "the genre is empty" })).toHaveCount(1);
    await expect(reasons.filter({ hasText: "Expertise" })).toHaveCount(1);
    await snap(page, "wizard-refused");

    // Nothing typed is lost: not on refusal, not on closing and reopening.
    await expect(wizard(page).locator("[name=title]")).toHaveValue("The Lantern Road");
    await page.locator("#panel-close").click();
    await page.getByRole("button", { name: "New story" }).click();
    await page.locator("[data-own]").click();
    await expect(wizard(page).locator("[name=title]")).toHaveValue("The Lantern Road");
  });

  test("a written world begins a story under its own title, and the request carries the choices", async ({ page, request }) => {
    await openWizard(page);
    const form = wizard(page);
    await form.getByLabel("Art style").selectOption({ label: "Watercolour" });
    await form.getByLabel("Difficulty").selectOption("Gentle");
    await form.locator("[name=title]").fill("The Lantern Road");
    await form.locator("[name=genre]").fill("low fantasy on a cold coast");
    await form.locator("[name=place]").fill("Mill Ford");
    await form.locator("[name=place-description]").fill("A ford by a ruined mill.");
    await form.locator("[name=place-looks]").fill("a river crossing by a ruined stone watermill");

    await card(page, 0).locator("[name=name]").fill("Wren");
    await card(page, 0).locator("[name=looks]").fill("a thin young woman in a grey hooded cloak");
    await card(page, 0).getByLabel("Pronouns").selectOption({ label: "they/them" });
    await card(page, 0).locator("select[name=class]").selectOption("fighter");
    await card(page, 0).locator(".skills-choice input").nth(0).check();
    await card(page, 0).locator(".skills-choice input").nth(1).check();
    await expect(card(page, 0).locator(".skills-choice input:disabled")).toHaveCount(
      (await card(page, 0).locator(".skills-choice input").count()) - 2,
    );

    await form.getByRole("button", { name: "Add a character" }).click();
    await card(page, 1).locator("[name=name]").fill("Odo");
    await card(page, 1).locator("[name=looks]").fill("a stout old man with a white beard and a patched blue robe");
    await card(page, 1).getByLabel("Pronouns").selectOption("He");
    await card(page, 1).locator("select[name=class]").selectOption("wizard");
    await card(page, 1).locator(".skills-choice input").nth(0).check();
    await card(page, 1).locator(".skills-choice input").nth(1).check();

    const begun = page.waitForRequest((request) => request.method() === "POST" && new URL(request.url()).pathname === "/api/stories");
    await form.getByRole("button", { name: "Begin this tale" }).click();
    const body = (await begun).postDataJSON() as {
      Style: string;
      Difficulty: string;
      World: { Title: string; StartHour: number; Party: { Name: string; Pronouns: string; Class: string; Array: Record<string, number>; Plus2: string; Plus1: string; Skills: string[] }[] };
    };
    expect(body.Style).toBe("watercolour");
    expect(body.Difficulty).toBe("Gentle");
    expect(body.World.Title).toBe("The Lantern Road");
    expect(body.World.Party.map((pc) => [pc.Name, pc.Pronouns, pc.Class])).toEqual([["Wren", "They", "fighter"], ["Odo", "He", "wizard"]]);
    for (const pc of body.World.Party) {
      expect(Object.values(pc.Array).sort((first, second) => first - second)).toEqual([8, 10, 12, 13, 14, 15]);
      expect(pc.Plus2).not.toBe(pc.Plus1);
      expect(pc.Skills).toHaveLength(2);
    }

    // The fake engine writes its canned opening, but the story is the wizard's: its title, its own folder.
    await expect(page.locator("#story-title")).toHaveText("The Lantern Road");
    await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
    await settledOn(page, 0);
    await expect(page).toHaveURL(/#\/\d{8}-\d{6}-the-lantern-road\/0$/);
    await expect(page.locator("#panel")).toBeHidden();

    // The story keeps the chosen style in its header (#10): every picture of it is drawn in watercolour.
    const id = decodeURIComponent(new URL(page.url()).hash.split("/")[1]);
    const begunStory = await request.get(`/api/stories/${encodeURIComponent(id)}`);
    expect(begunStory.ok()).toBe(true);
    const begunHeader = ((await begunStory.json()) as { Header: { Style?: string; Difficulty?: string } }).Header;
    expect(begunHeader.Style).toBe("watercolour");
    // And the chosen difficulty (#154), which picks its encounter budget.
    expect(begunHeader.Difficulty).toBe("Gentle");
  });

  test("surprise me: one line fills the whole form, the reader edits it, and it begins with the edit (#42)", async ({ page }) => {
    await openWizard(page);
    const form = wizard(page);
    await form.locator("select[name=art-style]").selectOption("illuminated");
    const rolled = page.waitForRequest((request) => request.method() === "POST" && new URL(request.url()).pathname === "/api/creation/roll");
    await form.locator("[name=surprise]").fill("a heist in a city of canals");
    await form.getByRole("button", { name: "Surprise me" }).click();
    expect((await rolled).postDataJSON()).toEqual({ Line: "a heist in a city of canals" });

    // The fake engine's canned world (FakeEngine.rolledWorld) fills every part of the form.
    await expect(form.locator("[name=title]")).toHaveValue("The Canal Job");
    await expect(form.locator("[name=place]")).toHaveValue("Gull Steps");
    await expect(form.locator("[name=weather]")).toHaveValue("a warm fog off the lagoon");
    await expect(form.locator("[name=start-hour]")).toHaveValue("21");
    await expect(page.locator(".character-card")).toHaveCount(3);
    await expect(card(page, 0).locator("[name=name]")).toHaveValue("Nell Vane");
    await expect(card(page, 0).locator("select[name=class]")).toHaveValue("rogue");
    await expect(card(page, 0).locator(".skills-choice input:checked")).toHaveCount(4);
    await expect(card(page, 0).locator(".expertise-choice input:checked")).toHaveCount(2);
    // The fighter's array is not the class's suggested one: it is shown as rolled.
    await expect(card(page, 2).locator("select[name=class]")).toHaveValue("fighter");
    await expect(card(page, 2).locator("select[data-ability=Dexterity]")).toHaveValue("15");
    await expect(card(page, 2).locator("select[data-ability=Strength]")).toHaveValue("14");
    await expect(form.locator(".surprise-status")).toContainText("Change anything");
    await expect(page.locator(".wizard-errors")).toBeHidden(); // Core takes it as it stands
    await expect(form.locator("select[name=art-style]")).toHaveValue("illuminated"); // the reader's style is kept (#10)
    await snap(page, "wizard-rolled");

    // The reader changes it before beginning, and the request carries the change.
    await form.locator("[name=title]").fill("The Gull Steps Job");
    await card(page, 1).locator("[name=name]").fill("Aldo Brine");
    const begun = page.waitForRequest((request) => request.method() === "POST" && new URL(request.url()).pathname === "/api/stories");
    await form.getByRole("button", { name: "Begin this tale" }).click();
    const body = (await begun).postDataJSON() as { Style: string; World: { Title: string; StartHour: number; Party: { Name: string; Class: string }[] } };
    expect(body.Style).toBe("illuminated");
    expect(body.World.Title).toBe("The Gull Steps Job");
    expect(body.World.StartHour).toBe(21);
    expect(body.World.Party.map((pc) => [pc.Name, pc.Class])).toEqual([["Nell Vane", "rogue"], ["Aldo Brine", "wizard"], ["Brisa", "fighter"]]);
    await expect(page.locator("#story-title")).toHaveText("The Gull Steps Job");
    await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
  });

  test("surprise me: a rolled world Core refuses still fills the form, with every reason shown (#42)", async ({ page }) => {
    await openWizard(page);
    const form = wizard(page);
    await form.locator("[name=surprise]").fill("twins on a canal");
    await form.locator("[name=surprise]").press("Enter"); // rolls; never submits the form
    await expect(page.locator(".character-card")).toHaveCount(2);
    await expect(card(page, 1).locator("[name=name]")).toHaveValue("Lio");
    await expect(page.locator(".wizard-errors li").filter({ hasText: "two characters share a name" })).toHaveCount(1);

    // Fixing it by hand clears the way.
    await card(page, 1).locator("[name=name]").fill("Lia");
    await form.getByRole("button", { name: "Begin this tale" }).click();
    await expect(page.locator("#story-title")).toHaveText("The Canal Job");
    await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
  });
});

test.describe("reader settings", () => {
  const spreadSize = (page: BrowserPage) => page.locator("#spread").evaluate((spread) => parseFloat(getComputedStyle(spread).fontSize));

  test("text size, contrast and motion are chosen in the panel and survive a reload", async ({ page, request }) => {
    const last = (await pages(request)).length - 1;
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    const before = await spreadSize(page);
    const paperBefore = await page.locator("#right-page").evaluate((node) => getComputedStyle(node).backgroundColor);

    await page.getByRole("button", { name: "Settings" }).click();
    await page.getByLabel("Larger").check();
    await page.getByLabel("High contrast").check();
    await page.getByLabel("Reduce motion").check();
    const html = page.locator("html");
    await expect(html).toHaveAttribute("data-text-size", "larger");
    await expect(html).toHaveAttribute("data-contrast", "high");
    await expect(html).toHaveAttribute("data-motion", "reduce");
    expect(await spreadSize(page)).toBeGreaterThan(before);
    expect(await page.locator("#right-page").evaluate((node) => getComputedStyle(node).backgroundColor)).not.toBe(paperBefore);

    await page.reload();
    await settledOn(page, last);
    await expect(html).toHaveAttribute("data-text-size", "larger");
    await expect(html).toHaveAttribute("data-contrast", "high");
    await expect(html).toHaveAttribute("data-motion", "reduce");
    await page.getByRole("button", { name: "Settings" }).click();
    await expect(page.getByLabel("Larger")).toBeChecked();
    await expect(page.getByLabel("High contrast")).toBeChecked();
    await expect(page.getByLabel("Reduce motion")).toBeChecked();
    await page.keyboard.press("Escape");
    await expect(page.locator("#settings")).toBeHidden();
  });

  test("the reduce-motion switch stops the leaf even when the OS allows motion", async ({ page, request }) => {
    const last = (await pages(request)).length - 1;
    await page.addInitScript(() => localStorage.setItem("rpggen.settings", JSON.stringify({ size: "normal", contrast: "normal", motion: "reduce" })));
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    await page.locator("body").press("ArrowLeft");
    await expect(page.locator(".leaf")).toHaveCount(0);
    await settledOn(page, last - 1);
  });
});

test.describe("on a narrow screen", () => {
  test.use({ viewport: { width: 375, height: 812 }, hasTouch: true, isMobile: true });

  test("the spread is one page, plate above text, and pages turn by button and by swipe", async ({ page, request, context }) => {
    const last = (await pages(request)).length - 1;
    await page.goto(`/#/${story}`);
    await settledOn(page, last);

    // One column: the plate sits directly above the text, both as wide as the screen's book.
    const left = (await page.locator("#left-page").boundingBox())!;
    const right = (await page.locator("#right-page").boundingBox())!;
    expect(left.x).toBeCloseTo(right.x, 0);
    expect(left.width).toBeCloseTo(right.width, 0);
    expect(left.y + left.height).toBeCloseTo(right.y, 0);
    expect(left.width).toBeLessThanOrEqual(375);
    await expect(page.locator(".gutter")).toBeHidden();
    await shot(page, "mobile-page");

    // The existing buttons turn the page, with no leaf.
    await page.locator("#previous").click();
    await settledOn(page, last - 1);
    await expect(page.locator(".leaf")).toHaveCount(0);
    await page.locator("#next").click();
    await settledOn(page, last);

    // A swipe turns it too: right-to-left goes forward (nothing after the last page), left-to-right goes back.
    const touch = await context.newCDPSession(page);
    const swipe = async (fromX: number, toX: number) => {
      const y = 300;
      await touch.send("Input.dispatchTouchEvent", { type: "touchStart", touchPoints: [{ x: fromX, y }] });
      await touch.send("Input.dispatchTouchEvent", { type: "touchMove", touchPoints: [{ x: (fromX + toX) / 2, y }] });
      await touch.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
    };
    await swipe(80, 300);
    await settledOn(page, last - 1);
    await swipe(300, 80);
    await settledOn(page, last);
    // A vertical-ish drag does not turn.
    await touch.send("Input.dispatchTouchEvent", { type: "touchStart", touchPoints: [{ x: 200, y: 200 }] });
    await touch.send("Input.dispatchTouchEvent", { type: "touchMove", touchPoints: [{ x: 120, y: 500 }] });
    await touch.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
    await settledOn(page, last);
  });
});

test("the open Gallery shows a picture as soon as it arrives (#153)", async ({ page, request }) => {
  const begun = await request.post("/api/stories", { data: { Tale: "canned" } });
  expect(begun.ok()).toBeTruthy();
  await begun.body(); // the opening, its picture and its cover
  const id = begun.headers()["x-story-id"]!;
  await page.goto(`/#/${id}`);
  await settledOn(page, 0);

  await page.locator("#input").fill("We walk along the shore");
  await page.locator("#input").press("Enter");
  await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
  await settledOn(page, 1);
  // The page is shown; its plate follows (the fake engraver's pause): open the Gallery meanwhile.
  await page.getByRole("button", { name: "Gallery" }).click();
  const plate = page.locator('#panel .gallery-plate[data-number="1"]');
  await expect(plate).toHaveCount(1);
  await expect(plate).not.toHaveClass(/drawn/);
  await expect(plate).toHaveClass(/drawn/, { timeout: 20_000 });
  await expect(plate.locator("img")).toHaveAttribute("src", new RegExp(`^/story-files/${id}/pages/1\\.png`));
});
