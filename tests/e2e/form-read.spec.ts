// What a read of the new story's form and the map found (#582): what the player wrote comes back after a roll, Enter on a
// choice sends nothing, and the map's slip leads only where it can and stays beside its place.
import { expect, test } from "@playwright/test";
import type { Page } from "@playwright/test";
import { changeStory, fillWorld, hold, open, still, writeOwn } from "./helpers.js";

const title = (page: Page) => page.locator("form.wizard [name=title]");
const hero = (page: Page) => page.locator("form.wizard [name=name]").first();
const before = (page: Page) => page.getByRole("button", { name: "Bring back what was here before" });

test("a rolled world puts nothing the player wrote out for good: one press brings it back", async ({ page }) => {
  let rolls = 0;
  await page.route("**/api/creation/roll", async (route) => {
    const response = await route.fetch();
    const rolled = await response.json();
    rolled.World.Title = `Rolled ${++rolls}`;
    await route.fulfill({ response, json: rolled });
  });
  await open(page);
  await writeOwn(page);
  const roll = async () => {
    const next = rolls + 1;
    await page.getByRole("button", { name: "Surprise me" }).click();
    await expect(title(page)).toHaveValue(`Rolled ${next}`);
    await expect(page.getByRole("button", { name: "Surprise me" })).toBeEnabled();
  };
  await fillWorld(page);
  await hero(page).fill("Wren Ashby");
  await page.locator("form.wizard [name=start-hour]").selectOption("20");
  // Rolled twice: the first rolled world, not touched, does not stand in the way.
  await roll();
  await roll();
  await before(page).click();
  await expect(title(page)).toHaveValue("The Lantern Road");
  await expect(hero(page)).toHaveValue("Wren Ashby");
  await expect(page.locator("form.wizard [name=start-hour]")).toHaveValue("20");
  // Pressed by mistake: the rolled world is there too.
  await before(page).click();
  await expect(title(page)).toHaveValue(/^Rolled/);
  await expect(hero(page)).not.toHaveValue("Wren Ashby");
  // A rolled world that was changed, then rolled over: both it and the first words come back.
  await title(page).fill("The Rolled Road");
  await roll();
  await before(page).click();
  await expect(title(page)).toHaveValue("The Rolled Road");
  await before(page).click();
  await expect(title(page)).toHaveValue("The Lantern Road");
});

test("what a roll wrote over can still be brought back after a reload", async ({ page }) => {
  await open(page);
  await writeOwn(page);
  await fillWorld(page);
  await page.getByRole("button", { name: "Surprise me" }).focus();
  await page.keyboard.press("Enter");
  await expect(page.locator(".surprise-status")).toContainText("Here is a world");
  await expect(page.getByRole("button", { name: "Surprise me" })).toBeFocused(); // the keyboard keeps its place too
  await page.reload();
  await expect(page.locator("#right-page .page-content")).toBeVisible(); // opened: opening a story closes the panel
  await still(page);
  await writeOwn(page);
  await expect(title(page)).not.toHaveValue("The Lantern Road");
  await before(page).click();
  await expect(title(page)).toHaveValue("The Lantern Road");
});

test("heroes written for a tale are kept while its own are ticked", async ({ page }) => {
  await open(page);
  const choose = async () => {
    await page.click("#new-story");
    await page.locator('[data-to="ready-made"]').click();
    await page.getByRole("button", { name: /^Begin this tale/ }).first().click();
  };
  await choose();
  await page.getByLabel("Heroes of my own").check();
  const name = page.locator("form.tale-heroes [name=name]").first();
  await name.fill("Wren Ashby");
  await page.locator("form.tale-heroes input[value=ready]").check();
  await page.getByRole("button", { name: "Back to Adventures" }).click();
  await page.getByRole("button", { name: /^Begin this tale/ }).first().click();
  await expect(page.locator("form.tale-heroes input[value=ready]")).toBeChecked();
  await page.getByLabel("Heroes of my own").check();
  await expect(name).toHaveValue("Wren Ashby");
});

test("a world whose opening fails comes back, though an empty form was opened meanwhile", async ({ page }) => {
  await open(page);
  await writeOwn(page);
  await page.getByRole("button", { name: "Surprise me" }).click();
  await expect(page.getByRole("button", { name: "Surprise me" })).toBeEnabled();
  await title(page).fill("The Lantern Road");
  let fail = () => {};
  const failed = new Promise<void>((resolve) => (fail = resolve));
  let asked = 0;
  await page.route("**/api/stories", async (route) => {
    if (route.request().method() !== "POST") return route.fallback();
    asked++;
    await failed;
    await route.abort();
  });
  await page.locator("form.wizard button[type=submit]").click();
  await expect.poll(() => asked).toBe(1);
  await writeOwn(page);
  await expect(title(page)).toHaveValue("");
  fail();
  await expect(title(page)).toHaveValue("The Lantern Road");
});

test("a roll over an empty form leaves nothing to bring back", async ({ page }) => {
  await open(page);
  await writeOwn(page);
  await page.getByRole("button", { name: "Surprise me" }).click();
  await expect(page.locator(".surprise-status")).toContainText("Here is a world");
  await expect(before(page)).toBeHidden();
});

test("Enter on a choice in the form does not begin the tale", async ({ page }) => {
  await open(page);
  await writeOwn(page);
  const sent: string[] = [];
  page.on("request", (request) => request.method() === "POST" && sent.push(request.url()));
  for (const choice of ["input[type=radio]", "input[type=checkbox]"]) {
    await page.locator(`.character-card ${choice}`).first().focus();
    await page.keyboard.press("Enter");
  }
  await page.waitForTimeout(500);
  await expect(page.locator("form.wizard .wizard-errors").first()).toBeHidden();
  expect(sent).toEqual([]);
});

test("the keyboard keeps its place when an answer fails", async ({ page }) => {
  await open(page);
  await writeOwn(page);
  await page.route("**/api/creation/brief/answer", (route) => route.abort());
  await page.getByRole("button", { name: "Talk it over" }).click();
  await page.locator(".talk textarea").fill("a cold coast");
  await page.locator(".talk textarea").press("Enter");
  await expect(page.locator(".talk-status")).toContainText("Try again");
  await expect(page.locator(".talk textarea")).toBeFocused();
});

test("the talk's world can be undone too, and its brief takes no keyboard from a field", async ({ page }) => {
  await open(page);
  await writeOwn(page);
  await fillWorld(page);
  const answers = await hold(page, "**/api/creation/brief/answer");
  await page.getByRole("button", { name: "Talk it over" }).click();
  await page.locator(".talk textarea").fill("a cold coast");
  await page.getByRole("button", { name: "That is enough" }).click();
  await expect.poll(() => answers.asked).toBe(1);
  await title(page).focus(); // the reader writes on meanwhile
  answers.release();
  await expect(page.locator(".talk-brief")).toBeVisible();
  await expect(title(page)).toBeFocused();
  await page.getByRole("button", { name: "Roll a world from this" }).click();
  await expect(title(page)).not.toHaveValue("The Lantern Road");
  await before(page).click();
  await expect(title(page)).toHaveValue("The Lantern Road");
});

test("the keyboard keeps its place when a tale's heroes are refused", async ({ page }) => {
  await open(page);
  await page.click("#new-story");
  await page.locator('[data-to="ready-made"]').click();
  await page.getByRole("button", { name: /^Begin this tale/ }).first().click();
  await page.getByLabel("Heroes of my own").check();
  const begin = page.locator("form.tale-heroes button[type=submit]");
  await begin.focus();
  await page.keyboard.press("Enter");
  await expect(page.locator("form.tale-heroes .wizard-errors")).toContainText("name is empty");
  await expect(begin).toBeFocused();
});

test("a way to a place that is not drawn is told in words, not as a button that does nothing", async ({ page }) => {
  await changeStory(page, (view) => delete view.Map.Places.find((place: { Here: boolean }) => place.Here).At);
  await open(page);
  await page.getByRole("button", { name: "Map", exact: true }).click();
  await page.locator(".map-spot").click();
  await expect(page.locator(".map-ways li")).toContainText("Old Ferry Landing");
  await expect(page.locator(".map-ways button")).toHaveCount(0);
});

test("the map's slip stays beside its place when the window's size changes", async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await open(page);
  await page.getByRole("button", { name: "Map", exact: true }).click();
  await page.locator(".map-spot:not(.here)").click();
  const over = () =>
    page.evaluate(() => {
      const [slip, name] = [".map-slip", ".map-spot.open .map-label"].map((at) => document.querySelector(at)!.getBoundingClientRect());
      return slip!.left < name!.right && name!.left < slip!.right && slip!.top < name!.bottom && name!.top < slip!.bottom;
    });
  await expect.poll(over).toBe(false);
  await page.setViewportSize({ width: 1000, height: 760 });
  await page.waitForTimeout(500);
  await expect.poll(over).toBe(false);
});
