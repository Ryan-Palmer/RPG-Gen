// The storybook page: library, the open book, the ribbons, and the quill line where the player writes.
import * as api from "./api.js";
import type { Page, StoryHeader, StoryView, Tale, TurnEvent } from "./api.js";
import { Book } from "./book.js";
import type { Direction, Spread } from "./book.js";
import { byId, el, focusUnlessMoved, keepFocus } from "./dom.js";
import { LivePage, leftPage, redrawPlate, redrawTraders, rightPage, sketch, stageText } from "./pages.js";
import { hideRollCard } from "./roll-card.js";
import type { PageContext } from "./pages.js";
import { isLibraryPage, libraryTitles, panelContent } from "./panels.js";
import { seekPictures } from "./keepsakes.js";
import { Previously } from "./previously.js";
import type { LibraryPage, PanelName } from "./panels.js";
import { bookAddress } from "./bind.js";
import { Quill } from "./quill.js";
import { nextBookForm } from "./nextbook.js";
import { createHeroes } from "./heroes.js";
import type { Card, HeroesForm, TaleChoices } from "./heroes.js";
import { createWizard } from "./wizard.js";
import type { KeptWorld, Wizard } from "./wizard.js";
import { createCharacters } from "./characters.js";
import type { CharactersPage, WrittenCharacter } from "./characters.js";
import { Voice } from "./voice.js";
import { Music } from "./music.js";
import { screenContent } from "./screen.js";
import type { ScreenState } from "./screen.js";
import { TradeScreen, counterFor } from "./trade.js";

const book = new Book(byId("book"), byId("spread"), byId("left-page"), byId("right-page"));
const form = byId<HTMLFormElement>("turn");
const input = byId<HTMLTextAreaElement>("input");
const go = byId<HTMLButtonElement>("go");
const latestButton = byId<HTMLButtonElement>("latest");
const tearOutButton = byId<HTMLButtonElement>("undo");
// The tale's end (#126): in place of the quill once every player character is dead.
const taleEnd = byId("tale-end");
const quillRow = byId("quill-row");
const endNote = byId("tale-end-note");
const endNext = byId<HTMLButtonElement>("end-next");
const endFork = byId<HTMLButtonElement>("end-fork");
const endUndo = byId<HTMLButtonElement>("end-undo");
const statusLine = byId("status");
const where = byId("where");
const previous = byId<HTMLButtonElement>("previous");
const next = byId<HTMLButtonElement>("next");
const panel = byId("panel");
const panelBody = byId("panel-body");
const panelNote = byId("panel-note");
// The narration read aloud (#14): live as it is spoken, and again from its saved audio.
const voice = new Voice(byId("voice"), byId<HTMLButtonElement>("voice-mute"), byId<HTMLButtonElement>("voice-replay"));
// Music for the mood of the page on view (#47), if the reader turned it on.
const music = new Music(byId("voice"));
// "Previously..." (#49): the recap card, shown when a story is reopened at its latest page.
const previously = new Previously(byId("previously"));

/** The words that opened the counter by themselves. Sent once more, they are played. */
let openedBy: string | undefined;
// The trade screen (#328): it covers the book, which rests meanwhile. A deal leaves the story on show behind.
const trade = new TradeScreen(
  () => state.view,
  (dealt, refusal) => {
    rest(false);
    const asked = openedBy !== undefined && input.value.trim() === openedBy;
    if (dealt && asked) input.value = ""; // the deal is done: the words that asked for it must not buy again
    if (refusal !== undefined) say(refusal, true);
    else if (!dealt && asked) say("Your words are still in the quill. Send them again to have them told as a page.");
    const id = state.view?.Header.Id;
    const back = () => (byId("book").querySelector<HTMLElement>(".trader-here button") ?? input).focus();
    const showDeal = () => {
      back();
      [...byId("right-page").querySelectorAll(".ledger")].at(-1)?.scrollIntoView({ block: "nearest" }); // under a long page's words
    };
    if (dealt && id) void refresh(id).then(showDeal, sayError);
    else back();
  },
  (id) => void refreshPortraits(id),
);

/** Everything under the trade screen out of reach while it is open. */
const rest = (resting: boolean) => {
  document.querySelectorAll<HTMLElement>("body > :is(header, main, footer)").forEach((part) => (part.inert = resting));
  quill.rest(resting);
};

async function openTrade(trader: string): Promise<void> {
  if (state.writing) return say(wait, true);
  const ask = asked;
  // Not over a page asked for or torn out meanwhile, an earlier page, a panel or another story.
  const wanted = () => !state.writing && !state.tearing && !state.panel && state.index === latest() && ask === asked;
  try {
    await trade.open(trader, wanted);
    rest(trade.visible);
    if (trade.visible) say(""); // what is said from now on is still there when the counter is left
  } catch (error) {
    if (wanted()) sayError(error);
  }
}

/** Said to whoever asks for something that would cut into a turn. */
const wait = "Wait for the page being written to finish.";

// The quill's slash commands (#89): completions, book commands done here, a command checked before its page.
const quill = new Quill(form, input, {
  storyId: () => state.view?.Header.Id,
  mayWrite: () => !state.writing && !state.tearing,
  tableCard: byId("table-talk"),
  send: (command) => send(command),
  answered: () => {
    const id = state.view?.Header.Id;
    if (id) void refreshAnswered(id);
  },
  book: (verb) => {
    const id = state.view?.Header.Id;
    if (!id || state.writing) return wait;
    if (verb === "bind") window.open(bookAddress(id), "_blank", "noopener");
    else if (verb !== "tear-out") openPanel(verb === "map" ? "places" : verb);
    else if (tearOutButton.hidden) return "Only the latest page can be torn out: not the opening, nor a page whose picture is being drawn.";
    else tearOutButton.click();
    return undefined;
  },
});

interface State {
  stories: StoryHeader[];
  unlisted: api.UnlistedStory[];
  tales: Tale[];
  view?: StoryView;
  /** The story's pages, plus the page being written while a turn runs. */
  pages: Page[];
  index: number;
  live?: LivePage;
  writing: boolean;
  /** The last page is being torn out: nothing is written after it meanwhile (#361). */
  tearing: boolean;
  /** The page shown whose picture is still being drawn (the quill is free meanwhile). */
  engraving?: { storyId: string; number: number };
  /** What the server still does for the last page, beside its picture: the next turn waits for it. The reading is not waited for. */
  finishing?: { storyId: string; number: number; step: "covering" | "noting" | "planning" };
  /** The turn sent waits for that, as far as is known: the server has told nothing of it yet. */
  held: boolean;
  panel?: PanelName;
  /** The wizard's form, kept while it is open or refused, so what was typed survives. */
  wizard?: Wizard;
  /** The form whose tale's opening is being written: it comes back if that fails. */
  begun?: Wizard;
  /** Who the heroes of a ready-made tale are (#577), kept until it has begun. */
  heroes?: { id: string; form: HeroesForm };
  /** Those of the tale whose opening is being written: they come back if that fails. */
  begunHeroes?: { id: string; form: HeroesForm };
  /** The character library (#330), kept so that a form left open survives. */
  characters?: CharactersPage;
  /** The form before the book after `id` (#223), kept until its book has begun. */
  nextBook?: { id: string; form: HTMLFormElement };
  /** The DM screen (#212) for the open story, read from the log when its ribbon opens. */
  screen?: ScreenState;
}

/** The streams of pages that are written, drawn, read or noted: what a page missed can be asked for only when they are over (#594),
 *  or the request would take the pen from the next turn. */
let pagesInHand = 0;

const state: State = { stories: [], unlisted: [], tales: [], pages: [], index: 0, writing: false, held: false, tearing: false };

const latest = () => state.pages.length - 1;

/** Counts the stories asked for (and the turns begun): a story's answer that arrives after a later one was asked for,
 *  or after a turn began, is stale and is dropped. */
let asked = 0;

function context(page: Page): PageContext {
  const { view } = state;
  const storyId = view?.Header.Id ?? "";
  const dice = view?.Dice.find((dice) => dice.Number === page.Number);
  const entry = view?.Journal.find((entry) => entry.Number === page.Number);
  const last = page.Number === latest();
  // The story, where it can go on from this page.
  const open = view && !view.Ended && !state.writing && last ? view : undefined;
  return {
    storyId,
    title: view?.Header.Title ?? "A New Tale",
    dice: dice?.Rolls,
    round: dice?.Round,
    order: dice?.Order,
    engraving: state.engraving?.storyId === storyId && state.engraving.number === page.Number,
    toCome: view?.PlateToCome === true && last,
    draw:
      view?.Draws && !page.Image && !state.writing && !pagesInHand && !state.engraving && !(view.PlateToCome && last) ? () => void drawMissed(storyId, page.Number) : undefined,
    chapter: view?.Chapters?.find((chapter) => chapter.First === page.Number),
    // The tale's last page, once the whole party is dead (#126) or the book has closed; not a page being written.
    ended: view?.Ended === true && !state.writing && last,
    deals: entry?.Deals,
    words: entry?.Input,
    gained: entry?.Gained,
    lasts: entry?.Lasts,
    traders: open?.People.filter((person) => person.Trades),
    trade: (trader) => void openTrade(trader),
    going: open?.Going,
    demand: open?.Demand,
    pay: () => send("/pay"),
    goOn: () => state.view?.Going && travel(state.view.Going.Id, `We go on to ${state.view.Going.Name}.`),
  };
}

function spreadAt(index: number): Spread {
  hideRollCard(); // it is a page's, and this draws the pages again
  hideRollCard(); // it is a page's, and this draws the pages again
  const page = state.pages[index];
  const live = state.live;
  return {
    left: () => leftPage(page, context(page)),
    right: () => (live && index === latest() ? live.root : rightPage(page, context(page))),
  };
}

// ---------- Controls ----------

function updateControls(): void {
  const onLatest = state.index === latest();
  const turning = book.isTurning;
  // A leaf in the air only pauses the corners (aria-disabled; goTo ignores them meanwhile): disabling them would drop
  // a keyboard reader's focus to the page body on every turn.
  previous.disabled = state.writing || state.index <= 0;
  next.disabled = state.writing || state.index >= latest();
  previous.setAttribute("aria-disabled", String(turning));
  next.setAttribute("aria-disabled", String(turning));
  // The whole party is dead (#126) or the book has closed: on the last page the quill gives way to the next book (#223,
  // when someone is alive to go on), tear-out and fork; the server refuses turns.
  const ended = state.view?.Ended === true && onLatest && !state.writing;
  // Disabled as well as hidden once the tale has ended, so nothing is asked of it (suggested moves, #153).
  input.disabled = state.writing || state.tearing || !onLatest || !state.view || ended;
  go.disabled = input.disabled;
  latestButton.hidden = onLatest || state.pages.length === 0;
  latestButton.disabled = state.writing;
  // Not while the page's picture is drawn (the server would hold the tear-out until it is), nor while a leaf turns.
  const engravingHere = state.engraving !== undefined && state.engraving.storyId === state.view?.Header.Id;
  tearOutButton.hidden = !onLatest || state.index === 0 || state.writing || state.tearing || engravingHere || turning;
  taleEnd.hidden = !ended;
  const mayFollow = state.view?.Header.MayFollow === true;
  endNext.hidden = !mayFollow;
  // What a dead hero holds goes into the grave with them (docs/design/growth-read.md).
  const buried = (state.view?.Party ?? []).filter((member) => member.Life === "dead" && (member.Purse > 0 || member.Items.length > 0)).map((member) => member.Name);
  const fallen = (state.view?.Party ?? []).some((member) => member.Life === "dead");
  endNote.textContent = mayFollow
    ? `The book has come to its end. Begin the next one with ${fallen ? "the heroes who lived" : "the same party"}, or go back to tell this one another way.` +
      (buried.length ? ` What ${buried.join(" and ")} still held is buried with them, and the next book begins without it.` : "")
    : "Every hero is dead, and the story ends here. Tear out the last page to play it again, or tell it another way from the page before.";
  quillRow.hidden = ended;
  endUndo.hidden = tearOutButton.hidden;
  byId("book").dataset.page = String(state.index);
  byId("book").dataset.latest = String(onLatest);
  where.textContent = state.pages.length
    ? ended
      ? "The tale has ended"
      : onLatest
      ? state.writing
        ? "Writing the next page…"
        : state.index === 0
          ? "The opening page"
          : `Page ${state.index} — the latest`
      : `Reading ${state.index === 0 ? "the opening page" : `page ${state.index} of ${latest()}`}. The quill rests on the latest page.`
    : "";
  input.placeholder = !state.pages.length
    ? "Begin a story from the library."
    : onLatest
      ? "What does the party do?"
      : "Return to the latest page to write.";
  writeHash();
  voiceFollows();
  if (state.panel === "journal") renderPanel();
}

/** Tell the voice which page is on view; `play`: the reader turned to it, so its saved audio is read. */
function voiceFollows(play = false): void {
  const id = state.view?.Header.Id;
  const page = state.pages[state.index];
  music.show(state.view?.Moods[state.index]);
  if (id && page) voice.show(id, page.Number, page.Audio, play);
}

/** Page `number` of the story has something new, if that story is still open. False if it is not. */
function pageGets(storyId: string, number: number, news: Partial<Page>): boolean {
  if (state.view?.Header.Id !== storyId) return false;
  const changed = (page: Page): Page => (page.Number === number ? { ...page, ...news } : page);
  state.view = { ...state.view, Pages: state.view.Pages.map(changed) };
  state.pages = state.pages.map(changed);
  return true;
}

voice.onWanted = async (storyId, number) => {
  say(makingReady);
  pagesInHand++;
  await api.makeMissed(storyId, number, "Reading", tellRefused).catch(sayError);
  if (statusLine.textContent === makingReady) say("");
  await learnPage(storyId, number);
  pageInHandDone();
};
voice.mayAsk = () => !state.writing && !pagesInHand && !state.engraving;
voice.onSilent = (number) => goesWithout(noReading(number));
voice.onBack = (storyId, number) => void learnPage(storyId, number);
voice.onSaved = (storyId, number, audio) => void pageGets(storyId, number, { Audio: audio });

function writeHash(): void {
  const id = state.view?.Header.Id;
  if (!id) return;
  const hash = `#/${encodeURIComponent(id)}/${state.index}`;
  if (location.hash !== hash) history.replaceState(null, "", hash);
}

/** The story and page named in the address (`#/<id>/<page>`). A page that is not a whole number, or an id that does
 *  not decode, is left out rather than trusted. */
function readHash(): { id?: string; page?: number } {
  const [, id, page] = location.hash.split("/");
  const decoded = (() => {
    try {
      return id ? decodeURIComponent(id) : undefined;
    } catch {
      return undefined; // a malformed escape
    }
  })();
  return { id: decoded, page: page !== undefined && /^\d+$/.test(page) ? Number(page) : undefined };
}

function say(text: string, error = false): void {
  statusLine.textContent = text;
  statusLine.classList.toggle("error", error);
  panelNote.textContent = state.panel ? text : "";
}

/** Show what was just said at the quill: on a phone it lies under a page that may be shown from its top. */
function showQuill(): void {
  if (state.panel) return;
  for (const part of [form, byId("table-talk")]) part.scrollIntoView({ block: "nearest" });
}

/** Say why something failed. */
const sayError = (error: unknown): void => say((error as Error).message, true);

const pause = (milliseconds: number) => new Promise((resolve) => window.setTimeout(resolve, milliseconds));

// ---------- Paging ----------

async function goTo(index: number): Promise<void> {
  if (state.writing || book.isTurning || !Number.isInteger(index)) return;
  const target = Math.max(0, Math.min(latest(), index));
  if (target === state.index) return;
  const direction: Direction = target > state.index ? "forward" : "backward";
  const focused = document.activeElement;
  previously.hide();
  state.index = target;
  voiceFollows(true);
  const turned = book.turn(direction, spreadAt(target));
  updateControls();
  await turned;
  updateControls();
  // A corner that went at the first or last page hands the focus on: to the quill on the latest page, else across.
  if ((focused === previous || focused === next) && (focused as HTMLButtonElement).disabled) {
    if (state.index === latest() && !(input.disabled && taleEnd.hidden)) quillOrEnd().focus({ preventScroll: true });
    else (focused === previous ? next : previous).focus({ preventScroll: true });
  }
}

/** Go to a page named outright (not the next or the last from here): a leaf in the air lands first (#361). */
const goToNamed = (index: number): Promise<void> => book.landed.then(() => goTo(index));

/** Where the reader goes on from: the quill, or once the tale has ended the first of the buttons in its place. */
const quillOrEnd = (): HTMLElement => (taleEnd.hidden ? undefined : taleEnd.querySelector<HTMLElement>("button:not([hidden])")) ?? input;

/** Put the focus back there, unless the reader has moved it somewhere else meanwhile. */
const focusQuill = () => focusUnlessMoved(quillOrEnd());

previous.addEventListener("click", () => void goTo(state.index - 1));
next.addEventListener("click", () => void goTo(state.index + 1));
// The button goes once the latest page is reached: the quill takes the focus.
latestButton.addEventListener("click", () => void goToNamed(latest()).then(() => state.index === latest() && quillOrEnd().focus({ preventScroll: true })));

document.addEventListener("keydown", (event) => {
  if (event.altKey || event.ctrlKey || event.metaKey) return;
  if (trade.visible) {
    if (event.key === "Escape") trade.close();
    return;
  }
  if (event.key === "Escape" && state.panel) {
    closePanel();
    return;
  }
  if (event.key === "Escape" && previously.visible) {
    previously.hide();
    return;
  }
  // The page keys rest while a panel is open (it has the focus, and its own lists and fields), and in any field.
  const target = event.target as HTMLElement | null;
  if (state.panel) {
    // An open panel scrolls by the keys at once, before Tab has gone into it.
    const page = panelBody.clientHeight * 0.9;
    const by = { ArrowDown: 40, ArrowUp: -40, PageDown: page, PageUp: -page, " ": page, Home: -panelBody.scrollHeight, End: panelBody.scrollHeight }[event.key];
    if (by === undefined || target !== panel) return;
    event.preventDefault();
    panelBody.scrollBy({ top: event.key === " " && event.shiftKey ? -by : by });
    return;
  }
  if (target && (["TEXTAREA", "INPUT", "SELECT"].includes(target.tagName) || target.isContentEditable)) return;
  const moves: Record<string, () => number> = {
    ArrowLeft: () => state.index - 1,
    ArrowRight: () => state.index + 1,
    PageUp: () => state.index - 1,
    PageDown: () => state.index + 1,
    Home: () => 0,
    End: () => latest(),
  };
  const move = moves[event.key];
  if (!move || !state.pages.length) return;
  event.preventDefault();
  void goTo(move());
});

// ---------- Stories ----------

/** The stories whose deletion the server has not yet answered. */
const deleting = new Set<string>();

/** Take a story off the shelf for good: its pages, pictures and voices go with it. */
async function deleteStory(id: string, title: string): Promise<void> {
  if (state.writing) return say(wait, true);
  if (deleting.has(id)) return;
  if (!confirm(`Delete "${title}" from the shelf? Its pages, pictures and voices go too, and it cannot be brought back.`)) return;
  deleting.add(id);
  try {
    await api.deleteStory(id);
    forgetStory(id);
    await loadLibrary();
    panel.focus(); // the button pressed is gone
    say(`"${title}" is gone.`);
  } catch (error) {
    sayError(error);
  } finally {
    deleting.delete(id);
  }
}

/** A deleted story is not loaded or written again: close it if it is the open one, and drop what was kept for it. */
function forgetStory(id: string): void {
  if (sentWords()?.storyId === id) sessionStorage.removeItem(sentKey);
  if ((JSON.parse(sessionStorage.getItem(unsentKey) ?? "null") as Unsent | null)?.storyId === id) sessionStorage.removeItem(unsentKey);
  keepOne(nextBookKey, id, undefined);
  if (state.nextBook?.id === id) state.nextBook = undefined;
  if (readHash().id === id) history.replaceState(null, "", location.pathname + location.search);
  if (state.view?.Header.Id !== id) return;
  asked++; // an answer about it that is still on its way is dropped
  dropLive();
  state.view = state.engraving = state.finishing = state.screen = undefined;
  state.pages = [];
  state.index = 0;
  questioned = givenBack = openedBy = undefined;
  missing = "";
  input.value = "";
  quill.setStory(undefined);
  voice.show(undefined, 0, undefined);
  previously.hide();
  byId("book").classList.add("closed");
  byId("story-title").textContent = "RPGGen";
  byId("almanac").textContent = "";
  document.title = "RPGGen — the storybook";
  updateControls();
}

/** The page being written is gone, or stored. */
function dropLive(): void {
  state.live?.dispose();
  state.live = undefined;
}

/** Put a story, as the server tells it now, on show at page `index`. */
function showStory(view: StoryView, index: number): void {
  state.view = view;
  state.pages = view.Pages;
  dropLive();
  state.index = index;
  quill.setStory(view.Header.Id, view.Pages.length);
  byId("almanac").textContent = [view.Clock, view.Weather].filter(Boolean).join(" · ");
  book.show(spreadAt(index));
  trade.faces();
}

/** What was last said to be missing from a story, because a file of it was damaged (#599). */
let missing = "";

/** Open a story. False if its answer came too late to be shown (another story was asked for, a turn began, or the
 *  trade counter was opened). `recap`: a story being reopened, so the "Previously..." card is laid over it if it opens on its latest page. */
async function openStory(id: string, page?: number, recap = false): Promise<boolean> {
  const ask = ++asked;
  const view = await api.getStory(id);
  if (ask !== asked || state.writing || trade.visible) return false;
  // The server answers 404 for a story whose opening failed; a view with no pages would leave no page to show.
  if (!view.Pages.length) throw new Error(`"${view.Header.Title}" has no pages: its opening was never written.`);
  if (state.view?.Header.Id !== id) questioned = undefined; // its question left the card with it
  // The plate being drawn may be another story's.
  if (statusLine.textContent === stageText("illustrating") && state.engraving?.storyId !== id) say("");
  if (without && statusLine.textContent === without && state.view?.Header.Id !== id) say("");
  showStory(view, page !== undefined && page >= 0 && page < view.Pages.length ? page : view.Pages.length - 1);
  byId("story-title").textContent = view.Header.Title;
  document.title = `${view.Header.Title} — RPGGen`;
  byId("book").classList.remove("closed");
  previously.hide();
  if (recap && view.Recap && state.index === latest()) previously.show(view.Recap);
  // The library is done with, and so is another story's form for its next book (what is written there is kept).
  const othersForm = state.panel === "next-book" && state.nextBook?.id !== id;
  if (isLibraryPage(state.panel) || othersForm) closePanel();
  else renderPanel();
  updateControls();
  if (missing && statusLine.textContent?.endsWith(missing)) say(""); // of the story open before
  missing = view.Missing.join(" ");
  if (missing) say(missing);
  if (othersForm) focusQuill(); // the button that opened the form went with the other story
  if (view.Unfinished) void awaitLastSteps(id);
  return true;
}

/** The latest page of a story just opened may still be drawn, read and noted, for a turn this tab no longer hears (it was
 *  reloaded, #341, or its connection dropped, #361): look again for some minutes, show the plate once it is there, and
 *  what the steps after it found once they are over. */
async function awaitLastSteps(id: string): Promise<void> {
  if (state.view?.Header.Id !== id) return;
  const number = latest();
  finishing(id, number, "noting");
  for (let look = 0; look < 100; look++) {
    await pause(3000);
    const view = await api.getStory(id).catch(() => undefined);
    if (state.view?.Header.Id !== id) return finishing(id, number); // not known any more
    if (state.writing || latest() !== number) return;
    if (!view || state.engraving) continue; // an earlier page's picture, which the reader asked for
    if (view.Pages[number]?.Image && !state.pages[number]?.Image) await refresh(id).catch(() => undefined);
    if (!view.Unfinished) {
      finishing(id, number);
      return refreshAfter(id);
    }
  }
}

/** A fork is on its way: a second click makes no second telling (#361). */
let forking = false;

/** Fork the open story at `page` and open the new story there (Journal: "Tell it another way from here"). */
async function forkHere(page: number): Promise<void> {
  const id = state.view?.Header.Id;
  if (!id || forking) return;
  // A turn in progress holds the story's pen: the server would refuse.
  if (state.writing) return say(wait, true);
  forking = true;
  say("The other telling is being set down…"); // it waits for a picture that is still being drawn
  try {
    const fork = await api.forkStory(id, page);
    await loadLibrary();
    say("");
    // A turn was begun meanwhile, or another story opened.
    if (!(await openStory(fork.Id, page))) return say("The other telling is in the library.");
    writeHash();
    leavePanel();
    focusQuill();
  } catch (error) {
    sayError(error);
  } finally {
    forking = false;
  }
}

/** Reload the story after a turn: same spread (or the latest, `toLatest`), the finished page replacing its draft without
 *  a flip. False if another story was asked for meanwhile (it is left alone). */
async function refresh(id: string, toLatest = false): Promise<boolean> {
  const ask = asked;
  const view = await api.getStory(id);
  if (ask !== asked || state.view?.Header.Id !== id) return false;
  const last = view.Pages.length - 1;
  showStory(view, toLatest ? last : Math.min(state.index, last));
  byId("book").querySelector(".dice-row")?.classList.add("arrived");
  renderPanel();
  updateControls();
  return true;
}

async function loadLibrary(): Promise<void> {
  [state.stories, state.tales, state.unlisted] = await Promise.all([
    api.listStories(),
    state.tales.length ? state.tales : api.listTales(),
    api.listUnlisted().catch(() => []),
  ]);
  if (isLibraryPage(state.panel)) renderPanel();
}

/** What the reader is told of a page that did not come, whose words are back in the quill. Only what the storyteller's model did
 *  (each such reason of the server's begins so: Failures.fs, Llm.fs) may go better a second time. */
const notWritten = (error: string) =>
  `The page was not written: ${error.replace(/[.\s]+$/, "")}. Your words are kept${error.startsWith("the storyteller") ? ": send them again, or say it another way" : ""}.`;

/** What the server says of a model that is not there begins so. */
const forWantOfStoryteller = (failure: string | undefined) => failure?.startsWith("the storyteller") ?? false;

/** What stands before the notice of a missing storyteller, after a page or an opening failed for want of it. */
let failedBefore: string | undefined;
let looking = false;

/** Is the storyteller's model there? If not, say so at the quill (and on the open panel) with what to do, and say when it is. Asked as
 *  the page is opened, and after a failure (`failed` says what failed); then every few seconds until it is there. Another notice that
 *  is on show at the start (words given back, say) stays before it. */
async function lookForStoryteller(failed?: string): Promise<void> {
  if (failed !== undefined) failedBefore = failed;
  if (looking) return;
  looking = true;
  let told: string | undefined;
  let prefix = "";
  let story: string | undefined; // whose the prefix is
  try {
    for (;;) {
      const answer = await api.getReady().catch(() => undefined); // the server itself is gone: each request says so
      const shown = statusLine.textContent ?? "";
      if (answer && !answer.Waiting) {
        if (told !== undefined && shown === told && !state.writing) say(`${prefix}The storyteller is ready.`);
        return;
      }
      if (!answer && told === undefined) return;
      if (answer?.Waiting && !state.writing && (failedBefore !== undefined || told === undefined || !shown || shown === told)) {
        const here = state.view?.Header.Id;
        if (failedBefore !== undefined) prefix = failedBefore;
        else if (told === undefined) prefix = shown && `${shown} `;
        else if (!shown || here !== story) prefix = "";
        story = here;
        failedBefore = undefined;
        const notice = prefix + answer.Waiting;
        // Said once: a screen reader would read it out at each asking.
        if (shown !== notice || (state.panel && panelNote.textContent !== notice)) say(notice, true);
        told = notice;
      }
      await pause(4000);
    }
  } finally {
    looking = false;
    failedBefore = undefined;
  }
}

/** Tell the reader when nothing has come for much longer than a page ever takes (#594): the server waits for its model far longer
 *  than anybody would. `heard` is for each event that comes, and takes the alarm back; `stop` when the page is there or the stream
 *  is over. Longer before the first event and while the server waits: the last page's picture, reading and notes come first. */
function longWait(words: string): { heard: (event: TurnEvent) => void; stop: () => void } {
  const alarm = `${words} See that LM Studio is running with its model loaded.`;
  let timer: number | undefined;
  let before = ""; // what the quill line said when the alarm took its place
  const stop = () => window.clearTimeout(timer);
  const within = (seconds: number) => {
    stop();
    timer = window.setTimeout(() => {
      before = statusLine.textContent ?? "";
      say(alarm, true);
    }, seconds * 1000);
  };
  within(180);
  const heard = (event: TurnEvent) => {
    if (statusLine.textContent === alarm) say(before);
    within(event.kind === "Stage" && ["waiting", "noting", "planning"].includes(event.name) ? 180 : 90);
  };
  return { heard, stop };
}

/** Feed a turn's events into the live page. */
function feed(live: LivePage, event: TurnEvent): void {
  switch (event.kind) {
    case "Stage":
      live.setStage(event.name);
      say(stageText(event.name));
      break;
    case "Rolled":
      live.setRolled(event.text);
      break;
    case "Resolved":
      live.settle();
      if (event.shot) sketch(byId("book"), Number(live.root.dataset.number), event.shot);
      break;
    case "NarrationDelta":
      live.addNarration(event.text);
      break;
    case "Failed":
      live.fail(event.error);
      // An opening has no words to give back; `begin` says what became of it.
      say(live.root.dataset.number === "0" ? `Something went wrong: ${event.error}` : notWritten(event.error), true);
      break;
    default:
      break;
  }
}

// ---------- Pictures: the page is shown first, its plate after ----------

/** Draw page `number`'s plate again if that page of the open story is on show. */
function showPlate(storyId: string, number: number): void {
  if (state.view?.Header.Id !== storyId) return;
  const page = state.pages.find((candidate) => candidate.Number === number);
  if (page) redrawPlate(byId("book"), page, context(page));
}

const noPicture = (number: number) => `No picture came for page ${number}: the program that draws (ComfyUI) is not running, or could not draw it. The story goes on without it; Draw this picture, on the empty plate, tries again.`;
const noReading = (number: number) => `Page ${number} could not be read aloud: see that the voice program is running, then press Read aloud.`;
const makingReady = "The storyteller makes ready to read…";
const pageWritten = "The page is written.";
/** What was last said that a page goes without. */
let without = "";

/** Say what a page goes without (#594), unless the quill line has something else to say. */
function goesWithout(words: string): void {
  const told = statusLine.textContent ?? "";
  if (state.writing || (told && told !== pageWritten && told !== makingReady && told !== without)) return;
  without = told && told === without ? `${told} ${words}` : words;
  say(without);
}

/** The plate on view offers its missed picture now, or no longer. A picture there is left alone: it would fade in again. */
function showPlateOnView(): void {
  if (!state.writing && !state.pages[state.index]?.Image) showPlate(state.view?.Header.Id ?? "", state.index);
}

function pageInHandDone(): void {
  pagesInHand--;
  showPlateOnView();
  voice.offerReading();
}

/** The server is at this step of page `number`, or (none) has done all that the next turn waits for. */
function finishing(storyId: string, number: number, step?: "covering" | "noting" | "planning"): void {
  if (step) state.finishing = { storyId, number, step };
  else if (state.finishing?.storyId === storyId && state.finishing.number <= number) state.finishing = undefined;
  showHeld();
}

/** Say what the turn just sent waits for, while it waits. */
function showHeld(): void {
  if (!state.held || !state.live) return;
  const here = <Step extends { storyId: string }>(step?: Step) => (step?.storyId === state.view?.Header.Id ? step : undefined);
  const stage = here(state.engraving) ? "waiting" : (here(state.finishing)?.step ?? "interpreting");
  state.live.setStage(stage);
  say(stageText(stage));
}

/** The engraver's events for page `number`, after the page itself was shown. */
function onPicture(storyId: string, number: number, event: TurnEvent): void {
  if (event.kind === "Stage" && event.name === "illustrating") {
    state.engraving = { storyId, number };
    if (!state.writing) say(stageText("illustrating"));
    showPlate(storyId, number);
    updateControls();
  } else if (event.kind === "Stage" && event.name === "undrawn") {
    pictureDone(storyId, number);
    if (state.view?.Header.Id === storyId) goesWithout(noPicture(number));
  } else if (event.kind === "Stage" && (event.name === "covering" || event.name === "noting" || event.name === "planning")) {
    finishing(storyId, number, event.name);
  } else if (event.kind === "Stage" && event.name === "noted") {
    finishing(storyId, number);
    void refreshAfter(storyId); // the voices made after this take a while (#479)
  } else if (event.kind === "PictureReady") {
    const { Number: pictured, Image, ImagePrompt } = event.picture;
    // The open Gallery shows the plate now, not when the panel is next drawn (#153).
    if (pageGets(storyId, pictured, { Image, ImagePrompt }) && state.panel === "gallery") renderPanel();
    pictureDone(storyId, number);
    if (Object.keys(event.picture.Timings ?? {}).some((stage) => stage.startsWith("portrait-"))) void refreshPortraits(storyId);
  } else if (event.kind === "ChronicleReady") {
    // A chronicle entry was written after the page (#29): the Journal shows it.
    void refreshJournal(storyId);
  }
}

/** What the server says when it does not make what a page missed. */
const tellRefused = (event: TurnEvent): void => {
  if (event.kind === "Failed") say(event.error, true);
};

/** What page `number` has by now: another tab may have had it made. */
async function learnPage(storyId: string, number: number): Promise<void> {
  const stored = await api.getStory(storyId).then(({ Pages }) => Pages.find((page) => page.Number === number), () => undefined);
  const drawn = state.pages.find((page) => page.Number === number)?.Image;
  if (!stored) return;
  const { Image, ImagePrompt, Audio } = stored;
  if (!pageGets(storyId, number, { ...(Image ? { Image, ImagePrompt } : {}), ...(Audio ? { Audio } : {}) })) return;
  if (Image && !drawn) showPlate(storyId, number);
  voiceFollows();
}

/** Draw the picture that page `number` missed because ComfyUI was down (#594). A turn sent meanwhile waits for it. */
async function drawMissed(storyId: string, number: number): Promise<void> {
  if (state.writing || state.engraving) return;
  const focused = document.activeElement?.classList.contains("plate-draw"); // the button goes while the plate is drawn
  pagesInHand++;
  onPicture(storyId, number, { kind: "Stage", name: "illustrating" }); // at once: the server may finish something else first
  try {
    await api.makeMissed(storyId, number, "Picture", (event) => (event.kind === "Failed" ? tellRefused(event) : onPicture(storyId, number, event)));
  } catch (error) {
    sayError(error);
  }
  await learnPage(storyId, number);
  pictureDone(storyId, number);
  finishing(storyId, number);
  pageInHandDone();
  if (focused && document.activeElement === document.body)
    (byId("book").querySelector<HTMLElement>(".plate-draw") ?? (input.disabled ? latestButton : input)).focus({ preventScroll: true });
}

/** Read the story again and take what `news` picks of it, if the story is still open. The pages on show stay as they are. */
async function reread(storyId: string, news: (view: StoryView) => Partial<StoryView>): Promise<void> {
  const view = await api.getStory(storyId).catch(() => undefined);
  if (!view || state.view?.Header.Id !== storyId) return;
  state.view = { ...state.view, ...news(view) };
  trade.faces();
  renderPanel();
}

/** A picture drew portraits (a first look or a changed one, #44): the cameos show them now rather than after the next page. */
const refreshPortraits = (storyId: string) => reread(storyId, ({ Party, People }) => ({ Party, People }));

/** The DM answered at the table (#120), or a chronicle entry was written (#29): the Journal now holds it, and an answer
 *  may have changed the party or the people met. */
const refreshJournal = (storyId: string) => reread(storyId, ({ Journal, Party, People, Map }) => ({ Journal, Party, People, Map }));

const placeOf = (view: StoryView | undefined) => view?.Map.Places.find((place) => place.Here)?.Id;

/** The DM answered: an answer that set the party's place (#589) also changes who trades under the page, the way on and the
 *  quill's choices. */
async function refreshAnswered(storyId: string): Promise<void> {
  const before = placeOf(state.view);
  await refreshJournal(storyId);
  if (state.view?.Header.Id === storyId && placeOf(state.view) !== before && !state.writing) await refresh(storyId).catch(sayError);
}

/** What the last steps after a page may have changed: the book has closed, and the page offers the next one (#223), or
 *  somebody here turns out to keep a shop (#328), and the page offers to trade; or a job was taken, a way was measured or
 *  a thing was handed over, and a ribbon tells of it (#582). */
async function refreshAfter(storyId: string): Promise<void> {
  const view = await api.getStory(storyId).catch(() => undefined);
  if (!view || state.writing || state.view?.Header.Id !== storyId) return;
  if (view.Ended && !state.view.Ended) return void (await refresh(storyId).then(focusQuill, sayError)); // the quill has gone
  const { Party, People, Quests, Map, Journal, PlateToCome } = view;
  state.view = { ...state.view, Party, People, Quests, Map, Journal, PlateToCome };
  const page = state.pages[latest()];
  if (page) redrawTraders(byId("book"), page, context(page));
  showPlateOnView(); // no picture came: it can be asked for now
  trade.faces();
  renderPanel();
}

/** The engraver is done with page `number` (its picture arrived, or the stream ended without one). */
function pictureDone(storyId: string, number: number): void {
  if (state.engraving?.storyId !== storyId || state.engraving.number !== number) return;
  state.engraving = undefined;
  if (state.view?.Header.Id === storyId && number === state.view.Pages.length - 1) state.view = { ...state.view, PlateToCome: false }; // drawn, or never will be
  if (!state.writing && statusLine.textContent === stageText("illustrating")) say("");
  showPlate(storyId, number);
  if (number !== state.index) showPlateOnView(); // its own missed picture can be asked for now
  updateControls();
  showHeld();
}

/** The page for these words is stored: they are not sent again. */
function wordsWritten(typed: string): void {
  if (input.value.trim() === typed) input.value = ""; // words written while the DM asked (#224) are kept
  sessionStorage.removeItem(sentKey);
  givenBack = undefined;
  say(pageWritten); // said once, by the one status region (the engraver's stage may follow it)
}

/** A turn's page is stored: the quill is free at once, and the page is shown as stored (its plate still to come).
 *  False if it could not be read. */
async function turnShown(storyId: string, typed: string): Promise<boolean> {
  wordsWritten(typed);
  state.writing = false;
  const read = await refresh(storyId).then(
    () => true,
    (error: Error) => {
      say(error.message, true);
      return false;
    },
  );
  focusQuill();
  return read;
}

const draft = (number: number, typed: string): Page => ({
  Number: number,
  Input: typed,
  Rolls: [],
  Summary: "",
  Narration: "",
});

// ---------- The DM screen (#212): read-only, from the log, and live while a watched turn runs ----------

/** The DM screen of the open story, kept across redraws (what is unfolded, the spoiler toggle). */
function screenState(): ScreenState | undefined {
  const id = state.view?.Header.Id;
  if (!id) return undefined;
  if (state.screen?.storyId !== id) state.screen = { storyId: id, spoilers: false, open: new Map(), raw: new Set() };
  return state.screen;
}

/** Read the DM screen from the log (and the spoilers, if the reader asked for them), then redraw it if it is open. */
async function loadScreen(): Promise<void> {
  const screen = screenState();
  if (!screen) return;
  const { storyId, spoilers } = screen;
  screen.readAt = state.view?.Pages.length;
  try {
    const [read, notebooks, arc] = await Promise.all([
      api.getScreen(storyId, spoilers),
      spoilers ? api.getNotebooks(storyId) : Promise.resolve(undefined),
      spoilers ? api.getArc(storyId) : Promise.resolve(undefined),
    ]);
    if (state.screen !== screen || screen.spoilers !== spoilers) return;
    const pages = read.Pages;
    screen.pages = pages;
    screen.unwritten = read.Unwritten;
    screen.notebooks = notebooks;
    screen.arc = arc;
    screen.error = undefined;
    // The live page is in the log now.
    if (screen.live && pages.some((page) => page.Number === screen.live?.number)) screen.live = undefined;
  } catch (error) {
    if (state.screen !== screen) return;
    screen.error = (error as Error).message;
  }
  if (state.panel === "screen") renderPanel();
}

/** A watched turn's DM screen event. */
function onScreen(storyId: string, number: number, event: api.ScreenEvent): void {
  const screen = state.screen;
  if (!screen || screen.storyId !== storyId) return;
  if (screen.live?.number !== number) screen.live = { number, calls: [] };
  if ("Called" in event) screen.live.calls = [...screen.live.calls, event.Called];
  else screen.live.page = event.PageShown;
  if (state.panel === "screen") renderPanel();
}

/** The page the DM has asked about with no answers to choose (#297), as "story/number": what is sent for it next is the
 *  answer, so the DM does not ask twice. A reload, or another story opened, forgets it. */
let questioned: string | undefined;

// A page left while it is written (a reload, a phone that slept) is not written: its words wait here for the reader.
const sentKey = "rpggen.sent";
interface Sent { storyId: string; number: number; typed: string; toward?: string }
const keepSent = (sent: Sent) => sessionStorage.setItem(sentKey, JSON.stringify(sent));
const sentWords = () => JSON.parse(sessionStorage.getItem(sentKey) ?? "null") as Sent | null;
/** The kept words, once they are back in the quill: sent as they are, they still set out for their place (#348). */
let givenBack: Sent | undefined;

input.addEventListener("input", () => sessionStorage.removeItem(sentKey)); // changed since: the old words are not wanted

/** Put the words of a page that was never written back in the quill. They stay kept until they are changed or their page is written: the reader may reload again (#479). */
function giveBackSent(): void {
  const sent = sentWords();
  if (!sent || sent.storyId !== state.view?.Header.Id || sent.number !== state.pages.length) return sessionStorage.removeItem(sentKey);
  if (input.value) {
    sessionStorage.removeItem(sentKey);
    say(`That page was not written: ${sent.typed} ${missing}`.trim()); // a button's words: the quill has others of the reader's own
    return showQuill();
  }
  input.value = sent.typed;
  givenBack = sent;
  say(`That page was not written. Your words are kept: send them again. ${missing}`.trim());
  showQuill();
}

// Words in the quill that were not sent yet, kept over a reload.
const unsentKey = "rpggen.unsent";
interface Unsent { storyId: string; words: string }

function keepUnsent(): void {
  const storyId = state.view?.Header.Id;
  if (!storyId) return; // left before the story was open: what was kept before stays kept
  const words = input.value;
  // The words sent for the next page are kept as such: once it is written nobody wants them back.
  const sent = sentWords();
  const next = state.pages.length - (state.writing ? 1 : 0);
  const kept = sent?.storyId === storyId && sent.number === next && sent.typed === words.trim();
  if (words.trim() && !kept) sessionStorage.setItem(unsentKey, JSON.stringify({ storyId, words } satisfies Unsent));
  else sessionStorage.removeItem(unsentKey);
}

function giveBackUnsent(): void {
  const unsent = kept<Unsent>(unsentKey);
  if (unsent && unsent.storyId === state.view?.Header.Id && !input.value) input.value = unsent.words;
}

/** Send words for a page past the quill, which may hold words not sent yet (#341). `toward`: the place they set out for. */
function send(typed: string, toward?: string): void {
  if (state.writing) return say(wait, true);
  leavePanel();
  if (state.tearing) return say(tearing, true);
  // The panel may have been opened from an earlier page: the turn is taken on the latest.
  void goToNamed(latest()).then(() => {
    focusQuill(); // if nothing is written after all, the reader is there
    if (input.disabled) return say("Go to the latest page to do that.", true);
    void quill.submit(typed, (typed) => play(typed, undefined, toward));
  });
}

/** Set out for a place by its id, so nobody has to read it out of the words (#348). */
const travel = (to: string, typed: string) => send(typed, to);

/** Tell the DM that the party is at a place already (#589): answered on the card, with no page. */
function alreadyAt(at: string, name: string): void {
  if (state.writing) return say(wait, true);
  leavePanel();
  if (state.tearing) return say(tearing, true);
  void goToNamed(latest()).then(() => {
    focusQuill();
    if (input.disabled) return say("Go to the latest page to do that.", true);
    void quill.ask(`We are already at ${name}.`, at).then(() => state.view && showQuill()); // on a phone the card is under the page
  });
}

/** What a page's stream has told: a turn's or an opening's. */
interface Heard {
  /** Set once the page is stored and being shown; the engraver's events after it wait for it. */
  shown?: Promise<void>;
  /** Why no page came. */
  failure?: string;
}

/** Take one event of the stream that writes page `number` into `live`. `show`: the page is stored, show it so. */
function hear(heard: Heard, live: LivePage, storyId: string | undefined, number: number, event: TurnEvent, show: (id: string) => Promise<void>): void {
  if (heard.shown && storyId) heard.shown = heard.shown.then(() => onPicture(storyId, number, event));
  else if (event.kind === "PageReady" && storyId) {
    finishing(storyId, number, "noting");
    heard.shown = show(storyId);
  }
  else {
    if (event.kind === "Failed") heard.failure = event.error;
    feed(live, event);
  }
}

/** The stream of a page that was written is over. `dropped`: it broke, so its picture is still drawn and nobody tells
 *  this tab. `unread`: the stored page could not be fetched when it was ready. */
async function pageDone(storyId: string, number: number, dropped: boolean, unread = false): Promise<void> {
  pictureDone(storyId, number);
  finishing(storyId, number);
  // Once more (#361), unless the reader has gone on meanwhile.
  if (unread && !state.writing && state.view?.Header.Id === storyId && state.view.Pages.length <= number)
    await refresh(storyId).then((read) => read && say(""), sayError);
  if (dropped) void awaitLastSteps(storyId);
  await refreshAfter(storyId);
}

/** A turn was refused because page `number` is another tab's: show that page once it is written, with its picture. */
async function awaitOthersPage(id: string, number: number): Promise<void> {
  for (let look = 0; look < 100 && state.view?.Header.Id === id && !state.writing; look++) {
    if (state.pages.length > number) {
      const { typed } = sentWords() ?? {};
      if (state.view.Ended) say(`The tale has ended in another tab.${typed ? ` Your words were not used: "${typed}"` : ""}`, true); // the quill has gone
      else say("The story has moved on in another tab. Your words are kept.", true);
      return awaitLastSteps(id);
    }
    await pause(3000);
    const view = await api.getStory(id).catch(() => undefined);
    if (view && view.Pages.length > number && !state.tearing && !trade.visible && state.view?.Header.Id === id) await refresh(id, true).catch(() => undefined);
  }
}

/** A turn that left no page: `failed`, or the DM asked first (`question`). The book goes back to its last page, and the
 *  words stay in the quill. Still writing until the story is reloaded: no other story is opened under the refresh. */
async function takeBack(before: StoryView, number: number, typed: string, failed: boolean, question?: { question: string; invites?: string }, toward?: string): Promise<void> {
  const storyId = before.Header.Id;
  try {
    if (failed) await pause(2500); // let the error be read
    await refresh(storyId, true).then(
      () => {
        // Stored after all, as the connection went or after it: sent again, the page would be written twice.
        if (failed && state.view?.Header.Id === storyId && state.pages[number]?.Input === typed) {
          questioned = undefined;
          wordsWritten(typed);
          void awaitLastSteps(storyId);
          return;
        }
        const sent = sentWords();
        // The DM asks for more of them, or they may be sent again.
        if ((failed || question?.invites === undefined) && !input.value && sent?.storyId === state.view?.Header.Id) {
          input.value = typed; // a button's words, which were never in the quill
          givenBack = sent ?? undefined;
        }
        if (!question) return;
        const { invites } = question;
        // Only once the reader is shown it, and only in a fight (what do the heroes do?). Outside one the DM has only said that
        // the sheets stay as they are (#525): the next words are new, and may ask somebody to join the party.
        if (invites === undefined && before.Fighting) questioned = `${storyId}/${number}`;
        const choices =
          invites === undefined
            ? []
            : [
                { label: "Ask", choose: () => void play(typed, { Invites: invites }, toward) },
                { label: "Carry on", choose: () => void play(typed, {}, toward) },
              ];
        quill.dmAsks(typed, question.question, choices);
        say("");
      },
      (error: Error) => {
        // The story cannot be read again: back to its last page, without the one that was not written.
        dropLive();
        state.pages = state.view?.Pages ?? before.Pages; // with a plate that came meanwhile
        state.index = latest();
        sayError(error);
      },
    );
  } finally {
    state.writing = false;
    // Drawn while the turn was still on, the page offers no trade, no way on and no end of the tale (#479).
    if (state.view?.Header.Id === storyId) book.show(spreadAt(state.index));
    updateControls();
  }
  focusQuill(); // after a failure too: the typed words are still there to mend
  if (state.view?.Header.Id === storyId) showQuill();
}

/** The words sent were put to the DM: the question is asked as `/ask` asks it, and the act beside it is sent for its page. */
async function askDm(storyId: string, typed: string, put: api.PutToDm): Promise<void> {
  if (state.view?.Header.Id !== storyId) return;
  sessionStorage.removeItem(sentKey);
  if (statusLine.textContent === stageText("interpreting")) say(""); // the scribe has read them
  const act = put.Act;
  if (act === undefined) return quill.ask(put.Question);
  if (input.value.trim() === typed) input.value = act;
  const playAct = () => quill.submit(act, (typed) => play(typed));
  if (put.ActFirst) {
    await playAct();
    if (state.view?.Header.Id === storyId) await quill.ask(put.Question);
  } else {
    await quill.ask(put.Question);
    if (state.view?.Header.Id === storyId) await playAct();
  }
}

/** Send the words for a page. `answer`: what the reader chose when the DM asked about them (#224). */
async function play(typed: string, answer?: api.Answer, toward?: string): Promise<void> {
  const view = state.view;
  if (!view || state.writing || state.tearing) return;
  asked++; // a story asked for before this turn began is not opened over it
  previously.hide();
  const page = draft(state.pages.length, typed);
  const live = new LivePage(page, context(page));
  state.live = live;
  state.pages = [...state.pages, page];
  state.writing = true;
  state.index = latest();
  const storyId = view.Header.Id;
  if (givenBack?.storyId === storyId && givenBack.number === page.Number && givenBack.typed === typed) toward ??= givenBack.toward;
  keepSent({ storyId, number: page.Number, typed, toward });
  let question: { question: string; invites?: string } | undefined;
  let put: api.PutToDm | undefined;
  // The server holds this turn until the last page's picture is drawn and its notes are made.
  state.held = true;
  showHeld();
  updateControls();
  const heard: Heard = {};
  let unread = false;
  const show = async () => {
    unread = !(await turnShown(storyId, typed));
  };
  // The stream broke, or closed with neither the page nor a failure. The page counts only if it was stored after all
  // (else the reader would send it twice).
  const storedAnyway = () =>
    api.getStory(storyId).then(
      (stored) => stored.Pages.length > page.Number,
      () => false,
    );
  let taken = false; // a turn that is refused has no events
  let dropped = false;
  let refused = false;
  // The DM screen's events only while it is open (they carry what the players never see).
  const watched = state.panel === "screen";
  const quiet = longWait("This page takes much longer than usual. To stop waiting, reload: your words are kept.");
  pagesInHand++;
  try {
    await book.turn("forward", spreadAt(state.index));
    const asks = questioned === `${storyId}/${page.Number}` ? {} : undefined;
    await api.takeTurn(storyId, view.Pages.at(-1)!, typed, answer ?? asks, (event) => {
      taken = true;
      if (state.live === live) state.held = false; // not for the events of the page before, whose stream is still open
      if (heard.shown || event.kind === "PageReady") quiet.stop();
      else quiet.heard(event);
      if (event.kind === "Screen") onScreen(storyId, page.Number, event.screen);
      else if (event.kind === "Questioned") question = event;
      else if (event.kind === "PutToDm") put = event;
      else {
        if (event.kind === "PageReady") questioned = undefined;
        hear(heard, live, storyId, page.Number, event, show);
      }
    }, watched, toward);
    if (!heard.shown && heard.failure === undefined && !question && !put) {
      if (await storedAnyway()) heard.shown = show();
      else {
        heard.failure = "the story stopped answering before the page was written";
        live.fail(heard.failure);
        say("The story stopped answering before the page was written. Your words are kept: send them again.", true);
      }
    }
  } catch (error) {
    dropped = taken;
    refused = (error as { status?: number }).status === 409;
    if (!heard.shown && taken && heard.failure === undefined && (await storedAnyway())) heard.shown = show();
    else if (!heard.shown) {
      heard.failure = (error as Error).message;
      live.fail(heard.failure);
      sayError(error);
    }
  }
  quiet.stop();
  if (state.live === live) state.held = false;
  pageInHandDone();
  if (!heard.shown && state.screen) state.screen.live = undefined; // no page came: the log tells of the run
  if (watched || state.panel === "screen") void loadScreen();
  if (heard.shown) {
    await heard.shown;
    await pageDone(storyId, page.Number, dropped, unread);
  } else {
    await takeBack(view, page.Number, typed, heard.failure !== undefined, question, toward);
    if (refused) void awaitOthersPage(storyId, page.Number);
    if (put && heard.failure === undefined) await askDm(storyId, typed, put);
    if (forWantOfStoryteller(heard.failure)) void lookForStoryteller("The page was not written; your words are kept. ");
  }
}

/** Begin a story from a tale or a written world. True once it has begun. */
const beginStory = (beginning: api.Beginning): Promise<boolean> =>
  begin(
    ("World" in beginning ? beginning.World.Title.trim() : "Tale" in beginning && state.tales.find((tale) => tale.Key === beginning.Tale)?.Title) || "A New Tale",
    (onEvent, onOpen) => api.newStory(beginning, onEvent, onOpen),
    "World" in beginning,
  );

/** Begin the book after a closed one, with its world and party (#223). */
const beginSequel = (id: string, lines: api.HeroLine[]): Promise<boolean> =>
  begin("The Next Book", (onEvent, onOpen) => api.beginSequel(id, lines, onEvent, onOpen));

type NextBookWritten = Record<string, string>;

const nextBookWritten = (form: HTMLFormElement): NextBookWritten =>
  Object.fromEntries([...new FormData(form)].map(([name, value]) => [name, String(value)]));

/** Ask who the heroes are now, then begin the next book. A failed opening gives the form back as it was filled in. */
async function askNextBook(id: string): Promise<void> {
  if (state.writing) return say(wait, true);
  const open = state.view;
  const view =
    open?.Header.Id === id
      ? open
      : await api.getStory(id).catch(sayError);
  if (!view) return;
  const form = nextBookForm(
    view.Header.Title,
    view.Party.filter((member) => member.Life !== "dead"),
    (lines) =>
      void beginSequel(id, lines).then((begun) => {
        if (begun) keepOne(nextBookKey, id, undefined);
        if (state.nextBook?.form !== form) return;
        if (begun) state.nextBook = undefined;
        else openPanel("next-book");
      }),
  );
  // What was written before the form was put away, or before a reload.
  keepNextBook();
  const written = keptOf<NextBookWritten>(nextBookKey)[id];
  if (written)
    for (const field of form.querySelectorAll<HTMLTextAreaElement | HTMLSelectElement>("[name]")) field.value = written[field.name] ?? field.value;
  state.nextBook = { id, form };
  openPanel("next-book");
}

/** Open a story whose opening is stored: it has begun, even if showing it fails now (a reload will find it). */
const showBegun = (id: string): Promise<void> => {
  state.writing = false;
  if (state.begunHeroes) keepOne(heroesKey, state.begunHeroes.id, undefined);
  state.begun = state.begunHeroes = undefined;
  return loadLibrary()
    .then(() => openStory(id, 0))
    .then(() => {
      sessionStorage.removeItem(beginningKey); // not before: a reload meanwhile opens it
      say("");
      focusQuill();
    })
    .catch((error: Error) => say(`The story began, but could not be shown. ${error.message} Reload to open it.`, true));
};

/** Begin a story: `ask` streams its opening. True once it has begun. */
async function begin(
  title: string,
  ask: (onEvent: (event: TurnEvent) => void, onOpen: (response: Response) => void) => Promise<void>,
  /** The world is the reader's own, from the form. */
  own = false,
): Promise<boolean> {
  if (state.writing) {
    say(wait, true);
    return false;
  }
  asked++; // a story asked for before this one began is not opened over it
  previously.hide();
  leavePanel();
  keepBeginning({ own });
  const previousId = state.view?.Header.Id;
  keepUnsent(); // for that story: this one has none until it has begun
  const page = draft(0, "");
  state.view = undefined;
  voice.show(undefined, 0, undefined);
  state.live?.dispose();
  const live = new LivePage(page, { storyId: "", title });
  live.setStage("narrating");
  state.live = live;
  state.pages = [page];
  state.index = 0;
  state.writing = true;
  byId("story-title").textContent = title;
  byId("almanac").textContent = "";
  byId("book").classList.remove("closed"); // the very first story opens a closed book
  book.show(spreadAt(0));
  updateControls();
  say("A new story is being set down…");
  const heard: Heard = {};
  let storyId: string | undefined;
  let dropped = false;
  const quiet = longWait("This opening takes much longer than usual.");
  pagesInHand++;
  try {
    await ask(
      (event) => {
        if (heard.shown || event.kind === "PageReady") quiet.stop();
        else quiet.heard(event);
        hear(heard, live, storyId, 0, event, showBegun);
      },
      (opened) => {
        storyId = opened.headers.get("X-Story-Id") ?? undefined;
        keepBeginning({ id: storyId, own });
        // The opening is read aloud as it is written: listen for it now.
        if (storyId) voice.show(storyId, 0, undefined);
      },
    );
  } catch (error) {
    dropped = true;
    if (!heard.shown) {
      heard.failure = (error as Error).message;
      live.fail(heard.failure);
    }
  }
  quiet.stop();
  pageInHandDone();
  if (heard.shown && storyId) {
    await heard.shown;
    await pageDone(storyId, 0, dropped);
    // The stream ends after the opening's plot step: a DM screen opened meanwhile was read too soon.
    if (!dropped && state.panel === "screen") void loadScreen();
    return true;
  }
  if (!dropped) {
    // No PageReady: the stream closed early. The story has begun only if its opening was stored after all.
    if (storyId && !heard.failure && !(await api.getStory(storyId).then(() => true, () => false)))
      heard.failure = "the story stopped answering before its opening was written";
    if (storyId && !heard.failure) {
      await showBegun(storyId);
      return true;
    }
    await loadLibrary().catch(() => undefined);
  }
  // A failed opening leaves no story behind: show the error a moment, then go back to where the reader was (still
  // writing until then, so no other story is opened meanwhile only to be replaced).
  say(`The story could not begin: ${heard.failure ?? "no story id"}`, true);
  try {
    await pause(2500);
    sessionStorage.removeItem(beginningKey); // not before: a page that is being left fails too, and is told of when it is back
    await loadLibrary().catch(() => undefined);
  } finally {
    state.writing = false;
  }
  if (previousId && state.stories.some((story) => story.Id === previousId)) {
    await openStory(previousId).catch(sayError);
  } else {
    dropLive();
    state.pages = [];
    byId("book").classList.add("closed");
    updateControls();
  }
  focusUnlessMoved(state.view ? quillOrEnd() : byId("new-story"));
  if (forWantOfStoryteller(heard.failure)) void lookForStoryteller("The story could not begin. ");
  return false;
}

form.addEventListener("submit", (event) => {
  event.preventDefault();
  const typed = input.value.trim();
  if (!typed || input.disabled) return;
  const here = [...byId("book").querySelectorAll<HTMLElement>(".trader-here[data-trader]")];
  const keeper =
    typed === openedBy ? undefined : counterFor(typed, here.map((line) => ({ id: line.dataset.trader!, name: line.querySelector("b")?.textContent ?? "" })));
  openedBy = keeper && typed;
  if (keeper) here.find((line) => line.dataset.trader === keeper)?.querySelector("button")?.click();
  else void quill.submit(typed, play);
});

input.addEventListener("keydown", (event) => {
  if (event.key === "Enter" && !event.shiftKey) {
    event.preventDefault();
    form.requestSubmit();
  }
});

/** Said while the quill rests for it: the page may still be read aloud and noted, which can take a while. */
const tearing = "The page will be torn out as soon as the storyteller is done with it…";

tearOutButton.addEventListener("click", async () => {
  const view = state.view;
  if (!view || !confirm("Tear out the last page? It cannot be put back.")) return;
  const id = view.Header.Id;
  const torn = view.Pages.at(-1)!;
  // Nothing else may touch the last page until the answer: the server may wait for its picture first.
  state.tearing = true;
  updateControls();
  const slow = window.setTimeout(() => say(tearing), 400);
  let refusal: string | undefined;
  try {
    await api.tearOut(id, torn);
  } catch (error) {
    refusal = (error as Error).message;
  }
  state.tearing = false;
  window.clearTimeout(slow);
  if (statusLine.textContent === tearing) say("");
  if (refusal !== undefined) say(refusal, true);
  // After a refusal too: another tab may have moved the story on (#324).
  const read = await refresh(id, true).catch((error: Error) => {
    if (refusal === undefined) say(error.message, true);
    return false;
  });
  updateControls(); // another story was opened meanwhile, or this one could not be read
  // Its line is back in the quill, to be sent again or mended. Not over words written since.
  if (read && refusal === undefined) say(""); // what was said was of the page torn out, or before it
  if (read && refusal === undefined && !input.value && state.view?.Header.Id === id) input.value = torn.Input;
  if (read) focusQuill(); // the button may be gone (no page left to tear out)
});

// The tale's end offers the same tear-out, and a fork from the page before the last (the last page may be the fall).
endNext.addEventListener("click", () => {
  if (state.view) void askNextBook(state.view.Header.Id);
});
endUndo.addEventListener("click", () => tearOutButton.click());
endFork.addEventListener("click", () => void forkHere(Math.max(0, latest() - 1)));

// New story opens the library at its tales.
byId("new-story").addEventListener("click", () => openPanel("tales"));

// ---------- Ribbons and panels ----------

const ribbons = Array.from(document.querySelectorAll<HTMLButtonElement>("[data-panel]"));

/** Open the wizard: its form is made once (from Core's offer) and kept until its story has begun. */
async function writeOwn(): Promise<void> {
  if (!state.wizard) {
    const offer = await api.getCreation().catch(sayError);
    if (!offer) return;
    state.wizard ??= createWizard(offer, {
      library: () => api.getCharacters().then((library) => library.Characters),
      check: (written) => api.checkBeginning(written).catch((error: Error) => [error.message]),
      roll: (line, taken) => api.rollWorld(line, taken),
      answer: api.answerTopic,
      write: api.writeBrief,
      begin: async (written) => {
        if (state.writing) return [wait];
        const reasons = await api.checkBeginning(written).catch((error: Error) => [error.message]);
        if (reasons.length) return reasons;
        if (state.writing) return [wait];
        // Checked: begin it. The form leaves at once, so it cannot be sent twice (reopening the wizard while the
        // opening is written gives a fresh form); it comes back only if the opening fails, so nothing typed is lost.
        const form = (state.begun = state.wizard);
        state.wizard = undefined;
        void beginStory(written).then((begun) => {
          // An empty form opened meanwhile gives way to it.
          if (!begun && !state.wizard?.written()) {
            state.wizard = form;
            if (state.panel === "wizard") renderPanel();
          }
          state.begun = undefined;
        });
        return [];
      },
    }, kept<KeptWorld>(worldKey));
  }
  openPanel("wizard");
}

/** The page whose card was pressed: Back leads there. */
let heroesFrom: LibraryPage = "tales";

/** Ask who the heroes of a ready-made tale are, then begin it (#577). Heroes written for it before are put back. */
async function askHeroes(card: Card): Promise<void> {
  if (state.writing) return say(wait, true);
  const offer = await api.getCreation().catch(sayError);
  if (!offer) return;
  const id = card.Tale ?? "";
  keepHeroes();
  const form = createHeroes(card, offer, {
    library: () => api.getCharacters().then((library) => library.Characters),
    begin: async (difficulty, party) => {
      const beginning: api.Beginning = { ...(card.Tale === undefined ? { Surprise: true } : { Tale: card.Tale }), Party: party, Difficulty: difficulty };
      if (state.writing) return [wait];
      const reasons = party ? await api.checkBeginning(beginning).catch((error: Error) => [error.message]) : [];
      if (reasons.length) return reasons;
      if (state.writing) return [wait];
      state.begunHeroes = { id, form };
      state.heroes = undefined;
      void beginStory(beginning).then((begun) => {
        if (!begun) state.heroes ??= { id, form };
        state.begunHeroes = undefined;
      });
      return [];
    },
  }, keptOf<TaleChoices>(heroesKey)[id]);
  state.heroes = { id, form };
  if (isLibraryPage(state.panel)) heroesFrom = state.panel;
  openPanel("heroes");
  form.focus();
}

// A world being written is a long form: it is kept over a reload, and so is the word that a tale's opening was being
// written, for the page leaves with the reader (#480).
const worldKey = "rpggen.world";
const beginningKey = "rpggen.beginning";

/** Whoever was being written in the character library, kept likewise. */
const characterKey = "rpggen.character";

/** The heroes and the difficulty chosen for each ready-made tale, by its id, kept likewise. */
const heroesKey = "rpggen.heroes";

/** The heroes' lines before each next book, by the story it follows, kept likewise. */
const nextBookKey = "rpggen.next-book";

/** What was kept before the reload, taken once. */
function kept<Kept>(key: string): Kept | undefined {
  const words = sessionStorage.getItem(key);
  sessionStorage.removeItem(key);
  return words ? (JSON.parse(words) as Kept) : undefined;
}

/** What is kept under `key` for each tale or story: another one's form does not put it out (#582). */
const keptOf = <Kept>(key: string) => JSON.parse(sessionStorage.getItem(key) ?? "{}") as Record<string, Kept>;

function keepOne(key: string, id: string, written: unknown): void {
  sessionStorage.setItem(key, JSON.stringify({ ...keptOf(key), [id]: written })); // undefined is left out
}

function keepHeroes(): void {
  const open = state.heroes ?? state.begunHeroes;
  if (open) keepOne(heroesKey, open.id, open.form.written());
}

function keepNextBook(): void {
  if (state.nextBook) keepOne(nextBookKey, state.nextBook.id, nextBookWritten(state.nextBook.form));
}

window.addEventListener("pagehide", () => {
  const keepForm = (key: string, form?: { written: () => unknown }) => {
    if (!form) return; // one kept before and not opened since stays kept
    const written = form.written();
    if (written) sessionStorage.setItem(key, JSON.stringify(written));
    else sessionStorage.removeItem(key);
  };
  keepForm(worldKey, state.wizard ?? state.begun);
  keepForm(characterKey, state.characters);
  keepHeroes();
  keepNextBook();
  keepUnsent();
});

/** The tale whose opening is being written: its id, once the server has given it one, and whether its world is the
 *  reader's own. */
interface Beginning { id?: string; own: boolean }

const keepBeginning = (beginning: Beginning) => sessionStorage.setItem(beginningKey, JSON.stringify(beginning));

/** Its opening is stored, or is a moment later: the server may have been at its last line as the page was left. */
async function begunAnyway(id: string): Promise<boolean> {
  const stored = () => api.getStory(id).then((view) => view.Pages.length > 0, () => false);
  if (await stored()) return true;
  await pause(700);
  return stored();
}

/** Tell of a tale whose opening was left while it was written, with its world back in the form if it was the reader's
 *  own. One that was stored after all is opened instead: true then. */
async function tellLeftOpening(): Promise<boolean> {
  const beginning = kept<Beginning>(beginningKey);
  if (!beginning) return false;
  const { id, own } = beginning;
  if (id && (await begunAnyway(id))) {
    if (own) sessionStorage.removeItem(worldKey);
    await loadLibrary();
    if (await openStory(id, 0)) closePanel();
    return true;
  }
  if (own) await writeOwn();
  const again = own ? "Your world is kept: begin it again." : "Begin it again from the library.";
  say(`That tale's opening was not written. ${again} ${missing}`.trim());
  showQuill();
  return false;
}

/** Open the character library (#330). */
async function openCharacters(): Promise<void> {
  if (!state.characters) {
    const offer = await api.getCreation().catch(sayError);
    if (!offer) return;
    state.characters ??= createCharacters(offer, () => state.panel === "characters" && showWayBack("characters"), kept<WrittenCharacter>(characterKey));
  }
  openPanel("characters");
  state.characters.load();
}

/** The DM screen as it is now. */
function dmScreen(): HTMLElement[] {
  // The story changed under the screen (another story opened, a page torn out): read the log again.
  const current = screenState();
  if (current && !state.writing && current.readAt !== state.view?.Pages.length) void loadScreen();
  return screenContent(current, {
    toggleSpoilers: () => {
      const screen = screenState();
      if (!screen) return;
      screen.spoilers = !screen.spoilers;
      renderPanel();
      void loadScreen();
    },
    setOpen: (number, open) => state.screen?.open.set(number, open),
    setRaw: (list, open) => (open ? state.screen?.raw.add(list) : state.screen?.raw.delete(list)),
  });
}

/** A thing put on, put away, handed over or laid down (#652): kept by the server beside the last page. */
async function handleThing(thing: string, act: api.ThingAct, to?: string, count?: number): Promise<void> {
  const view = state.view;
  if (!view) return;
  if (state.writing) return say(wait, true);
  // The server first ends what belongs to the page: its picture, and what comes after it.
  const slow = setTimeout(() => say("As soon as the page's last touches are done\u2026"), 800);
  try {
    await api.handleThing(view.Header.Id, thing, act, to, count);
    clearTimeout(slow);
    if (await refresh(view.Header.Id)) say(act === "drop" ? "Left here. Say in the quill that you pick it up, if you want it back." : "Done.");
  } catch (error) {
    clearTimeout(slow);
    sayError(error);
  }
}

/** One of the story's own panels, or the library. */
const storyPanel = (name: Parameters<typeof panelContent>[0]) =>
  panelContent(name, state.view, { stories: state.stories, unlisted: state.unlisted }, state.tales, state.index, {
    goToPage: (number) => {
      closePanel();
      void goToNamed(number);
    },
    openStory: (id) => {
      // A turn in progress would land its refresh on top of the other story.
      if (state.writing) return say(wait, true);
      void openStory(id, undefined, true).catch(sayError);
    },
    deleteStory: (id, title) => void deleteStory(id, title),
    newStory: (card) => void askHeroes(card),
    sequel: (id) => void askNextBook(id),
    writeOwn: () => void writeOwn(),
    turnTo: openPanel,
    characters: () => void openCharacters(),
    isKept: (name) => keptNames.has(name.trim().toLowerCase()),
    keep: async (who) => {
      try {
        await api.keepCharacter(state.view?.Header.Id ?? "", who);
        say("Kept: they are in the character library, for any new tale.");
      } catch (error) {
        sayError(error);
        throw error;
      }
    },
    fork: (page) => void forkHere(page),
    handle: (thing, act, to, count) => void handleThing(thing, act, to, count),
    begin: (words) => {
      closePanel();
      input.value = input.value.trim() ? `${input.value.trimEnd()} ${words}` : words;
      input.focus();
    },
    command: (typed) => send(typed),
    already: (at, name) => alreadyAt(at, name),
    travel: (to, name, back) => travel(to, `We go ${back ? "back " : ""}to ${name}.`),
  });

function renderPanel(): void {
  const name = state.panel;
  if (!name) return;
  const showForm = (form: HTMLElement | undefined) => {
    if (form && panelBody.firstChild !== form) panelBody.replaceChildren(form);
  };
  if (name === "characters") return showForm(state.characters?.root);
  if (name === "heroes") return showForm(state.heroes?.form.root);
  if (name === "wizard") return showForm(state.wizard?.root);
  if (name === "next-book") return showForm(state.nextBook?.form);
  const content = name === "screen" ? dmScreen() : storyPanel(name);
  const scroll = panelBody.scrollTop;
  // What the reader has chosen in a card's form stays through a redraw, and the focus with it (#341).
  const choices = () => new Map([...panelBody.querySelectorAll("select")].map((select) => [`${select.closest<HTMLElement>("[data-id]")?.dataset.id} ${select.getAttribute("aria-label")}`, select]));
  const before = choices();
  keepFocus(panelBody, () => panelBody.replaceChildren(...content), panel);
  for (const [key, select] of choices()) {
    const old = before.get(key);
    if (old && [...select.options].some((option) => option.value === old.value)) select.value = old.value;
  }
  panelBody.scrollTop = scroll;
}

/** What had the focus before a panel opened, to give it back when the panel closes. */
let beforePanel: HTMLElement | undefined;

/** What an open panel lies over is out of the keyboard's reach: the pages, the quill under the map, and on a narrow
 *  screen all the rest. The status line stays, for it is still read aloud. */
const narrow = window.matchMedia("(max-width: 800px), (max-aspect-ratio: 1/1), (max-height: 500px)");
function coverUnderPanel(): void {
  if (trade.visible) return; // the trade screen holds the whole page out of reach (`rest`), and no panel is open under it
  const open = state.panel !== undefined;
  for (const part of [byId("spread"), previous, next]) part.inert = open;
  document.querySelectorAll<HTMLElement>(".masthead, .ribbons").forEach((part) => (part.inert = open && narrow.matches));
  document.querySelectorAll<HTMLElement>("#where, #quill-row, #tale-end, #table-talk").forEach((part) => (part.inert = open && (narrow.matches || state.panel === "places")));
}
narrow.addEventListener("change", coverUnderPanel);

/** Mark the open panel's ribbon, or none. */
const markRibbon = (name?: PanelName) =>
  ribbons.forEach((ribbon) => {
    const open = ribbon.dataset.panel === name;
    ribbon.setAttribute("aria-expanded", String(open));
    ribbon.classList.toggle("open", open);
  });

/** The page of the library that an open panel was reached from, if it has one (#633). */
const pageBefore = (name: PanelName): LibraryPage | undefined => {
  switch (name) {
    case "tales":
    case "shelves":
    case "characters":
      return "library";
    case "ready-made":
    case "lands":
    case "wizard":
      return "tales";
    case "heroes":
      return heroesFrom;
    default:
      return undefined;
  }
};

/** A step back within the page itself: from a character's form to the characters. */
const stepBack = (name?: PanelName) => (name === "characters" ? state.characters?.back() : undefined);

/** The button at the panel's top left, where there is a page to go back to. */
function showWayBack(name: PanelName): void {
  const before = pageBefore(name);
  const to = stepBack(name) ? "The Characters" : before && libraryTitles[before];
  const back = byId("panel-back");
  back.hidden = !to;
  if (!to) return;
  back.setAttribute("aria-label", `Back to ${to}`);
  back.replaceChildren(el("span", { "aria-hidden": "true", text: "‹" }), ` ${to}`);
}

/** Who is in the character library, in small letters: read again each time the Party opens. */
let keptNames = new Set<string>();

async function readKeptNames(): Promise<void> {
  const library = await api.getCharacters().catch(() => undefined);
  if (!library) return;
  keptNames = new Set(library.Characters.map((one) => one.Hero.Name.trim().toLowerCase()));
  if (state.panel === "party") renderPanel();
}

/** The pictures of the party's own things, while the Party is open. */
function seekThings(): void {
  const id = state.view?.Header.Id;
  const watches = () => state.panel === "party" && state.view?.Header.Id === id;
  if (id) seekPictures(id, watches, () => watches() && renderPanel());
}
document.addEventListener("thing-painting", seekThings);

function openPanel(name: PanelName): void {
  const focused = document.activeElement;
  if (!state.panel && focused instanceof HTMLElement && !panel.contains(focused)) beforePanel = focused;
  previously.hide(); // it would stick out from under the panel
  if (!state.panel) panelNote.textContent = "";
  state.panel = name;
  coverUnderPanel();
  panel.hidden = false;
  panel.dataset.panel = name;
  showWayBack(name);
  panelBody.scrollTop = 0;
  markRibbon(name);
  // The DM screen is read from the log each time it opens (calls and notebooks come after their page).
  if (name === "screen" && state.screen) state.screen.readAt = undefined;
  panelBody.replaceChildren(); // opened anew: no choice is kept from last time
  renderPanel();
  // The Journal opens at the page being read, which may be far down a long tale (#363).
  const reading = name === "journal" ? panelBody.querySelector<HTMLElement>(".entry.current") : null;
  if (reading) {
    const [body, entry] = [panelBody.getBoundingClientRect(), reading.getBoundingClientRect()];
    if (entry.bottom > body.bottom) panelBody.scrollTop = entry.top - body.top - (body.height - entry.height) / 2;
  }
  if (isLibraryPage(name)) void loadLibrary().catch(sayError);
  if (name === "party") {
    void readKeptNames();
    seekThings();
  }
  panel.setAttribute("aria-label", panelBody.querySelector(".panel-title")?.textContent ?? "Story panel");
  // The panel itself takes the focus (its body is redrawn as the library loads, which would drop it from inside).
  panel.focus();
}

function closePanel(): void {
  const hadFocus = panel.contains(document.activeElement) || document.activeElement === document.body;
  state.panel = undefined;
  coverUnderPanel();
  panel.hidden = true;
  delete panel.dataset.panel;
  markRibbon();
  const giveBack = beforePanel;
  beforePanel = undefined;
  if (hadFocus) (giveBack?.isConnected && !giveBack.closest("[hidden]") && !giveBack.matches(":disabled") ? giveBack : quillOrEnd()).focus();
}

/** Close the panel for a page to be written: the quill has the focus after it, as after words typed there (#480). */
function leavePanel(): void {
  closePanel();
  if (document.activeElement instanceof HTMLElement) document.activeElement.blur();
}

ribbons.forEach((ribbon) =>
  ribbon.addEventListener("click", () => {
    const name = ribbon.dataset.panel as PanelName;
    if (state.panel === name) closePanel();
    else openPanel(name);
  }),
);
byId("panel-close").addEventListener("click", closePanel);
byId("panel-back").addEventListener("click", () => {
  const step = stepBack(state.panel);
  if (step) step();
  else openPanel((state.panel && pageBefore(state.panel)) ?? "library");
});

// ---------- Start ----------

/** The page is ready (#268): what waited for it can be used. `asNamed`: the story the address named is the one open. */
function ready(asNamed: boolean): void {
  if (!state.view) updateControls(); // no story to write in
  for (const button of [byId<HTMLButtonElement>("new-story"), ...ribbons]) button.disabled = false;
  book.ready();
  quill.open(asNamed);
}

async function start(): Promise<void> {
  let asNamed = false;
  const { id, page } = readHash();
  if (!id) byId("book").classList.add("closed"); // at once, so that no quill shows for a moment
  try {
    await loadLibrary();
    // Only the story that the address names (a reload, a link): with none named, the reader chooses in the library (#633).
    if (id && state.stories.some((story) => story.Id === id)) {
      try {
        asNamed = await openStory(id, page, true);
        giveBackUnsent();
        giveBackSent();
        if (await tellLeftOpening()) asNamed = false; // words typed meanwhile were for the story named
        return;
      } catch (error) {
        sayError(error); // and offer the library, so another story can be chosen
      }
    }
    byId("book").classList.add("closed");
    updateControls();
    openPanel("library");
    await tellLeftOpening();
  } finally {
    ready(asNamed);
    void lookForStoryteller();
  }
}

window.addEventListener("hashchange", () => {
  const { id, page } = readHash();
  if (!id || state.writing) return;
  if (id !== state.view?.Header.Id) void openStory(id, page).catch(sayError);
  else if (page !== undefined && page !== state.index) void goToNamed(page);
});

start().catch(sayError);
