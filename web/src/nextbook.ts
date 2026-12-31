// Before the next book begins (#223): each living hero's own line, for the player to reword where the first book has made
// it out of date, and the pronouns of a hero from a story older than #311, who has none.
import type { HeroLine, MemberView, Pronouns } from "./api.js";
import { el, svg } from "./dom.js";
import { icons } from "./icons.js";

/** The longest line the server takes (Core Creation.maxLine). */
const longest = 300;

/** The four the server takes (Core Pronouns), as people write them. */
const pronouns: [Pronouns, string][] = [
  ["She", "she/her"],
  ["He", "he/him"],
  ["They", "they/them"],
  ["It", "it/its"],
];

const chooser = (hero: MemberView): HTMLSelectElement =>
  el(
    "select",
    { name: `${hero.Id}-pronouns`, required: true },
    el("option", { value: "", text: "Choose" }),
    ...pronouns.map(([value, text]) => el("option", { value, text })),
  );

export function nextBookForm(title: string, heroes: MemberView[], begin: (lines: HeroLine[]) => void): HTMLFormElement {
  const written = heroes.map((hero) => ({
    hero,
    line: Object.assign(el("textarea", { name: hero.Id, maxlength: longest, rows: 2, placeholder: "Who they are, in a line." }), { value: hero.Concept }),
    pronouns: hero.Pronouns ? undefined : chooser(hero),
  }));

  const form = el(
    "form",
    { class: "wizard next-book" },
    el("h2", { class: "panel-title", text: "The Next Book" }),
    el("p", {
      class: "wizard-intro",
      text: `About a week after "${title}", the party comes to a new place, and a new story finds them. Who are they now? Change any line that is no longer true.`,
    }),
    ...written.flatMap(({ hero, line, pronouns }) => [
      el("label", { class: "wizard-field" }, el("span", { class: "wizard-label", text: hero.Name }), line),
      ...(pronouns
        ? [el("label", { class: "wizard-field" }, el("span", { class: "wizard-label", text: `${hero.Name}'s pronouns` }), pronouns)]
        : []),
    ]),
    el(
      "div",
      { class: "wizard-actions" },
      el("button", { type: "submit", class: "begin" }, svg(icons.quill, "begin-icon"), "Begin the next book"),
    ),
  );

  form.addEventListener("submit", (event) => {
    event.preventDefault();
    // Only what was changed: a line left alone is carried as it is.
    begin(
      written
        .map(({ hero, line, pronouns }) => ({
          Id: hero.Id,
          Concept: line.value.trim() !== hero.Concept ? line.value.trim() || undefined : undefined,
          Pronouns: (pronouns?.value || undefined) as Pronouns | undefined,
        }))
        .filter((changed) => changed.Concept || changed.Pronouns),
    );
  });
  return form;
}
