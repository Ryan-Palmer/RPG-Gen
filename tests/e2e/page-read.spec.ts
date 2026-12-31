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
