// Push-to-talk (#45): hold F2, or the Speak button, and say what the party does. The words are written into the quill
// for the reader to read and send; nothing here ever sends them. F2 types nothing, so it works while the reader is in
// the quill and takes no letter from them. The recording is made into a 16 kHz WAV in the page, posted to the server
// and forgotten. Loaded by its own script tag so main.ts stays untouched.
//
// The state is on #dictate for tests and styles: data-state (idle, asking, recording or hearing).
import { byId, el, focusUnlessMoved } from "./dom.js";
import { listeningEvent } from "./voice.js";
const talkKey = "F2";
/** A press shorter than this is a slip, not speech. */
const shortestMs = 400;
/** The recording stops by itself here (the server takes no more). */
const longestMs = 30_000;
const rate = 16_000;
const form = byId("turn");
const input = byId("input");
const button = el("button", {
    id: "dictate",
    type: "button",
    class: "plain-button dictate",
    title: `Hold to speak, or click to start and again to stop (or hold ${talkKey}); your words are written here for you to send`,
});
byId("go").after(button);
// The page's one status line (#64): dictation speaks there too, and clears only what it said itself.
const status = byId("status");
let said = "";
let state = "idle";
/** Bumped by every press and cancel: whatever an earlier press is still waiting for is dropped. */
let ticket = 0;
/** The key or button is down. */
let held = false;
/** Started by a click: it records until the next one. */
let clicked = false;
let recording;
let asked;
/** The story and page (the address) the words are for. */
let spokenFor = "";
const labels = { idle: "Speak", asking: "Speak", recording: "Listening…", hearing: "Writing…" };
function set(next) {
    state = next;
    button.dataset.state = next;
    button.textContent = labels[next];
    button.setAttribute("aria-pressed", String(next === "recording"));
    document.dispatchEvent(new CustomEvent(listeningEvent, { detail: next === "recording" }));
}
function say(text) {
    if (text)
        status.classList.remove("error");
    if (text || status.textContent === said)
        status.textContent = text;
    said = text;
}
const holdHint = `Hold ${talkKey}, or the Speak button, while you speak.`;
/** Why the microphone could not be opened, in the reader's words. */
function refusal(error) {
    const name = error instanceof DOMException ? error.name : "";
    if (name === "NotAllowedError" || name === "SecurityError")
        return "The book may not use your microphone. Allow it for this page in the browser, then try again.";
    if (name === "NotFoundError")
        return "No microphone was found.";
    return "The microphone could not be opened.";
}
function release(stream) {
    stream.getTracks().forEach((track) => track.stop());
}
async function press() {
    if (state !== "idle")
        return;
    if (input.disabled)
        return say("The quill is resting: speak when it is ready for you.");
    if (!navigator.mediaDevices?.getUserMedia || typeof MediaRecorder === "undefined")
        return say("This browser cannot record here.");
    const mine = ++ticket;
    held = true;
    clicked = false;
    spokenFor = location.hash;
    set("asking");
    say("");
    let stream;
    try {
        stream = await navigator.mediaDevices.getUserMedia({ audio: true });
    }
    catch (error) {
        if (mine !== ticket)
            return;
        set("idle");
        return say(refusal(error));
    }
    if (mine !== ticket)
        return release(stream);
    // Let go while the browser was still asking (the first time): nothing was recorded.
    if (!held) {
        release(stream);
        set("idle");
        return say(`The microphone is ready. ${holdHint}`);
    }
    const chunks = [];
    let recorder;
    try {
        recorder = new MediaRecorder(stream);
        recorder.addEventListener("dataavailable", (event) => chunks.push(event.data));
        recorder.addEventListener("error", () => lost(stream));
        recorder.start();
    }
    catch (error) {
        release(stream);
        set("idle");
        return say(refusal(error));
    }
    // The microphone was unplugged, or the browser took it back.
    stream.getTracks().forEach((track) => track.addEventListener("ended", () => lost(stream)));
    recording = { stream, recorder, chunks, began: performance.now(), timer: window.setTimeout(letGo, longestMs) };
    set("recording");
    tellHow();
}
/** While it records: how the reader says that they have finished. */
const tellHow = () => state === "recording" && say(clicked ? "Speak now; click again when you have finished." : "Speak now; let go when you have finished.");
const lostNote = "The microphone stopped; try again.";
/** The recording of `stream` failed under us: close it and say so. */
function lost(stream) {
    if (recording?.stream !== stream)
        return;
    cancel();
    say(lostNote);
}
/** The key or button came up (or the window lost the reader): hear what was said. */
function letGo() {
    held = false;
    const take = recording;
    if (state !== "recording" || !take)
        return;
    // A recorder that stopped by itself raises no second stop event: waiting for one would hang.
    if (take.recorder.state === "inactive")
        return lost(take.stream);
    recording = undefined;
    window.clearTimeout(take.timer);
    const mine = ticket;
    const long = performance.now() - take.began;
    take.recorder.addEventListener("stop", () => {
        release(take.stream);
        if (mine === ticket && long >= shortestMs)
            void hear(new Blob(take.chunks, { type: take.recorder.mimeType }), mine);
    });
    take.recorder.stop();
    if (long < shortestMs) {
        set("idle");
        say(holdHint);
    }
    else {
        set("hearing");
        say("Writing down your words…");
    }
}
/** Drop whatever is being recorded or heard. */
function cancel() {
    if (state === "idle")
        return;
    ticket++;
    held = false;
    if (recording) {
        window.clearTimeout(recording.timer);
        recording.recorder.stop();
        release(recording.stream);
        recording = undefined;
    }
    asked?.abort();
    set("idle");
    say("");
}
/** The recording as the server takes it: 16 kHz, one channel, 16-bit PCM behind a 44-byte header. */
async function toWav(blob) {
    // Decoding in a context of this rate resamples to it.
    const audio = await new OfflineAudioContext(1, 1, rate).decodeAudioData(await blob.arrayBuffer());
    const channels = Array.from({ length: audio.numberOfChannels }, (_, index) => audio.getChannelData(index));
    const wav = new DataView(new ArrayBuffer(44 + audio.length * 2));
    const ascii = (at, text) => [...text].forEach((char, index) => wav.setUint8(at + index, char.charCodeAt(0)));
    ascii(0, "RIFF");
    wav.setUint32(4, 36 + audio.length * 2, true);
    ascii(8, "WAVE");
    ascii(12, "fmt ");
    wav.setUint32(16, 16, true);
    wav.setUint16(20, 1, true); // PCM
    wav.setUint16(22, 1, true); // mono
    wav.setUint32(24, rate, true);
    wav.setUint32(28, rate * 2, true);
    wav.setUint16(32, 2, true);
    wav.setUint16(34, 16, true);
    ascii(36, "data");
    wav.setUint32(40, audio.length * 2, true);
    for (let index = 0; index < audio.length; index++) {
        const mixed = channels.reduce((sum, channel) => sum + channel[index], 0) / channels.length;
        wav.setInt16(44 + index * 2, Math.round(Math.max(-1, Math.min(1, mixed)) * 32767), true);
    }
    return wav.buffer;
}
async function hear(blob, mine) {
    const controller = new AbortController();
    asked = controller;
    try {
        const wav = await toWav(blob);
        if (mine !== ticket)
            return;
        const response = await fetch("/api/dictation", {
            method: "POST",
            headers: { "Content-Type": "audio/wav" },
            body: wav,
            signal: controller.signal,
        });
        const answer = (await response.json().catch(() => ({})));
        if (mine !== ticket)
            return;
        set("idle");
        if (!response.ok)
            say(answer.error ?? "Your words could not be heard.");
        else if (!answer.text)
            say("I heard no words. Try again, a little louder.");
        else
            write(answer.text);
    }
    catch {
        if (mine !== ticket)
            return;
        set("idle");
        say("Your words could not be heard: the recording could not be sent.");
    }
}
/** Add the words to the quill, after whatever the reader has written there. Never sends them. */
function write(text) {
    if (input.disabled || location.hash !== spokenFor)
        return say("The page moved on; your words were not written.");
    const before = input.value.trimEnd();
    const joined = before ? `${before} ${text}` : text;
    input.value = joined.slice(0, input.maxLength);
    focusUnlessMoved(input);
    input.setSelectionRange(input.value.length, input.value.length);
    // As typing would: the quill drops words it was holding to send (#151), so these are never sent unread.
    input.dispatchEvent(new Event("input", { bubbles: true }));
    say(joined.length > input.maxLength
        ? "That was more than the quill holds; the end was left off."
        : "Read your words, then turn the page.");
}
set("idle");
button.disabled = input.disabled;
// The quill rests while a page is written or an old page is read: so does the microphone.
new MutationObserver(() => {
    button.disabled = input.disabled;
    if (input.disabled)
        cancel();
}).observe(input, { attributes: true, attributeFilter: ["disabled"] });
// The reader sent the quill's words without waiting: what they were saying is no longer wanted.
form.addEventListener("submit", () => input.value.trim() && cancel(), true);
// Typing after the recording is theirs; the old note goes.
input.addEventListener("input", () => state === "idle" && say(""));
document.addEventListener("keydown", (event) => {
    if (event.key === "Escape")
        return cancel();
    if (event.key !== talkKey || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey)
        return;
    // Not behind an open panel (the wizard's fields, the library).
    if (!byId("panel").hidden || input.closest("[inert]"))
        return;
    event.preventDefault();
    if (!event.repeat)
        void press();
});
document.addEventListener("keyup", (event) => {
    if (event.key === talkKey)
        letGo();
});
window.addEventListener("blur", letGo);
document.addEventListener("visibilitychange", () => document.hidden && letGo());
const buttonKey = (event) => event.key === " " || event.key === "Enter";
button.addEventListener("mousedown", (event) => event.preventDefault()); // keep the focus in the quill
// Held, it records until let go; clicked (a press too short to be a hold), it records until clicked again.
let downAt;
button.addEventListener("pointerdown", (event) => {
    if (event.button !== 0)
        return;
    downAt = undefined;
    if (state === "asking" || state === "recording")
        return letGo();
    downAt = performance.now();
    button.setPointerCapture(event.pointerId);
    void press();
});
button.addEventListener("pointerup", () => {
    if (downAt !== undefined && performance.now() - downAt >= shortestMs)
        letGo();
    else if (downAt !== undefined) {
        clicked = true;
        tellHow(); // if the microphone is open already
    }
    downAt = undefined;
});
button.addEventListener("pointercancel", () => {
    downAt = undefined;
    letGo();
});
// A click with no pointer behind it (detail 0) is a screen reader's or another tool's: start, or stop.
button.addEventListener("click", (event) => {
    if (event.detail !== 0)
        return;
    if (state !== "idle")
        return letGo();
    void press();
    clicked = true;
});
button.addEventListener("blur", letGo);
button.addEventListener("contextmenu", (event) => event.preventDefault()); // a long touch is a hold, not a menu
button.addEventListener("keydown", (event) => {
    if (!buttonKey(event))
        return;
    event.preventDefault();
    if (!event.repeat)
        void press();
});
button.addEventListener("keyup", (event) => {
    if (!buttonKey(event))
        return;
    event.preventDefault();
    letGo();
});
