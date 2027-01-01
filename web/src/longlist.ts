// Long lists of the character library (#635): found by words, and drawn a part at a time, so that 1,500 people stay quick.
import { button, el } from "./dom.js";

const part = 24;

const plain = (text: string) => text.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();

/** Those with every typed word in one of their texts; accents and capitals do not count. */
export function found<T>(items: T[], typed: string, texts: (item: T) => (string | undefined)[]): T[] {
  const words = plain(typed).split(/\s+/).filter(Boolean);
  if (!words.length) return items;
  return items.filter((item) => {
    const text = plain(texts(item).join("\n"));
    return words.every((word) => text.includes(word));
  });
}

/** A search field for `found`; `change` comes with each letter. */
export function searchField(label: string, change: () => void) {
  const input = el("input", { type: "search", class: "library-search", "aria-label": label, placeholder: label, autocomplete: "off" });
  input.addEventListener("input", change);
  input.addEventListener("keydown", (event) => {
    if (event.key !== "Enter") return;
    event.preventDefault(); // it may be in a form, which Enter sends or moves on in
    event.stopPropagation();
  });
  return input;
}

/** A list and the button for its next part. `show` draws the first part anew. */
export function partedList<T>(attributes: Record<string, string>, draw: (item: T) => HTMLElement) {
  const list = el("ul", attributes);
  let rest: T[] = [];
  const next = () => {
    const drawn = rest.slice(0, part).map(draw);
    rest = rest.slice(part);
    list.append(...drawn);
    more.hidden = rest.length === 0;
    more.textContent = `Show more (${rest.length} left)`;
    return drawn[0];
  };
  const more = button({ class: "plain-button library-more" }, () => next()?.querySelector<HTMLElement>("button, input, a")?.focus({ preventScroll: true }));
  const show = (items: T[]) => {
    rest = items;
    list.replaceChildren();
    next();
  };
  show([]);
  return { list, more, show };
}
