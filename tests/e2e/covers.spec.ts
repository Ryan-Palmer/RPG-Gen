// Covers and spines in the library (#38): a story's cover is drawn once, behind its first page picture (the fake
// engine writes a fake cover), and the shelf shows each volume as a book; without a cover, tooled leather.
import { expect, test } from "@playwright/test";

// Opening the Library asks for the list again. A route still answering that request when its test ends fails a test
// ("route.fetch: Test ended"), so a test that rewrites the list waits for its own answers first (#307).
const answered = (page: import("@playwright/test").Page) => page.unrouteAll({ behavior: "wait" });

const snap = async (page: import("@playwright/test").Page, name: string) => {
  if (process.env.RPGGEN_SCREENS) await page.screenshot({ path: `tests/e2e/screens/${name}.png` });
};

test("a volume with no cover is tooled leather, with its title on the spine and the cover", async ({ page }) => {
  // Whatever covers earlier tests drew, this shelf has none.
  await page.route("**/api/stories", async (route) => {
    if (route.request().method() !== "GET") return route.fallback();
    const response = await route.fetch();
    const stories = (await response.json()) as { Cover?: string }[];
    await route.fulfill({ response, json: stories.map(({ Cover: _, ...story }) => story) });
  });
  await page.goto("/#/silver-compass");
  await page.getByRole("button", { name: "Library" }).click();
  const volume = page.locator('.volume[data-story="silver-compass"]');
  await expect(volume).not.toHaveClass(/has-cover/);
  await expect(volume.locator(".cover-image")).toHaveCount(0);
  await expect(volume.locator(".spine-title")).toHaveText("The Silver Compass");
  await expect(volume.locator(".cover .volume-title")).toHaveText("The Silver Compass");
  // The gilt tooling: a double fillet round the leather.
  // Polled: the shelf can be redrawn while fonts load (CI, Linux), and a detached element reads as "".
  await expect
    .poll(() => volume.locator(".cover").evaluate((cover) => getComputedStyle(cover, "::before").borderTopStyle))
    .toBe("double");
  await snap(page, "shelf-leather");
  await answered(page);
});

test("a new story's cover is drawn after its first picture and shown on the shelf", async ({ page, request }) => {
  // The opening's stream ends once its picture and then its cover are drawn.
  const begun = await request.post("/api/stories", { data: {} });
  expect(begun.ok()).toBe(true);
  const id = begun.headers()["x-story-id"]!;
  expect(id).toBeTruthy();

  const stories = (await (await request.get("/api/stories")).json()) as { Id: string; Cover?: string }[];
  expect(stories.find((story) => story.Id === id)?.Cover).toBe("cover.png");
  const file = await request.get(`/story-files/${id}/cover.png`);
  expect(file.status()).toBe(200);
  expect(file.headers()["content-type"]).toBe("image/png");

  await page.goto(`/#/${id}`);
  await page.getByRole("button", { name: "Library" }).click();
  const volume = page.locator(`.volume[data-story="${id}"]`);
  await expect(volume).toHaveClass(/has-cover/);
  const image = volume.locator("img.cover-image");
  await expect(image).toHaveAttribute("src", `/story-files/${id}/cover.png`);
  await expect.poll(() => image.evaluate((element) => (element as HTMLImageElement).naturalWidth)).toBeGreaterThan(0);
  await expect(volume.locator(".cover-label .volume-title")).toBeVisible(); // the title is set over the picture
  await snap(page, "shelf-covers");
});

test("a cover that fails to load falls back to the leather", async ({ page }) => {
  await page.route("**/api/stories", async (route) => {
    if (route.request().method() !== "GET") return route.fallback();
    const response = await route.fetch();
    const stories = (await response.json()) as { Id: string; Cover?: string }[];
    await route.fulfill({ response, json: stories.map((story) => (story.Id === "silver-compass" ? { ...story, Cover: "missing.png" } : story)) });
  });
  await page.goto("/#/silver-compass");
  await page.getByRole("button", { name: "Library" }).click();
  const volume = page.locator('.volume[data-story="silver-compass"]');
  await expect(volume).toBeAttached(); // a shelf not drawn yet has no cover image either
  await expect(volume.locator(".cover-image")).toHaveCount(0);
  await expect(volume).not.toHaveClass(/has-cover/);
  await answered(page);
});
