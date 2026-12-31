// Table talk (#120): the DM's answers to `/ask` questions, on a card laid beside the book. Never a page and no time
// passes; the DM's answers are kept in the Journal under the page they were asked on (the server stores them), and the
// card keeps the last few until the story changes or the reader closes it. A
// question only a roll could settle comes with a button that makes the check: it turns a page as usual. Once a page
// is written, the answers of the pages before are folded away.
import type { TableAnswer } from "./api.js";
import { button, el, focusUnlessMoved } from "./dom.js";

/** How many answers the card keeps, newest first. */
export const kept = 3;

/** "an Insight", "a Perception", or "the" with no skill named. */
const skillPhrase = (skill: string | undefined) => (skill ? `${/^[aeiou]/i.test(skill) ? "an" : "a"} ${skill}` : "the");

/** What the reader put to the DM: asked, or said ("We are already at the mill"). */
const put = (question: string) => el("p", { class: `table-talk-question${question.includes("?") ? "" : " said"}`, text: question });

/** An answer the reader can give to the DM's question. */
export type Choice = { label: string; choose: () => void };

export class TableTalk {
  private readonly list = el("ol", { class: "table-talk-list" });
  /** The answers of the pages before, folded. Not told again by a screen reader as they are moved there. */
  private readonly earlier = el("ol", { class: "table-talk-list" });
  private readonly fold = el("details", { class: "table-talk-earlier", "aria-live": "off", hidden: true }, el("summary", { text: "Earlier answers" }), this.earlier);

  constructor(
    private readonly card: HTMLElement,
    /** Send a command as the reader's own. */
    private readonly send: (command: string) => void,
  ) {
    const close = button({ class: "table-talk-close", "aria-label": "Put the answers away", text: "×" }, () => this.clear());
    card.replaceChildren(el("h2", { class: "table-talk-title", text: "The DM says" }), close, this.list, this.fold);
    card.hidden = true;
  }

  /** The DM is thinking about `question`: a pending line at the top. */
  pending(question: string): void {
    this.list.querySelector(".pending")?.remove();
    this.card.hidden = false; // before its words, so that they are told
    this.list.prepend(el("li", { class: "table-talk-item pending" }, put(question), el("p", { class: "table-talk-answer", text: "…" })));
  }

  /** Put an item on the card, above the others, and drop the oldest past `kept`. */
  private add(item: HTMLLIElement): void {
    this.list.prepend(item);
    while (this.list.children.length > kept) this.list.lastElementChild?.remove();
    this.card.hidden = false;
  }

  /** Show an answer (replacing the pending line). */
  show(answer: TableAnswer): void {
    this.list.querySelector(".pending")?.remove();
    const check = answer.Check;
    this.add(
      el(
        "li",
        { class: "table-talk-item", "data-source": answer.Source },
        put(answer.Question),
        el("p", { class: "table-talk-answer", text: answer.Answer }),
        check && button({ class: "table-talk-check plain-button", "data-check": check, text: `Make ${skillPhrase(answer.Skill)} check${/ for .+$/.exec(check)?.[0] ?? ""}` }, () => this.send(check)),
      ),
    );
  }

  /** The DM asks about the words just sent, with a button for each answer (#224), or none: the answer is written in the
   *  quill (#297). The newest question takes the last
   *  one's place. */
  asks(typed: string, question: string, choices: Choice[]): void {
    this.answered();
    const buttons = choices.map(({ label, choose }) =>
      button({ class: "table-talk-check plain-button", "aria-describedby": "dm-asks-question", text: label }, choose),
    );
    this.add(
      el(
        "li",
        { class: "table-talk-item dm-asks" },
        el("p", { class: "table-talk-question", text: typed }),
        el("p", { id: "dm-asks-question", class: "table-talk-answer", text: question }),
        buttons.length ? el("div", { class: "table-talk-choices" }, ...buttons) : null,
      ),
    );
    // Answered from the keyboard, or by carrying on with Tab; but never taken from a form the reader types in (#341).
    if (buttons[0]) focusUnlessMoved(buttons[0]);
  }

  /** The page was written (or torn out): the DM's question about it goes. */
  answered(): void {
    this.list.querySelector(".dm-asks")?.remove();
    this.showCard();
  }

  /** A page was written or torn out: a check offered before it was for a moment that has gone, and the answers are folded away. */
  turned(): void {
    for (const offer of this.list.querySelectorAll("[data-check]")) offer.remove();
    this.answered();
    this.fold.open = false;
    this.earlier.prepend(...this.list.querySelectorAll(".table-talk-item:not(.pending)"));
    while (this.earlier.children.length > kept) this.earlier.lastElementChild?.remove();
    this.showCard();
  }

  /** The card is there while it has anything on it. */
  private showCard(): void {
    this.fold.hidden = this.earlier.childElementCount === 0;
    this.card.hidden = this.fold.hidden && this.list.childElementCount === 0;
  }

  /** The question was not answered: drop its pending line. */
  failed(): void {
    this.list.querySelector(".pending")?.remove();
    this.showCard();
  }

  /** Another story, or the reader put the card away. */
  clear(): void {
    this.list.replaceChildren();
    this.earlier.replaceChildren();
    this.showCard();
  }
}
