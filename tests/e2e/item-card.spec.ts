// What a thing in a pack is and does (#648), against the fake engine.
import { expect, test } from "@playwright/test";
import { writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { changeStory, newStory, quill, shot, still, viewOf } from "./helpers.js";

const run = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..", ".run");
const storiesFolder = path.join(run, `e2e-stories-${process.env.RPGGEN_E2E_PORT ?? "5081"}`);

interface Carried {
  Pages: { Number: number }[];
  Party: { Id: string; Name: string; Items: { Id: string; Name: string; Quantity: number }[] }[];
}

test("a thing in the pack tells what it is, by pointer and by keyboard, and a pack what it holds", async ({ page }) => {
  await changeStory(page, (view) => {
    const rope = view.Party[0].Items.find((item: { Name: string }) => item.Name === "Rope");
    view.Party[0].Items.push({ ...rope, Id: "pack", Name: "Scholar's Pack", Holds: ["ink", "parchment (10 sheets)"] });
  });
  await page.goto("/#/silver-compass");
  await still(page);
  await page.locator('.ribbon[data-panel="party"]').click();
  const mira = page.locator('.member[data-id="mira"]');
  const card = page.locator(".item-about");
  await mira.locator(".item", { hasText: "Shortsword" }).hover();
  // Its picture is painted, and the file is there (#649).
  await expect.poll(() => card.locator("img.item-picture").evaluate((img: HTMLImageElement) => img.naturalWidth)).toBe(288);
  await expect(card).toContainText(/\+\d+ to hit, 1d6\+\d+ piercing damage/);
  await mira.locator(".item", { hasText: "Scholar's Pack" }).focus();
  await page.keyboard.press("Shift+Tab");
  await page.keyboard.press("Tab");
  await expect(card).toContainText("parchment (10 sheets)");
  await expect(card).toHaveCount(1);
  await shot(page, "item-card");
  const [box, size] = [(await card.boundingBox())!, page.viewportSize()!];
  expect(box.x).toBeGreaterThanOrEqual(0);
  expect(box.y + box.height).toBeLessThanOrEqual(size.height);
  await page.locator(".panel-title").first().click();
  await expect(card).toHaveCount(0);
});

test("a hero who is in the character library already is not offered to it again", async ({ page }) => {
  await page.route("**/api/characters", (route) => route.fulfill({ json: { Characters: [{ Id: "mira", Hero: { Name: "Mira" }, Meet: false, ClassName: "Rogue", Problems: [] }], Unread: [] } }));
  await page.goto("/#/silver-compass");
  await still(page);
  await page.locator('.ribbon[data-panel="party"]').click();
  await expect(page.locator('.member[data-id="mira"] .member-keep')).toHaveCount(0);
  await expect(page.locator('.member[data-id="bram"] .member-keep')).toBeVisible();
});

test("a thing of the story's own gets its own picture, and another when the reader asks", async ({ page }) => {
  // Mira's rope is one of its own; the plate is the fake painter's, by its address.
  const plate = Buffer.from(
    "iVBORw0KGgoAAAANSUhEUgAAACAAAAAYCAIAAAAUMWhjAAAAW0lEQVR42mOIcdC4d3oZMglBmGzy1DBQ3UQ0NgPVTUQjGWgUMnA2A41CBosPaOQPBprGMBYfUN0fDDSNYSz5gOr+YKBpDOPMB1S0lWG0LBoti0bLotGyaBCURQBh8GJMs4QhfgAAAABJRU5ErkJggg==",
    "base64",
  );
  let take = 0;
  let asked = false;
  await page.route("**/story-files/**/things/**", (route) => route.fulfill({ contentType: "image/png", body: plate }));
  await page.route(/\/things(\/mira-rope\/paint)?$/, (route) => {
    const again = route.request().method() === "POST";
    if (again) asked = true;
    else take += 1;
    const file = take < 2 ? undefined : asked && take > 2 ? "things/rope.2.png" : "things/rope.1.png";
    return route.fulfill({ json: [{ Id: "mira-rope", File: file, ToCome: again || file === undefined }] });
  });
  await page.goto("/#/silver-compass");
  await still(page);
  await page.locator('.ribbon[data-panel="party"]').click();
  const rope = page.locator('.member[data-id="mira"] .item', { hasText: "Rope" });
  await expect(rope.locator("img")).toHaveAttribute("src", "items/rope.webp");
  const own = /^blob:|rope\.\d\.png/; // the plate has no white paper to clear away, and is shown as it is
  await expect(rope.locator("img")).toHaveAttribute("src", own);
  const first = await rope.locator("img").getAttribute("src");
  await rope.hover();
  await expect(page.locator(".item-about")).toContainText("Click for what you can do with it");
  await rope.click();
  // On the way to the button the pointer crosses other things: the card stays.
  await page.locator('.member[data-id="mira"] .item', { hasText: "Dagger" }).hover();
  await expect(page.locator(".item-about-name")).toHaveText("Rope");
  await page.getByRole("button", { name: "Paint it again" }).click();
  await expect(rope.locator("img")).not.toHaveAttribute("src", first!);
  await expect(rope.locator("img")).toHaveAttribute("src", own);
});

test("a thing is put away, handed over by its card or by dragging, and laid down, with no page written", async ({ page, request }) => {
  const id = await newStory(request);
  await page.goto(`/#/${id}`);
  await still(page);
  const pages = (await viewOf(request, id)).Pages.length;
  await page.locator('.ribbon[data-panel="party"]').click();
  const [mira, bram] = [page.locator('.member[data-id="mira"]'), page.locator('.member[data-id="bram"]')];
  const [card, rope] = [page.locator(".item-about"), mira.locator(".item", { hasText: "Rope" })];

  // What is in hand is put away first, then equipped again.
  const sword = mira.locator(".item", { hasText: "Shortsword" });
  await sword.click({ button: "right" });
  await expect(card.getByRole("button", { name: /^Give/ })).toHaveCount(0);
  await card.getByRole("button", { name: "Put away" }).click();
  await expect(sword).not.toHaveClass(/equipped/, { timeout: 20000 });
  await sword.click();
  await card.getByRole("button", { name: "Equip" }).click();
  await expect(sword).toHaveClass(/equipped/);

  await rope.click();
  await shot(page, "item-acts");
  await card.getByRole("button", { name: "Give to Bram" }).click();
  const his = bram.locator(".item", { hasText: "Rope" });
  await expect(his).toHaveCount(1);
  await expect(rope).toHaveCount(0);

  await his.locator(".item-icon").dragTo(mira.locator(".member-name"));
  await expect(rope).toHaveCount(1);
  await expect(his).toHaveCount(0);

  // Dropped only when the reader says so twice.
  await rope.click();
  await card.getByRole("button", { name: "Drop" }).click();
  await expect(rope).toHaveCount(1);
  await card.getByRole("button", { name: "Leave it here?" }).click();
  await expect(rope).toHaveCount(0);
  expect((await viewOf(request, id)).Pages.length).toBe(pages);

  // The words for a use are begun in the quill, for the reader to finish.
  await sword.click();
  await card.getByRole("button", { name: "Use" }).click();
  await expect(quill(page)).toHaveValue(/uses the Shortsword $/);
});

test("one of a stack is handed over, and the card says how many", async ({ page, request }) => {
  const id = await newStory(request);
  // Five ropes beside the last page, as the counter keeps what was bought.
  const rope = (await viewOf<Carried>(request, id)).Party.find((one) => one.Id === "mira")!.Items.find((item) => item.Name.includes("Rope"))!;
  const number = (await viewOf<Carried>(request, id)).Pages.at(-1)!.Number;
  const entry = { Trader: "mira", TakesBack: false, Events: [{ QuantitySet: { item: rope.Id, count: 5 } }] };
  writeFileSync(path.join(storiesFolder, id, "counter.jsonl"), `${JSON.stringify({ Number: number, Entry: entry })}\n`);
  const party = (await viewOf<Carried>(request, id)).Party;
  const holder = party.find((one) => one.Id === "mira")!;
  const stack = holder.Items.find((item) => item.Id === rope.Id)!;
  expect(stack.Quantity).toBe(5);
  const other = party.find((one) => one.Id === "bram")!;
  const before = other.Items.filter((item) => item.Name === stack.Name).reduce((sum, item) => sum + item.Quantity, 0);
  const has = async (who: string) =>
    (await viewOf<Carried>(request, id)).Party.find((one) => one.Id === who)!.Items.filter((item) => item.Name === stack.Name).reduce((sum, item) => sum + item.Quantity, 0);
  await page.goto(`/#/${id}`);
  await still(page);
  await page.locator('.ribbon[data-panel="party"]').click();
  const card = page.locator(".item-about");
  const pile = page.locator(`.member[data-id="${holder.Id}"] .item`, { hasText: stack.Name }).first();

  await pile.click();
  await expect(card.locator(".item-about-number")).toHaveText("1");
  await shot(page, "item-count");
  await card.getByRole("button", { name: `Give to ${other.Name}` }).click();
  await expect.poll(() => has(other.Id), { timeout: 20000 }).toBe(before + 1);
  expect(await has(holder.Id)).toBe(stack.Quantity - 1);

  await pile.click();
  await card.getByRole("button", { name: "One fewer" }).click();
  await expect(card.locator(".item-about-number")).toHaveText("1");
  await card.getByRole("button", { name: "One more" }).click();
  await expect(card.locator(".item-about-number")).toHaveText("2");
  await card.getByRole("button", { name: /^All/ }).click();
  await card.getByRole("button", { name: `Give to ${other.Name}` }).click();
  await expect.poll(() => has(holder.Id), { timeout: 20000 }).toBe(0);
  expect(await has(other.Id)).toBe(before + stack.Quantity);
});

test("in a fight the card says that it is done in the quill", async ({ page }) => {
  await changeStory(page, (view) => (view.Fighting = true));
  await page.goto("/#/silver-compass");
  await still(page);
  await page.locator('.ribbon[data-panel="party"]').click();
  await page.locator('.member[data-id="mira"] .item', { hasText: "Rope" }).click();
  await expect(page.locator(".item-about")).toContainText("In a fight, say in the quill");
  await expect(page.locator(".item-about button")).toHaveCount(0);
});
