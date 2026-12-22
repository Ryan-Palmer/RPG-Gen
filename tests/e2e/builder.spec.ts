// The quest builder (#222), against the fake engine: an answer with "spaceship" in it does not fit and is offered its
// fantasy form; any other fits; the brief is always the same (FakeEngine.brief).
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
  test("a talk: a misfit is offered its fantasy form, and the story begins with the brief", async ({ page }) => {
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
    // A reader who meant it keeps the words; nothing is sent again.
    await press(page, "Answer");
    await press(page, "Keep my words");
    await expect(question(page)).toHaveText("What is the tale about?");
    await expect(talk(page).locator(".talk-words")).toHaveText(["We live on a spaceship"]);
    await press(page, "Never mind the talk");
    await press(page, "Talk it over");
    await say(page, "We live on a spaceship");
    await press(page, "Use it");

    await expect(question(page)).toHaveText("What is the tale about?");
    await say(page, "Somebody steals the city's bells");
    await expect(question(page)).toHaveText("Who will the party meet?");
    await press(page, "You decide");
    await expect(question(page)).toHaveText("Where should the tale go?");
    await press(page, "You decide");
    await expect(question(page)).toHaveText("How long a tale?");
    await shot(page, "talk-scale");

    const asked = page.waitForRequest((request) => new URL(request.url()).pathname === "/api/creation/brief");
    await press(page, "A short tale");
    expect((await asked).postDataJSON()).toEqual({
      Answers: [
        { Topic: "World", Words: "A ship that sails the dark between the stars, steered by a mage at its helm." },
        { Topic: "Quest", Words: "Somebody steals the city's bells" },
      ],
      Scale: "Short",
    });
    // A world is rolled only when asked for: the brief's premise is its line, and the form is filled.
    await expect(talk(page).locator(".talk-brief")).toContainText("Oriel Vane");
    await expect(page.locator("form.wizard [name=title]")).toHaveValue("");
    const rolled = page.waitForRequest((request) => new URL(request.url()).pathname === "/api/creation/roll");
    await press(page, "Roll a world from this");
    expect((await rolled).postDataJSON()).toEqual({ Line: "A city of canals whose bells have all fallen silent." });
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
    await expect(question(page)).toHaveText("What is the tale about?");
    // The answer typed when the reader has had enough is read too, and nothing more is asked.
    await talk(page).locator("textarea").fill("a tide witch");
    const asked = page.waitForRequest((request) => new URL(request.url()).pathname === "/api/creation/brief");
    await press(page, "That is enough");
    expect((await asked).postDataJSON()).toEqual({
      Answers: [
        { Topic: "World", Words: "a cold coast" },
        { Topic: "Quest", Words: "a tide witch" },
      ],
    });
    await expect(talk(page).locator(".talk-brief")).toBeVisible();
    await press(page, "Roll a world from this");
    await expect(page.locator(".surprise-status")).toContainText("Change anything");
    await press(page, "Leave it out");
    await expect(talk(page).locator(".talk-brief")).toHaveCount(0);
    expect(await begin(page)).not.toHaveProperty("Brief");
  });

  test("a failed call keeps the words, and the reader may try again or go on", async ({ page }) => {
    await openTalk(page);
    await page.route("**/api/creation/brief/answer", (route) => route.abort(), { times: 2 });
    await press(page, "Talk it over");
    await say(page, "a cold coast");
    await expect(talk(page).locator(".talk-status")).toContainText("Try again");
    // Going on takes the old failure away.
    await press(page, "You decide");
    await expect(question(page)).toHaveText("What is the tale about?");
    await expect(talk(page).locator(".talk-status")).toHaveText("");
    await press(page, "Never mind the talk");
    await press(page, "Talk it over");
    await say(page, "a cold coast");
    await expect(talk(page).locator(".talk-status")).toContainText("Try again");
    await expect(talk(page).locator("textarea")).toHaveValue("a cold coast");
    await press(page, "Answer");
    await expect(question(page)).toHaveText("What is the tale about?");
  });

  test("the tale does not begin over an unfinished talk, and the talk can be dropped", async ({ page }) => {
    await openTalk(page);
    await press(page, "Talk it over");
    await talk(page).locator("textarea").fill("a cold coast");
    await page.getByRole("button", { name: "Begin this tale" }).click();
    const unfinished = page.locator(".wizard-errors li").filter({ hasText: "the end of your talk" });
    await expect(unfinished).toHaveCount(1);
    await expect(talk(page).locator("textarea")).toHaveValue("a cold coast");

    // While the brief is being written down, too.
    let write = () => {};
    const held = new Promise<void>((resolve) => (write = resolve));
    await page.route("**/api/creation/brief", async (route) => {
      await held;
      await route.continue();
    });
    await press(page, "That is enough");
    await expect(talk(page).locator(".talk-status")).toContainText("writing it down");
    await page.getByRole("button", { name: "Begin this tale" }).click();
    await expect(unfinished).toHaveCount(1);
    write();
    await expect(talk(page).locator(".talk-brief")).toBeVisible();

    await press(page, "Talk again");
    await talk(page).locator("textarea").fill("a warm coast");
    await press(page, "Never mind the talk");
    await page.getByRole("button", { name: "Begin this tale" }).click();
    await expect(unfinished).toHaveCount(0);
  });

  test("a brief leaves the form alone until its world is asked for, and the tale waits for a world being rolled", async ({ page }) => {
    await openTalk(page);
    const lines: string[] = [];
    let release = () => {};
    const held = new Promise<void>((resolve) => (release = resolve));
    await page.route("**/api/creation/roll", async (route) => {
      lines.push((route.request().postDataJSON() as { Line: string }).Line);
      if (lines.length === 1) await held;
      await route.continue();
    });
    await page.locator("[name=surprise]").fill("a heist");
    await page.getByRole("button", { name: "Surprise me" }).click();
    await press(page, "Talk it over");
    await say(page, "a cold coast");
    await press(page, "That is enough");
    await expect(talk(page).locator(".talk-brief")).toBeVisible();
    // Neither the tale nor the brief's own world goes over the one being rolled, and the reader is told.
    await page.getByRole("button", { name: "Begin this tale" }).click();
    await expect(page.locator(".wizard-errors li")).toHaveText(["the world being rolled: wait for it, then begin"]);
    await press(page, "Roll a world from this");
    await expect(page.locator(".surprise-status")).toContainText("ask again when it is here");
    expect(lines).toEqual(["a heist"]);
    release();
    // The reader is told that the brief goes with a world that is not its own.
    await expect(page.locator(".surprise-status")).toContainText("leave it out if it no longer fits");
    await press(page, "Roll a world from this");
    await expect.poll(() => lines).toEqual(["a heist", "A city of canals whose bells have all fallen silent."]);
    await expect(page.locator(".surprise-status")).toContainText("Change anything you like");
  });

  test("the talk may be left while an answer or the brief is waited for, and a late reply changes nothing", async ({ page }) => {
    await openTalk(page);
    for (const [path, words] of [
      ["answer", "We live on a spaceship"],
      ["brief", "a cold coast"],
    ]) {
      let release = () => {};
      const held = new Promise<void>((resolve) => (release = resolve));
      const pattern = path === "answer" ? "**/api/creation/brief/answer" : "**/api/creation/brief";
      const gone = page.waitForEvent("requestfailed", (request) => request.url().endsWith(pattern.slice(2)));
      await page.route(pattern, async (route) => {
        await held;
        await route.continue().catch(() => {}); // dropped by the page meanwhile
      });
      await press(page, "Talk it over");
      if (path === "answer") await say(page, words);
      else {
        await say(page, words);
        await press(page, "That is enough");
      }
      await expect(talk(page).locator(".talk-status")).toContainText("The storyteller is");
      await press(page, "Never mind the talk");
      await gone;
      release();
      // Back at the start, and it stays there: nothing said, nothing asked, no failure told.
      await page.waitForTimeout(500);
      await expect(talk(page).getByRole("button", { name: "Talk it over" })).toBeVisible();
      await expect(talk(page).locator(".talk-said li")).toHaveCount(0);
      await expect(talk(page).locator(".talk-question, .talk-offer, .talk-brief")).toHaveCount(0);
      await expect(talk(page).locator(".talk-status")).toBeEmpty();
      await page.unroute(pattern);
    }
    // A new talk hears nothing of the old ones.
    await press(page, "Talk it over");
    await say(page, "a cold coast");
    await expect(talk(page).locator(".talk-words")).toHaveText(["a cold coast"]);
  });

  test("a brief's person cannot be one of the party", async ({ page }) => {
    await openTalk(page);
    await press(page, "Talk it over");
    await say(page, "a cold coast");
    await press(page, "That is enough");
    await press(page, "Roll a world from this");
    await expect(page.locator(".surprise-status")).toContainText("Change anything");
    await page.locator(".character-card").first().locator("[name=name]").fill("Oriel Vane");
    await page.getByRole("button", { name: "Begin this tale" }).click();
    await expect(page.locator(".wizard-errors li").filter({ hasText: "Oriel Vane is in the party" })).toHaveCount(1);
  });
});
