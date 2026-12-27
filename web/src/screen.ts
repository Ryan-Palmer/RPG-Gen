// The DM screen (#212, docs/design/dm-screen.md): what the engine did on each page. The events in plain words, the
// dice, the ops and what the rules did with them, and each stage's call with its time, its odds and its trace.
// Read-only: nothing here changes the story. The DM's notebook and the story arc are spoilers, fetched only when the
// reader asks.
import type { ArcAct, ArcBeat, ArcCast, NotebookLine, PageScreen, ScreenCall, ScreenRejected, StoryArc, UnwrittenScreen } from "./api.js";
import { button, el, svg } from "./dom.js";
import { icons } from "./icons.js";

/** What the screen shows for the open story; main keeps it, so a redraw keeps what is unfolded. */
export interface ScreenState {
  storyId: string;
  pages?: PageScreen[];
  error?: string;
  /** The latest run after the pages that wrote none (a failed turn): its calls are the diagnosis. */
  unwritten?: UnwrittenScreen;
  /** The page a watched turn is writing: its calls as they come, then the page as stored. */
  live?: { number: number; calls: ScreenCall[]; page?: PageScreen };
  /** The reader asked for the spoilers: the notebook, the story arc and the plot step's questions. */
  spoilers: boolean;
  notebooks?: NotebookLine[];
  /** The arc as last read; `Arc` is absent for a story with none. */
  arc?: { Arc?: StoryArc };
  /** How many pages the story had when the screen was last read from the log. */
  readAt?: number;
  /** Pages the reader folded or unfolded; any other page is unfolded only if it is the latest. */
  open: Map<number, boolean>;
  /** The lists of raw orders the reader unfolded (`rawOrders` names them). */
  raw: Set<string>;
}

export interface ScreenActions {
  toggleSpoilers: () => void;
  setOpen: (number: number, open: boolean) => void;
  setRaw: (list: string, open: boolean) => void;
}

const section = (heading: string, ...content: (HTMLElement | false | undefined)[]) =>
  el("section", { class: "screen-section" }, el("h4", { text: heading }), ...content);

const lines = (items: string[], className = "screen-lines") =>
  el("ul", { class: className }, ...items.map((text) => el("li", { text })));

/** The orders as the model wrote them: for diagnosis, so folded away under a line that counts them (#363). */
function rawOrders(list: string, orders: string[], raw: Set<string>, actions: ScreenActions): HTMLElement {
  const open = raw.has(list);
  const folded = el(
    "details",
    { class: "screen-raw", open },
    el("summary", { text: `${orders.length} raw ${orders.length === 1 ? "order" : "orders"}` }),
    lines(orders, "screen-ops"),
  );
  folded.addEventListener("toggle", () => {
    if (folded.open !== open) actions.setRaw(list, folded.open);
  });
  return folded;
}

const rejections = (rejected: ScreenRejected[]) =>
  el(
    "ul",
    { class: "screen-rejected" },
    ...rejected.map((rejection) =>
      el("li", {}, el("code", { text: rejection.Op }), lines(rejection.Reasons, "screen-reasons")),
    ),
  );

const seconds = (value: number) => `${value.toFixed(value < 10 ? 2 : 1)} s`;

/** The run's calls, in start order: a side question asked in both option orders shows as two rows, side by side. */
function callsTable(calls: ScreenCall[]): HTMLElement {
  if (!calls.length) return el("p", { class: "screen-none", text: "No calls recorded for this page." });
  return el(
    "table",
    { class: "screen-calls" },
    el(
      "thead",
      {},
      el("tr", {}, ...["Stage", "Time", "Question", "Odds", "Trace"].map((text) => el("th", { scope: "col", text }))),
    ),
    el(
      "tbody",
      {},
      ...calls.map((call) =>
        el(
          "tr",
          { class: call.Failed ? "screen-call failed" : "screen-call", "data-stage": call.Stage },
          el("td", { class: "screen-stage", text: call.Stage }),
          el("td", { class: "screen-seconds", text: seconds(call.Seconds) }),
          el("td", { class: "screen-question", text: call.Failed ? `${call.Question ?? ""} failed: ${call.Failed}`.trim() : call.Question ?? "" }),
          el("td", { class: "screen-odds", text: call.Odds ?? "" }),
          el(
            "td",
            {},
            el("a", { class: "screen-trace", href: call.Trace, target: "_blank", rel: "noopener", title: "Open the span in the Aspire Dashboard", text: "trace" }),
          ),
        ),
      ),
    ),
  );
}

/** Any JSON value as nested lists: the notebook's shape changes with its tickets, so it is not drawn field by field. */
function tree(value: unknown): HTMLElement {
  if (Array.isArray(value)) {
    if (!value.length) return el("span", { class: "screen-none", text: "none" });
    return el("ol", { class: "screen-tree" }, ...value.map((item) => el("li", {}, tree(item))));
  }
  if (value !== null && typeof value === "object") {
    const entries = Object.entries(value as Record<string, unknown>);
    return el("dl", { class: "screen-tree" }, ...entries.flatMap(([key, item]) => [el("dt", { text: key }), el("dd", {}, tree(item))]));
  }
  return el("span", { text: String(value) });
}

function pageBody(page: PageScreen, notebook: NotebookLine | undefined, raw: Set<string>, actions: ScreenActions): HTMLElement[] {
  const timings = Object.entries(page.Timings).map(([stage, value]) => `${stage}: ${seconds(value)}`);
  return [
    section("Calls", callsTable(page.Calls)),
    page.Actions.length > 0 && section("Actions", lines(page.Actions)),
    page.Dice.length > 0 && section("Dice", lines(page.Dice)),
    page.Refused.length > 0 && section("Refused orders", lines(page.Refused, "screen-lines screen-refused")),
    page.Repaired &&
      section(
        "Repair",
        el("p", { class: "screen-repaired", text: "The first ops broke the rules; the Resolver was asked once more." }),
        page.FirstOps.length > 0 && rawOrders(`${page.Number} first`, page.FirstOps, raw, actions),
        page.FirstRejected.length > 0 && rejections(page.FirstRejected),
      ),
    page.Ops.length > 0 && section("Ops", rawOrders(`${page.Number}`, page.Ops, raw, actions)),
    page.Rejected.length > 0 && section("Rejected", rejections(page.Rejected)),
    section("Events", page.Events.length ? lines(page.Events, "screen-lines screen-events") : el("p", { class: "screen-none", text: "No events." })),
    ...page.Asides.map((aside) =>
      section(
        `At the table: ${aside.Question}`,
        el("p", { text: aside.Answer }),
        aside.Events.length > 0 && lines(aside.Events, "screen-lines screen-events"),
        aside.Rejected.length > 0 && rejections(aside.Rejected),
      ),
    ),
    ...page.Counter.map((events) => section("At the counter", lines(events, "screen-lines screen-events"))),
    (page.Beat || page.Summary) &&
      section("Beat and summary", page.Beat ? el("p", { class: "screen-beat", text: page.Beat }) : undefined, el("p", { text: page.Summary })),
    timings.length > 0 && section("Stage times", el("p", { class: "screen-timings", text: timings.join(" · ") })),
    notebook && section("The DM's notebook", el("div", { class: "screen-notebook" }, tree(notebook.Notebook))),
  ].filter((item): item is HTMLElement => item instanceof HTMLElement);
}

function counts(page: PageScreen): string {
  const parts = [
    `${page.Events.length} events`,
    page.Rejected.length ? `${page.Rejected.length} rejected` : "",
    page.Repaired ? "repaired" : "",
    page.Refused.length ? `${page.Refused.length} refused` : "",
    `${page.Calls.length} calls`,
  ];
  return parts.filter(Boolean).join(" · ");
}

function pageCard(page: PageScreen, open: boolean, notebook: NotebookLine | undefined, raw: Set<string>, actions: ScreenActions): HTMLElement {
  const card = el(
    "details",
    { class: "screen-page", "data-number": page.Number, open },
    el(
      "summary",
      {},
      el("span", { class: "screen-number", text: page.Number === 0 ? "The opening" : `Page ${page.Number}` }),
      page.Input && el("span", { class: "screen-input", text: `“${page.Input}”` }),
      el("span", { class: "screen-counts", text: counts(page) }),
    ),
    ...pageBody(page, notebook, raw, actions),
  );
  // Built open fires a toggle too: only the reader's own folding is kept.
  card.addEventListener("toggle", () => {
    if (card.open !== open) actions.setOpen(page.Number, card.open);
  });
  return card;
}

/** The page a watched turn is writing: its calls so far, then the page as stored. */
function liveCard(live: NonNullable<ScreenState["live"]>, raw: Set<string>, actions: ScreenActions): HTMLElement {
  return el(
    "section",
    { class: "screen-live", "data-number": live.number },
    el("h3", { text: `Page ${live.number}: being written` }),
    ...(live.page ? pageBody({ ...live.page, Calls: live.calls }, undefined, raw, actions) : [section("Calls", callsTable(live.calls))]),
  );
}

/** A run that left no page: its calls, as far as they went. */
function unwrittenCard(unwritten: UnwrittenScreen): HTMLElement {
  return el(
    "section",
    { class: "screen-unwritten", "data-number": unwritten.Number },
    el("h3", { text: `Page ${unwritten.Number}: a run that left no page (it failed, it was left, the DM asked first, or the page was torn out)` }),
    section("Calls", callsTable(unwritten.Calls)),
  );
}

const onPage = (number: number) => (number === 0 ? "the opening" : `page ${number}`);

/** The model's words as a sentence: a full stop where they end without one, so the next sentence does not run on. */
const sentence = (text: string) => (/[.!?…]["'’”)]*$/.test(text) ? text : `${text}.`);

/** A front of a story from before #561, when its plan had steps. */
const hasSteps = (front: ArcAct["Front"]): boolean => front.Filled !== undefined && front.Steps.length > 0;

/** Where the story is now: the act in play, the beat it leans toward, how far its front has run, and the place. */
function whereNow(arc: StoryArc): string {
  if (arc.Closed !== undefined) return `The book closed after ${onPage(arc.Closed)}.`;
  if (arc.Closing) return "The last turning point is reached: the next page closes the book.";
  const act = arc.Acts.find((act) => act.Number === arc.Act);
  if (!act) return "No act is in play.";
  const aim = act.Beats.find((beat) => beat.Aim);
  const front = !hasSteps(act.Front) ? "" : ` The front is at step ${act.Front.Filled} of ${act.Front.Steps.length}.`;
  const place = arc.Safe ? "a safe place, so nothing presses" : "not a safe place";
  return `Act ${act.Number} of ${arc.Acts.length}. ${aim ? `Leaning toward: ${sentence(aim.What)}` : "No beat to lean toward."}${front} The party is in ${place}.`;
}

function beatItem(beat: ArcBeat): HTMLElement {
  const state = beat.Page === undefined ? beat.State : `${beat.State}, ${onPage(beat.Page)}`;
  const marks = [beat.Turn && "turning point", beat.Pushed && beat.State === "open" && "pushed", beat.Aim && "now"].filter(Boolean);
  return el(
    "li",
    { class: "arc-beat", "data-state": beat.State },
    el("span", { class: "arc-state", text: [state, ...marks].join(" · ") }),
    el("span", { class: "arc-what", text: beat.What }),
    el("span", { class: "arc-lead", text: `Lead: ${beat.Lead}` }),
  );
}

function actBlock(act: ArcAct): HTMLElement {
  const front = act.Front;
  return el(
    "section",
    { class: "screen-section arc-act", "data-act": act.Number, "data-state": act.State },
    el("h4", { text: `Act ${act.Number}: ${act.State}${act.Sketch ? " (a sketch: its turning point only)" : ""}` }),
    el("p", { class: "arc-question", text: act.Question }),
    el("p", {
      class: "arc-front",
      text: `Front: ${front.Name}${front.Owner ? ` (${front.Owner})` : ""}.${front.Wants ? ` Wants: ${sentence(front.Wants)}` : ""}${!hasSteps(front) ? "" : ` Step ${front.Filled} of ${front.Steps.length}.`}`,
    }),
    ...(front.Steps.length ? [lines(front.Steps)] : []),
    el("ul", { class: "arc-beats" }, ...act.Beats.map(beatItem)),
  );
}

function castItem(entry: ArcCast): HTMLElement {
  const where = entry.Bound === undefined ? "not in the world yet" : `in the world from ${onPage(entry.Bound)}`;
  return el(
    "li",
    { class: "arc-cast" },
    el("strong", { text: entry.Name }),
    el("span", { class: "arc-state", text: ` ${entry.Kind} · ${where}${entry.Gone ? " · gone" : ""}` }),
    el("span", { class: "arc-what", text: entry.Role }),
    entry.Wants !== undefined && el("span", { class: "arc-lead", text: `Wants: ${entry.Wants}` }),
  );
}

function arcCard(arc: StoryArc | undefined): HTMLElement {
  const head = el("h3", { text: "The story arc" });
  if (!arc) return el("section", { class: "screen-arc" }, head, el("p", { class: "screen-none", text: "This story has no arc yet." }));
  return el(
    "section",
    { class: "screen-arc" },
    head,
    el("p", { class: "arc-throughline", text: arc.Throughline }),
    el("p", { class: "arc-ending", text: `Ending question: ${arc.Ending}` }),
    el("p", { class: "arc-now", text: whereNow(arc) }),
    ...arc.Acts.map(actBlock),
    section("Cast", el("ul", { class: "arc-beats" }, ...arc.Cast.map(castItem))),
  );
}

export function screenContent(screen: ScreenState | undefined, actions: ScreenActions): HTMLElement[] {
  const heading = el("h2", { class: "panel-title" }, svg(icons.eye, "panel-icon"), el("span", { text: "DM Screen" }));
  if (!screen) return [heading, el("p", { class: "panel-empty", text: "Open a story from the library first." })];
  const toggle = button(
    {
      class: "plain-button screen-spoilers",
      "aria-pressed": String(screen.spoilers),
      text: screen.spoilers ? "Hide the DM's notebook and arc" : "Show the DM's notebook and arc (spoilers)",
    },
    actions.toggleSpoilers,
  );
  const head = [
    heading,
    el("p", { class: "panel-sub", text: "What the engine did on each page. Read-only: nothing here changes the story." }),
    el("div", { class: "screen-tools" }, toggle),
  ];
  if (screen.error) return [...head, el("p", { class: "panel-empty", text: screen.error })];
  if (!screen.pages) return [...head, el("p", { class: "panel-empty", text: "Reading the log…" })];
  const latest = screen.pages.at(-1)?.Number;
  const live = screen.live && !screen.pages.some((page) => page.Number === screen.live?.number) ? screen.live : undefined;
  const notebookOf = (number: number) => (screen.spoilers ? screen.notebooks?.find((line) => line.Number === number) : undefined);
  return [
    ...head,
    ...(screen.spoilers && screen.arc ? [arcCard(screen.arc.Arc)] : []),
    ...(live ? [liveCard(live, screen.raw, actions)] : []),
    ...(!live && screen.unwritten ? [unwrittenCard(screen.unwritten)] : []),
    ...[...screen.pages]
      .reverse()
      .map((page) => pageCard(page, screen.open.get(page.Number) ?? page.Number === latest, notebookOf(page.Number), screen.raw, actions)),
  ];
}
