// Before the next book begins (#223): each living hero's own line, for the player to reword where the first book has made
// it out of date.
import type { HeroLine, MemberView } from "./api.js";
import { el, svg } from "./dom.js";
import { icons } from "./icons.js";

/** The longest line the server takes (Core Creation.maxLine). */
const longest = 300;

export function nextBookForm(title: string, heroes: MemberView[], begin: (lines: HeroLine[]) => void): HTMLElement {
  const written = heroes.map((hero) => ({
    hero,
    line: Object.assign(el("textarea", { name: hero.Id, maxlength: longest, rows: 2 }), { value: hero.Concept }),
  }));

  const form = el(
    "form",
    { class: "wizard next-book" },
    el("h2", { text: "The next book" }),
    el("p", {
      class: "wizard-intro",
      text: `About a week after "${title}", the party comes to a new place, and a new story finds them. Who are they now? Change any line that is no longer true.`,
    }),
    ...written.map(({ hero, line }) =>
      el("label", { class: "wizard-field" }, el("span", { class: "wizard-label", text: hero.Name }), line),
    ),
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
        .filter(({ hero, line }) => line.value.trim() !== "" && line.value.trim() !== hero.Concept)
        .map(({ hero, line }) => ({ Id: hero.Id, Concept: line.value.trim() })),
    );
  });
  return form;
}
