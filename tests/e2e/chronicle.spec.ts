// The rolling chronicle (#29), against the fake engine: once eight pages have been written since the last entry, the
// chronicler (here the fake's canned words) re-tells the story after the page, behind its picture, and the Journal
// shows the entry under that page. A fork keeps the entries up to its page; tearing the page out takes its entry too.
import { expect, test } from "@playwright/test";
import { fork, shot, viewOf, write } from "./helpers.js";

// FakeEngine.chronicle
const canned = "The party kept to the trail of the lost compass, asked along the shore and followed what it learned.";

interface View {
  Pages: { Number: number }[];
  Journal: { Number: number; Chronicle?: { From: number; Through: number; Text: string } }[];
}

const entries = (seen: View) => seen.Journal.flatMap((entry) => (entry.Chronicle ? [entry.Chronicle] : []));

test("eight pages after the last entry the chronicle is written, shown in the Journal, kept by a fork, torn out with its page", async ({
  page,
  request,
}) => {
  // The canned story up to page 7: eight pages and no entry yet (a fork keeps none after its page).
  const id = await fork(request, 7);
  expect(entries(await viewOf<View>(request, id))).toEqual([]);

  await page.goto(`/#/${id}`);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "7");
  await expect(page.locator("#input")).toBeEnabled();
  await write(page, "We follow the gulls along the shore.");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "8");

  // Page 8 is the ninth page since the opening: the entry covers the opening to page 8, written after its picture.
  await page.getByRole("button", { name: "Journal" }).click();
  const brief = page.locator(".journal-chronicle");
  await expect(brief).toHaveCount(1);
  await expect(brief).toHaveAttribute("data-through", "8");
  await expect(brief.locator(".journal-chronicle-heading")).toHaveText("In brief: the opening to page 8");
  await expect(brief.locator(".journal-chronicle-text")).toHaveText(canned);
  // It follows page 8's entry in the Journal.
  await expect(page.locator(".journal li").last()).toHaveClass(/journal-chronicle/);
  await shot(page, "chronicle-journal");

  expect(entries(await viewOf<View>(request, id))).toEqual([{ From: 0, Through: 8, Text: canned }]);

  // A fork at page 8 keeps the entry; one at page 7 has none.
  expect(entries(await viewOf<View>(request, await fork(request, 8, id)))).toEqual([{ From: 0, Through: 8, Text: canned }]);
  expect(entries(await viewOf<View>(request, await fork(request, 7, id)))).toEqual([]);

  // Tearing out page 8 takes its entry with it.
  const undone = await request.post(`/api/stories/${id}/undo`);
  expect(undone.ok()).toBeTruthy();
  const after = await viewOf<View>(request, id);
  expect(after.Pages.at(-1)!.Number).toBe(7);
  expect(entries(after)).toEqual([]);
});
