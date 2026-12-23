// The ribbon panels: Party (sheets and packs), Quests, Places, Journal, Bestiary, Gallery, and the Library.
import type { ChapterView, ChronicleView, ItemView, MemberView, Page, PersonView, PlaceView, QuestView, StoryHeader, StoryView, Tale } from "./api.js";
import { storyFile } from "./api.js";
import { coin, el, roman, signed, svg } from "./dom.js";
import { bust, icons, itemIcon } from "./icons.js";
import { bindLink } from "./bind.js";

export type PanelName = "party" | "quests" | "places" | "journal" | "bestiary" | "gallery" | "library" | "characters" | "wizard" | "next-book" | "screen";

export interface PanelActions {
  goToPage: (number: number) => void;
  openStory: (id: string) => void;
  newStory: (tale: string) => void;
  /** Begin the book after a closed one (#223). */
  sequel: (id: string) => void;
  writeOwn: () => void;
  /** Open the character library (#330). */
  characters: () => void;
  /** Keep a party member in the character library. */
  keep: (id: string) => Promise<void>;
  /** Fork the open story at a page and open the new story there. */
  fork: (page: number) => void;
  /** Send a slash command, as if it was written in the quill. */
  command: (typed: string) => void;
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
  const pack = (words: string) => (carried.length ? el("ul", { class: "items" }, ...carried.map(itemCard)) : empty(words));
  if (character.Animal)
    return el("section", { class: "inventory", "aria-label": `What ${character.Name} carries` }, el("h4", { text: "Carries" }), pack("It carries nothing."));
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
    pack("The pack is empty."),
  );
}

/** Who a cameo shows: a party member, or anyone else the party has met. */
type Sitter = Pick<MemberView, "Name" | "Visual" | "Portrait">;

/** The drawn portrait in an oval cameo (head and shoulders), or the engraved bust and initial until it is drawn. */
const portrait = (character: Sitter, storyId: string) =>
  cameo(character, character.Portrait && storyFile(storyId, character.Portrait, `${character.Name}: ${character.Visual}`));

export function cameo(character: Omit<Sitter, "Portrait">, url: string | undefined): HTMLElement {
  if (!url)
    return el("div", { class: "portrait", title: character.Visual }, svg(bust), el("span", { class: "portrait-initial", text: character.Name.slice(0, 1) }));
  return el(
    "a",
    { class: "portrait drawn", href: url, target: "_blank", rel: "noopener", title: `${character.Name}: ${character.Visual}` },
    el("img", { class: "portrait-image", src: url, alt: `Portrait of ${character.Name}` }),
  );
}

/** How the character looked before (#44): their earlier portraits, oldest first, as small cameos. */
function likenesses(character: MemberView, storyId: string): HTMLElement | null {
  const earlier = character.EarlierPortraits ?? [];
  if (!earlier.length) return null;
  return el(
    "div",
    { class: "likenesses" },
    el("span", { class: "likenesses-label", text: earlier.length === 1 ? "Earlier likeness" : "Earlier likenesses" }),
    el(
      "ul",
      { class: "likenesses-list" },
      ...earlier.map((path) => el("li", { class: "likeness" }, portrait({ Name: character.Name, Visual: character.Visual, Portrait: path }, storyId))),
    ),
  );
}

/** Keep this hero for other stories (#330). */
function keepButton(character: MemberView, actions: PanelActions): HTMLElement | null {
  if (!character.ClassName) return null;
  const keep = el("button", { type: "button", class: "plain-button quiet member-keep", text: "Keep in the character library" });
  keep.addEventListener("click", () => {
    keep.disabled = true;
    void actions.keep(character.Id).then(
      () => (keep.textContent = "Kept in the character library"),
      () => (keep.disabled = false),
    );
  });
  return keep;
}

function memberCard(character: MemberView, storyId: string, actions: PanelActions): HTMLElement {
  const animal = character.Animal;
  const classLine = animal
    ? `Animal companion (${animal.Kind})`
    : [character.ClassName, character.ClassName ? `level ${character.Level}` : "", character.Pronouns].filter(Boolean).join(", ");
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
        character.Joined ? el("p", { class: "member-joined", text: `${animal ? "Joined" : "Companion, joined"} ${character.Joined}` }) : null,
        el("p", { class: "member-concept", text: animal ? animal.Attack : character.Concept }),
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
    likenesses(character, storyId),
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
    keepButton(character, actions),
  );
}

function party(view: StoryView, actions: PanelActions): HTMLElement[] {
  return [
    title("The Party", icons.people),
    el("p", { class: "panel-sub", text: ["As the tale stands now", view.Clock, view.Weather].filter(Boolean).join(" · ") }),
    view.Party.length ? el("div", { class: "members" }, ...view.Party.map((character) => memberCard(character, view.Header.Id, actions))) : empty("No one has joined the tale yet."),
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
    { "data-place": place.Id, class: `place${place.Here ? " here" : ""}${place.Visited ? " visited" : ""}` },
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

// ---------- The atlas: places and exits drawn as an old map ----------

const SVG_NS = "http://www.w3.org/2000/svg";
const MAP_WIDTH = 600;
const MAP_HEIGHT = 360;

function inkElement(tag: string, attributes: Record<string, string | number>, text?: string): SVGElement {
  const element = document.createElementNS(SVG_NS, tag);
  for (const [name, value] of Object.entries(attributes)) element.setAttribute(name, String(value));
  if (text !== undefined) element.textContent = text;
  return element;
}

/** A small stable number from a string, so the hand-drawn wobble never changes between renders. */
function wobble(text: string): number {
  return [...text].reduce((hash, character) => (hash * 31 + character.charCodeAt(0)) % 1000, 7) / 1000 - 0.5;
}

/** Breadth-first rings outward from the party's place (or the first one); unreached places start new rings. */
function rings(places: PlaceView[]): PlaceView[][] {
  const known = new Map(places.map((place) => [place.Id, place]));
  const neighbours = (place: PlaceView) =>
    places.filter((other) => other.Id !== place.Id && (place.Exits.some((exit) => exit.To === other.Id) || other.Exits.some((exit) => exit.To === place.Id)));
  const root = places.find((place) => place.Here) ?? places[0];
  const levels: PlaceView[][] = [];
  const seen = new Set<string>();
  let frontier: PlaceView[] = root ? [root] : [];
  while (frontier.length || seen.size < known.size) {
    if (!frontier.length) frontier = [places.find((place) => !seen.has(place.Id))!];
    frontier.forEach((place) => seen.add(place.Id));
    levels.push(frontier);
    frontier = [...new Set(frontier.flatMap(neighbours))].filter((place) => !seen.has(place.Id));
  }
  return levels;
}

function compassRose(x: number, y: number): SVGElement {
  const group = inkElement("g", { class: "map-compass", transform: `translate(${x} ${y})` });
  group.append(
    inkElement("circle", { r: 20, class: "map-ring" }),
    inkElement("path", { d: "M0-30 6-6 0 0-6-6ZM0 30 6 6 0 0-6 6ZM-30 0-6-6 0 0-6 6ZM30 0 6-6 0 0 6 6Z", class: "map-rose" }),
    inkElement("text", { y: -34, "text-anchor": "middle", class: "map-north" }, "N"),
  );
  return group;
}

function atlas(places: PlaceView[], onPick: (place: PlaceView) => void): SVGElement {
  const map = inkElement("svg", { viewBox: `0 0 ${MAP_WIDTH} ${MAP_HEIGHT}`, class: "atlas", role: "img", "aria-label": "Map of the places the party knows" });
  const positions = new Map<string, { x: number; y: number }>();
  rings(places).forEach((level, depth) =>
    level.forEach((place, index) => {
      const angle = (2 * Math.PI * (index + 0.5)) / level.length + depth * 0.9 - Math.PI / 2;
      positions.set(place.Id, depth === 0 && level.length === 1
        ? { x: MAP_WIDTH / 2, y: MAP_HEIGHT / 2 }
        : { x: MAP_WIDTH / 2 + Math.cos(angle) * depth * 150, y: MAP_HEIGHT / 2 + Math.sin(angle) * depth * 95 });
    }),
  );
  map.append(inkElement("rect", { x: 6, y: 6, width: MAP_WIDTH - 12, height: MAP_HEIGHT - 12, class: "map-frame", rx: 4 }));
  const byId = new Map(places.map((place) => [place.Id, place]));
  const roads = new Set<string>();
  places.forEach((place) =>
    place.Exits.forEach((exit) => {
      const from = positions.get(place.Id);
      const to = positions.get(exit.To);
      const key = [place.Id, exit.To].sort().join("|");
      if (!from || !to || roads.has(key) || place.Id === exit.To) return;
      roads.add(key);
      const both = place.Visited && byId.get(exit.To)?.Visited;
      const bend = wobble(key) * 60;
      const middleX = (from.x + to.x) / 2 - (to.y - from.y) * 0.12 + bend * 0.3;
      const middleY = (from.y + to.y) / 2 + (to.x - from.x) * 0.12 + bend;
      map.append(inkElement("path", { d: `M${from.x} ${from.y}Q${middleX} ${middleY} ${to.x} ${to.y}`, class: `map-road${both ? "" : " unvisited"}` }));
    }),
  );
  places.forEach((place) => {
    const at = positions.get(place.Id)!;
    const group = inkElement("g", {
      class: `map-place${place.Here ? " here" : ""}${place.Visited ? " visited" : " unvisited"}`,
      transform: `translate(${at.x} ${at.y})`,
      "data-place": place.Id,
      tabindex: 0,
      role: "link",
      "aria-label": place.Name,
    });
    group.append(
      // An unseen hit area over the dot and its name, so a click between them still picks the place.
      inkElement("rect", { x: -48, y: -32, width: 96, height: 66, class: "map-hit" }),
      inkElement("circle", { r: place.Here ? 11 : 8, class: "map-dot" }),
      inkElement("text", { y: 26, "text-anchor": "middle", class: "map-label" }, place.Name),
    );
    if (place.Here) group.append(inkElement("path", { d: "M0-30 5-20h-10Z", class: "map-here-mark" }));
    group.addEventListener("click", () => onPick(place));
    group.addEventListener("keydown", (event) => {
      if ((event as KeyboardEvent).key === "Enter") onPick(place);
    });
    map.append(group);
  });
  map.append(compassRose(MAP_WIDTH - 56, 58));
  return map;
}

function placesPanel(places: PlaceView[]): HTMLElement[] {
  if (!places.length) return [empty("Nowhere yet.")];
  const list = el("ul", { class: "places" }, ...places.map(placeCard));
  const pick = (place: PlaceView) => {
    const entry = list.querySelector<HTMLElement>(`[data-place="${CSS.escape(place.Id)}"]`);
    entry?.scrollIntoView({ behavior: "smooth", block: "center" });
    entry?.classList.add("flash");
    setTimeout(() => entry?.classList.remove("flash"), 1400);
  };
  return [el("div", { class: "atlas-wrap" }, atlas(places, pick) as unknown as Node), list];
}

/** "the opening", "page 7", "the opening to page 6", "pages 7 to 12" (as the bound book's contents). */
function chapterPages(chapter: ChapterView): string {
  if (chapter.First === chapter.Last) return chapter.First === 0 ? "the opening" : `page ${chapter.First}`;
  return chapter.First === 0 ? `the opening to page ${chapter.Last}` : `pages ${chapter.First} to ${chapter.Last}`;
}

/** "In brief: the opening to page 7", "In brief: pages 8 to 15" (a chronicle entry's heading, #29). */
function chronicleHeading(chronicle: ChronicleView): string {
  const span =
    chronicle.From === chronicle.Through
      ? chronicle.From === 0
        ? "the opening"
        : `page ${chronicle.From}`
      : chronicle.From === 0
        ? `the opening to page ${chronicle.Through}`
        : `pages ${chronicle.From} to ${chronicle.Through}`;
  return `In brief: ${span}`;
}

/** The Journal's contents page (#39): each chapter, its title and pages; a click opens its first page. */
function contents(chapters: ChapterView[], current: number): HTMLElement | null {
  if (!chapters.length) return null;
  return el(
    "nav",
    { class: "contents", "aria-label": "Contents" },
    el("h3", { class: "contents-title", text: "Contents" }),
    el(
      "ol",
      { class: "contents-list" },
      ...chapters.map((chapter) =>
        el(
          "li",
          { class: current >= chapter.First && current <= chapter.Last ? "contents-chapter current" : "contents-chapter" },
          el(
            "button",
            { type: "button", class: "contents-button", "data-page": chapter.First, "data-chapter": chapter.Number },
            el("span", { class: "contents-number", text: `Chapter ${roman(chapter.Number)}` }),
            el("span", { class: "contents-name", text: chapter.Title }),
            el("span", { class: "contents-pages", text: chapterPages(chapter) }),
          ),
        ),
      ),
    ),
  );
}

function journal(view: StoryView, actions: PanelActions, current: number): HTMLElement[] {
  const chapters = view.Chapters ?? [];
  const beginning = (number: number) => chapters.find((chapter) => chapter.First === number);
  return [
    title("The Journal", icons.book),
    bindLink(view.Header.Id),
    contents(chapters, current),
    el(
      "ol",
      { class: "journal" },
      ...view.Journal.flatMap((entry) => {
        const chapter = beginning(entry.Number);
        const head = chapter
          ? el(
              "li",
              { class: "journal-chapter", "data-chapter": chapter.Number },
              el("span", { class: "journal-chapter-number", text: `Chapter ${roman(chapter.Number)}` }),
              el("span", { class: "journal-chapter-name", text: chapter.Title }),
            )
          : null;
        const line = el(
          "li",
          { class: entry.Number === current ? "entry current" : "entry" },
          el(
            "button",
            { type: "button", class: "entry-button", "data-page": entry.Number },
            el("span", { class: "entry-number", text: entry.Number === 0 ? "Opening" : `Page ${entry.Number}` }),
            entry.Input ? el("span", { class: "entry-input", text: entry.Input }) : null,
            el("span", { class: "entry-summary", text: entry.Summary || (entry.Number === 0 ? "The tale begins." : "") }),
          ),
          el("button", { type: "button", class: "entry-fork", "data-fork": entry.Number, text: "Tell it another way from here" }),
          // Asked at the table on this page (#120): kept with it, torn out with it.
          entry.Asides?.length
            ? el(
                "ul",
                { class: "entry-asides", "aria-label": "Asked at the table" },
                ...entry.Asides.map((aside) =>
                  el(
                    "li",
                    { class: "entry-aside" },
                    el("span", { class: "entry-aside-question", text: aside.Question }),
                    el("span", { class: "entry-aside-answer", text: aside.Answer }),
                  ),
                ),
              )
            : null,
        );
        // The chronicle entry written after this page (#29): what happened on its pages, in short.
        const brief = entry.Chronicle
          ? el(
              "li",
              { class: "journal-chronicle", "data-through": entry.Chronicle.Through },
              el("span", { class: "journal-chronicle-heading", text: chronicleHeading(entry.Chronicle) }),
              el("p", { class: "journal-chronicle-text", text: entry.Chronicle.Text }),
            )
          : null;
        const nodes: (HTMLElement | null)[] = [head, line, brief];
        return nodes.filter((node): node is HTMLElement => node !== null);
      }),
    ),
  ]
    .filter((node): node is HTMLElement => node !== null)
    .map((node) => {
      node.querySelectorAll<HTMLButtonElement>(".entry-button, .contents-button").forEach((button) =>
        button.addEventListener("click", () => actions.goToPage(Number(button.dataset.page))),
      );
      node.querySelectorAll<HTMLButtonElement>(".entry-fork").forEach((button) =>
        button.addEventListener("click", () => actions.fork(Number(button.dataset.fork))),
      );
      return node;
    });
}

// ---------- Gallery ----------

/** One plate in the gallery: the picture, or the shot it will show on an empty plate; a click opens its page. */
function galleryPlate(page: Page, view: StoryView, actions: PanelActions): HTMLElement {
  const opening = page.Number === 0;
  const picture = page.Image
    ? el("img", {
        class: "gallery-image",
        src: storyFile(view.Header.Id, page.Image, page.ImagePrompt),
        alt: page.Shot?.Shot ?? (opening ? `Frontispiece: ${view.Header.Title}` : `Plate ${roman(page.Number)}`),
        loading: "lazy",
      })
    : el(
        "span",
        { class: "gallery-empty" },
        el("span", { class: "gallery-shot", text: page.Shot?.Shot ?? (opening ? view.Header.Title : "No shot was set down for this plate.") }),
        el("span", { class: "gallery-note", text: "Plate to be drawn" }),
      );
  const open = el(
    "button",
    { type: "button", class: "gallery-button", "data-page": page.Number, title: opening ? "Open the opening page" : `Open page ${page.Number}` },
    el("span", { class: "gallery-frame" }, picture),
    el(
      "span",
      { class: "gallery-caption" },
      el("span", { class: "gallery-number", text: opening ? "Frontispiece" : `Plate ${roman(page.Number)} · page ${page.Number}` }),
      el("span", { class: "gallery-action", text: opening ? view.Header.Title : page.Input }),
    ),
  );
  open.addEventListener("click", () => actions.goToPage(page.Number));
  return el("li", { class: page.Image ? "gallery-plate drawn" : "gallery-plate", "data-number": page.Number }, open);
}

/** Every plate of the story in one view, then the party's portraits. */
function gallery(view: StoryView, actions: PanelActions): HTMLElement[] {
  const drawn = view.Pages.filter((page) => page.Image).length;
  const count = view.Pages.length;
  return [
    title("The Gallery", icons.frame),
    el("p", { class: "panel-sub", text: `${drawn} of ${count} ${count === 1 ? "plate" : "plates"} engraved` }),
    el("ol", { class: "gallery" }, ...view.Pages.map((page) => galleryPlate(page, view, actions))),
    el("h4", { class: "gallery-heading", text: "The party" }),
    view.Party.length
      ? el(
          "ul",
          { class: "gallery-party" },
          ...view.Party.map((character) =>
            el(
              "li",
              { class: "gallery-sitter", "data-id": character.Id },
              portrait(character, view.Header.Id),
              el("span", { class: "gallery-sitter-name", text: character.Name }),
            ),
          ),
        )
      : empty("No one has joined the tale yet."),
  ];
}

// ---------- Bestiary ----------

const fates: Record<PersonView["Fate"], string> = {
  slain: "Slain",
  dead: "Dead",
  fallen: "Fallen",
  fled: "Fled",
  here: "With the party",
  parted: "Parted",
};

/** A page reference that opens the page. */
function pageLink(number: number, actions: PanelActions, text = number === 0 ? "opening" : `p. ${number}`): HTMLElement {
  const link = el("button", { type: "button", class: "page-link", "data-page": number, title: number === 0 ? "Open the opening page" : `Open page ${number}`, text });
  link.addEventListener("click", () => actions.goToPage(number));
  return link;
}

/** Ask someone here to join the party (#224): how, and by whom. Greyed with the reason while they cannot be asked. */
function askToJoin(person: PersonView, party: MemberView[], actions: PanelActions): HTMLElement | null {
  if (!person.Ask) return null;
  const barred = person.Ask.Barred;
  const choice = (label: string, options: string[]) =>
    el("select", { "aria-label": label, disabled: barred !== undefined }, ...options.map((option) => el("option", { value: option, text: option })));
  const animal = person.Ask.Animal;
  // A stray may not be known for an animal yet: food is offered for anyone, and only an animal minds it.
  const how = choice("How to ask", [...(animal ? ["Animal Handling"] : ["Persuasion", "Deception", "Intimidation"]), "Food"]);
  const by = choice(
    "Who asks",
    party.filter((member) => member.Life === "alive" && !member.Animal).map((member) => member.Name),
  );
  const ask = el("button", { type: "submit", disabled: barred !== undefined }, animal ? "Win over" : "Ask to join");
  const form = el("form", { class: "person-ask" }, by, el("span", { text: animal ? "tries with" : "asks with" }), how, ask, barred ? el("p", { class: "person-barred", text: barred }) : null);
  form.addEventListener("submit", (event) => {
    event.preventDefault();
    actions.command(`/recruit ${person.Name} with ${how.value.toLowerCase()} by ${by.value}`);
  });
  return form;
}

function personCard(person: PersonView, view: StoryView, actions: PanelActions): HTMLElement {
  const storyId = view.Header.Id;
  const mood = person.Befriended ? "Befriended" : person.Attitude.charAt(0).toUpperCase() + person.Attitude.slice(1);
  const fate = fates[person.Fate] ?? person.Fate;
  const fatePage = person.FatePage;
  return el(
    "article",
    { class: `person fate-${person.Fate} attitude-${person.Attitude}${person.Befriended ? " befriended" : ""}`, "data-id": person.Id },
    el(
      "div",
      { class: "person-head" },
      portrait(person, storyId),
      el(
        "div",
        { class: "person-names" },
        el("h3", { class: "person-name", text: person.Name }),
        person.Pronouns ? el("p", { class: "member-class", text: person.Pronouns }) : null,
        el(
          "ul",
          { class: "tags", "aria-label": "Attitude and fate" },
          el("li", { class: "tag attitude", text: mood }),
          el("li", { class: "tag fate", title: fatePage !== undefined ? `On page ${fatePage}` : "" }, fate, fatePage !== undefined ? ` · p. ${fatePage}` : ""),
        ),
        el("p", { class: "person-description", text: person.Description }),
      ),
    ),
    el(
      "p",
      { class: "person-met" },
      "Met ",
      pageLink(person.Met, actions, person.Met === 0 ? "at the opening" : `on page ${person.Met}`),
      person.MetAt ? ` at ${person.MetAt}` : "",
      person.LastSeen !== person.Met
        ? el("span", {}, "; last seen ", pageLink(person.LastSeen, actions, `on page ${person.LastSeen}`), person.LastSeenAt && person.LastSeenAt !== person.MetAt ? ` at ${person.LastSeenAt}` : "")
        : null,
      ".",
    ),
    person.Notes.length > 1
      ? el(
          "ol",
          { class: "person-notes", "aria-label": "What the party saw" },
          ...person.Notes.slice(1).map((note) => el("li", {}, pageLink(note.Page, actions), el("span", { class: "person-note", text: note.Text }))),
        )
      : null,
    view.Ended ? null : askToJoin(person, view.Party, actions),
  );
}

function bestiary(view: StoryView, actions: PanelActions): HTMLElement[] {
  return [
    title("The Bestiary", icons.eye),
    el("p", { class: "panel-sub", text: "Every soul and creature the party has met, as last seen" }),
    view.People.length
      ? el("div", { class: "people" }, ...view.People.map((person) => personCard(person, view, actions)))
      : empty("The party has met no one yet."),
  ];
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

/** The story a volume stands beside: the one it was forked from, or the book it goes on from (#223). */
const besideOf = (story: StoryHeader) => story.Parent?.Story ?? story.Follows?.Story;

/** The shelf's order: each fork and next book right after its parent (and that one's own), the rest as given. One whose
 *  parent is not on the shelf stands where it is. */
export function underParents(stories: StoryHeader[]): StoryHeader[] {
  const ids = new Set(stories.map((story) => story.Id));
  const forksOf = (id: string) => stories.filter((story) => besideOf(story) === id);
  const withForks = (story: StoryHeader, seen: Set<string>): StoryHeader[] =>
    seen.has(story.Id) ? [] : [story, ...forksOf(story.Id).flatMap((fork) => withForks(fork, new Set([...seen, story.Id])))];
  return stories.filter((story) => !ids.has(besideOf(story) ?? "")).flatMap((story) => withForks(story, new Set()));
}

/** A volume's book (#38): its spine, and its cover, drawn by FLUX when it has one, over a tooled-leather design that
 *  shows when it has none (no ComfyUI, not drawn yet, or the picture fails to load). */
function tome(story: StoryHeader): HTMLElement {
  const cover = el(
    "span",
    { class: "cover" },
    el("span", { class: "cover-label" }, el("span", { class: "volume-title", text: story.Title })),
  );
  if (story.Cover) {
    const image = el("img", { class: "cover-image", src: storyFile(story.Id, story.Cover), alt: "", loading: "lazy" });
    image.addEventListener("error", () => {
      image.remove();
      cover.closest(".volume")?.classList.remove("has-cover");
    });
    cover.prepend(image);
  }
  return el(
    "span",
    { class: "tome" },
    el("span", { class: "spine", "aria-hidden": "true" }, el("span", { class: "spine-title", text: story.Title })),
    cover,
  );
}

function library(stories: StoryHeader[], tales: Tale[], currentId: string | undefined, actions: PanelActions): HTMLElement[] {
  const parentOf = (story: StoryHeader) => stories.find((other) => other.Id === story.Parent?.Story);
  const shelf = el(
    "ul",
    { class: "shelf" },
    ...underParents(stories).map((story) => {
      const parent = parentOf(story);
      const earlier = story.Parent ? undefined : stories.find((other) => other.Id === story.Follows?.Story);
      const button = el(
        "button",
        {
          type: "button",
          class: `volume${story.Id === currentId ? " current" : ""}${parent ? " fork" : ""}${story.Cover ? " has-cover" : ""}`,
          "data-story": story.Id,
        },
        tome(story),
        parent && story.Parent
          ? el("span", { class: "volume-parent", text: `Another telling of ${parent.Title}, from page ${story.Parent.Page}` })
          : earlier
            ? el("span", { class: "volume-parent", text: `Goes on from ${earlier.Title}` })
            : null,
        el("span", { class: "volume-date", text: new Date(story.Created).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "short" }) }),
        el("span", { class: "volume-id", text: story.Id }),
      );
      button.addEventListener("click", () => actions.openStory(story.Id));
      const next = story.MayFollow
        ? el("button", { type: "button", class: "plain-button volume-next", "data-next": story.Id, text: "Begin the next book" })
        : null;
      next?.addEventListener("click", () => actions.sequel(story.Id));
      return el("li", {}, button, next);
    }),
  );
  const characters = el("button", { type: "button", class: "plain-button", "data-characters": "", text: "Open the character library" });
  characters.addEventListener("click", () => actions.characters());
  return [
    title("The Library", icons.book),
    el("h4", { class: "library-heading", text: "Begin a new tale" }),
    el("ul", { class: "tales" }, ...tales.map((tale) => taleCard(tale, actions)), ownTaleCard(actions)),
    el("h4", { class: "library-heading", text: "Your characters" }),
    el("p", { class: "library-characters" }, characters),
    el("h4", { class: "library-heading", text: "On the shelves" }),
    stories.length ? shelf : empty("The shelves are bare."),
  ];
}

/** The contents of a panel (not the wizard's: main keeps its one form). */
export function panelContent(
  name: Exclude<PanelName, "characters" | "wizard" | "next-book" | "screen">,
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
      return party(view, actions);
    case "quests":
      return [
        title("Quests", icons.quill),
        view.Quests.length ? el("ul", { class: "quests" }, ...view.Quests.map(questCard)) : empty("No quest has been taken up yet."),
      ];
    case "places":
      return [
        title("Places Known", icons.map),
        ...placesPanel(view.Places),
      ];
    case "journal":
      return journal(view, actions, current);
    case "gallery":
      return gallery(view, actions);
    case "bestiary":
      return bestiary(view, actions);
  }
}
