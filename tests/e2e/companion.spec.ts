// A companion on the Party ribbon (#224), against the fake engine: words that say Wren joins bring her into the party,
// and words that say she parts send her off. Each test's own telling of the canned story, so no other test's party changes.
import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import { fork, hold, newStory, open, quill, shot, still, turn, write } from "./helpers.js";

const ribbon = (page: Page, name: string) => page.getByRole("button", { name });

/** The page a card asked for is written, and the quill is the reader's again. */
async function written(page: Page, number: number) {
  await still(page, number);
  await expect(quill(page)).toBeEnabled();
}

test("a companion joins the party on its ribbon, and is gone from it when they part", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 0)}`, 0);

  const panel = page.locator("#panel");

  await turn(page, "Wren joins us on the shingle", 1);
  await ribbon(page, "Party").click();
  await expect(panel.locator(".member")).toHaveCount(3);
  const wren = panel.locator(".member", { hasText: "Wren" });
  await expect(wren.locator(".member-class")).toHaveText("Ranger, level 1, she/her");
  await expect(wren.locator(".member-joined")).toHaveText(/^Companion, joined Day 1, /);
  await expect(panel.locator(".member-joined")).toHaveCount(1); // Mira and Bram are the story's own
  await expect(wren.locator(".item", { hasText: "Storm Lantern" })).toBeVisible();
  await expect(wren.locator(".member-concept")).toHaveText("a ferrywoman"); // her plain work (#582): not her class (#494), nor what no page has told
  await wren.scrollIntoViewIfNeeded();
  await shot(page, "party-companion");
  await page.keyboard.press("Escape");

  await turn(page, "Wren parts from us at the headland", 2);
  await ribbon(page, "Party").click();
  await expect(panel.locator(".member")).toHaveCount(2);
  await expect(panel.locator(".member", { hasText: "Wren" })).toHaveCount(0);
  await page.keyboard.press("Escape");

  // She is one of the people again.
  await ribbon(page, "Bestiary").click();
  await expect(panel.locator(".person", { hasText: "Wren" })).toHaveCount(1);
});

test("somebody the party has tied up is Bound in the Bestiary, until the ropes are cut", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 0)}`, 0);
  const wren = page.locator("#panel .person", { hasText: "Wren" });

  await turn(page, "Wren arrives on the shingle", 1);
  await turn(page, "We tie up Wren with the wet rope", 2);
  await ribbon(page, "Bestiary").click();
  await expect(wren.locator(".tag.fate")).toHaveText("Bound");
  // Nobody asks a prisoner to join, and the card says why.
  await expect(wren.getByRole("button", { name: "Ask to join" })).toBeDisabled();
  await expect(wren.locator(".person-barred")).toContainText("Wren is tied up");
  await wren.scrollIntoViewIfNeeded();
  await shot(page, "bestiary-bound", 600);
  await page.keyboard.press("Escape");

  await turn(page, "We cut the ropes off Wren", 3);
  await ribbon(page, "Bestiary").click();
  await expect(wren.locator(".tag.fate")).toHaveText("Here");
  await expect(wren.getByRole("button", { name: "Ask to join" })).toBeEnabled();
});

test("someone here is asked to join from the Bestiary: and a no holds", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 0)}`, 0);
  const panel = page.locator("#panel");

  await turn(page, "Wren arrives on the shingle", 1);
  await ribbon(page, "Bestiary").click();
  const wren = panel.locator(".person", { hasText: "Wren" });
  await expect(wren.getByLabel("How to ask")).toHaveValue("Persuasion");
  await wren.getByLabel("Who asks").selectOption("Bram");
  await wren.getByLabel("How to ask").selectOption("Intimidation");
  await wren.scrollIntoViewIfNeeded();
  await shot(page, "bestiary-ask");
  // From an earlier page too: the book goes to the latest, where the turn is taken.
  await page.keyboard.press("Escape");
  await page.locator("#previous").click();
  await still(page, 0);
  await ribbon(page, "Bestiary").click();
  await wren.getByLabel("Who asks").selectOption("Bram");
  await wren.getByLabel("How to ask").selectOption("Intimidation");
  await wren.getByRole("button", { name: "Ask to join" }).click();
  await written(page, 2);

  // Her no holds for everyone: the button is greyed with the reason, and the typed command is refused with no page.
  await ribbon(page, "Bestiary").click();
  await expect(wren.getByRole("button", { name: "Ask to join" })).toBeDisabled();
  await expect(wren.locator(".person-barred")).toContainText("Wren will not join now");
  await shot(page, "bestiary-ask-barred", 600); // the panel slides in
  await page.keyboard.press("Escape");
  await write(page, "/recruit Wren");
  await expect(page.locator("#quill-note")).toContainText("Wren will not join now");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
});

test("the recruit command brings someone into the party", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 0)}`, 0);
  await turn(page, "Wren arrives on the shingle", 1);
  await turn(page, "/recruit Wren", 2);
  await ribbon(page, "Party").click();
  await expect(page.locator("#panel .member", { hasText: "Wren" })).toHaveCount(1);
});

test("beside the book in a wide window the DM's question can be answered with the mouse", async ({ page, request }) => {
  await page.setViewportSize({ width: 2560, height: 1300 });
  await open(page, `/#/${await fork(request, 0)}`, 0);
  await turn(page, "Wren arrives on the shingle", 1);
  await turn(page, "Wren, will you join us?", 1);
  await page.locator("#table-talk .dm-asks").getByRole("button", { name: "Ask", exact: true }).click({ timeout: 5000 });
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
});

test("typed words that ask someone to join: the DM asks first, and the reader asks or carries on", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 0)}`, 0);
  await turn(page, "Wren arrives on the shingle", 1);
  const asks = page.locator("#table-talk .dm-asks");
  const members = page.locator("#panel .member");
  const words = "Wren, will you join us?";

  // No page is turned: the card asks, and the words stay in the quill.
  await turn(page, words, 1);
  await expect(asks.locator(".table-talk-question")).toHaveText(words);
  await expect(asks.locator(".table-talk-answer")).toHaveText("Ask Wren to join the party?");
  await expect(quill(page)).toHaveValue(words);
  await expect(asks.getByRole("button", { name: "Ask", exact: true })).toBeFocused();
  await shot(page, "companion-offer");

  // A turn that fails leaves the question on the card.
  await page.route("**/turns*", (route) => route.fulfill({ status: 500, body: "{}" }), { times: 1 });
  await asks.getByRole("button", { name: "Carry on" }).click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await expect(quill(page)).toBeEnabled();

  // Carry on: the page is written, she has not joined, and the question goes.
  await asks.getByRole("button", { name: "Carry on" }).click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(asks).toHaveCount(0);
  await expect(quill(page)).toHaveValue("");
  await ribbon(page, "Party").click();
  await expect(members).toHaveCount(2);
  await page.keyboard.press("Escape");

  // The same words again are new words: asked about again, and this time meant.
  await turn(page, words, 2);
  await quill(page).fill("Then we go north."); // what is written meanwhile is not lost
  await asks.getByRole("button", { name: "Ask", exact: true }).click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "3");
  await expect(asks).toHaveCount(0);
  await expect(quill(page)).toHaveValue("Then we go north.");
  await ribbon(page, "Party").click();
  await expect(members).toHaveCount(3);
});

test("an animal is won over with food, and its card is an animal's (#319)", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`, 0);
  const panel = page.locator("#panel");

  // A stray the DM made as a person: nobody has said it is an animal yet, so the ways to ask a person are offered too.
  await turn(page, "Biscuit arrives, sniffing at the packs", 1);
  await ribbon(page, "Bestiary").click();
  const biscuit = panel.locator(".person", { hasText: "Biscuit" });
  await expect(biscuit.getByLabel("How to ask").locator("option")).toHaveText(["Persuasion", "Deception", "Intimidation", "Food (for an animal)"]);
  await biscuit.getByLabel("How to ask").selectOption("Food");
  await biscuit.getByRole("button", { name: "Ask to join" }).click();
  await written(page, 2);
  await ribbon(page, "Party").click();
  const card = panel.locator(".member", { hasText: "Biscuit" });
  await expect(card.locator(".member-class")).toHaveText("Animal companion (mastiff)");
  await expect(card.locator(".member-concept")).toHaveText("Bite +3, 1d6+1 piercing");
  await expect(card.locator(".purse")).toHaveCount(0);
  await expect(card).toContainText("It carries nothing."); // the club it was made with is gone
  await card.scrollIntoViewIfNeeded();
  await shot(page, "party-animal");
  await page.keyboard.press("Escape");

  // A wolf is known for one: it is won over, never by the dog, and without food not at all here.
  await turn(page, "The Grey Wolf arrives at the edge of the light", 3);
  await ribbon(page, "Bestiary").click();
  const wolf = panel.locator(".person", { hasText: "Grey Wolf" });
  await expect(wolf.getByLabel("How to ask").locator("option")).toHaveText(["Animal Handling", "Food"]);
  await expect(wolf.getByLabel("Who asks").locator("option")).toHaveText(["Mira", "Bram"]);
  await shot(page, "bestiary-animal");
  await wolf.getByRole("button", { name: "Win over" }).click();
  await written(page, 4);
  await ribbon(page, "Bestiary").click();
  await expect(wolf.locator(".person-barred")).toContainText("Grey Wolf will not join now");
  await page.keyboard.press("Escape");

  await turn(page, "Biscuit parts from us at the headland", 5);
  await ribbon(page, "Party").click();
  await expect(panel.locator(".member")).toHaveCount(2);
});

test("asking from the Bestiary keeps the quill's words, the reader's choices and the right one of two of a name (#341)", async ({ page, request }) => {
  const id = await fork(request, 0);
  // A second Wren stands beside the first.
  await page.route(`**/api/stories/${id}`, async (route) => {
    const answer = await route.fetch();
    const view = (await answer.json()) as { People: { Id: string; Name: string }[] };
    const wren = view.People.find((person) => person.Name === "Wren");
    if (wren) view.People.push({ ...wren, Id: "wren-2" });
    await route.fulfill({ response: answer, json: view });
  });
  await open(page, `/#/${id}`);
  await turn(page, "Wren arrives on the shingle", 1);

  // The DM answers while the reader chooses: the Bestiary is drawn again, and the choices stay.
  const first = await hold(page, `**/api/stories/${id}/ask`);
  await write(page, "/ask how far is the tower?");
  await expect(quill(page)).toHaveValue("/ask how far is the tower?");
  await ribbon(page, "Bestiary").click();
  const second = page.locator('#panel .person[data-id="wren-2"]');
  const how = second.getByLabel("How to ask");
  await second.getByLabel("Who asks").selectOption("Bram");
  await how.selectOption("Intimidation");
  await how.focus();
  await how.evaluate((select) => select.setAttribute("data-old", ""));
  first.release();
  await expect(how).not.toHaveAttribute("data-old"); // drawn again
  await expect(second.getByLabel("Who asks")).toHaveValue("Bram");
  await expect(how).toHaveValue("Intimidation");
  await expect(how).toBeFocused();
  await page.keyboard.press("Escape");

  // Asked from the card while the DM answers a question: sent once the answer is there.
  const next = await hold(page, `**/api/stories/${id}/ask`);
  await write(page, "/ask is the tide out?");
  await ribbon(page, "Bestiary").click();
  await second.getByRole("button", { name: "Ask to join" }).click();
  await expect(page.locator("#quill-note")).toContainText("will be sent after");
  const sent = page.waitForRequest("**/commands/check");
  next.release();
  expect((await sent).postData()).toContain("/recruit wren-2");

  // A plan not sent yet stays in the quill, and the second Wren is the one asked.
  await quill(page).fill("A long plan, not sent yet.");
  await ribbon(page, "Bestiary").click();
  await second.getByLabel("Who asks").selectOption("Bram");
  const checked = page.waitForRequest("**/commands/check");
  await second.getByRole("button", { name: "Ask to join" }).click();
  expect((await checked).postData()).toContain("/recruit wren-2 with persuasion by Bram");
  await expect(page.locator("#quill-note")).toBeVisible(); // there is no second Wren for the server: refused
  await expect(quill(page)).toHaveValue("A long plan, not sent yet.");
});

test("the DM's question never takes the focus from a form the reader types in (#341)", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 0)}`);
  await turn(page, "Wren arrives on the shingle", 1);
  const held = await hold(page, "**/turns*");
  await write(page, "Wren, will you join us?");
  await page.locator("#library").click();
  await page.locator("[data-characters]").click();
  await page.getByRole("button", { name: "Make a character" }).click();
  const concept = page.locator("#panel [name=concept]");
  await concept.focus();
  held.release();
  await expect(page.locator("#table-talk .dm-asks")).toHaveCount(1);
  await expect(concept).toBeFocused();
});
