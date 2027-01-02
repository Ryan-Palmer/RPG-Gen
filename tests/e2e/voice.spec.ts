// The narration read aloud (#14), with the fake engine's speaker (a short tone per sentence): a new page is heard
// live as it is spoken, then saved; a page turned back to is read from its saved audio; "Read again" reads the page
// on view; mute is remembered. Playwright cannot hear, so the player's state on #voice is what is checked.
import { expect, test } from "@playwright/test";
import type { APIRequestContext } from "@playwright/test";
import { readFileSync } from "node:fs";
import { book, fork, newStory, settledOn, viewOf, write } from "./helpers.js";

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

/** Page `number`'s saved audio, if it has any. */
const audioOf = async (request: APIRequestContext, id: string, number: number) =>
  (await viewOf<{ Pages: { Audio?: string }[] }>(request, id)).Pages[number]?.Audio;

test("mute is remembered, and a page muted while it is read plays on silently", async ({ page, request }) => {
  const id = await fork(request, 0);
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  const mute = page.getByRole("button", { name: "Mute" });
  await write(page, "We wait for the tide to turn");
  await expect(voice).toHaveAttribute("data-state", "live");
  await mute.click();
  await expect(mute).toHaveAttribute("aria-pressed", "true");
  await expect(voice).toHaveAttribute("data-muted", "true");
  await expect(voice).toHaveAttribute("data-state", "live");
  await expect(voice).toHaveAttribute("data-page", "1");
  await expect.poll(() => audioOf(request, id, 1)).toBe("voice/1.wav");

  await page.reload();
  await expect(mute).toHaveAttribute("aria-pressed", "true");
});

test("a muted page is not read; it is once the sound is turned on", async ({ page, request }) => {
  const id = await fork(request, 0);
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  const mute = page.getByRole("button", { name: "Mute" });
  await expect(voice).toHaveAttribute("data-on", "true");
  await mute.click();
  await write(page, "We wait for the tide to turn");
  const aloud = page.getByRole("button", { name: "Read aloud" });
  await expect(aloud).toBeEnabled({ timeout: 20_000 }); // all is done after the page, and it was not read
  expect(await audioOf(request, id, 1)).toBeUndefined();
  await expect(voice).toHaveAttribute("data-state", "idle");
  await expect(page.locator("#status")).not.toContainText("could not be read");

  await mute.click();
  await expect(voice).toHaveAttribute("data-state", "live");
  await expect(voice).toHaveAttribute("data-page", "1");
  await expect.poll(() => audioOf(request, id, 1)).toBe("voice/1.wav");

  // The button asks for sound too.
  await mute.click();
  await expect(voice).toHaveAttribute("data-state", "idle");
  await page.getByRole("button", { name: "Read again" }).click();
  await expect(mute).toHaveAttribute("aria-pressed", "false");
  await expect(voice).toHaveAttribute("data-state", "saved");
});

test("a reader who writes on hears a sentence that has come to its end, and one that has not fades out", async ({ page, request }) => {
  const id = await fork(request, 0);
  // The test is the storyteller: its sentences come when it says so, faster than they are heard, as the real ones do.
  let say: (said: object | Buffer) => void = () => {};
  const told: string[] = [];
  await page.addInitScript(() => {
    const ramp = AudioParam.prototype.linearRampToValueAtTime;
    AudioParam.prototype.linearRampToValueAtTime = function (value, at) {
      document.documentElement.dataset.fades = String(Number(document.documentElement.dataset.fades ?? 0) + 1);
      return ramp.call(this, value, at);
    };
  });
  const fades = () => page.evaluate(() => Number(document.documentElement.dataset.fades ?? 0));
  await page.routeWebSocket(/\/api\/voice$/, (socket) => {
    say = (said) => socket.send(Buffer.isBuffer(said) ? said : JSON.stringify(said));
    socket.onMessage((message) => void told.push(String(message)));
    say({ kind: "hello", on: true });
  });
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  await expect(voice).toHaveAttribute("data-on", "true");
  await expect.poll(() => told).toEqual(['{"Muted":false}']);
  await write(page, "We wait for the tide to turn");
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await settledOn(page, 1);

  const rate = 8000;
  const sound = (seconds: number) => Buffer.alloc(rate * seconds * 2, 1);
  // A reading gathers 2.5 s of sound before it is heard (#667).
  const begun = () => page.waitForTimeout(2_600);
  const sentence = (index: number) => say({ kind: "sentence", story: id, page: 1, index, text: "", rate });
  sentence(0);
  say(sound(3));
  sentence(1);
  say(sound(30));
  await expect(voice).toHaveAttribute("data-state", "live");
  await begun();
  await write(page, "We climb to the cave");
  await expect(book(page)).toHaveAttribute("data-page", "2");
  await expect(voice).toHaveAttribute("data-page", "1");
  await expect(voice).toHaveAttribute("data-state", "live"); // still in the first sentence
  say(sound(30)); // more of the second, which was on its way
  await expect(voice).toHaveAttribute("data-state", "idle", { timeout: 6_000 });

  expect(await fades()).toBe(0);

  // One that is still coming ends where its sound has come to: more of it is not played.
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await settledOn(page, 2);
  say({ kind: "sentence", story: id, page: 2, index: 0, text: "", rate });
  say(sound(4));
  await expect(voice).toHaveAttribute("data-page", "2");
  await begun();
  await write(page, "We look about");
  await expect(book(page)).toHaveAttribute("data-page", "3");
  await expect(voice).toHaveAttribute("data-state", "live");
  expect(await fades()).toBe(1);
  const heard = await voice.getAttribute("data-heard");
  say(sound(30));
  say({ kind: "unread", story: id, page: 2 });
  await expect(voice).toHaveAttribute("data-state", "idle", { timeout: 6_000 });
  await expect(voice).toHaveAttribute("data-heard", heard!);
  expect(await fades()).toBe(1);

  // Left off with the page still on view (a question to the DM): it fades out too.
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await settledOn(page, 3);
  say({ kind: "sentence", story: id, page: 3, index: 0, text: "", rate });
  say(sound(2));
  await expect(voice).toHaveAttribute("data-page", "3");
  say({ kind: "unread", story: id, page: 3 });
  await expect(voice).toHaveAttribute("data-state", "idle", { timeout: 6_000 });
  expect(await fades()).toBe(2);
});

test("the DM's question is heard after a saved reading that is ending", async ({ page, request }) => {
  const id = await newStory(request, {}); // its opening has saved sound
  let say: (said: object | Buffer) => void = () => {};
  await page.routeWebSocket(/\/api\/voice$/, (socket) => {
    say = (said) => socket.send(Buffer.isBuffer(said) ? said : JSON.stringify(said));
    say({ kind: "hello", on: true });
  });
  // Page 0 as saved: sound to 4 s, then a pause, then sound to 30 s.
  const rate = 8000;
  const samples = Int16Array.from({ length: 30 * rate }, (_, index) => (index >= 4 * rate && index < 5 * rate ? 0 : 3000));
  const header = Buffer.alloc(44);
  header.write("RIFF", 0);
  header.writeUInt32LE(36 + samples.byteLength, 4);
  header.write("WAVEfmt ", 8);
  header.writeUInt32LE(16, 16);
  header.writeUInt16LE(1, 20);
  header.writeUInt16LE(1, 22);
  header.writeUInt32LE(rate, 24);
  header.writeUInt32LE(rate * 2, 28);
  header.writeUInt16LE(2, 32);
  header.writeUInt16LE(16, 34);
  header.write("data", 36);
  header.writeUInt32LE(samples.byteLength, 40);
  await page.route("**/voice/0.wav", (route) => route.fulfill({ contentType: "audio/wav", body: Buffer.concat([header, Buffer.from(samples.buffer)]) }));
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  await page.getByRole("button", { name: "Read again" }).click();
  await expect(voice).toHaveAttribute("data-state", "saved");
  await write(page, "We wait for the tide to turn");
  await expect(book(page)).toHaveAttribute("data-page", "1");
  await expect(voice).toHaveAttribute("data-state", "saved"); // on to its pause

  say({ kind: "sentence", story: id, index: 0, text: "", rate });
  say(Buffer.alloc(rate * 2, 1));
  await expect(voice).toHaveAttribute("data-state", "live");
  say({ kind: "silent", story: id });
  await expect(voice).toHaveAttribute("data-state", "idle", { timeout: 8_000 });
});

test("a page whose reader has written on is left unread, and is read when asked for", async ({ page, request }) => {
  const id = await fork(request, 0);
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  await write(page, "We wait for the tide to turn");
  await expect(page.locator("#left-page .plate-placeholder.engraving")).toBeVisible(); // its picture is not there yet
  await write(page, "We climb to the cave");
  await expect(voice).toHaveAttribute("data-state", "live", { timeout: 20_000 });
  await expect(voice).toHaveAttribute("data-page", "2");
  await expect.poll(() => audioOf(request, id, 2)).toBe("voice/2.wav");
  expect(await audioOf(request, id, 1)).toBeUndefined();

  await settledOn(page, 2);
  await page.getByRole("button", { name: "Previous page" }).click();
  await settledOn(page, 1);
  await page.getByRole("button", { name: "Read aloud" }).click();
  await expect(voice).toHaveAttribute("data-page", "1");
  await expect.poll(() => audioOf(request, id, 1)).toBe("voice/1.wav");
});

test("a reading of saved sound ends where the voice next pauses", async ({ page }) => {
  await page.goto("/");
  const pauses = await page.evaluate(async () => {
    const { nextPause } = (await import("/voice.js" as string)) as { nextPause: (samples: Float32Array, rate: number, from: number) => number | undefined };
    const rate = 1000;
    // Sound but for a breath of 0.1 s at 2 s and a pause of 0.5 s at 5 s.
    const samples = Float32Array.from({ length: 30 * rate }, (_, index) => ((index >= 2000 && index < 2100) || (index >= 5000 && index < 5500) ? 0 : 0.5));
    return [nextPause(samples, rate, 1), nextPause(samples, rate, 6)];
  });
  expect(pauses[0]).toBeCloseTo(5.2, 1);
  expect(pauses[1]).toBeUndefined();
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

test("the reader stops a reading, live or saved, and the rest of it is not heard", async ({ page, request }) => {
  const id = await fork(request, 0);
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  const button = page.locator("#voice-replay");
  await write(page, "We wait for the tide to turn");
  await expect(voice).toHaveAttribute("data-state", "live");
  await expect(button).toHaveText("Stop reading");
  await button.click();
  await expect(voice).toHaveAttribute("data-state", "idle");
  // The rest of the page comes and is saved, unheard.
  await voice.evaluate((root) =>
    new MutationObserver(() => root.dataset.state !== "idle" && (document.documentElement.dataset.again = "true")).observe(root, { attributeFilter: ["data-state"] }),
  );
  await expect.poll(() => audioOf(request, id, 1), { timeout: 20_000 }).toBe("voice/1.wav");
  await expect(button).toHaveText("Read again");
  await expect(button).toBeEnabled();
  expect(await page.evaluate(() => document.documentElement.dataset.again)).toBeUndefined();

  await button.click();
  await expect(voice).toHaveAttribute("data-state", "saved");
  await expect(button).toHaveText("Stop reading");
  await button.click();
  await expect(voice).toHaveAttribute("data-state", "idle");
  await expect(button).toHaveText("Read again");

  // The next page is read as ever.
  await write(page, "We climb to the cave");
  await expect(voice).toHaveAttribute("data-page", "2");
  await expect(voice).toHaveAttribute("data-state", "live");
});

// A page's audio is saved as FLAC (the sidecar's /flac; the fake voice keeps WAV). audio/noise.* were both made by
// soundfile from the same 4,800 samples of noise, the ends of the 16-bit range among them.
const noise = (kind: "wav" | "flac") => readFileSync(new URL(`./audio/noise.${kind}`, import.meta.url));

test("the browser decodes a saved FLAC to the very samples of the WAV", async ({ page, request }) => {
  await page.goto("/");
  const decoded = await page.evaluate(
    async ([wav, flac]) => {
      const decode = async (text: string) => {
        const bytes = Uint8Array.from(atob(text), (letter) => letter.charCodeAt(0));
        // At the file's own rate, so that nothing is resampled.
        const buffer = await new OfflineAudioContext(1, 1, 48_000).decodeAudioData(bytes.buffer);
        return Array.from(buffer.getChannelData(0));
      };
      return { wav: await decode(wav!), flac: await decode(flac!) };
    },
    [noise("wav").toString("base64"), noise("flac").toString("base64")],
  );
  expect(decoded.wav.length).toBe(4_800);
  expect(decoded.flac.length).toBe(4_800);
  expect(decoded.flac.filter((sample, index) => sample !== decoded.wav[index]).length).toBe(0);
  expect(Math.min(...decoded.flac)).toBe(-1);

  // And the page's own player reads one: a decode that failed would leave it idle.
  const id = await newStory(request, {});
  await page.route("**/voice/0.wav", (route) => route.fulfill({ contentType: "audio/flac", body: noise("flac") }));
  await page.goto(`/#/${id}`);
  const voice = page.locator("#voice");
  await expect(page.getByRole("button", { name: "Read again" })).toBeEnabled();
  const heard = Number((await voice.getAttribute("data-heard")) ?? 0);
  await page.getByRole("button", { name: "Read again" }).click();
  await expect.poll(async () => Number(await voice.getAttribute("data-heard"))).toBe(heard + 1);
});
