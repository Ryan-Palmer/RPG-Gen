// Small DOM helpers: build elements without innerHTML for text (narration is model output, never markup).
export function el(tag, attributes = {}, ...children) {
    const element = document.createElement(tag);
    for (const [name, value] of Object.entries(attributes)) {
        if (value === undefined || value === false)
            continue;
        if (name === "class")
            element.className = String(value);
        else if (name === "text")
            element.textContent = String(value);
        else
            element.setAttribute(name, value === true ? "" : String(value));
    }
    append(element, children);
    return element;
}
/** A button that does `act` when pressed. */
export function button(attributes, act, ...children) {
    const made = el("button", { type: "button", ...attributes }, ...children);
    made.addEventListener("click", act);
    return made;
}
export function append(parent, children) {
    for (const child of children) {
        if (child === null || child === undefined || child === false)
            continue;
        parent.appendChild(typeof child === "string" ? document.createTextNode(child) : child);
    }
}
/** An element from trusted, hand-written SVG markup (icons and ornaments in this codebase only). */
export function svg(markup, className) {
    const template = document.createElement("template");
    template.innerHTML = markup.trim();
    const element = template.content.firstElementChild;
    if (className)
        element.classList.add(...className.split(" "));
    element.setAttribute("aria-hidden", "true");
    element.setAttribute("focusable", "false");
    return element;
}
export const byId = (id) => {
    const element = document.getElementById(id);
    if (!element)
        throw new Error(`#${id} is missing from the page`);
    return element;
};
/** I, II, III ... for plate numbers. */
export function roman(value) {
    if (value <= 0)
        return "";
    const table = [
        [1000, "M"], [900, "CM"], [500, "D"], [400, "CD"], [100, "C"], [90, "XC"],
        [50, "L"], [40, "XL"], [10, "X"], [9, "IX"], [5, "V"], [4, "IV"], [1, "I"],
    ];
    let rest = value;
    let text = "";
    for (const [size, letters] of table) {
        while (rest >= size) {
            text += letters;
            rest -= size;
        }
    }
    return text;
}
export const signed = (value) => (value >= 0 ? `+${value}` : `−${-value}`);
/** A sum of coin in words: gold is the only coin. */
export function coin(gold) {
    return gold ? `${gold} gold` : "no gold";
}
/** The OS setting, or the reader's own switch (settings.ts sets data-motion on <html>). */
export const reducedMotion = () => document.documentElement.dataset.motion === "reduce" || window.matchMedia("(prefers-reduced-motion: reduce)").matches;
/** Give `field` the focus back, unless the reader has moved it somewhere else meanwhile (a panel, a button). The page
 *  is not scrolled to it: on a phone the quill is below the page being read. */
export function focusUnlessMoved(field) {
    const focused = document.activeElement;
    // On something that has just been put away: nowhere, though the browser does not say so yet.
    if (!focused || focused === document.body || focused === field || focused.checkVisibility?.() === false)
        field.focus({ preventScroll: true });
}
/** Redraw `root`, and give the focus back to the control that had it, if it was drawn anew: the one of the same kind, name
 *  and page, person or story. One that is gone or greyed out hands it to `fallback`. */
export function keepFocus(root, redraw, fallback) {
    const held = document.activeElement;
    if (!(held instanceof HTMLElement) || held === root || !root.contains(held))
        return redraw();
    const mark = (one) => {
        const about = one.closest("[data-id], [data-number], [data-page], [data-story], [data-ability]");
        const value = one instanceof HTMLInputElement ? one.value : "";
        return [one.tagName, one.className, one.getAttribute("name"), one.getAttribute("aria-label"), value, JSON.stringify(about?.dataset ?? {})].join("|");
    };
    const alike = (wanted) => Array.from(root.querySelectorAll(held.tagName)).filter((one) => mark(one) === wanted);
    const wanted = mark(held);
    const place = alike(wanted).indexOf(held);
    redraw();
    if (held.isConnected)
        return;
    alike(wanted)[place]?.focus({ preventScroll: true });
    if (!root.contains(document.activeElement))
        fallback?.focus({ preventScroll: true });
}
/** Paragraphs from narration text (blank lines separate them). */
export const paragraphs = (text) => text
    .split(/\n\s*\n/)
    .map((paragraph) => paragraph.trim())
    .filter((paragraph) => paragraph !== "");
/** The player's straight quotation marks as a book prints them: opening before a word, closing after it. */
export const curled = (words) => words.replace(/(^|[\s(\[:'‘—–-])"/g, "$1“").replace(/"/g, "”");
/** Whether the player's line has somebody's speech in it, and so quotation marks of its own (6" is a length). */
export const hasSpeech = (words) => /(?<!\d)["“”]/.test(words);
