// The ribbon panels: Party (sheets and packs), Quests, Places, Journal, and the Library of stories.
import type { ItemView, MemberView, PlaceView, QuestView, StoryHeader, StoryView, Tale } from "./api.js";
import { storyFile } from "./api.js";
import { coin, el, signed, svg } from "./dom.js";
import { bust, icons, itemIcon } from "./icons.js";
import { bindLink } from "./bind.js";

export type PanelName = "party" | "quests" | "places" | "journal" | "library" | "wizard";

export interface PanelActions {
  goToPage: (number: number) => void;
  openStory: (id: string) => void;
  newStory: (tale: string) => void;
  writeOwn: () => void;
}

const title = (text: string, icon: string) =>
  el("h2", { class: "panel-title" }, svg(icon, "panel-icon"), el("span", { text }));

const empty = (text: string) => el("p", { class: "panel-empty", text });

// ---------- Party ----------

function hpBar(character: MemberView): HTMLElement {
  const share = character.HpMax > 0 ? Math.max(0, Math.min(1, character.Hp / character.HpMax)) : 0;
  const level = share > 0.6 ? "hale" : share > 0.25 ? "hurt" : "grave";
  return el(
    "div",
    {
      class: `hp ${level}`,
      role: "meter",
      "aria-label": "Hit points",
      "aria-valuemin": 0,
      "aria-valuemax": character.HpMax,
      "aria-valuenow": character.Hp,
    },
    svg(icons.heart, "hp-icon"),
    el("div", { class: "hp-track" }, el("div", { class: "hp-fill", style: `width:${(share * 100).toFixed(1)}%` })),
    el(
      "span",
      { class: "hp-text" },
      `${character.Hp} / ${character.HpMax}`,
      character.HpTemp > 0 ? el("span", { class: "hp-temp", text: ` +${character.HpTemp}` }) : null,
    ),
  );
}

function tags(character: MemberView): HTMLElement | null {
  const items = [
    ...(character.Life !== "alive" ? [el("li", { class: `tag life-${character.Life}`, text: character.Life === "down" ? "Down" : "Dead" })] : []),
    ...character.Conditions.map((condition) => el("li", { class: "tag condition", text: condition })),
    ...(character.Exhaustion > 0 ? [el("li", { class: "tag exhaustion", text: `Exhaustion ${character.Exhaustion}` })] : []),
  ];
  return items.length ? el("ul", { class: "tags", "aria-label": "Conditions" }, ...items) : null;
}

function abilities(character: MemberView): HTMLElement {
  return el(
    "ul",
    { class: "abilities" },
    ...character.Abilities.map((ability) =>
      el(
        "li",
        { class: ability.Save ? "ability save" : "ability", title: `${ability.Name}${ability.Save ? " (saving throws proficient)" : ""}` },
        el("span", { class: "ability-key", text: ability.Key }),
        el("span", { class: "ability-modifier", text: signed(ability.Modifier) }),
        el("span", { class: "ability-score", text: String(ability.Score) }),
      ),
    ),
  );
}

function itemCard(item: ItemView): HTMLElement {
  const label = item.Category === "weapon" ? "In hand" : item.Category === "shield" ? "Borne" : "Worn";
  return el(
    "li",
    {
      class: `item category-${item.Category}${item.Equipped ? " equipped" : ""}`,
      title: [item.Name, item.Description, item.Inside ? `in the ${item.Inside}` : ""].filter(Boolean).join(" — "),
      "data-category": item.Category,
    },
    el("span", { class: "item-icon" }, svg(itemIcon(item))),
    el("span", { class: "item-name", text: item.Name }),
    item.Quantity > 1 ? el("span", { class: "item-quantity", text: `×${item.Quantity}` }) : null,
    item.Equipped ? el("span", { class: "item-equipped", text: label }) : null,
    item.ValueCp !== undefined ? el("span", { class: "item-value", text: coin(item.ValueCp) }) : null,
    item.Inside ? el("span", { class: "item-inside", text: `in ${item.Inside}` }) : null,
  );
}

function inventory(character: MemberView): HTMLElement {
  const equipped = character.Items.filter((item) => item.Equipped);
  const carried = character.Items.filter((item) => !item.Equipped);
  return el(
    "section",
    { class: "inventory", "aria-label": `${character.Name}'s pack` },
    el(
      "div",
      { class: "inventory-head" },
      el("h4", { text: "Worn and wielded" }),
      el("span", { class: "purse", title: "Coin" }, svg(icons.coin, "purse-icon"), coin(character.Gold)),
    ),
    equipped.length ? el("ul", { class: "items" }, ...equipped.map(itemCard)) : empty("Nothing in hand."),
    el("h4", { text: "In the pack" }),
    carried.length ? el("ul", { class: "items" }, ...carried.map(itemCard)) : empty("The pack is empty."),
  );
}

/** The drawn portrait in an oval cameo (head and shoulders), or the engraved bust and initial until it is drawn. */
function portrait(character: MemberView, storyId: string): HTMLElement {
  if (!character.Portrait)
    return el("div", { class: "portrait", title: character.Visual }, svg(bust), el("span", { class: "portrait-initial", text: character.Name.slice(0, 1) }));
  const url = storyFile(storyId, character.Portrait, `${character.Name}: ${character.Visual}`);
  return el(
    "a",
    { class: "portrait drawn", href: url, target: "_blank", rel: "noopener", title: `${character.Name}: ${character.Visual}` },
    el("img", { class: "portrait-image", src: url, alt: `Portrait of ${character.Name}` }),
  );
}

function memberCard(character: MemberView, storyId: string): HTMLElement {
  const classLine = [character.ClassName, character.ClassName ? `level ${character.Level}` : ""].filter(Boolean).join(", ");
  return el(
    "article",
    { class: `member life-${character.Life}`, "data-id": character.Id },
    el(
      "div",
      { class: "member-head" },
      portrait(character, storyId),
      el(
        "div",
        { class: "member-names" },
        el("h3", { class: "member-name", text: character.Name }),
        classLine ? el("p", { class: "member-class", text: classLine }) : null,
        el("p", { class: "member-concept", text: character.Concept }),
        el("p", { class: "member-description", text: character.Description }),
      ),
      el(
        "div",
        { class: "armor-class", title: "Armour Class" },
        svg(icons.armorClass),
        el("span", { class: "armor-class-number", text: String(character.ArmorClass) }),
        el("span", { class: "armor-class-label", text: "AC" }),
      ),
    ),
    hpBar(character),
    tags(character),
    abilities(character),
    character.Skills.length
      ? el(
          "p",
          { class: "skills" },
          el("span", { class: "skills-label", text: "Skilled in " }),
          ...character.Skills.flatMap((skill, index) => [
            index > 0 ? ", " : "",
            el("span", { class: skill.Expertise ? "skill expertise" : "skill", text: `${skill.Name} ${signed(skill.Bonus)}` }),
          ]),
        )
      : null,
    inventory(character),
  );
}

function party(view: StoryView): HTMLElement[] {
  return [
    title("The Party", icons.people),
    el("p", { class: "panel-sub", text: ["As the tale stands now", view.Clock, view.Weather].filter(Boolean).join(" · ") }),
    view.Party.length ? el("div", { class: "members" }, ...view.Party.map((character) => memberCard(character, view.Header.Id))) : empty("No one has joined the tale yet."),
  ];
}

// ---------- Quests, places, journal ----------

function questCard(quest: QuestView): HTMLElement {
  const mark = quest.Status === "completed" ? icons.check : quest.Status === "failed" ? icons.cross : icons.quill;
  const word = quest.Status === "completed" ? "Fulfilled" : quest.Status === "failed" ? "Failed" : "Under way";
  return el(
    "li",
    { class: `quest status-${quest.Status}` },
    el("span", { class: "quest-seal", title: word }, svg(mark)),
    el(
      "div",
      { class: "quest-body" },
      el("h3", { class: "quest-title" }, quest.Title, el("span", { class: "quest-status", text: word })),
      el("p", { class: "quest-goal", text: quest.Goal }),
      quest.Outcome ? el("p", { class: "quest-outcome", text: quest.Outcome }) : null,
      quest.Notes.length ? el("ul", { class: "quest-notes" }, ...quest.Notes.map((note) => el("li", { text: note }))) : null,
    ),
  );
}

function placeCard(place: PlaceView): HTMLElement {
  return el(
    "li",
    { class: `place${place.Here ? " here" : ""}${place.Visited ? " visited" : ""}` },
    el("span", { class: "place-mark" }, svg(place.Here ? icons.compass : icons.map)),
    el(
      "div",
      { class: "place-body" },
      el("h3", { class: "place-name" }, place.Name, place.Here ? el("span", { class: "place-here", text: "You are here" }) : null),
      el("p", { class: "place-description", text: place.Description }),
      place.Exits.length
        ? el(
            "ul",
            { class: "exits" },
            ...place.Exits.map((exit) => el("li", {}, el("span", { class: "exit-label", text: exit.Label }), ` → ${exit.ToName}`)),
          )
        : null,
    ),
  );
}

function journal(view: StoryView, actions: PanelActions, current: number): HTMLElement[] {
  return [
    title("The Journal", icons.book),
    bindLink(view.Header.Id),
    el(
      "ol",
      { class: "journal" },
      ...view.Journal.map((entry) =>
        el(
          "li",
          { class: entry.Number === current ? "entry current" : "entry" },
          el(
            "button",
            { type: "button", class: "entry-button", "data-page": entry.Number },
            el("span", { class: "entry-number", text: entry.Number === 0 ? "Opening" : `Page ${entry.Number}` }),
            entry.Input ? el("span", { class: "entry-input", text: entry.Input }) : null,
            el("span", { class: "entry-summary", text: entry.Summary || (entry.Number === 0 ? "The tale begins." : "") }),
          ),
        ),
      ),
    ),
  ].map((node) => {
    node.querySelectorAll<HTMLButtonElement>(".entry-button").forEach((button) =>
      button.addEventListener("click", () => actions.goToPage(Number(button.dataset.page))),
    );
    return node;
  });
}

// ---------- Library ----------

/** "And" between the last two names: "Mira and Bram", "Ysolde, Fenn and Tam". */
const names = (list: string[]) => (list.length < 2 ? list.join("") : `${list.slice(0, -1).join(", ")} and ${list[list.length - 1]}`);

function taleCard(tale: Tale, actions: PanelActions): HTMLElement {
  const begin = el("button", { type: "button", class: "begin", "data-tale": tale.Key }, svg(icons.quill, "begin-icon"), "Begin this tale");
  begin.addEventListener("click", () => actions.newStory(tale.Key));
  return el(
    "li",
    { class: "tale" },
    el("h3", { class: "tale-title", text: tale.Title }),
    el("p", { class: "tale-genre", text: tale.Genre }),
    tale.Party.length ? el("p", { class: "tale-party", text: `with ${names(tale.Party)}` }) : null,
    begin,
  );
}

/** The last card among the tales: a world and party of the reader's own (the wizard). */
function ownTaleCard(actions: PanelActions): HTMLElement {
  const write = el("button", { type: "button", class: "begin", "data-own": "" }, svg(icons.quill, "begin-icon"), "Write your own");
  write.addEventListener("click", () => actions.writeOwn());
  return el(
    "li",
    { class: "tale own-tale" },
    el("h3", { class: "tale-title", text: "A tale of your own" }),
    el("p", { class: "tale-genre", text: "Your world, your place, your party of one to four." }),
    write,
  );
}

function library(stories: StoryHeader[], tales: Tale[], currentId: string | undefined, actions: PanelActions): HTMLElement[] {
  const shelf = el(
    "ul",
    { class: "shelf" },
    ...stories.map((story) => {
      const button = el(
        "button",
        { type: "button", class: story.Id === currentId ? "volume current" : "volume", "data-story": story.Id },
        el("span", { class: "volume-title", text: story.Title }),
        el("span", { class: "volume-date", text: new Date(story.Created).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "short" }) }),
        el("span", { class: "volume-id", text: story.Id }),
      );
      button.addEventListener("click", () => actions.openStory(story.Id));
      return el("li", {}, button);
    }),
  );
  return [
    title("The Library", icons.book),
    el("h4", { class: "library-heading", text: "Begin a new tale" }),
    el("ul", { class: "tales" }, ...tales.map((tale) => taleCard(tale, actions)), ownTaleCard(actions)),
    el("h4", { class: "library-heading", text: "On the shelves" }),
    stories.length ? shelf : empty("The shelves are bare."),
  ];
}

/** The contents of a panel (not the wizard's: main keeps its one form). */
export function panelContent(
  name: Exclude<PanelName, "wizard">,
  view: StoryView | undefined,
  stories: StoryHeader[],
  tales: Tale[],
  current: number,
  actions: PanelActions,
): HTMLElement[] {
  if (name === "library") return library(stories, tales, view?.Header.Id, actions);
  if (!view) return [empty("Open a story from the library first.")];
  switch (name) {
    case "party":
      return party(view);
    case "quests":
      return [
        title("Quests", icons.quill),
        view.Quests.length ? el("ul", { class: "quests" }, ...view.Quests.map(questCard)) : empty("No quest has been taken up yet."),
      ];
    case "places":
      return [
        title("Places Known", icons.map),
        view.Places.length ? el("ul", { class: "places" }, ...view.Places.map(placeCard)) : empty("Nowhere yet."),
      ];
    case "journal":
      return journal(view, actions, current);
  }
}
