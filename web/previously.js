import { el, roman } from "./dom.js";
export class Previously {
    card;
    constructor(card) {
        this.card = card;
        card.hidden = true;
    }
    get visible() {
        return !this.card.hidden;
    }
    /** Show `recap`, replacing any earlier one. */
    show(recap) {
        const close = el("button", { class: "previously-close", type: "button", "aria-label": "Put the recap away", text: "×" });
        close.addEventListener("click", () => this.hide());
        this.card.replaceChildren(el("h2", { class: "previously-title", text: "Previously…" }), close, el("p", { class: "previously-chapter" }, el("span", { class: "previously-number", text: `Chapter ${roman(recap.Chapter.Number)}` }), " ", el("span", { class: "previously-name", text: recap.Chapter.Title })), el("ol", { class: "previously-list" }, ...recap.Pages.map((page) => el("li", { class: "previously-item", "data-page": page.Number }, el("span", { class: "previously-page", text: page.Number === 0 ? "The opening" : `Page ${page.Number}` }), " ", el("span", { class: "previously-summary", text: page.Summary })))));
        this.card.hidden = false;
    }
    hide() {
        this.card.hidden = true;
        this.card.replaceChildren();
    }
}
