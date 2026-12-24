// The character library (#330, docs/design/character-library.md): characters kept outside the stories, to see, make, change,
// copy and delete. Its form is the new-story wizard's own character card; the rules are the server's.
import { changeLibrary, characterFile, getCharacters, saveCharacter } from "./api.js";
import type { CharacterLibrary, CreationView, LibraryCharacter } from "./api.js";
import { button as made, el, focusUnlessMoved, svg } from "./dom.js";
import { icons } from "./icons.js";
import { cameo } from "./panels.js";
import { CharacterCard, enterMovesOn, field, lines, reasonsBox } from "./wizard.js";

export interface CharactersPage {
  root: HTMLElement;
  /** Read the library again, unless someone is being written. */
  load: () => void;
}

export function createCharacters(offer: CreationView, back: () => void): CharactersPage {
  const root = el("div", { class: "wizard characters" });
  const status = el("p", { class: "wizard-hint characters-status", role: "status" });
  let writing = false;

  const heading = (text: string) => el("h2", { class: "panel-title", tabindex: "-1" }, svg(icons.people, "panel-icon"), el("span", { text }));
  /** `whom`: said after the button's words to a screen reader, where many buttons have the same ones. */
  const button = (text: string, act: () => void, name = "plain-button", whom?: string) =>
    made({ class: name, text, "aria-label": whom && `${text} ${whom}` }, act);

  /** `said`: what was just done, told once the page is drawn again; the keyboard then starts from the heading. */
  const load = (said?: string) => {
    if (writing) return;
    void getCharacters().then(
      (library) => {
        if (writing) return;
        showLibrary(library);
        if (said === undefined) return;
        root.querySelector<HTMLElement>(".panel-title")?.focus();
        // A moment after its line is on the page: a screen reader tells what changes in it, not what it came with.
        window.setTimeout(() => (status.textContent = said), 150);
      },
      (error: Error) => (writing ? undefined : root.replaceChildren(heading("The Characters"), el("p", { class: "panel-empty", text: error.message }))),
    );
  };

  root.append(heading("The Characters")); // the panel is named by it as it opens, before the library is read

  const change = (one: LibraryCharacter, what: "copy" | "delete") => {
    if (what === "delete" && !confirm(`Delete ${one.Hero.Name || one.Id} from the character library? They cannot be brought back. Stories they are in keep them.`)) return;
    // One change at a time: the library is drawn again after it, with new buttons (#361).
    const buttons = [...root.querySelectorAll("button")];
    buttons.forEach((button) => (button.disabled = true));
    void changeLibrary(one.Id, what).then(
      () => load(`${one.Hero.Name} is ${what === "copy" ? "copied" : "gone"}.`),
      (error: Error) => {
        buttons.forEach((button) => (button.disabled = false));
        status.textContent = error.message;
      },
    );
  };

  const pronounsOf = (one: LibraryCharacter) => offer.Pronouns.find((choice) => choice.Key === one.Hero.Pronouns)?.Name ?? "pronouns not chosen yet";
  const card = (one: LibraryCharacter) =>
    el(
      "li",
      { class: "library-character", "data-character": one.Id },
      cameo({ Name: one.Hero.Name, Visual: one.Hero.Looks }, one.Portrait && characterFile(one.Portrait, one.Hero.Looks)),
      el(
        "div",
        { class: "library-character-about" },
        el("h3", { class: "member-name", text: one.Hero.Name }),
        el("p", { class: "member-class", text: `${one.ClassName}, ${pronounsOf(one)}` }),
        el("p", { class: "member-concept", text: one.Hero.Concept }),
        el("p", { class: "member-description", text: one.Hero.Looks }),
        one.Talk ? el("p", { class: "member-description", text: `Talks: ${one.Talk}` }) : null,
        one.Problems.length
          ? el("p", { class: "library-mend", text: `To mend before a new tale: ${one.Problems.join("; ")}.` })
          : null,
        el(
          "div",
          { class: "library-character-actions" },
          button("Edit", () => showForm(one), undefined, one.Hero.Name),
          button("Copy", () => change(one, "copy"), undefined, one.Hero.Name),
          button("Delete", () => change(one, "delete"), undefined, one.Hero.Name),
        ),
      ),
    );

  const showLibrary = (library: CharacterLibrary) =>
    root.replaceChildren(
      heading("The Characters"),
      el("p", {
        class: "wizard-intro",
        text: "Characters for any tale. Whoever they were before, each begins a new tale at level 1, with their class's kit and coin.",
      }),
      el("div", { class: "wizard-actions" }, button("Back to the library", back, "wizard-back"), button("Make a character", () => showForm(), "begin")),
      status,
      library.Characters.length
        ? el("ul", { class: "library-characters-list" }, ...library.Characters.map(card))
        : el("p", { class: "panel-empty", text: "Nobody yet. Make someone, or keep a hero from a story's Party page." }),
      library.Unread.length
        ? el(
            "div",
            { class: "library-unread" },
            el("p", { class: "wizard-errors-title", text: "Files that could not be read" }),
            el("ul", {}, ...library.Unread.map((file) => el("li", {}, el("strong", { text: file.File }), `: ${file.Reason}`))),
          )
        : "",
    );

  const showForm = (one?: LibraryCharacter) => {
    writing = true;
    status.textContent = "";
    const sheet = new CharacterCard(offer, () => undefined);
    if (one) sheet.fill(one.Hero);
    const talk = lines("talk", offer.MaxLine, "short sentences; calls everyone 'passenger'", one?.Talk);
    const refused = reasonsBox("Not yet: this character needs");
    const leave = (said: string) => {
      writing = false;
      load(said);
    };
    const leaveIt = button("Leave it", () => leave(""), "wizard-back");
    const save = el("button", { type: "submit", class: "begin", text: "Save" });
    const form = el(
      "form",
      { novalidate: true },
      heading(one ? `Changing ${one.Hero.Name}` : "A New Character"),
      el("ol", { class: "party-cards alone" }, sheet.root),
      field("How they talk", talk, "For when they turn up in a tale as somebody the party meets."),
      refused.root,
      el("div", { class: "wizard-actions" }, leaveIt, save),
    );
    enterMovesOn(form);
    form.addEventListener("submit", (event) => {
      event.preventDefault();
      save.disabled = leaveIt.disabled = true;
      const character = { Hero: sheet.choice(), Talk: talk.value };
      void saveCharacter(character, one?.Id)
        .catch((error: Error) => [error.message])
        .then((reasons) => {
          save.disabled = leaveIt.disabled = false;
          if (reasons.length) {
            focusUnlessMoved(save); // which lost the focus as it was greyed out
            return refused.show(reasons);
          }
          leave(`${character.Hero.Name.trim()} is in the library.`);
        });
    });
    root.replaceChildren(form);
    form.querySelector<HTMLInputElement>("[name=name]")?.focus();
  };

  return { root, load: () => load() };
}
