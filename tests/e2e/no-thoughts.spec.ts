// What only the storyteller knows, and the model's own reasoning, never stand before the players; the player's quotation marks
// are a book's; a torn page gives its line back (docs/design/no-thoughts.md). The secret is written into a story on the disk.
import { expect, test } from "@playwright/test";
import { readFileSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { fork, open, settledOn, shot, viewOf, write } from "./helpers.js";

const run = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..", ".run");
const storiesFolder = path.join(run, `e2e-stories-${process.env.RPGGEN_E2E_PORT ?? "5081"}`);

test("a secret and the model's thoughts stay off the page, and are on the DM screen", async ({ page, request }) => {
  const id = await fork(request, 3);
  const file = path.join(storiesFolder, id, "pages.jsonl");
  const lines = readFileSync(file, "utf8").trimEnd().split("\n");
  const last = JSON.parse(lines[3]);
  const thought = "Mira is not a spellcaster in this context; she is a Rogue, but the player's description implies a prepared action.";
  last.Events.push({ DescriptionUpdated: { target: { Character: { id: "old-tam" } }, text: "a member of the Reed Hand, acting under duress" } });
  last.Actions = [{ Actor: "mira", Intent: "Mira keeps a flame ready", Kind: { Impossible: { reason: thought } } }];
  last.Rolls = [{ Refused: { actor: "mira", reason: thought } }];
  lines[3] = JSON.stringify(last);
  writeFileSync(file, lines.join("\n") + "\n");

  await open(page, `/#/${id}`);
  const badge = page.locator(".badge.outcome-refused").first();
  await expect(badge.locator(".badge-what")).toHaveText("the rules do not allow this as it was written");
  await expect(badge).toHaveAttribute("title", "Mira cannot: the rules do not allow this as it was written");
  await shot(page, "no-thoughts-badge", 400);

  await page.getByRole("button", { name: "Bestiary" }).click();
  const tam = page.locator('#panel .person[data-id="old-tam"]');
  await expect(tam).toBeVisible();
  await expect(tam.locator(".person-description")).not.toBeEmpty();
  await shot(page, "no-thoughts-people", 400);
  expect(await page.content()).not.toMatch(/duress|spellcaster in this context/);
  const screen = await request.get(`/api/stories/${id}/screen`);
  expect(await screen.text()).toContain("spellcaster in this context");
});

test("the player's own quotation marks are not doubled, and a torn page gives its line back", async ({ page, request }) => {
  const id = await fork(request, 3);
  await open(page, `/#/${id}`);
  const typed = '"Good morning!" says Mira. "Who are you?"';
  await write(page, typed);
  await expect.poll(async () => (await viewOf(request, id)).Pages.length).toBe(5);
  await settledOn(page, 4);

  const line = page.locator("#right-page .action, #left-page .action").first();
  await expect(line).toHaveText("“Good morning!” says Mira. “Who are you?”");
  expect(await line.evaluate((head) => getComputedStyle(head, "::before").content)).toBe("none");
  await shot(page, "no-thoughts-line", 400);

  await expect(page.locator("#undo")).toBeVisible();
  page.once("dialog", (dialog) => void dialog.accept());
  await page.locator("#undo").click();
  await settledOn(page, 3);
  await expect(page.locator("#input")).toHaveValue(typed);
});
