// "Previously..." (#49): a card laid over the top of the book when a story is reopened, recalling the chapter and the
// last few pages before the one shown (the server writes it from the stored summaries, no model call). Never a page:
// it does not take clicks (only its close button does), and it goes when the reader turns a page, writes, opens a
// story or closes it.
import type { Recap } from "./api.js";
import { el, roman } from "./dom.js";

export class Previously {
  constructor(private readonly card: HTMLElement) {
    card.hidden = true;
  }

  get visible(): boolean {
    return !this.card.hidden;
  }

  /** Show `recap`, replacing any earlier one. */
  show(recap: Recap): void {
    const close = el("button", { class: "previously-close", type: "button", "aria-label": "Put the recap away", text: "×" });
    close.addEventListener("click", () => this.hide());
    this.card.replaceChildren(
      el("h2", { class: "previously-title", text: "Previously…" }),
      close,
      el(
        "p",
        { class: "previously-chapter" },
        el("span", { class: "previously-number", text: `Chapter ${roman(recap.Chapter.Number)}` }),
        " ",
        el("span", { class: "previously-name", text: recap.Chapter.Title }),
      ),
      el(
        "ol",
        { class: "previously-list" },
        ...recap.Pages.map((page) =>
          el(
            "li",
            { class: "previously-item", "data-page": page.Number },
            el("span", { class: "previously-page", text: page.Number === 0 ? "The opening" : `Page ${page.Number}` }),
            " ",
            el("span", { class: "previously-summary", text: page.Summary }),
          ),
        ),
      ),
    );
    this.card.hidden = false;
  }

  hide(): void {
    this.card.hidden = true;
    this.card.replaceChildren();
  }
}
