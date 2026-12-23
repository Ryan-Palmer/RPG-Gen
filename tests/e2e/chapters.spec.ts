// Chapters (#39), against the fake engine. Code decides the breaks from the log: the canned story's opening begins
// chapter I at Cliff Foot, and the page after the quest is done (page 7) begins chapter II. A chapter's first page
// shows its number and title, a vine and an illuminated initial; the Journal has a contents page; the bound book's
// contents lists each chapter. A new story with the canned fight shows a chapter after the fight is won. In a new story
// the fake engine titles each chapter as the model would (#113: the same titles every time, in order), kept on the page
// log; the canned story's stored pages carry none, so its chapters keep their code-made names.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");
const takeScreens = process.env.RPGGEN_SCREENS === "1";
const story = "silver-compass";

interface Chapter {
  Number: number;
  Title: string;
  First: number;
  Last: number;
}

interface View {
  Pages: { Number: number }[];
  Chapters: Chapter[];
  Map: { Places: { Name: string }[] };
  Quests: { Title: string }[];
}

async function shot(page: BrowserPage, name: string) {
  if (takeScreens) await page.waitForTimeout(800); // let a panel finish fading in
  if (takeScreens) await page.screenshot({ path: path.join(screens, `${name}.png`) });
}

// Other tests write pages into the same story: read its chapters from the API.
async function view(request: APIRequestContext, id = story): Promise<View> {
  const response = await request.get(`/api/stories/${id}`);
  expect(response.ok()).toBeTruthy();
  return (await response.json()) as View;
}

const right = (page: BrowserPage) => page.locator("#right-page");
// The fake engine's chapter titles (FakeEngine.chapterTitles), taken in order.
const modelTitles = ["The Gathering Dusk", "A Shadow on the Shore"];
const romans = ["I", "II", "III", "IV", "V", "VI", "VII", "VIII"];

async function openAt(page: BrowserPage, id: string, number: number) {
  await page.goto(`/#/${id}/${number}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", String(number));
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
}

test.describe("chapters", () => {
  test("the canned story: chapter I at the opening, chapter II after the quest, each titled from what the players saw", async ({
    request,
  }) => {
    const canned = await view(request);
    expect(canned.Chapters.slice(0, 2).map((chapter) => [chapter.Number, chapter.First, chapter.Title])).toEqual([
      [1, 0, "Cliff Foot"],
      [2, 7, "After the Vanishing Catch"],
    ]);
    // Every page is in exactly one chapter, in order.
    expect(canned.Chapters[0].First).toBe(0);
    canned.Chapters.slice(1).forEach((chapter, index) => expect(chapter.First).toBe(canned.Chapters[index].Last + 1));
    expect(canned.Chapters.at(-1)!.Last).toBe(canned.Pages.at(-1)!.Number);
    // Players only: every title names a place they have seen or a quest of theirs.
    const known = [...canned.Map.Places.map((place) => place.Name), ...canned.Quests.map((quest) => quest.Title.replace(/^The /, "the "))];
    for (const chapter of canned.Chapters) expect(known.some((name) => chapter.Title.includes(name))).toBeTruthy();
  });

  test("a chapter's first page: its number and title, a vine and an illuminated initial; other pages have none", async ({ page }) => {
    await openAt(page, story, 7);
    const head = right(page).locator(".chapter-head");
    await expect(head).toHaveAttribute("role", "heading");
    await expect(head.locator(".chapter-number")).toHaveText("Chapter II");
    await expect(head.locator(".chapter-name")).toHaveText("After the Vanishing Catch");
    await expect(right(page).locator(".text-page")).toHaveClass(/chapter-start/);
    await expect(right(page).locator("svg.vine")).toHaveCount(1);
    // The illuminated initial: gold leaf (a gradient) behind a double rule, larger than an ordinary page's drop cap.
    const initial = await right(page)
      .locator(".narration p")
      .first()
      .evaluate((paragraph) => {
        const style = getComputedStyle(paragraph, "::first-letter");
        return { image: style.backgroundImage, border: style.borderTopStyle, size: parseFloat(style.fontSize) };
      });
    expect(initial.image).toContain("gradient");
    expect(initial.border).toBe("double");
    await shot(page, "chapter-start");

    await openAt(page, story, 3);
    await expect(right(page).locator(".chapter-head")).toHaveCount(0);
    await expect(right(page).locator("svg.vine")).toHaveCount(0);
    await expect(right(page).locator(".text-page")).not.toHaveClass(/chapter-start/);
    const ordinary = await right(page)
      .locator(".narration p")
      .first()
      .evaluate((paragraph) => parseFloat(getComputedStyle(paragraph, "::first-letter").fontSize));
    expect(initial.size).toBeGreaterThan(ordinary);

    // The opening: "Here begins" the tale, then chapter I.
    await openAt(page, story, 0);
    await expect(right(page).locator(".action.opening + .chapter-head .chapter-name")).toHaveText("Cliff Foot");
  });

  test("the Journal's contents page lists the chapters, marks the one being read, and opens a chapter at its first page", async ({
    page,
    request,
  }) => {
    const chapters = (await view(request)).Chapters;
    await openAt(page, story, 3);
    await page.getByRole("button", { name: "Journal" }).click();
    const contents = page.getByRole("navigation", { name: "Contents" });
    await expect(contents.locator(".contents-number")).toHaveText(chapters.map((chapter) => `Chapter ${romans[chapter.Number - 1]}`));
    await expect(contents.locator(".contents-name")).toHaveText(chapters.map((chapter) => chapter.Title));
    await expect(contents.locator(".contents-chapter.current .contents-name")).toHaveText("Cliff Foot");
    await expect(contents.locator(".contents-pages").first()).toHaveText("the opening to page 6");
    // Chapter heads among the Journal's entries, before each chapter's first page.
    await expect(page.locator(".journal .journal-chapter .journal-chapter-name")).toHaveText(chapters.map((chapter) => chapter.Title));
    await expect(page.locator(".journal .journal-chapter + .entry .entry-button").nth(1)).toHaveAttribute("data-page", "7");
    await shot(page, "chapter-contents");

    await contents.getByRole("button", { name: /After the Vanishing Catch/ }).click();
    await expect(page.locator("#book")).toHaveAttribute("data-page", "7");
    await expect(right(page).locator(".chapter-name")).toHaveText("After the Vanishing Catch");
  });

  test("the bound book's contents lists each chapter before its pages, and links to its head", async ({ page, request }) => {
    const canned = await view(request);
    await page.goto(`/api/stories/${story}/book`);
    const contents = page.locator("#contents");
    await expect(contents.locator("a[href^='#chapter-'] .entry-title")).toHaveText(canned.Chapters.map((chapter) => chapter.Title));
    await expect(contents.locator("li.contents-chapter + li a[href='#page-7']")).toHaveCount(1);
    const head = page.locator("section.chapter-start #chapter-2");
    await expect(head.locator(".chapter-name")).toHaveText("After the Vanishing Catch");
    await expect(page.locator("section.chapter-start")).toHaveCount(canned.Chapters.length);
    await expect(page.locator("#page-7 svg.vine")).toHaveCount(1);
    await contents.locator("a[href='#chapter-2']").click();
    await expect(page).toHaveURL(/#chapter-2$/);
  });

  test("a new story: chapters are titled as the model would (#113); once the fight with the wolves is won, the next page begins one", async ({ page, request }) => {
    test.setTimeout(120_000);
    const response = await request.post("/api/stories", { data: { Tale: "canned" } });
    expect(response.ok()).toBeTruthy();
    await response.body();
    const id = response.headers()["x-story-id"]!;
    await openAt(page, id, 0);
    // The opening begins chapter I, titled by the (fake) model, not named for the place.
    await expect(right(page).locator(".action.opening + .chapter-head .chapter-name")).toHaveText(modelTitles[0]);

    const turn = async (words: string, number: number) => {
      await expect(page.locator("#input")).toBeEnabled({ timeout: 30_000 });
      await page.locator("#input").fill(words);
      await page.locator("#input").press("Enter");
      await expect(right(page).locator(".live")).toHaveCount(0, { timeout: 30_000 });
      await expect(page.locator("#book")).toHaveAttribute("data-page", String(number));
    };

    // Pages 1-3 follow the canned story (page 1 reaches the Old Ferry Landing: too soon for a chapter).
    await turn("We walk along the shore to the old ferry landing.", 1);
    await turn("Mira asks Old Tam if anything has been troubling him.", 2);
    await turn("We look around the landing.", 3);
    // Pages 4-6: the fight's three rounds (no chapter while it runs).
    await turn("Wolves come out of the dusk: Mira draws her sword", 4);
    await turn("Mira strikes the grey wolf again", 5);
    await turn("Mira finishes the scarred wolf", 6);
    expect((await view(request, id)).Chapters.map((chapter) => chapter.Title)).toEqual([modelTitles[0]]);

    await turn("We catch our breath and bind our wounds.", 7);
    const chapters = (await view(request, id)).Chapters;
    expect(chapters.map((chapter) => [chapter.First, chapter.Title])).toEqual([
      [0, modelTitles[0]],
      [7, modelTitles[1]],
    ]);
    await expect(right(page).locator(".chapter-number")).toHaveText("Chapter II");
    await expect(right(page).locator(".chapter-name")).toHaveText(modelTitles[1]);
    // Kept on the page log: reopening the story reads the same titles, and the Journal's contents lists them.
    await page.reload();
    await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
    await page.getByRole("button", { name: "Journal" }).click();
    await expect(page.getByRole("navigation", { name: "Contents" }).locator(".contents-name")).toHaveText([modelTitles[0], modelTitles[1]]);
    await shot(page, "chapter-after-fight");
  });
});
