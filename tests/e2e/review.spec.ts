// The web review's page bugs (#59 to #65): races, bad addresses, focus, live regions and broken streams. Turn streams
// are route-mocked here (failures, early ends), so most of these tests write nothing to the shared story.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage, Route } from "@playwright/test";
import { mkdirSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const story = "silver-compass";
const other = "cliff-climb"; // the other canned story; both are titled "The Silver Compass", so tests rename this one
const stories = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..", ".run", `e2e-stories-${process.env.RPGGEN_E2E_PORT ?? "5081"}`);

const book = (page: BrowserPage) => page.locator("#book");
const pause = (milliseconds: number) => new Promise((resolve) => setTimeout(resolve, milliseconds));

async function lastPage(request: APIRequestContext): Promise<number> {
  const response = await request.get(`/api/stories/${story}`);
  expect(response.ok()).toBeTruthy();
  return ((await response.json()) as { Pages: unknown[] }).Pages.length - 1;
}

async function settledOn(page: BrowserPage, number: number) {
  await expect(book(page)).toHaveAttribute("data-page", String(number));
  await expect(book(page)).toHaveAttribute("data-state", "still");
  await expect(page.locator("#right-page .page-content")).toHaveAttribute("data-number", String(number));
}

/** An SSE body as the server writes it: `event: <Case>` and `data: {"<Case>": payload}` per event. */
const sse = (events: [string, unknown][], separator = "\n\n") =>
  events.map(([name, payload]) => `event: ${name}\ndata: ${JSON.stringify({ [name]: payload })}`).join(separator) + separator;

/** Answer the story's turns with a canned stream, after `delay` milliseconds. */
async function mockTurns(page: BrowserPage, body: string, delay = 0, id = story) {
  await page.route(`**/api/stories/${id}/turns`, async (route) => {
    if (delay) await pause(delay);
    await route.fulfill({ status: 200, headers: { "Content-Type": "text/event-stream" }, body });
  });
}

/** Rename the other story (both canned stories share a title), optionally answering it slowly. */
async function renameOther(page: BrowserPage, delay = 0) {
  await page.route(`**/api/stories/${other}`, async (route: Route) => {
    if (delay) await pause(delay);
    const response = await route.fetch();
    const view = (await response.json()) as { Header: { Title: string } };
    view.Header.Title = "The Cliff Climb";
    await route.fulfill({ response, json: view });
  });
}

/** Page errors (uncaught exceptions) seen while the test runs. */
function pageErrors(page: BrowserPage): string[] {
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(error.message));
  return errors;
}

async function write(page: BrowserPage, typed: string) {
  await page.locator("#input").fill(typed);
  await page.locator("#input").press("Enter");
}

test.describe("races between turns and stories (#59)", () => {
  test("a failed turn's refresh never lands on a story opened meanwhile", async ({ page, request }) => {
    const last = await lastPage(request);
    await renameOther(page);
    await mockTurns(page, sse([["Stage", { name: "interpreting" }], ["Failed", { error: "the scribe dropped the quill" }]]));
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    await write(page, "We look for the lighthouse keeper.");
    await expect(page.locator("#status")).toContainText("the scribe dropped the quill");

    // While the error is shown (2.5 s), the reader asks for the other story.
    await page.getByRole("button", { name: "Library" }).click();
    await page.locator(`.volume[data-story="${other}"]`).click();
    await pause(3500);

    await expect(page.locator("#right-page .live")).toHaveCount(0);
    const title = await page.locator("#story-title").textContent();
    const shown = new URL(page.url()).hash.split("/")[1];
    // Title, address and pages all name the same story.
    expect([title, shown]).toEqual(shown === story ? ["The Silver Compass", story] : ["The Cliff Climb", other]);
    if (shown === story) await settledOn(page, last);
    await expect(page.locator("#input")).toBeEnabled();
  });

  test("the last story asked for is the one opened", async ({ page, request }) => {
    const last = await lastPage(request);
    await renameOther(page, 1500); // the other story answers slowly
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    await page.getByRole("button", { name: "Library" }).click();
    await page.locator(`.volume[data-story="${other}"]`).click();
    await page.locator(`.volume[data-story="${story}"]`).click(); // changed my mind
    await pause(2500);
    await expect(page.locator("#story-title")).toHaveText("The Silver Compass");
    await expect(page).toHaveURL(new RegExp(`#/${story}/`));
    await settledOn(page, last);
  });

  test("a story asked for before a turn began does not replace the turn", async ({ page, request }) => {
    const last = await lastPage(request);
    await renameOther(page, 1000);
    await mockTurns(page, sse([["Failed", { error: "slow failure" }]]), 4000);
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    await page.evaluate((id) => (location.hash = `#/${id}`), other);
    await write(page, "We hurry down to the harbour.");
    await pause(2000); // the other story has answered; the turn has not
    await expect(page.locator("#story-title")).toHaveText("The Silver Compass");
    await expect(page.locator("#right-page .page-content.live")).toBeVisible();
  });
});

test("a turn sent while the leaf is still turning shows its live page (#60)", async ({ page, request }) => {
  const last = await lastPage(request);
  await mockTurns(page, sse([["Failed", { error: "held for the test" }]]), 3000);
  await page.goto(`/#/${story}/${last - 1}`);
  await settledOn(page, last - 1);
  await page.locator("#next").click(); // the leaf is in the air for ~900 ms
  const typed = "We send word to the harbourmaster.";
  await write(page, typed);
  await expect(page.locator("#right-page .page-content.live")).toBeVisible({ timeout: 2500 });
  await expect(page.locator("#right-page .action")).toHaveText(typed);
  await expect(book(page)).toHaveAttribute("data-page", String(last + 1));
});

test("a story opened while a leaf turns is the spread left showing (#60)", async ({ page, request }) => {
  const last = await lastPage(request);
  await page.goto(`/#/${story}/${last - 1}`);
  await settledOn(page, last - 1);
  await page.locator("#next").click(); // the leaf is in the air for ~900 ms
  await page.evaluate((id) => (location.hash = `#/${id}`), other);
  await settledOn(page, 5); // the other story's latest page, on both sides
  await expect(page.locator("#left-page .page-content")).toHaveAttribute("data-number", "5");
  await pause(1200);
  await expect(page.locator("#left-page .page-content")).toHaveAttribute("data-number", "5");
});

test("a bad page number or a broken address does not crash paging (#61)", async ({ page, request }) => {
  const last = await lastPage(request);
  const errors = pageErrors(page);
  await page.goto(`/#/${story}/abc`);
  await settledOn(page, last);
  await page.evaluate((id) => (location.hash = `#/${id}/1.5`), story);
  await page.locator("body").press("ArrowLeft");
  await settledOn(page, last - 1);
  await page.goto("/#/%E0%A4%A/2"); // a malformed escape in the story id
  await expect(book(page)).toHaveAttribute("data-state", "still");
  await expect(book(page)).not.toHaveClass(/closed/);
  await expect(page.locator("#right-page .page-content")).toBeVisible();
  expect(errors).toEqual([]);
});

test.describe("stories that cannot be opened (#62)", () => {
  test("a header with no pages is not offered, and its address falls back to a story", async ({ page }) => {
    const errors = pageErrors(page);
    const folder = path.join(stories, "empty-opening");
    mkdirSync(folder, { recursive: true });
    writeFileSync(
      path.join(folder, "story.json"),
      JSON.stringify({ LogVersion: 1, Id: "empty-opening", Title: "A Failed Opening", Seed: 1, Created: new Date().toISOString() }),
    );
    expect((await page.request.get("/api/stories/empty-opening")).status()).toBe(404);
    await page.goto("/#/empty-opening");
    await expect(page.locator("#right-page .page-content")).toBeVisible();
    await expect(book(page)).not.toHaveClass(/closed/);
    await page.getByRole("button", { name: "Library" }).click();
    await expect(page.locator(".volume").first()).toBeVisible();
    await expect(page.locator('.volume[data-story="empty-opening"]')).toHaveCount(0);
    expect(errors).toEqual([]);
  });

  test("a story that cannot be opened at start-up opens the library", async ({ page }) => {
    await page.route(`**/api/stories/${story}`, (route) =>
      route.fulfill({ status: 404, json: { error: `story '${story}' has no opening page (its opening failed)` } }),
    );
    await page.goto(`/#/${story}`);
    await expect(page.locator("#panel")).toBeVisible();
    await expect(page.locator(".volume").first()).toBeVisible();
    await expect(page.locator("#status")).toContainText("no opening page");
  });
});

test.describe("keyboard focus (#63)", () => {
  test("focus stays on the corner through a turn, and moves to the quill at the latest page", async ({ page, request }) => {
    const last = await lastPage(request);
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    await page.locator("#previous").focus();
    await page.keyboard.press("Enter");
    await settledOn(page, last - 1);
    await expect(page.locator("#previous")).toBeFocused();
    await page.keyboard.press("Enter");
    await settledOn(page, last - 2);
    await expect(page.locator("#previous")).toBeFocused();

    await page.locator("#next").focus();
    await page.keyboard.press("Enter");
    await settledOn(page, last - 1);
    await expect(page.locator("#next")).toBeFocused();
    await page.keyboard.press("Enter"); // onto the latest page: the corner goes, the quill takes the focus
    await settledOn(page, last);
    await expect(page.locator("#input")).toBeFocused();

    await page.locator("#previous").focus();
    await page.keyboard.press("Home");
    await settledOn(page, 0);
    await expect(page.locator("#next")).toBeFocused(); // the first page has no previous corner: focus goes across
    await page.locator("#latest").focus();
    await page.keyboard.press("Enter");
    await settledOn(page, last);
    await expect(page.locator("#input")).toBeFocused();
  });

  test("a panel takes the focus, gives it back, and the page keys rest behind it", async ({ page, request }) => {
    const last = await lastPage(request);
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    const party = page.getByRole("button", { name: "Party" });
    await party.focus();
    await page.keyboard.press("Enter");
    await expect(page.locator("#panel")).toBeVisible();
    expect(await page.evaluate(() => document.getElementById("panel")!.contains(document.activeElement))).toBe(true);

    await page.keyboard.press("ArrowLeft");
    await page.keyboard.press("Home");
    await pause(1200);
    await expect(book(page)).toHaveAttribute("data-page", String(last));

    await page.keyboard.press("Escape");
    await expect(page.locator("#panel")).toBeHidden();
    await expect(party).toBeFocused();
  });
});

test("one status region speaks for a turn; the page itself is not a live region (#64)", async ({ page, request }) => {
  const last = await lastPage(request);
  await mockTurns(
    page,
    sse([
      ["Stage", { name: "narrating" }],
      ["NarrationDelta", { text: "The fog rolls in" }],
      ["NarrationDelta", { text: " off the water." }],
      ["Failed", { error: "held for the test" }],
    ]),
  );
  await page.goto(`/#/${story}`);
  await settledOn(page, last);
  await expect(page.locator("#right-page")).not.toHaveAttribute("aria-live", /.*/);
  await write(page, "We wait for the fog to lift.");
  await expect(page.locator("#right-page .live .narration")).toContainText("off the water");
  // The quill's note (#89) is its own alert, heard only when a slash command is refused, and the DM's answers card
  // (#120) speaks only for an /ask (hidden until one is answered); neither says anything in a turn.
  await expect(page.locator("[aria-live]:not(#table-talk), [role=status], [role=alert]:not(#quill-note)")).toHaveCount(1);
  await expect(page.locator("#table-talk")).toBeHidden();
  await expect(page.locator("#quill-note")).toBeEmpty();
  await expect(page.locator("#status")).toHaveAttribute("role", "status");
});

test("the status says once that the page is written (#64)", async ({ page, request }) => {
  const last = await lastPage(request);
  await mockTurns(page, sse([["Stage", { name: "narrating" }], ["NarrationDelta", { text: "The fog lifts." }], ["PageReady", { Number: last + 1 }]]));
  await page.goto(`/#/${story}`);
  await settledOn(page, last);
  await write(page, "We wait for the fog to lift.");
  await expect(page.locator("#status")).toHaveText("The page is written.");
  await expect(page.locator("#input")).toHaveValue("");
});

test.describe("streams that end early (#65)", () => {
  test("a turn whose stream ends before the page is written says so and keeps the words", async ({ page, request }) => {
    const last = await lastPage(request);
    await mockTurns(page, sse([["Stage", { name: "narrating" }], ["NarrationDelta", { text: "The fog" }]]));
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    const typed = "We light a lantern.";
    await write(page, typed);
    await expect(page.locator("#status")).toHaveClass(/error/);
    await expect(page.locator("#status")).toContainText("before the page was written");
    await expect(page.locator("#input")).toBeEnabled({ timeout: 6000 });
    await expect(page.locator("#input")).toHaveValue(typed);
    await expect(page.locator("#input")).toBeFocused();
    await settledOn(page, last);
  });

  test("a stream that ends early after the page was stored counts the page as written", async ({ page, request }) => {
    const last = await lastPage(request);
    const typed = "We bar the door.";
    let sent = false; // once the turn is sent, the story answers with its page stored (as if the stream broke after)
    await page.route(`**/api/stories/${story}/turns`, async (route) => {
      sent = true;
      await route.fulfill({ status: 200, headers: { "Content-Type": "text/event-stream" }, body: sse([["Stage", { name: "narrating" }]]) });
    });
    await page.route(`**/api/stories/${story}`, async (route) => {
      const response = await route.fetch();
      const view = (await response.json()) as { Pages: { Number: number; Input: string }[] };
      if (sent) view.Pages.push({ ...view.Pages[view.Pages.length - 1], Number: view.Pages.length, Input: typed });
      await route.fulfill({ response, json: view });
    });
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    await write(page, typed);
    await expect(page.locator("#status")).toHaveText("The page is written.");
    await settledOn(page, last + 1);
    await expect(page.locator("#input")).toHaveValue("");
  });

  test("the last event is read even without a closing blank line, and CRLF streams are read", async ({ page, request }) => {
    const last = await lastPage(request);
    const body = sse([["Stage", { name: "interpreting" }], ["Failed", { error: "the tide took the page" }]], "\r\n\r\n").trimEnd();
    await mockTurns(page, body.replaceAll("\n", "\r\n").replaceAll("\r\r\n", "\r\n"));
    await page.goto(`/#/${story}`);
    await settledOn(page, last);
    await write(page, "We wade out.");
    await expect(page.locator("#status")).toContainText("the tide took the page");
    await expect(page.locator("#status")).toHaveClass(/error/);
  });

  test("a new story whose stream ends before its opening is written did not begin", async ({ page }) => {
    await page.route("**/api/stories", async (route) => {
      if (route.request().method() !== "POST") return route.fallback();
      await route.fulfill({
        status: 200,
        headers: { "Content-Type": "text/event-stream", "X-Story-Id": "never-written" },
        body: sse([["Stage", { name: "opening" }]]),
      });
    });
    await page.goto(`/#/${story}`);
    await expect(book(page)).toHaveAttribute("data-state", "still");
    await page.getByRole("button", { name: "New story" }).click();
    page.once("dialog", (dialog) => void dialog.accept());
    await page.locator("[data-tale]").click();
    await expect(page.locator("#status")).toContainText("could not begin");
    await expect(page.locator("#status")).toHaveClass(/error/);
  });
});

test.describe("a turn this tab lost sight of (#341)", () => {
  async function begin(page: BrowserPage, request: APIRequestContext) {
    const begun = await request.post("/api/stories", { data: { Tale: "canned" } });
    await begun.body();
    const id = begun.headers()["x-story-id"]!;
    await page.goto(`/#/${id}`);
    await settledOn(page, 0);
    return id;
  }

  test("a reload while the plate is drawn shows the plate once it is there", async ({ page, request }) => {
    await begin(page, request);
    await write(page, "We walk along the shore");
    await expect(page.locator(".plate-placeholder.engraving")).toBeVisible({ timeout: 20_000 });
    await page.reload();
    await settledOn(page, 1);
    await expect(page.locator("#left-page .plate-image")).toBeVisible({ timeout: 20_000 });
  });

  test("a turn sent while the server is away leaves no page behind", async ({ page, request }) => {
    await begin(page, request);
    await page.route("**/api/**", (route) => route.abort());
    await write(page, "We walk along the shore");
    await expect(book(page)).toHaveAttribute("data-page", "1");
    await settledOn(page, 0);
    await page.unroute("**/api/**");
    await expect(page.locator("#input")).toHaveValue("We walk along the shore");
    await page.locator("#input").press("Enter");
    await expect(page.locator("#input")).toHaveValue("", { timeout: 20_000 });
    await settledOn(page, 1);
    await expect(page.locator("#left-page .plate-image")).toBeVisible({ timeout: 20_000 });
  });
});
