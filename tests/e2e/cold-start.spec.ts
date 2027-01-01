// The start of an evening (docs/design/cold-start.md): the storyteller's model may be off, still loading or loaded with other
// settings when the page is opened. The reader is told before a word is typed, and told again when it is there.
import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import { asTheyAre, fork, open, quill, write } from "./helpers.js";

const status = (page: Page) => page.locator("#status");
const waiting = "The storyteller's model is not loaded yet.";

/** The server's answer about the model: `Waiting` until `ready` is called. */
async function model(page: Page, there = false) {
  const now = { there, asked: 0 };
  await page.route("**/api/ready", (route) => {
    now.asked++;
    return route.fulfill({ json: now.there ? {} : { Waiting: waiting } });
  });
  return now;
}

test("a page opened before the storyteller is there says so at the quill, and says when it is", async ({ page, request }) => {
  const now = await model(page);
  await open(page, `/#/${await fork(request, 1)}`);
  await expect(status(page)).toHaveText(waiting);
  await quill(page).fill("We walk on"); // the words may be written meanwhile
  now.there = true;
  await expect(status(page)).toHaveText("The storyteller is ready.", { timeout: 15_000 });
  await expect(quill(page)).toHaveValue("We walk on");
  const asked = now.asked;
  await page.waitForTimeout(6000);
  expect(now.asked).toBe(asked); // and is asked no more
});

test("with the library open the reader is told there too", async ({ page }) => {
  const now = await model(page);
  await page.route("**/api/stories", (route) => route.fulfill({ json: [] })); // the very first evening
  await page.goto("/");
  await expect(page.locator("#panel-note")).toHaveText(waiting);
  now.there = true;
  await expect(page.locator("#panel-note")).toHaveText("The storyteller is ready.", { timeout: 15_000 });
});

test("a page that failed for want of the model says when it is there again; one that failed otherwise keeps its words", async ({ page, request }) => {
  const now = await model(page, true);
  const [mine, other] = [await fork(request, 1), await fork(request, 1)];
  await open(page, `/#/${mine}`);
  const failed = { error: "the storyteller's model did not answer: see that LM Studio is running" };
  await page.route("**/turns", (route) => route.fulfill({ contentType: "text/event-stream", body: `event: Failed\ndata: ${JSON.stringify({ Failed: failed })}\n\n` }));
  await write(page, "We walk on");
  await expect(status(page)).toContainText("The page was not written");
  await page.waitForTimeout(1000);
  await expect(status(page)).toContainText("The page was not written"); // the model is there: nothing more to tell
  now.there = false;
  await write(page, "We walk on");
  await expect(status(page)).toHaveText(`The page was not written; your words are kept. ${waiting}`);
  // Another story has nothing to do with that page.
  await page.goto(`/#/${other}`);
  await expect(status(page)).toHaveText(waiting, { timeout: 15_000 });
  await page.goto(`/#/${mine}`);
  await expect(quill(page)).toHaveValue("We walk on");
  now.there = true;
  await expect(status(page)).toHaveText("The storyteller is ready.", { timeout: 15_000 });
});

/** What the server answers when its model is not loaded (Storyteller.guard). */
const refusal = { status: 503, json: { error: `the storyteller is not there yet. ${waiting}` } };

test("a turn that the server refuses for want of the model keeps its words, and can be sent once it is there", async ({ page, request }) => {
  const now = await model(page, true);
  await open(page, `/#/${await fork(request, 1)}`);
  const last = (await page.locator("#book").getAttribute("data-page"))!;
  now.there = false;
  await page.route("**/turns", (route) => (now.there ? route.fallback() : route.fulfill(refusal)));
  await write(page, "We walk on");
  await expect(status(page)).toHaveText(`The page was not written; your words are kept. ${waiting}`, { timeout: 15_000 });
  await expect(page.locator("#book")).toHaveAttribute("data-page", last);
  await expect(quill(page)).toHaveValue("We walk on");
  now.there = true;
  await expect(status(page)).toHaveText(/The storyteller is ready\.$/, { timeout: 15_000 });
  await write(page, "We walk on");
  await expect(page.locator("#book")).not.toHaveAttribute("data-page", last);
});

test("an opening that the server refuses for want of the model says so", async ({ page }) => {
  const now = await model(page, true);
  await page.route("**/api/stories", (route) => (route.request().method() === "POST" ? route.fulfill(refusal) : route.fulfill({ json: [] })));
  await page.goto("/");
  now.there = false;
  await page.locator('[data-to="tales"]').click();
  await page.locator('[data-to="ready-made"]').click();
  await page.locator('[data-tale="canned"]').click();
  await asTheyAre(page);
  await expect(status(page)).toHaveText(`The story could not begin. ${waiting}`, { timeout: 15_000 });
  now.there = true;
  await expect(status(page)).toHaveText("The story could not begin. The storyteller is ready.", { timeout: 15_000 });
});

test("words given back at a reload keep their notice, and the missing storyteller is told of after it", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 1)}`);
  await page.route("**/turns", () => undefined); // a page that never comes
  await write(page, "We walk on");
  await page.waitForTimeout(500);
  await page.unroute("**/turns");
  const now = await model(page);
  await page.reload();
  await expect(quill(page)).toHaveValue("We walk on", { timeout: 30_000 });
  await expect(status(page)).toHaveText(new RegExp(`^That page was not written.* ${waiting}$`), { timeout: 15_000 });
  now.there = true;
  await expect(status(page)).toHaveText(/^That page was not written.* The storyteller is ready\.$/, { timeout: 15_000 });
});

test("with the server gone the reader is told how to start it", async ({ page, request }) => {
  await open(page, `/#/${await fork(request, 1)}`);
  await page.route("**/api/**", (route) => route.abort());
  await write(page, "We walk on");
  await expect(status(page)).toContainText("scripts/dev.ps1 up");
});

test("a failed answer in the talk is told in whole sentences", async ({ page }) => {
  await open(page);
  await page.click("#new-story");
  await page.click("[data-own]");
  await page.route("**/api/creation/brief/answer", (route) => route.fulfill({ status: 502, json: { error: "the storyteller's model did not answer: see that LM Studio is running" } }));
  await page.getByRole("button", { name: "Talk it over" }).click();
  await page.locator(".talk textarea").fill("a cold coast");
  await page.locator(".talk textarea").press("Enter");
  await expect(page.locator(".talk-status")).toHaveText("The storyteller's model did not answer: see that LM Studio is running. Try again, or go on without it.");
});
