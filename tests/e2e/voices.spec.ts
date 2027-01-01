// A voice of their own on the character form (#655) and the choice of microphone and speakers (#660). The server's
// answers about voices are stood in for, and so are the microphone and the devices. Everyone here is made up.
// With RPGGEN_SCREENS=1, screenshots go to tests/e2e/screens/.
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";
import { newStory, open, quill, shot, write } from "./helpers.js";

const script = "The miller counted nine grey geese, and then the river rose.";

/** A WAV of quiet, so long that it is still heard when a test looks. */
function clip(seconds = 20, rate = 8000): Buffer {
  const wav = Buffer.alloc(44 + seconds * rate * 2);
  wav.write("RIFF");
  wav.writeUInt32LE(wav.length - 8, 4);
  wav.write("WAVEfmt ", 8);
  wav.writeUInt32LE(16, 16);
  wav.writeUInt16LE(1, 20);
  wav.writeUInt16LE(1, 22);
  wav.writeUInt32LE(rate, 24);
  wav.writeUInt32LE(rate * 2, 28);
  wav.writeUInt16LE(2, 32);
  wav.writeUInt16LE(16, 34);
  wav.write("data", 36);
  wav.writeUInt32LE(wav.length - 44, 40);
  return wav;
}

interface Heard {
  /** What getUserMedia was asked for, each time. */
  asked: unknown[];
  tracks: MediaStreamTrack[];
  sinks: string[];
  devices: { kind: string; deviceId: string; label: string }[];
}

/** A microphone that hears a steady tone, and two microphones and two speakers to choose from. */
const devices = (page: BrowserPage) =>
  page.addInitScript(() => {
    const heard: Heard = {
      asked: [],
      tracks: [],
      sinks: [],
      devices: [
        { kind: "audioinput", deviceId: "default", label: "Default - Desk microphone" },
        { kind: "audioinput", deviceId: "desk", label: "Desk microphone" },
        { kind: "audioinput", deviceId: "head", label: "Headset microphone" },
        { kind: "audiooutput", deviceId: "room", label: "Room speakers" },
        { kind: "audiooutput", deviceId: "cans", label: "Headphones" },
      ],
    };
    Object.assign(window, { heard });
    navigator.mediaDevices.enumerateDevices = async () => heard.devices as unknown as MediaDeviceInfo[];
    navigator.mediaDevices.getUserMedia = async (constraints) => {
      heard.asked.push(constraints?.audio);
      const wanted = (constraints?.audio as MediaTrackConstraints | undefined)?.deviceId as { exact: string } | undefined;
      if (wanted && !heard.devices.some((device) => device.deviceId === wanted.exact))
        throw new DOMException("gone", "OverconstrainedError");
      const context = new AudioContext();
      const out = context.createMediaStreamDestination();
      const source = context.createOscillator();
      source.connect(out);
      source.start();
      heard.tracks.push(...out.stream.getTracks());
      return out.stream;
    };
    const sink = async function (id: string) {
      heard.sinks.push(id);
    };
    Object.assign(AudioContext.prototype, { setSinkId: sink });
    Object.assign(HTMLMediaElement.prototype, { setSinkId: sink });
  });

const heard = <Value>(page: BrowserPage, read: string) => page.evaluate<Value>(`window.heard.${read}`);

interface Stubs {
  saved: Record<string, unknown>[];
  made: Record<string, unknown>[];
  recorded: Buffer[];
}

/** The voice routes, a library of one with a voice, and saves that are noted and go nowhere. */
async function stubs(page: BrowserPage, refuse = false): Promise<Stubs> {
  const noted: Stubs = { saved: [], made: [], recorded: [] };
  let takes = 0;
  const take = () => {
    takes++;
    return { Id: `take-${takes}`, File: `/api/characters/voices/take-${takes}.wav` };
  };
  const wenna = {
    Id: "wenna-rook",
    Hero: { Name: "Wenna Rook", Pronouns: "She", Concept: "a ferrywoman", Looks: "a tall woman in oilskins", Class: "", Array: {}, Plus2: "", Plus1: "", Skills: [], Expertise: [] },
    Voice: "slow and dry",
    Meet: true,
    ClassName: "",
    Problems: [],
    Portrait: "wenna-rook.png",
    VoiceFile: "wenna-rook.voice-kept.wav",
    VoiceRecorded: false,
  };
  await page.route("**/api/characters", async (route) => {
    if (route.request().method() === "GET") return route.fulfill({ json: { Characters: [wenna], Unread: [], VoiceScript: script } });
    noted.saved.push(route.request().postDataJSON());
    return route.fulfill({ json: {} });
  });
  await page.route("**/api/characters/wenna-rook", (route) => {
    noted.saved.push(route.request().postDataJSON());
    return route.fulfill({ json: {} });
  });
  await page.route("**/character-files/**", (route) => route.fulfill({ contentType: "audio/wav", body: clip() }));
  await page.route("**/api/characters/voices", (route) => {
    if (refuse) return route.fulfill({ status: 503, json: { error: "The voice is not ready. Try again in a moment." } });
    noted.made.push(route.request().postDataJSON());
    return route.fulfill({ json: take() });
  });
  await page.route("**/api/characters/voices/recorded", (route) => {
    noted.recorded.push(route.request().postDataBuffer()!);
    return route.fulfill({ json: take() });
  });
  await page.route("**/api/characters/voices/*.wav", (route) => route.fulfill({ contentType: "audio/wav", body: clip() }));
  return noted;
}

const maker = (page: BrowserPage) => page.locator(".voice-maker");
const button = (page: BrowserPage, name: string) => maker(page).getByRole("button", { name, exact: true });
const rows = (page: BrowserPage) => maker(page).locator(".voice-takes li");
const keep = (page: BrowserPage, row: number) => rows(page).nth(row).getByRole("radio", { name: "Keep this one" });

async function openCharacters(page: BrowserPage) {
  await page.locator("#library").click();
  await page.locator("[data-characters]").click();
}

async function edit(page: BrowserPage) {
  await openCharacters(page);
  await page.getByRole("button", { name: "Edit Wenna Rook" }).click();
}

test.beforeEach(({ page }) => devices(page));

test("two takes are made from the words, and the second is kept", async ({ page }) => {
  const noted = await stubs(page);
  await open(page);
  await openCharacters(page);
  await page.getByRole("button", { name: "Make a character" }).click();
  await expect(button(page, "Hear it")).toBeDisabled();
  await page.locator(".characters [name=name]").fill("Odo Marsh");
  await page.locator(".characters [name=voice]").fill("gruff and warm");
  await button(page, "Hear it").click();
  await expect(rows(page)).toHaveCount(1);
  await expect(keep(page, 0)).toBeChecked(); // there was no voice: the new one is chosen
  await expect(button(page, "Stop Voice 1")).toBeVisible(); // heard at once
  await button(page, "Try another").click();
  await expect(rows(page)).toHaveCount(2);
  await expect(button(page, "Stop Voice 2")).toBeVisible();
  await expect(button(page, "Play Voice 1")).toBeVisible(); // one at a time
  await expect(keep(page, 1)).toBeChecked(); // the newest, until the reader chooses
  await keep(page, 1).focus();
  await page.keyboard.press("ArrowUp");
  await expect(keep(page, 0)).toBeChecked();
  await page.keyboard.press("ArrowDown");
  await expect(keep(page, 1)).toBeChecked();
  expect(noted.made[1]).toMatchObject({ Voice: "gruff and warm", Hero: { Name: "Odo Marsh" } });
  await maker(page).scrollIntoViewIfNeeded();
  await shot(page, "voice-takes");
  await page.setViewportSize({ width: 390, height: 844 });
  await maker(page).scrollIntoViewIfNeeded();
  expect(await page.locator("#panel-body").evaluate((body) => body.scrollWidth - body.clientWidth)).toBeLessThanOrEqual(0);
  await shot(page, "voice-takes-phone");
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.getByRole("button", { name: "Save" }).click();
  await expect.poll(() => noted.saved.length).toBe(1);
  expect(noted.saved[0]).toMatchObject({ Take: "take-2" });
  expect(noted.saved[0]).not.toHaveProperty("DropVoice");
});

test("one's own voice is recorded at 48 kHz, as it is", async ({ page }) => {
  const noted = await stubs(page);
  await open(page);
  await edit(page);
  await expect(rows(page)).toHaveCount(1);
  await expect(keep(page, 0)).toBeChecked();
  await button(page, "Record my own").click();
  await expect(maker(page).locator(".voice-script")).toHaveText(script);
  await shot(page, "voice-record");
  await page.setViewportSize({ width: 390, height: 844 });
  await maker(page).scrollIntoViewIfNeeded();
  await shot(page, "voice-record-phone");
  await page.setViewportSize({ width: 1280, height: 720 });
  await button(page, "Start").click();
  await expect(maker(page)).toHaveAttribute("data-state", "recording");
  await expect(page.locator("#voice")).toHaveAttribute("data-hushed", "true");
  await page.waitForTimeout(1000); // something to record
  await button(page, "Stop").click();
  await expect(rows(page)).toHaveCount(2);
  await expect(rows(page).nth(1)).toContainText("My recording 1");
  await expect(keep(page, 0)).toBeChecked(); // their voice stays chosen until the reader says
  await expect(page.locator("#voice")).toHaveAttribute("data-hushed", "false");
  const wav = noted.recorded[0]!;
  expect(wav.toString("latin1", 0, 4)).toBe("RIFF");
  expect(wav.readUInt32LE(24)).toBe(48000);
  expect(wav.readUInt16LE(22)).toBe(1);
  expect(wav.length).toBeGreaterThan(44);
  expect(await heard(page, "asked")).toEqual([{ echoCancellation: false, noiseSuppression: false, autoGainControl: false }]);
  expect(await heard(page, "tracks.map((track) => track.readyState)")).toEqual(["ended"]);
  await keep(page, 1).check();
  await page.getByRole("button", { name: "Save" }).click();
  await expect.poll(() => noted.saved.length).toBe(1);
  expect(noted.saved[0]).toMatchObject({ Take: "take-1" });
});

test("a voice is removed with the save, and can be had back before it", async ({ page }) => {
  const noted = await stubs(page);
  await open(page);
  await edit(page);
  await button(page, "Remove their voice").click();
  await expect(rows(page).nth(0)).toContainText("Removed when you save");
  await button(page, "Keep it after all").click();
  await expect(keep(page, 0)).toBeChecked();
  await button(page, "Remove their voice").click();
  await page.getByRole("button", { name: "Save" }).click();
  await expect.poll(() => noted.saved.length).toBe(1);
  expect(noted.saved[0]).toMatchObject({ DropVoice: true });
  expect(noted.saved[0]).not.toHaveProperty("Take");
});

test("a chosen take counts as a change, and a reload keeps a removal but no take", async ({ page }) => {
  const noted = await stubs(page);
  await open(page);
  await edit(page);
  await button(page, "Hear it").click();
  await expect(rows(page)).toHaveCount(2);
  await keep(page, 1).check();
  let asked = 0;
  page.once("dialog", (dialog) => {
    asked++;
    void dialog.dismiss();
  });
  await page.getByRole("button", { name: "Back to The Characters" }).click();
  expect(asked).toBe(1);
  await button(page, "Remove their voice").click();
  await page.reload();
  await openCharacters(page);
  await expect(rows(page)).toHaveCount(1);
  await expect(rows(page).nth(0)).toContainText("Removed when you save");
  await page.getByRole("button", { name: "Save" }).click();
  await expect.poll(() => noted.saved.length).toBe(1);
  expect(noted.saved[0]).toMatchObject({ DropVoice: true });
  expect(noted.saved[0]).not.toHaveProperty("Take");
});

for (const [how, leave] of [
  ["closing the panel", (page: BrowserPage) => page.keyboard.press("Escape")],
  ["Leave it", (page: BrowserPage) => page.getByRole("button", { name: "Leave it" }).click()],
] as const)
  test(`${how} calls off the recording and lets the microphone go`, async ({ page }) => {
    const noted = await stubs(page);
    await open(page);
    await edit(page);
    await button(page, "Record my own").click();
    await button(page, "Start").click();
    await expect(maker(page)).toHaveAttribute("data-state", "recording");
    await leave(page);
    await expect.poll(() => heard(page, "tracks.map((track) => track.readyState)")).toEqual(["ended"]);
    await expect(page.locator("#voice")).toHaveAttribute("data-hushed", "false");
    expect(noted.recorded).toEqual([]);
  });

test("a take still being made is called off on leaving", async ({ page }) => {
  await stubs(page);
  let asked = 0;
  await page.route("**/api/characters/voices", () => void asked++); // never answered
  await open(page);
  await edit(page);
  await button(page, "Hear it").click();
  await expect(maker(page).locator(".voice-status")).toHaveText("Making a voice...");
  await expect(page.locator(".characters [name=talk]")).toBeEnabled();
  const failed = page.waitForEvent("requestfailed", (request) => request.url().endsWith("/api/characters/voices"));
  await page.getByRole("button", { name: "Leave it" }).click();
  await failed;
  expect(asked).toBe(1);
});

test("a voice that cannot be made is one line, and the form goes on", async ({ page }) => {
  await stubs(page, true);
  await open(page);
  await edit(page);
  await button(page, "Hear it").click();
  await expect(maker(page).locator(".voice-status")).toHaveText("The voice is not ready. Try again in a moment.");
  await expect(button(page, "Hear it")).toBeEnabled();
  await expect(rows(page)).toHaveCount(1);
  await expect(page.getByRole("button", { name: "Save" })).toBeEnabled();
});

const settings = (page: BrowserPage) => page.getByRole("button", { name: "Settings" }).click();
const chosen = (page: BrowserPage, name: string) => page.locator("#settings").getByRole("combobox", { name });

test("the chosen microphone and speakers are kept over a reload and used", async ({ page, request }) => {
  const id = await newStory(request, {});
  await page.goto(`/#/${id}`);
  await expect(quill(page)).toBeEnabled();
  await settings(page);
  await expect(chosen(page, "Microphone").locator("option")).toHaveText(["The computer's own", "Desk microphone", "Headset microphone"]);
  await chosen(page, "Microphone").selectOption("head");
  await chosen(page, "Speakers").selectOption("cans");
  await shot(page, "settings-devices");
  await page.reload();
  await expect(quill(page)).toBeEnabled();
  await settings(page);
  await expect(chosen(page, "Microphone")).toHaveValue("head");
  await expect(chosen(page, "Speakers")).toHaveValue("cans");
  await page.keyboard.press("Escape");
  await page.keyboard.down("F2");
  await expect(page.locator("#dictate")).toHaveAttribute("data-state", "recording");
  await page.keyboard.up("F2");
  expect(await heard(page, "asked")).toEqual([{ deviceId: { exact: "head" } }]);
  // The storyteller reads through the chosen speakers, and moves while it plays.
  await write(page, "We look along the shore for tracks");
  await expect(page.locator("#voice")).toHaveAttribute("data-state", "live");
  await expect.poll(() => heard<string[]>(page, "sinks")).toContain("cans");
  await settings(page);
  await chosen(page, "Speakers").selectOption("room");
  await expect.poll(() => heard<string[]>(page, "sinks.at(-1)")).toBe("room");
});

test("a chosen device that is gone gives the computer's own, and is not forgotten", async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem("rpggen.devices", JSON.stringify({ microphone: "gone", speakers: "gone" })));
  const id = await newStory(request, {});
  await page.goto(`/#/${id}`);
  await expect(quill(page)).toBeEnabled();
  await settings(page);
  await expect(chosen(page, "Microphone")).toHaveValue("");
  await expect(chosen(page, "Speakers")).toHaveValue("");
  await page.keyboard.press("Escape");
  await page.keyboard.down("F2");
  await expect(page.locator("#dictate")).toHaveAttribute("data-state", "recording");
  await page.keyboard.up("F2");
  expect(await heard(page, "asked")).toEqual([{ deviceId: { exact: "gone" } }, true]);
  await expect(page.locator("#status")).not.toContainText("microphone could not");
  // It comes back.
  await page.evaluate(() => {
    (window as unknown as { heard: Heard }).heard.devices.push({ kind: "audioinput", deviceId: "gone", label: "Old microphone" });
    navigator.mediaDevices.dispatchEvent(new Event("devicechange"));
  });
  await settings(page);
  await expect(chosen(page, "Microphone")).toHaveValue("gone");
});

test("hidden device names are shown once the microphone is allowed", async ({ page }) => {
  await page.addInitScript(() => {
    const heard = (window as unknown as { heard: Heard }).heard;
    const named = heard.devices;
    heard.devices = [{ kind: "audioinput", deviceId: "", label: "" }];
    const ask = navigator.mediaDevices.getUserMedia;
    navigator.mediaDevices.getUserMedia = async (constraints) => {
      heard.devices = named;
      return ask(constraints);
    };
  });
  await open(page);
  await settings(page);
  await page.getByRole("button", { name: "Show the names" }).click();
  await expect(chosen(page, "Microphone").locator("option")).toHaveCount(3);
  await expect(page.getByRole("button", { name: "Show the names" })).toBeHidden();
  await expect(chosen(page, "Microphone")).toBeFocused();
  expect(await heard(page, "tracks.map((track) => track.readyState)")).toEqual(["ended"]);
});
