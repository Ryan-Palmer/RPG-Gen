// Table talk (#120): the DM's answers to `/ask` questions, on a card laid beside the book. Never a page and no time
// passes; the DM's answers are kept in the Journal under the page they were asked on (the server stores them), and the
// card keeps the last few until the story changes or the reader closes it. A
// question only a roll could settle comes with a button that writes the check into the quill; the reader sends it,
// and it turns a page as usual.
import type { TableAnswer } from "./api.js";
import { el, focusUnlessMoved } from "./dom.js";

/** How many answers the card keeps, newest first. */
export const kept = 3;

/** "an Insight", "a Perception", or "the" with no skill named. */
const skillPhrase = (skill: string | undefined) => (skill ? `${/^[aeiou]/i.test(skill) ? "an" : "a"} ${skill}` : "the");

/** An answer the reader can give to the DM's question. */
export type Choice = { label: string; choose: () => void };

export class TableTalk {
  private readonly list: HTMLOListElement;

  constructor(
    private readonly card: HTMLElement,
    private readonly input: HTMLTextAreaElement,
  ) {
    this.list = el("ol", { class: "table-talk-list" });
    const close = el("button", { class: "table-talk-close", type: "button", "aria-label": "Put the answers away", text: "×" });
    close.addEventListener("click", () => this.clear());
    card.replaceChildren(el("h2", { class: "table-talk-title", text: "The DM says" }), close, this.list);
    card.hidden = true;
  }

  /** The DM is thinking about `question`: a pending line at the top. */
  pending(question: string): void {
    this.list.querySelector(".pending")?.remove();
    this.card.hidden = false; // before its words, so that they are told
    this.list.prepend(el("li", { class: "table-talk-item pending" }, el("p", { class: "table-talk-question", text: question }), el("p", { class: "table-talk-answer", text: "…" })));
  }

  /** Show an answer (replacing the pending line). */
  show(answer: TableAnswer): void {
    this.list.querySelector(".pending")?.remove();
    const offer = answer.Check
      ? el("button", { class: "table-talk-check plain-button", type: "button", "data-check": answer.Check, text: `Make ${skillPhrase(answer.Skill)} check` })
      : null;
    offer?.addEventListener("click", () => {
      // No input event: the command is whole, so the completion popup stays shut and Enter sends it.
      this.input.value = answer.Check ?? "";
      this.input.focus();
      this.input.setSelectionRange(this.input.value.length, this.input.value.length);
    });
    const item = el(
      "li",
      { class: "table-talk-item", "data-source": answer.Source },
      el("p", { class: "table-talk-question", text: answer.Question }),
      el("p", { class: "table-talk-answer", text: answer.Answer }),
      offer,
    );
    this.list.prepend(item);
    while (this.list.children.length > kept) this.list.lastElementChild?.remove();
    this.card.hidden = false;
  }

  /** The DM asks about the words just sent, with a button for each answer (#224), or none: the answer is written in the
   *  quill (#297). The newest question takes the last
   *  one's place. */
  asks(typed: string, question: string, choices: Choice[]): void {
    this.answered();
    const buttons = choices.map(({ label, choose }) => {
      const button = el("button", { class: "table-talk-check plain-button", type: "button", "aria-describedby": "dm-asks-question", text: label });
      button.addEventListener("click", choose);
      return button;
    });
    this.list.prepend(
      el(
        "li",
        { class: "table-talk-item dm-asks" },
        el("p", { class: "table-talk-question", text: typed }),
        el("p", { id: "dm-asks-question", class: "table-talk-answer", text: question }),
        buttons.length ? el("div", { class: "table-talk-choices" }, ...buttons) : null,
      ),
    );
    while (this.list.children.length > kept) this.list.lastElementChild?.remove();
    this.card.hidden = false;
    // Answered from the keyboard, or by carrying on with Tab; but never taken from a form the reader types in (#341).
    if (buttons[0]) focusUnlessMoved(buttons[0]);
  }

  /** The page was written (or torn out): the DM's question about it goes. */
  answered(): void {
    this.list.querySelector(".dm-asks")?.remove();
    this.card.hidden = this.list.childElementCount === 0;
  }

  /** The question was not answered: drop its pending line. */
  failed(): void {
    this.list.querySelector(".pending")?.remove();
    this.card.hidden = this.list.childElementCount === 0;
  }

  /** Another story, or the reader put the card away. */
  clear(): void {
    this.list.replaceChildren();
    this.card.hidden = true;
  }
}
