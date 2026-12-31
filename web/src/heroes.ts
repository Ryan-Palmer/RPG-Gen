// Before a ready-made tale begins (#577): who are its heroes? Those who come with it, or a party of the player's own, made with
// the new-story form's own cards (wizard.ts). The server holds the rules.
import type { CreationView, Difficulty, LibraryCharacter, PcChoice } from "./api.js";
import { button, el, focusUnlessMoved, svg } from "./dom.js";
import { icons } from "./icons.js";
import { createDifficulty, createParty, enterMovesOn, reasonsBox } from "./wizard.js";

/** A tale's card, as the form tells of it. */
export interface Card {
  /** Its key; none for the tale that the book picks. */
  Tale?: string;
  Title: string;
  /** Who comes with it: "Mira and Bram". */
  Party: string;
}

/** What the player chose for a tale, kept over a reload: their own heroes, if any, and the difficulty. */
export interface TaleChoices {
  Party?: PcChoice[];
  /** Heroes are written, but the tale's own are ticked. */
  AsTheyAre?: boolean;
  Difficulty: Difficulty;
}

export interface HeroesActions {
  /** Begin the tale, with its own heroes when there are none here: every reason it was refused, or none once it has begun. */
  begin: (difficulty: Difficulty, heroes?: PcChoice[]) => Promise<string[]>;
  back: () => void;
  library: () => Promise<LibraryCharacter[]>;
}

export interface HeroesForm {
  root: HTMLElement;
  /** Put the keyboard on the button that begins the tale. */
  focus: () => void;
  /** What was chosen; none while all stands as the page offers it. */
  written: () => TaleChoices | undefined;
}

/** `kept`: what was chosen for this tale before. */
export function createHeroes(card: Card, offer: CreationView, actions: HeroesActions, kept?: TaleChoices): HeroesForm {
  const { root: errors, show: showReasons } = reasonsBox("Not yet. First:");
  const party = createParty(offer, actions.library, showReasons);
  const untouched = JSON.stringify(party.choices());
  const choice = (value: string, text: string) => {
    const input = el("input", { type: "radio", name: "whose-heroes", value });
    input.addEventListener("change", () => {
      party.root.hidden = !own.checked;
      showReasons([]);
    });
    return { input, label: el("label", { class: "choice" }, input, text) };
  };
  const { input: ready, label: readyLabel } = choice("ready", card.Party);
  const { input: own, label: ownLabel } = choice("own", "Heroes of my own");
  if (kept?.Party) party.fill(kept.Party);
  own.checked = kept?.Party !== undefined && !kept.AsTheyAre;
  ready.checked = !own.checked;
  party.root.hidden = !own.checked;

  const { input: difficulty, field: difficultyField } = createDifficulty(offer, kept?.Difficulty);
  const chosen = () => difficulty.value as Difficulty;

  const submit = el("button", { type: "submit", class: "begin" }, svg(icons.quill, "begin-icon"), "Begin this tale");
  const form = el(
    "form",
    { class: "wizard tale-heroes", novalidate: true },
    el("h2", { class: "panel-title", text: card.Title }),
    el("fieldset", { class: "wizard-section whose-heroes" }, el("legend", { text: "Who are the heroes?" }), readyLabel, ownLabel),
    party.root,
    difficultyField,
    errors,
    el("div", { class: "wizard-actions" }, button({ class: "wizard-back", text: "Back to the library" }, actions.back), submit),
  );
  enterMovesOn(form);
  form.addEventListener("submit", (event) => {
    event.preventDefault();
    submit.disabled = true;
    errors.hidden = true;
    void actions.begin(chosen(), own.checked ? party.choices() : undefined).then((reasons) => {
      submit.disabled = false;
      if (!reasons.length) return;
      focusUnlessMoved(submit); // which lost the focus as it was greyed out
      showReasons(reasons);
    });
  });
  return {
    root: form,
    focus: () => submit.focus({ preventScroll: true }),
    written: () => {
      const choices = party.choices();
      const Party = JSON.stringify(choices) !== untouched ? choices : undefined;
      return Party || chosen() !== offer.Difficulty ? { Party, AsTheyAre: Party && !own.checked, Difficulty: chosen() } : undefined;
    },
  };
}
