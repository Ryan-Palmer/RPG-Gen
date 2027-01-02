// What a thing in a pack is (#648): a card beside it while the pointer is on it, it has the focus, or it was tapped.
import type { ItemView } from "./api.js";
import { button, el, svg } from "./dom.js";
import { itemIcon } from "./icons.js";
import { hasOwn, ownPicture, paintAgain } from "./keepsakes.js";

const kinds: Record<string, string> = { weapon: "Weapon", armor: "Armour", shield: "Shield", gear: "Gear", treasure: "Treasure" };

/** Something that can be done with a thing (#652). `sure`: what its button asks before it does it. */
export interface Act {
  text: string;
  sure?: string;
  /** Done to as many of a stack as the reader says (#677). */
  counted?: boolean;
  run: (count?: number) => void;
}

/** What can be done with a thing, or why nothing can be done now. */
export type Acts = Act[] | string;

function actButton(act: Act, count?: () => number): HTMLElement {
  const go = () => {
    hideItemCard();
    act.run(act.counted ? count?.() : undefined);
  };
  const made = button({ class: "plain-button quiet", text: act.text }, () => {
    if (!act.sure || made.textContent === act.sure) return go();
    made.textContent = act.sure;
  });
  return made;
}

/** How many of a stack (#677): one to begin with. */
function howMany(most: number): { row: HTMLElement; count: () => number } {
  let count = 1;
  const shownCount = el("output", { class: "item-about-number", "aria-live": "polite", text: "1" });
  const set = (wanted: number) => {
    count = Math.max(1, Math.min(most, wanted));
    shownCount.textContent = String(count);
  };
  const step = (text: string, label: string, to: () => number) =>
    button({ class: "plain-button quiet", text, "aria-label": label }, () => set(to()));
  const row = el(
    "div",
    { class: "item-about-acts item-about-count", role: "group", "aria-label": "How many" },
    el("span", { text: "How many?" }),
    step("\u2212", "One fewer", () => count - 1),
    shownCount,
    step("+", "One more", () => count + 1),
    step("All", `All ${most}`, () => most),
  );
  return { row, count: () => count };
}

function actRow(acts: Acts, quantity: number): HTMLElement | false {
  if (typeof acts === "string") return el("p", { class: "item-about-again", text: acts });
  if (acts.length === 0) return false;
  const many = quantity > 1 && acts.some((act) => act.counted) ? howMany(quantity) : undefined;
  const row = el("div", { class: "item-about-acts" }, ...acts.map((act) => actButton(act, many?.count)));
  return many ? el("div", {}, many.row, row) : row;
}

/** A thing's painted picture (#649): its own, or that of its kind, or its drawn sign where there is none. */
export function itemPicture(item: Pick<ItemView, "Name" | "Category" | "Picture">, id: string, className?: string): Element {
  const source = ownPicture(id) ?? (item.Picture && `items/${item.Picture}.webp`);
  return source
    ? el("img", { class: `item-picture${className ? ` ${className}` : ""}`, src: source, alt: "", loading: "lazy", draggable: "false" })
    : svg(itemIcon(item), className);
}

/** For a thing with a picture of its own, once its card was asked for by a press: paint it again. */
function againButton(item: ItemView): HTMLElement | undefined {
  const own = hasOwn(item.Id);
  if (!own) return undefined;
  const coming = "Its picture is being painted";
  if (own.ToCome) return el("p", { class: "item-about-again", text: coming });
  const made = button({ class: "plain-button quiet item-about-again", text: "Paint it again" }, () => {
    made.replaceWith(el("p", { class: "item-about-again", text: coming }));
    void paintAgain(item.Id).then(
      () => document.dispatchEvent(new Event("thing-painting")),
      () => undefined,
    );
  });
  return made;
}

let shown: HTMLElement | undefined;
/** The thing it tells of. */
let told: HTMLElement | undefined;
/** A press keeps the card until the reader presses elsewhere, whatever the pointer crosses on its way to the card. */
let pressedOpen = false;
const isKept = () => pressedOpen && shown?.isConnected === true;

export function hideItemCard(): void {
  shown?.remove();
  shown = undefined;
  told = undefined;
}

/** Under the thing, or over it where there is no room; never out of the window. */
function place(at: HTMLElement, card: HTMLElement): void {
  const [thing, size] = [at.getBoundingClientRect(), card.getBoundingClientRect()];
  const below = thing.bottom + 8;
  const top = below + size.height <= innerHeight - 8 ? below : thing.top - size.height - 8;
  card.style.top = `${Math.max(8, Math.min(top, innerHeight - size.height - 8))}px`;
  card.style.left = `${Math.max(8, Math.min(thing.left + thing.width / 2 - size.width / 2, innerWidth - size.width - 8))}px`;
}

// A tap elsewhere puts the card away, and so does a thing that scrolls out of the window. Otherwise the card goes with the
// thing: the focus itself scrolls a thing at the edge into view.
document.addEventListener("pointerdown", (event) => {
  if (!(event.target instanceof Element && event.target.closest(".item, .item-about"))) hideItemCard();
});
document.addEventListener(
  "scroll",
  (event) => {
    if (!shown || !told || event.target === shown) return;
    const { top, bottom } = told.getBoundingClientRect();
    if (bottom < 0 || top > innerHeight) hideItemCard();
    else place(told, shown);
  },
  true,
);

function show(at: HTMLElement, item: ItemView, value: string | undefined, acts: Acts, pressed: boolean): void {
  hideItemCard();
  const card = el(
    "div",
    { class: pressed ? "item-about kept" : "item-about", popover: "manual", id: "item-about", role: pressed ? "group" : "tooltip", "aria-label": pressed ? item.Name : undefined },
    itemPicture(item, item.Id, "item-about-icon"),
    el("p", { class: "item-about-name", text: item.Quantity > 1 ? `${item.Name} ×${item.Quantity}` : item.Name }),
    el("p", { class: "item-about-kind", text: `${kinds[item.Category] ?? "Gear"}${item.Inside ? `, in the ${item.Inside}` : ""}` }),
    item.About && el("p", { text: item.About }),
    value && el("p", { text: `Worth ${value}` }),
    item.Facts.length > 0 && el("ul", { class: "item-about-facts" }, ...item.Facts.map((fact) => el("li", { text: fact }))),
    item.Holds.length > 0 && el("p", { class: "item-about-holds-title", text: "Holds" }),
    item.Holds.length > 0 && el("ul", { class: "item-about-holds" }, ...item.Holds.map((thing) => el("li", { text: thing }))),
    pressed && actRow(acts, item.Quantity),
    pressed ? againButton(item) : (acts.length > 0 || hasOwn(item.Id)) && el("p", { class: "item-about-again", text: "Click for what you can do with it" }),
  );
  card.addEventListener("mousedown", (event) => event.preventDefault()); // the thing keeps the focus, and so its card
  at.after(card); // drawn away with the thing it tells of
  card.showPopover();
  shown = card;
  told = at;
  pressedOpen = pressed;
  place(at, card);
}

/** A thing's button, with the card that tells of it. `value`: what a treasure is worth. A press or a right click keeps the
 *  card, with what can be done with the thing. */
export function itemButton(item: ItemView, className: string, value: string | undefined, acts: Acts, ...children: (HTMLElement | null)[]): HTMLElement {
  const open = (pressed: boolean) => show(made, item, value, acts, pressed);
  const made = button({ class: className, "data-category": item.Category, "aria-describedby": "item-about" }, () => open(true), ...children);
  made.addEventListener("contextmenu", (event) => {
    event.preventDefault();
    open(true);
  });
  // A page that scrolls moves things under a mouse that rests: that neither closes nor covers the card of the thing the
  // keyboard is on.
  made.addEventListener("pointerenter", (event) => event.pointerType === "mouse" && !isKept() && told !== made && !told?.matches(":focus-visible") && open(false));
  made.addEventListener("pointerleave", (event) => event.pointerType === "mouse" && !isKept() && told === made && document.activeElement !== made && hideItemCard());
  made.addEventListener("focus", () => made.matches(":focus-visible") && told !== made && open(false));
  // The keyboard may go on into the card, to its button.
  made.addEventListener("blur", ({ relatedTarget }) => told === made && !(relatedTarget instanceof Node && shown?.contains(relatedTarget)) && hideItemCard());
  return made;
}
