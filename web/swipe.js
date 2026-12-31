"use strict";
// Swipe to turn the page on touch screens (#51). A mostly-horizontal drag clicks the existing Previous / Next
// buttons, so every rule about when turning is allowed (writing, a leaf in the air, the ends of the story) stays
// in main.ts. Vertical drags are left alone: on a narrow screen they scroll the page.
const minimumDistance = 60;
const maximumDuration = 800;
let start;
const book = document.getElementById("book");
function endsInside(target) {
    // Do not hijack a swipe inside the text box, a panel or the settings.
    return target instanceof Element && target.closest("#panel, #settings, textarea, input") !== null;
}
if (book) {
    book.addEventListener("touchstart", (event) => {
        const touch = event.touches[0];
        // On a page drawn larger with two fingers, one finger moves about it.
        const larger = (window.visualViewport?.scale ?? 1) > 1.05;
        start = event.touches.length === 1 && touch && !larger && !endsInside(event.target) ? { x: touch.clientX, y: touch.clientY, time: Date.now() } : undefined;
    }, { passive: true });
    book.addEventListener("touchend", (event) => {
        const touch = event.changedTouches[0];
        const from = start;
        start = undefined;
        if (!from || !touch || Date.now() - from.time > maximumDuration)
            return;
        const across = touch.clientX - from.x;
        const down = touch.clientY - from.y;
        if (Math.abs(across) < minimumDistance || Math.abs(across) < 1.5 * Math.abs(down))
            return;
        document.getElementById(across < 0 ? "next" : "previous")?.click();
    }, { passive: true });
    book.addEventListener("touchcancel", () => (start = undefined), { passive: true });
}
