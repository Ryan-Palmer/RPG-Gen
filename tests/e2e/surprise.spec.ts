// "Surprise me" (docs/design/somewhere-new.md): the book begins a story in a land that the server draws; no name before it opens.
import { expect, test } from "@playwright/test";
import { asTheyAre, open, settledOn, shot, viewOf } from "./helpers.js";

test("the book picks a land that no saved story has, and the card names neither it nor its heroes", async ({ page, request }) => {
  const titles = async () => ((await (await request.get("/api/stories")).json()) as { Title: string }[]).map((story) => story.Title);
  const before = await titles();
  await open(page);
  await page.getByRole("button", { name: "New story" }).click();
  const card = page.locator(".tale", { has: page.locator("[data-surprise]") });
  await expect(page.locator(".tale").first().locator("[data-own]")).toBeVisible(); // a tale of one's own stands first, alone
  await expect(card.locator(".tale-title")).toHaveText("A tale you do not know yet");
  await expect(card.locator(".tale-party")).toHaveCount(0);
  await shot(page, "surprise-card", 600);

  await page.getByRole("button", { name: "Surprise me" }).click();
  await expect(page.locator("form.tale-heroes")).toContainText("The two who come with the land");
  await asTheyAre(page);
  await expect(page.locator("#right-page .live")).toBeVisible();
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await settledOn(page, 0);
  const [title] = (await titles()).filter((title) => !before.includes(title));
  expect(title).toBeTruthy();
  const tales = ((await (await request.get("/api/tales")).json()) as { Title: string; World?: string }[]).filter((tale) => !tale.World).map((tale) => tale.Title);
  expect(tales).not.toContain(title);
  await shot(page, "surprise-opened", 600);

  // The heroes came with the land, not the canned ones, and the book knows its three places.
  const id = new URL(page.url()).hash.split("/")[1];
  const view = await viewOf<{ Party: { Name: string }[]; Map: { Places: unknown[] } }>(request, id);
  expect(view.Party.map((hero) => hero.Name)).not.toContain("Mira");
  expect(view.Map.Places).toHaveLength(4); // the start and three near by
  await page.getByRole("button", { name: "Party" }).click();
  await expect(page.locator("#panel .member")).toHaveCount(2);
});
