// Push-to-talk (#45) against the fake engine, with a microphone that hears one steady tone: hold F2 or the Speak button,
// and the fake engine's words are written into the quill, never sent. Silence, a slip of a press, a refused microphone,
// a sidecar that is off and a page being written are each answered.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

/** Screenshots for review in tests/e2e/screens/, only with RPGGEN_SCREENS=1 (as book.spec.ts). */
const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");
const takeScreens = process.env.RPGGEN_SCREENS === "1";

/** Server Dictation.fakeText. */
const heard = "We follow the tracks along the shore";

const quill = (page: BrowserPage) => page.locator("#input");
const speak = (page: BrowserPage) => page.locator("#dictate");
const note = (page: BrowserPage) => page.locator("#status");

/** A microphone that hears one steady tone, this loud. A second recorder on it counts the pieces of sound it was given,
 *  so that a test waits until sound was really recorded: a busy machine can take seconds to begin. */
const microphone = (page: BrowserPage, loudness: number) =>
  page.addInitScript((loudness) => {
    const Recorder = window.MediaRecorder; // the real one: a test may break the page's
    const start = Recorder.prototype.start;
    navigator.mediaDevices.getUserMedia = async () => {
      const context = new AudioContext();
      const volume = context.createGain();
      volume.gain.value = loudness;
      const out = context.createMediaStreamDestination();
      const source = context.createOscillator();
      source.connect(volume).connect(out);
      source.start();
      const pieces = { recorded: 0 };
      Object.assign(window, { pieces });
      const second = new Recorder(out.stream);
      second.addEventListener("dataavailable", (event) => (pieces.recorded += event.data.size > 0 ? 1 : 0));
      start.call(second, 100);
      return out.stream;
    };
  }, loudness);

test.beforeEach(({ page }) => microphone(page, 0.5));

/** Speak for a while: ten pieces of a tenth of a second are recorded. */
async function talk(page: BrowserPage) {
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await expect
    .poll(() => page.evaluate(() => (window as unknown as { pieces: { recorded: number } }).pieces.recorded), { timeout: 30_000 })
    .toBeGreaterThan(10);
}

/** A story of the test's own, open at its opening page. */
async function newStory(request: APIRequestContext): Promise<string> {
  const begun = await request.post("/api/stories/silver-compass/fork", { data: { Page: 0 } });
  expect(begun.ok()).toBe(true);
  return ((await begun.json()) as { Id: string }).Id;
}

/** A new story, opened; what the page posts is noted. */
async function open(page: BrowserPage, request: APIRequestContext) {
  const id = await newStory(request);
  const posted: string[] = [];
  page.on("request", (sent) => {
    if (sent.method() === "POST") posted.push(new URL(sent.url()).pathname);
  });
  await page.goto(`/#/${id}`);
  await expect(page).toHaveURL(/\/0$/); // the story is shown: the address names its page
  await expect(quill(page)).toBeEnabled();
  return posted;
}

const sentTurns = (posted: string[]) => posted.filter((url) => url.endsWith("/turns"));

/** Hold the key and speak. */
async function holdKey(page: BrowserPage): Promise<void> {
  await page.keyboard.down("F2");
  await talk(page);
  await page.keyboard.up("F2");
}

test("holding F2 writes the words after what was typed, and sends nothing", async ({ page, request }) => {
  const posted = await open(page, request);
  await quill(page).fill("Bram says:");
  await page.keyboard.down("F2");
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await expect(page.locator("#voice")).toHaveAttribute("data-hushed", "true");
  if (takeScreens) await page.screenshot({ path: path.join(screens, "dictation-listening.png") });
  await talk(page);
  await page.keyboard.up("F2");

  await expect(quill(page)).toHaveValue(`Bram says: ${heard}`);
  await expect(quill(page)).toBeFocused();
  await expect(speak(page)).toHaveAttribute("data-state", "idle");
  await expect(page.locator("#voice")).toHaveAttribute("data-hushed", "false");
  await expect(note(page)).toHaveText("Read your words, then turn the page.");
  if (takeScreens) await page.screenshot({ path: path.join(screens, "dictation-written.png") });
  expect(sentTurns(posted)).toEqual([]);
});

test("holding the Speak button does the same, and keeps the focus in the quill", async ({ page, request }) => {
  const posted = await open(page, request);
  await quill(page).focus();
  await speak(page).hover();
  await page.mouse.down();
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await talk(page);
  await page.mouse.up();
  await expect(quill(page)).toHaveValue(heard);
  await expect(quill(page)).toBeFocused();
  expect(sentTurns(posted)).toEqual([]);
});

test("a slip of a press records nothing", async ({ page, request }) => {
  const posted = await open(page, request);
  // Let go as the recording begins, from inside the page: a press timed from here is long on a busy machine.
  await speak(page).evaluate((button) =>
    new MutationObserver((_, watching) => {
      if ((button as HTMLElement).dataset.state !== "recording") return;
      watching.disconnect();
      document.dispatchEvent(new KeyboardEvent("keyup", { key: "F2" }));
    }).observe(button, { attributeFilter: ["data-state"] }),
  );
  await page.keyboard.down("F2");
  await expect(note(page)).toContainText("while you speak");
  await page.keyboard.up("F2");
  await expect(speak(page)).toHaveAttribute("data-state", "idle");
  await expect(quill(page)).toHaveValue("");
  expect(posted).not.toContain("/api/dictation");
});

test("silence writes no words", async ({ page, request }) => {
  await microphone(page, 0);
  await open(page, request);
  await holdKey(page);
  await expect(note(page)).toContainText("I heard no words");
  await expect(quill(page)).toHaveValue("");
});

test("a refused microphone is said in words", async ({ page, request }) => {
  await page.addInitScript(() => {
    navigator.mediaDevices.getUserMedia = async () => {
      throw new DOMException("Permission denied", "NotAllowedError");
    };
  });
  await open(page, request);
  await page.keyboard.down("F2");
  await page.keyboard.up("F2");
  await expect(note(page)).toContainText("may not use your microphone");
  await expect(speak(page)).toHaveAttribute("data-state", "idle");
});

test("a voice service that is off is said, and the typed words are kept", async ({ page, request }) => {
  await page.route("**/api/dictation", (route) =>
    route.fulfill({
      status: 503,
      contentType: "application/json",
      body: JSON.stringify({ error: "your words could not be heard: the voice service is not answering" }),
    }),
  );
  await open(page, request);
  await quill(page).fill("We wait");
  await holdKey(page);
  await expect(note(page)).toContainText("the voice service is not answering");
  await expect(quill(page)).toHaveValue("We wait");
});

test("while a page is being written the microphone rests", async ({ page, request }) => {
  const posted = await open(page, request);
  await quill(page).fill("We look for tracks");
  await quill(page).press("Enter");
  await expect(speak(page)).toBeDisabled();
  await page.keyboard.down("F2");
  await page.keyboard.up("F2");
  await expect(note(page)).toContainText("The quill is resting");
  expect(posted).not.toContain("/api/dictation");
  await expect(speak(page)).toBeEnabled({ timeout: 30_000 });
});

test("sending the quill's words while still speaking drops the recording", async ({ page, request }) => {
  const posted = await open(page, request);
  await quill(page).fill("We look for tracks");
  await page.keyboard.down("F2");
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await quill(page).press("Enter");
  await expect(speak(page)).toHaveAttribute("data-state", "idle");
  await page.keyboard.up("F2");
  await expect(speak(page)).toBeEnabled({ timeout: 30_000 });
  await expect(quill(page)).toHaveValue("");
  expect(posted).not.toContain("/api/dictation");
});

/** Every microphone track the page opens is kept, to see that it is closed. */
async function watchTracks(page: BrowserPage): Promise<void> {
  await page.addInitScript(() => {
    const real = navigator.mediaDevices.getUserMedia.bind(navigator.mediaDevices);
    const tracks: MediaStreamTrack[] = [];
    Object.assign(window, { tracks });
    navigator.mediaDevices.getUserMedia = async (wanted) => {
      const stream = await real(wanted);
      tracks.push(...stream.getTracks());
      return stream;
    };
  });
}

const openTracks = (page: BrowserPage) =>
  page.evaluate(() => (window as unknown as { tracks: MediaStreamTrack[] }).tracks.filter((track) => track.readyState === "live").length);

/** Hold the key, do `meanwhile` while it records, and see the recording end with its words written. */
async function endedBy(page: BrowserPage, meanwhile: () => Promise<unknown>): Promise<void> {
  await page.keyboard.down("F2");
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await talk(page);
  await meanwhile();
  await expect(quill(page)).toHaveValue(heard);
  await expect(speak(page)).toHaveAttribute("data-state", "idle");
  expect(await openTracks(page)).toBe(0);
}

test("the window losing the reader ends the recording", async ({ page, request }) => {
  await watchTracks(page);
  await open(page, request);
  await endedBy(page, () => page.evaluate(() => window.dispatchEvent(new Event("blur"))));
});

test("switching to another tab ends the recording", async ({ page, request }) => {
  await watchTracks(page);
  await open(page, request);
  await endedBy(page, () =>
    page.evaluate(() => {
      Object.defineProperty(document, "hidden", { configurable: true, get: () => true });
      document.dispatchEvent(new Event("visibilitychange"));
    }),
  );
});

test("a recording stops by itself after 30 seconds", async ({ page, request }) => {
  await watchTracks(page);
  await page.clock.install();
  await open(page, request);
  await endedBy(page, () => page.clock.fastForward(30_000));
});

test("Escape drops the recording", async ({ page, request }) => {
  await watchTracks(page);
  const posted = await open(page, request);
  await page.keyboard.down("F2");
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await page.keyboard.press("Escape");
  await expect(speak(page)).toHaveAttribute("data-state", "idle");
  await page.keyboard.up("F2");
  expect(await openTracks(page)).toBe(0);
  expect(posted).not.toContain("/api/dictation");
});

test("words for a story the reader has left are not written", async ({ page, request }) => {
  await open(page, request);
  const other = await newStory(request);
  await page.route("**/api/dictation", async (route) => {
    await page.evaluate((id) => (location.hash = `#/${id}`), other);
    await expect(page).toHaveURL(new RegExp(`${other}/0$`));
    await route.fulfill({ contentType: "application/json", body: JSON.stringify({ text: heard }) });
  });
  await holdKey(page);
  await expect(note(page)).toContainText("The page moved on");
  await expect(quill(page)).toHaveValue("");
});

test("clicking Speak starts, and clicking again stops", async ({ page, request }) => {
  await watchTracks(page);
  await open(page, request);
  await speak(page).click();
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await talk(page);
  await speak(page).click();
  await expect(quill(page)).toHaveValue(heard);
  expect(await openTracks(page)).toBe(0);
});

test("a screen reader's click, with no pointer, starts and stops", async ({ page, request }) => {
  await open(page, request);
  await speak(page).dispatchEvent("click");
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await talk(page);
  await speak(page).dispatchEvent("click");
  await expect(quill(page)).toHaveValue(heard);
});

test("tabbing away from a held Speak button ends the recording", async ({ page, request }) => {
  await watchTracks(page);
  await open(page, request);
  await speak(page).focus();
  await page.keyboard.down("Space");
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await talk(page);
  await page.keyboard.press("Tab");
  await expect(quill(page)).toHaveValue(heard);
  await page.keyboard.up("Space");
  expect(await openTracks(page)).toBe(0);
});

test("a microphone taken away mid-recording is said, and closed", async ({ page, request }) => {
  await watchTracks(page);
  const posted = await open(page, request);
  await page.keyboard.down("F2");
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await page.evaluate(() => (window as unknown as { tracks: MediaStreamTrack[] }).tracks[0]!.dispatchEvent(new Event("ended")));
  await expect(note(page)).toContainText("The microphone stopped");
  await expect(speak(page)).toHaveAttribute("data-state", "idle");
  await page.keyboard.up("F2");
  expect(await openTracks(page)).toBe(0);
  expect(posted).not.toContain("/api/dictation");
});

test("a recorder that cannot start leaves the microphone closed", async ({ page, request }) => {
  await watchTracks(page);
  await page.addInitScript(() => {
    window.MediaRecorder.prototype.start = () => {
      throw new DOMException("no", "NotSupportedError");
    };
  });
  await open(page, request);
  await page.keyboard.down("F2");
  await expect(note(page)).toContainText("could not be opened");
  await page.keyboard.up("F2");
  await expect(speak(page)).toHaveAttribute("data-state", "idle");
  expect(await openTracks(page)).toBe(0);
});
