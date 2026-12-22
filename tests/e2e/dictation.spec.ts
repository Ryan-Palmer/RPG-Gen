// Push-to-talk (#45) against the fake engine, with Chromium's fake microphone (it beeps): hold F2 or the Speak button,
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

/** A new story from the first tale, opened; what the page posts is noted. */
async function open(page: BrowserPage, request: APIRequestContext) {
  const begun = await request.post("/api/stories", { data: {} });
  expect(begun.ok()).toBe(true);
  const posted: string[] = [];
  page.on("request", (sent) => {
    if (sent.method() === "POST") posted.push(new URL(sent.url()).pathname);
  });
  await page.goto(`/#/${begun.headers()["x-story-id"]}`);
  await expect(page).toHaveURL(/\/0$/); // the story is shown: the address names its page
  await expect(quill(page)).toBeEnabled();
  return posted;
}

const sentTurns = (posted: string[]) => posted.filter((url) => url.endsWith("/turns"));

/** Hold the key long enough for the fake microphone to beep. */
async function holdKey(page: BrowserPage, milliseconds = 1500): Promise<void> {
  await page.keyboard.down("F2");
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await page.waitForTimeout(milliseconds);
  await page.keyboard.up("F2");
}

test("holding F2 writes the words after what was typed, and sends nothing", async ({ page, request }) => {
  const posted = await open(page, request);
  await quill(page).fill("Bram says:");
  await page.keyboard.down("F2");
  await expect(speak(page)).toHaveAttribute("data-state", "recording");
  await expect(page.locator("#voice")).toHaveAttribute("data-hushed", "true");
  if (takeScreens) await page.screenshot({ path: path.join(screens, "dictation-listening.png") });
  await page.waitForTimeout(1500);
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
  await page.waitForTimeout(1500);
  await page.mouse.up();
  await expect(quill(page)).toHaveValue(heard);
  await expect(quill(page)).toBeFocused();
  expect(sentTurns(posted)).toEqual([]);
});

test("a slip of a press records nothing", async ({ page, request }) => {
  const posted = await open(page, request);
  await holdKey(page, 50);
  await expect(note(page)).toContainText("while you speak");
  await expect(speak(page)).toHaveAttribute("data-state", "idle");
  await expect(quill(page)).toHaveValue("");
  expect(posted).not.toContain("/api/dictation");
});

test("silence writes no words", async ({ page, request }) => {
  // A microphone that hears nothing at all.
  await page.addInitScript(() => {
    navigator.mediaDevices.getUserMedia = async () => {
      const context = new AudioContext();
      const silence = context.createGain();
      silence.gain.value = 0;
      const out = context.createMediaStreamDestination();
      const source = context.createOscillator();
      source.connect(silence).connect(out);
      source.start();
      return out.stream;
    };
  });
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
