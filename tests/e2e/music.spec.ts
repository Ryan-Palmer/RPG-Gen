// Music behind the page (#47) against the fake engine's placeholder tones: off by default (nothing is fetched), turned on
// in the reader settings and remembered, looping, following the page's mood, and turned down under the storyteller.
// Playwright cannot hear, so the player's state on #music is what is checked.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page, Route } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

/** Screenshots for review in tests/e2e/screens/, only with RPGGEN_SCREENS=1 (as book.spec.ts). */
const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");

async function begin(request: APIRequestContext): Promise<string> {
  const begun = await request.post("/api/stories", { data: {} });
  expect(begun.ok()).toBe(true);
  return begun.headers()["x-story-id"]!;
}

const moods = async (request: APIRequestContext, id: string) =>
  ((await (await request.get(`/api/stories/${id}`)).json()) as { Moods: string[] }).Moods;

async function choose(page: Page, volume: string): Promise<void> {
  await page.getByRole("button", { name: "Settings" }).click();
  await page.getByRole("group", { name: "Music" }).getByLabel(volume).check();
  if (process.env.RPGGEN_SCREENS === "1") await page.screenshot({ path: path.join(screens, `music-${volume}.png`) });
  await page.keyboard.press("Escape");
}

test("music is off until the reader turns it on, and the choice is remembered", async ({ page, request }) => {
  const asked: string[] = [];
  page.on("request", (sent) => sent.url().includes("/api/music") && asked.push(sent.url()));
  const id = await begin(request);
  const [opening] = await moods(request, id);
  await page.goto(`/#/${id}`);
  const music = page.locator("#music");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await expect(music).toHaveAttribute("data-state", "off");
  expect(asked).toEqual([]);

  await choose(page, "Soft");
  await expect(music).toHaveAttribute("data-state", "playing");
  await expect(music).toHaveAttribute("data-mood", opening!);
  // A third clip has begun: the loop goes on.
  await expect.poll(async () => Number(await music.getAttribute("data-clips"))).toBeGreaterThanOrEqual(3);
  // Each draw asks for the list, then for one clip of this mood; no other mood is fetched.
  const paths = asked.map((url) => new URL(url).pathname).filter((url) => !url.endsWith("/ended"));
  expect(paths.filter((_, index) => index % 2 === 0).every((url) => url === "/api/music")).toBe(true);
  expect([...new Set(paths.filter((_, index) => index % 2 === 1))].sort()).toEqual(
    [1, 2].map((take) => `/api/music/${opening}-${take}.mp3`),
  );

  await page.reload();
  await expect(music).toHaveAttribute("data-state", "playing");
  await choose(page, "No music");
  await expect(music).toHaveAttribute("data-state", "off");
});

test("the music follows the page on view into a fight and back", async ({ page, request }) => {
  const id = await begin(request);
  await page.goto(`/#/${id}`);
  await choose(page, "Medium");
  const music = page.locator("#music");
  await page.locator("#input").fill("We wait for the wolves");
  await page.locator("#input").press("Enter");
  await expect(music).toHaveAttribute("data-mood", "battle", { timeout: 30_000 });

  const [opening, fight] = await moods(request, id);
  expect(fight).toBe("battle");
  expect(opening).not.toBe("battle");
  await page.getByRole("button", { name: "Previous page" }).click();
  await expect(music).toHaveAttribute("data-mood", opening!);
});

/** The votes the page sends: "/api/music/calm-1.mp3/refreshed". */
function votes(page: Page, kind: "ended" | "refreshed"): string[] {
  const sent: string[] = [];
  page.on("request", (request) => {
    if (request.method() === "POST" && request.url().endsWith(`/${kind}`)) sent.push(new URL(request.url()).pathname);
  });
  return sent;
}

test("another tune plays at once, and votes are sent for a refresh and an end", async ({ page, request }) => {
  const id = await begin(request);
  const [opening] = await moods(request, id);
  const [refreshed, ended] = [votes(page, "refreshed"), votes(page, "ended")];
  await page.goto(`/#/${id}`);
  await page.getByRole("button", { name: "Settings" }).click();
  const another = page.locator(".another-tune");
  await expect(another).toBeHidden(); // no music
  await page.getByRole("group", { name: "Music" }).getByLabel("Soft").check();
  await expect(another).toHaveText("Play another tune");
  const music = page.locator("#music");
  await expect.poll(() => ended.length).toBeGreaterThan(0);

  // The one playing gives way to the other within a second of the click.
  const begun = Number(await music.getAttribute("data-clips"));
  await another.click();
  await expect.poll(async () => Number(await music.getAttribute("data-clips")), { timeout: 1_000 }).toBeGreaterThan(begun);
  await page.waitForTimeout(400); // the new clip is heard
  // Twice at once is one press.
  await another.evaluate((button: HTMLElement) => [1, 2].forEach(() => button.click()));
  await page.waitForTimeout(400);
  expect([...refreshed].sort()).toEqual([1, 2].map((take) => `/api/music/${opening}-${take}.mp3/refreshed`));
  await expect(music).toHaveAttribute("data-mood", opening!);

  // Enter held down is one press, not one for each repeat.
  await another.focus();
  for (let repeat = 0; repeat < 4; repeat++) {
    await page.keyboard.down("Enter");
    await page.waitForTimeout(400);
  }
  await page.keyboard.up("Enter");
  expect(refreshed).toHaveLength(3);

  // A phone on its side: the panel ends on the screen.
  await page.setViewportSize({ width: 844, height: 390 });
  const panel = (await page.locator("#settings").boundingBox())!;
  expect(panel.y + panel.height).toBeLessThanOrEqual(390);
  await page.setViewportSize({ width: 1440, height: 900 });

  if (process.env.RPGGEN_SCREENS === "1") {
    await page.screenshot({ path: path.join(screens, "music-refresh.png") });
    await page.setViewportSize({ width: 390, height: 844 });
    await page.screenshot({ path: path.join(screens, "music-refresh-phone.png") });
  }
});

test("a mood with one tune says so, and a change of mood is no vote against", async ({ page, request }) => {
  const id = await begin(request);
  const refreshed = votes(page, "refreshed");
  await page.goto(`/#/${id}`);
  await choose(page, "Medium");
  await page.locator("#input").fill("We wait for the wolves");
  await page.locator("#input").press("Enter");
  await expect(page.locator("#music")).toHaveAttribute("data-mood", "battle", { timeout: 30_000 });
  await page.getByRole("button", { name: "Settings" }).click();
  const another = page.locator(".another-tune");
  await expect(another).toHaveText("Only one tune for this mood");
  await expect(another).toBeDisabled();
  expect(refreshed).toEqual([]);
  if (process.env.RPGGEN_SCREENS === "1") await page.screenshot({ path: path.join(screens, "music-one-tune.png") });
});

test("a disliked tune is passed over, and no tune follows itself", async ({ page, request }) => {
  const id = await begin(request);
  const [opening] = await moods(request, id);
  const clip = (name: string, liking: number) => ({ Mood: opening, Url: `/api/music/${name}.mp3`, Liking: liking });
  await page.route("**/api/music", (route) =>
    route.fulfill({ json: [clip("calm-1", 1e-9), clip("sorrow-1", 0.5), clip("sorrow-2", 0.5)] }),
  );
  const refreshed = votes(page, "refreshed");
  await page.goto(`/#/${id}`);
  await choose(page, "Soft");
  await expect(page.locator("#music")).toHaveAttribute("data-state", "playing");
  await page.getByRole("button", { name: "Settings" }).click();
  // A tune skipped before it is heard gets no vote, and a busy computer is late with the sound: press until six have one.
  await expect(async () => {
    await page.locator(".another-tune").click();
    expect(refreshed.length).toBeGreaterThanOrEqual(6);
  }).toPass({ intervals: [600] });
  expect(refreshed.filter((url) => url.includes("calm-1"))).toEqual([]);
  expect(refreshed.filter((url, index) => url === refreshed[index - 1])).toEqual([]);
});

test("a tune made meanwhile joins the mood at the next draw", async ({ page, request }) => {
  const id = await begin(request);
  const refreshed = votes(page, "refreshed");
  const [opening] = await moods(request, id);
  let names = ["calm-1"];
  await page.route("**/api/music", (route) =>
    route.fulfill({ json: names.map((name) => ({ Mood: opening, Url: `/api/music/${name}.mp3`, Liking: 0.5 })) }),
  );
  await page.goto(`/#/${id}`);
  await choose(page, "Soft");
  await page.getByRole("button", { name: "Settings" }).click();
  const another = page.locator(".another-tune");
  await expect(another).toHaveText("Only one tune for this mood");
  names = ["calm-1", "sorrow-1"];
  await expect(another).toHaveText("Play another tune");
  await page.waitForTimeout(1_200); // the clip playing is heard, whichever it is
  await another.click();
  await expect.poll(() => refreshed.length).toBe(1);
  // The other one plays now: the next press is a vote against it.
  await page.waitForTimeout(400);
  await another.click();
  await expect.poll(() => new Set(refreshed).size).toBe(2);
});

test("a press after the library was away never plays the same tune again", async ({ page, request }) => {
  const id = await begin(request);
  await page.goto(`/#/${id}`);
  const refreshed = votes(page, "refreshed");
  await choose(page, "Soft");
  const music = page.locator("#music");
  await expect(music).toHaveAttribute("data-state", "playing");
  await page.getByRole("button", { name: "Settings" }).click();
  const away = (route: Route) => route.abort();
  await page.route("**/api/music", away);
  // Past the clip set up before it went away, so the last one follows itself.
  const begun = Number(await music.getAttribute("data-clips"));
  await expect.poll(async () => Number(await music.getAttribute("data-clips")), { timeout: 20_000 }).toBeGreaterThanOrEqual(begun + 2);
  await page.waitForTimeout(1_000);
  await page.locator(".another-tune").click();
  await page.waitForTimeout(400);
  expect(refreshed).toEqual([]); // no other tune can be read: it plays on, with no vote
  await page.unroute("**/api/music", away);
  await page.locator(".another-tune").click();
  await expect.poll(() => refreshed.length).toBe(1);
  await page.waitForTimeout(400);
  await page.locator(".another-tune").click();
  await expect.poll(() => new Set(refreshed).size).toBe(2);
});

test("the music is turned down while the storyteller speaks, unless muted", async ({ page, request }) => {
  const id = await begin(request);
  await page.goto(`/#/${id}`);
  await choose(page, "Full");
  const music = page.locator("#music");
  const replay = page.getByRole("button", { name: "Read again" });
  await expect(music).toHaveAttribute("data-ducked", "false");
  await replay.click();
  await expect(music).toHaveAttribute("data-ducked", "true");
  await expect(music).toHaveAttribute("data-ducked", "false"); // the reading ended
  await page.getByRole("button", { name: "Mute" }).click();
  await replay.click();
  await expect(page.locator("#voice")).toHaveAttribute("data-state", "saved");
  await expect(music).toHaveAttribute("data-ducked", "false");
});

test("music pauses in a hidden tab, unless the storyteller is still reading", async ({ page, request }) => {
  const id = await begin(request);
  await page.goto(`/#/${id}`);
  await choose(page, "Soft");
  const music = page.locator("#music");
  await expect(music).toHaveAttribute("data-state", "playing");
  const hide = (hidden: boolean) =>
    page.evaluate((hidden) => {
      Object.defineProperty(document, "hidden", { configurable: true, get: () => hidden });
      document.dispatchEvent(new Event("visibilitychange"));
    }, hidden);

  await hide(true);
  await expect(music).toHaveAttribute("data-paused", "true");
  const begun = await music.getAttribute("data-clips");
  await page.waitForTimeout(5_000); // longer than a placeholder clip
  expect(await music.getAttribute("data-clips")).toBe(begun);
  await hide(false);
  await expect(music).toHaveAttribute("data-paused", "false");

  await page.getByRole("button", { name: "Read again" }).click();
  await hide(true);
  await expect(music).toHaveAttribute("data-paused", "false");
  await expect(music).toHaveAttribute("data-paused", "true"); // the reading ended
});

test("a take that cannot be read is skipped, and the mood still plays", async ({ page, request }) => {
  const id = await begin(request);
  const [opening] = await moods(request, id);
  const good = `/api/music/${opening}-1.mp3`;
  await page.route("**/api/music", (route) =>
    route.fulfill({ json: ["/broken.mp3", good].map((Url) => ({ Mood: opening, Url, Liking: 0.5 })) }),
  );
  await page.route("**/broken.mp3", (route) => route.fulfill({ body: "not sound" }));
  await page.goto(`/#/${id}`);
  await choose(page, "Soft");
  await expect(page.locator("#music")).toHaveAttribute("data-mood", opening!);
});

test("only the library's own clips are served", async ({ request }) => {
  expect((await request.get("/api/music/calm-1.mp3")).headers()["content-type"]).toBe("audio/wav");
  expect((await request.get("/api/music/calm-9.mp3")).status()).toBe(404);
  expect((await request.get("/api/music/..%2FCLAUDE.md")).status()).toBe(404);
});
