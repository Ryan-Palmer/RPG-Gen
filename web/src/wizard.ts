// The new-story wizard: a world and a party of one to four, by the SRD's rules as Core offers them
// (GET /api/creation). The page holds no rules of its own: it offers the choices, keeps the Standard Array a
// permutation, and shows the server's reasons when it refuses the whole request.
import type { AbilityChoice, ClassView, CreationView, Difficulty, LibraryCharacter, PcChoice, Pronouns, RolledWorld, WorldChoice, Written } from "./api.js";
import { askFaces } from "./api.js";
import { createTalk } from "./builder.js";
import type { TalkActions } from "./builder.js";
import { button, el, focusUnlessMoved, keepFocus, svg } from "./dom.js";
import { icons } from "./icons.js";
import { found, partedList, searchField } from "./longlist.js";

export interface WizardActions extends Omit<TalkActions, "rollFrom"> {
  /** Check and begin the world: every reason it was refused, or none once it has begun. */
  begin: (written: Written) => Promise<string[]>;
  /** Check the world without beginning it: every reason it would be refused. */
  check: (written: Written) => Promise<string[]>;
  /** A whole world and party from one line (#42); throws with the reason when none came. */
  roll: (line: string, taken: string[]) => Promise<RolledWorld>;
  back: () => void;
  /** Everyone in the character library (#330), read each time it is asked for. */
  library: () => Promise<LibraryCharacter[]>;
}

type Control = HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement;

export function field(label: string, control: Control, hint?: string): HTMLElement {
  return el(
    "label",
    { class: "wizard-field" },
    el("span", { class: "wizard-label", text: label }),
    control,
    hint ? el("span", { class: "wizard-hint", text: hint }) : null,
  );
}

const line = (name: string, max: number, placeholder: string, value = "") =>
  Object.assign(el("input", { type: "text", name, maxlength: max, placeholder, autocomplete: "off" }), { value });

export const lines = (name: string, max: number, placeholder: string, value = "") =>
  Object.assign(el("textarea", { name, maxlength: max, rows: 2, placeholder }), { value });

/** A list to choose one from: each option's value and words. The first is chosen. */
const select = (attributes: Record<string, string>, options: (readonly [string, string])[]) =>
  el("select", attributes, ...options.map(([value, text]) => el("option", { value, text })));

/** Why something was refused, under a heading; hidden while there is nothing to tell. */
export function reasonsBox(heading: string) {
  const root = el("div", { class: "wizard-errors", role: "alert", hidden: true });
  const show = (reasons: string[]) => {
    root.hidden = reasons.length === 0;
    if (!reasons.length) return root.replaceChildren();
    root.replaceChildren(
      el("p", { class: "wizard-errors-title", text: heading }),
      el("ul", {}, ...reasons.map((reason) => el("li", { text: reason }))),
    );
    root.scrollIntoView({ block: "nearest" });
  };
  return { root, show };
}

/** Input types Enter moves through (#153): the typed fields. On a box or a choice it does nothing. */
const textTypes = new Set(["text", "search", "number", "email", "url", "tel"]);

const bonus = (score: number) => {
  const value = Math.floor((score - 10) / 2);
  return value >= 0 ? `+${value}` : `${value}`;
};

/** The parts of the day are the book's own (`clock` in StoryView.fs). */
const hourName = (hour: number) =>
  `${String(hour).padStart(2, "0")}:00 (${hour < 5 ? "deep night" : hour < 8 ? "early morning" : hour < 12 ? "morning" : hour < 14 ? "midday" : hour < 17 ? "afternoon" : hour < 20 ? "evening" : "night"})`;

/** Enter sends the form only from its last text field (Ryan, 10 Dec, #153); elsewhere it moves to the next one. `apart` has its own Enter. */
export function enterMovesOn(form: HTMLFormElement, apart?: HTMLInputElement): void {
  form.addEventListener("keydown", (event) => {
    if (event.key !== "Enter" || event.isComposing) return;
    const target = event.target;
    if (!(target instanceof HTMLInputElement) || target === apart) return;
    const texts = Array.from(form.querySelectorAll<HTMLInputElement | HTMLTextAreaElement>("input, textarea")).filter(
      (field) => !field.disabled && field !== apart && (field instanceof HTMLTextAreaElement || textTypes.has(field.type)),
    );
    const index = texts.indexOf(target);
    if (index >= 0 && index === texts.length - 1) return;
    event.preventDefault();
    if (index >= 0) texts[index + 1].focus();
  });
}

const quill = () => svg(icons.quill, "begin-icon");

let cards = 0; // radio groups need names unique on the page

/** One character: name, looks, class; the array placed on the abilities; the +2 and +1; skills; expertise. */
export class CharacterCard {
  readonly root: HTMLElement;
  private readonly number = ++cards;
  private readonly name: HTMLInputElement;
  private readonly pronouns: HTMLSelectElement;
  private readonly concept: HTMLInputElement;
  private readonly looks: HTMLTextAreaElement;
  private readonly classSelect: HTMLSelectElement;
  private readonly heading: HTMLElement;
  private readonly abilities: HTMLElement;
  private readonly skills: HTMLElement;
  private readonly expertise: HTMLElement;
  private readonly about: HTMLElement;
  /** All that a class brings; hidden for somebody without one. */
  private readonly sheet: HTMLElement;
  private readonly remove: HTMLElement;
  private chosenClass: ClassView;
  private scores: Record<string, number> = {};
  private plus2 = "";
  private plus1 = "";
  private chosenSkills: string[] = [];
  private chosenExpertise: string[] = [];

  constructor(
    private readonly offer: CreationView,
    onRemove: (card: CharacterCard) => void,
  ) {
    this.chosenClass = offer.Classes[0];
    this.heading = el("h4", { class: "character-heading", text: "A new character" });
    this.name = line("name", offer.MaxName, "Wren");
    this.pronouns = select({ name: "pronouns" }, [["", "Choose…"], ...offer.Pronouns.map((choice) => [choice.Key, choice.Name] as const)]);
    this.concept = line("concept", offer.MaxLine, "a quiet thief who owes the wrong people");
    this.looks = lines("looks", offer.MaxLine, "a thin young woman, cropped black hair, grey hooded cloak, a scar across her chin");
    this.classSelect = select({ name: "class" }, offer.Classes.map((view) => [view.Key, view.Name]));
    this.classSelect.addEventListener("change", () => this.setClass(this.classSelect.value));
    this.abilities = el("table", { class: "abilities-table" });
    this.skills = el("fieldset", { class: "choices skills-choice" });
    this.expertise = el("fieldset", { class: "choices expertise-choice" });
    this.about = el("p", { class: "class-about" });
    this.remove = button({ class: "remove-character", "aria-label": "Remove this character" }, () => onRemove(this), svg(icons.cross, "remove-icon"));
    this.name.addEventListener("input", () => this.headed());

    this.sheet = el(
      "div",
      {},
      this.about,
      el("p", { class: "wizard-label", text: "Abilities" }),
      el("p", { class: "wizard-hint", text: "The Standard Array, placed as the class suggests: change a score to swap it with another. Then +2 and +1 from a background." }),
      this.abilities,
      this.skills,
      this.expertise,
    );
    this.root = el(
      "li",
      { class: "character-card" },
      el("header", { class: "character-top" }, this.heading, this.remove),
      field("Name", this.name),
      field("Pronouns", this.pronouns, "The story, the pictures and the voices use them."),
      field("Concept", this.concept, "Who they are, in a line."),
      field("Looks", this.looks, "Drawn from this every time: keep it to what a painter needs."),
      field("Class", this.classSelect),
      this.sheet,
    );
    this.setClass(this.chosenClass.Key);
  }

  /** The heading, and which character the cross takes away. */
  private headed(): void {
    const name = this.name.value.trim();
    this.heading.textContent = name || "A new character";
    this.remove.setAttribute("aria-label", name ? `Remove ${name}` : "Remove this character");
  }

  /** Put the keyboard on the card's first field. */
  focus(): void {
    this.name.focus();
  }

  /** Somebody to meet needs no class of their own (#635): offer that, or take it back. */
  offerNoClass(isOffered: boolean): void {
    const none = this.classSelect.querySelector("option[value='']");
    if (isOffered && !none) this.classSelect.prepend(el("option", { value: "", text: "None: they fight if they must" }));
    if (!isOffered && none) {
      const hadNone = this.classSelect.value === "";
      none.remove();
      if (hadNone) this.setClass(this.offer.Classes[0].Key);
    }
  }

  /** A new class: its suggested array, the increase on its two best abilities, no skills chosen yet. */
  private setClass(key: string): void {
    const hasNone = key === "" && this.classSelect.querySelector("option[value='']") !== null;
    this.chosenClass = this.offer.Classes.find((view) => view.Key === key) ?? this.offer.Classes[0];
    this.classSelect.value = hasNone ? "" : this.chosenClass.Key;
    this.sheet.hidden = hasNone;
    this.scores = { ...this.chosenClass.Suggested };
    const best = [...this.offer.Abilities].sort((first, second) => this.scores[second.Field] - this.scores[first.Field]);
    this.plus2 = best[0].Key;
    this.plus1 = best[1].Key;
    this.chosenSkills = [];
    this.chosenExpertise = [];
    const view = this.chosenClass;
    this.about.replaceChildren(
      el("span", { class: "class-plays", text: view.Plays }),
      el("br"),
      el("span", { text: `Hit die d${view.HitDie}. Saves: ${view.Saves.join(", ")}.` }),
      el("br"),
      el("span", { text: `Starts with ${view.Kit.join(", ")}, and ${view.GoldGp} gold.` }),
    );
    this.renderAbilities();
    this.renderSkills();
  }

  private renderAbilities(): void {
    const head = el("tr", {}, ...["Ability", "Array", "+2", "+1", "Score"].map((text) => el("th", { scope: "col", text })));
    const rows = this.offer.Abilities.map((ability) => this.abilityRow(ability));
    keepFocus(this.abilities, () => this.abilities.replaceChildren(el("thead", {}, head), el("tbody", {}, ...rows)));
  }

  private abilityRow(ability: AbilityChoice): HTMLElement {
    const array = select(
      { "aria-label": `${ability.Name} from the array`, "data-ability": ability.Key },
      this.offer.StandardArray.map((value) => [String(value), String(value)]),
    );
    array.value = String(this.scores[ability.Field]);
    array.addEventListener("change", () => {
      // Swap with the ability that held the new value, so the scores stay the Standard Array.
      const value = Number(array.value);
      const old = this.scores[ability.Field];
      const holder = this.offer.Abilities.find((other) => other.Field !== ability.Field && this.scores[other.Field] === value);
      if (holder) this.scores[holder.Field] = old;
      this.scores[ability.Field] = value;
      this.renderAbilities();
    });
    const radio = (group: "plus2" | "plus1") => {
      const input = el("input", {
        type: "radio",
        name: `${group}-${this.number}`,
        value: ability.Key,
        "aria-label": `${group === "plus2" ? "+2" : "+1"} to ${ability.Name}`,
      });
      input.checked = this[group] === ability.Key;
      input.addEventListener("change", () => {
        // The +2 and the +1 go to different abilities: taking the other's ability swaps them.
        const other = group === "plus2" ? "plus1" : "plus2";
        if (this[other] === ability.Key) this[other] = this[group];
        this[group] = ability.Key;
        this.renderAbilities();
      });
      return input;
    };
    const total = this.scores[ability.Field] + (this.plus2 === ability.Key ? 2 : 0) + (this.plus1 === ability.Key ? 1 : 0);
    return el(
      "tr",
      {},
      el("th", { scope: "row", text: ability.Name }),
      el("td", {}, array),
      el("td", {}, radio("plus2")),
      el("td", {}, radio("plus1")),
      el("td", { class: "ability-total" }, el("strong", { text: String(total) }), ` (${bonus(total)})`),
    );
  }

  /** Boxes to tick, at most `most` of them. `take` is given the keys ticked after each change. */
  private ticks(name: string, skills: ClassView["Skills"], chosen: string[], most: number, take: (keys: string[]) => void): HTMLElement[] {
    return skills.map((skill) => {
      const box = el("input", { type: "checkbox", value: skill.Key, name: `${name}-${this.number}` });
      box.checked = chosen.includes(skill.Key);
      box.disabled = chosen.length >= most && !box.checked;
      box.addEventListener("change", () => take(box.checked ? [...chosen, skill.Key] : chosen.filter((key) => key !== skill.Key)));
      return el("label", { class: "choice" }, box, skill.Name);
    });
  }

  private renderSkills(): void {
    const { Skills, SkillCount } = this.chosenClass;
    const boxes = this.ticks("skill", Skills, this.chosenSkills, SkillCount, (keys) => {
      this.chosenSkills = keys;
      this.chosenExpertise = this.chosenExpertise.filter((key) => keys.includes(key));
      this.renderSkills();
    });
    keepFocus(this.skills, () => this.skills.replaceChildren(el("legend", { text: `Skills: choose ${SkillCount}` }), ...boxes));
    this.renderExpertise();
  }

  private renderExpertise(): void {
    const { Skills, Expertise } = this.chosenClass;
    this.expertise.hidden = Expertise === 0;
    if (Expertise === 0) return this.expertise.replaceChildren();
    const offered = Skills.filter((skill) => this.chosenSkills.includes(skill.Key));
    const boxes = [
      el("legend", { text: `Expertise: choose ${Expertise} of your skills (double proficiency)` }),
      ...this.ticks("expertise", offered, this.chosenExpertise, Expertise, (keys) => {
        this.chosenExpertise = keys;
        this.renderExpertise();
      }),
      ...(offered.length ? [] : [el("span", { class: "wizard-hint", text: "Choose skills first." })]),
    ];
    keepFocus(this.expertise, () => this.expertise.replaceChildren(...boxes));
  }

  /**
   * Fill the card from a rolled character. The card shows only what it can offer, so what it cannot hold falls back
   * the same way every time: an array that is not the Standard Array keeps the class's suggested one, the +2 and +1
   * stay on the class's best abilities unless two different ones were given, and skills the class does not offer
   * (or past its count) are dropped. Core then checks the card as shown.
   */
  fill(choice: PcChoice): void {
    this.setClass(choice.Class);
    this.name.value = choice.Name;
    this.headed();
    this.pronouns.value = choice.Pronouns ?? "";
    this.concept.value = choice.Concept;
    this.looks.value = choice.Looks;
    const fields = this.offer.Abilities.map((ability) => ability.Field);
    const given = fields.map((field) => choice.Array[field]);
    const sorted = (values: number[]) => [...values].sort((first, second) => first - second).join(",");
    if (sorted(given) === sorted(this.offer.StandardArray)) {
      this.scores = Object.fromEntries(fields.map((field, index) => [field, given[index]]));
    }
    const keys = this.offer.Abilities.map((ability) => ability.Key);
    if (choice.Plus2 !== choice.Plus1 && keys.includes(choice.Plus2) && keys.includes(choice.Plus1)) {
      this.plus2 = choice.Plus2;
      this.plus1 = choice.Plus1;
    }
    const offered = this.chosenClass.Skills.map((skill) => skill.Key);
    this.chosenSkills = [...new Set(choice.Skills)].filter((key) => offered.includes(key)).slice(0, this.chosenClass.SkillCount);
    this.chosenExpertise = [...new Set(choice.Expertise)]
      .filter((key) => this.chosenSkills.includes(key))
      .slice(0, this.chosenClass.Expertise);
    this.renderAbilities();
    this.renderSkills();
  }

  /** Nothing typed yet: someone from the library may take its place. */
  blank(): boolean {
    return ![this.name, this.concept, this.looks].some((control) => control.value.trim());
  }

  choice(): PcChoice {
    return {
      Name: this.name.value,
      Pronouns: (this.pronouns.value || undefined) as Pronouns | undefined,
      Concept: this.concept.value,
      Looks: this.looks.value,
      Class: this.classSelect.value, // "" for none
      Array: { ...this.scores },
      Plus2: this.plus2,
      Plus1: this.plus1,
      Skills: [...this.chosenSkills],
      Expertise: [...this.chosenExpertise],
    };
  }
}

type Library = () => Promise<LibraryCharacter[]>;

/** Name and class, as the pickers show somebody. */
const called = (one: LibraryCharacter) => [one.Hero.Name, one.ClassName].filter(Boolean).join(", ");

/**
 * A button that shows the character library (#330), read each time it is pressed: heroes to bring, or people who may turn up (#331).
 * `offered`: who of it is; `isKept`: who stays in the list whatever is searched for.
 */
function fromLibrary(
  library: Library,
  label: string,
  offered: (people: LibraryCharacter[]) => LibraryCharacter[],
  isKept: (one: LibraryCharacter) => boolean,
  pick: (one: LibraryCharacter) => HTMLElement,
) {
  const status = el("p", { class: "wizard-hint", role: "status" });
  const { list: picks, more, show } = partedList({ class: "library-picks" }, pick);
  let all: LibraryCharacter[] = [];
  const draw = () => {
    const kept = all.filter(isKept);
    const others = found(all, search.value, (one) => [one.Hero.Name, one.Hero.Concept]).filter((one) => !kept.includes(one));
    show([...kept, ...others]);
    status.textContent = all.length && !others.length && search.value.trim() ? "Nobody in the library has those words in their name or concept." : "";
  };
  const search = searchField("Search by name or concept", draw);
  /** Nobody is offered any more, until the button is pressed again. */
  const close = () => {
    all = [];
    search.value = "";
    search.hidden = true;
    show([]);
  };
  search.hidden = true;
  const open = button({ class: "add-character", text: label }, () => {
    status.textContent = "";
    void library().then(
      (people) => {
        all = offered(people);
        search.hidden = all.length < 2;
        draw();
        if (!people.length) status.textContent = "The character library is empty. Make someone there, or keep a hero from a story.";
        else if (!all.length) status.textContent = "The character library has only people to meet. Make a hero to play there, or keep one from a story.";
      },
      (error: Error) => (status.textContent = error.message),
    );
  });
  return { close, parts: [open, search, status, picks, more] };
}

/** A party of the player's own: one to four cards, each made here or brought from the library. */
export interface PartyForm {
  root: HTMLElement;
  choices: () => PcChoice[];
  /** Put these characters in place of the ones there. */
  fill: (choices: PcChoice[]) => void;
}

/** `showReasons`: tells why somebody of the library cannot come. */
export function createParty(offer: CreationView, library: Library, showReasons: (reasons: string[]) => void): PartyForm {
  const party = el("ol", { class: "party-cards" });
  const characters: CharacterCard[] = [];
  const add = button(
    { class: "add-character" },
    () => {
      if (characters.length >= offer.MaxParty) return;
      const card = new CharacterCard(offer, remove);
      characters.push(card);
      refresh();
      card.focus();
    },
    quill(),
    "Add a character",
  );
  const refresh = () => {
    party.replaceChildren(...characters.map((card) => card.root));
    add.disabled = characters.length >= offer.MaxParty;
    party.classList.toggle("alone", characters.length === 1);
  };
  const remove = (card: CharacterCard) => {
    if (characters.length === 1) return;
    const place = characters.indexOf(card);
    characters.splice(place, 1);
    refresh();
    characters[Math.min(place, characters.length - 1)].focus(); // the button pressed went with its card
  };
  characters.push(new CharacterCard(offer, remove));
  refresh();

  const heroes = (people: LibraryCharacter[]) => people.filter((one) => !one.Meet);
  const bring = fromLibrary(library, "Bring one from the library", heroes, () => false, (one) => {
    const pick = button({ class: "plain-button", text: called(one) }, () => {
      if (one.Problems.length) return showReasons([`${one.Hero.Name || one.Id} mended in the character library first: ${one.Problems.join("; ")}`]);
      const empty = characters.find((card) => card.blank());
      if (!empty && characters.length >= offer.MaxParty) return showReasons([`room for them: the party is at most ${offer.MaxParty}`]);
      const card = empty ?? new CharacterCard(offer, remove);
      if (!empty) characters.push(card);
      card.fill(one.Hero);
      bring.close();
      refresh();
      card.focus();
    });
    return el("li", {}, pick);
  });
  return {
    root: el("fieldset", { class: "wizard-section" }, el("legend", { text: "The party" }), el("div", { class: "party-more" }, ...bring.parts), party, el("div", { class: "party-more" }, add)),
    choices: () => characters.map((card) => card.choice()),
    fill: (choices) => {
      const cast = choices.slice(0, offer.MaxParty).map((choice) => {
        const card = new CharacterCard(offer, remove);
        card.fill(choice);
        return card;
      });
      if (cast.length) characters.splice(0, characters.length, ...cast);
      refresh();
    },
  };
}

/** What is kept of the form over a reload: the world on it, and those that a roll wrote over. */
export type KeptWorld = Written & { Aside?: WorldChoice[] };

/** The wizard's form. Built once and kept by the caller, so what is typed survives the panel's re-renders. */
export interface Wizard {
  root: HTMLElement;
  /** What the reader has written, to keep over a reload; none while the form is as it was made. */
  written: () => KeptWorld | undefined;
}

/** The difficulty (#154): it picks the encounter budget. Normal to begin with; `kept`: the one chosen before. */
export function createDifficulty(offer: CreationView, kept?: Difficulty) {
  const input = select({ name: "difficulty" }, offer.Difficulties.map((choice) => [choice.Key, `${choice.Name}: ${choice.About}`]));
  input.value = kept ?? offer.Difficulty;
  return { input, field: field("Difficulty", input, "How strong the foes the tale brings on may be.") };
}

/** `kept`: a world written before a reload, put back in the form. */
export function createWizard(offer: CreationView, actions: WizardActions, kept?: KeptWorld): Wizard {
  const world = {
    Title: line("title", offer.MaxTitle, "The Lantern Road"),
    Genre: lines("genre", offer.MaxLine, "low fantasy on a cold, foggy coast"),
    Tone: lines("tone", offer.MaxLine, "wry and warm, with real danger"),
    Magic: lines("magic", offer.MaxLine, "rare and feared; hedge-witches and old relics"),
    Limits: lines("limits", offer.MaxLine, "no gods walk the world; the dead stay dead"),
    Place: line("place", offer.MaxName, "Mill Ford"),
    PlaceDescription: lines("place-description", offer.MaxLine, "A ford by a ruined mill, where the old road crosses the river."),
    PlaceLooks: lines("place-looks", offer.MaxLine, "a shallow river crossing beside a ruined stone watermill, willows, a muddy road"),
    Weather: line("weather", offer.MaxLine, "a thin cold rain"),
  };
  // The art style (#10): a preset, never free text; the server holds each one's prompt. Kept when a world is rolled.
  const style = select({ name: "art-style" }, offer.Styles.map((preset) => [preset.Key, preset.Name]));
  const { input: difficulty, field: difficultyField } = createDifficulty(offer); // kept when a world is rolled
  const hour = select({ name: "start-hour" }, Array.from({ length: 24 }, (_, value) => [String(value), hourName(value)]));
  hour.value = "9";

  /** Who is ticked: the name of each by their id. The server says who cannot come, and why. */
  const chosen = new Map<string, string>();
  /** People to meet first: they are here for this. */
  const turningUp = (people: LibraryCharacter[]) => {
    for (const id of chosen.keys()) if (!people.some((one) => one.Id === id)) chosen.delete(id); // deleted meanwhile
    return [...people.filter((one) => one.Meet), ...people.filter((one) => !one.Meet)];
  };
  const meet = fromLibrary(actions.library, "Choose from the library", turningUp, (one) => chosen.has(one.Id), (one) => {
    const box = el("input", { type: "checkbox", name: "may-turn-up", value: one.Id });
    box.checked = chosen.has(one.Id);
    box.addEventListener("change", () => {
      if (!box.checked) return void chosen.delete(one.Id);
      chosen.set(one.Id, one.Hero.Name);
      // Their portrait may be painted before the tale needs it (#635); without one it is drawn there.
      if (!one.Portrait) void askFaces([], [one.Id]).catch(() => undefined);
    });
    return el("li", {}, el("label", { class: "choice" }, box, called(one)));
  });

  const { root: errors, show: showReasons } = reasonsBox("Not yet. First:");
  const party = createParty(offer, actions.library, showReasons);
  const currentWorld = (): WorldChoice => ({
    Title: world.Title.value,
    Genre: world.Genre.value,
    Tone: world.Tone.value,
    Magic: world.Magic.value,
    Limits: world.Limits.value,
    ArtStyle: "", // the preset's prompt stands in for it on the server
    Place: world.Place.value,
    PlaceDescription: world.PlaceDescription.value,
    PlaceLooks: world.PlaceLooks.value,
    Weather: world.Weather.value,
    StartHour: Number(hour.value),
    Party: party.choices(),
  });
  const current = (): Written => ({
    World: currentWorld(),
    Style: style.value,
    Difficulty: difficulty.value as Difficulty,
    Brief: talk.brief(), // no talk: left out of the request
    Said: talk.said(),
    People: [...chosen.keys()],
  });

  // "Surprise me" (#42): one line asks for a whole world and party, which fills the form to be changed at will.
  const surpriseLine = line("surprise", offer.MaxLine, "a heist in a city of canals");
  const surpriseButton = button({ class: "surprise" }, () => void roll(surpriseLine.value), quill(), "Surprise me");
  const surpriseStatus = el("p", { class: "wizard-hint surprise-status", role: "status" });
  const fill = (rolled: WorldChoice) => {
    for (const key of Object.keys(world) as (keyof typeof world)[]) world[key].value = String(rolled[key] ?? "");
    if (Number.isInteger(rolled.StartHour) && rolled.StartHour >= 0 && rolled.StartHour <= 23) hour.value = String(rolled.StartHour);
    party.fill(rolled.Party);
  };
  // What the player wrote and a roll wrote over is put aside, and one press brings it back. The world that stood there
  // then waits its turn behind the others, so nothing is lost by a press either.
  const aside: WorldChoice[] = [...(kept?.Aside ?? [])];
  const asMade = JSON.stringify(currentWorld());
  let asRolled = "";
  const bringBack = button({ class: "talk-choice", hidden: aside.length === 0, text: "Bring back what was here before" }, () => {
    const earlier = aside.pop();
    if (!earlier) return;
    aside.unshift(currentWorld());
    fill(earlier);
    showReasons([]); // they were about the other world
    surpriseStatus.textContent = "It is as it was before. Press again for the other.";
  });
  const roll = async (from: string) => {
    if (surpriseButton.disabled) return void (surpriseStatus.textContent = "Still rolling the last world: ask again when it is here.");
    const pressed = document.activeElement === surpriseButton;
    surpriseButton.disabled = bringBack.disabled = true;
    surpriseStatus.textContent = "Rolling a world…";
    surpriseStatus.scrollIntoView({ block: "center" }); // the news of it, and the title it fills, are in view
    try {
      const before = talk.brief();
      // The names that no rolled hero may have.
      const taken = [...(before ? [...before.People, ...before.Places] : []).map((one) => one.Name), ...chosen.values()];
      const rolled = await actions.roll(from, taken);
      const there = currentWorld();
      if (![asMade, asRolled].includes(JSON.stringify(there))) aside.push(there);
      fill(rolled.World);
      asRolled = JSON.stringify(currentWorld());
      bringBack.hidden = aside.length === 0;
      const asked = talk.brief(); // it may have come while the world was rolled
      surpriseStatus.textContent =
        asked && asked.Premise !== from
          ? "Here is a world. The tale you asked for above still goes with it: leave it out if it no longer fits."
          : "Here is a world. Change anything you like, then begin.";
      // Core checks the form as it now stands (a rolled value the form cannot hold has fallen back).
      showReasons(await actions.check(current()));
    } catch (error) {
      surpriseStatus.textContent = `No world came: ${(error as Error).message}`;
    } finally {
      surpriseButton.disabled = bringBack.disabled = false;
      if (pressed) focusUnlessMoved(surpriseButton); // which lost the focus as it was greyed out
    }
  };
  // The quest builder (#222): its brief's premise is the line a world is rolled from, when the reader asks for one.
  const talk = createTalk(offer, { ...actions, rollFrom: (brief) => void roll(brief.Premise) });
  surpriseLine.addEventListener("keydown", (event) => {
    if (event.key !== "Enter") return;
    event.preventDefault(); // not the form's submit
    void roll(surpriseLine.value);
  });
  const submit = el("button", { type: "submit", class: "begin" }, quill(), "Begin this tale");

  const form = el(
    "form",
    { class: "wizard", novalidate: true },
    el("h2", { class: "panel-title" }, svg(icons.quill, "panel-icon"), el("span", { text: "A Tale of Your Own" })),
    el("p", {
      class: "wizard-intro",
      text: "Choose a world and who travels in it. The words in italics are only examples: write your own, or let “Surprise me” fill in the world and the party.",
    }),
    talk.root,
    el(
      "fieldset",
      { class: "wizard-section surprise-section" },
      el("legend", { text: "Surprise me" }),
      field("One line", surpriseLine, "A world and party from a line; leave it empty for anything. You can change it all after."),
      surpriseButton,
      surpriseStatus,
      bringBack,
    ),
    el(
      "fieldset",
      { class: "wizard-section" },
      el("legend", { text: "The world" }),
      field("Title", world.Title),
      field("Genre", world.Genre),
      field("Tone", world.Tone),
      field("Magic", world.Magic, "How it works and what it costs."),
      field("Limits", world.Limits, "What never happens in this world."),
      field("Art style", style, "Every picture of the tale is drawn in this style: portraits, pages and cover."),
      difficultyField,
    ),
    el(
      "fieldset",
      { class: "wizard-section" },
      el("legend", { text: "Where it begins" }),
      field("Place", world.Place),
      field("Description", world.PlaceDescription, "What the party finds there."),
      field("Looks", world.PlaceLooks, "For the pictures."),
      field("Weather", world.Weather),
      field("Hour", hour),
    ),
    party.root,
    el(
      "fieldset",
      { class: "wizard-section" },
      el("legend", { text: "Who may turn up" }),
      el("p", { class: "wizard-hint", text: "Up to three people from your library get a part in the tale, as their page there describes them." }),
      ...meet.parts,
    ),
    errors,
    el("div", { class: "wizard-actions" }, button({ class: "wizard-back", text: "Back to the library" }, actions.back), submit),
  );

  enterMovesOn(form, surpriseLine);

  form.addEventListener("submit", (event) => {
    event.preventDefault();
    const waits = [talk.unfinished(), surpriseButton.disabled ? "the world being rolled: wait for it, then begin" : undefined].filter((wait) => wait !== undefined);
    if (waits.length) return showReasons(waits);
    submit.disabled = true;
    errors.hidden = true;
    void actions.begin(current()).then((reasons) => {
      submit.disabled = false;
      if (!reasons.length) return;
      focusUnlessMoved(submit); // which lost the focus as it was greyed out
      showReasons(reasons);
    });
  });

  // A world kept over a reload (#480). Its talk and who may turn up are not kept: the reader is told if there were any.
  const untouched = JSON.stringify(current());
  if (kept) {
    style.value = kept.Style;
    difficulty.value = kept.Difficulty;
    fill(kept.World);
    const lost = [kept.Brief && "the talk", kept.People?.length && "who may turn up"].filter(Boolean).join(" and ");
    surpriseStatus.textContent = `Your world is as you left it${lost ? `, but not ${lost}` : ""}.`;
  }
  return {
    root: form,
    written: () => {
      const written = current();
      return JSON.stringify(written) === untouched && !aside.length ? undefined : { ...written, Aside: aside };
    },
  };
}
