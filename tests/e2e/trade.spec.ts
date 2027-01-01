// The trade screen (#328), against the fake engine: words that name Hesper bring her and her shop to the party. Each
// test plays its own telling of the canned story, so no other test's purses change.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";
import { existsSync, mkdirSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { face, fork, newStory, shot, write } from "./helpers.js";

const screen = (page: BrowserPage, name: string) => shot(page, name, 700); // the scales settle

/** A telling of its own, with Hesper Pell come in on its page 1. */
async function meetHesper(page: BrowserPage, request: APIRequestContext) {
  await page.goto(`/#/${await fork(request, 0)}`);
  await expect(page.locator("#input")).toBeEnabled();
  await write(page, "We go into Hesper Pell's shop");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await expect(page.locator(".trader-here")).toContainText("Hesper Pell keeps a shop.");
}

/** The page's picture is drawn. Its last steps may still run: an offer waits for them. */
const dry = (page: BrowserPage) => expect(page.locator("#undo")).toBeVisible();

const parts = (page: BrowserPage) => {
  const trade = page.locator("#trade");
  return {
    trade,
    good: (name: string) => trade.locator(".good", { hasText: name }),
    get: trade.locator('[data-part="get"]'),
    give: trade.locator('[data-part="give"]'),
    verdict: trade.locator('[data-part="verdict"]'),
    offer: trade.locator('[data-part="offer"]'),
    slider: trade.getByRole("slider"),
    open: page.locator(".trader-here").getByRole("button", { name: "Trade" }),
  };
};

const stream = (...events: [string, object][]) => events.map(([kind, data]) => `event: ${kind}\ndata: ${JSON.stringify({ [kind]: data })}\n\n`).join("");

test("the counter stays in reach after a turn that fails, or that the DM asks about (#479)", async ({ page, request }) => {
  await meetHesper(page, request);
  await dry(page);
  for (const body of [stream(["Failed", { error: "the model did not answer" }]), stream(["Questioned", { question: "Do you ask Hesper to join you?", invites: "hesper-pell" }])]) {
    await page.route("**/turns", (route) => route.fulfill({ status: 200, contentType: "text/event-stream", body }), { times: 1 });
    await write(page, "We look at the boats");
    await expect(page.locator("#input")).toBeDisabled();
    await expect(page.locator("#input")).toBeEnabled({ timeout: 10_000 });
    await expect(page.locator(".trader-here")).toContainText("Hesper Pell keeps a shop.");
  }
});

test("a line that only buys or sells opens the counter, and sent again it is played", async ({ page, request }) => {
  await meetHesper(page, request);
  await dry(page);
  const { trade } = parts(page);
  const quill = page.locator("#input");
  await expect(quill).toBeEnabled();

  await write(page, "I want to buy a rope from Hesper");
  await expect(trade.getByRole("heading", { name: "Hesper Pell" })).toBeVisible();
  await trade.getByRole("button", { name: "Leave" }).click();
  await expect(trade).toBeHidden();
  await expect(quill).toHaveValue("I want to buy a rope from Hesper"); // nothing is lost
  await expect(page.locator("#status")).toContainText("Send them again");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");

  await page.locator("#go").click(); // the same words once more are a page
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
});

test("more than a deal, or a deal with somebody else, is played as written", async ({ page, request }) => {
  await meetHesper(page, request);
  await dry(page);
  await write(page, "I buy a rope and tie Hesper Pell to the chair");
  await expect(page.locator("#trade")).toBeHidden();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
});

test("look round while the picture is drawn, buy, sell, and take a deal back", async ({ page, request }) => {
  await meetHesper(page, request);
  const { trade, good, get, give, verdict, offer, open } = parts(page);

  // At once: the picture is still being drawn.
  await open.click();
  await expect(trade.getByRole("heading", { name: "Hesper Pell" })).toBeVisible();
  await expect(verdict).toHaveText("Nothing on the scales yet");
  await expect(offer).toBeDisabled();
  await screen(page, "trade-open");
  await good("Rope").first().click();
  await expect(verdict).toHaveText("A fair price");

  await trade.getByRole("button", { name: "Leave" }).click();
  await expect(trade).toBeHidden();
  await screen(page, "trade-page");
  await dry(page);
  await open.click();

  await good("Rope").first().click();
  await good("Tinderbox").first().click();
  await expect(give.getByLabel("Gold you give")).toHaveValue("2");
  await trade.getByRole("group", { name: "Who carries what you get" }).getByRole("button", { name: "Bram" }).click();
  await expect(get.locator(".chip")).toHaveCount(2);
  await screen(page, "trade-buy");
  await offer.click();
  await expect(verdict).toHaveText("Nothing on the scales yet");
  await expect(trade.locator(".speech").first()).toContainText("done fairly");
  await expect(trade.locator(".holds").last()).toContainText("18 gold"); // of 8 and 12

  // The pack of the other one; a companion's or a worn thing says so.
  await trade.getByRole("button", { name: "Bram", exact: true }).first().click();
  await expect(trade.locator(".sheet.right")).toContainText("In Bram's pack");
  await expect(trade.locator(".sheet.right")).toContainText("Tinderbox");
  await trade.locator(".sheet.right .good.armor").first().click();
  await expect(get.getByLabel("Gold you get")).toBeVisible();
  await expect(verdict).toHaveText(/^(Fair as it is|A fair price|The till holds only)/);
  await screen(page, "trade-sell");
  await get.locator(".pile").waitFor();
  await give.locator(".chip").click(); // thinks better of it
  await expect(verdict).toHaveText("Nothing on the scales yet");

  await trade.getByRole("button", { name: "Undo the last deal" }).click();
  await expect(trade.locator(".holds").last()).toContainText("20 gold");
  await expect(trade.getByRole("button", { name: "Undo the last deal" })).toBeHidden();

  // Bought again and kept: the page has a ledger, and so have the Journal and the pack.
  await good("Rope").first().click();
  await offer.click();
  await expect(trade.getByRole("button", { name: "Undo the last deal" })).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(trade).toBeHidden();
  await expect(page.locator(".ledger")).toContainText("You paid 1 gold, and Bram came away with some rope.");
  await expect(open).toBeFocused();
  await screen(page, "trade-ledger");
  await page.reload();
  await expect(page.locator(".ledger")).toContainText("You paid 1 gold");
  await page.getByRole("button", { name: "Journal" }).click();
  await expect(page.getByRole("list", { name: "Bought and sold" })).toContainText("You paid 1 gold");
});

test("an offer that must wait for the page says so, is taken back by leaving, and is struck by itself", async ({ page, request }) => {
  await meetHesper(page, request);
  const { trade, good, get, verdict, offer, open } = parts(page);
  // The offer is held on its way, as the server holds it until the page's last steps are done.
  let arrive = (_: boolean) => {};
  await page.route("**/counter/offer", async (route) => {
    const arrives = await new Promise<boolean>((resolve) => (arrive = resolve));
    if (arrives) await route.continue();
    else await route.abort().catch(() => undefined); // the page has taken it back itself
  });
  const waits = async () => {
    await open.click();
    await good("Rope").first().click();
    await offer.click();
    await expect(verdict).toHaveText("The ink is still wet: the deal waits for it to dry");
    await expect(offer).toBeDisabled();
    await expect(get).toContainText("Rope");
  };

  await waits();
  await trade.getByRole("button", { name: "Leave" }).click();
  await expect(trade).toBeHidden();
  arrive(false);

  await waits();
  await expect(trade.locator(".holds").last()).toContainText("20 gold"); // nothing was bought
  arrive(true);
  await expect(trade.getByRole("button", { name: "Undo the last deal" })).toBeVisible();
  await expect(trade.locator(".holds").last()).toContainText("19 gold");
});

test("bargain and insult, with the slider, the keyboard and a typed sum", async ({ page, request }) => {
  await meetHesper(page, request);
  await dry(page);
  const { trade, good, give, verdict, offer, slider, open } = parts(page);
  await open.focus();
  await page.keyboard.press("Enter");
  await expect(trade).toBeVisible();

  // Too little to bargain over: the slider only goes up.
  await good("Rope").first().focus();
  await page.keyboard.press("Enter");
  await expect(verdict).toHaveText("A fair price");
  await expect(trade.locator(".marks .bar")).toHaveText("too little gear here to bargain over");
  await expect(good("Rope").first()).toBeFocused(); // still there to lay another

  await give.getByLabel("Gold you give").fill("0");
  await page.keyboard.press("Tab");
  await expect(verdict).toHaveText("1 gold under the price: too little gear here to bargain over");
  await expect(offer).toBeDisabled();

  // The mail she cannot pay for in full, a sum to bargain over.
  await trade.getByRole("button", { name: "Bram", exact: true }).first().click();
  await trade.locator(".sheet.right .good.weapon:not([disabled])").first().click();
  await expect(slider).toBeEnabled();
  await expect(trade.locator(".marks .bar")).toBeHidden();
  await slider.focus();
  await page.keyboard.press("ArrowLeft");
  await expect(verdict).toHaveText(/^1 gold more than the trader offers: (hopeful|cheeky)$/);
  await expect(offer).toHaveText(/^Ask: roll \d+ or more$/);
  await screen(page, "trade-bargain");
  await offer.focus();
  await page.keyboard.press("Enter");
  await expect(trade.locator(".cast")).toBeVisible(); // won or lost, the die is shown
  await screen(page, "trade-die");
  const won = await trade.locator(".cast.success").isVisible();
  await expect(verdict).toHaveText(won ? "Nothing on the scales yet" : "A fair price"); // a no leaves the goods there

  // One roll a day: from now on her price.
  await page.reload();
  await expect(open).toBeVisible();
  await open.click();
  await good("Pilot's Glass").click();
  await expect(verdict).toHaveText(/^You have only \d+ gold, and the price is 30 gold$/);
  await expect(offer).toHaveText("Not enough gold");
  await expect(offer).toBeDisabled();
});

test("an insult closes the door on bargaining for the day", async ({ page, request }) => {
  await meetHesper(page, request);
  await dry(page);
  const { trade, good, get, verdict, offer, open } = parts(page);
  await open.click();

  // More than the party can pay is no insult: only a typed sum is.
  for (const name of ["Climber's Kit", "Tent", "Chain"]) await good(name).click();
  await expect(verdict).toHaveText("You have only 20 gold, and the price is 32 gold");
  await expect(offer).toHaveText("Not enough gold");
  await expect(offer).toBeDisabled();
  for (const _ of [1, 2, 3]) await get.locator(".chip").first().click();

  await trade.getByRole("button", { name: "Bram", exact: true }).first().click();
  await trade.locator(".sheet.right .good.weapon:not([disabled])").first().click();
  await get.getByLabel("Gold you get").fill("40"); // the button changes with the typing, not when the field is left
  await expect(verdict).toHaveText(/gold more than the trader offers: an insult$/);
  await expect(offer).toHaveText("Say it anyway");
  await screen(page, "trade-insult");
  await offer.click();
  await expect(trade.locator('[data-part="mood"]')).toHaveText("cool: marked prices only");
  await expect(trade.locator(".marks .bar")).toHaveText("marked prices only today");
  await expect(verdict).toHaveText("A fair price"); // the sword is still there, for the marked price
});

test("a tab that is behind changes nothing, and shows the counter as it is", async ({ page, request, context }) => {
  await meetHesper(page, request);
  await dry(page);
  const first = parts(page);
  await first.open.click();
  await first.good("Rope").first().click();
  await expect(first.verdict).toHaveText("A fair price");

  const other = await context.newPage();
  await other.goto(page.url());
  const second = parts(other);
  await second.open.click();
  await second.good("Tinderbox").first().click();
  await second.offer.click();
  await expect(second.trade.getByRole("button", { name: "Undo the last deal" })).toBeVisible();

  await first.offer.click();
  await expect(first.verdict).toHaveText("The counter has changed since. This is how it is now.");
  await expect(first.get).toHaveText("Pick from the shelves");
  await expect(first.trade.locator(".holds").last()).toContainText("19 gold");
});

test("on a phone: one page at a time, and everything in reach", async ({ page, request }) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await meetHesper(page, request);
  await dry(page);
  const { trade, good, verdict, offer, open } = parts(page);
  await open.scrollIntoViewIfNeeded();
  await screen(page, "trade-phone-page");
  await open.click();
  await expect(trade.locator(".sheet.right")).toBeHidden();
  await good("Rope").first().click();
  await expect(verdict).toHaveText("A fair price");
  await screen(page, "trade-phone-shelves");
  await trade.getByRole("tab", { name: "Your packs" }).click();
  await expect(trade.locator(".sheet.left")).toBeHidden();
  await trade.getByRole("button", { name: "Bram", exact: true }).first().click();
  await trade.locator(".sheet.right .good.weapon:not([disabled])").first().click();
  await expect(verdict).toHaveText("A fair price");
  await screen(page, "trade-phone-packs");
  const wide = await trade.evaluate((element) => element.scrollWidth > element.clientWidth);
  expect(wide).toBe(false);
  const box = await offer.boundingBox();
  expect(box && box.y + box.height).toBeLessThanOrEqual(812);
  await offer.click();
  await expect(trade.getByRole("button", { name: "Undo the last deal" })).toBeVisible();
});

test("who carries it: apart from the pack in view, a list for six long names, and nothing for one hero", async ({ page, request }) => {
  await meetHesper(page, request);
  await dry(page);
  const { trade, good, open } = parts(page);
  const carriers = trade.getByLabel("Who carries what you get");
  const names = ["Mira Thistledown of the Fens", "Bram Oakenshield", "Tamfred", "Jorla Ironmantle", "Wilhelmina Quickfoot", "Ser Aldous Penhaligon"];
  let heroes = 6;
  await page.route("**/counter", async (route) => {
    const response = await route.fetch();
    const counter = await response.json();
    counter.Packs = names.slice(0, heroes).map((Name, index) => ({ ...counter.Packs[index % 2], Name, Id: index < 2 ? counter.Packs[index].Id : `hero-${index}` }));
    await route.fulfill({ response, json: counter });
  });

  for (const [width, height, name] of [[1440, 900, "desktop"], [375, 812, "phone"]] as const) {
    await page.setViewportSize({ width, height });
    await open.click();
    await carriers.selectOption({ label: names[1] });
    await good("Rope").first().click();
    if (name === "phone") await trade.getByRole("tab", { name: "Your packs" }).click();
    await trade.locator(".hero", { hasText: names[0] }).click();
    await expect(carriers.locator("option:checked")).toHaveText(names[1]);
    await expect(trade.locator('[data-part="gets"]')).toHaveText("worth 1 gold");
    await screen(page, `trade-six-${name}`);
    // The list is not under the worth, and the trays still side by side.
    // Measured at one moment, as the lines above them may still move.
    const clear = () =>
      trade.locator(".half").first().evaluate((half) => {
        const [box, worth] = ["select", '[data-part="gets"]'].map((part) => half.querySelector(part)!.getBoundingClientRect());
        return box!.right <= worth!.left || box!.top >= worth!.bottom - 1 ? "clear" : JSON.stringify({ box, worth });
      });
    await expect.poll(clear).toBe("clear");
    expect((await trade.locator(".sheet.right .goods").boundingBox())!.height).toBeGreaterThan(100); // room to shop
    const apart = () =>
      trade.evaluate((element) => {
        const [get, give] = ["get", "give"].map((part) => element.querySelector(`[data-part="${part}"]`)!.getBoundingClientRect().y);
        return Math.abs(get! - give!);
      });
    await expect.poll(apart).toBeLessThan(2);
    expect(await trade.evaluate((element) => element.scrollWidth > element.clientWidth)).toBe(false);
    await page.keyboard.press("Escape");
  }

  heroes = 1;
  await open.click();
  await expect(trade.getByRole("heading", { name: "Hesper Pell" })).toBeVisible();
  await expect(carriers).toHaveCount(0);
});

test("the page behind the counter stays out of reach as the window goes from wide to narrow and back", async ({ page, request }) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await meetHesper(page, request);
  const { trade, open } = parts(page);
  await open.click();
  await expect(trade).toBeVisible();
  for (const width of [600, 1280]) {
    await page.setViewportSize({ width, height: 720 });
    await expect(page.locator(".masthead")).toHaveJSProperty("inert", true);
  }
  await trade.getByRole("button", { name: "Leave" }).click();
  await expect(page.locator(".masthead")).toHaveJSProperty("inert", false);
});

test("a shop that comes to light after its page puts the button there without a reload", async ({ page, request }) => {
  await page.goto(`/#/${await newStory(request)}`);
  await expect(page.locator("#input")).toBeEnabled({ timeout: 20_000 });
  await write(page, "We stop at Osric Vane's cart");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1", { timeout: 20_000 });
  await expect(page.locator(".trader-here")).toHaveCount(0); // nobody has asked yet
  await expect(page.locator(".trader-here")).toContainText("Osric Vane keeps a shop.", { timeout: 30_000 });
  const { trade, good, open } = parts(page);
  await open.click();
  await expect(trade.getByRole("heading", { name: "Osric Vane" })).toBeVisible();
  await expect(good("Handaxe").first()).toBeVisible();
});

// ---------- The faces at the counter ----------

const stories = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..", ".run", `e2e-stories-${process.env.RPGGEN_E2E_PORT ?? "5081"}`);

/** Portraits of these people lie in the story's folder, as the engraver leaves them. */
function drawPortraits(id: string, ...people: string[]) {
  mkdirSync(path.join(stories, id, "portraits"), { recursive: true });
  for (const person of people) writeFileSync(path.join(stories, id, "portraits", `${person}.png`), face);
}

for (const [device, viewport] of [["desktop", { width: 1440, height: 900 }], ["phone", { width: 375, height: 812 }]] as const) {
  const faces = (page: BrowserPage) => {
    const { trade } = parts(page);
    return {
      keeper: trade.locator('[data-part="cameo"]'),
      hero: (name: string) => trade.locator(".hero", { hasText: name }).locator(".cameo"),
      packs: async () => device === "phone" && (await trade.getByRole("tab", { name: "Your packs" }).click()),
    };
  };

  test(`${device}: a trader without a portrait is painted while the reader looks round, once`, async ({ page, request }) => {
    await page.setViewportSize(viewport);
    let asked = 0;
    page.on("request", (sent) => (asked += sent.url().endsWith("/counter/portrait") ? 1 : 0));
    await meetHesper(page, request);
    const { trade, good, verdict, open } = parts(page);
    await open.click();
    const { keeper, hero, packs } = faces(page);
    await expect(keeper.locator("svg")).toBeVisible();
    await good("Rope").first().click();
    await expect(verdict).toHaveText("A fair price");
    await expect(keeper.locator("img")).toHaveAttribute("src", /portraits\/hesper-pell\.png\?v=/, { timeout: 15_000 });
    await expect(verdict).toHaveText("A fair price"); // what lies on the scales stays
    await packs();
    for (const name of ["Mira", "Bram"]) await expect(hero(name).locator("svg")).toBeVisible(); // only the trader is painted
    await trade.getByRole("button", { name: "Leave" }).click();
    await open.click();
    await expect(keeper.locator("img")).toBeVisible();
    expect(asked).toBe(1);
  });

  test(`${device}: a portrait drawn while the counter is open takes the drawing's place, and stays`, async ({ page, request }) => {
    await page.setViewportSize(viewport);
    // The story as it is while its picture is drawn: first no portraits; what is read later comes once the counter is open, with them.
    let opened = () => {};
    const open = new Promise<void>((resolve) => (opened = resolve));
    let read = 0;
    await page.route(/\/api\/stories\/[^/]+$/, async (route) => {
      if (route.request().method() !== "GET") return route.fallback();
      const response = await route.fetch();
      const view = await response.json();
      if (view.Pages.length === 2) {
        if (read++) await open;
        else [...view.Party, ...view.People].forEach((person: { Portrait?: string }) => delete person.Portrait);
      }
      await route.fulfill({ response, json: view });
    });
    const id = await fork(request, 0);
    drawPortraits(id, "hesper-pell", "mira");
    await page.goto(`/#/${id}`);
    await expect(page.locator("#input")).toBeEnabled();
    await write(page, "We go into Hesper Pell's shop");
    const { good, slider, trade, verdict } = parts(page);
    await parts(page).open.click();
    const { keeper, hero, packs } = faces(page);
    await expect(keeper.locator("svg")).toBeVisible();
    await trade.evaluate((screen) => Promise.all(screen.getAnimations().map((animation) => animation.finished))); // the screen has come in
    const before = await keeper.boundingBox();
    opened();
    await expect(keeper.locator("img")).toHaveAttribute("src", new RegExp(`^/story-files/${id}/portraits/hesper-pell\\.png\\?v=`));
    expect(await keeper.boundingBox()).toEqual(before);

    // The same picture through a press and the slider, which draw the rest anew.
    const image = await keeper.locator("img").elementHandle();
    await good("Rope").first().click();
    await expect(verdict).toHaveText("A fair price"); // the slider can be moved now
    await slider.press("ArrowRight");
    await expect(verdict).not.toHaveText("A fair price");
    expect(await keeper.locator("img").evaluate((now, then) => now === then, image)).toBe(true);

    await packs();
    await expect(hero("Mira").locator("img")).toHaveAttribute("src", /portraits\/mira\.png\?v=/);
    await expect(hero("Bram").locator("svg")).toBeVisible(); // nobody has drawn him yet
    await trade.getByRole("button", { name: "Bram", exact: true }).first().click();
    await expect(hero("Mira").locator("img")).toBeVisible();
  });
}

test("a trader whose counter is left before the painter begins is not painted", async ({ page, request }) => {
  await meetHesper(page, request);
  const { trade, open } = parts(page);
  const id = page.url().split("#/")[1]!.split("/")[0]!;
  await open.click();
  await expect(trade).toBeVisible();
  await trade.getByRole("button", { name: "Leave" }).click();
  const finished = async () => !(await (await request.get(`/api/stories/${id}`)).json()).Unfinished;
  await expect.poll(finished, { timeout: 15_000 }).toBe(true);
  await page.waitForTimeout(3_500); // longer than the fake painter takes
  expect(existsSync(path.join(stories, id, "portraits", "hesper-pell.png"))).toBe(false);
});

test("no moves are suggested behind the counter, where a portrait may be painted", async ({ page, request }) => {
  await meetHesper(page, request);
  await dry(page);
  await page.getByRole("button", { name: "Settings" }).click();
  await page.getByLabel("Offer three moves when I pause").check();
  await page.keyboard.press("Escape");
  let asked = 0;
  page.on("request", (sent) => (asked += sent.url().endsWith("/suggestions") ? 1 : 0));
  const { trade, open } = parts(page);
  await open.click();
  await expect(trade).toBeVisible();
  await page.waitForTimeout(7_000); // longer than the pause before they are asked for
  expect(asked).toBe(0);
  await trade.getByRole("button", { name: "Leave" }).click();
  await expect.poll(() => asked, { timeout: 10_000 }).toBe(1);
});

test("with pictures off the drawing stays, and nobody is asked to paint", async ({ page, request }) => {
  let asked = false;
  page.on("request", (sent) => (asked ||= sent.url().endsWith("/counter/portrait")));
  const off = (view: any) => (view.Draws = false);
  (await changing(page, request, off, off))();
  await write(page, "We go into Hesper Pell's shop");
  const { trade, open } = parts(page);
  await open.click();
  await dry(page);
  await expect(trade.locator('[data-part="cameo"] svg')).toBeVisible();
  await expect(trade.locator("img:not(.item-picture)")).toHaveCount(0);
  expect(asked).toBe(false);
});

/** A story of its own, whose reader sees `first` made of it with Hesper there, and `later` once `opened` is called. */
async function changing(page: BrowserPage, request: APIRequestContext, first: (view: any) => void, later: (view: any) => void, before = async (_: string) => {}) {
  let opened = () => {};
  const open = new Promise<void>((resolve) => (opened = resolve));
  let read = 0;
  await page.route(/\/api\/stories\/[^/]+$/, async (route) => {
    if (route.request().method() !== "GET") return route.fallback();
    const response = await route.fetch();
    const view = await response.json();
    if (view.Pages.length === 2) {
      if (read++) await open.then(() => later(view));
      else first(view);
    }
    await route.fulfill({ response, json: view });
  });
  const id = await fork(request, 0);
  await before(id);
  await page.goto(`/#/${id}`);
  await expect(page.locator("#input")).toBeEnabled();
  return opened;
}

const hesper = (view: any) => view.People.find((person: { Id: string }) => person.Id === "hesper-pell");

test("an older portrait that loads late does not take the newer one's place", async ({ page, request }) => {
  const portrait = (name: string) => (view: any) => (hesper(view).Portrait = `portraits/${name}.png`);
  let release = () => {};
  const held = new Promise<void>((resolve) => (release = resolve));
  await page.route("**/portraits/older.png*", (route) => held.then(() => route.fulfill({ contentType: "image/png", body: face })));
  await page.route("**/portraits/newer.png*", (route) => route.fulfill({ contentType: "image/png", body: face }));
  const opened = await changing(page, request, portrait("older"), portrait("newer"));
  await write(page, "We go into Hesper Pell's shop");
  const { trade, open } = parts(page);
  await open.click();
  opened();
  const image = trade.locator('[data-part="cameo"] img');
  await expect(image).toHaveAttribute("src", /newer/);
  const late = page.waitForResponse(/older\.png/);
  release();
  await (await late).finished();
  await page.waitForTimeout(300); // it is loaded by now
  await expect(image).toHaveAttribute("src", /newer/);
});

test("a tab reloaded while the picture is drawn shows the portraits at the counter too", async ({ page, request }) => {
  const drying = (view: any) => (view.Unfinished = true); // all the while: only the picture has come
  const opened = await changing(
    page,
    request,
    (view) => {
      drying(view);
      delete view.Pages[1].Image;
      delete hesper(view).Portrait;
    },
    (view) => {
      drying(view);
      view.Pages[1].Image = "pages/1.png";
      hesper(view).Portrait = "portraits/hesper-pell.png";
    },
    async (id) => {
      drawPortraits(id, "hesper-pell");
      const turn = await request.post(`/api/stories/${id}/turns`, { data: { Input: "We go into Hesper Pell's shop" } });
      expect(turn.ok()).toBeTruthy();
      await turn.body();
    },
  );
  const { trade, open } = parts(page);
  await open.click();
  await expect(trade.locator('[data-part="cameo"] svg')).toBeVisible();
  opened();
  await expect(trade.locator('[data-part="cameo"] img')).toHaveAttribute("src", /hesper-pell/);
});
