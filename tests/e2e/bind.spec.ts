// The bound book (GET /api/stories/{id}/book) against the fake engine: the Journal's link opens it in a new tab with
// its title page, contents and spreads; it prints to A4 and Letter. With RPGGEN_SCREENS=1, screenshots and the two
// PDFs go to tests/e2e/screens/.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";
import { writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");
const takeScreens = process.env.RPGGEN_SCREENS === "1";
const story = "silver-compass";

interface StoryPage {
  Number: number;
  Input: string;
  Narration: string;
}

// Other tests write pages into the same story: always count them from the API.
async function pages(request: APIRequestContext): Promise<StoryPage[]> {
  const response = await request.get(`/api/stories/${story}`);
  expect(response.ok()).toBeTruthy();
  return ((await response.json()) as { Pages: StoryPage[] }).Pages;
}

/** Pages in a PDF made by Chromium (each page object names its type). */
const pdfPages = (pdf: Buffer) => (pdf.toString("latin1").match(/\/Type\s*\/Page\b/g) ?? []).length;

async function openFromJournal(page: BrowserPage): Promise<BrowserPage> {
  await page.goto(`/#/${story}`);
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await page.getByRole("button", { name: "Journal" }).click();
  const link = page.getByRole("link", { name: "Bind this book" });
  await expect(link).toHaveAttribute("target", "_blank");
  const [bound] = await Promise.all([page.context().waitForEvent("page"), link.click()]);
  await bound.waitForLoadState();
  return bound;
}

test.describe("the bound book", () => {
  test("the Journal's link opens it in a new tab: title page, contents, a spread for every page, sheets, attribution", async ({
    page,
    request,
  }) => {
    const all = await pages(request);
    const bound = await openFromJournal(page);
    expect(new URL(bound.url()).pathname).toBe(`/api/stories/${story}/book`);
    await expect(bound).toHaveTitle("The Silver Compass");

    const title = bound.locator("#title");
    await expect(title.locator("h1")).toHaveText("The Silver Compass");
    await expect(title.locator(".company-line")).toHaveText("Being the adventures of Mira and Bram");
    await expect(title.locator(".begun")).toHaveText("Begun 8 December 2026");

    const contents = bound.locator("#contents");
    await expect(contents.locator("a[href^='#page-']")).toHaveCount(all.length);
    await expect(contents.locator("a[href='#page-3'] .entry-title")).toHaveText(all[3].Input);

    await expect(bound.locator("section.spread")).toHaveCount(all.length);
    await expect(bound.locator("#page-0 .action")).toContainText("Here begins");
    const last = all[all.length - 1];
    const spread = bound.locator(`#page-${last.Number}`);
    await expect(spread.locator(".action")).toHaveText(last.Input);
    await expect(spread.locator(".narration p").first()).toContainText(last.Narration.trim().slice(0, 40));
    await expect(bound.locator("#page-6 .marginalia")).toContainText("Bram, attacks");
    await expect(bound.locator("#page-3 .plate-caption")).toContainText("Plate III.");

    await expect(bound.locator("#company .sheet")).toHaveCount(2);
    await expect(bound.locator("#company .sheet").first().locator(".ability")).toHaveCount(6);
    await expect(bound.locator("#colophon")).toContainText("System Reference Document 5.2.1");
    await expect(bound.locator("#colophon")).toContainText("Creative Commons Attribution 4.0");

    // The contents link to their pages.
    await contents.locator("a[href='#page-3']").click();
    await expect(bound).toHaveURL(/#page-3$/);

    if (takeScreens) {
      await bound.evaluate(() => window.scrollTo(0, 0));
      await bound.screenshot({ path: path.join(screens, "bound-title.png") });
      await bound.locator("#page-6").scrollIntoViewIfNeeded();
      await bound.locator("#page-6").screenshot({ path: path.join(screens, "bound-spread.png") });
      await bound.locator("#company").screenshot({ path: path.join(screens, "bound-company.png") });
    }
  });

  test("prints without its toolbar, on A4 and on Letter, a sheet or more per page", async ({ page, request }) => {
    const all = await pages(request);
    await page.goto(`/api/stories/${story}/book`);
    await page.emulateMedia({ media: "print" });
    await expect(page.locator(".toolbar")).toBeHidden();
    if (takeScreens) await page.screenshot({ path: path.join(screens, "bound-print.png"), fullPage: true });

    for (const format of ["A4", "Letter"]) {
      const pdf = await page.pdf({ format, printBackground: true });
      if (takeScreens) writeFileSync(path.join(screens, `bound-${format.toLowerCase()}.pdf`), pdf);
      // Title, contents, one sheet or more per page of the story, the company, the colophon.
      expect(pdfPages(pdf)).toBeGreaterThanOrEqual(all.length + 4);
    }
  });

  test("its print button works under its content policy, and nothing on it is blocked", async ({ page }) => {
    const errors: string[] = [];
    page.on("console", (message) => {
      if (message.type() === "error") errors.push(message.text());
    });
    page.on("pageerror", (error) => errors.push(error.message));
    await page.addInitScript(() => {
      window.print = () => document.body.setAttribute("data-printed", "yes");
    });

    const response = await page.goto(`/api/stories/${story}/book`);
    expect(response?.headers()["content-security-policy"]).toContain("script-src 'sha256-");
    await page.getByRole("button", { name: "Print, or save as PDF" }).click();
    await expect(page.locator("body")).toHaveAttribute("data-printed", "yes");
    expect(errors).toEqual([]);

    const download = page.getByRole("link", { name: "Save as a folder (.zip)" });
    await expect(download).toHaveAttribute("href", `/api/stories/${story}/book.zip`);
    const zip = await page.request.get(`/api/stories/${story}/book.zip`);
    expect(zip.ok()).toBeTruthy();
    expect(zip.headers()["content-type"]).toBe("application/zip");
    expect((await zip.body()).subarray(0, 2).toString("latin1")).toBe("PK");
  });

  test("an unknown story has no book", async ({ request }) => {
    expect((await request.get("/api/stories/no-such-story/book")).status()).toBe(404);
    expect((await request.get("/api/stories/..%2Fsecrets/book")).status()).toBe(404);
  });
});
