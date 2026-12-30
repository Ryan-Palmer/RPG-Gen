// What the reader is told when something breaks (#594): in plain words, with their own words kept and a way on.
import { expect, test } from "@playwright/test";
import { hold, newStory, open, quill, story, viewOf, write } from "./helpers.js";

const failed = (error: string) => ({ status: 200, contentType: "text/event-stream", body: `event: Failed\ndata: ${JSON.stringify({ Failed: { error } })}\n\n` });

test("a page that was not written says why; the words are kept, and sent again they make the page", async ({ page, request }) => {
  const id = await newStory(request);
  await open(page, `/#/${id}`);
  await page.route("**/turns", (route) => route.fulfill(failed("the resolver's answer could not be read")), { times: 1 });
  await write(page, "We climb down to the shingle");
  await expect(page.locator("#status")).toHaveText(
    "The page was not written: the resolver's answer could not be read. Your words are kept: send them again, or say it another way.",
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
  await page.route("**/api/unlisted-stories", (route) => route.fulfill({ json: [{ Folder: "20261209-the-lost-one", Reason: "its story.json is damaged" }] }));
  await open(page, `/#/${story}`);
  await page.click("#library");
  await expect(page.locator("[data-unlisted]")).toContainText("20261209-the-lost-one: its story.json is damaged. Its pages are still in its folder.");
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
