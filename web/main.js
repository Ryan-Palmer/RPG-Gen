// The storybook page: library, the open book, the ribbons, and the quill line where the player writes.
import * as api from "./api.js";
import { Book } from "./book.js";
import { byId } from "./dom.js";
import { LivePage, engrave, leftPage, rightPage, sketch } from "./pages.js";
import { panelContent } from "./panels.js";
import { createWizard } from "./wizard.js";
const book = new Book(byId("book"), byId("spread"), byId("left-page"), byId("right-page"));
const form = byId("turn");
const input = byId("input");
const go = byId("go");
const latestButton = byId("latest");
const tearOutButton = byId("undo");
const statusLine = byId("status");
const where = byId("where");
const previous = byId("previous");
const next = byId("next");
const panel = byId("panel");
const panelBody = byId("panel-body");
const state = { stories: [], tales: [], pages: [], index: 0, writing: false };
const latest = () => state.pages.length - 1;
function context(page) {
    return {
        storyId: state.view?.Header.Id ?? "",
        title: state.view?.Header.Title ?? "A New Tale",
        dice: state.view?.Dice.find((dice) => dice.Number === page.Number)?.Rolls,
    };
}
function spreadAt(index) {
    const page = state.pages[index];
    const live = state.live;
    return {
        left: () => leftPage(page, context(page)),
        right: () => (live && index === latest() ? live.root : rightPage(page, context(page))),
    };
}
// ---------- Controls ----------
function updateControls() {
    const onLatest = state.index === latest();
    const turning = book.isTurning;
    previous.disabled = state.writing || turning || state.index <= 0;
    next.disabled = state.writing || turning || state.index >= latest();
    input.disabled = state.writing || !onLatest || !state.view;
    go.disabled = input.disabled;
    latestButton.hidden = onLatest || state.pages.length === 0;
    latestButton.disabled = state.writing;
    tearOutButton.hidden = !onLatest || state.index === 0 || state.writing;
    byId("book").dataset.page = String(state.index);
    byId("book").dataset.latest = String(onLatest);
    where.textContent = state.pages.length
        ? onLatest
            ? state.writing
                ? "Writing the next page…"
                : state.index === 0
                    ? "The opening page"
                    : `Page ${state.index} — the latest`
            : `Reading page ${state.index} of ${latest()}. The quill rests on the latest page.`
        : "";
    input.placeholder = !state.pages.length
        ? "Begin a story from the library."
        : onLatest
            ? "What does the party do?"
            : "Return to the latest page to write.";
    writeHash();
    if (state.panel === "journal")
        renderPanel();
}
function writeHash() {
    const id = state.view?.Header.Id;
    if (!id)
        return;
    const hash = `#/${encodeURIComponent(id)}/${state.index}`;
    if (location.hash !== hash)
        history.replaceState(null, "", hash);
}
function readHash() {
    const [, id, page] = location.hash.split("/");
    return { id: id ? decodeURIComponent(id) : undefined, page: page !== undefined && page !== "" ? Number(page) : undefined };
}
function say(text, error = false) {
    statusLine.textContent = text;
    statusLine.classList.toggle("error", error);
}
// ---------- Paging ----------
async function goTo(index) {
    if (state.writing || book.isTurning)
        return;
    const target = Math.max(0, Math.min(latest(), index));
    if (target === state.index)
        return;
    const direction = target > state.index ? "forward" : "backward";
    state.index = target;
    const turned = book.turn(direction, spreadAt(target));
    updateControls();
    await turned;
    updateControls();
}
previous.addEventListener("click", () => void goTo(state.index - 1));
next.addEventListener("click", () => void goTo(state.index + 1));
latestButton.addEventListener("click", () => void goTo(latest()));
document.addEventListener("keydown", (event) => {
    const target = event.target;
    if (target && (target.tagName === "TEXTAREA" || target.tagName === "INPUT" || target.isContentEditable))
        return;
    if (event.altKey || event.ctrlKey || event.metaKey)
        return;
    if (event.key === "Escape" && state.panel) {
        closePanel();
        return;
    }
    const moves = {
        ArrowLeft: () => state.index - 1,
        ArrowRight: () => state.index + 1,
        PageUp: () => state.index - 1,
        PageDown: () => state.index + 1,
        Home: () => 0,
        End: () => latest(),
    };
    const move = moves[event.key];
    if (!move || !state.pages.length)
        return;
    event.preventDefault();
    void goTo(move());
});
// ---------- Stories ----------
async function openStory(id, page) {
    const view = await api.getStory(id);
    state.view = view;
    state.pages = view.Pages;
    state.live?.dispose();
    state.live = undefined;
    state.index = page !== undefined && page >= 0 && page < view.Pages.length ? page : view.Pages.length - 1;
    byId("story-title").textContent = view.Header.Title;
    byId("almanac").textContent = [view.Clock, view.Weather].filter(Boolean).join(" · ");
    document.title = `${view.Header.Title} — RPGGen`;
    book.show(spreadAt(state.index));
    byId("book").classList.remove("closed");
    if (state.panel === "library")
        closePanel();
    else
        renderPanel();
    updateControls();
}
/** Reload the story after a turn: same spread, the finished page replacing its draft without a flip. */
async function refresh(id) {
    const view = await api.getStory(id);
    state.view = view;
    state.pages = view.Pages;
    state.live?.dispose();
    state.live = undefined;
    state.index = Math.min(state.index, latest());
    book.show(spreadAt(state.index));
    byId("book").querySelector(".dice-row")?.classList.add("arrived");
    byId("almanac").textContent = [view.Clock, view.Weather].filter(Boolean).join(" · ");
    renderPanel();
    updateControls();
}
async function loadLibrary() {
    [state.stories, state.tales] = await Promise.all([api.listStories(), state.tales.length ? state.tales : api.listTales()]);
    if (state.panel === "library")
        renderPanel();
}
/** Feed a turn's events into the live page. */
function feed(live, event) {
    switch (event.kind) {
        case "Stage":
            live.setStage(event.name);
            if (event.name === "illustrating")
                engrave(byId("book"), Number(live.root.dataset.number));
            say(live.root.querySelector(".stage")?.textContent ?? "");
            break;
        case "Rolled":
            live.setRolled(event.text);
            break;
        case "Resolved":
            live.settle();
            if (event.shot)
                sketch(byId("book"), Number(live.root.dataset.number), event.shot);
            break;
        case "NarrationDelta":
            live.addNarration(event.text);
            break;
        case "Failed":
            live.fail(event.error);
            say(`Something went wrong: ${event.error}`, true);
            break;
        default:
            break;
    }
}
const draft = (number, typed) => ({
    Number: number,
    Input: typed,
    Rolls: [],
    Beat: "",
    Summary: "",
    Narration: "",
});
async function play(typed) {
    const view = state.view;
    if (!view || state.writing)
        return;
    const page = draft(state.pages.length, typed);
    const live = new LivePage(page, context(page));
    state.live = live;
    state.pages = [...state.pages, page];
    state.writing = true;
    state.index = latest();
    say("The scribe reads your words…");
    updateControls();
    let failed = false;
    try {
        await book.turn("forward", spreadAt(state.index));
        await api.takeTurn(view.Header.Id, typed, (event) => {
            if (event.kind === "Failed")
                failed = true;
            feed(live, event);
        });
        if (!failed) {
            input.value = "";
            say("");
        }
    }
    catch (error) {
        failed = true;
        live.fail(error.message);
        say(error.message, true);
    }
    finally {
        state.writing = false;
        if (failed)
            await new Promise((resolve) => window.setTimeout(resolve, 2500)); // let the error be read
        await refresh(view.Header.Id).catch((error) => say(error.message, true));
        if (!failed)
            input.focus();
    }
}
/** Begin a new story from a tale (chosen in the library, so no confirmation: the open book stays on its shelf). */
/** Begin a story from a tale or a written world. True once it has begun. */
async function beginStory(beginning) {
    if (state.writing)
        return false;
    closePanel();
    const previousId = state.view?.Header.Id;
    const page = draft(0, "");
    state.view = undefined;
    state.live?.dispose();
    const title = "World" in beginning ? beginning.World.Title.trim() || "A New Tale" : "A New Tale";
    const live = new LivePage(page, { storyId: "", title });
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
    let failure;
    try {
        const response = await api.newStory(beginning, (event) => {
            if (event.kind === "Failed")
                failure = event.error;
            feed(live, event);
        });
        const id = response.headers.get("X-Story-Id");
        state.writing = false;
        if (id && !failure) {
            // The story is stored: it has begun, even if showing it fails now (a reload will find it).
            try {
                await loadLibrary();
                await openStory(id, 0);
                say("");
            }
            catch (error) {
                say(`The story began, but could not be shown: ${error.message}. Reload to open it.`, true);
            }
            return true;
        }
        await loadLibrary().catch(() => undefined);
    }
    catch (error) {
        failure = error.message;
        live.fail(failure);
    }
    // A failed opening leaves no story behind: show the error a moment, then go back to where the reader was.
    state.writing = false;
    say(`The story could not begin: ${failure ?? "no story id"}`, true);
    await new Promise((resolve) => window.setTimeout(resolve, 2500));
    await loadLibrary().catch(() => undefined);
    if (previousId && state.stories.some((story) => story.Id === previousId)) {
        await openStory(previousId).catch((error) => say(error.message, true));
    }
    else {
        state.live?.dispose();
        state.live = undefined;
        state.pages = [];
        byId("book").classList.add("closed");
        updateControls();
    }
    return false;
}
form.addEventListener("submit", (event) => {
    event.preventDefault();
    const typed = input.value.trim();
    if (typed && !input.disabled)
        void play(typed);
});
input.addEventListener("keydown", (event) => {
    if (event.key === "Enter" && !event.shiftKey) {
        event.preventDefault();
        form.requestSubmit();
    }
});
tearOutButton.addEventListener("click", async () => {
    const id = state.view?.Header.Id;
    if (!id || !confirm("Tear out the last page? It cannot be put back."))
        return;
    try {
        await api.tearOut(id);
        await refresh(id);
        state.index = latest();
        book.show(spreadAt(state.index));
        updateControls();
    }
    catch (error) {
        say(error.message, true);
    }
});
// New story opens the library at its tales.
byId("new-story").addEventListener("click", () => openPanel("library"));
// ---------- Ribbons and panels ----------
const ribbons = Array.from(document.querySelectorAll("[data-panel]"));
/** Open the wizard: its form is made once (from Core's offer) and kept until its story has begun. */
async function writeOwn() {
    if (!state.wizard) {
        const offer = await api.getCreation().catch((error) => {
            say(error.message, true);
            return undefined;
        });
        if (!offer)
            return;
        state.wizard ??= createWizard(offer, {
            back: () => openPanel("library"),
            begin: async (world) => {
                const busy = ["Wait for the page being written to finish."];
                if (state.writing)
                    return busy;
                const reasons = await api.checkBeginning({ World: world }).catch((error) => [error.message]);
                if (reasons.length)
                    return reasons;
                if (state.writing)
                    return busy;
                // Checked: begin it. The form leaves at once, so it cannot be sent twice (reopening the wizard while the
                // opening is written gives a fresh form); it comes back only if the opening fails, so nothing typed is lost.
                const form = state.wizard;
                state.wizard = undefined;
                void beginStory({ World: world }).then((begun) => {
                    if (!begun && !state.wizard)
                        state.wizard = form;
                });
                return [];
            },
        });
    }
    openPanel("wizard");
}
function renderPanel() {
    if (!state.panel)
        return;
    if (state.panel === "wizard") {
        if (state.wizard && panelBody.firstChild !== state.wizard)
            panelBody.replaceChildren(state.wizard);
        return;
    }
    const content = panelContent(state.panel, state.view, state.stories, state.tales, state.index, {
        goToPage: (number) => {
            closePanel();
            void goTo(number);
        },
        openStory: (id) => {
            // A turn in progress would land its refresh on top of the other story.
            if (state.writing)
                return say("Wait for the page being written to finish.", true);
            void openStory(id).catch((error) => say(error.message, true));
        },
        newStory: (tale) => void beginStory({ Tale: tale }),
        writeOwn: () => void writeOwn(),
    });
    const scroll = panelBody.scrollTop;
    panelBody.replaceChildren(...content);
    panelBody.scrollTop = scroll;
}
function openPanel(name) {
    state.panel = name;
    panel.hidden = false;
    panel.dataset.panel = name;
    panelBody.scrollTop = 0;
    ribbons.forEach((ribbon) => {
        const open = ribbon.dataset.panel === name;
        ribbon.setAttribute("aria-expanded", String(open));
        ribbon.classList.toggle("open", open);
    });
    renderPanel();
    if (name === "library")
        void loadLibrary();
}
function closePanel() {
    state.panel = undefined;
    panel.hidden = true;
    delete panel.dataset.panel;
    ribbons.forEach((ribbon) => {
        ribbon.setAttribute("aria-expanded", "false");
        ribbon.classList.remove("open");
    });
}
ribbons.forEach((ribbon) => ribbon.addEventListener("click", () => {
    const name = ribbon.dataset.panel;
    if (state.panel === name)
        closePanel();
    else
        openPanel(name);
}));
byId("panel-close").addEventListener("click", closePanel);
// ---------- Start ----------
async function start() {
    await loadLibrary();
    const { id, page } = readHash();
    const chosen = state.stories.find((story) => story.Id === id) ?? state.stories[0];
    if (chosen) {
        await openStory(chosen.Id, chosen.Id === id ? page : undefined);
    }
    else {
        byId("book").classList.add("closed");
        updateControls();
        openPanel("library");
    }
}
window.addEventListener("hashchange", () => {
    const { id, page } = readHash();
    if (!id || state.writing)
        return;
    if (id !== state.view?.Header.Id)
        void openStory(id, page).catch((error) => say(error.message, true));
    else if (page !== undefined && page !== state.index)
        void goTo(page);
});
start().catch((error) => say(error.message, true));
