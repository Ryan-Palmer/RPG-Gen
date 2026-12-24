// A companion on the Party ribbon (#224), against the fake engine: words that say Wren joins bring her into the party,
// and words that say she parts send her off. Its own new story, so no other test's party changes.
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");
const takeScreens = process.env.RPGGEN_SCREENS === "1";

async function turn(page: BrowserPage, words: string, number: number) {
  await expect(page.locator("#input")).toBeEnabled();
  await page.locator("#input").fill(words);
  await page.locator("#input").press("Enter");
  await expect(page.locator("#book")).toHaveAttribute("data-page", String(number));
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
}

test("a companion joins the party on its ribbon, and is gone from it when they part", async ({ page, request }) => {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  await response.body(); // the opening's events, streamed to the end
  await page.goto(`/#/${response.headers()["x-story-id"]}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");

  const panel = page.locator("#panel");
  const ribbon = (name: string) => page.getByRole("button", { name });

  await turn(page, "Wren joins us on the shingle", 1);
  await ribbon("Party").click();
  await expect(panel.locator(".member")).toHaveCount(3);
  const wren = panel.locator(".member", { hasText: "Wren" });
  await expect(wren.locator(".member-class")).toHaveText("Ranger, level 1, she/her");
  await expect(wren.locator(".member-joined")).toHaveText(/^Companion, joined Day 1, /);
  await expect(panel.locator(".member-joined")).toHaveCount(1); // Mira and Bram are the story's own
  await expect(wren.locator(".item", { hasText: "Storm Lantern" })).toBeVisible();
  await expect(panel).not.toContainText("wrecker"); // her secret role (#238)
  await wren.scrollIntoViewIfNeeded();
  if (takeScreens) await page.screenshot({ path: path.join(screens, "party-companion.png") });
  await page.keyboard.press("Escape");

  await turn(page, "Wren parts from us at the headland", 2);
  await ribbon("Party").click();
  await expect(panel.locator(".member")).toHaveCount(2);
  await expect(panel.locator(".member", { hasText: "Wren" })).toHaveCount(0);
  await page.keyboard.press("Escape");

  // She is one of the people again.
  await ribbon("Bestiary").click();
  await expect(panel.locator(".person", { hasText: "Wren" })).toHaveCount(1);
});

test("someone here is asked to join from the Bestiary: and a no holds", async ({ page, request }) => {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  await response.body();
  await page.goto(`/#/${response.headers()["x-story-id"]}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  const panel = page.locator("#panel");
  const ribbon = (name: string) => page.getByRole("button", { name });
  const written = async (number: number) => {
    await expect(page.locator("#book")).toHaveAttribute("data-page", String(number));
    await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
    await expect(page.locator("#input")).toBeEnabled();
  };

  await turn(page, "Wren arrives on the shingle", 1);
  await ribbon("Bestiary").click();
  const wren = panel.locator(".person", { hasText: "Wren" });
  await expect(wren.getByLabel("How to ask")).toHaveValue("Persuasion");
  await wren.getByLabel("Who asks").selectOption("Bram");
  await wren.getByLabel("How to ask").selectOption("Intimidation");
  await wren.scrollIntoViewIfNeeded();
  if (takeScreens) await page.screenshot({ path: path.join(screens, "bestiary-ask.png") });
  // From an earlier page too: the book goes to the latest, where the turn is taken.
  await page.keyboard.press("Escape");
  await page.locator("#previous").click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await ribbon("Bestiary").click();
  await wren.getByLabel("Who asks").selectOption("Bram");
  await wren.getByLabel("How to ask").selectOption("Intimidation");
  await wren.getByRole("button", { name: "Ask to join" }).click();
  await written(2);

  // Her no holds for everyone: the button is greyed with the reason, and the typed command is refused with no page.
  await ribbon("Bestiary").click();
  await expect(wren.getByRole("button", { name: "Ask to join" })).toBeDisabled();
  await expect(wren.locator(".person-barred")).toContainText("Wren will not join now");
  if (takeScreens) {
    await page.waitForTimeout(600); // the panel slides in
    await page.screenshot({ path: path.join(screens, "bestiary-ask-barred.png") });
  }
  await page.keyboard.press("Escape");
  await page.locator("#input").fill("/recruit Wren");
  await page.locator("#input").press("Enter");
  await expect(page.locator("#quill-note")).toContainText("Wren will not join now");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
});

test("the recruit command brings someone into the party", async ({ page, request }) => {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  await response.body();
  await page.goto(`/#/${response.headers()["x-story-id"]}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await turn(page, "Wren arrives on the shingle", 1);
  await turn(page, "/recruit Wren", 2);
  await page.getByRole("button", { name: "Party" }).click();
  await expect(page.locator("#panel .member", { hasText: "Wren" })).toHaveCount(1);
});

test("typed words that ask someone to join: the DM asks first, and the reader asks or carries on", async ({ page, request }) => {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  await response.body();
  await page.goto(`/#/${response.headers()["x-story-id"]}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await turn(page, "Wren arrives on the shingle", 1);
  const asks = page.locator("#table-talk .dm-asks");
  const members = page.locator("#panel .member");
  const words = "Wren, will you join us?";

  // No page is turned: the card asks, and the words stay in the quill.
  await turn(page, words, 1);
  await expect(asks.locator(".table-talk-question")).toHaveText(words);
  await expect(asks.locator(".table-talk-answer")).toHaveText("Ask Wren to join the party?");
  await expect(page.locator("#input")).toHaveValue(words);
  await expect(asks.getByRole("button", { name: "Ask", exact: true })).toBeFocused();
  if (takeScreens) await page.screenshot({ path: path.join(screens, "companion-offer.png") });

  // A turn that fails leaves the question on the card.
  await page.route("**/turns*", (route) => route.fulfill({ status: 500, body: "{}" }), { times: 1 });
  await asks.getByRole("button", { name: "Carry on" }).click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await expect(page.locator("#input")).toBeEnabled();

  // Carry on: the page is written, she has not joined, and the question goes.
  await asks.getByRole("button", { name: "Carry on" }).click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(asks).toHaveCount(0);
  await expect(page.locator("#input")).toHaveValue("");
  await page.getByRole("button", { name: "Party" }).click();
  await expect(members).toHaveCount(2);
  await page.keyboard.press("Escape");

  // The same words again are new words: asked about again, and this time meant.
  await turn(page, words, 2);
  await page.locator("#input").fill("Then we go north."); // what is written meanwhile is not lost
  await asks.getByRole("button", { name: "Ask", exact: true }).click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "3");
  await expect(asks).toHaveCount(0);
  await expect(page.locator("#input")).toHaveValue("Then we go north.");
  await page.getByRole("button", { name: "Party" }).click();
  await expect(members).toHaveCount(3);
});

test("an animal is won over with food, and its card is an animal's (#319)", async ({ page, request }) => {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  await response.body();
  await page.goto(`/#/${response.headers()["x-story-id"]}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  const panel = page.locator("#panel");
  const ribbon = (name: string) => page.getByRole("button", { name });
  const written = async (number: number) => {
    await expect(page.locator("#book")).toHaveAttribute("data-page", String(number), { timeout: 20_000 });
    await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  };

  // A stray the DM made as a person: nobody has said it is an animal yet, so the ways to ask a person are offered too.
  await turn(page, "Biscuit arrives, sniffing at the packs", 1);
  await ribbon("Bestiary").click();
  const biscuit = panel.locator(".person", { hasText: "Biscuit" });
  await expect(biscuit.getByLabel("How to ask").locator("option")).toHaveText(["Persuasion", "Deception", "Intimidation", "Food"]);
  await biscuit.getByLabel("How to ask").selectOption("Food");
  await biscuit.getByRole("button", { name: "Ask to join" }).click();
  await written(2);
  await ribbon("Party").click();
  const card = panel.locator(".member", { hasText: "Biscuit" });
  await expect(card.locator(".member-class")).toHaveText("Animal companion (mastiff)");
  await expect(card.locator(".member-concept")).toHaveText("Bite +3, 1d6+1 piercing");
  await expect(card.locator(".purse")).toHaveCount(0);
  await expect(card).toContainText("It carries nothing."); // the club it was made with is gone
  await card.scrollIntoViewIfNeeded();
  if (takeScreens) await page.screenshot({ path: path.join(screens, "party-animal.png") });
  await page.keyboard.press("Escape");

  // A wolf is known for one: it is won over, never by the dog, and without food not at all here.
  await turn(page, "The Grey Wolf arrives at the edge of the light", 3);
  await ribbon("Bestiary").click();
  const wolf = panel.locator(".person", { hasText: "Grey Wolf" });
  await expect(wolf.getByLabel("How to ask").locator("option")).toHaveText(["Animal Handling", "Food"]);
  await expect(wolf.getByLabel("Who asks").locator("option")).toHaveText(["Mira", "Bram"]);
  if (takeScreens) await page.screenshot({ path: path.join(screens, "bestiary-animal.png") });
  await wolf.getByRole("button", { name: "Win over" }).click();
  await written(4);
  await ribbon("Bestiary").click();
  await expect(wolf.locator(".person-barred")).toContainText("Grey Wolf will not join now");
  await page.keyboard.press("Escape");

  await turn(page, "Biscuit parts from us at the headland", 5);
  await ribbon("Party").click();
  await expect(panel.locator(".member")).toHaveCount(2);
});

test("asking from the Bestiary keeps the quill's words, the reader's choices and the right one of two of a name (#341)", async ({ page, request }) => {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  await response.body();
  const id = response.headers()["x-story-id"]!;
  // A second Wren stands beside the first.
  await page.route(`**/api/stories/${id}`, async (route) => {
    const answer = await route.fetch();
    const view = (await answer.json()) as { People: { Id: string; Name: string }[] };
    const wren = view.People.find((person) => person.Name === "Wren");
    if (wren) view.People.push({ ...wren, Id: "wren-2" });
    await route.fulfill({ response: answer, json: view });
  });
  await page.goto(`/#/${id}`);
  await turn(page, "Wren arrives on the shingle", 1);

  // The DM answers while the reader chooses: the Bestiary is drawn again, and the choices stay.
  let release = () => {};
  const held = new Promise<void>((resolve) => (release = resolve));
  await page.route(`**/api/stories/${id}/ask`, async (route) => {
    await held;
    await route.continue();
  });
  await page.locator("#input").fill("/ask how far is the tower?");
  await page.locator("#input").press("Enter");
  await expect(page.locator("#input")).toHaveValue("/ask how far is the tower?");
  await page.getByRole("button", { name: "Bestiary" }).click();
  const second = page.locator('#panel .person[data-id="wren-2"]');
  const how = second.getByLabel("How to ask");
  await second.getByLabel("Who asks").selectOption("Bram");
  await how.selectOption("Intimidation");
  await how.focus();
  await how.evaluate((select) => select.setAttribute("data-old", ""));
  release();
  await expect(how).not.toHaveAttribute("data-old"); // drawn again
  await expect(second.getByLabel("Who asks")).toHaveValue("Bram");
  await expect(how).toHaveValue("Intimidation");
  await expect(how).toBeFocused();
  await page.keyboard.press("Escape");

  // Asked from the card while the DM answers a question: sent once the answer is there.
  let answer = () => {};
  const waiting = new Promise<void>((resolve) => (answer = resolve));
  await page.unroute(`**/api/stories/${id}/ask`);
  await page.route(`**/api/stories/${id}/ask`, async (route) => {
    await waiting;
    await route.continue();
  });
  await page.locator("#input").fill("/ask is the tide out?");
  await page.locator("#input").press("Enter");
  await page.getByRole("button", { name: "Bestiary" }).click();
  await second.getByRole("button", { name: "Ask to join" }).click();
  await expect(page.locator("#quill-note")).toContainText("will be sent after");
  const sent = page.waitForRequest("**/commands/check");
  answer();
  expect((await sent).postData()).toContain("/recruit wren-2");

  // A plan not sent yet stays in the quill, and the second Wren is the one asked.
  await page.locator("#input").fill("A long plan, not sent yet.");
  await page.getByRole("button", { name: "Bestiary" }).click();
  await second.getByLabel("Who asks").selectOption("Bram");
  const checked = page.waitForRequest("**/commands/check");
  await second.getByRole("button", { name: "Ask to join" }).click();
  expect((await checked).postData()).toContain("/recruit wren-2 with persuasion by Bram");
  await expect(page.locator("#quill-note")).toBeVisible(); // there is no second Wren for the server: refused
  await expect(page.locator("#input")).toHaveValue("A long plan, not sent yet.");
});

test("the DM's question never takes the focus from a form the reader types in (#341)", async ({ page, request }) => {
  const response = await request.post("/api/stories", { data: { Tale: "canned" } });
  await response.body();
  await page.goto(`/#/${response.headers()["x-story-id"]}`);
  await turn(page, "Wren arrives on the shingle", 1);
  let release = () => {};
  const held = new Promise<void>((resolve) => (release = resolve));
  await page.route("**/turns*", async (route) => {
    await held;
    await route.continue();
  });
  await page.locator("#input").fill("Wren, will you join us?");
  await page.locator("#input").press("Enter");
  await page.locator("#library").click();
  await page.locator("[data-characters]").click();
  await page.getByRole("button", { name: "Make a character" }).click();
  const concept = page.locator("#panel [name=concept]");
  await concept.focus();
  release();
  await expect(page.locator("#table-talk .dm-asks")).toHaveCount(1);
  await expect(concept).toBeFocused();
});
