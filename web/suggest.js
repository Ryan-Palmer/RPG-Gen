// Suggested moves under the quill (#43): when the reader pauses on the latest page with the quill empty, three short
// moves (one bold, one careful, one strange) appear as chips; a chip fills the quill, and the reader still sends it.
// Off unless the reader turns it on in the settings. One request per page shown at most, none while a turn is
// written (the quill is disabled then), and a request in flight is aborted the moment the quill is disabled.
import * as api from "./api.js";
import { el } from "./dom.js";
import { changedEvent } from "./settings.js";
/** How long the quill must stay empty and untouched before moves are asked for. */
export const hesitation = 6000;
const kinds = [
    ["Bold", "bold"],
    ["Careful", "careful"],
    ["Strange", "strange"],
];
const turnedOn = () => document.documentElement.dataset.suggest === "on";
export class SuggestedMoves {
    input;
    row;
    storyId;
    /** Moves were asked for (or shown) for the page shown now: no second request until the next page. */
    asked = false;
    timer;
    request;
    resting = false;
    constructor(form, input) {
        this.input = input;
        this.row = el("div", { id: "quill-suggestions", class: "quill-suggestions", role: "group", "aria-label": "Suggested moves" });
        this.row.hidden = true;
        form.querySelector(".quill-row")?.after(this.row);
        input.addEventListener("input", () => this.wait());
        this.row.addEventListener("click", (event) => {
            const chip = event.target.closest("button[data-move]");
            if (chip)
                this.fill(chip.dataset.move ?? "");
        });
        // A disabled quill (a turn being written, an older page shown) stops any request and hides the chips.
        new MutationObserver(() => {
            if (this.input.disabled) {
                this.stop();
                this.row.hidden = true;
            }
            else {
                this.row.hidden = this.row.childElementCount === 0;
                this.wait();
            }
        }).observe(input, { attributes: true, attributeFilter: ["disabled"] });
        document.addEventListener(changedEvent, () => {
            if (turnedOn())
                this.wait();
            else
                this.clear();
        });
    }
    /** A page was shown (or a story opened, or a page torn out): forget the last page's moves and wait afresh. */
    reset(storyId) {
        this.storyId = storyId;
        this.asked = false;
        this.clear();
        this.wait();
    }
    /** The reader sends the quill's words: no moves for this page any more. */
    clear() {
        this.stop();
        this.row.replaceChildren();
        this.row.hidden = true;
    }
    /** The trade screen covers the quill, or has gone: nothing is asked meanwhile, and the card is free for the trader's portrait. */
    rest(resting) {
        this.resting = resting;
        if (resting)
            this.stop();
        else
            this.wait();
    }
    stop() {
        window.clearTimeout(this.timer);
        this.timer = undefined;
        this.request?.abort();
        this.request = undefined;
    }
    /** (Re)start the pause: moves are asked for only if the quill stays empty and free for `hesitation`. */
    wait() {
        window.clearTimeout(this.timer);
        this.timer = undefined;
        if (!this.ready())
            return;
        this.timer = window.setTimeout(() => void this.ask(), hesitation);
    }
    ready() {
        return turnedOn() && !this.asked && this.storyId !== undefined && !this.input.disabled && !this.resting && this.input.value.trim() === "";
    }
    async ask() {
        this.timer = undefined;
        const storyId = this.storyId;
        if (!this.ready() || !storyId)
            return;
        this.asked = true;
        const request = new AbortController();
        this.request = request;
        try {
            const moves = await api.getSuggestions(storyId, request.signal);
            if (request.signal.aborted || this.storyId !== storyId || this.input.disabled)
                return;
            this.show(moves);
        }
        catch {
            // No moves (the model is busy or down, or the request was aborted): no chips, and nothing said. Aborted by a
            // disabled quill (an older page shown) before any answer: the page may ask again once the quill is free.
            if (request.signal.aborted && this.storyId === storyId)
                this.asked = false;
        }
        finally {
            if (this.request === request)
                this.request = undefined;
        }
    }
    show(moves) {
        this.row.replaceChildren(...kinds
            .filter(([key]) => moves[key].trim() !== "")
            .map(([key, kind]) => el("button", { type: "button", class: `suggestion-chip ${kind}`, "data-kind": kind, "data-move": moves[key] }, el("span", { class: "suggestion-kind", text: kind }), el("span", { class: "suggestion-text", text: moves[key] }))));
        this.row.hidden = this.row.childElementCount === 0;
    }
    /** A chip replaces the quill's words; the reader still sends them. */
    fill(move) {
        if (this.input.disabled || move === "")
            return;
        this.input.value = move;
        this.input.focus();
        this.input.setSelectionRange(move.length, move.length);
        this.input.dispatchEvent(new Event("input", { bubbles: true }));
    }
}
