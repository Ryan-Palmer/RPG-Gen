import { button, el, focusUnlessMoved } from "./dom.js";
/** How many answers the card keeps, newest first. */
export const kept = 3;
/** "an Insight", "a Perception", or "the" with no skill named. */
const skillPhrase = (skill) => (skill ? `${/^[aeiou]/i.test(skill) ? "an" : "a"} ${skill}` : "the");
/** What the reader put to the DM: asked, or said ("We are already at the mill"). */
const put = (question) => el("p", { class: `table-talk-question${question.includes("?") ? "" : " said"}`, text: question });
export class TableTalk {
    card;
    send;
    list = el("ol", { class: "table-talk-list" });
    /** The answers of the pages before, folded. Not told again by a screen reader as they are moved there. */
    earlier = el("ol", { class: "table-talk-list" });
    fold = el("details", { class: "table-talk-earlier", "aria-live": "off", hidden: true }, el("summary", { text: "Earlier answers" }), this.earlier);
    constructor(card, 
    /** Send a command as the reader's own. */
    send) {
        this.card = card;
        this.send = send;
        const close = button({ class: "table-talk-close", "aria-label": "Put the answers away", text: "×" }, () => this.clear());
        card.replaceChildren(el("h2", { class: "table-talk-title", text: "The DM says" }), close, this.list, this.fold);
        card.hidden = true;
    }
    /** The DM is thinking about `question`: a pending line at the top. */
    pending(question) {
        this.list.querySelector(".pending")?.remove();
        this.card.hidden = false; // before its words, so that they are told
        this.list.prepend(el("li", { class: "table-talk-item pending" }, put(question), el("p", { class: "table-talk-answer", text: "…" })));
    }
    /** Put an item on the card, above the others, and drop the oldest past `kept`. */
    add(item) {
        this.list.prepend(item);
        while (this.list.children.length > kept)
            this.list.lastElementChild?.remove();
        this.card.hidden = false;
    }
    /** Show an answer (replacing the pending line). */
    show(answer) {
        this.list.querySelector(".pending")?.remove();
        const check = answer.Check;
        this.add(el("li", { class: "table-talk-item", "data-source": answer.Source }, put(answer.Question), el("p", { class: "table-talk-answer", text: answer.Answer }), check && button({ class: "table-talk-check plain-button", "data-check": check, text: `Make ${skillPhrase(answer.Skill)} check${/ for .+$/.exec(check)?.[0] ?? ""}` }, () => this.send(check))));
    }
    /** The DM asks about the words just sent, with a button for each answer (#224), or none: the answer is written in the
     *  quill (#297). The newest question takes the last
     *  one's place. */
    asks(typed, question, choices) {
        this.answered();
        const buttons = choices.map(({ label, choose }) => button({ class: "table-talk-check plain-button", "aria-describedby": "dm-asks-question", text: label }, choose));
        this.add(el("li", { class: "table-talk-item dm-asks" }, el("p", { class: "table-talk-question", text: typed }), el("p", { id: "dm-asks-question", class: "table-talk-answer", text: question }), buttons.length ? el("div", { class: "table-talk-choices" }, ...buttons) : null));
        // Answered from the keyboard, or by carrying on with Tab; but never taken from a form the reader types in (#341).
        if (buttons[0])
            focusUnlessMoved(buttons[0]);
    }
    /** The page was written (or torn out): the DM's question about it goes. */
    answered() {
        this.list.querySelector(".dm-asks")?.remove();
        this.showCard();
    }
    /** A page was written or torn out: a check offered before it was for a moment that has gone, and the answers are folded away. */
    turned() {
        for (const offer of this.list.querySelectorAll("[data-check]"))
            offer.remove();
        this.answered();
        this.fold.open = false;
        this.earlier.prepend(...this.list.querySelectorAll(".table-talk-item:not(.pending)"));
        while (this.earlier.children.length > kept)
            this.earlier.lastElementChild?.remove();
        this.showCard();
    }
    /** The card is there while it has anything on it. */
    showCard() {
        this.fold.hidden = this.earlier.childElementCount === 0;
        this.card.hidden = this.fold.hidden && this.list.childElementCount === 0;
    }
    /** The question was not answered: drop its pending line. */
    failed() {
        this.list.querySelector(".pending")?.remove();
        this.showCard();
    }
    /** Another story, or the reader put the card away. */
    clear() {
        this.list.replaceChildren();
        this.earlier.replaceChildren();
        this.showCard();
    }
}
