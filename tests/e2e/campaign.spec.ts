// A story from a campaign file (#515, docs/design/campaign-file.md): its card names it and its land; the book opens on its page 0.
import { expect, test } from "@playwright/test";
import { open, settledOn, shot, viewOf } from "./helpers.js";

test("our campaign begins from its card, which tells nothing of the plot", async ({ page, request }) => {
  await open(page);
  await page.getByRole("button", { name: "New story" }).click();
  const card = page.locator(".tale", { has: page.locator('[data-tale="campaign-the-quiet-part"]') });
  await expect(card.locator(".tale-title")).toHaveText("The Quiet Part");
  await expect(card.locator(".tale-genre")).toHaveText("A wet grey hill of slate, a cartway, and a town where everybody sings.");
  await expect(card.locator(".tale-party")).toHaveText("with Ottoline and Linnet");
  await shot(page, "campaign-card", 600);

  page.once("dialog", (dialog) => void dialog.accept());
  await card.getByRole("button").click();
  await expect(page.locator("#right-page .live")).toBeVisible();
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await settledOn(page, 0);

  const id = new URL(page.url()).hash.split("/")[1];
  const view = await viewOf<{ Party: { Name: string }[]; Map: { Places: { Name: string }[] } }>(request, id);
  expect(view.Party.map((hero) => hero.Name)).toEqual(["Ottoline", "Linnet"]);
  // Only the start and what is next door to it: the places farther off are in the story, and not on the map.
  expect(view.Map.Places.map((place) => place.Name).sort()).toEqual(["Bess's Incline", "Four Hundred Hall", "Railfoot", "The Splitting Sheds"]);
});
