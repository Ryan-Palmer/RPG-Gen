// What a read of the whole page found: words that went to another story or were lost, a page written twice, a button or a
// quill left dead, and a page that never learned what its own last steps found.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage, WebSocketRoute } from "@playwright/test";
import { asTheyAre, book, fork, hold, open, quill, still, viewOf, write } from "./helpers.js";

const status = (page: BrowserPage) => page.locator("#status");

const inputs = async (request: APIRequestContext, id: string) =>
  (await viewOf<{ Pages: { Input: string }[] }>(request, id)).Pages.map((page) => page.Input);

/** A turn's page is written and shown; its last steps still go on. */
const written = async (page: BrowserPage, number: number) => {
  await expect(book(page)).toHaveAttribute("data-page", String(number));
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await expect(quill(page)).toBeEnabled();
};

test("a command that is checked while another story is opened is not played there", async ({ page, request }) => {
  const [one, other] = [await fork(request, 1), await fork(request, 1)];
  await open(page, `/#/${one}`);
  const checks = await hold(page, "**/commands/check");
  await quill(page).fill("/check Perception");
  await quill(page).press("Escape"); // the choices
  await quill(page).press("Enter");
  await expect.poll(() => checks.asked).toBe(1);
  await page.evaluate((id) => (location.hash = `#/${id}/1`), other);
  await expect(page).toHaveURL(new RegExp(`${other}/1$`));
  await expect(page.locator("#left-page .page-content")).toHaveAttribute("data-number", "1");
  const answered = page.waitForResponse("**/commands/check");
  checks.release();
  await answered;
  await expect(page.locator("#quill-note")).toContainText("not sent");
  await expect(quill(page)).toHaveValue("/check Perception");
  expect(await inputs(request, other)).toHaveLength(2);
  expect(await inputs(request, one)).toHaveLength(2);
});

test("a page stored while the connection was down is not written twice", async ({ page, request }) => {
  const id = await fork(request, 1);
  await open(page, `/#/${id}`);
  // The stream ends just before the page is told of, and the first question whether it is there does not arrive.
  let stored = false;
  await page.route("**/turns", async (route) => {
    const text = await (await route.fetch()).text();
    stored = true;
    await route.fulfill({ headers: { "Content-Type": "text/event-stream" }, body: text.slice(0, text.indexOf("event: PageReady")) });
  });
  let failed = false;
  await page.route(`**/api/stories/${id}`, (route) => {
    if (!stored || failed) return route.fallback();
    failed = true;
    return route.abort();
  });
  await write(page, "look around");
  await expect(status(page)).toHaveText("The page is written.");
  await expect(quill(page)).toHaveValue("");
  await expect(quill(page)).toBeEnabled();
  await still(page, 2);
  expect(failed).toBe(true);
  expect(await page.evaluate(() => sessionStorage.getItem("rpggen.sent"))).toBeNull();
  expect(await inputs(request, id)).toHaveLength(3);
});

test("a page reloaded during its last steps still learns what they found", async ({ page, request }) => {
  const id = await fork(request, 1);
  await open(page, `/#/${id}`);
  await write(page, "we look for Osric");
  await expect(page.locator(".trader-here")).toContainText("Osric"); // the notes, the last of the steps, find his shop
  // As a reload just before that sees it: the picture is there, the page is still noted, and nobody trades.
  let looks = 0;
  await page.route(`**/api/stories/${id}`, async (route) => {
    const response = await route.fetch();
    const view = await response.json();
    if (looks++ > 0) return route.fulfill({ response, json: { ...view, Unfinished: false } });
    const People = view.People.map((person: { Trades?: boolean }) => ({ ...person, Trades: false }));
    return route.fulfill({ response, json: { ...view, People, Unfinished: true } });
  });
  await page.reload();
  await still(page, 2);
  await expect(page.locator(".trader-here")).toContainText("Osric");
  expect(looks).toBeGreaterThan(1);
});

test("a voice whose connection drops can be asked to read again", async ({ page, request }) => {
  const sockets: WebSocketRoute[] = [];
  await page.routeWebSocket("**/api/voice", (socket) => {
    socket.connectToServer();
    sockets.push(socket);
  });
  await open(page, `/#/${await fork(request, 1)}`);
  await write(page, "Mira listens");
  const voice = page.locator("#voice");
  await expect(voice).toHaveAttribute("data-state", "live");
  await sockets.at(-1)!.close();
  await expect(voice).toHaveAttribute("data-state", "idle");
  await expect.poll(() => sockets.length).toBeGreaterThan(1);
  const again = page.locator("#voice-replay");
  await expect(again).toHaveText("Read again");
  await expect(again).toBeEnabled();
  await again.click();
  await expect(voice).toHaveAttribute("data-state", "saved");
});

test("words not sent yet are kept over a reload, and words whose page was written are not", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 1)}`);
  await quill(page).fill("a long plan, half written");
  await page.reload();
  await still(page, 1);
  await expect(quill(page)).toHaveValue("a long plan, half written");
  await expect(status(page)).toHaveText("");
  await quill(page).press("Enter");
  await written(page, 2);
  await page.reload();
  await still(page, 2);
  await expect(quill(page)).toHaveValue("");
});

test("a button's page left while it is written does not put out the words in the quill", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 2)}`);
  await quill(page).fill("a long plan, half written");
  const turns = await hold(page, "**/turns");
  await page.locator('[data-panel="bestiary"]').click();
  await page.locator(".person-ask button").first().click();
  await expect.poll(() => turns.asked).toBe(1);
  await page.reload();
  await still(page, 2);
  await expect(quill(page)).toHaveValue("a long plan, half written");
  await expect(status(page)).toContainText("/recruit");
});

test("a button's words come into the empty quill when their page was not written", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 2)}`);
  await page.route("**/turns", (route) => route.abort());
  await page.locator('[data-panel="bestiary"]').click();
  await page.locator(".person-ask button").first().click();
  await expect(quill(page)).toHaveValue(/^\/recruit /);
  await expect(quill(page)).toBeEnabled();
});

test("a tear-out that waits says so", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 2)}`);
  const tears = await hold(page, "**/undo");
  page.on("dialog", (dialog) => void dialog.accept());
  await page.locator("#undo").click();
  await expect(status(page)).toContainText("torn out");
  // A button's page is not written meanwhile, and says why.
  await page.locator('[data-panel="bestiary"]').click();
  await page.locator(".person-ask button").first().click();
  await expect(page.locator("#panel")).toBeHidden();
  await expect(status(page)).toHaveClass(/error/);
  await expect(status(page)).toContainText("torn out");
  tears.release();
  await still(page, 1);
  await expect(status(page)).toHaveText("");
});

test("a telling set down while a page is written says where it is", async ({ page, request }) => {
  const id = await fork(request, 2);
  await open(page, `/#/${id}`);
  const forks = await hold(page, "**/fork");
  await page.locator('[data-panel="journal"]').click();
  await page.locator('[data-fork="1"]').click();
  await expect.poll(() => forks.asked).toBe(1);
  await page.keyboard.press("Escape");
  const turns = await hold(page, "**/turns");
  await write(page, "look around");
  await expect.poll(() => turns.asked).toBe(1);
  forks.release();
  await expect(status(page)).toContainText("in the library");
  turns.release();
  await written(page, 3);
  await expect(page).toHaveURL(new RegExp(`${id}/3$`));
});

test("a tale that has begun is opened by a reload that comes before it is shown", async ({ page, request }) => {
  const id = await fork(request, 1);
  await open(page, `/#/${id}`);
  await page.locator("#new-story").click();
  await page.locator('[data-to="ready-made"]').click();
  await page.locator('[data-tale="canned"]').click();
  // Its opening is stored; the library, which is read before the tale is shown, does not come.
  let held = 0;
  let holding = true;
  await page.route("**/api/stories", (route) => {
    if (route.request().method() !== "GET" || !holding) return route.fallback();
    held++;
    return undefined;
  });
  await asTheyAre(page);
  await expect.poll(() => held).toBe(1);
  holding = false;
  await page.reload();
  await still(page, 0);
  await expect(page).not.toHaveURL(new RegExp(id));
  await expect(quill(page)).toBeEnabled();
  expect(await page.evaluate(() => sessionStorage.getItem("rpggen.beginning"))).toBeNull();
});

test("a page reloaded while its picture is drawn offers to draw it when none came", async ({ page, request }) => {
  const id = await fork(request, 1);
  let looks = 0;
  await page.route(`**/api/stories/${id}`, async (route) => {
    const response = await route.fetch();
    const view = await response.json();
    delete view.Pages.at(-1).Image;
    const going = looks++ === 0;
    await route.fulfill({ response, json: { ...view, PlateToCome: going, Unfinished: going } });
  });
  await open(page, `/#/${id}`);
  await expect(page.locator(".plate-draw")).toBeVisible();
});

test("words not sent yet are kept over a second reload that comes before the story is open", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 1)}`);
  await quill(page).fill("a long plan, half written");
  const library = await hold(page, "**/api/stories");
  await page.reload({ waitUntil: "domcontentloaded" });
  await expect.poll(() => library.asked).toBeGreaterThan(0);
  await page.unroute("**/api/stories");
  await page.reload();
  library.release();
  await still(page, 1);
  await expect(quill(page)).toHaveValue("a long plan, half written");
});

test("words of a page that was not written are kept over a tear-out and a reload", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 2)}`);
  await page.route("**/turns", (route) => route.abort());
  await write(page, "a long plan, sent once");
  await expect(quill(page)).toBeEnabled();
  page.on("dialog", (dialog) => void dialog.accept());
  await page.locator("#undo").click();
  await still(page, 1);
  await expect(quill(page)).toBeEnabled();
  await page.reload();
  await still(page, 1);
  await expect(quill(page)).toHaveValue("a long plan, sent once");
});

/** What a turn's stream tells, made up. */
const stream = (...events: [string, object][]) => ({
  headers: { "Content-Type": "text/event-stream" },
  body: events.map(([kind, data]) => `event: ${kind}\ndata: ${JSON.stringify(kind === "Screen" ? data : { [kind]: data })}\n\n`).join(""),
});

test("a button's words that were not sent are told whole: they were never in the quill", async ({ page, request }) => {
  const [one, other] = [await fork(request, 2), await fork(request, 1)];
  await open(page, `/#/${one}`);
  const checks = await hold(page, "**/commands/check");
  await page.locator('[data-panel="bestiary"]').click();
  await page.locator(".person-ask button").first().click();
  await expect.poll(() => checks.asked).toBe(1);
  await page.evaluate((id) => (location.hash = `#/${id}/1`), other);
  await expect(page).toHaveURL(new RegExp(`${other}/1$`));
  await expect(page.locator("#left-page .page-content")).toHaveAttribute("data-number", "1"); // it is open, not only asked for
  checks.release();
  await expect(page.locator("#quill-note")).toContainText("/recruit");
  await expect(page.locator("#quill-note")).not.toContainText("send them again");
  await expect(quill(page)).toHaveValue("");
});

test("a button's words that the DM asks about come into the empty quill, to be added to", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 2)}`);
  await page.route("**/turns", (route) => route.fulfill(stream(["Questioned", { question: "And what does Bram do?" }])));
  await page.locator('[data-panel="bestiary"]').click();
  await page.locator(".person-ask button").first().click();
  await expect(page.locator("#table-talk")).toContainText("And what does Bram do?");
  await expect(quill(page)).toBeEnabled();
  await expect(quill(page)).toHaveValue(/^\/recruit /);
});

test("a journey the DM asks about is still one when it is carried on with", async ({ page, request }) => {
  const id = await fork(request, 3);
  await open(page, `/#/${id}`);
  const sent: { Input: string; Toward?: string }[] = [];
  await page.route("**/turns", (route) => {
    sent.push(route.request().postDataJSON());
    return sent.length === 1 ? route.fulfill(stream(["Questioned", { question: "Do you ask Old Tam to join you?", invites: "old-tam" }])) : route.abort();
  });
  await page.locator('[data-panel="places"]').click();
  await page.locator(".map-spot.visited:not(.here)").first().click();
  await page.locator(".map-go").click();
  await page.locator("#table-talk").getByRole("button", { name: "Carry on" }).click();
  await expect.poll(() => sent.length).toBe(2);
  expect(sent[0]!.Toward).toBeTruthy();
  expect(sent[1]).toMatchObject({ Input: sent[0]!.Input, Toward: sent[0]!.Toward });
});

test("the DM screen does not go on writing a page that failed", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 2)}`);
  await page.locator('[data-panel="screen"]').click();
  await expect(page.locator(".screen-page")).toHaveCount(3);
  const called = { Called: { Stage: "interpret", Seconds: 1, Trace: "#" } };
  await page.route("**/turns*", (route) => route.fulfill(stream(["Screen", called], ["Failed", { error: "the storyteller did not answer" }])));
  await write(page, "look around");
  await expect(status(page)).toContainText("The page was not written");
  await expect(quill(page)).toBeEnabled();
  await expect(page.locator(".screen-page")).toHaveCount(3);
  await expect(page.locator(".screen-live")).toHaveCount(0);
});

test("a counter that comes late does not open over an earlier page, a panel or another story", async ({ page, request }) => {
  const [id, other] = [await fork(request, 1), await fork(request, 1)];
  await open(page, `/#/${id}`);
  await write(page, "we look for Osric");
  await expect(page.locator(".trader-here")).toContainText("Osric");
  for (const leave of [
    async () => {
      await page.locator("#previous").click();
      await still(page, 1);
    },
    () => page.locator('[data-panel="party"]').click(),
    async () => {
      await page.evaluate((story) => void (location.hash = `#/${story}/1`), other);
      await expect(page.locator("#left-page .page-content")).toHaveAttribute("data-number", "1");
    },
  ]) {
    const looks = await hold(page, "**/counter");
    await page.locator(".trader-here button").click();
    await expect.poll(() => looks.asked).toBe(1);
    await leave();
    const answered = page.waitForResponse("**/counter");
    looks.release();
    await answered;
    await page.waitForTimeout(300);
    await expect(page.locator("#trade")).toBeHidden();
    await page.keyboard.press("Escape");
    if (await page.locator("#next").isEnabled()) await page.locator("#next").click();
    await still(page);
    await page.unroute("**/counter");
  }
});

test("no other story comes in under the counter", async ({ page, request }) => {
  const [id, other] = [await fork(request, 1), await fork(request, 1)];
  await open(page, `/#/${id}`);
  await write(page, "we look for Osric");
  await expect(page.locator(".trader-here")).toContainText("Osric");
  // A telling is set down as the counter is opened: it waits in the library.
  const forks = await hold(page, "**/fork");
  await page.locator('[data-panel="journal"]').click();
  await page.locator('[data-fork="1"]').click();
  await expect.poll(() => forks.asked).toBe(1);
  await page.keyboard.press("Escape");
  await page.locator(".trader-here button").click();
  await expect(page.locator("#trade")).toBeVisible();
  forks.release();
  await expect(status(page)).toContainText("in the library");
  await expect(page).toHaveURL(new RegExp(`${id}/2$`));
  await page.keyboard.press("Escape");
  await expect(page.locator("#trade")).toBeHidden();
  await expect(status(page)).toContainText("in the library"); // which the counter lay over
  // Another story is asked for before the counter comes: the story opens, and the counter does not.
  const looks = await hold(page, "**/counter");
  const stories = await hold(page, `**/api/stories/${other}`);
  await page.locator(".trader-here button").click();
  await expect.poll(() => looks.asked).toBe(1);
  await page.evaluate((story) => void (location.hash = `#/${story}/1`), other);
  await expect.poll(() => stories.asked).toBe(1);
  const answered = page.waitForResponse("**/counter");
  looks.release();
  await answered;
  await page.waitForTimeout(300);
  await expect(page.locator("#trade")).toBeHidden();
  stories.release();
  await still(page, 1);
  await expect(page).toHaveURL(new RegExp(`${other}/1$`));
});

test("a command is not lost without a word when a page is torn out while it is checked", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 2)}`);
  const checks = await hold(page, "**/commands/check");
  const tears = await hold(page, "**/undo");
  page.on("dialog", (dialog) => void dialog.accept());
  await page.locator('[data-panel="bestiary"]').click();
  await page.locator(".person-ask button").first().click();
  await expect.poll(() => checks.asked).toBe(1);
  await page.locator("#undo").click();
  await expect.poll(() => tears.asked).toBe(1);
  const answered = page.waitForResponse("**/commands/check");
  checks.release();
  await answered;
  await expect(page.locator("#quill-note")).toContainText("/recruit");
  tears.release();
  await still(page, 1);
  await expect(page.locator("#quill-note")).toContainText("/recruit");
});

test("a button's words held while the DM answers are told of when they cannot be sent after all", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 2)}`);
  const asks = await hold(page, "**/ask");
  await quill(page).fill("/ask What is the weather?");
  await quill(page).press("Enter");
  await expect.poll(() => asks.asked).toBe(1);
  await page.locator('[data-panel="bestiary"]').click();
  await page.locator(".person-ask button").first().click();
  await expect(page.locator("#quill-note")).toContainText("sent after");
  await page.locator("#previous").click();
  await still(page, 1);
  asks.release();
  await expect(page.locator("#quill-note")).toContainText("/recruit");
});

test("a question sent twice is answered, and nothing is said to be unsent", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 2)}`);
  const asks = await hold(page, "**/ask");
  await quill(page).fill("/ask What is the weather?");
  await quill(page).press("Enter");
  await expect.poll(() => asks.asked).toBe(1);
  await quill(page).press("Enter");
  await expect(page.locator("#quill-note")).toContainText("sent after");
  asks.release();
  await expect(quill(page)).toHaveValue("");
  await expect(page.locator("#table-talk .pending")).toHaveCount(0);
  await expect(page.locator("#quill-note")).toBeHidden();
});

test("a button's words are told of when a page of other words begins while they are checked", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 2)}`);
  const checks = await hold(page, "**/commands/check");
  const turns = await hold(page, "**/turns");
  await page.locator('[data-panel="bestiary"]').click();
  await page.locator(".person-ask button").first().click();
  await expect.poll(() => checks.asked).toBe(1);
  await write(page, "look around");
  await expect.poll(() => turns.asked).toBe(1);
  checks.release();
  await expect(page.locator("#quill-note")).toContainText("/recruit");
  // Sent again, and this time written: the note goes.
  turns.release();
  await written(page, 3);
  await page.locator('[data-panel="bestiary"]').click();
  await page.locator(".person-ask button").first().click();
  await written(page, 4);
  await expect(page.locator("#quill-note")).toBeHidden();
});

test("a counter that comes late does not open over a page that is being torn out", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 1)}`);
  await write(page, "we look for Osric");
  await expect(page.locator(".trader-here")).toContainText("Osric");
  await expect(page.locator("#undo")).toBeVisible();
  page.on("dialog", (dialog) => void dialog.accept());
  const looks = await hold(page, "**/counter");
  const tears = await hold(page, "**/undo");
  await page.locator(".trader-here button").click();
  await expect.poll(() => looks.asked).toBe(1);
  await page.locator("#undo").click();
  await expect.poll(() => tears.asked).toBe(1);
  const answered = page.waitForResponse("**/counter");
  looks.release();
  await answered;
  await page.waitForTimeout(300);
  await expect(page.locator("#trade")).toBeHidden();
  tears.release();
  await still(page, 1);
});

test.describe("on a phone", () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test("a finger that moves about a page drawn larger does not turn it", async ({ page, request, context }) => {
    await open(page, `/#/${await fork(request, 3)}`);
    const touch = await context.newCDPSession(page);
    const swipe = async () => {
      // From within the words, wherever they are on the screen now; the places are the screen's own.
      const [x, y] = await page.evaluate(() => {
        const { left, top } = document.querySelector("#right-page")!.getBoundingClientRect();
        const { offsetLeft, offsetTop, scale } = visualViewport!;
        return [Math.max(20, (left - offsetLeft) * scale + 40), Math.max(20, (top - offsetTop) * scale + 60)];
      });
      await touch.send("Input.dispatchTouchEvent", { type: "touchStart", touchPoints: [{ x, y }] });
      for (const across of [90, 180, 260]) await touch.send("Input.dispatchTouchEvent", { type: "touchMove", touchPoints: [{ x: x + across, y }] });
      await touch.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
    };
    await page.locator("#right-page").evaluate((words) => words.scrollIntoView());
    await touch.send("Emulation.setPageScaleFactor", { pageScaleFactor: 2.5 });
    await expect.poll(() => page.evaluate(() => visualViewport!.scale)).toBeGreaterThan(2);
    await page.evaluate(() => document.addEventListener("touchstart", (event) => (document.body.dataset.touched = String((event.target as Element).closest("#book") !== null)), true));
    await swipe();
    await expect(page.locator("body")).toHaveAttribute("data-touched", "true");
    await page.waitForTimeout(500);
    await still(page, 3);
    await touch.send("Emulation.setPageScaleFactor", { pageScaleFactor: 1 });
    await expect.poll(() => page.evaluate(() => visualViewport!.scale)).toBeLessThan(1.05);
    await swipe();
    await still(page, 2);
  });
});
