// The open book: two pages and the leaf that turns between spreads (CSS 3D).
//
// Turning forward, the new right page is laid down under the old one, and a leaf carrying the old right page on
// its front and the new left page on its back swings over the spine. Turning back is the mirror image. The book's
// data-state is "opening" until the page is ready, then "turning" while a leaf is in the air and "still" otherwise
// (tests wait on it).
import { el, reducedMotion } from "./dom.js";
const turnMilliseconds = 900;
export class Book {
    root;
    spread;
    left;
    right;
    turning;
    /** Lands the leaf in the air at once (a spread shown meanwhile replaces where it was going). */
    landNow;
    /** Counts the spreads shown without a turn: a turn queued behind a leaf is dropped if one was shown meanwhile. */
    shown = 0;
    constructor(root, spread, left, right) {
        this.root = root;
        this.spread = spread;
        this.left = left;
        this.right = right;
    }
    /** The page is ready: its script has run and the story it opens on is laid down (or it has none). */
    ready() {
        this.root.dataset.state = "still";
    }
    get isTurning() {
        return this.turning !== undefined;
    }
    /** When the leaf in the air has landed; at once if there is none. */
    get landed() {
        return this.turning ?? Promise.resolve();
    }
    /** Lay down a spread with no animation (landing any leaf in the air first, and dropping any turn queued behind it). */
    show(spread) {
        this.shown++;
        this.landNow?.();
        this.left.replaceChildren(spread.left());
        this.right.replaceChildren(spread.right());
    }
    /** Replace only the right page (a finished page replacing its live draft, same spread). */
    showRight(content) {
        this.right.replaceChildren(content);
    }
    /** Turn to a spread. Resolves when the leaf has landed. A turn asked for while a leaf is in the air waits for it
     *  to land, then turns (unless a spread was shown meanwhile). */
    turn(direction, spread) {
        if (this.turning) {
            const shown = this.shown;
            return this.turning.then(() => (this.shown === shown ? this.turn(direction, spread) : undefined));
        }
        // No leaf with reduced motion, when the pages are stacked on a narrow screen (see book.css), or in a hidden
        // tab (animations do not run there, so the leaf would hang until the fallback timer).
        const stacked = window.matchMedia("(max-width: 800px), (max-aspect-ratio: 1/1)").matches;
        if (document.hidden || reducedMotion() || stacked) {
            this.show(spread);
            // The reader was at the foot of the last page: go to the top of this one (its words, while it is being written).
            if (stacked)
                (this.right.querySelector(".live") ? this.right : this.spread).scrollIntoView();
            this.root.classList.remove("fade-in");
            void this.root.offsetWidth; // restart the (short, non-moving) fade
            this.root.classList.add("fade-in");
            return Promise.resolve();
        }
        const forward = direction === "forward";
        const under = forward ? this.right : this.left;
        const old = under.firstElementChild?.cloneNode(true);
        under.replaceChildren(forward ? spread.right() : spread.left());
        const front = el("div", { class: `face front page ${forward ? "right" : "left"}` }, old);
        const back = el("div", { class: `face back page ${forward ? "left" : "right"}` }, forward ? spread.left() : spread.right());
        const leaf = el("div", { class: `leaf ${direction}`, "aria-hidden": "true" }, front, back, el("div", { class: "leaf-shade" }));
        this.spread.appendChild(leaf);
        this.root.dataset.state = "turning";
        this.turning = new Promise((resolve) => {
            let finished = false;
            const land = () => {
                if (finished)
                    return;
                finished = true;
                (forward ? this.left : this.right).replaceChildren(forward ? spread.left() : spread.right());
                leaf.remove();
                this.turning = undefined;
                this.landNow = undefined;
                this.root.dataset.state = "still";
                resolve();
            };
            leaf.addEventListener("animationend", (event) => {
                if (event.target === leaf)
                    land();
            });
            window.setTimeout(land, turnMilliseconds + 400); // in case animationend never fires (hidden tab)
            this.landNow = land;
        });
        return this.turning;
    }
}
