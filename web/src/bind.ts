// "Bind this book": the whole story as one printable page (GET /api/stories/{id}/book, rendered by the server's
// Bound.fs), opened in a new tab where the browser's print makes the PDF.
import { storyAddress } from "./api.js";
import { el, svg } from "./dom.js";
import { icons } from "./icons.js";

export const bookAddress = (storyId: string) => `${storyAddress(storyId)}/book`;

/** The Journal's "Bind this book" link. */
export function bindLink(storyId: string): HTMLElement {
  return el(
    "p",
    { class: "bind" },
    el(
      "a",
      { class: "bind-link", href: bookAddress(storyId), target: "_blank", rel: "noopener", title: "The whole tale as one printable book, in a new tab" },
      svg(icons.book, "bind-icon"),
      "Bind this book",
    ),
  );
}
