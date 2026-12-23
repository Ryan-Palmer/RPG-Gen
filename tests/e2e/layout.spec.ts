// Where things sit on the desk (#342), against the fake engine: faults found by walking the page as a new player.
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";

const phone = { width: 390, height: 844 };

async function open(page: BrowserPage, address = "/#/silver-compass") {
  await page.goto(address);
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
}

const box = async (page: BrowserPage, part: string) => (await page.locator(part).boundingBox())!;

test("the leather cover lies evenly behind the open book, and pushes nothing down on a phone", async ({ page }) => {
  await open(page);
  const [cover, spread] = [await box(page, ".book > .cover"), await box(page, "#spread")];
  const middle = (part: { x: number; width: number }) => part.x + part.width / 2;
  expect(Math.abs(middle(cover) - middle(spread))).toBeLessThan(2);
  expect(cover.height - spread.height).toBeLessThan(40);

  await page.setViewportSize(phone);
  const [ribbons, plate] = [await box(page, ".ribbons"), await box(page, "#left-page")];
  expect(plate.y - (ribbons.y + ribbons.height)).toBeLessThan(20);
});

test("on a phone the recap is above the book and the DM's answer below it, each with its own close button", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page);
  const inside = async (card: string, part: string) => {
    const [outer, inner] = [await box(page, card), await box(page, part)];
    expect(inner.x).toBeGreaterThan(outer.x);
    expect(inner.y).toBeGreaterThan(outer.y);
    expect(inner.x + inner.width).toBeLessThan(outer.x + outer.width);
    expect(inner.y + inner.height).toBeLessThan(outer.y + outer.height);
    return outer;
  };
  const recap = await inside("#previously", ".previously-close");
  expect(recap.y + recap.height).toBeLessThan((await box(page, "#book")).y);

  await page.locator("#input").fill("/ask Is Old Tam lying?");
  await page.locator("#input").press("Enter");
  const answer = await inside("#table-talk", ".table-talk-close");
  const book = await box(page, "#book");
  expect(answer.y).toBeGreaterThan(book.y + book.height - 1);
  expect(answer.width).toBeGreaterThan(300);
});

test("on a phone the turn buttons rest at the book's foot, off the quill, and an open panel lies over them", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page, "/#/silver-compass/5");
  // In reach at the lower corners while the page is read...
  for (const corner of ["#previous", "#next"]) expect((await box(page, corner)).y).toBeGreaterThan(phone.height - 80);
  // ...and at its foot no further than the book.
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  const quill = await box(page, "#turn");
  for (const corner of ["#previous", "#next"]) {
    const button = await box(page, corner);
    expect(button.y + button.height).toBeLessThan(quill.y);
  }
  await page.evaluate(() => window.scrollTo(0, 0));
  const { x, y, width, height } = await box(page, "#next");
  await page.getByRole("button", { name: "Party" }).click();
  // Polled: the panel slides in.
  const above = () => page.evaluate(([x, y]) => document.elementFromPoint(x!, y!)?.closest("#panel, #next")?.id, [x + width / 2, y + height / 2]);
  await expect.poll(above).toBe("panel");
});

test("the book keeps its size as the quill's buttons come and go, and on a phone the quill is as wide as the card", async ({ page }) => {
  await open(page);
  await expect(page.locator("#undo")).toBeVisible();
  const latest = await box(page, "#spread");
  await page.goto("/#/silver-compass/3");
  await expect(page.locator("#latest")).toBeVisible();
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  expect((await box(page, "#spread")).height).toBeCloseTo(latest.height, 0);

  await page.setViewportSize(phone);
  expect((await box(page, "#input")).width).toBeGreaterThan(300);
});
