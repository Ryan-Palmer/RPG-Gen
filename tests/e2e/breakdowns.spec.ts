// What the reader is told when something breaks (#594): in plain words, with their own words kept and a way on.
import { expect, test } from "@playwright/test";
import { hold, newStory, open, quill, story, viewOf, write } from "./helpers.js";

const failed = (error: string) => ({ status: 200, contentType: "text/event-stream", body: `event: Failed\ndata: ${JSON.stringify({ Failed: { error } })}\n\n` });

test("a page that was not written says why; the words are kept, and sent again they make the page", async ({ page, request }) => {
  const id = await newStory(request);
  await open(page, `/#/${id}`);
  await page.route("**/turns", (route) => route.fulfill(failed("the storyteller's answer could not be read")), { times: 1 });
  await write(page, "We climb down to the shingle");
  await expect(page.locator("#status")).toHaveText(
    "The page was not written: the storyteller's answer could not be read. Your words are kept: send them again, or say it another way.",
  );
  await expect(quill(page)).toBeEnabled();
  await expect(quill(page)).toHaveValue("We climb down to the shingle");
  await quill(page).press("Enter");
  await expect(quill(page)).toHaveValue("");
  expect((await viewOf(request, id)).Pages).toHaveLength(2);
});

test("a storyteller who says nothing for long is told of, and a reload gives the words back", async ({ page, request }) => {
  await page.clock.install();
  await open(page, `/#/${await newStory(request)}`);
  await hold(page, "**/turns");
  await write(page, "We climb down to the shingle");
  await expect(page.locator("#where")).toHaveText("Writing the next page…");
  const told = page.locator("#status");
  // The last page's picture and reading may still be finished first: no alarm for that.
  await page.clock.runFor(120_000);
  await expect(told).not.toContainText("longer than usual");
  await page.clock.runFor(70_000);
  await expect(told).toContainText("This page takes much longer than usual. To stop waiting, reload: your words are kept.");
  await expect(told).toContainText("LM Studio");
  await page.reload();
  await expect(quill(page)).toHaveValue("We climb down to the shingle");
});

test("the library names a story that cannot be opened", async ({ page }) => {
  await page.route("**/api/unlisted-stories", (route) => route.fulfill({ json: [{ Folder: "20261209-the-lost-one", Reason: "its title page is damaged (its pages are still in its folder)" }] }));
  await open(page, `/#/${story}`);
  await page.click("#library");
  await page.locator('[data-to="shelves"]').click();
  await expect(page.locator("[data-unlisted]")).toContainText("20261209-the-lost-one: its title page is damaged (its pages are still in its folder).");
});

test("a page whose picture never comes says so", async ({ page, request }) => {
  const id = await newStory(request);
  await open(page, `/#/${id}`);
  // The server's own stream, with the engraver giving up in place of the picture.
  await page.route("**/turns", async (route) => {
    const response = await route.fetch();
    const events = (await response.text()).split("\n\n").filter((event) => !event.startsWith("event: PictureReady"));
    const drawn = events.findIndex((event) => event.includes('"illustrating"'));
    events.splice(drawn + 1, 0, 'event: Stage\ndata: {"Stage":{"name":"undrawn"}}');
    await route.fulfill({ response, body: events.join("\n\n") });
  });
  await write(page, "We climb down to the shingle");
  await expect(page.locator("#status")).toContainText("No picture came for page 1");
  await expect(quill(page)).toBeEnabled();
});

test("a page that failed for another reason than the model does not ask for the words again", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await page.route("**/turns", (route) => route.fulfill(failed("line 2 of its pages.jsonl is damaged")), { times: 1 });
  await write(page, "We climb down to the shingle");
  await expect(page.locator("#status")).toHaveText("The page was not written: line 2 of its pages.jsonl is damaged. Your words are kept.");
});

test("the alarm goes as soon as the page goes on", async ({ page, request }) => {
  await page.clock.install();
  await open(page, `/#/${await newStory(request)}`);
  // A stream of the test's own: a fulfilled one arrives in one piece.
  await page.evaluate(() => {
    const server = window.fetch;
    window.fetch = (url, options) => {
      if (!String(url).includes("/turns")) return server(url, options);
      const body = new ReadableStream({
        start: (stream) => void Object.assign(window, { tell: (text: string) => stream.enqueue(new TextEncoder().encode(text)) }),
      });
      return Promise.resolve(new Response(body, { headers: { "Content-Type": "text/event-stream" } }));
    };
  });
  const tell = (kind: string, data: object) =>
    page.evaluate((text) => (window as unknown as { tell: (text: string) => void }).tell(text), `event: ${kind}\ndata: ${JSON.stringify({ [kind]: data })}\n\n`);
  await write(page, "We climb down to the shingle");
  await page.clock.runFor(2_000);
  const told = page.locator("#status");
  await tell("Stage", { name: "narrating" });
  await expect(told).toHaveText("The tale is set down…");
  await page.clock.runFor(80_000);
  await expect(told).toHaveText("The tale is set down…");
  await page.clock.runFor(15_000);
  await expect(told).toContainText("much longer than usual");
  await tell("NarrationDelta", { text: "The shingle" });
  await expect(told).toHaveText("The tale is set down…");
});

test("a page that missed its picture and its reading gets them when the reader asks", async ({ page, request }) => {
  const id = await newStory(request);
  // The opening as a page whose picture and reading failed.
  await page.route(`**/api/stories/${id}`, async (route) => {
    const response = await route.fetch();
    const view = (await response.json()) as { Pages: { Image?: string; Audio?: string }[] };
    delete view.Pages[0]!.Image;
    delete view.Pages[0]!.Audio;
    await route.fulfill({ response, json: view });
  });
  const asked: unknown[] = [];
  let answer = 'event: Stage\ndata: {"Stage":{"name":"undrawn"}}\n\n';
  await page.route("**/missed", async (route) => {
    asked.push(route.request().postDataJSON());
    await route.fulfill({ status: 200, contentType: "text/event-stream", body: answer });
  });
  await open(page, `/#/${id}`);
  const draw = page.getByRole("button", { name: "Draw this picture" });
  await draw.focus();
  await page.keyboard.press("Enter");
  await expect(page.locator("#status")).toContainText("No picture came for page 0");
  await expect(draw).toBeFocused(); // to try again
  answer = `event: PictureReady\ndata: ${JSON.stringify({ PictureReady: { Number: 0, Image: "pages/0.png", ImagePrompt: "a plate", Timings: {} } })}\n\n`;
  await draw.click();
  await expect(page.locator("#left-page .plate-image")).toBeVisible();
  await expect(draw).toHaveCount(0);
  await expect(page.locator("#status")).toHaveText("");

  answer = "";
  await page.getByRole("button", { name: "Read aloud" }).click();
  await expect(page.getByRole("button", { name: "Read aloud" })).toBeEnabled();
  await expect.poll(() => asked).toEqual([{ Page: 0, What: "Picture" }, { Page: 0, What: "Picture" }, { Page: 0, What: "Reading" }]);
});

test("nothing is asked for while a page is still written, drawn or read", async ({ page, request }) => {
  await open(page, `/#/${await newStory(request)}`);
  await write(page, "We climb down to the shingle");
  await expect(quill(page)).toBeEnabled({ timeout: 30_000 }); // the page is there; its picture and reading are not
  const reading = page.locator("#voice-replay");
  await expect(reading).toContainText("Read aloud");
  await expect(reading).toBeDisabled();
  await expect(page.getByRole("button", { name: "Draw this picture" })).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Read again" })).toBeEnabled({ timeout: 40_000 });
});
