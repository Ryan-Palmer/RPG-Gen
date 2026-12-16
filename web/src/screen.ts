// The DM screen (#212, docs/design/dm-screen.md): what the engine did on each page. The events in plain words, the
// dice, the ops and what the rules did with them, and each stage's call with its time, its odds and its trace.
// Read-only: nothing here changes the story. The DM's notebook is a spoiler, fetched only when the reader asks.
import type { NotebookLine, PageScreen, ScreenCall, ScreenRejected, UnwrittenScreen } from "./api.js";
import { el, svg } from "./dom.js";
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
  /** The reader asked for the spoilers: the notebook and the plot step's questions. */
  spoilers: boolean;
  notebooks?: NotebookLine[];
  /** How many pages the story had when the screen was last read from the log. */
  readAt?: number;
  /** Pages the reader folded or unfolded; any other page is unfolded only if it is the latest. */
  open: Map<number, boolean>;
}

export interface ScreenActions {
  toggleSpoilers: () => void;
  setOpen: (number: number, open: boolean) => void;
}

const section = (heading: string, ...content: (HTMLElement | false | undefined)[]) =>
  el("section", { class: "screen-section" }, el("h4", { text: heading }), ...content);

const lines = (items: string[], className = "screen-lines") =>
  el("ul", { class: className }, ...items.map((text) => el("li", { text })));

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

function pageBody(page: PageScreen, notebook: NotebookLine | undefined): HTMLElement[] {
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
        page.FirstOps.length > 0 && lines(page.FirstOps, "screen-ops"),
        page.FirstRejected.length > 0 && rejections(page.FirstRejected),
      ),
    page.Ops.length > 0 && section("Ops", lines(page.Ops, "screen-ops")),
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

function pageCard(page: PageScreen, open: boolean, notebook: NotebookLine | undefined, actions: ScreenActions): HTMLElement {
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
    ...pageBody(page, notebook),
  );
  // Built open fires a toggle too: only the reader's own folding is kept.
  card.addEventListener("toggle", () => {
    if (card.open !== open) actions.setOpen(page.Number, card.open);
  });
  return card;
}

/** The page a watched turn is writing: its calls so far, then the page as stored. */
function liveCard(live: NonNullable<ScreenState["live"]>): HTMLElement {
  return el(
    "section",
    { class: "screen-live", "data-number": live.number },
    el("h3", { text: `Page ${live.number}: being written` }),
    ...(live.page ? pageBody({ ...live.page, Calls: live.calls }, undefined) : [section("Calls", callsTable(live.calls))]),
  );
}

/** A run that left no page: its calls, as far as they went. */
function unwrittenCard(unwritten: UnwrittenScreen): HTMLElement {
  return el(
    "section",
    { class: "screen-unwritten", "data-number": unwritten.Number },
    el("h3", { text: `Page ${unwritten.Number}: a run that left no page (it failed, or the page was torn out)` }),
    section("Calls", callsTable(unwritten.Calls)),
  );
}

export function screenContent(screen: ScreenState | undefined, actions: ScreenActions): HTMLElement[] {
  const heading = el("h2", { class: "panel-title" }, svg(icons.eye, "panel-icon"), el("span", { text: "DM Screen" }));
  if (!screen) return [heading, el("p", { class: "panel-empty", text: "Open a story from the library first." })];
  const toggle = el("button", {
    class: "plain-button screen-spoilers",
    type: "button",
    "aria-pressed": String(screen.spoilers),
    text: screen.spoilers ? "Hide the DM's notebook" : "Show the DM's notebook (spoilers)",
  });
  toggle.addEventListener("click", actions.toggleSpoilers);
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
    ...(live ? [liveCard(live)] : []),
    ...(!live && screen.unwritten ? [unwrittenCard(screen.unwritten)] : []),
    ...[...screen.pages]
      .reverse()
      .map((page) => pageCard(page, screen.open.get(page.Number) ?? page.Number === latest, notebookOf(page.Number), actions)),
  ];
}
