// One page of the story as a two-page spread: the plate (illustration) on the left, the text on the right.
import type { ChapterView, CombatantView, DealView, Page, PersonView, RolledDice, RollView } from "./api.js";
import { storyFile } from "./api.js";
import { button, curled, el, hasSpeech, paragraphs, roman, signed, svg } from "./dom.js";
import { corner, d20, fleuron, vine } from "./icons.js";
import { traderHere } from "./trade.js";

export interface PageContext {
  storyId: string;
  title: string;
  /** This page's dice, from the story view; undefined while the page is still being written. */
  dice?: RollView[];
  /** On a round page: the fight's round, and the order of battle as the page ends. */
  round?: number;
  order?: CombatantView[];
  /** The page is shown and its picture is being drawn. */
  engraving?: boolean;
  /** Its picture has still to be drawn. Neither: it has one, or never will. */
  toCome?: boolean;
  /** Draws the picture that this page missed (#594). */
  draw?: () => void;
  /** The chapter this page begins, if it begins one (#39). */
  chapter?: ChapterView;
  /** The tale ends on this page: every player character is dead (#126). A closing line goes under the narration. */
  ended?: boolean;
  /** What was bought and sold on this page (#328); and who the party can trade with now, on the latest page. */
  deals?: DealView[];
  /** What the player wrote, a command in words; unset while the page is written. */
  words?: string;
  gained?: string[]; // a line for each hero who gained a level on the page (#595)
  lasts?: string[]; // a line for each spell cast on the page that lasts only a minute
  traders?: PersonView[];
  trade?: (trader: string) => void;
  /** Where the journey that stopped on this page was going (#348), on the latest page. */
  going?: { Id: string; Name: string };
  goOn?: () => void;
  /** The gold that a robber asks for (#531), on the latest page. */
  demand?: { By: string; Sum: string };
  pay?: () => void;
}

const isOpening = (page: Page) => page.Number === 0;

/** The left page: an engraved frame holding the page's picture, or (until Phase 3) the shot it will show. */
export function leftPage(page: Page, context: PageContext): HTMLElement {
  const picture = page.Image
    ? el("img", { class: "plate-image", src: storyFile(context.storyId, page.Image, page.ImagePrompt), alt: page.Shot?.Shot ?? (isOpening(page) ? `Frontispiece: ${context.title}` : "") })
    : el(
        "div",
        { class: context.engraving ? "plate-placeholder engraving" : "plate-placeholder" },
        el("div", { class: "plate-hatch" }),
        el(
          "div",
          { class: "plate-vignette" },
          el("p", { class: "plate-shot", text: page.Shot?.Shot ?? (isOpening(page) ? context.title : "The illustrator has not yet drawn this plate.") }),
          page.Shot?.Mood ? el("p", { class: "plate-mood", text: page.Shot.Mood }) : null,
          context.engraving || context.toCome ? el("p", { class: "plate-note", text: context.engraving ? "The illustrator is at work" : "Plate to be drawn" }) : null,
          context.draw ? button({ class: "plain-button plate-draw", text: "Draw this picture" }, context.draw) : null,
        ),
      );

  const corners = ["top-left", "top-right", "bottom-left", "bottom-right"].map((position) =>
    svg(corner, `plate-corner ${position}`),
  );

  const [number, words] = isOpening(page) ? ["Frontispiece.", context.title] : [`Plate ${roman(page.Number)}.`, page.Summary || ""];
  const caption = el("p", { class: "plate-caption" }, el("span", { class: "plate-number", text: number }), " ", words);

  return el(
    "div",
    { class: "page-content plate-page", "data-number": page.Number },
    el("div", { class: "plate-frame" }, ...corners, el("figure", { class: "plate" }, picture)),
    caption,
    el("div", { class: "folio folio-left", "aria-hidden": "true" }),
  );
}

const outcomeWords: Record<string, string> = {
  success: "Success",
  failure: "Failure",
  hit: "Hit",
  critical: "Critical hit",
  miss: "Miss",
  win: "Wins",
  loss: "Loses",
  refused: "Cannot",
  healed: "Healed",
  initiative: "Initiative",
  skipped: "Turn lost",
  closed: "Closes in",
};

/** The mark in the seal of a turn with no die: never a number, so never a "0". */
const noDieMarks: Record<string, string> = { refused: "✕", skipped: "–", closed: "→" };

/** A die of wax with its number in it; the shape tells the die. */
const waxDie = (sides: number, number: number) =>
  el(
    "div",
    { class: `wax-die die-d${sides}` },
    el("div", { class: "seal" }, el("span", { class: "seal-number", text: String(number) })),
  );

/** "5 + 3 + 2 = 10": each die, then what is added. One die with nothing added is its own sum. */
function diceSum(faces: number[], modifier: number) {
  const total = faces.reduce((sum, face) => sum + face, modifier);
  const added = modifier ? ` ${signed(modifier).replace(/^([+−])/, "$1 ")}` : "";
  const text = faces.length > 1 || modifier ? `${faces.join(" + ")}${added} = ${total}` : String(total);
  return { text, total };
}

const damageSum = (dice: RolledDice[]) =>
  diceSum(
    dice.flatMap((group) => group.Faces),
    dice.reduce((sum, group) => sum + group.Modifier, 0),
  );

/** The damage dice, small beside what rolled them, each size with what is added to it. Dice that something adds to the blow say what. */
function damageDice(dice: RolledDice[]) {
  const thrown = dice.filter((group) => group.Faces.length > 0);
  return el(
    "div",
    { class: "damage-dice", title: thrown.map(({ Faces, Sides, From }) => `${From ? `${From}: ` : ""}${Faces.length}d${Sides}`).join(", ") + `. ${damageSum(dice).text} damage.` },
    ...thrown.map((group) =>
      el(
        "div",
        { class: "dice-group" },
        el(
          "div",
          { class: "wax-dice" },
          ...group.Faces.map((face) => waxDie(group.Sides, face)),
          group.Modifier ? el("span", { class: "dice-added", text: signed(group.Modifier) }) : null,
        ),
        group.From ? el("span", { class: "dice-from", text: group.From }) : null,
      ),
    ),
  );
}

/** What a blow did, and what its dice came to where something took from it. */
function damageTold({ Damage, DamageDice }: RollView) {
  if (DamageDice === undefined) return Damage === undefined ? "" : `${Damage} damage`;
  const { total } = damageSum(DamageDice);
  return Damage === undefined || Damage === total ? `${total} damage` : `${total} rolled, ${Damage} damage`;
}

/** Healing by dice: each die as rolled, their sum, and what came back of it. */
function healingBadge(roll: RollView, sides: number, side: string): HTMLElement {
  const sum = roll.Faces.length > 1 || roll.Modifier ? diceSum(roll.Faces, roll.Modifier).text : null;
  const verdict = `${roll.Regained} HP back`;
  return el(
    "div",
    {
      class: `badge outcome-${roll.Outcome}${side}`,
      title: `${roll.Who} ${roll.What}. Rolled ${roll.Faces.length}d${sides}: ${sum ?? roll.Total}. ${verdict}.`,
    },
    el("div", { class: "wax-dice" }, ...roll.Faces.map((face) => waxDie(sides, face))),
    el(
      "div",
      { class: "badge-text" },
      el("span", { class: "badge-who", text: roll.Who }),
      el("span", { class: "badge-what", text: roll.What }),
      sum ? el("span", { class: "badge-sum", text: sum }) : null,
      el("span", { class: "badge-verdict", text: verdict }),
    ),
  );
}

/** A badge with no die: a refused action, a spell that never misses, or a round's lost (skipped) or spent (closed) turn. */
function markBadge(roll: RollView, side: string): HTMLElement {
  const refused = roll.Outcome === "refused";
  const told = damageTold(roll);
  // A hazard, or one roll against many: the damage is all there is to say.
  const verdict =
    roll.Regained !== undefined
      ? `${roll.Regained} HP back`
      : roll.Outcome === "harm"
        ? told
        : (outcomeWords[roll.Outcome] ?? roll.Outcome) + (told ? `, ${told}` : "");
  const title = refused
    ? `${roll.Who} cannot: ${roll.Reason ?? ""}`
    : `${roll.Who} ${roll.What}${roll.Reason ? ` (${roll.Reason})` : ""}. ${verdict}.`;
  return el(
    "div",
    { class: `badge outcome-${roll.Outcome}${side}`, title },
    // With no d20, the damage dice are the seals.
    roll.DamageDice !== undefined
      ? damageDice(roll.DamageDice)
      : el(
          "div",
          { class: "seal" },
          // Healing whose dice are not known shows what came back.
          roll.Regained !== undefined
            ? el("span", { class: "seal-number", text: String(roll.Regained) })
            : el("span", { class: "seal-mark", text: noDieMarks[roll.Outcome] ?? "•" }),
        ),
    el(
      "div",
      { class: "badge-text" },
      el("span", { class: "badge-who", text: roll.Who }),
      el("span", { class: "badge-what", text: refused ? (roll.Reason ?? "cannot do this") : roll.What }),
      !refused && roll.Reason ? el("span", { class: "badge-sum", text: roll.Reason }) : null,
      el("span", { class: "badge-verdict", text: verdict }),
    ),
  );
}

/** Why two dice were rolled, for the reader who points at them or taps them. Two alike do not say which it was. */
const twoDice = ({ Faces, Kept }: RollView) =>
  [
    Kept === Math.max(...Faces) ? "With Advantage, two dice are rolled and the higher counts." : "",
    Kept === Math.min(...Faces) ? "With Disadvantage, two dice are rolled and the lower counts." : "",
  ]
    .filter(Boolean)
    .join(" ");

/** A dice badge: a wax die showing what counted, and the sum beside it. */
export function diceBadge(roll: RollView): HTMLElement {
  const side = roll.Side ? ` side-${roll.Side}` : "";
  if (roll.Faces.length === 0) return markBadge(roll, side);
  if (roll.Sides !== undefined) return healingBadge(roll, roll.Sides, side);

  const natural = roll.Kept === 20 ? "natural-20" : roll.Kept === 1 ? "natural-1" : "";
  const why = el("span", { class: "badge-dice", role: "status", hidden: true, text: twoDice(roll) });
  const faces =
    roll.Faces.length > 1
      ? button(
          { class: "badge-faces", title: twoDice(roll) },
          () => (why.hidden = !why.hidden),
          ...roll.Faces.map((face, index) =>
            el("span", { class: face === roll.Kept && roll.Faces.indexOf(roll.Kept) === index ? "kept" : "dropped", text: String(face) }),
          ),
        )
      : null;
  const sum = `${roll.Kept} ${signed(roll.Modifier).replace(/^([+−])/, "$1 ")} = ${roll.Total}`;
  // Initiative is the total itself; anything else is weighed against something (a DC, an AC, a contest).
  const initiative = roll.Outcome === "initiative";
  const verdict = initiative ? `Initiative ${roll.Total}` : (outcomeWords[roll.Outcome] ?? roll.Outcome);
  const told = damageTold(roll);
  const damage = told ? `, ${told}` : "";
  const against = roll.Against ? ` against ${roll.Against}` : "";

  return el(
    "div",
    {
      class: `badge outcome-${roll.Outcome} ${natural}${side}`,
      title: `${roll.Who}: ${roll.What}. Rolled ${sum}${against}. ${verdict}${damage}.${roll.Reason ? ` ${roll.Reason}.` : ""}`,
    },
    waxDie(20, roll.Kept),
    roll.DamageDice !== undefined ? damageDice(roll.DamageDice) : null,
    el(
      "div",
      { class: "badge-text" },
      el("span", { class: "badge-who", text: roll.Who }),
      el("span", { class: "badge-what", text: roll.What }),
      el("span", { class: "badge-sum" }, faces, faces ? " " : null, roll.Against ? `${sum} · ${roll.Against}` : sum),
      faces ? why : null,
      roll.Reason ? el("span", { class: "badge-sum", text: roll.Reason }) : null,
      el("span", { class: "badge-verdict", text: verdict + damage }),
    ),
  );
}

/** A round's rolls in runs of one turn each, in the order rolled (initiative order); initiative is its own run. */
function turnRuns(rolls: RollView[]): RollView[][] {
  return rolls.reduce<RollView[][]>((runs, roll) => {
    const last = runs[runs.length - 1];
    if (last && last[0].Turn === roll.Turn) last.push(roll);
    else runs.push([roll]);
    return runs;
  }, []);
}

/** A round page's dice: the initiative seals first (round 1), then each turn's seals under the actor's name. */
function roundDice(rolls: RollView[]): HTMLElement {
  return el(
    "div",
    { class: "dice-row round-dice" },
    ...turnRuns(rolls).map((run) => {
      const first = run[0];
      const initiative = first.Turn === undefined;
      return el(
        "div",
        {
          class: initiative ? "turn-group turn-initiative" : `turn-group side-${first.Side ?? "party"}`,
          "data-turn": first.Turn,
        },
        el("span", { class: "turn-name", text: initiative ? "Initiative" : first.Who }),
        el("div", { class: "turn-seals" }, ...run.map(diceBadge)),
      );
    }),
  );
}

/** "Round 2" and the order of battle: each combatant in initiative order with a word for how they stand, and each
 *  foe's distance from the party (#198). */
function orderOfBattle(round: number, order: CombatantView[]): HTMLElement {
  return el(
    "div",
    { class: "battle", role: "group", "aria-label": `Round ${round}: the order of battle` },
    el("span", { class: "round-label", text: `Round ${round}` }),
    el(
      "ol",
      { class: "order-of-battle" },
      ...order.map((combatant) =>
        el(
          "li",
          {
            class: `combatant side-${combatant.Side} health-${combatant.Health}${combatant.Defaulted ? " defaulted" : ""}`,
            "data-id": combatant.Id,
            title: `${combatant.Name}: ${combatant.Health}${combatant.Zone ? `, ${combatant.Zone}` : ""}${combatant.Defaulted ? `; no order given, so ${combatant.Defaulted}` : ""}`,
          },
          el("span", { class: "combatant-name", text: combatant.Name }),
          el("span", { class: "combatant-health", text: combatant.Health }),
          combatant.Zone ? el("span", { class: "combatant-zone", text: combatant.Zone }) : null,
          combatant.Defaulted ? el("span", { class: "combatant-default", text: combatant.Defaulted }) : null,
        ),
      ),
    ),
  );
}

function heading(page: Page, title: string, words: string): HTMLElement {
  return isOpening(page)
    ? el("h2", { class: "action opening" }, el("span", { class: "chapter", text: "Here begins" }), el("span", { text: title }))
    : el("h2", { class: hasSpeech(words) ? "action speech-in" : "action", text: curled(words) });
}

/** A chapter's number and title, over its first page (#39). */
function chapterHead(chapter: ChapterView): HTMLElement {
  return el(
    "p",
    { class: "chapter-head", role: "heading", "aria-level": "2", "data-chapter": chapter.Number },
    el("span", { class: "chapter-number", text: `Chapter ${roman(chapter.Number)}` }),
    el("span", { class: "chapter-name", text: chapter.Title }),
  );
}

/** Once the page's shot is known (before its picture): the empty plate describes the picture to come. */
export function sketch(container: ParentNode, number: number, shot: { Shot: string; Mood: string }): void {
  const plate = container.querySelector(`.plate-page[data-number="${number}"] .plate-placeholder`);
  const text = plate?.querySelector(".plate-shot");
  if (!plate || !text) return;
  text.textContent = shot.Shot;
  plate.querySelector(".plate-mood")?.remove();
  if (shot.Mood) text.after(el("p", { class: "plate-mood", text: shot.Mood }));
}

/** Draw the page's plate again wherever it is on show: its picture arrived, or the engraver began or stopped
 *  (`context.engraving`: the empty plate shows the engraver at work). */
export function redrawPlate(container: ParentNode, page: Page, context: PageContext): void {
  container
    .querySelectorAll(`.plate-page[data-number="${page.Number}"]`)
    .forEach((plate) => plate.replaceWith(leftPage(page, context)));
}

/** Narration as paragraphs (the first carries the drop cap). Reuses existing paragraphs, so streaming is smooth. */
export function fillNarration(container: HTMLElement, text: string): void {
  const parts = paragraphs(text);
  const existing = Array.from(container.children) as HTMLElement[];
  parts.forEach((part, index) => {
    const paragraph = existing[index] ?? container.appendChild(el("p"));
    if (paragraph.textContent !== part) paragraph.textContent = part;
  });
  existing.slice(parts.length).forEach((paragraph) => paragraph.remove());
}

/** The deals of a page, under each trader's name. */
function ledgers(deals: DealView[]): HTMLElement[] {
  return [...new Set(deals.map((deal) => deal.Trader))].map((trader) =>
    el(
      "section",
      { class: "ledger" },
      el("h3", { text: `At ${trader}'s counter` }),
      ...deals.filter((deal) => deal.Trader === trader).map((deal) => el("p", { text: deal.Line })),
    ),
  );
}

const traders = (context: PageContext) =>
  (context.traders ?? []).map((person) => traderHere(person, () => context.trade?.(person.Id)));

/** Draw who trades here again, under page `page` if it is on show: that comes to light a little after the page (#328). */
export function redrawTraders(container: ParentNode, page: Page, context: PageContext): void {
  container.querySelectorAll(`.text-page[data-number="${page.Number}"]`).forEach((shown) => {
    // Who stands there already stays, so a button that has the focus keeps it.
    const before = [...shown.querySelectorAll<HTMLElement>(".trader-here[data-trader]")]; // not the way on (#348)
    const now = traders(context).map((trader) => before.find((old) => old.dataset.trader === trader.dataset.trader) ?? trader);
    before.filter((old) => !now.includes(old)).forEach((old) => old.remove());
    now.filter((trader) => !before.includes(trader)).forEach((trader) => shown.querySelector(".folio")?.before(trader));
  });
}

/** The right page: running head, the player's action, the dice, then the narration. */
export function rightPage(page: Page, context: PageContext): HTMLElement {
  const narration = el("div", { class: "narration" });
  fillNarration(narration, page.Narration);
  const dice = context.dice ?? [];
  const round = context.round;
  const chapter = context.chapter;
  const classes = ["page-content", "text-page", round !== undefined ? "round-page" : "", chapter ? "chapter-start" : ""];
  const diceRow = !dice.length
    ? null
    : round !== undefined
      ? roundDice(dice)
      : el("div", { class: "dice-row" }, ...dice.map(diceBadge));

  return el(
    "div",
    { class: classes.filter(Boolean).join(" "), "data-number": page.Number },
    el("header", { class: "running-head", text: context.title }),
    round !== undefined && context.order?.length ? orderOfBattle(round, context.order) : null,
    el(
      "div",
      { class: "text-scroll" },
      chapter && !isOpening(page) ? chapterHead(chapter) : null,
      heading(page, context.title, context.words ?? page.Input),
      chapter && isOpening(page) ? chapterHead(chapter) : null,
      diceRow,
      svg(fleuron, "rule"),
      // A chapter's first page: a vine down the margin beside its illuminated initial (book.css).
      chapter ? svg(vine, "vine") : null,
      narration,
      context.gained?.length ? el("section", { class: "level-gained", "aria-label": "Levels gained" }, ...context.gained.map((text) => el("p", { text }))) : null,
      context.lasts?.length ? el("section", { class: "level-gained", "aria-label": "Spells that last a minute" }, ...context.lasts.map((text) => el("p", { text }))) : null,
      ...ledgers(context.deals ?? []),
      context.ended ? el("p", { class: "tale-end-line", text: "Here the tale ends." }) : null,
    ),
    // Under the text, not in it, so that it is in reach however long the page.
    ...traders(context),
    ...(context.going ? [goingOn(context.going.Name, () => context.goOn?.())] : []),
    ...(context.demand ? [asksForGold(context.demand, () => context.pay?.())] : []),
    el("footer", { class: "folio folio-right", text: page.Number === 0 ? "" : String(page.Number) }),
  );
}

/** The road stopped them on the way: the button goes on (#348). */
const goingOn = (name: string, goOn: () => void) =>
  el("div", { class: "trader-here going-on" }, el("p", {}, "On the road to ", el("b", { text: name })), button({ class: "seal-button", text: "Go on" }, goOn));

/** A robber waits for the party's gold: the button pays it (#531). */
const asksForGold = (demand: { By: string; Sum: string }, pay: () => void) =>
  el("div", { class: "trader-here ransom" }, el("p", {}, el("b", { text: demand.By }), ` asks for ${demand.Sum}. Pay, and the robbers leave.`), button({ class: "seal-button", text: "Pay" }, pay));

const stageWords: Record<string, string> = {
  interpreting: "The scribe reads your words…",
  rolling: "The dice are cast…",
  resolving: "Fate weighs the outcome…",
  repairing: "The rules are consulted…",
  narrating: "The tale is set down…",
  // After the page is shown, while its picture is drawn (the status line; the quill is free).
  illustrating: "The illustrator draws the plate…",
  // A turn sent while the last page's picture is still drawn: the server waits for it.
  waiting: "The illustrator finishes the last plate…",
  // The same, once that picture is done: what the server still does for the last page.
  covering: "The illustrator draws the book's cover…",
  noting: "The storyteller notes down the last page…",
  // That takes long when the next part of the tale is written there (now and then).
  planning: "The storyteller plans the next part of the tale. This can take a minute…",
};

/** The words for a turn's stage. */
export const stageText = (name: string): string => stageWords[name] ?? name;

/** The right page of a page still being written: it fills in as the turn's events arrive. */
export class LivePage {
  readonly root: HTMLElement;
  private readonly stage: HTMLElement;
  private readonly tray: HTMLElement;
  private readonly narration: HTMLElement;
  private text = "";
  private spinner: number | undefined;

  constructor(page: Page, context: PageContext) {
    this.root = rightPage(page, context);
    this.root.classList.add("live");
    this.narration = this.root.querySelector(".narration") as HTMLElement;
    // Not a live region: the quill line's #status says each stage once (the page's narration is not announced).
    this.stage = el("p", { class: "stage" });
    this.tray = el("div", { class: "dice-tray", hidden: true });
    const scroll = this.root.querySelector(".text-scroll") as HTMLElement;
    scroll.insertBefore(this.tray, scroll.querySelector(".rule"));
    scroll.insertBefore(this.stage, this.narration);
  }

  setStage(name: string): void {
    this.stage.textContent = stageText(name).replace(/…$/, ""); // book.css draws the dots, one by one
    this.stage.classList.remove("error");
    if (name === "rolling" || name === "resolving" || name === "repairing") this.roll();
    this.stage.classList.toggle("quiet", name === "narrating");
  }

  /** Tumble a die until the outcome is known. */
  private roll(): void {
    if (this.spinner !== undefined || this.tray.dataset.settled) return;
    this.tray.hidden = false;
    const number = el("span", { class: "die-number", text: "20" });
    this.tray.replaceChildren(el("div", { class: "die rolling" }, svg(d20), number));
    this.spinner = window.setInterval(() => {
      number.textContent = String(1 + Math.floor(Math.random() * 20));
    }, 90);
  }

  /** The plain dice lines (from the Rolled event), shown until the page's badges arrive. */
  setRolled(text: string): void {
    this.tray.dataset.rolled = text;
  }

  settle(): void {
    window.clearInterval(this.spinner);
    this.spinner = undefined;
    this.tray.dataset.settled = "true";
    const lines = (this.tray.dataset.rolled ?? "")
      .split("\n")
      .map((line) => line.replace(/^- /, "").trim())
      .filter((line) => line !== "" && !line.endsWith("no roll needed"));
    if (!lines.length) {
      this.tray.hidden = true;
      return;
    }
    this.tray.replaceChildren(el("ul", { class: "dice-lines" }, ...lines.map((line) => el("li", { text: line }))));
  }

  addNarration(delta: string): void {
    this.text += delta;
    fillNarration(this.narration, this.text);
    const scroll = this.root.querySelector(".text-scroll") as HTMLElement;
    if (scroll.scrollHeight - scroll.scrollTop - scroll.clientHeight < 120) scroll.scrollTop = scroll.scrollHeight;
  }

  fail(error: string): void {
    this.settle();
    this.stage.textContent = `The ink ran: ${error}`;
    this.stage.classList.add("error");
  }

  dispose(): void {
    window.clearInterval(this.spinner);
  }
}
