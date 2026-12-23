// A round of a fight on the page (#102), against the fake engine's canned fight: words about wolves start it, and each
// turn plays the next round. Its own new story, so no other test's story is left mid-fight. The page shows "Round N"
// and the order of battle under the running head, the dice grouped by turn in initiative order (initiative first),
// foe seals in darker wax, and seals with a mark (never a "0") for turns with no die; the bound book heads each round.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");
const takeScreens = process.env.RPGGEN_SCREENS === "1";

async function shot(page: BrowserPage, name: string) {
  if (takeScreens) await page.screenshot({ path: path.join(screens, `${name}.png`) });
}

/** A new story from the fake engine's tale (its opening is the canned story's: Mira and Bram at the cliff foot). */
async function newStory(request: APIRequestContext): Promise<string> {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  expect(response.ok()).toBeTruthy();
  await response.body(); // the opening's events, streamed to the end
  const id = response.headers()["x-story-id"];
  expect(id).toBeTruthy();
  return id!;
}

const right = (page: BrowserPage) => page.locator("#right-page");

/** Write a turn in the quill and wait for its page to settle. */
async function turn(page: BrowserPage, words: string, number: number) {
  await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  await page.locator("#input").fill(words);
  await page.locator("#input").press("Enter");
  await expect(right(page).locator(".live")).toHaveCount(0, { timeout: 20_000 });
  await expect(page.locator("#book")).toHaveAttribute("data-page", String(number));
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
}

const combatants = (page: BrowserPage) => right(page).locator(".order-of-battle .combatant");
const turnNames = (page: BrowserPage) => right(page).locator(".round-dice .turn-name");

test("words that give nobody an act: the DM asks beside the book, once, and the words stay in the quill (#297)", async ({ page, request }) => {
  const id = await newStory(request);
  await page.goto(`/#/${id}`);
  await turn(page, "Wolves come out of the dusk: Mira draws her sword", 1);

  // No page is turned; the card asks, and the quill keeps the words with the caret after them.
  await turn(page, "We keep fighting.", 1);
  const asks = page.locator("#table-talk .dm-asks");
  await expect(asks.locator(".table-talk-question")).toHaveText("We keep fighting.");
  await expect(asks.locator(".table-talk-answer")).toHaveText("What do Mira and Bram do?");
  await expect(asks.getByRole("button")).toHaveCount(0); // answered in the quill, not with a button
  await expect(page.locator("#input")).toHaveValue("We keep fighting.");
  await expect(page.locator("#input")).toBeFocused();
  await expect(page.locator("#voice")).toHaveAttribute("data-state", "live"); // the question is read aloud
  await shot(page, "fight-dm-asks");

  // A turn that fails leaves the question on the card: it still waits for its answer.
  await page.route("**/turns*", (route) => route.fulfill({ status: 500, body: "{}" }), { times: 1 });
  await page.locator("#input").press("Enter");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1", { timeout: 20_000 });
  await expect(page.locator("#input")).toBeFocused();
  await expect(asks).toHaveCount(1);

  // The answer is added to the words. It says the same vague thing, and is played all the same: never asked twice.
  await page.locator("#input").pressSequentially(" Bram too.");
  await page.locator("#input").press("Enter");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2", { timeout: 20_000 });
  await expect(right(page).locator(".round-label")).toHaveText("Round 2");
  await expect(asks).toHaveCount(0);
  await expect(page.locator("#input")).toHaveValue("");
});

test("the text page shows the DM's question and sends the answer (#297)", async ({ page, request }) => {
  const id = await newStory(request);
  await page.goto("/text.html");
  await page.locator("#stories").selectOption(id);
  const send = async (words: string) => {
    await page.locator("#input").fill(words);
    await page.locator("#input").press("Enter");
  };
  await send("Wolves come out of the dusk: Mira draws her sword");
  await expect(page.locator("#input")).toHaveValue("", { timeout: 20_000 });
  await send("We keep fighting.");
  await expect(page.locator("#status")).toContainText("What do Mira and Bram do?", { timeout: 20_000 });
  await expect(page.locator("#input")).toHaveValue("We keep fighting.");
  await page.locator("#input").press("Enter");
  await expect(page.locator("#input")).toHaveValue("", { timeout: 20_000 });
});

test("a question the reader was never shown is asked again (#297)", async ({ page, request }) => {
  const id = await newStory(request);
  await page.goto(`/#/${id}`);
  await turn(page, "Wolves come out of the dusk: Mira draws her sword", 1);
  // The story cannot be read again after the DM's question, so the card never shows it.
  await page.route(`**/api/stories/${id}`, (route) => route.fulfill({ status: 500, body: "{}" }));
  const asked = page.waitForResponse((response) => response.url().includes("/turns"));
  await page.locator("#input").fill("We keep fighting.");
  await page.locator("#input").press("Enter");
  await (await asked).finished();
  await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  await expect(page.locator("#table-talk .dm-asks")).toHaveCount(0);
  await page.unroute(`**/api/stories/${id}`);
  await page.locator("#input").press("Enter");
  await expect(page.locator("#table-talk .dm-asks")).toHaveCount(1, { timeout: 20_000 });
});

test("a command that leaves a hero out: the DM asks about them, and an order after a semicolon answers (#297)", async ({ page, request }) => {
  const id = await newStory(request);
  await page.goto(`/#/${id}`);
  await turn(page, "Wolves come out of the dusk: Mira draws her sword", 1);
  await page.locator("#input").pressSequentially("/attack grey");
  await page.locator("#input").press("Enter"); // accept "Grey Wolf"
  await page.locator("#input").press("Enter"); // send it
  await expect(page.locator("#table-talk .dm-asks .table-talk-answer")).toHaveText("What does Bram do?");
  await expect(page.locator("#quill-note")).toContainText("after a semicolon");
  await expect(page.locator("#input")).toHaveValue(/^\/attack Grey Wolf/);
  await page.locator("#input").pressSequentially("; bram: /dodge");
  await page.locator("#input").press("Enter");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2", { timeout: 20_000 });
  await expect(page.locator("#table-talk .dm-asks")).toHaveCount(0);
});

test("a fight on the page: Round N, the order of battle, dice by turn, foe seals, and no 0 seal", async ({ page, request }) => {
  const id = await newStory(request);
  await page.goto(`/#/${id}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await expect(right(page).locator(".battle")).toHaveCount(0); // no fight yet

  // Round 1: initiative first, then Mira, the grey wolf, the scarred wolf closing in; Bram had no order.
  await turn(page, "Wolves come out of the dusk: Mira draws her sword", 1);
  await expect(right(page).locator(".round-label")).toHaveText("Round 1");
  await expect(combatants(page).locator(".combatant-name")).toHaveText(["Mira", "Grey Wolf", "Scarred Wolf", "Bram"]);
  await expect(combatants(page).locator(".combatant-health")).toHaveText(["unhurt", "bloodied", "unhurt", "hurt"]);
  // Each foe's distance as the page ends (#198): the scarred wolf closed from far off; the party has none.
  await expect(combatants(page).locator(".combatant-zone")).toHaveText(["close", "a move away"]);
  await expect(right(page).locator(".combatant.side-party .combatant-zone")).toHaveCount(0);
  await expect(combatants(page).nth(2)).toHaveAttribute("title", "Scarred Wolf: unhurt, a move away");
  await expect(right(page).locator(".combatant.defaulted .combatant-name")).toHaveText("Bram");
  await expect(right(page).locator(".combatant-default")).toHaveText("kept on guard");
  await expect(right(page).locator(".combatant.side-foe")).toHaveCount(2);

  await expect(turnNames(page)).toHaveText(["Initiative", "Mira", "Grey Wolf", "Scarred Wolf"]);
  const initiative = right(page).locator(".turn-initiative .badge");
  await expect(initiative).toHaveCount(3);
  await expect(initiative.locator(".badge-verdict")).toHaveText(["Initiative 18", "Initiative 14", "Initiative 4"]);
  await expect(initiative.nth(1)).toHaveClass(/side-foe/); // the wolves' shared roll is a foe seal
  await expect(right(page).locator('.turn-group.side-foe[data-turn="grey-wolf"] .badge.side-foe')).toHaveCount(1);
  const closed = right(page).locator(".badge.outcome-closed");
  await expect(closed.locator(".seal-mark")).toHaveText("→");
  await expect(closed.locator(".badge-what")).toHaveText("closes on Bram");
  await expect(right(page).locator(".seal-number", { hasText: /^0$/ })).toHaveCount(0);

  // Foe seals are a darker wax than the party's.
  const wax = (selector: string) =>
    right(page).locator(selector).first().evaluate((seal) => getComputedStyle(seal).getPropertyValue("--wax").trim());
  expect(await wax('[data-turn="mira"] .seal')).not.toBe(await wax('[data-turn="grey-wolf"] .seal'));
  await shot(page, "fight-round-1");

  // Round 2: the grey wolf is slain and loses its turn; Bram goes down and makes a death save.
  // The words give Mira no order: she repeats her last attack, and the mark says so (#301).
  await turn(page, "Strike the grey one down!", 2);
  await expect(right(page).locator(".combatant.defaulted .combatant-name")).toHaveText("Mira");
  await expect(right(page).locator(".combatant-default")).toHaveText("pressed the attack");
  await expect(right(page).locator(".round-label")).toHaveText("Round 2");
  await expect(combatants(page).locator(".combatant-health")).toHaveText(["unhurt", "dead", "unhurt", "down"]);
  await expect(combatants(page).locator(".combatant-zone")).toHaveText(["close"]); // none for the dead wolf
  await expect(turnNames(page)).toHaveText(["Mira", "Grey Wolf", "Scarred Wolf", "Bram"]);
  const skipped = right(page).locator(".badge.outcome-skipped");
  await expect(skipped.locator(".seal-mark")).toHaveText("–");
  await expect(skipped.locator(".badge-verdict")).toHaveText("Turn lost");
  await expect(right(page).locator('[data-turn="bram"] .badge-what')).toHaveText("death saving throw");
  await expect(right(page).locator(".seal-number", { hasText: /^0$/ })).toHaveCount(0);
  await shot(page, "fight-round-2");

  // Round 3: the scarred wolf falls and the fight is won; the next page is no round.
  await turn(page, "Mira finishes the scarred wolf", 3);
  await expect(right(page).locator(".round-label")).toHaveText("Round 3");
  await expect(combatants(page).locator(".combatant-health")).toHaveText(["unhurt", "dead", "dead", "down"]);
  await expect(right(page).locator(".badge.outcome-critical")).toHaveCount(1);

  // Paging back shows an earlier round as it was.
  await page.goto(`/#/${id}/1`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await expect(right(page).locator(".round-label")).toHaveText("Round 1");

  // The story view never carries the seed or the fight's numbers beyond the dice.
  const view = await (await request.get(`/api/stories/${id}`)).json();
  expect(JSON.stringify(view)).not.toContain("Seed");
  expect(JSON.stringify(view.Dice)).not.toContain("Hp");

  // The bound book: each round headed, its order of battle, its notes grouped by turn.
  const book = await (await request.get(`/api/stories/${id}/book`)).text();
  expect(book).toContain('<p class="round-head">Round 1</p>');
  expect(book).toContain("Order of battle: Mira (unhurt), Grey Wolf (bloodied, close), Scarred Wolf (unhurt, a move away), Bram (hurt)");
  expect(book).toContain('<p class="turn-head">Initiative</p>');
  expect(book).toContain("loses the turn (dead).");

  // The printed round 1 spread, as the browser lays it out.
  await page.goto(`/api/stories/${id}/book`);
  const spread = page.locator("#page-1");
  await expect(spread.locator(".round-head")).toHaveText("Round 1");
  await expect(spread.locator(".marginalia .turn")).toHaveCount(4); // initiative, Mira, Grey Wolf, Scarred Wolf
  if (takeScreens) await spread.screenshot({ path: path.join(screens, "fight-book-round-1.png") });
});

test("round pages fit a phone: the order of battle and the turns stack", async ({ page, request }) => {
  const id = await newStory(request);
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/#/${id}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await turn(page, "The wolves!", 1);
  await expect(page.locator(".round-label").first()).toBeVisible();
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow).toBeLessThanOrEqual(0);
  await shot(page, "fight-phone");
});
