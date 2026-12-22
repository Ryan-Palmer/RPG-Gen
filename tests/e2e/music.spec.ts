// Music behind the page (#47) against the fake engine's placeholder tones: off by default (nothing is fetched), turned on
// in the reader settings and remembered, looping, following the page's mood, and turned down under the storyteller.
// Playwright cannot hear, so the player's state on #music is what is checked.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page } from "@playwright/test";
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
  // The list and this mood's one clip; no other mood is fetched.
  expect(asked.map((url) => new URL(url).pathname)).toEqual(["/api/music", `/api/music/${opening}-1.mp3`]);
  // Two clips are set up at the start; a third means the first ended and the loop goes on.
  await expect.poll(async () => Number(await music.getAttribute("data-clips"))).toBeGreaterThanOrEqual(3);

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
    route.fulfill({ json: [{ Mood: opening, Url: "/broken.mp3" }, { Mood: opening, Url: good }] }),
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
