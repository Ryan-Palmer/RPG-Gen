// The famous lands (#516): a land of the player's own files is picked by its name. The fake engine has one, made up.
import { expect, test } from "@playwright/test";
import { asTheyAre, open, settledOn, shot, viewOf } from "./helpers.js";

test("a famous land stands on a page of its own, and a story begins there with its places and heroes", async ({ page, request }) => {
  await open(page);
  await page.getByRole("button", { name: "New story" }).click();
  await page.locator('[data-to="ready-made"]').click();
  await expect(page.locator(".tales [data-tale]").first()).toBeVisible();
  await expect(page.locator(".tales")).not.toContainText("Tamsin");
  await page.getByRole("button", { name: "Back to A New Tale" }).click();
  await page.locator('[data-to="lands"]').click();
  await expect(page.getByRole("heading", { name: "Famous Places" })).toBeVisible();
  const cards = page.locator(".famous-lands .tale");
  await expect(cards).toHaveCount(1);
  await expect(cards.locator(".tale-title")).toHaveText("The Vale of Tamsin");
  await expect(cards.locator(".tale-party")).toHaveText(/^with Juniper Vane \(\w+\) and Osk Tarrow \(\w+\)$/);
  await cards.scrollIntoViewIfNeeded();
  await shot(page, "famous-lands", 600);

  await cards.getByRole("button", { name: "Begin this tale" }).click();
  await asTheyAre(page);
  await expect(page.locator("#right-page .live")).toBeVisible();
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await settledOn(page, 0);
  const id = new URL(page.url()).hash.split("/")[1];
  const view = await viewOf<{ Party: { Name: string }[]; Map: { Places: unknown[] } }>(request, id);
  expect(view.Party.map((hero) => hero.Name)).toEqual(["Juniper Vane", "Osk Tarrow"]);
  expect(view.Map.Places).toHaveLength(4);
  expect(JSON.stringify(view)).not.toContain("Rowan"); // nobody who lives there is told of before a page tells of them
});
