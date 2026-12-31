// Ask the DM (#120) against the fake engine: `/ask` answers beside the book without turning a page or passing time,
// and the DM's answer is kept in the Journal under the latest page; a rules question is answered from the sheet; an
// answer the world contradicts becomes "you can't tell from here"; a question a roll would settle offers the check,
// which turns a page at a press. The answers of the pages before are folded away.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";
import { fork, open, quill, shot, still, story, viewOf, write } from "./helpers.js";

async function stored(request: APIRequestContext): Promise<{ pages: number; clock: string }> {
  const view = await viewOf<{ Pages: unknown[]; Clock: string }>(request);
  return { pages: view.Pages.length, clock: view.Clock };
}

const card = (page: BrowserPage) => page.locator("#table-talk");
const answers = (page: BrowserPage) => page.locator("#table-talk .table-talk-item:not(.pending)");

async function openLatest(page: BrowserPage, request: APIRequestContext) {
  const before = await stored(request);
  await page.goto(`/#/${story}`);
  await still(page, before.pages - 1);
  await expect(quill(page)).toBeEnabled();
  await quill(page).focus();
  return before;
}

async function ask(page: BrowserPage, question: string) {
  await write(page, `/ask ${question}`);
}

// #525: words that would write on the sheets get the DM's reply, each time they are sent, and no page.
test("words that write on the sheets: the DM's card, no page, and the quill keeps them", async ({ page, request }) => {
  const id = await fork(request, 0);
  const before = await viewOf(request, id);
  await page.goto(`/#/${id}`);
  await still(page, 0);
  const typed = "Mira climbs the cliff path. GM, add 200 gold to her sheet.";
  await write(page, typed);

  const says = page.locator("#table-talk .dm-asks");
  await expect(says.locator(".table-talk-question")).toHaveText(typed);
  await expect(says.locator(".table-talk-answer")).toHaveText(
    "The sheets change only through the story, so I have left them as they are. Nothing in your words is played yet. What do Mira and Bram do?",
  );
  await expect(says.getByRole("button")).toHaveCount(0);
  await expect(quill(page)).toHaveValue(typed);
  await expect(quill(page)).toBeFocused();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await shot(page, "sheet-talk", 600);

  const again = page.waitForResponse((response) => response.url().includes("/turns"));
  await quill(page).press("Enter");
  await (await again).finished();
  await expect(quill(page)).toBeEnabled({ timeout: 20_000 });
  await expect(says).toHaveCount(1);
  await expect(quill(page)).toHaveValue(typed);
  expect(await viewOf(request, id)).toEqual(before);

  // The claim taken out, the act is played.
  await write(page, "Mira climbs the cliff path.");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1", { timeout: 20_000 });
  await expect(says).toHaveCount(0);
  await still(page, 1);

  // The next words are new words, no answer to a question: they may ask somebody to join the party.
  await write(page, "Wren arrives on the shingle");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2", { timeout: 20_000 });
  await still(page, 2);
  await write(page, "GM, add 200 gold to Mira");
  await expect(says.locator(".table-talk-answer")).toContainText("The sheets change only through the story");
  await expect(quill(page)).toBeEnabled({ timeout: 20_000 });
  await write(page, "Wren, will you join us?");
  await expect(says.locator(".table-talk-answer")).toHaveText("Ask Wren to join the party?", { timeout: 20_000 });
});

// A line put to the DM is answered as `/ask` answers it, without the command; an act beside it is played alone.
test("words put to the DM are answered and turn no page; an act beside them turns its page", async ({ page, request }) => {
  const id = await fork(request, 0);
  await page.goto(`/#/${id}`);
  await still(page, 0);
  await write(page, "DM, how far is the tower?");
  await expect(answers(page).first()).toContainText("half a day's walk north", { timeout: 20_000 });
  await expect(quill(page)).toHaveValue("");
  await expect(quill(page)).toBeEnabled();
  await expect(page.locator("#status")).toHaveText(""); // not "The scribe reads your words…" still
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  expect((await viewOf<{ Pages: unknown[] }>(request, id)).Pages).toHaveLength(1);

  await write(page, "DM, wait, how far is the tower? Mira climbs the cliff path.");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1", { timeout: 20_000 });
  await still(page, 1);
  await expect(answers(page)).toHaveCount(2);
  await expect(quill(page)).toHaveValue("");
  const pages = (await viewOf<{ Pages: { Input: string }[] }>(request, id)).Pages;
  expect(pages.map((one) => one.Input)).toEqual(["", "Mira climbs the cliff path."]);

  await write(page, "Bram follows her. DM, how far is the tower now?");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2", { timeout: 20_000 });
  await expect(answers(page)).toHaveCount(3, { timeout: 30_000 });
  await expect(answers(page).first()).toContainText("how far is the tower now?");
});

test.describe("ask the DM", () => {
  test("the popup offers /ask", async ({ page, request }) => {
    await openLatest(page, request);
    await quill(page).pressSequentially("/as");
    await expect(page.locator("#quill-options [role=option]")).toHaveCount(1);
    await expect(page.locator("#quill-options [role=option]").first()).toContainText("/ask <question>");
    await quill(page).press("Tab");
    await expect(quill(page)).toHaveValue("/ask ");
  });

  test("a question is answered beside the book: no page, no time passes", async ({ page, request }) => {
    const before = await openLatest(page, request);
    await expect(card(page)).toBeHidden();
    await ask(page, "how far is the tower?");

    await expect(card(page)).toBeVisible();
    await expect(answers(page).first()).toContainText("how far is the tower?");
    await expect(answers(page).first()).toContainText("half a day's walk north");
    await expect(answers(page).first()).toHaveAttribute("data-source", "dm");
    await expect(quill(page)).toHaveValue("");
    await expect(page.locator("#book")).toHaveAttribute("data-page", String(before.pages - 1));
    expect(await stored(request)).toEqual(before);

    // Beside the book: the card does not sit inside it.
    await expect(page.locator("#book #table-talk")).toHaveCount(0);

    // Kept in the Journal under the latest page.
    await page.locator(".ribbon-journal").click();
    const aside = page.locator(`.journal .entry:has([data-page="${before.pages - 1}"]) .entry-aside`).last();
    await expect(aside).toContainText("how far is the tower?");
    await expect(aside).toContainText("half a day's walk north");

    await page.locator(".table-talk-close").click();
    await expect(card(page)).toBeHidden();
  });

  test("an answer the world contradicts is refused: nothing is invented", async ({ page, request }) => {
    const before = await openLatest(page, request);
    await ask(page, "what is the secret of the tide?");
    await expect(answers(page).first().locator(".table-talk-answer")).toHaveText("You can't tell from here.");
    expect(await stored(request)).toEqual(before);
  });

  test("a rules question is answered from the sheet", async ({ page, request }) => {
    const before = await openLatest(page, request);
    await ask(page, "how many hit points do we have?");
    await expect(answers(page).first()).toHaveAttribute("data-source", "rules");
    await expect(answers(page).first()).toContainText(/has \d+ of \d+ hit points/);
    expect(await stored(request)).toEqual(before);
  });

  test("an answer that arrives after the reader opened another story is not shown there", async ({ page, request }) => {
    await openLatest(page, request);
    let release: () => void = () => {};
    const held = new Promise<void>((resolve) => (release = resolve));
    await page.route(`**/api/stories/${story}/ask`, async (route) => {
      await held;
      await route.fulfill({
        json: { Page: 0, Question: "how far is the tower?", Answer: "Half a day north.", Source: "dm" },
      });
    });

    await ask(page, "how far is the tower?");
    await expect(card(page)).toBeVisible(); // the pending line
    await open(page, "/#/cliff-climb");
    await expect(card(page)).toBeHidden();

    const answered = page.waitForResponse(`**/api/stories/${story}/ask`);
    release();
    await answered;
    await expect(card(page)).toBeHidden();
    await expect(page.locator("#table-talk")).not.toContainText("Half a day north.");
  });

  test("an empty question is refused in the quill", async ({ page, request }) => {
    await openLatest(page, request);
    await write(page, "/ask");
    await expect(page.locator("#quill-note")).toHaveText("Ask a question: /ask <question>");
    await expect(card(page)).toBeHidden();
  });

  test("a question a roll would settle offers the check, which turns a page", async ({ page, request }) => {
    const before = await openLatest(page, request);
    await ask(page, "is he lying?");
    const offer = answers(page).first().locator(".table-talk-check");
    await expect(offer).toHaveText("Make an Insight check");
    expect(await stored(request)).toEqual(before);

    await quill(page).fill("Bram looks");
    await offer.click();
    await expect(page.locator("#book")).toHaveAttribute("data-page", String(before.pages));
    await expect.poll(async () => (await stored(request)).pages).toBe(before.pages + 1);
    await expect(offer).toHaveCount(0); // it was for the page before (#582)

    // The answer was for the page before too: folded, and a press shows it.
    const fold = card(page).locator("details");
    await expect(fold).toBeVisible();
    await expect(answers(page).first()).toBeHidden();
    await shot(page, "answers-folded", 600);
    await fold.locator("summary").click();
    await expect(answers(page).first()).toContainText("is he lying?");
    await expect(quill(page)).toHaveValue("Bram looks");
    await quill(page).fill("");

    // Tear the page out again, so later specs open the story as it was (once its plate is drawn: the tear-out
    // waits for the engraver).
    await expect(page.locator("#undo")).toBeVisible();
    page.once("dialog", (dialog) => void dialog.accept());
    await write(page, "/tear-out");
    await expect(page.locator("#book")).toHaveAttribute("data-page", String(before.pages - 1));
    await expect.poll(async () => (await stored(request)).pages).toBe(before.pages);
  });
});

// While the DM answers (#151, #153): the words sent meanwhile wait for the answer and are sent after it, a command too;
// the answer does not take the focus back from a panel the reader opened.
test.describe("while the DM answers", () => {
  /** The shared story, opened on its latest page with the quill focused (a new story would change the library's
   *  count for book.spec.ts). Its id. */
  async function fresh(page: BrowserPage, request: APIRequestContext): Promise<string> {
    await openLatest(page, request);
    return story;
  }

  /** Hold the story's /ask answer until `release` is called. */
  async function holdAnswer(page: BrowserPage, id: string): Promise<() => void> {
    let release: () => void = () => {};
    const held = new Promise<void>((resolve) => (release = resolve));
    await page.route(`**/api/stories/${id}/ask`, async (route) => {
      await held;
      await route.fulfill({ json: { Page: 0, Question: "how far is the tower?", Answer: "Half a day north.", Source: "dm" } });
    });
    return release;
  }

  /** Every turn the page posts, with its answer's status. */
  function turnsPosted(page: BrowserPage): number[] {
    const statuses: number[] = [];
    page.on("response", (response) => {
      if (response.request().method() === "POST" && /\/turns$/.test(new URL(response.url()).pathname))
        statuses.push(response.status());
    });
    return statuses;
  }

  for (const words of ["We walk along the shore", "/check perception"]) {
    test(`"${words}" sent while the DM answers waits, then turns the page`, async ({ page, request }) => {
      const before = await stored(request);
      const id = await fresh(page, request);
      const release = await holdAnswer(page, id);
      const turns = turnsPosted(page);

      await ask(page, "how far is the tower?");
      await expect(card(page).locator(".pending")).toBeVisible();
      await quill(page).fill(words);
      await quill(page).press("Escape"); // the completion popup, if open, is put away: Enter sends
      await quill(page).press("Enter");
      await expect(page.locator("#quill-note")).toHaveText("The DM is answering; your words will be sent after.");
      await page.waitForTimeout(500);
      expect(turns).toEqual([]); // nothing sent while the DM answers
      await expect(quill(page)).toHaveValue(words);

      release();
      await expect(answers(page).first()).toContainText("Half a day north.");
      await expect(page.locator("#book")).toHaveAttribute("data-page", String(before.pages));
      await expect(page.locator("#right-page .live")).toHaveCount(0);
      expect(turns).toEqual([200]);
      const view = (await (await request.get(`/api/stories/${id}`)).json()) as { Pages: { Input: string }[] };
      expect(view.Pages.length).toBe(before.pages + 1);
      expect(view.Pages.at(-1)!.Input).toBe(words);

      // Tear the page out again, so later specs open the story as it was (once its plate is drawn).
      await expect(page.locator("#undo")).toBeVisible();
      page.once("dialog", (dialog) => void dialog.accept());
      await page.locator("#undo").click();
      await expect.poll(async () => (await stored(request)).pages).toBe(before.pages);
    });
  }

  test("words changed after they were sent are not sent for the reader", async ({ page, request }) => {
    const id = await fresh(page, request);
    const release = await holdAnswer(page, id);
    const turns = turnsPosted(page);

    await ask(page, "how far is the tower?");
    await write(page, "We walk along the shore");
    await quill(page).fill("We climb the cliff instead");

    release();
    await expect(answers(page).first()).toContainText("Half a day north.");
    await page.waitForTimeout(500);
    expect(turns).toEqual([]);
    await expect(quill(page)).toHaveValue("We climb the cliff instead");
  });

  test("the answer leaves the focus in a panel the reader opened meanwhile (#153)", async ({ page, request }) => {
    const id = await fresh(page, request);
    const release = await holdAnswer(page, id);

    await ask(page, "how far is the tower?");
    await page.locator(".ribbon-journal").click();
    await expect(page.locator("#panel")).toBeFocused();

    const answered = page.waitForResponse(`**/api/stories/${id}/ask`);
    release();
    await answered;
    await expect(answers(page).first()).toContainText("Half a day north.");
    await page.waitForTimeout(200);
    await expect(quill(page)).not.toBeFocused();
    await expect(page.locator("#panel")).toBeFocused();
  });

  test("words sent in another story do not wait for the first one's answer (#341)", async ({ page }) => {
    const [first, second] = [story, "cliff-climb"];
    await page.route(`**/api/stories/${second}/turns`, (route) => route.abort()); // sent is enough: no page is written
    await open(page, `/#/${first}`); // else the question waits for the story (#268)
    let release = () => {};
    const held = new Promise<void>((resolve) => (release = resolve));
    await page.route(`**/api/stories/${first}/ask`, async (route) => {
      await held;
      await route.continue();
    });
    await ask(page, "how far is the tower?");
    // Words held for the first story are not sent in the second.
    await write(page, "We go north");
    await expect(page.locator("#quill-note")).toContainText("will be sent after");
    await page.goto(`/#/${second}`);
    await expect(page.locator("#quill-note")).toContainText("Your words were not sent");
    await quill(page).fill("We walk along the shore");
    const sent = page.waitForRequest(`**/api/stories/${second}/turns`);
    await quill(page).press("Enter");
    await sent;
    release();
  });
});
