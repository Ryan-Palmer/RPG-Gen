// The character library (#330), against the fake engine: make, change, copy and delete someone; keep a hero of a story and
// begin another tale with them; a file dropped in, good or bad. Everyone here is made up.
// With RPGGEN_SCREENS=1, screenshots go to tests/e2e/screens/.
import { expect, test } from "@playwright/test";
import type { APIRequestContext, Page as BrowserPage } from "@playwright/test";
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { face, fillWorld, open, shot, tamsin, viewOf, writeOwn } from "./helpers.js";

const run = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..", ".run");
const port = process.env.RPGGEN_E2E_PORT ?? "5081";
const folder = path.join(run, `e2e-characters-${port}`);
const stories = path.join(run, `e2e-stories-${port}`);
const phone = { width: 390, height: 844 };

interface Member {
  Id: string;
  Name: string;
  Pronouns?: string;
  Concept: string;
  Visual: string;
  ClassName: string;
  Level: number;
  Purse: number;
  Abilities: { Key: string; Score: number }[];
  Skills: { Name: string; Bonus: number; Expertise: boolean }[];
}


const drop = (name: string, text: string) => {
  mkdirSync(folder, { recursive: true });
  writeFileSync(path.join(folder, name), text);
};

const partyOf = async (request: APIRequestContext, id: string) =>
  (await viewOf<{ Party: Member[] }>(request, id)).Party;

async function openCharacters(page: BrowserPage) {
  await page.locator("#library").click();
  await page.locator("[data-characters]").click();
  await expect(page.locator(".characters")).toBeVisible();
}

/** Nothing in the panel is wider than it. */
const fits = async (page: BrowserPage) =>
  expect(await page.locator("#panel-body").evaluate((body) => body.scrollWidth - body.clientWidth)).toBeLessThanOrEqual(0);

const someone = (page: BrowserPage, id: string) => page.locator(`[data-character="${id}"]`);

test.beforeEach(async ({ page }) => {
  rmSync(folder, { recursive: true, force: true });
  mkdirSync(folder, { recursive: true });
  await open(page);
});

test("the form shows the portrait, sketches a changed look, and only a save keeps it", async ({ page }) => {
  rmSync(path.join(run, "fake-sketches"), { recursive: true, force: true }); // one kept from a run before would not be painted
  await openCharacters(page);
  await page.getByRole("button", { name: "Make a character" }).click();
  const picture = page.locator(".library-sitting .portrait");
  const image = picture.locator("img");
  const looks = page.locator(".characters [name=looks]");
  const leave = () => page.locator(".characters [name=talk]").focus();
  const sketch = /\/api\/characters\/sketches\/[0-9a-f]{16}\.png$/;
  await expect(picture).toBeVisible();
  await expect(image).toHaveCount(0);

  await page.locator(".characters [name=name]").fill("Odo Marsh");
  await page.locator(".characters [name=pronouns]").selectOption("He"); // no looks yet: nothing to paint
  await looks.fill("a stout old man with flour on his sleeves");
  await leave();
  await expect(page.locator(".characters-status")).toHaveText("Painting...");
  await expect(image).toHaveAttribute("src", sketch);
  await expect(page.locator(".characters-status")).toHaveText("");
  await page.locator("#panel-body").evaluate((body) => (body.scrollTop = 0)); // the picture is at the head
  await shot(page, "characters-sketch");
  await page.setViewportSize(phone);
  await fits(page);
  await page.locator("#panel-body").evaluate((body) => (body.scrollTop = 0));
  await shot(page, "characters-sketch-phone");
  await page.setViewportSize({ width: 1280, height: 720 });

  await page.locator(".characters select[name=class]").selectOption("cleric");
  await page.locator(".characters .skills-choice input").nth(0).check();
  await page.locator(".characters .skills-choice input").nth(1).check();
  await page.getByRole("button", { name: "Save" }).click();
  // Its portrait is there with the save: nothing is waited for.
  const inList = someone(page, "odo-marsh").locator(".portrait img");
  await expect(inList).toHaveAttribute("src", /\/character-files\/odo-marsh\.png/, { timeout: 1000 });
  const saved = (await inList.getAttribute("src")) ?? "";

  await someone(page, "odo-marsh").getByRole("button", { name: "Edit" }).click();
  await expect(image).toHaveAttribute("src", saved);
  await looks.fill("a thin young man in a red coat");
  await leave();
  await expect(image).toHaveAttribute("src", sketch);
  await looks.fill("a stout old man with flour on his sleeves");
  await leave();
  await expect(image).toHaveAttribute("src", saved); // back to their own: nothing is painted
  await looks.fill("a thin young man in a blue coat");
  await leave();
  await expect(image).toHaveAttribute("src", sketch);
  page.once("dialog", (dialog) => void dialog.accept());
  await page.locator("#panel-back").click();
  await expect(inList).toHaveAttribute("src", saved);

  // A changed look of somebody who is there: saved, its sketch takes the old portrait's place at once.
  await someone(page, "odo-marsh").getByRole("button", { name: "Edit" }).click();
  await looks.fill("a thin young man in a green coat");
  await leave();
  await expect(image).toHaveAttribute("src", sketch);
  await page.getByRole("button", { name: "Save" }).click();
  await expect(inList).not.toHaveAttribute("src", saved, { timeout: 1000 });
  await expect(inList).toHaveAttribute("src", /\/character-files\/odo-marsh\.png/, { timeout: 1000 });
  const changed = (await inList.getAttribute("src")) ?? "";

  await someone(page, "odo-marsh").getByRole("button", { name: "Edit" }).click();
  await page.route("**/api/characters/sketch", (route) => route.fulfill({ status: 503, json: { error: "no" } }));
  await looks.fill("a bald man");
  await leave();
  await expect(page.locator(".characters-status")).toHaveText("No picture just now.");
  await expect(image).toHaveAttribute("src", changed);
  await expect(page.getByRole("button", { name: "Save" })).toBeEnabled();
});

test("someone is made, changed, copied and deleted, by the new-story form's rules", async ({ page }) => {
  await openCharacters(page);
  await expect(page.locator(".characters .panel-empty")).toContainText("Nobody yet");
  await page.getByRole("button", { name: "Make a character" }).click();
  await page.locator(".characters [name=name]").fill("Odo Marsh");
  await page.locator(".characters [name=name]").press("Enter"); // on to the next field, not saved
  await expect(page.locator(".characters [name=concept]")).toBeFocused();
  await page.locator(".characters [name=concept]").fill("a miller who hears the river talk");
  await page.getByRole("button", { name: "Save" }).click();
  await expect(page.locator(".characters .wizard-errors li").filter({ hasText: "looks are empty" })).toHaveCount(1);
  await expect(page.locator(".characters .wizard-errors li").filter({ hasText: "choose their pronouns" })).toHaveCount(1);
  await page.locator(".characters [name=pronouns]").selectOption("He");
  await page.locator(".characters [name=looks]").fill("a stout old man with a white beard and flour on his sleeves");
  await page.locator(".characters select[name=class]").selectOption("cleric");
  await page.locator(".characters .skills-choice input").nth(0).check();
  await page.locator(".characters .skills-choice input").nth(1).check();

  // The form is kept while it is open, whatever else is looked at.
  await page.locator("#panel-close").click();
  await openCharacters(page);
  await expect(page.locator(".characters [name=name]")).toHaveValue("Odo Marsh");
  await shot(page, "characters-form");
  await page.getByRole("button", { name: "Save" }).click();
  await expect(someone(page, "odo-marsh")).toContainText("Cleric, he/him");
  await expect(page.locator(".characters-status")).toHaveText("Odo Marsh is in the library.");
  await expect(page.locator(".characters .panel-title")).toBeFocused();

  await someone(page, "odo-marsh").getByRole("button", { name: "Edit" }).click();
  await expect(page.locator(".characters .skills-choice input:checked")).toHaveCount(2);
  await expect(page.locator(".characters [name=pronouns]")).toHaveValue("He");
  await page.locator(".characters [name=pronouns]").selectOption("They");
  await page.locator(".characters [name=concept]").fill("a miller who no longer listens to the river");
  await page.locator(".characters [name=talk]").fill("Slowly, with his eyes shut.");
  await page.locator(".characters [name=voice]").fill("a deep, sleepy voice");
  await page.getByRole("button", { name: "Save" }).click();
  await expect(someone(page, "odo-marsh")).toContainText("no longer listens");
  await expect(someone(page, "odo-marsh")).toContainText("Slowly, with his eyes shut.");
  await expect(someone(page, "odo-marsh")).toContainText("Sounds: a deep, sleepy voice");

  await someone(page, "odo-marsh").getByRole("button", { name: "Copy" }).click();
  await expect(someone(page, "odo-marsh-copy")).toContainText("Odo Marsh (copy)");
  await expect(someone(page, "odo-marsh-copy")).toContainText("Cleric, they/them");

  // Deleting asks first, and a no keeps them.
  page.once("dialog", (dialog) => void dialog.dismiss());
  await someone(page, "odo-marsh").getByRole("button", { name: "Delete" }).click();
  await expect(someone(page, "odo-marsh")).toBeVisible();
  expect(existsSync(path.join(folder, "odo-marsh.json"))).toBe(true);
  page.once("dialog", (dialog) => void dialog.accept());
  await someone(page, "odo-marsh").getByRole("button", { name: "Delete" }).click();
  await expect(someone(page, "odo-marsh")).toHaveCount(0);
  await expect(someone(page, "odo-marsh-copy")).toBeVisible();
  expect(existsSync(path.join(folder, "odo-marsh.json"))).toBe(false);
});

test("a file dropped into the folder appears; one that breaks a rule says what to mend; a bad one is told and left", async ({ page }) => {
  await openCharacters(page);
  drop("The Ferrywoman.json", JSON.stringify(tamsin));
  drop("strong.json", JSON.stringify({ Hero: { ...tamsin.Hero, Name: "Brawny Bess", Array: { ...tamsin.Hero.Array, Str: 30 } } }));
  drop("older.json", JSON.stringify({ Hero: { ...tamsin.Hero, Name: "Old Wick", Pronouns: undefined } }));
  drop("broken.json", '{ "Hero": ');
  await openCharacters(page);
  await expect(someone(page, "The Ferrywoman")).toContainText("Tamsin Reed");
  await expect(someone(page, "The Ferrywoman").locator(".library-mend")).toHaveCount(0);
  await expect(someone(page, "older")).toContainText("Fighter, pronouns not chosen yet");
  await expect(someone(page, "older").locator(".library-mend")).toHaveCount(0);
  await expect(someone(page, "strong").locator(".library-mend")).toContainText("Standard Array");
  await expect(page.locator(".library-unread li")).toHaveText([/^broken\.json: /]);
  await shot(page, "characters-library");
  await page.setViewportSize(phone);
  await shot(page, "characters-library-phone");
  await fits(page);
  expect(readFileSync(path.join(folder, "broken.json"), "utf8")).toBe('{ "Hero": ');

  // Mended in the form, which offers only what the rules allow.
  await someone(page, "strong").getByRole("button", { name: "Edit" }).click();
  await shot(page, "characters-form-phone");
  await fits(page);
  await page.getByRole("button", { name: "Save" }).click();
  await expect(someone(page, "strong")).toBeVisible();
  await expect(page.locator(".library-mend")).toHaveCount(0);
});

test("whoever has no portrait is painted while the page is open, and keeps the rest of their file (#634)", async ({ page }) => {
  drop("tamsin.json", JSON.stringify({ ...tamsin, Notes: "a hand's own" }));
  drop("odo.json", JSON.stringify({ Hero: { ...tamsin.Hero, Name: "Odo Marsh", Looks: "a stout old man with a white beard" } }));
  await openCharacters(page);
  await expect(someone(page, "tamsin").locator(".portrait-initial")).toHaveText("T");
  await someone(page, "odo").getByRole("button", { name: "Edit" }).focus();
  for (const id of ["tamsin", "odo"])
    await expect.poll(() => someone(page, id).locator("img").evaluate((image: HTMLImageElement) => image.naturalWidth), { timeout: 20_000 }).toBe(32);
  await expect(someone(page, "odo").getByRole("button", { name: "Edit" })).toBeFocused(); // the page was not drawn again
  await shot(page, "characters-painted");
  const file = JSON.parse(readFileSync(path.join(folder, "tamsin.json"), "utf8"));
  expect(file.Notes).toBe("a hand's own");
  expect(file.Portrait.Look).toBe(tamsin.Hero.Looks);
  const { IsPainting } = await (await page.request.post("/api/characters/faces", { data: { Ids: ["tamsin"], Wanted: [] } })).json();
  expect(IsPainting).toBe(false);

  // A look that is changed is painted anew.
  await someone(page, "odo").getByRole("button", { name: "Edit" }).click();
  await page.fill("[name=looks]", "a stout old man, newly shaven");
  await page.getByRole("button", { name: "Save" }).click();
  await expect(someone(page, "odo").locator(".portrait-initial")).toHaveText("O");
  await expect(someone(page, "odo").locator("img")).toBeVisible({ timeout: 20_000 });
});

test("people to meet are apart from heroes to play, and a list of 1,500 stays quick (#635)", async ({ page }) => {
  drop("tamsin.json", JSON.stringify(tamsin));
  for (let number = 1; number <= 1500; number++) {
    const Hero = { Name: `Villager ${number}`, Pronouns: "They", Concept: number === 1234 ? "a keeper of bées" : "a farmhand", Looks: `a farmhand with ${number} freckles` };
    drop(`villager-${String(number).padStart(4, "0")}.json`, JSON.stringify({ Hero, Meet: true }));
  }
  await openCharacters(page);
  await expect(page.locator(".library-group")).toHaveText(["Heroes to play (1)", "People to meet (1500)"]);
  await expect(page.locator("[data-character]")).toHaveCount(25);
  await expect(someone(page, "villager-0001").locator(".member-class")).toHaveText("they/them");
  await page.getByRole("button", { name: "Show more (1476 left)" }).click();
  await expect(page.locator("[data-character]")).toHaveCount(49);
  await shot(page, "characters-many");
  const search = page.getByRole("searchbox", { name: "Search by name or concept" });
  const took = await search.evaluate((input: HTMLInputElement) => {
    const begun = performance.now();
    input.value = "BEES villager";
    input.dispatchEvent(new Event("input"));
    return performance.now() - begun;
  });
  expect(took).toBeLessThan(500);
  await expect(page.locator("[data-character]")).toHaveCount(1);
  // Only the one on the screen is painted, not the whole list.
  await expect(someone(page, "villager-1234").locator("img")).toBeVisible({ timeout: 30_000 });
  expect(existsSync(path.join(folder, "villager-0900.png"))).toBe(false);
  await search.fill("nobody at all");
  await expect(page.locator(".characters")).toContainText("Nobody has those words");
  await search.fill("");

  // Made in the form: a person without a class, then a hero after all.
  await page.getByRole("button", { name: "Make a character" }).click();
  await expect(page.locator(".abilities-table")).toBeVisible();
  await page.getByLabel("Somebody to meet").check();
  await page.locator("[name=class]").selectOption("");
  await expect(page.locator(".abilities-table")).toBeHidden();
  await shot(page, "characters-meet-form");
  await page.fill("[name=name]", "Ilse Brand");
  await page.locator("[name=pronouns]").selectOption("She");
  await page.fill("[name=concept]", "a baker");
  await page.fill("[name=looks]", "a tall woman in a white apron");
  await page.getByRole("button", { name: "Save" }).click();
  await expect(page.locator(".library-group").nth(1)).toHaveText("People to meet (1501)");
  await search.fill("ilse");
  await someone(page, "ilse-brand").getByRole("button", { name: "Edit" }).click();
  await expect(page.getByLabel("Somebody to meet")).toBeChecked();
  await expect(page.locator("[name=class]")).toHaveValue("");
  await page.getByRole("button", { name: "Leave it" }).click();

  // The pickers: no person to meet among the heroes; those who may turn up are found by words, and a tick stays.
  await writeOwn(page);
  const form = page.locator("form.wizard");
  await form.getByRole("button", { name: "Bring one from the library" }).click();
  await expect(form.locator(".library-picks button")).toHaveText(["Tamsin Reed, Fighter"]);
  await form.getByRole("button", { name: "Choose from the library" }).click();
  await expect(form.locator("[name=may-turn-up]")).toHaveCount(24);
  await form.getByRole("searchbox").last().fill("ilse");
  await form.getByRole("checkbox", { name: "Ilse Brand" }).check();
  await form.getByRole("searchbox").last().fill("tamsin");
  await expect(form.getByRole("checkbox", { name: "Ilse Brand" })).toBeChecked();
  await expect(form.getByRole("checkbox", { name: "Tamsin Reed, Fighter" })).toBeVisible();
  await expect(form.locator("[name=may-turn-up]")).toHaveCount(2);
  await shot(page, "characters-meet-picker");
});

test("Back leaves the form for the list, at the same place; the two parts fold, and a search opens them", async ({ page }) => {
  for (let n = 10; n < 30; n++) drop(`hero-${n}.json`, JSON.stringify({ Hero: { ...tamsin.Hero, Name: `Hero ${n}` } }));
  drop("ilse.json", JSON.stringify({ Hero: { ...tamsin.Hero, Name: "Ilse Brand" }, Meet: true }));
  await openCharacters(page);
  const back = page.locator("#panel-back");
  await expect(back).toHaveText("‹ The Library");
  const edit = someone(page, "hero-25").getByRole("button", { name: "Edit" });
  await edit.click();
  await expect(back).toHaveText("‹ The Characters");
  await back.click();
  await expect(edit).toBeFocused();
  await expect(edit).toBeInViewport();
  await expect(back).toHaveText("‹ The Library");

  // A form nobody wrote in does not wait; one with changes does, and Back asks before they are lost.
  await edit.click();
  await page.locator("#panel-close").click();
  await openCharacters(page);
  await expect(edit).toBeVisible();
  await edit.click();
  await page.fill("[name=concept]", "a smith");
  page.once("dialog", (dialog) => void dialog.dismiss());
  await back.click();
  await expect(page.locator("[name=concept]")).toHaveValue("a smith");
  page.once("dialog", (dialog) => void dialog.accept());
  await back.click();
  await expect(edit).toBeVisible();
  await back.click();
  await expect(page.locator("#panel .panel-title")).toHaveText("The Library");

  await page.locator("[data-characters]").click();
  const heroes = page.locator(".library-fold").first();
  await heroes.locator("summary").click();
  await expect(edit).toBeHidden();
  await expect(someone(page, "ilse")).toBeVisible();
  await page.getByRole("searchbox").fill("hero 25");
  await expect(edit).toBeVisible();
  await page.getByRole("searchbox").fill("");
  await expect(edit).toBeHidden();
  await heroes.locator("summary").click();
  await expect(edit).toBeVisible();
});

test("a form left open is back after a reload, and is gone once it is saved", async ({ page }) => {
  drop("tamsin.json", JSON.stringify(tamsin));
  await openCharacters(page);
  await page.getByRole("button", { name: "Make a character" }).click();
  await page.fill("[name=name]", "Odo Marsh");
  await page.fill("[name=talk]", "hums");
  await page.locator(".skills-choice input").first().check();
  await page.reload();
  await openCharacters(page);
  await expect(page.locator(".characters .panel-title")).toHaveText("A New Character");
  await expect(page.locator(".characters")).toContainText("This is as you left it.");
  await expect(page.locator("[name=name]")).toHaveValue("Odo Marsh");
  await expect(page.locator("[name=talk]")).toHaveValue("hums");
  await expect(page.locator(".skills-choice input").first()).toBeChecked();
  await page.getByRole("button", { name: "Leave it" }).click();

  // One being changed is still the same one, and nothing is left behind once they are saved.
  await someone(page, "tamsin").getByRole("button", { name: "Edit" }).click();
  await page.fill("[name=concept]", "a ferrywoman with a new boat");
  await page.reload();
  await openCharacters(page);
  await expect(page.locator(".characters .panel-title")).toHaveText("Changing Tamsin Reed");
  await page.getByRole("button", { name: "Save" }).click();
  await expect(someone(page, "tamsin")).toContainText("a ferrywoman with a new boat");
  await expect(page.locator("[data-character]")).toHaveCount(1);
  await page.reload();
  await openCharacters(page);
  await expect(someone(page, "tamsin")).toBeVisible();
});

test("someone deleted in another tab while they are changed can be kept as somebody new", async ({ page }) => {
  drop("tamsin.json", JSON.stringify(tamsin));
  await openCharacters(page);
  await someone(page, "tamsin").getByRole("button", { name: "Edit" }).click();
  await page.fill("[name=concept]", "a ferrywoman with a new boat");
  rmSync(path.join(folder, "tamsin.json"));
  const save = page.getByRole("button", { name: "Save" });
  await save.click();
  await expect(page.locator(".characters .wizard-errors")).toContainText("saving once more, as somebody new: Tamsin Reed was deleted in another tab");
  await expect(page.locator("[data-character]")).toHaveCount(0); // not brought back unasked
  await save.click();
  await expect(page.locator("[data-character]")).toContainText("a ferrywoman with a new boat");
});

test("a hero kept from a story begins another tale with the same sheet, look and back story", async ({ page, request }) => {
  const drawn = path.join(stories, "silver-compass", "portraits", "mira.png");
  mkdirSync(path.dirname(drawn), { recursive: true });
  writeFileSync(drawn, face);
  const before = (await partyOf(request, "silver-compass")).find((member) => member.Name === "Mira")!;
  await page.locator('.ribbon[data-panel="party"]').click();
  const keep = page.locator('.member[data-id="mira"] .member-keep');
  await keep.click();
  await expect(keep).toHaveText("Kept in the character library");
  await keep.scrollIntoViewIfNeeded();
  await shot(page, "characters-keep");
  rmSync(drawn); // the library has its own
  drop("tamsin-reed.json", JSON.stringify(tamsin));
  drop("strong.json", JSON.stringify({ Hero: { ...tamsin.Hero, Name: "Brawny Bess", Class: "dragon" } }));
  await openCharacters(page);
  const shown = someone(page, "mira").locator("img");
  await expect.poll(() => shown.evaluate((image: HTMLImageElement) => image.naturalWidth)).toBe(32);

  await writeOwn(page);
  await fillWorld(page);
  const form = page.locator("form.wizard");
  await form.getByRole("button", { name: "Bring one from the library" }).click();
  await shot(page, "characters-bring");
  await form.locator(".library-picks button").filter({ hasText: "Bess" }).click();
  await expect(page.locator(".wizard-errors li")).toContainText("Brawny Bess mended in the character library first");
  await expect(form.locator("[name=name]")).toHaveValue(""); // nobody else in their place
  await form.locator(".library-picks button").filter({ hasText: "Mira" }).click();
  await expect(form.locator(".character-card")).toHaveCount(1); // in place of the blank one
  await expect(form.locator("[name=name]")).toHaveValue("Mira");
  await expect(form.locator("[name=name]")).toBeFocused();
  await expect(form.locator("[name=looks]")).toHaveValue(before.Visual);

  await shot(page, "characters-wizard");
  await page.setViewportSize(phone);
  await form.locator(".character-card").scrollIntoViewIfNeeded();
  await shot(page, "characters-wizard-phone");
  await fits(page);
  const past = await form.locator(".wizard-section").evaluateAll((sections) => sections.map((one) => one.scrollWidth - one.clientWidth));
  expect(Math.max(...past)).toBeLessThanOrEqual(0); // nothing past a section's border
  await page.setViewportSize({ width: 1440, height: 900 });

  // The canned story is older than #311, so Mira has no pronouns: the form asks, and the tale waits for the answer.
  await expect(form.locator("[name=pronouns]")).toHaveValue("");
  await form.getByRole("button", { name: "Begin this tale" }).click();
  await expect(page.locator(".wizard-errors li").filter({ hasText: "choose their pronouns" })).toHaveCount(1);
  await form.locator("[name=pronouns]").selectOption("They");

  // Who may turn up (#331): somebody else, never a hero of this tale. Asking again keeps the ticks.
  const choose = form.getByRole("button", { name: "Choose from the library" });
  await choose.click();
  await form.getByRole("checkbox", { name: "Mira" }).check();
  await form.getByRole("checkbox", { name: "Tamsin Reed" }).check();
  await shot(page, "characters-turn-up");
  await form.getByRole("button", { name: "Begin this tale" }).click();
  await expect(page.locator(".wizard-errors li").filter({ hasText: "Mira is in this tale already" })).toHaveCount(1);
  await form.getByRole("checkbox", { name: "Mira" }).uncheck();
  await choose.click();
  await expect(form.getByRole("checkbox", { name: "Tamsin Reed" })).toBeChecked();
  await expect(form.getByRole("checkbox", { name: "Mira" })).not.toBeChecked();
  await form.getByRole("button", { name: "Begin this tale" }).click();
  await expect(page.locator("#story-title")).toHaveText("The Lantern Road");
  await expect(page).toHaveURL(/the-lantern-road(-\d+)?\/0$/);
  const id = new URL(page.url()).hash.split("/")[1]!;
  const [after, ...others] = await partyOf(request, id);
  expect(others).toHaveLength(0);
  const lasting = ({ Name, Concept, Visual, ClassName, Abilities }: Member) => ({ Name, Concept, Visual, ClassName, Abilities });
  expect(lasting(after)).toEqual(lasting(before));
  expect(after.Skills.map((skill) => [skill.Name, skill.Expertise])).toEqual(before.Skills.map((skill) => [skill.Name, skill.Expertise]));
  expect(after.Pronouns).toBe("they/them");
  expect(after.Level).toBe(1);
  expect(await (await request.get(`/api/stories/${id}/screen`)).text()).toContain("Picked from the library: Tamsin Reed");
  expect(readFileSync(path.join(stories, id, "portraits", `${after.Id}.png`))).toEqual(face); // carried, not drawn again
});
