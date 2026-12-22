// The quest builder (#222), against the fake engine: an answer with "spaceship" in it does not fit and is offered its
// fantasy form; any other is asked its topic's first follow-up; the brief is always the same (FakeEngine.brief).
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");

async function shot(page: BrowserPage, name: string) {
  if (process.env.RPGGEN_SCREENS !== "1") return;
  await page.waitForTimeout(800); // let the panel finish fading in
  await page.screenshot({ path: path.join(screens, `${name}.png`) });
}

async function openTalk(page: BrowserPage) {
  await page.goto("/#/silver-compass");
  await expect(page.locator("#right-page .page-content")).toBeVisible(); // opened: opening a story closes the panel
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await page.getByRole("button", { name: "New story" }).click();
  await page.locator("[data-own]").click();
  await expect(page.locator("form.wizard")).toBeVisible();
}

const talk = (page: BrowserPage) => page.locator(".talk");
const press = (page: BrowserPage, name: string) => talk(page).getByRole("button", { name }).click();
const question = (page: BrowserPage) => talk(page).locator(".talk-question");

async function say(page: BrowserPage, words: string) {
  await talk(page).locator("textarea").fill(words);
  await talk(page).locator("textarea").press("Enter");
}

/** Begin the tale and give back the request's body. */
async function begin(page: BrowserPage) {
  const begun = page.waitForRequest((request) => request.method() === "POST" && new URL(request.url()).pathname === "/api/stories");
  await page.getByRole("button", { name: "Begin this tale" }).click();
  const body = (await begun).postDataJSON() as Record<string, unknown>;
  await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 20_000 });
  return body;
}

test.describe("the quest builder", () => {
  test("a talk: a misfit is offered its fantasy form, an answer may have a follow-up, and the story begins with the brief", async ({ page }) => {
    await openTalk(page);
    await shot(page, "talk-start");
    await press(page, "Talk it over");
    await expect(question(page)).toHaveText("What kind of world is it?");
    await shot(page, "talk-question");

    await say(page, "We live on a spaceship");
    await expect(talk(page).locator(".talk-offer")).toContainText("a mage at its helm");
    await shot(page, "talk-offer");
    // Said another way: the words are still there to change.
    await press(page, "Say it another way");
    await expect(talk(page).locator("textarea")).toHaveValue("We live on a spaceship");
    await press(page, "Answer");
    await press(page, "Use it");

    await expect(question(page)).toHaveText("What is the tale about?");
    await say(page, "Somebody steals the city's bells");
    await expect(question(page)).toHaveText("Who or what stands in the way?");
    await shot(page, "talk-follow-up");
    await say(page, "A guild of night founders");

    await expect(question(page)).toHaveText("Who will the party meet?");
    await press(page, "You decide");
    await expect(question(page)).toHaveText("Where should the tale go?");
    await press(page, "You decide");
    await expect(question(page)).toHaveText("How long a tale?");
    await shot(page, "talk-scale");

    const asked = page.waitForRequest((request) => new URL(request.url()).pathname === "/api/creation/brief");
    const rolled = page.waitForRequest((request) => new URL(request.url()).pathname === "/api/creation/roll");
    await press(page, "A short tale");
    expect((await asked).postDataJSON()).toEqual({
      Answers: [
        { Topic: "World", Words: "A ship that sails the dark between the stars, steered by a mage at its helm." },
        { Topic: "Quest", Words: "Somebody steals the city's bells", FollowUp: ["Opponent", "A guild of night founders"] },
      ],
      Scale: "Short",
    });
    // The brief's premise is the line the world is rolled from, and the form is filled.
    expect((await rolled).postDataJSON()).toEqual({ Line: "A city of canals whose bells have all fallen silent." });
    await expect(talk(page).locator(".talk-brief")).toContainText("Oriel Vane");
    await expect(page.locator("form.wizard [name=title]")).toHaveValue("The Canal Job");
    await expect(page.locator(".surprise-status")).toContainText("Change anything");
    await expect(page.locator(".wizard-errors")).toBeHidden();
    await page.locator("form.wizard").evaluate((form) => form.scrollIntoView());
    await shot(page, "talk-brief");

    const body = await begin(page);
    expect(body.Brief).toMatchObject({ MainQuest: "Find who is stealing the city's bells.", Scale: "Short" });
    await expect(page.locator("#story-title")).toHaveText("The Canal Job");
  });

  test("the talk may be left at any point, and a brief may be left out: the story begins as it always did", async ({ page }) => {
    await openTalk(page);
    // Nothing said: no brief is written.
    await press(page, "Talk it over");
    await press(page, "That is enough");
    await expect(talk(page).locator(".talk-status")).toContainText("Nothing asked for");
    await expect(talk(page).locator(".talk-brief")).toHaveCount(0);

    // One answer and enough: the brief comes; then it is left out.
    await press(page, "Talk it over");
    await say(page, "a cold coast");
    await expect(question(page)).toHaveText("Who holds the power there, and who wants it?");
    await press(page, "That is enough");
    await expect(talk(page).locator(".talk-brief")).toBeVisible();
    await expect(page.locator(".surprise-status")).toContainText("Change anything");
    await press(page, "Leave it out");
    await expect(talk(page).locator(".talk-brief")).toHaveCount(0);
    expect(await begin(page)).not.toHaveProperty("Brief");
  });

  test("a failed call keeps the words, and the reader may try again or go on", async ({ page }) => {
    await openTalk(page);
    await page.route("**/api/creation/brief/answer", (route) => route.abort(), { times: 1 });
    await press(page, "Talk it over");
    await say(page, "a cold coast");
    await expect(talk(page).locator(".talk-status")).toContainText("Try again");
    await expect(talk(page).locator("textarea")).toHaveValue("a cold coast");
    await press(page, "Answer");
    await expect(question(page)).toHaveText("Who holds the power there, and who wants it?");
  });

  test("a brief's person cannot be one of the party", async ({ page }) => {
    await openTalk(page);
    await press(page, "Talk it over");
    await say(page, "a cold coast");
    await press(page, "That is enough");
    await expect(page.locator(".surprise-status")).toContainText("Change anything");
    await page.locator(".character-card").first().locator("[name=name]").fill("Oriel Vane");
    await page.getByRole("button", { name: "Begin this tale" }).click();
    await expect(page.locator(".wizard-errors li").filter({ hasText: "Oriel Vane is in the party" })).toHaveCount(1);
  });
});
