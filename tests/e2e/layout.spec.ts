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
