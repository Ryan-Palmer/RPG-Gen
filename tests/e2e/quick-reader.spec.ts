// A reader who is quicker than the server, or whose connection drops (#361): a second click while the first is on its
// way, a click while a leaf turns, a turn's stream that breaks once its page is stored. Answers are held back on purpose,
// so nothing here depends on how fast the machine is.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage, Route } from "@playwright/test";

const story = "silver-compass";
const book = (page: BrowserPage) => page.locator("#book");
const quill = (page: BrowserPage) => page.locator("#input");
const status = (page: BrowserPage) => page.locator("#status");

/** A story of the test's own: the canned one, told another way from page `at`. */
async function telling(request: APIRequestContext, at = 2): Promise<string> {
  const forked = await request.post(`/api/stories/${story}/fork`, { data: { Page: at } });
  expect(forked.status()).toBe(201);
  return ((await forked.json()) as { Id: string }).Id;
}

async function open(page: BrowserPage, id: string) {
  await page.goto(`/#/${id}`);
  await expect(book(page)).toHaveAttribute("data-state", "still");
}

/** Hold every POST to `url` until `release` is called; `asked` counts them. */
async function hold(page: BrowserPage, url: string) {
  const held = { asked: 0, release: () => {} };
  const released = new Promise<void>((resolve) => (held.release = resolve));
  await page.route(url, async (route: Route) => {
    held.asked++;
    await released;
    await route.fallback();
  });
  return held;
}

const inputs = async (request: APIRequestContext, id: string) =>
  ((await (await request.get(`/api/stories/${id}`)).json()) as { Pages: { Input: string }[] }).Pages.map((page) => page.Input);

/** Break each turn's stream as if the connection dropped: just before its first `event`, or just after it. */
const breakTurns = (page: BrowserPage, event: string, when: "before" | "after") =>
  page.addInitScript(
    ([event, when]) => {
      const real = window.fetch.bind(window);
      window.fetch = async (...asked: Parameters<typeof fetch>) => {
        const answer = await real(...asked);
        if (!String(asked[0]).includes("/turns") || !answer.body) return answer;
        const [heard, rest] = answer.body.tee();
        void rest.pipeTo(new WritableStream()); // the server goes on, as it does once a page is stored
        let text = "";
        const decoder = new TextDecoder();
        const cut = new TransformStream<Uint8Array, Uint8Array>({
          transform(chunk, controller) {
            const had = text.length;
            text += decoder.decode(chunk, { stream: true });
            const start = text.indexOf(`event: ${event}\n`);
            const end = start < 0 ? -1 : when === "before" ? start : text.indexOf("\n\n", start) + 2;
            if (start < 0 || (when === "after" && end === 1)) return controller.enqueue(chunk);
            controller.enqueue(new TextEncoder().encode(text.slice(had, end)));
            // Once what came before has been read: an error at once would throw it away.
            window.setTimeout(() => controller.error(new TypeError("network error")), 50);
          },
        });
        return new Response(heard.pipeThrough(cut), { status: answer.status, headers: answer.headers });
      };
    },
    [event, when],
  );

test("a second click on a fork begins no second telling", async ({ page, request }) => {
  await open(page, await telling(request));
  const forks = await hold(page, "**/fork");
  await page.getByRole("button", { name: "Journal" }).click();
  await page.locator('[data-fork="1"]').dblclick();
  await expect.poll(() => forks.asked).toBe(1);
  forks.release();
  await expect(book(page)).toHaveAttribute("data-page", "1");
  await expect(page.locator("#panel")).toBeHidden();
  expect(forks.asked).toBe(1);
});

test("a second click on Copy makes no second copy", async ({ page, request }) => {
  const hero = {
    Hero: {
      Name: "Oda Marsh",
      Pronouns: "She",
      Concept: "a bell-founder's daughter",
      Looks: "a tall woman in a leather apron",
      Class: "fighter",
      Array: { Str: 15, Dex: 14, Con: 13, Int: 8, Wis: 10, Cha: 12 },
      Plus2: "Strength",
      Plus1: "Constitution",
      Skills: ["Athletics", "Perception"],
      Expertise: [],
    },
  };
  const made = await request.post("/api/characters", { data: hero });
  expect(made.ok()).toBe(true);
  const { Id: id } = (await made.json()) as { Id: string };
  await open(page, story);
  const copies = await hold(page, "**/api/characters/*/copy");
  await page.locator("#library").click();
  await page.locator("[data-characters]").click();
  await page.locator(`[data-character="${id}"]`).getByRole("button", { name: "Copy" }).dblclick();
  await expect.poll(() => copies.asked).toBe(1);
  copies.release();
  await expect(page.locator(".characters-status")).toHaveText("Oda Marsh is copied.");
  expect(copies.asked).toBe(1);
});

test("while a page is torn out nothing can be written after it", async ({ page, request }) => {
  const id = await telling(request);
  await open(page, id);
  const tears = await hold(page, "**/undo");
  page.on("dialog", (dialog) => void dialog.accept());
  await page.locator("#undo").click();
  await expect.poll(() => tears.asked).toBe(1);
  await expect(quill(page)).toBeDisabled();
  await expect(page.locator("#undo")).toBeHidden();
  tears.release();
  await expect(book(page)).toHaveAttribute("data-page", "1");
  await expect(quill(page)).toBeEnabled();
  await expect(quill(page)).toBeFocused();
  await expect(status(page)).toHaveText("");
  expect(await inputs(request, id)).toHaveLength(2);
});

test("a tear-out that is refused gives the quill back", async ({ page, request }) => {
  await open(page, await telling(request));
  await page.route("**/undo", (route) => route.fulfill({ status: 503, json: { error: "the story is not answering; try again" } }));
  page.on("dialog", (dialog) => void dialog.accept());
  await page.locator("#undo").click();
  await expect(status(page)).toContainText("not answering");
  await expect(quill(page)).toBeEnabled();
  await expect(page.locator("#undo")).toBeVisible();
  await expect(book(page)).toHaveAttribute("data-page", "2");
});

test("the way back to the latest page works while a leaf is still turning", async ({ page, request }) => {
  await open(page, await telling(request));
  // Both clicks land in one task, so the leaf is in the air at the second however slow the machine is.
  await page.evaluate(() => {
    document.getElementById("previous")!.click();
    document.getElementById("latest")!.click();
  });
  await expect(book(page)).toHaveAttribute("data-page", "2");
  await expect(book(page)).toHaveAttribute("data-state", "still");
  await expect(quill(page)).toBeFocused();
});

test("a tale chosen while a page is written says why it does not begin", async ({ page, request }) => {
  await open(page, await telling(request));
  const turns = await hold(page, "**/turns");
  await quill(page).fill("look around");
  await quill(page).press("Enter");
  await expect.poll(() => turns.asked).toBe(1);
  await page.locator("#library").click();
  await page.locator('[data-tale="canned"]').click();
  await expect(status(page)).toHaveText("Wait for the page being written to finish.");
  turns.release();
  await expect(quill(page)).toHaveValue("", { timeout: 20_000 });
});

test("a connection that drops after the page still brings the page its picture", async ({ page, request }) => {
  const id = await telling(request);
  await breakTurns(page, "PageReady", "after");
  await open(page, id);
  await quill(page).fill("look around");
  await quill(page).press("Enter");
  await expect(quill(page)).toHaveValue("", { timeout: 20_000 });
  await expect(quill(page)).toBeEnabled();
  await expect(page.locator("#left-page .plate img")).toBeVisible({ timeout: 30_000 });
  await expect(book(page)).toHaveAttribute("data-page", "3");
});

test("a page stored as the connection dropped is shown, and its words are not sent twice", async ({ page, request }) => {
  const id = await telling(request);
  await breakTurns(page, "PageReady", "before");
  await open(page, id);
  await quill(page).fill("look around");
  await quill(page).press("Enter");
  await expect(quill(page)).toHaveValue("", { timeout: 20_000 });
  await expect(quill(page)).toBeEnabled();
  await expect(book(page)).toHaveAttribute("data-page", "3");
  expect(await inputs(request, id)).toHaveLength(4);
});

test("a page that could not be fetched when it was ready is fetched again", async ({ page, request }) => {
  const id = await telling(request);
  await open(page, id);
  await quill(page).fill("look around");
  // The first look at the finished page fails, as on a connection that blinks.
  let failed = false;
  await page.route(`**/api/stories/${id}`, async (route) => {
    const answer = await route.fetch();
    const written = ((await answer.json()) as { Pages: unknown[] }).Pages.length > 3;
    if (failed || !written) return route.fulfill({ response: answer });
    failed = true;
    await route.abort();
  });
  await quill(page).press("Enter");
  await expect(page.locator("#right-page .live")).toHaveCount(0, { timeout: 30_000 }); // the stored page, not its draft
  await expect(page.locator("#undo")).toBeVisible({ timeout: 20_000 });
  await expect(status(page)).toHaveText("");
  expect(failed).toBe(true);
  await quill(page).fill("walk on");
  await quill(page).press("Enter");
  await expect(quill(page)).toHaveValue("", { timeout: 20_000 });
  expect((await inputs(request, id)).slice(3)).toEqual(["look around", "walk on"]);
});
