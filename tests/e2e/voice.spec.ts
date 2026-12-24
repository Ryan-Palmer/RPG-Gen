// The narration read aloud (#14), with the fake engine's speaker (a short tone per sentence): a new page is heard
// live as it is spoken, then saved; a page turned back to is read from its saved audio; "Read again" reads the page
// on view; mute is remembered. Playwright cannot hear, so the player's state on #voice is what is checked.
import { expect, test } from "@playwright/test";
import { fork, newStory, viewOf, write } from "./helpers.js";

test("a page is saved with its audio, served as a WAV", async ({ request }) => {
  const id = await newStory(request, {});
  const view = await viewOf<{ Pages: { Audio?: string }[] }>(request, id);
  expect(view.Pages[0]!.Audio).toBe("voice/0.wav");
  const file = await request.get(`/story-files/${id}/voice/0.wav`);
  expect(file.status()).toBe(200);
  expect(file.headers()["content-type"]).toBe("audio/wav");
  const bytes = await file.body();
  expect(bytes.subarray(0, 4).toString("ascii")).toBe("RIFF");
  expect(bytes.length).toBeGreaterThan(44);
});

test("a new page is heard live, read again, and read from its saved audio when turned back to", async ({ page, request }) => {
  const id = await newStory(request, {});
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  const replay = page.getByRole("button", { name: "Read again" });
  await expect(voice).toHaveAttribute("data-on", "true");
  await expect(replay).toBeEnabled(); // the opening was read and saved

  await write(page, "We look along the shore for tracks");
  await expect(voice).toHaveAttribute("data-state", "live");
  await expect(voice).toHaveAttribute("data-page", "1");
  // Once spoken the page is saved: it can be read again.
  await expect(voice).toHaveAttribute("data-state", "idle");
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
  const id = await fork(request, 0);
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
  await write(page, "We wait for the tide to turn");
  await expect(voice).toHaveAttribute("data-state", "live");
  await expect(voice).toHaveAttribute("data-page", "1");
  await page.getByRole("button", { name: "Mute" }).click();
  await expect(voice).toHaveAttribute("data-muted", "false");
});

test("the server answers the browser's close: the socket closes cleanly (#153)", async ({ page }) => {
  await page.goto("/");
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

test("a voice made in the middle of a page is a pause: the page stays live, muted or turned, and goes on after it (#445)", async ({ page, request }) => {
  const id = await newStory(request, {});
  // This test is the server's voice: it says a sentence of the opening, then is silent as if it made a voice.
  let say = (_message: string | Buffer): void => {};
  await page.routeWebSocket(/\/api\/voice/, (socket) => {
    say = (message) => socket.send(message);
    say(JSON.stringify({ kind: "hello", on: true }));
  });
  const sentence = (index: number): void => {
    say(JSON.stringify({ kind: "sentence", story: id, page: 0, index, text: "A line.", rate: 48000 }));
    say(Buffer.alloc(9600)); // a tenth of a second
  };
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  const mute = page.getByRole("button", { name: "Mute" });
  await expect(voice).toHaveAttribute("data-on", "true");

  sentence(0);
  await expect(voice).toHaveAttribute("data-heard", "1");
  await page.waitForTimeout(500); // its sound is long over
  await expect(voice).toHaveAttribute("data-state", "live");

  // Muted in the pause: the next line is still played, at no volume.
  await mute.click();
  sentence(1);
  await expect(voice).toHaveAttribute("data-heard", "2");
  await expect(voice).toHaveAttribute("data-muted", "true");
  await mute.click();
  await expect(voice).toHaveAttribute("data-state", "live");

  say(JSON.stringify({ kind: "saved", story: id, page: 0, audio: "voice/0.wav" }));
  await expect(voice).toHaveAttribute("data-state", "idle");
});

test("a page turned while its voice is made: the other page is quiet, and back on it the reading goes on (#445)", async ({ page, request }) => {
  const id = await newStory(request, {});
  await page.goto(`/#/${id}`);
  await write(page, "We look along the shore for tracks");
  const voice = page.locator("#voice");
  await expect(voice).toHaveAttribute("data-state", "live");
  await expect(voice).toHaveAttribute("data-state", "idle");

  let say = (_message: string | Buffer): void => {};
  await page.routeWebSocket(/\/api\/voice/, (socket) => {
    say = (message) => socket.send(message);
    say(JSON.stringify({ kind: "hello", on: true }));
  });
  const sentence = (index: number): void => {
    say(JSON.stringify({ kind: "sentence", story: id, page: 1, index, text: "A line.", rate: 48000 }));
    say(Buffer.alloc(9600));
  };
  await page.reload();
  await expect(voice).toHaveAttribute("data-on", "true");
  sentence(0);
  await expect(voice).toHaveAttribute("data-state", "live");
  await expect(voice).toHaveAttribute("data-page", "1");

  await page.getByRole("button", { name: "Mute" }).click(); // so that turning back reads no saved page over it
  await page.getByRole("button", { name: "Previous page" }).click();
  await expect(voice).toHaveAttribute("data-state", "idle");
  sentence(1);
  await expect(voice).toHaveAttribute("data-state", "idle");
  await page.getByRole("button", { name: "Next page" }).click();
  sentence(2);
  await expect(voice).toHaveAttribute("data-state", "live");
  await expect(voice).toHaveAttribute("data-page", "1");
});
