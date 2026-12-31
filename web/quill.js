// The quill's slash commands (#89, part B): a completion popup under the quill (the ARIA combobox pattern, keyboard
// first: arrows move, Tab or Enter accept, Esc closes), the book commands done in the page without a turn, and a
// command checked before its page is turned, so a refused one keeps its words with the reason beside them.
import * as api from "./api.js";
import { el, focusUnlessMoved } from "./dom.js";
import { SuggestedMoves } from "./suggest.js";
import { TableTalk } from "./table.js";
/** `/ask <question>`: a question to the DM (#120), answered beside the book; never a page. */
export const askVerb = { Verb: "ask", Usage: "/ask <question>", Help: "ask the DM a question; no page, no time passes" };
/** The question after `/ask`, or undefined when the words are not an ask. */
export function askOf(typed) {
    const match = /^\/ask(?:\s+([\s\S]*))?$/i.exec(typed.trim());
    return match ? (match[1] ?? "").trim() : undefined;
}
/** What the quill says of words sent while the DM answers a question (#151). */
export const heldNote = "The DM is answering; your words will be sent after.";
/** What the quill says of words sent before the story is open (#268), and of those it then does not send. */
export const earlyNote = "The story is still being opened; your words will be sent after.";
export const unsentNote = "Your words were not sent: check the story, then send them again.";
/** The same of a button's words, which were never in the quill. */
const unsentButton = (typed) => `This was not sent, for the story has moved on: ${typed}`;
/** How to answer the DM's question about a command (#297). */
export const moreOrdersNote = "Add an order for each after a semicolon, as in: /dodge; name: /dodge. Or send it again as it is.";
/** Commands about the book itself: done in the page, no page written. */
export const bookVerbs = [
    { Verb: "tear-out", Help: "tear out the last page" },
    { Verb: "party", Help: "open the Party ribbon" },
    { Verb: "quests", Help: "open the Quests ribbon" },
    { Verb: "places", Help: "open the Places ribbon" },
    { Verb: "journal", Help: "open the Journal ribbon" },
    { Verb: "gallery", Help: "open the Gallery ribbon" },
    { Verb: "bestiary", Help: "open the Bestiary ribbon" },
    { Verb: "bind", Help: "bind the whole tale as a printable book" },
];
const bookVerb = (typed) => {
    const verb = typed.trim().slice(1).toLowerCase();
    return bookVerbs.find((candidate) => candidate.Verb === verb)?.Verb;
};
/** Where a keyword stands alone in `rest` ("old rope to bram" at "to"): the index just after it, or -1. */
function after(rest, keyword) {
    const match = new RegExp(`(^|\\s)${keyword}\\s`, "gi");
    let found = -1;
    for (let hit = match.exec(rest); hit; hit = match.exec(rest))
        found = hit.index + hit[0].length;
    return found;
}
/** A command, or one that begins with the member it is for ("bram: /dodge"): checked before it is sent. */
const isOrder = (typed) => /^([^:/]+:\s*)?\//.test(typed);
/** What only this hero's name brings: "Bram: /surge <target>". */
const powersOf = ({ Name, Verbs }) => Verbs.filter((verb) => verb.Power).map((verb) => ({ label: `${Name}: ${verb.Usage}`, note: verb.Help, text: `${Name}: /${verb.Verb} `, verb: verb.Verb }));
/** The choices for the text typed so far (the caret at its end): verbs, then each argument's choices. `others`: the heroes a
 *  bare command is not for; their powers are offered with the hero's name before the colon ("Bram: /surge"). */
function optionsFor(text, verbs, others) {
    const other = others.find(({ Name }) => text.toLowerCase().startsWith(`${Name.toLowerCase()}: /`));
    if (other) {
        const name = text.slice(0, other.Name.length + 2);
        const command = text.slice(name.length);
        const choices = command.includes(" ") ? optionsFor(command, other.Verbs, []) : powersOf(other).filter((option) => option.verb.startsWith(command.slice(1).toLowerCase()));
        return choices.map((option) => (command.includes(" ") ? { ...option, text: name + option.text } : option));
    }
    if (!text.startsWith("/"))
        return [];
    const space = text.indexOf(" ");
    if (space < 0) {
        const typed = text.slice(1).toLowerCase();
        const story = verbs.map((verb) => ({ label: verb.Usage, note: verb.Help, text: `/${verb.Verb} `, verb: verb.Verb }));
        const asking = [{ label: askVerb.Usage, note: askVerb.Help, text: "/ask ", verb: askVerb.Verb }];
        const book = bookVerbs.map((verb) => ({ label: `/${verb.Verb}`, note: verb.Help, text: `/${verb.Verb}`, verb: verb.Verb }));
        return [...story, ...others.flatMap(powersOf), ...asking, ...book]
            .filter((option) => option.verb.startsWith(typed))
            .map(({ label, note, text: accepted }) => ({ label, note, text: accepted }));
    }
    const verb = verbs.find((candidate) => candidate.Verb === text.slice(1, space).toLowerCase());
    if (!verb)
        return [];
    const restStart = space + 1;
    const rest = text.slice(restStart);
    if (verb.Verb === "say" && rest.includes('"'))
        return []; // the words spoken are the player's own
    // The argument being typed: the one after the last keyword written, else the first.
    const keyed = verb.Arguments.map((argument, index) => ({
        argument,
        index,
        at: argument.Keyword ? after(rest, argument.Keyword) : -1,
    }))
        .filter((candidate) => candidate.at >= 0)
        .sort((left, right) => right.at - left.at)[0];
    const current = keyed ?? { argument: verb.Arguments[0], index: 0, at: 0 };
    if (!current.argument)
        return [];
    const from = restStart + current.at;
    const partial = text.slice(from);
    const typed = partial.trim().toLowerCase();
    const head = text.slice(0, from);
    const chosen = current.argument.Choices.find((choice) => choice.Value.toLowerCase() === typed);
    if (chosen && partial.endsWith(" ")) {
        // This argument is written: offer the keywords of the arguments still to come.
        return verb.Arguments.slice(current.index + 1)
            .filter((argument) => argument.Keyword && after(rest, argument.Keyword) < 0)
            .map((argument) => ({
            label: `${argument.Keyword} <${argument.Name}>`,
            note: argument.Optional ? "optional" : undefined,
            text: `${text}${argument.Keyword} `,
            keyword: true,
        }));
    }
    const ending = verb.Verb === "say" ? ' "' : " ";
    // The name typed whole first, then names that start with it, so Enter on "Tam" is not Old Tam (#341).
    const nearness = (choice) => {
        const value = choice.Value.toLowerCase();
        return value === typed ? 0 : value.startsWith(typed) ? 1 : value.includes(` ${typed}`) ? 2 : 3;
    };
    return current.argument.Choices.filter((choice) => nearness(choice) < 3)
        .sort((left, right) => nearness(left) - nearness(right))
        .map((choice) => ({ label: choice.Value, note: choice.Note, text: `${head}${choice.Value}${ending}` }));
}
export class Quill {
    input;
    hooks;
    verbs = [];
    /** The rest of the party, whose powers are offered by name. */
    others = [];
    options = [];
    active = -1;
    /** Esc closed the popup: it stays closed until the text changes. */
    dismissed = false;
    checking = false;
    /** The stories whose DM is answering a question (#120): it holds the story's pen meanwhile. */
    asking = new Set();
    /** The page has finished opening (#268); until then what is sent is held. */
    opened = false;
    /** Words sent before the page opened, or while the DM answers (#151), to be sent after if the quill still says what it
     *  did (`quill`; undefined for a panel's command, which was never in it). The latest replaces any before. */
    held;
    loading = 0;
    storyShown;
    pagesShown = 0;
    list;
    note;
    /** Suggested moves under the quill when the reader pauses (#43; a reader setting, off by default). */
    moves;
    /** The DM's answers to `/ask`, on a card beside the book (#120). */
    table;
    constructor(form, input, hooks) {
        this.input = input;
        this.hooks = hooks;
        this.list = el("ul", { id: "quill-options", class: "quill-options", role: "listbox", "aria-label": "Commands" });
        this.note = el("p", { id: "quill-note", class: "quill-note", role: "alert" });
        this.list.hidden = true;
        this.note.hidden = true;
        form.querySelector(".quill-row")?.after(this.note);
        form.append(this.list);
        this.moves = new SuggestedMoves(form, input);
        this.table = new TableTalk(hooks.tableCard, hooks.send);
        input.setAttribute("role", "combobox");
        input.setAttribute("aria-autocomplete", "list");
        input.setAttribute("aria-controls", this.list.id);
        input.setAttribute("aria-expanded", "false");
        input.setAttribute("aria-describedby", this.note.id);
        input.addEventListener("input", () => {
            if (this.held?.quill !== undefined)
                this.held = undefined; // words changed after they were sent are not sent for the reader
            this.dismissed = false;
            this.say("");
            this.update();
        });
        input.addEventListener("blur", () => this.close());
        // Capture on the form: the popup takes its keys before the quill's own Enter-to-turn listener sees them.
        form.addEventListener("keydown", (event) => this.key(event), true);
        this.list.addEventListener("mousedown", (event) => {
            event.preventDefault(); // keep the focus in the quill
            const item = event.target.closest("[role=option]");
            if (item)
                this.accept(Number(item.dataset.index));
        });
    }
    /** The story is open with this many pages, or was read again (a page written or torn out, a turn that failed): fetch the
     *  commands' choices again. The DM's question (#224) stays on the card until the number of pages changes. */
    setStory(id, pages = 0) {
        const ticket = ++this.loading;
        this.moves.reset(id);
        if (id !== this.storyShown) {
            this.table.clear();
            if (this.opened && this.held) {
                this.say(this.held.quill === undefined ? unsentButton(this.held.typed) : unsentNote); // meant for the story left
                this.held = undefined;
            }
        }
        else if (pages !== this.pagesShown)
            this.table.turned();
        this.storyShown = id;
        this.pagesShown = pages;
        if (!id) {
            this.verbs = this.others = [];
            return;
        }
        api
            .getCommands(id)
            .then((completions) => {
            if (ticket !== this.loading)
                return;
            const actor = completions.Actors.find((candidate) => candidate.Actor === completions.Default) ?? completions.Actors[0];
            this.verbs = actor?.Verbs ?? [];
            this.others = completions.Actors.filter((candidate) => candidate !== actor);
            if (document.activeElement === this.input)
                this.update();
        })
            .catch(() => {
            if (ticket === this.loading)
                this.verbs = this.others = [];
        });
    }
    /** The page has finished opening. Words sent meanwhile are sent now if `send` says the story they were meant for is
     *  the one open, and they are still the quill's; else they stay in the quill. */
    open(send) {
        this.opened = true;
        const held = this.held;
        this.held = undefined;
        if (!held)
            return;
        this.say("");
        if (send && !this.input.disabled && this.input.value === held.quill)
            void this.submit(held.typed, held.play);
        else
            this.say(unsentNote);
    }
    /** The quill's words are sent: a book command is done here, a command is checked, then `play` turns the page. While
     *  the DM answers a question, words that would need the story's pen (a turn, a command, another question, a tear-out)
     *  are held and sent once the answer is back (#151). */
    async submit(typed, play) {
        this.close();
        this.moves.clear();
        if (!this.opened) {
            this.held = { typed, play, quill: this.input.value };
            this.say(earlyNote);
            return;
        }
        const verb = typed.startsWith("/") ? bookVerb(typed) : undefined;
        if (this.asking.has(this.hooks.storyId() ?? "") && (!verb || verb === "tear-out")) {
            this.held = { typed, play, quill: this.input.value.trim() === typed ? this.input.value : undefined };
            this.say(heldNote);
            return;
        }
        if (!isOrder(typed)) {
            this.say(""); // what was said of words sent before
            return play(typed);
        }
        const question = askOf(typed);
        if (question !== undefined)
            return this.ask(question);
        if (verb) {
            // Before any await: /bind opens a tab, which needs the keypress that sent it.
            const reason = this.hooks.book(verb);
            if (reason)
                this.say(reason);
            else {
                this.input.value = "";
                this.say("");
            }
            return;
        }
        const id = this.hooks.storyId();
        if (!id)
            return;
        const inQuill = this.input.value.trim() === typed;
        if (this.checking)
            return inQuill ? undefined : this.say(unsentButton(typed));
        // Only while it is checked: `play` also waits for the page's picture, when the next words may be sent.
        this.checking = true;
        const reason = await api.checkCommand(id, typed).catch((error) => error.message);
        this.checking = false;
        // Meant for the story left meanwhile, or for a page now being torn out or followed by another.
        if (this.hooks.storyId() !== id || !this.hooks.mayWrite())
            return this.say(inQuill ? unsentNote : unsentButton(typed));
        if (reason) {
            this.say(reason);
            this.input.focus();
        }
        else {
            this.say("");
            await play(typed);
        }
    }
    /** Ask the DM: the answer goes on the card beside the book, the quill is cleared, and no page is turned.
     *  `at`: the place where the reader says that the party is (#589). */
    async ask(question, at) {
        const id = this.hooks.storyId();
        if (!id || this.checking || this.asking.has(id))
            return;
        if (!question) {
            this.say("Ask a question: /ask <question>");
            return;
        }
        this.asking.add(id);
        this.say("");
        this.table.pending(question);
        try {
            const answer = await api.ask(id, question, at);
            // The reader opened another story meanwhile: this answer is not about it (its card was cleared).
            if (this.hooks.storyId() !== id)
                return;
            this.table.show(answer);
            if (answer.Source === "dm")
                this.hooks.answered();
            // The reader may have written something else meanwhile: clear only the question they sent.
            if (askOf(this.input.value) === question || this.input.value.trim() === question)
                this.input.value = "";
        }
        catch (error) {
            if (this.hooks.storyId() !== id)
                return;
            this.table.failed();
            this.say(error.message);
        }
        finally {
            this.asking.delete(id);
            if (this.hooks.storyId() === id) {
                const held = this.held;
                this.held = undefined;
                // The words held meanwhile are sent now, if they are still the quill's (typing drops them: see `input`).
                if (held && !this.input.disabled && (held.quill === undefined || this.input.value === held.quill)) {
                    if (this.note.textContent === heldNote)
                        this.say(""); // a failed answer's reason stays
                    void this.submit(held.typed, held.play);
                }
                else {
                    // The quill rests now; or the words held were this question, sent twice, and it is answered.
                    if (held && held.quill === undefined)
                        this.say(unsentButton(held.typed));
                    else if (held && this.input.value === held.quill)
                        this.say(unsentNote);
                    else if (this.note.textContent === heldNote)
                        this.say("");
                    focusUnlessMoved(this.input); // not from a panel the reader opened meanwhile (#153)
                }
            }
        }
    }
    /** The DM asks before the page is written: the question goes on the card with its answers (#224), and the words stay in
     *  the quill. With no answers to choose (#297) the words are added to there, a command in its own way. */
    dmAsks(typed, question, choices) {
        this.table.asks(typed, question, choices);
        if (choices.length)
            return;
        if (isOrder(typed) && this.input.value.trim() === typed)
            this.say(moreOrdersNote);
        this.input.setSelectionRange(this.input.value.length, this.input.value.length);
    }
    say(text) {
        this.note.textContent = text;
        this.note.hidden = text === "";
    }
    update() {
        const text = this.input.value;
        const atEnd = this.input.selectionStart === text.length;
        this.options = this.dismissed || !atEnd || this.input.disabled ? [] : optionsFor(text, this.verbs, this.others);
        this.active = this.options.length && !this.options[0]?.keyword ? 0 : -1;
        this.render();
    }
    render() {
        const open = this.options.length > 0;
        this.list.hidden = !open;
        this.input.setAttribute("aria-expanded", String(open));
        this.list.replaceChildren(...this.options.map((option, index) => el("li", {
            id: `quill-option-${index}`,
            role: "option",
            class: "quill-option",
            "aria-selected": String(index === this.active),
            "data-index": index,
        }, el("span", { class: "quill-option-label", text: option.label }), option.note ? el("span", { class: "quill-option-note", text: option.note }) : null)));
        if (this.active >= 0) {
            this.input.setAttribute("aria-activedescendant", `quill-option-${this.active}`);
            this.list.children[this.active]?.scrollIntoView({ block: "nearest" });
        }
        else
            this.input.removeAttribute("aria-activedescendant");
    }
    close() {
        this.options = [];
        this.active = -1;
        this.render();
    }
    accept(index) {
        const option = this.options[index];
        if (!option)
            return;
        this.input.value = option.text;
        this.input.setSelectionRange(option.text.length, option.text.length);
        this.say("");
        this.update();
    }
    key(event) {
        if (event.target !== this.input || event.altKey || event.ctrlKey || event.metaKey)
            return;
        const open = this.options.length > 0;
        const consume = () => {
            event.preventDefault();
            event.stopPropagation();
        };
        switch (event.key) {
            case "ArrowDown":
            case "ArrowUp": {
                if (!open) {
                    if (!isOrder(this.input.value))
                        return;
                    this.dismissed = false;
                    this.update();
                    if (!this.options.length)
                        return;
                    consume();
                    return;
                }
                consume();
                const step = event.key === "ArrowDown" ? 1 : -1;
                const count = this.options.length;
                this.active = this.active < 0 ? (step > 0 ? 0 : count - 1) : (this.active + step + count) % count;
                this.render();
                return;
            }
            case "Escape":
                if (!open)
                    return;
                consume();
                this.dismissed = true;
                this.close();
                return;
            case "Tab": {
                if (!open || event.shiftKey)
                    return;
                consume();
                this.accept(this.active < 0 ? 0 : this.active);
                return;
            }
            case "Enter": {
                // Accept only when it changes the words; otherwise Enter sends them as always.
                if (!open || event.shiftKey || this.active < 0)
                    return;
                const option = this.options[this.active];
                if (!option || option.text.trimEnd() === this.input.value.trimEnd())
                    return;
                consume();
                this.accept(this.active);
                return;
            }
            default:
                return;
        }
    }
    /** The trade screen covers the quill (true), or has gone. */
    rest(resting) {
        this.moves.rest(resting);
    }
}
