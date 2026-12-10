// The narration read aloud (#14), with the fake engine's speaker (a short tone per sentence): a new page is heard
// live as it is spoken, then saved; a page turned back to is read from its saved audio; "Read again" reads the page
// on view; mute is remembered. Playwright cannot hear, so the player's state on #voice is what is checked.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page } from "@playwright/test";

/** A new story from the first tale; its opening is read aloud and saved before the stream ends. */
async function begin(request: APIRequestContext): Promise<string> {
  const begun = await request.post("/api/stories", { data: {} });
  expect(begun.ok()).toBe(true);
  const id = begun.headers()["x-story-id"]!;
  expect(id).toBeTruthy();
  return id;
}

async function turn(page: Page, words: string): Promise<void> {
  await page.locator("#input").fill(words);
  await page.locator("#input").press("Enter");
}

test("a page is saved with its audio, served as a WAV", async ({ request }) => {
  const id = await begin(request);
  const story = (await (await request.get(`/api/stories/${id}`)).json()) as { Pages: { Audio?: string }[] };
  expect(story.Pages[0]!.Audio).toBe("voice/0.wav");
  const file = await request.get(`/story-files/${id}/voice/0.wav`);
  expect(file.status()).toBe(200);
  expect(file.headers()["content-type"]).toBe("audio/wav");
  const bytes = await file.body();
  expect(bytes.subarray(0, 4).toString("ascii")).toBe("RIFF");
  expect(bytes.length).toBeGreaterThan(44);
});

test("a new page is heard live, read again, and read from its saved audio when turned back to", async ({ page, request }) => {
  const id = await begin(request);
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  const replay = page.getByRole("button", { name: "Read again" });
  await expect(voice).toHaveAttribute("data-on", "true");
  await expect(replay).toBeEnabled(); // the opening was read and saved

  await turn(page, "We look along the shore for tracks");
  await expect(voice).toHaveAttribute("data-state", "live");
  await expect(voice).toHaveAttribute("data-page", "1");
  // Once spoken the page is saved: it can be read again.
  await expect(voice).toHaveAttribute("data-state", "idle", { timeout: 30_000 });
  await expect(replay).toBeEnabled();

  await replay.click();
  await expect(voice).toHaveAttribute("data-state", "saved");
  await expect(voice).toHaveAttribute("data-page", "1");

  // Turning back reads the page turned to; turning on reads the next.
  await page.getByRole("button", { name: "Previous page" }).click();
  await expect(voice).toHaveAttribute("data-page", "0");
  await expect(voice).toHaveAttribute("data-state", "saved");
  await page.getByRole("button", { name: "Next page" }).click();
  await expect(voice).toHaveAttribute("data-page", "1");
  await expect(voice).toHaveAttribute("data-state", "saved");
});

test("mute is remembered, and a muted page still plays on silently", async ({ page, request }) => {
  const id = await begin(request);
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  const mute = page.getByRole("button", { name: "Mute" });
  await expect(mute).toHaveAttribute("aria-pressed", "false");
  await mute.click();
  await expect(mute).toHaveAttribute("aria-pressed", "true");
  await expect(voice).toHaveAttribute("data-muted", "true");

  await page.reload();
  await expect(page.getByRole("button", { name: "Mute" })).toHaveAttribute("aria-pressed", "true");

  // Muted, the live page is still followed (so unmuting picks it up), at no volume.
  await turn(page, "We wait for the tide to turn");
  await expect(voice).toHaveAttribute("data-state", "live");
  await expect(voice).toHaveAttribute("data-page", "1");
  await page.getByRole("button", { name: "Mute" }).click();
  await expect(voice).toHaveAttribute("data-muted", "false");
});

test("the server answers the browser's close: the socket closes cleanly (#153)", async ({ page }) => {
  await page.goto("/text.html");
  const closed = await page.evaluate(
    () =>
      new Promise<{ code: number; clean: boolean }>((resolve, reject) => {
        const socket = new WebSocket(`${location.origin.replace(/^http/, "ws")}/api/voice`);
        socket.onmessage = () => socket.close(1000, "done"); // the hello: the socket is open
        socket.onclose = (event) => resolve({ code: event.code, clean: event.wasClean });
        window.setTimeout(() => reject(new Error("the socket did not close")), 10_000);
      }),
  );
  expect(closed).toEqual({ code: 1000, clean: true });
});
