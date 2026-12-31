// The quill's slash commands (#89, part B) against the fake engine: the completion popup, a command turning a
// page, a refused command keeping its words with the reason beside them, and the book commands done in the page.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";
import { pageCount, quill, story, write } from "./helpers.js";

/** The Default actor's verbs, as the quill offers them. */
async function verbs(request: APIRequestContext) {
  const response = await request.get(`/api/stories/${story}/commands`);
  expect(response.ok()).toBeTruthy();
  const completions = (await response.json()) as {
    Default?: string;
    Actors: { Actor: string; Verbs: { Verb: string; Arguments: { Choices: { Value: string; Note?: string }[] }[] }[] }[];
  };
  const actor = completions.Actors.find((candidate) => candidate.Actor === completions.Default) ?? completions.Actors[0];
  return actor!.Verbs;
}

const popup = (page: BrowserPage) => page.locator("#quill-options");
const options = (page: BrowserPage) => page.locator("#quill-options [role=option]");

/** Open the story on its latest page, with the quill free and focused. */
async function openLatest(page: BrowserPage, request: APIRequestContext) {
  const count = await pageCount(request);
  await page.goto(`/#/${story}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", String(count - 1));
  await expect(quill(page)).toBeEnabled();
  await quill(page).focus();
  return count;
}

test.describe("slash commands in the quill", () => {
  test("typing / offers the commands, then each argument's choices; keyboard first", async ({ page, request }) => {
    await openLatest(page, request);
    await quill(page).pressSequentially("/");
    await expect(popup(page)).toBeVisible();
    await expect(quill(page)).toHaveAttribute("aria-expanded", "true");
    await expect(options(page).filter({ hasText: "/rest short|long" })).toHaveCount(1);
    await expect(options(page).filter({ hasText: "/party" })).toHaveCount(1);

    await quill(page).pressSequentially("res");
    await expect(options(page)).toHaveCount(1);
    await expect(options(page).first()).toHaveAttribute("aria-selected", "true");
    await quill(page).press("Tab");
    await expect(quill(page)).toHaveValue("/rest ");
    await expect(options(page)).toHaveText(["short", "long"]);
    await quill(page).press("ArrowDown");
    await expect(options(page).nth(1)).toHaveAttribute("aria-selected", "true");
    await expect(quill(page)).toHaveAttribute("aria-activedescendant", "quill-option-1");
    await quill(page).press("Escape");
    await expect(popup(page)).toBeHidden();
    await expect(quill(page)).toHaveAttribute("aria-expanded", "false");
    await expect(quill(page)).toHaveValue("/rest ");

    // An argument completes from the story: the exits from here, as the server lists them.
    const ways = (await verbs(request)).find((verb) => verb.Verb === "go")!.Arguments[0]!.Choices;
    const exits = ways.map((choice) => choice.Value);
    expect(exits.length).toBeGreaterThan(0);
    expect(ways.some((way) => way.Note)).toBe(true); // where it leads
    await quill(page).fill("");
    await quill(page).pressSequentially("/go ");
    await expect(options(page)).toHaveText(ways.map((way) => way.Value + (way.Note ?? "")));
    await quill(page).press("Enter"); // accepts the first exit; the page is not turned
    await expect(quill(page)).toHaveValue(`/go ${exits[0]} `);
    await expect(popup(page)).toBeHidden();
  });

  test("a command turns a page and is stored as typed", async ({ page, request }) => {
    const count = await openLatest(page, request);
    await quill(page).pressSequentially("/rest s");
    await quill(page).press("Enter"); // accept "short"
    await expect(quill(page)).toHaveValue("/rest short ");
    await quill(page).press("Enter"); // send it
    await expect(page.locator("#book")).toHaveAttribute("data-page", String(count));
    await expect(quill(page)).toBeEnabled();
    await expect(quill(page)).toHaveValue("");
    await expect(page.locator("#right-page .action")).toHaveText("The party rests for about an hour"); // in words
    expect(await pageCount(request)).toBe(count + 1);
    const pages = ((await (await request.get(`/api/stories/${story}`)).json()) as { Pages: { Input: string }[] }).Pages;
    expect(pages.at(-1)!.Input).toBe("/rest short");
  });

  test("a refused command keeps its words, with the reason by the quill, and turns no page", async ({ page, request }) => {
    const count = await openLatest(page, request);
    await write(page, "/go nowhere-at-all");
    await expect(page.locator("#quill-note")).toHaveText(/no way from here is called "nowhere-at-all"; you can go to [A-Z]/);
    await expect(quill(page)).toHaveValue("/go nowhere-at-all");
    await expect(quill(page)).toBeFocused();
    await expect(page.locator("#book")).toHaveAttribute("data-page", String(count - 1));
    expect(await pageCount(request)).toBe(count);
    // Typing again clears the reason.
    await quill(page).press("Backspace");
    await expect(page.locator("#quill-note")).toBeHidden();
  });

  test("book commands open a ribbon, bind the book and tear out a page, with no turn", async ({ page, request }) => {
    const count = await openLatest(page, request);
    await write(page, "/party");
    await expect(page.locator("#panel")).toBeVisible();
    await expect(page.locator("#panel")).toHaveAttribute("data-panel", "party");
    await expect(quill(page)).toHaveValue("");

    await quill(page).fill("/bind");
    const [bound] = await Promise.all([page.waitForEvent("popup"), quill(page).press("Enter")]);
    expect(bound.url()).toContain(`/api/stories/${story}/book`);
    await bound.close();
    expect(await pageCount(request)).toBe(count);

    // Tear out the page the command wrote (once its plate is drawn: the tear-out waits for the engraver).
    await expect(page.locator("#undo")).toBeVisible();
    page.once("dialog", (dialog) => void dialog.accept());
    await write(page, "/tear-out");
    await expect(page.locator("#book")).toHaveAttribute("data-page", String(count - 2));
    expect(await pageCount(request)).toBe(count - 1);
  });

  test("a power of a hero who is not in front is offered with that hero's name", async ({ page, request }) => {
    const strike = (Verb: string, Power?: boolean) => ({
      Verb,
      Power,
      Usage: `/${Verb} <target>`,
      Help: "",
      Arguments: [{ Name: "target", Optional: false, Choices: [{ Value: "wolf" }] }],
    });
    await page.route("**/commands", (route) =>
      route.fulfill({
        json: {
          Default: "mira",
          Actors: [
            { Actor: "mira", Name: "Mira", Verbs: [strike("attack")] },
            { Actor: "bram", Name: "Bram", Verbs: [strike("attack"), strike("surge", true)] },
          ],
        },
      }),
    );
    await openLatest(page, request);
    const offered = page.locator("#quill-options .quill-option-label");
    await quill(page).pressSequentially("/");
    await expect(offered.filter({ hasText: "/attack" })).toHaveCount(1);
    await quill(page).pressSequentially("su");
    await expect(offered).toHaveText(["Bram: /surge <target>"]);
    await quill(page).press("Enter");
    await expect(quill(page)).toHaveValue("Bram: /surge ");
    await expect(offered).toHaveText(["wolf"]);
    await quill(page).press("Enter");
    await expect(quill(page)).toHaveValue("Bram: /surge wolf ");
  });

  test("Enter on a name typed whole keeps it, though another name holds it too (#341)", async ({ page, request }) => {
    await page.route("**/commands", async (route) => {
      const Choices = ["Old Tam", "Tam", "Tamsin"].map((Value) => ({ Value }));
      const Verbs = [{ Verb: "recruit", Usage: "/recruit <person>", Help: "", Arguments: [{ Name: "person", Optional: false, Choices }] }];
      await route.fulfill({ json: { Actors: [{ Actor: "mira", Name: "Mira", Verbs }] } });
    });
    await openLatest(page, request);
    await quill(page).pressSequentially("/recruit tam");
    await expect(page.locator("#quill-options .quill-option-label")).toHaveText(["Tam", "Tamsin", "Old Tam"]);
    await quill(page).press("Enter");
    await expect(quill(page)).toHaveValue("/recruit Tam ");
  });
});
