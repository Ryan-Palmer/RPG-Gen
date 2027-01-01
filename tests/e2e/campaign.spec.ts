// A story from a campaign file (#515, docs/design/campaign-file.md): its card names it and its land; the book opens on its page 0.
import { expect, test } from "@playwright/test";
import { asTheyAre, open, settledOn, shot, still, tamsin, viewOf } from "./helpers.js";

test("our campaign begins from its card, which tells nothing of the plot", async ({ page, request }) => {
  await open(page);
  await page.getByRole("button", { name: "New story" }).click();
  await page.locator('[data-to="ready-made"]').click();
  const card = page.locator(".tale", { has: page.locator('[data-tale="campaign-the-quiet-part"]') });
  await expect(card.locator(".tale-title")).toHaveText("The Quiet Part");
  await expect(card.locator(".tale-genre")).toHaveText("A wet grey hill of slate, a cartway, and a town where everybody sings.");
  await expect(card.locator(".tale-party")).toHaveText(/^with Ottoline \(\w+\) and Linnet \(\w+\)$/);
  await shot(page, "campaign-card", 600);

  await card.getByRole("button").click();
  await asTheyAre(page);
  await expect(page.locator("#right-page .live")).toBeVisible();
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await settledOn(page, 0);

  const id = new URL(page.url()).hash.split("/")[1];
  const view = await viewOf<{ Header: { Difficulty?: string }; Party: { Name: string }[]; Map: { Places: { Name: string }[] } }>(request, id);
  expect(view.Header.Difficulty).toBe("Normal"); // as the page offers it (#594)
  expect(view.Party.map((hero) => hero.Name)).toEqual(["Ottoline", "Linnet"]);
  // Only the start and what is next door to it: the places farther off are in the story, and not on the map.
  expect(view.Map.Places.map((place) => place.Name).sort()).toEqual(["Bess's Incline", "Four Hundred Hall", "Railfoot", "The Splitting Sheds"]);
});

test("the campaign begins with the player's own heroes, from the library or made in the form (#577)", async ({ page, request }) => {
  await page.route("**/api/characters", (route) =>
    route.fulfill({ json: { Characters: [{ Id: "tamsin-reed", ...tamsin, ClassName: "Fighter", Problems: [] }], Unread: [] } }),
  );
  const choose = async () => {
    await page.getByRole("button", { name: "New story" }).click();
  await page.locator('[data-to="ready-made"]').click();
    await page.locator('[data-tale="campaign-the-quiet-part"]').click();
  };
  const form = page.locator("form.tale-heroes");
  const names = form.locator(".character-card [name=name]");
  await open(page);
  await choose();
  await expect(form.getByRole("radio", { name: /^Ottoline .* and Linnet / })).toBeChecked();
  await expect(names).toBeHidden();
  // How hard, in the words of the new-story form (#594); kept over a reload with no hero of the player's own.
  const difficulty = form.locator("[name=difficulty]");
  await expect(difficulty).toHaveValue("Normal");
  await expect(difficulty.locator("option")).toHaveCount(3);
  await shot(page, "heroes-ready", 600);
  await difficulty.selectOption("Gentle");
  await page.reload();
  await still(page);
  await choose();
  await expect(difficulty).toHaveValue("Gentle");
  await expect(form.getByRole("radio", { name: /^Ottoline .* and Linnet / })).toBeChecked();

  await form.getByRole("radio", { name: "Heroes of my own" }).check();
  await form.getByRole("button", { name: "Bring one from the library" }).click();
  await form.getByRole("button", { name: "Tamsin Reed, Fighter" }).click();
  await expect(names).toHaveValue("Tamsin Reed");
  await shot(page, "heroes-own");
  await page.setViewportSize({ width: 390, height: 844 });
  await shot(page, "heroes-own-phone", 300);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
  await page.setViewportSize({ width: 1440, height: 900 });

  // Kept over a reload, for this tale and no other.
  await page.reload();
  await still(page);
  await choose();
  await expect(names).toHaveValue("Tamsin Reed");
  await expect(difficulty).toHaveValue("Gentle");

  // A name that the tale has already is refused beside the form, and the reason tells no more than that.
  await names.fill("The Splitting Sheds");
  await form.getByRole("button", { name: "Begin this tale" }).click();
  await expect(form.locator(".wizard-errors li")).toHaveText(["another name for The Splitting Sheds: this tale has one too like it already"]);
  await shot(page, "heroes-refused");
  await names.fill("Tamsin Reed");
  await form.getByRole("button", { name: "Begin this tale" }).click();
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await expect(page).toHaveURL(/the-quiet-part(-\d+)?\/0$/);
  await settledOn(page, 0);
  const view = await viewOf<{ Header: { Difficulty?: string }; Party: { Name: string }[]; Map: { Places: unknown[] } }>(request, new URL(page.url()).hash.split("/")[1]);
  expect(view.Party.map((hero) => hero.Name)).toEqual(["Tamsin Reed"]);
  expect(view.Header.Difficulty).toBe("Gentle");
  expect(view.Map.Places).toHaveLength(4);

  // The tale has begun: its heroes are not brought to the next one.
  await choose();
  await expect(form.getByRole("radio", { name: /^Ottoline .* and Linnet / })).toBeChecked();
  await expect(difficulty).toHaveValue("Normal");
});

test("what is chosen for one tale stays when another tale's form is opened (#582)", async ({ page }) => {
  const form = page.locator("form.tale-heroes");
  const difficulty = form.locator("[name=difficulty]");
  const choose = async (tale: string) => {
    await page.getByRole("button", { name: "New story" }).click();
  await page.locator('[data-to="ready-made"]').click();
    await page.locator(tale).first().click();
    await expect(form).toBeVisible();
  };
  const ours = '[data-tale="campaign-the-quiet-part"]';
  const another = '[data-tale]:not([data-tale=""]):not([data-tale="campaign-the-quiet-part"])';
  await open(page);
  await choose(ours);
  await difficulty.selectOption("Gentle");
  await choose(another);
  await expect(difficulty).toHaveValue("Normal");
  await difficulty.selectOption("Hard");
  await choose(ours);
  await expect(difficulty).toHaveValue("Gentle");
  await page.reload();
  await still(page);
  await choose(another);
  await expect(difficulty).toHaveValue("Hard");
});
