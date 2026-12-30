// The epilogue (#581), against the fake engine: a closed book that has people to tell of offers one page more, some months
// later. It is told once, on a page like any other; the next book is offered still, and begins as if it were not there.
import { expect, test } from "@playwright/test";
import { fork, settledOn, turn, viewOf, write } from "./helpers.js";

interface View {
  Ended: boolean;
  Epilogue?: string;
  Pages: { Input: string }[];
}

test("a closed book offers some months later, tells it once, and tears it out again", async ({ page, request }) => {
  const id = await fork(request, 0);
  await page.goto(`/#/${id}`);
  await settledOn(page, 0);
  await turn(page, "Wren joins us on the shingle", 1);
  await turn(page, "Wren parts from us at the headland", 2);
  expect((await viewOf<View>(request, id)).Epilogue).toBeUndefined();
  await write(page, "They live happily ever after");

  const epilogue = page.locator("#end-epilogue");
  await expect(epilogue).toBeVisible();
  await expect(epilogue).toHaveText("Some months later");
  await expect(page.locator("#tale-end-note")).toContainText("news still of the people you met");
  await expect(page.locator("#end-next")).toBeVisible();
  await expect(page.locator("#quill-row")).toBeHidden();

  // A closed book takes no other words.
  const refused = await request.post(`/api/stories/${id}/turns`, { data: { Input: "We look around" } });
  expect(refused.status()).toBe(409);

  await epilogue.click();
  await settledOn(page, 4);
  await expect(page.locator("#right-page")).toContainText("Some months had gone by.");
  await expect(page.locator("#right-page")).toContainText("Wren");
  await expect(page.locator("#tale-end")).toBeVisible();
  await expect(epilogue).toBeHidden();
  await expect(page.locator("#end-next")).toBeVisible();
  const told = await viewOf<View>(request, id);
  expect(told.Ended).toBe(true);
  expect(told.Epilogue).toBeUndefined();
  expect(told.Pages.at(-1)!.Input).toBe("Some months later");

  // Torn out, it is offered again.
  page.once("dialog", (dialog) => void dialog.accept());
  await page.locator("#end-undo").click();
  await settledOn(page, 3);
  await expect(epilogue).toBeVisible();
});

test("a closed book with nobody to tell of offers none", async ({ page, request }) => {
  const id = await fork(request, 0);
  await page.goto(`/#/${id}`);
  await settledOn(page, 0);
  await write(page, "They live happily ever after");
  await expect(page.locator("#tale-end")).toBeVisible();
  await expect(page.locator("#end-epilogue")).toBeHidden();
  const asked = await request.post(`/api/stories/${id}/turns`, { data: { Input: "Some months later" } });
  expect(asked.status()).toBe(409);
});
