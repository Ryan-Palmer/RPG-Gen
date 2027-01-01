// What a thing in a pack is (#648): a card beside it while the pointer is on it, it has the focus, or it was tapped.
import type { ItemView } from "./api.js";
import { button, el, svg } from "./dom.js";
import { itemIcon } from "./icons.js";

const kinds: Record<string, string> = { weapon: "Weapon", armor: "Armour", shield: "Shield", gear: "Gear", treasure: "Treasure" };

/** A thing's painted picture (#649), or its drawn sign where there is none. */
export const itemPicture = (item: Pick<ItemView, "Name" | "Category" | "Picture">, className?: string): Element =>
  item.Picture === undefined
    ? svg(itemIcon(item), className)
    : el("img", { class: `item-picture${className ? ` ${className}` : ""}`, src: `items/${item.Picture}.webp`, alt: "", loading: "lazy", draggable: "false" });

let shown: HTMLElement | undefined;
/** The thing it tells of. */
let told: HTMLElement | undefined;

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

function show(at: HTMLElement, item: ItemView, value: string | undefined): void {
  hideItemCard();
  const card = el(
    "div",
    { class: "item-about", popover: "manual", id: "item-about", role: "tooltip" },
    itemPicture(item, "item-about-icon"),
    el("p", { class: "item-about-name", text: item.Quantity > 1 ? `${item.Name} ×${item.Quantity}` : item.Name }),
    el("p", { class: "item-about-kind", text: `${kinds[item.Category] ?? "Gear"}${item.Inside ? `, in the ${item.Inside}` : ""}` }),
    item.About && el("p", { text: item.About }),
    value && el("p", { text: `Worth ${value}` }),
    item.Facts.length > 0 && el("ul", { class: "item-about-facts" }, ...item.Facts.map((fact) => el("li", { text: fact }))),
    item.Holds.length > 0 && el("p", { class: "item-about-holds-title", text: "Holds" }),
    item.Holds.length > 0 && el("ul", { class: "item-about-holds" }, ...item.Holds.map((thing) => el("li", { text: thing }))),
  );
  at.after(card); // drawn away with the thing it tells of
  card.showPopover();
  shown = card;
  told = at;
  place(at, card);
}

/** A thing's button, with the card that tells of it. `value`: what a treasure is worth. */
export function itemButton(item: ItemView, className: string, value: string | undefined, ...children: (HTMLElement | null)[]): HTMLElement {
  const open = () => show(made, item, value);
  const made = button({ class: className, "data-category": item.Category, "aria-describedby": "item-about" }, open, ...children);
  // A page that scrolls moves things under a mouse that rests: that neither closes nor covers the card of the thing the
  // keyboard is on.
  made.addEventListener("pointerenter", (event) => event.pointerType === "mouse" && !told?.matches(":focus-visible") && open());
  made.addEventListener("pointerleave", (event) => event.pointerType === "mouse" && told === made && document.activeElement !== made && hideItemCard());
  made.addEventListener("focus", () => made.matches(":focus-visible") && open());
  made.addEventListener("blur", () => told === made && hideItemCard());
  return made;
}
