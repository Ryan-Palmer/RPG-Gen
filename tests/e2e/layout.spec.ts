// Where things sit on the desk (#342), against the fake engine: faults found by walking the page as a new player.
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";
import { newStory, open, still, story, write } from "./helpers.js";

const phone = { width: 390, height: 844 };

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

  await write(page, "/ask Is Old Tam lying?");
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
  // The quill too, which is in view under a short page.
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  const overQuill = () =>
    page.evaluate(() => {
      const quill = document.querySelector("#turn")!.getBoundingClientRect();
      return document.elementFromPoint(quill.x + quill.width / 2, quill.y + 20)?.closest("#panel, #turn")?.id;
    });
  await expect.poll(overQuill).toBe("panel");
});

test("the book keeps its size as the quill's buttons come and go, and on a phone the quill is as wide as the card", async ({ page }) => {
  await open(page);
  await expect(page.locator("#undo")).toBeVisible();
  const latest = await box(page, "#spread");
  await page.goto("/#/silver-compass/3");
  await expect(page.locator("#latest")).toBeVisible();
  await still(page);
  expect((await box(page, "#spread")).height).toBeCloseTo(latest.height, 0);

  await page.setViewportSize(phone);
  expect((await box(page, "#input")).width).toBeGreaterThan(300);
});

test("a volume's cover sits squarely beside its spine", async ({ page }) => {
  await open(page);
  await page.getByRole("button", { name: "Library" }).click();
  await page.locator('[data-to="shelves"]').click();
  const volume = page.locator('.volume[data-story="silver-compass"]');
  // The layout's own measures: the panel is tilted a hair on the screen.
  // Both measured at one moment, again until they agree: the shelf may be drawn anew between two calls.
  const gap = () =>
    volume.evaluate((book) => {
      const [spine, cover] = [book.querySelector<HTMLElement>(".spine")!, book.querySelector<HTMLElement>(".cover")!];
      // Whole pixels, each rounded on its own: a book in the middle of the shelf can stand on a part of one.
      const beside = Math.abs(cover.offsetLeft - spine.offsetLeft - spine.offsetWidth) <= 1;
      return { drawn: spine.offsetHeight > 0, beside, top: cover.offsetTop - spine.offsetTop, height: cover.offsetHeight - spine.offsetHeight };
    });
  await expect.poll(gap).toEqual({ drawn: true, beside: true, top: 0, height: 0 });
});

test("on a phone a new page is read from its top, not from the quill", async ({ page, request }) => {
  const id = await newStory(request);
  await page.setViewportSize(phone);
  await open(page, `/#/${id}`);
  await write(page, "We walk along the shore");
  // The page's own words are in view as it is written, and still once it is done.
  await expect(page.locator(".live .stage")).toHaveText("The scribe reads your words");
  await expect(page.locator(".live .action")).toBeInViewport();
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await expect(page.locator("#input")).toBeFocused();
  await expect(page.locator("#right-page .action")).toBeInViewport();
  // Turned back and forth, a page is read from its picture down.
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  await page.locator("#previous").click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "0");
  await expect(page.locator("#left-page .plate-frame")).toBeInViewport({ ratio: 0.9 });
});

test("no ribbon's panel is wider than a phone", async ({ page }) => {
  await page.setViewportSize(phone);
  await open(page);
  for (const name of ["Party", "Quests", "Map", "Journal", "Bestiary", "Gallery", "DM Screen", "Library"]) {
    await page.getByRole("button", { name, exact: true }).click();
    if (name === "DM Screen") await page.locator("#panel-body details summary").first().click();
    const [needs, has] = await page.locator("#panel-body").evaluate((body) => [body.scrollWidth, body.clientWidth]);
    expect(needs, name).toBeLessThanOrEqual(has!);
    await page.locator("#panel-close").click();
  }
});

test("the masthead's title stands over the middle of the book on a laptop, and is whole on a tablet", async ({ page }) => {
  await open(page);
  await page.setViewportSize({ width: 1280, height: 720 });
  const title = await box(page, ".masthead-title");
  expect(title.x + title.width / 2).toBeCloseTo(640, 0);
  await page.setViewportSize({ width: 820, height: 700 });
  expect(await page.locator("#story-title").evaluate((heading) => heading.scrollWidth - heading.clientWidth)).toBeLessThanOrEqual(0);
});

test("a long title leaves the masthead's buttons on one line", async ({ page }) => {
  await open(page);
  const height = (await box(page, "#new-story")).height;
  for (const width of [1440, 1100]) {
    await page.setViewportSize({ width, height: 900 });
    await page.locator("#story-title").evaluate((title) => (title.textContent = "The Lantern Road and the Salt of the Seven Sisters, book 2, tale 2"));
    expect((await box(page, "#new-story")).height).toBeCloseTo(height, 0);
    const buttons = await box(page, "#new-story");
    expect(buttons.x + buttons.width).toBeLessThanOrEqual(width);
  }
});

test("the words of a page left while it was written are back in the quill after a reload", async ({ page, request }) => {
  const id = await newStory(request);
  await open(page, `/#/${id}`);
  await write(page, "We walk along the shore");
  await expect(page.locator(".live .stage")).toBeVisible();
  await page.reload();
  await still(page);
  await expect(page.locator("#input")).toHaveValue("We walk along the shore");
  await expect(page.locator("#status")).toContainText("Your words are kept");
  // Sent again, they make the page, and are not given back a second time.
  await page.locator("#input").press("Enter");
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await page.reload();
  await still(page);
  await expect(page.locator("#input")).toHaveValue("");
});

test("with the server gone the reader is told so in plain words, and is back on the last page with the words kept", async ({ page }) => {
  await open(page);
  const last = (await page.locator("#book").getAttribute("data-page"))!;
  await page.route("**/api/**", (route) => route.abort());
  await write(page, "We walk along the shore");
  await expect(page.locator(".stage.error")).toContainText("server is not answering");
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  await expect(page.locator("#book")).toHaveAttribute("data-page", last);
  await expect(page.locator("#status")).toContainText("server is not answering");
  await expect(page.locator("#input")).toHaveValue("We walk along the shore");
  // Words the reader then rubs out do not come back.
  await page.locator("#input").fill("");
  await page.unroute("**/api/**");
  await page.reload();
  await still(page);
  await expect(page.locator("#input")).toHaveValue("");
});

test("a panel is named for what it shows, and Escape in the settings gives the focus back to its button", async ({ page }) => {
  await open(page);
  await page.getByRole("button", { name: "Quests" }).click();
  await expect(page.locator("#panel")).toBeFocused();
  await expect(page.locator("#panel")).toHaveAccessibleName((await page.locator("#panel .panel-title").innerText()).trim());
  await page.keyboard.press("Escape");
  await page.locator("#settings-button").click();
  await page.locator("#settings input[type=radio]").first().focus();
  await page.keyboard.press("Escape");
  await expect(page.locator("#settings-button")).toBeFocused();
});

test("Back is at the top left of a form and Close at its top right, and nothing scrolls under them", async ({ page }) => {
  await open(page);
  await page.getByRole("button", { name: "New story", exact: true }).click();
  await page.getByRole("button", { name: "Write your own" }).click();
  for (const size of [{ width: 1280, height: 720 }, phone]) {
    await page.setViewportSize(size);
    await page.waitForTimeout(400); // the panel has come in
    await page.locator("#panel-body").evaluate((body) => body.scrollTo(0, 300));
    const [panel, body, back, close] = [await box(page, "#panel"), await box(page, "#panel-body"), await box(page, "#panel-back"), await box(page, "#panel-close")];
    expect(back.x - panel.x).toBeLessThan(40);
    expect(panel.x + panel.width - close.x - close.width).toBeLessThan(40);
    for (const way of [back, close]) expect(way.y + way.height).toBeLessThan(body.y + 6);
  }
  await page.getByRole("button", { name: "Back to A New Tale" }).click();
  await page.getByRole("button", { name: "Back to The Library" }).click();
  await expect(page.locator(".panel-title")).toHaveText("The Library");
  await expect(page.locator("#panel-back")).toBeHidden();
});

test("with no story in the address the library is open and no story is; a reload keeps the story that is open", async ({ page }) => {
  await page.goto("/");
  await expect(page.locator(".panel-title")).toHaveText("The Library");
  await expect(page.locator("#book")).toHaveClass(/closed/);
  await page.locator('[data-to="shelves"]').click();
  await page.locator('.volume[data-story="silver-compass"]').click();
  await expect(page).toHaveURL(/#\/silver-compass\//);
  await page.reload();
  await still(page);
  await expect(page.locator("#panel")).toBeHidden();
});

// The pictures are painted 4:3: a frame of another shape cut the people at their sides off (#643).
for (const [width, height] of [[1920, 1080], [1280, 640], [390, 844], [844, 390]] as const) {
  test(`the frame has the shape of the picture at ${width} by ${height}, and the words of a picture to come fit in it`, async ({ page }) => {
    await page.setViewportSize({ width, height });
    await page.goto(`/#/${story}`);
    await still(page);
    const empty = page.locator("#left-page .plate-placeholder");
    await expect(empty).toBeVisible();
    const box = (await page.locator("#left-page .plate").boundingBox())!;
    expect(box.width / box.height).toBeCloseTo(4 / 3, 1);
    // The longest shots of saved stories are about 200 letters.
    const over = await empty.evaluate((plate) => {
      plate.querySelector(".plate-shot")!.textContent = "word ".repeat(40);
      return plate.querySelector(".plate-vignette")!.getBoundingClientRect().height - plate.getBoundingClientRect().height;
    });
    expect(over).toBeLessThanOrEqual(0);
  });
}

// Ryan's wish (#645): a wide window has the quill at the left of the book, and the DM's answer under it.
for (const [width, height] of [[1280, 640], [1920, 1080], [2000, 1010], [5120, 1300], [3840, 2040]] as const) {
  test(`the quill stands beside the book at ${width} by ${height}, and nothing lies over the book`, async ({ page }) => {
    await page.setViewportSize({ width, height });
    await page.goto(`/#/${story}`);
    await still(page);
    const box = async (selector: string) => (await page.locator(selector).boundingBox())!;
    const book = await box(".book > .cover");
    const quill = await box(".quill-form");
    expect(quill.x + quill.width).toBeLessThanOrEqual(book.x);
    const gap = book.x - quill.x - quill.width; // near its edge, however wide the window, and never against it
    expect(gap).toBeGreaterThan(15);
    expect(gap).toBeLessThan(width === 3840 ? 75 : 60); // all is a quarter larger on a television
    if (width < 3000) expect(Math.abs(gap - quill.x)).toBeLessThan(8); // the same room at both sides
    expect(height - book.y - book.height).toBeGreaterThan(18); // and the book clear of the bottom
    expect(quill.height).toBeGreaterThan(book.height * 0.45);
    expect(book.height).toBeGreaterThan(Math.min(height * 0.84, width * 0.45));
    for (const ribbon of await page.locator(".ribbon").all()) {
      const { x, width: wide } = (await ribbon.boundingBox())!;
      expect(x + wide).toBeLessThanOrEqual(width);
    }
    await page.fill("#input", "/ask Where are we?");
    await page.keyboard.press("Escape");
    await page.click("#go");
    await expect(page.locator(".table-talk")).toBeVisible();
    const [answer, above] = [await box(".table-talk"), await box(".quill-form")];
    expect(above).toEqual(quill); // it does not jump as the answer comes
    expect(answer.x + answer.width).toBeLessThanOrEqual(book.x);
    expect(answer.y).toBeGreaterThanOrEqual(above.y + above.height);
    expect(answer.y + answer.height).toBeLessThanOrEqual(height);
  });
}
