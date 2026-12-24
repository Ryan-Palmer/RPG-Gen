// The DM screen (#212, docs/design/dm-screen.md), against the fake engine: every page from the log (events in plain
// words, dice, rejections, repairs, refused orders), a watched turn's calls live with the ruling question's odds in
// both orders and their trace links, and the DM's notebook fetched only when the reader asks for the spoilers.
import { expect, test } from "@playwright/test";
import type { APIRequestContext } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screens = path.join(path.dirname(fileURLToPath(import.meta.url)), "screens");
const takeScreens = process.env.RPGGEN_SCREENS === "1";

async function fork(request: APIRequestContext, page: number): Promise<string> {
  const response = await request.post("/api/stories/silver-compass/fork", { data: { Page: page } });
  expect(response.status()).toBe(201);
  return ((await response.json()) as { Id: string }).Id;
}

test("the DM screen shows each page from the log, a watched turn live, and the notebook only when asked", async ({
  page,
  request,
}) => {
  // The whole canned story, in a telling of its own.
  const id = await fork(request, 8);
  const notebookAsked: string[] = [];
  page.on("request", (sent) => {
    if (sent.url().includes("/screen/notebook")) notebookAsked.push(sent.url());
  });

  await page.goto(`/#/${id}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "8");
  await page.getByRole("button", { name: "DM Screen" }).click();
  const panel = page.locator("#panel");
  await expect(panel).toHaveAttribute("data-panel", "screen");
  await expect(panel.locator(".panel-title")).toHaveText("DM Screen");

  // Every page, newest first; the latest unfolded.
  const cards = panel.locator(".screen-page");
  await expect(cards).toHaveCount(9);
  await expect(cards.first()).toHaveAttribute("data-number", "8");
  await expect(cards.first()).toHaveAttribute("open", "");
  await expect(cards.last().locator(".screen-events li").first()).toHaveText(
    "the story begins: The Silver Compass (low fantasy on a cold northern coast), at Cliff Foot",
  );

  // A repaired page keeps its first attempt; a refused order its reason; a rejection its reasons.
  const repaired = cards.filter({ has: page.locator(".screen-repaired") }).first();
  await repaired.locator("> summary").click();
  await expect(repaired.locator(".screen-repaired")).toBeVisible();
  // The raw orders are folded away; unfolded, they stay so as the screen is drawn again (below).
  const raw = repaired.locator(".screen-raw").first();
  await expect(raw.locator(".screen-ops")).toBeHidden();
  await raw.locator("summary").click();
  await expect(raw.locator(".screen-ops")).toBeVisible();
  await expect(repaired.locator(".screen-counts")).toContainText("repaired");
  const refused = cards.filter({ has: page.locator(".screen-refused") }).first();
  await refused.locator("> summary").click();
  await expect(refused.locator(".screen-refused li").first()).toContainText(": ");
  // The canned pages were written before calls were recorded: they say so.
  await expect(cards.first().locator(".screen-none").first()).toHaveText("No calls recorded for this page.");

  // A turn while the screen is open: its calls arrive as they happen, then the page is read back from the log.
  // At a quick pace the live part is gone before a second look at it, so the page itself notes the moment.
  await panel.evaluate((element) => {
    new MutationObserver(() => {
      const live = element.querySelector(".screen-live");
      if (live?.querySelector(".screen-call")) document.documentElement.dataset.live = live.querySelector("h3")?.textContent ?? "";
    }).observe(element, { subtree: true, childList: true });
  });
  await page.locator("#input").fill("We look along the shore for the compass.");
  await page.locator("#input").press("Enter");
  const live = panel.locator(".screen-live");
  await expect(page.locator("html")).toHaveAttribute("data-live", "Page 9: being written");
  await expect(cards.first()).toHaveAttribute("data-number", "9");
  await expect(live).toHaveCount(0);

  const latest = cards.first();
  const rulings = latest.locator('.screen-call[data-stage="rulingcheck"]');
  await expect(rulings).toHaveCount(2);
  // FakeEngine.rulingOdds: the same question in both option orders, side by side.
  await expect(rulings.nth(0).locator(".screen-odds")).toHaveText("YES 0.08, NO 0.92");
  await expect(rulings.nth(1).locator(".screen-odds")).toHaveText("NO 0.88, YES 0.12");
  await expect(rulings.nth(1).locator(".screen-question")).toHaveText("Does the climb drink the potion? Answer NO or YES.");
  await expect(latest.locator('.screen-call[data-stage="narrate"]')).toHaveCount(1);
  await expect(rulings.nth(0).locator(".screen-trace")).toHaveAttribute(
    "href",
    /^http:\/\/127\.0\.0\.1:18888\/traces\/detail\/[0-9a-f]{32}\?spanId=[0-9a-f]{16}$/,
  );

  await expect(raw.locator(".screen-ops")).toBeVisible();

  // The notebook is a spoiler: not on the screen, not even fetched, until the reader asks.
  await expect(panel.locator(".screen-notebook")).toHaveCount(0);
  expect(notebookAsked).toEqual([]);
  const toggle = panel.locator(".screen-spoilers");
  await expect(toggle).toHaveAttribute("aria-pressed", "false");
  // The plot step runs last, behind the picture and the reading: wait until it has written page 9's notebook.
  await expect
    .poll(async () => {
      const response = await request.get(`/api/stories/${id}/screen/notebook`);
      return ((await response.json()) as { Number: number }[]).some((line) => line.Number === 9);
    })
    .toBe(true);
  notebookAsked.length = 0;
  await toggle.click();
  await expect(toggle).toHaveAttribute("aria-pressed", "true");
  await expect(latest.locator(".screen-notebook")).toContainText("The fake engine's secret: the lighthouse keeper sold the lamp oil.");
  expect(notebookAsked.length).toBeGreaterThan(0);
  if (takeScreens) {
    await panel.evaluate((element) => Promise.all(element.getAnimations().map((animation) => animation.finished)));
    await page.screenshot({ path: path.join(screens, "dm-screen.png") });
    await latest.locator(".screen-notebook").scrollIntoViewIfNeeded();
    await page.screenshot({ path: path.join(screens, "dm-screen-notebook.png") });
  }

  // Hidden again on asking.
  await toggle.click();
  await expect(panel.locator(".screen-notebook")).toHaveCount(0);

  // Read-only: the screen never changed the story.
  const after = await request.get(`/api/stories/${id}`);
  expect(((await after.json()) as { Pages: unknown[] }).Pages).toHaveLength(10);
});

test("the story arc is behind the spoiler toggle, and never reaches the browser before it is opened", async ({
  page,
  request,
}) => {
  const id = await fork(request, 8);
  const mark = "Fake arc:";
  // Every reply the page gets from the app, the turn's event stream included.
  const replies: Promise<string>[] = [];
  const arcAsked: string[] = [];
  page.on("request", (sent) => {
    if (sent.url().includes("/screen/arc")) arcAsked.push(sent.url());
  });
  page.on("response", (response) => {
    if (response.url().includes("/api/") && !response.url().includes("/api/voice")) replies.push(response.text());
  });

  await page.goto(`/#/${id}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "8");
  await page.getByRole("button", { name: "DM Screen" }).click();
  const panel = page.locator("#panel");
  await expect(panel.locator(".screen-page")).toHaveCount(9);

  // FakeEngine.arcStarts: the turn that says "prophecy" drafts the fake arc.
  const turn = page.waitForResponse((response) => response.url().includes("/turns"));
  await page.locator("#input").fill("We ask about the prophecy.");
  await page.locator("#input").press("Enter");
  await (await turn).finished();
  await expect(panel.locator(".screen-page").first()).toHaveAttribute("data-number", "9");
  await expect(panel.locator(".screen-page").first().locator(".screen-events")).toContainText("the DM's arc changes");

  // Closed: not asked for, in no reply, nowhere in the page.
  const before = await Promise.all(replies);
  expect(before.some((reply) => reply.includes("PageShown"))).toBe(true);
  expect(before.filter((reply) => reply.includes(mark))).toEqual([]);
  expect(await page.content()).not.toContain(mark);
  expect(arcAsked).toEqual([]);

  const toggle = panel.locator(".screen-spoilers");
  await toggle.click();
  const arc = panel.locator(".screen-arc");
  await expect(arc.locator(".arc-ending")).toHaveText(`Ending question: ${mark} will the light burn again?`);
  await expect(arc.locator(".arc-now")).toContainText("Act 1 of 2.");
  await expect(arc.locator(".arc-now")).toContainText("the receipt turns up.");
  await expect(arc.locator(".arc-now")).toContainText("a safe place");
  await expect(arc.locator(".arc-act")).toHaveCount(2);
  await expect(arc.locator('.arc-act[data-act="1"]')).toHaveAttribute("data-state", "in play");
  await expect(arc.locator('.arc-act[data-act="2"] h4')).toContainText("a sketch");
  const beats = arc.locator('.arc-act[data-act="1"] .arc-beat');
  await expect(beats).toHaveCount(4);
  await expect(beats.nth(0)).toHaveAttribute("data-state", "reached");
  await expect(beats.nth(0).locator(".arc-state")).toHaveText("reached, page 9");
  await expect(beats.nth(1)).toHaveAttribute("data-state", "open");
  await expect(beats.nth(1).locator(".arc-state")).toContainText("now");
  await expect(beats.nth(2)).toHaveAttribute("data-state", "not reached");
  await expect(beats.nth(3).locator(".arc-state")).toContainText("turning point");
  const cast = arc.locator(".arc-cast");
  await expect(cast).toHaveCount(2);
  await expect(cast.nth(0)).toContainText("Old Keeper");
  await expect(cast.nth(0).locator("strong")).toHaveText(`${mark} Old Keeper`);
  await expect(cast.nth(0)).toContainText("Old Keeper's part in it.");
  await expect(cast.nth(0)).toContainText("to be paid and left alone.");
  await expect(cast.nth(1)).toContainText("in the world from page 9");
  expect(arcAsked.length).toBeGreaterThan(0);
  // The same search finds the mark in a raw reply once asked, so the check above could have failed.
  expect((await Promise.all(replies)).some((reply) => reply.includes(mark))).toBe(true);
  if (takeScreens) {
    await panel.evaluate((element) => Promise.all(element.getAnimations().map((animation) => animation.finished)));
    for (const colorScheme of ["light", "dark"] as const) {
      await page.emulateMedia({ colorScheme });
      await arc.locator(".arc-throughline").scrollIntoViewIfNeeded();
      await page.screenshot({ path: path.join(screens, `dm-screen-arc-${colorScheme}.png`) });
      await cast.last().scrollIntoViewIfNeeded();
      await page.screenshot({ path: path.join(screens, `dm-screen-arc-cast-${colorScheme}.png`) });
    }
  }

  // Hidden again on asking.
  await toggle.click();
  await expect(arc).toHaveCount(0);
  expect(await page.content()).not.toContain(mark);
});

test("the players' story view carries no DM screen", async ({ request }) => {
  const response = await request.get("/api/stories/silver-compass");
  const text = await response.text();
  expect(text).not.toContain("\"Calls\"");
  expect(text).not.toContain("rulingcheck");
});
