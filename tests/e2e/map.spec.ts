// The book's map (#340) behind the Map ribbon, against the fake engine: what is drawn, a place's slip, and setting out.
import { expect, test } from "@playwright/test";
import type { Page as BrowserPage } from "@playwright/test";
import { changeStory, fork, newStory, open, quill, shot, story, viewOf, write } from "./helpers.js";

const panel = (page: BrowserPage) => page.locator("#panel");

async function openMap(page: BrowserPage, id: string) {
  await open(page, `/#/${id}`);
  await page.getByRole("button", { name: "Map", exact: true }).click();
  await expect(panel(page).locator(".map-sheet")).toBeVisible();
}

/** No two names touch, and the party's figures stand on none. */
async function clear(page: BrowserPage) {
  const touching = await panel(page).evaluate((element) => {
    const boxes = [...element.querySelectorAll(".map-label:not([font-size]), .map-party")].map((one) => one.getBoundingClientRect());
    return boxes.flatMap((one, index) =>
      boxes.slice(index + 1).filter((other) => one.left < other.right && other.left < one.right && one.top < other.bottom && other.top < one.bottom),
    ).length;
  });
  expect(touching).toBe(0);
}

test("the map shows where the party has been, and a slip tells of a place", async ({ page }) => {
  await openMap(page, story);
  const map = panel(page);
  await expect(map.locator(".map-title")).toHaveText("The Silver Compass");
  await expect(map.locator(".map-spot")).toHaveCount(2);
  await expect(map.locator(".map-spot.here")).toHaveCount(1);
  await expect(map.locator(".map-road.walked")).toHaveCount(1);
  await expect(map.locator(".map-party")).toHaveCount(1);
  await clear(page);

  const slip = map.locator(".map-slip");
  await expect(slip).toBeHidden();
  await map.locator(".map-spot:not(.here)").click();
  await expect(slip.locator(".map-slip-name")).toBeVisible();
  await expect(slip.locator(".map-when")).toHaveText("We were here from the opening to page 1");
  await expect(slip.locator(".map-ways li")).not.toHaveCount(0);
  await expect(slip.locator(".map-go")).toHaveText("Go back there");

  // The place the party is at offers no way to itself.
  await map.locator(".map-spot.here").click();
  await expect(slip.locator(".map-when")).toContainText("We are here");
  await expect(slip.locator(".map-go")).toHaveCount(0);

  // A page number opens that page.
  await slip.locator(".map-page").first().click();
  await expect(map).toBeHidden();
});

test("the map by keyboard: Enter opens a slip, Escape puts it away, then the map", async ({ page }) => {
  await openMap(page, story);
  const other = panel(page).locator(".map-spot:not(.here)");
  await other.focus();
  await page.keyboard.press("Enter");
  await expect(panel(page).locator(".map-go")).toBeFocused();
  await page.keyboard.press("Escape");
  await expect(panel(page).locator(".map-slip")).toBeHidden();
  await expect(other).toBeFocused();
  await page.keyboard.press("Escape");
  await expect(panel(page)).toBeHidden();
});

test("Go back there takes a turn", async ({ page, request }) => {
  const id = await fork(request, 0);
  await (await request.post(`/api/stories/${id}/turns`, { data: { Input: "We walk along the shore to the old ferry landing." } })).body();

  await openMap(page, id);
  await panel(page).locator(".map-spot.visited:not(.here)").click();
  const name = await panel(page).locator(".map-slip-name").textContent();
  await panel(page).locator(".map-go").click();
  await expect(panel(page)).toBeHidden();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  const view = await viewOf<{ Pages: { Input: string }[] }>(request, id);
  expect(view.Pages.at(-1)!.Input).toBe(`We go back to ${name}.`);
});

// #589, docs/design/already-there.md.
test("We are already there sets the place, on the map or by a line to the DM, with no page", async ({ page, request }) => {
  const id = await fork(request, 0);
  await (await request.post(`/api/stories/${id}/turns`, { data: { Input: "We walk along the shore to the old ferry landing." } })).body();
  const places = async () => (await viewOf<{ Clock: string; Pages: unknown[]; Map: { Places: { Name: string; Here: boolean }[] } }>(request, id));
  const here = async () => (await places()).Map.Places.find((place) => place.Here)?.Name;
  const before = await places();
  expect(await here()).toBe("Old Ferry Landing");

  await openMap(page, id);
  const slip = panel(page).locator(".map-slip");
  await panel(page).locator(".map-spot.here").click();
  await expect(slip.locator(".map-already")).toHaveCount(0);
  await panel(page).locator(".map-spot.visited:not(.here)").click();
  await expect(slip.locator(".map-already")).toHaveText("We are already there");
  await shot(page, "already-there-slip", 600);
  await slip.locator(".map-already").click();
  await expect(panel(page)).toBeHidden();
  const answer = page.locator("#table-talk .table-talk-item:not(.pending) .table-talk-answer").first();
  await expect(answer).toContainText("You are at Cliff Foot, then.");
  await shot(page, "already-there-answer", 600);
  expect(await here()).toBe("Cliff Foot");

  // Back by a line to the DM, on a phone.
  await page.setViewportSize({ width: 390, height: 844 });
  await write(page, "GM, we are already at the landing.");
  await expect(answer).toContainText("You are at Old Ferry Landing, then.");
  await expect(quill(page)).toHaveValue("");
  await expect(answer).toBeInViewport();
  await shot(page, "already-there-phone", 600);
  expect(await here()).toBe("Old Ferry Landing");
  const after = await places();
  expect([after.Pages.length, after.Clock]).toEqual([before.Pages.length, before.Clock]);

  // The map was drawn again: the same press goes the other way.
  await page.getByRole("button", { name: "Map", exact: true }).click();
  await panel(page).locator(".map-spot.visited:not(.here)").click();
  await slip.locator(".map-already").scrollIntoViewIfNeeded();
  await shot(page, "already-there-phone-slip", 600);
  await slip.locator(".map-already").click();
  await expect(answer).toContainText("You are at Cliff Foot, then.");
  await expect(answer).toBeInViewport();
});

test("the map and the button under a stopped page send the place itself, not only its name (#348)", async ({ page }) => {
  await changeStory(page, (view) => {
    view.Going = { Id: "far-mill", Name: "Far Mill" };
  });
  const sent: { Input: string; Toward?: string }[] = [];
  await page.route(`**/api/stories/${story}/turns`, (route) => { sent.push(route.request().postDataJSON()); return route.abort(); });

  await openMap(page, story);
  const place = panel(page).locator(".map-spot.visited:not(.here)");
  await place.click();
  const name = await panel(page).locator(".map-slip-name").textContent();
  await panel(page).locator(".map-go").click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).toMatchObject({ Input: `We go back to ${name}.`, Toward: expect.any(String) });

  await page.reload();
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await expect(page.locator(".going-on")).toContainText("On the road to Far Mill");
  await page.locator(".going-on").getByRole("button", { name: "Go on" }).click();
  await expect.poll(() => sent.length).toBe(2);
  expect(sent[1]).toMatchObject({ Input: "We go on to Far Mill.", Toward: "far-mill" });
});

test("robbers who ask for gold: the button under the page pays it (#531)", async ({ page }) => {
  await changeStory(page, (view) => {
    view.Demand = { By: "Rask", Sum: "13 gold" };
  });
  const sent: { Input: string }[] = [];
  await page.route(`**/api/stories/${story}/turns`, (route) => { sent.push(route.request().postDataJSON()); return route.abort(); });
  // This story has no fight, so the server would refuse the command.
  await page.route(`**/api/stories/${story}/commands/check`, (route) => route.fulfill({ status: 204 }));
  await open(page, `/#/${story}`);
  await expect(page.locator(".ransom")).toHaveText("Rask asks for 13 gold. Pay, and the robbers leave.Pay");
  await shot(page, "ransom");
  await page.locator(".ransom").getByRole("button", { name: "Pay" }).click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).toMatchObject({ Input: "/pay" });
});

test("the way on stays under the page after its last steps (#479)", async ({ page, request }) => {
  const id = await fork(request, 0);
  await page.route(`**/api/stories/${id}`, async (route) => {
    const response = await route.fetch();
    await route.fulfill({ response, json: { ...(await response.json()), Going: { Id: "far-mill", Name: "Far Mill" } } });
  });
  await page.goto(`/#/${id}`);
  await expect(page.locator("#input")).toBeEnabled();
  const written = page.waitForResponse((response) => response.url().endsWith("/turns"));
  await write(page, "We look about");
  await (await written).finished();
  await expect(page.locator("#undo")).toBeVisible(); // the last steps are over
  await page.waitForTimeout(1000); // and what they changed is drawn
  await expect(page.locator(".going-on")).toContainText("On the road to Far Mill");
});

test("a journey left while it was written is still one when its kept words are sent again (#348)", async ({ page }) => {
  const sent: { Input: string; Toward?: string }[] = [];
  await page.route(`**/api/stories/${story}/turns`, (route) => { sent.push(route.request().postDataJSON()); if (sent.length > 1) return route.abort(); });

  await openMap(page, story);
  await panel(page).locator(".map-spot.visited:not(.here)").click();
  await panel(page).locator(".map-go").click();
  await expect.poll(() => sent.length).toBe(1);

  await page.reload();
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await expect(page.locator("#input")).toHaveValue(sent[0]!.Input);
  await page.reload(); // once more before they are sent (#479)
  await expect(page.locator("#input")).toHaveValue(sent[0]!.Input);
  await page.locator("#input").press("Enter");
  await expect.poll(() => sent.length).toBe(2);
  expect(sent[1]).toMatchObject({ Input: sent[0]!.Input, Toward: sent[0]!.Toward });

  // That try failed too: the words are still there, and still a journey.
  await expect(page.locator("#book")).toHaveAttribute("data-state", "still");
  await expect(page.locator("#input")).toBeEnabled();
  await expect(page.locator("#input")).toHaveValue(sent[0]!.Input);
  await page.locator("#input").press("Enter");
  await expect.poll(() => sent.length).toBe(3);
  expect(sent[2]).toMatchObject({ Toward: sent[0]!.Toward });
});

test("where the way has miles, Go back there is a page of its own: the journey (#348)", async ({ page, request }) => {
  const id = await newStory(request);
  await (await request.post(`/api/stories/${id}/turns`, { data: { Input: "We walk to the old ferry landing and read the milestones." } })).body();

  // The dice choose an arrival, a night on the way or a meeting, each told in many ways: the page's record says that it
  // was a journey, not its words (JourneyStepTests holds every journey to that event).
  const marched = async () => (await (await request.get(`/api/stories/${id}/screen`)).text()).includes("has marched");
  expect(await marched()).toBe(false);

  await openMap(page, id);
  await panel(page).locator(".map-spot.visited:not(.here)").click();
  await expect(panel(page).locator(".map-far")).toHaveText("A few hours on foot. Anything may happen.");
  await panel(page).locator(".map-go").click();
  await expect(page.locator("#book")).toHaveAttribute("data-page", "2");
  await expect(page.locator("#right-page .live")).toHaveCount(0);
  expect(await marched()).toBe(true);

  // Most arrive; one that the road stops offers to go on.
  const view = await viewOf<{ Going?: { Name: string } }>(request, id);
  await expect(page.locator(".going-on")).toHaveCount(view.Going ? 1 : 0);
});

test("a place next door that no page has named is on the map, and the party may go there (#536)", async ({ page, request }) => {
  const id = await newStory(request);
  await (await request.post(`/api/stories/${id}/turns`, { data: { Input: "We smell tar smoke and look about." } })).body();

  await openMap(page, id);
  await shot(page, "map-next-door", 600);
  const shed = panel(page).locator(".map-spot.sight", { hasText: "The Tar Shed" });
  await expect(shed).toHaveCount(1);
  await clear(page);
  await shed.click();
  const slip = panel(page).locator(".map-slip");
  await expect(slip.locator(".map-when")).toHaveText("We have not been there");
  await expect(slip.locator(".map-what")).toHaveCount(0);
  await expect(slip.locator(".map-go")).toHaveText("Go there");
  await shot(page, "map-next-door-slip", 300);

  // What it is to the story is told nowhere.
  expect(JSON.stringify(await viewOf(request, id))).not.toContain("lamp oil is hidden");

  await slip.locator(".map-go").click();
  await expect(panel(page)).toBeHidden();
  await expect.poll(async () => (await viewOf<{ Pages: { Input: string }[] }>(request, id)).Pages.at(-1)!.Input).toBe("We go to The Tar Shed.");
});

test("what the steps after a page made is on the map without another page or a reload (#582)", async ({ page, request }) => {
  const id = await newStory(request);
  await open(page, `/#/${id}`);
  await write(page, "We smell tar smoke and look about.");
  await expect(page.locator("#book")).toHaveAttribute("data-page", "1");
  await page.getByRole("button", { name: "Map", exact: true }).click();
  await expect(panel(page).locator(".map-spot.sight", { hasText: "The Tar Shed" })).toHaveCount(1);
});

test("a place that no way on the map leads to says so in whole words (#582)", async ({ page }) => {
  await changeStory(page, (view) => {
    for (const place of view.Map.Places) if (place.Here) place.Ways = [];
    Object.assign(view.Map.Places.find((place) => !place.Here && place.At)!, { State: "sight", SetOut: false, Description: "", Ways: [], Pages: [] });
  });
  await openMap(page, story);
  await panel(page).locator(".map-spot:not(.here)").click();
  await expect(panel(page).locator(".map-barred")).toHaveText("We cannot set out for it now.");
});

test("on a phone the sheet slides, with the slip under it", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await openMap(page, story);
  const map = panel(page);
  await expect(map.locator(".map-slip .map-when")).toContainText("We are here");
  await expect(map.locator(".map-spot.here")).toBeInViewport();
  const [pane, slip] = await Promise.all([map.locator(".map-pane").boundingBox(), map.locator(".map-slip").boundingBox()]);
  expect(slip!.y).toBeGreaterThanOrEqual(pane!.y + pane!.height - 1);
  await clear(page);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
});

test("a map of two sheets: the reader turns between them, and a way leads from one to the other", async ({ page }) => {
  // The fake story knows two places: the server's answer is changed so that the other one stands on a second sheet.
  await changeStory(page, (view) => {
    view.Map.Places.find((place: { Here: boolean }) => !place.Here).At.Sheet = 2;
    view.Map.Roads = [];
  });
  await openMap(page, story);
  const map = panel(page);
  await expect(map.locator(".map-which")).toHaveText("Sheet 1 of 2");
  await expect(map.locator(".map-spot")).toHaveCount(1);
  await expect(map.locator(".map-party")).toHaveCount(1);
  await expect(map.locator(".map-turn.back")).toBeHidden();

  await map.locator(".map-turn.on").click();
  await expect(map.locator(".map-which")).toHaveText("Sheet 2 of 2");
  await expect(map.locator(".map-spot:not(.here)")).toHaveCount(1);
  await expect(map.locator(".map-party")).toHaveCount(0);
  await expect(map.locator(".map-turn.on")).toBeHidden();
  await expect(map.locator(".map-turn.back")).toBeFocused();

  // The end of a way on a slip opens that place, on its own sheet.
  await map.locator(".map-spot").click();
  await map.locator(".map-ways .map-page").first().click();
  await expect(map.locator(".map-which")).toHaveText("Sheet 1 of 2");
  await expect(map.locator(".map-slip .map-when")).toContainText("We are here");
});

test("the first way to another region says how many days it takes, and sets out at once (#365)", async ({ page }) => {
  await changeStory(page, (view) => {
    const [here, there] = [true, false].map((at) => view.Map.Places.find((place: { Here: boolean }) => place.Here === at));
    there.At = { Sheet: 2, X: 640, Y: 470 };
    there.SetOut = true;
    there.FarOff = "four days on foot";
    there.MayBeStopped = true;
    view.Map.Roads = [];
    view.Map.Regions = [{ Sheet: 1, Name: "The Low Country" }, { Sheet: 2, Name: "The High Moors" }];
    view.Map.Leaving = [{ From: here.Id, Region: "The High Moors" }];
  });
  await openMap(page, story);
  const map = panel(page);
  await expect(map.locator(".map-title")).toHaveText("The Low Country");
  await expect(map.locator(".map-away")).toHaveText("to the High Moors");
  await map.locator(".map-turn.on").click();
  await expect(map.locator(".map-title")).toHaveText("The High Moors");

  let turns = 0;
  await page.route(`**/api/stories/${story}/turns`, (route) => { turns++; return route.abort(); });
  await map.locator(".map-spot").click();
  await expect(map.locator(".map-far")).toHaveText("Four days on foot. Anything may happen.");
  await shot(page, "map-slip-days", 400);
  await map.locator(".map-slip .map-go").click();
  await expect.poll(() => turns).toBe(1);
});

test("a place is drawn by its kind, two under the ground are joined by a passage, and an unknown one keeps the plain mark", async ({ page }) => {
  let kind: string | undefined = "under";
  await changeStory(page, (view) => {
    for (const place of view.Map.Places) place.Kind = kind;
  });
  await openMap(page, story);
  await expect(panel(page).locator(".map-passage.floor")).toHaveCount(1);
  const marks = await panel(page).locator(".map-mark").count();
  expect(marks, "the two marks of the title's key only").toBe(2);

  kind = undefined;
  await page.reload();
  await openMap(page, story);
  await expect(panel(page).locator(".map-passage")).toHaveCount(0);
  await expect(panel(page).locator(".map-mark")).toHaveCount(4);
});

test("a way that is shut has a bar on the map, and its place says what is seen there and has no button (#567)", async ({ page }) => {
  const seen = "Black water stands on the steps.";
  await changeStory(page, (view) => {
    const here = view.Map.Places.find((place) => place.Here)!;
    const other = view.Map.Places.find((place) => !place.Here && place.At)!;
    for (const way of here.Ways) if (way.To === other.Id) way.Shut = seen;
    for (const road of view.Map.Roads) road.Shut = true;
    Object.assign(other, { State: "sight", SetOut: false, Description: "", Ways: [], Pages: [] });
  });
  await openMap(page, story);
  await expect(panel(page).locator(".map-bar")).toHaveCount(1);
  await panel(page).locator(".map-spot.here").click();
  await expect(panel(page).locator(".map-ways")).toContainText("(shut)");
  await panel(page).locator(".map-spot:not(.here)").click();
  await expect(panel(page).locator(".map-barred")).toContainText(`is shut. ${seen}`);
  await expect(panel(page).locator(".map-go")).toHaveCount(0);
  await clear(page);
  await shot(page, "map-shut-way");
});

test("a shut way is the reason only when no other way leads there, and is named for a place beyond it", async ({ page }) => {
  let hasOther = true;
  await changeStory(page, (view) => {
    const here = view.Map.Places.find((place) => place.Here)!;
    const near = view.Map.Places.find((place) => !place.Here && place.At)!;
    const far = { ...near, Id: "far-place", Name: "The Far Place", At: { ...near.At, X: 640, Y: 470 } };
    view.Map.Places.push(far);
    here.Ways = [
      { Label: "down", To: near.Id, ToName: near.Name, Shut: "Black water stands on the steps." },
      ...(hasOther ? [{ Label: "round", To: near.Id, ToName: near.Name }] : []),
    ];
    Object.assign(near, { SetOut: false, Ways: [{ Label: "on", To: far.Id, ToName: far.Name }] });
    Object.assign(far, { State: "visited", SetOut: false, Ways: [] });
  });
  await openMap(page, story);
  const spots = panel(page).locator(".map-spot:not(.here)");
  await spots.first().click();
  await expect(panel(page).locator(".map-barred")).toHaveText("We cannot set out for it now.");
  hasOther = false;
  await page.reload();
  await openMap(page, story);
  await spots.first().click();
  await expect(panel(page).locator(".map-barred")).toContainText("is shut. Black water");
  await spots.nth(1).click();
  await expect(panel(page).locator(".map-barred")).toHaveText("The way there is shut.");
});
